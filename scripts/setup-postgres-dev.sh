#!/usr/bin/env bash

set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
REPOSITORY_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
ENV_FILE="${MELDEPLATTFORM_DEV_ENV_FILE:-${XDG_CONFIG_HOME:-${HOME}/.config}/meldeplattform/dev.env}"
POSTGRES_HOST="${MELDEPLATTFORM_POSTGRES_HOST:-localhost}"
POSTGRES_PORT="${MELDEPLATTFORM_POSTGRES_PORT:-5432}"
APPLY_MIGRATIONS=false

runtime_role="meldeplattform_runtime"
migration_role="meldeplattform_migration"
development_database="meldeplattform_dev"
test_database="meldeplattform_test"

fail() {
    printf 'FEHLER: %s\n' "$*" >&2
    exit 1
}

usage() {
    cat <<EOF
Verwendung: $0 [--migrate]

Richtet lokale PostgreSQL-16-Rollen, Entwicklungs-/Testdatenbanken und eine
geschützte Konfigurationsdatei ein. Das Skript installiert keine Systempakete.

Optionen:
  --migrate  Wendet nach der Provisionierung die EF-Core-Migration an.
  -h, --help Zeigt diese Hilfe an.
EOF
}

while (($# > 0)); do
    case "$1" in
        --migrate)
            APPLY_MIGRATIONS=true
            ;;
        -h | --help)
            usage
            exit 0
            ;;
        *)
            usage >&2
            fail "Unbekannte Option: $1"
            ;;
    esac
    shift
done

[[ $EUID -ne 0 ]] || fail "Das Skript nicht als root oder mit sudo ausführen."
command -v psql >/dev/null 2>&1 || fail "psql wurde nicht gefunden. PostgreSQL 16 zuerst installieren."
command -v pg_isready >/dev/null 2>&1 || fail "pg_isready wurde nicht gefunden. PostgreSQL 16 zuerst installieren."

[[ $POSTGRES_HOST =~ ^[A-Za-z0-9._-]+$ ]] || fail "MELDEPLATTFORM_POSTGRES_HOST enthält ungültige Zeichen."
[[ $POSTGRES_PORT =~ ^[0-9]+$ ]] || fail "MELDEPLATTFORM_POSTGRES_PORT muss numerisch sein."
((POSTGRES_PORT >= 1 && POSTGRES_PORT <= 65535)) || fail "MELDEPLATTFORM_POSTGRES_PORT liegt außerhalb von 1-65535."

pg_isready -h "$POSTGRES_HOST" -p "$POSTGRES_PORT" -q ||
    fail "PostgreSQL ist unter ${POSTGRES_HOST}:${POSTGRES_PORT} nicht erreichbar oder nicht gestartet."

psql_base=(psql -X --set=ON_ERROR_STOP=1)
if "${psql_base[@]}" --dbname=postgres --tuples-only --no-align --command='SELECT 1' >/dev/null 2>&1; then
    admin_psql=("${psql_base[@]}")
else
    [[ $(uname -s) == "Linux" ]] ||
        fail "Kein administrativer PostgreSQL-Zugang gefunden. Die lokale Installation muss einen aktuellen Superuserzugang bereitstellen."
    command -v sudo >/dev/null 2>&1 ||
        fail "Kein PostgreSQL-Superuserzugang gefunden und sudo ist nicht verfügbar."
    admin_psql=(sudo -u postgres -- "${psql_base[@]}")
fi

server_version="$("${admin_psql[@]}" --dbname=postgres --tuples-only --no-align --command='SHOW server_version_num')"
[[ $server_version =~ ^[0-9]+$ ]] || fail "PostgreSQL-Serverversion konnte nicht bestimmt werden."
((server_version >= 160000 && server_version < 170000)) ||
    fail "PostgreSQL 16 wird benötigt; gefunden wurde server_version_num=${server_version}."

read_existing_password() {
    local key="$1"
    local value

    [[ -f $ENV_FILE ]] || return 1
    value="$(sed -n "s/^export ${key}=//p" "$ENV_FILE")"
    [[ $value =~ ^[[:xdigit:]]{64}$ ]] || return 1
    printf '%s' "$value"
}

random_hex() {
    local value

    value="$(od -An -N32 -tx1 /dev/urandom | tr -d '[:space:]')"
    [[ $value =~ ^[[:xdigit:]]{64}$ ]] || fail "Sicheres lokales Passwort konnte nicht erzeugt werden."
    printf '%s' "$value"
}

if [[ -L $ENV_FILE ]]; then
    fail "Die Konfigurationsdatei darf kein symbolischer Link sein: ${ENV_FILE}"
fi

mkdir -p -- "$(dirname -- "$ENV_FILE")"
chmod 700 "$(dirname -- "$ENV_FILE")"

runtime_password="$(read_existing_password MELDEPLATTFORM_RUNTIME_PASSWORD || random_hex)"
migration_password="$(read_existing_password MELDEPLATTFORM_MIGRATION_PASSWORD || random_hex)"

temporary_env_file="${ENV_FILE}.tmp.$$"
cleanup() {
    rm -f -- "$temporary_env_file"
}
trap cleanup EXIT

umask 077
cat >"$temporary_env_file" <<EOF
# Von scripts/setup-postgres-dev.sh verwaltet. Nicht in das Repository kopieren.
export MELDEPLATTFORM_RUNTIME_PASSWORD=${runtime_password}
export MELDEPLATTFORM_MIGRATION_PASSWORD=${migration_password}
export Meldeplattform__PostgresConnection='Host=${POSTGRES_HOST};Port=${POSTGRES_PORT};Database=${development_database};Username=${runtime_role};Password=${runtime_password}'
export MELDEPLATTFORM_MIGRATION_CONNECTION='Host=${POSTGRES_HOST};Port=${POSTGRES_PORT};Database=${development_database};Username=${migration_role};Password=${migration_password}'
export MELDEPLATTFORM_TEST_CONNECTION='Host=${POSTGRES_HOST};Port=${POSTGRES_PORT};Database=${test_database};Username=${migration_role};Password=${migration_password}'
EOF
chmod 600 "$temporary_env_file"
mv -f -- "$temporary_env_file" "$ENV_FILE"

export MELDEPLATTFORM_BOOTSTRAP_RUNTIME_PASSWORD="$runtime_password"
export MELDEPLATTFORM_BOOTSTRAP_MIGRATION_PASSWORD="$migration_password"

"${admin_psql[@]}" --dbname=postgres <<'SQL'
\getenv runtime_password MELDEPLATTFORM_BOOTSTRAP_RUNTIME_PASSWORD
\getenv migration_password MELDEPLATTFORM_BOOTSTRAP_MIGRATION_PASSWORD

SELECT format(
    'CREATE ROLE meldeplattform_runtime LOGIN PASSWORD %L',
    :'runtime_password'
)
WHERE NOT EXISTS (
    SELECT 1 FROM pg_roles WHERE rolname = 'meldeplattform_runtime'
)
\gexec

SELECT format(
    'CREATE ROLE meldeplattform_migration LOGIN PASSWORD %L',
    :'migration_password'
)
WHERE NOT EXISTS (
    SELECT 1 FROM pg_roles WHERE rolname = 'meldeplattform_migration'
)
\gexec

ALTER ROLE meldeplattform_runtime
    WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT NOREPLICATION NOBYPASSRLS
    PASSWORD :'runtime_password';

ALTER ROLE meldeplattform_migration
    WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT NOREPLICATION NOBYPASSRLS
    PASSWORD :'migration_password';

SELECT format(
    'CREATE DATABASE %I OWNER %I',
    'meldeplattform_dev',
    'meldeplattform_migration'
)
WHERE NOT EXISTS (
    SELECT 1 FROM pg_database WHERE datname = 'meldeplattform_dev'
)
\gexec

SELECT format(
    'CREATE DATABASE %I OWNER %I',
    'meldeplattform_test',
    'meldeplattform_migration'
)
WHERE NOT EXISTS (
    SELECT 1 FROM pg_database WHERE datname = 'meldeplattform_test'
)
\gexec

ALTER DATABASE meldeplattform_dev OWNER TO meldeplattform_migration;
ALTER DATABASE meldeplattform_test OWNER TO meldeplattform_migration;
REVOKE ALL ON DATABASE meldeplattform_dev FROM PUBLIC;
REVOKE ALL ON DATABASE meldeplattform_test FROM PUBLIC;
GRANT CONNECT ON DATABASE meldeplattform_dev TO meldeplattform_runtime;
GRANT CONNECT ON DATABASE meldeplattform_dev TO meldeplattform_migration;
GRANT CONNECT ON DATABASE meldeplattform_test TO meldeplattform_migration;

\connect meldeplattform_dev
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE, CREATE ON SCHEMA public TO meldeplattform_migration;
SELECT format('ALTER TABLE %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind IN ('r', 'p')
\gexec
SELECT format('ALTER VIEW %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind = 'v'
\gexec
SELECT format('ALTER MATERIALIZED VIEW %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind = 'm'
\gexec
SELECT format('ALTER SEQUENCE %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind = 'S'
\gexec
GRANT USAGE ON SCHEMA public TO meldeplattform_runtime;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO meldeplattform_runtime;
GRANT USAGE, SELECT, UPDATE ON ALL SEQUENCES IN SCHEMA public TO meldeplattform_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE meldeplattform_migration IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO meldeplattform_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE meldeplattform_migration IN SCHEMA public
    GRANT USAGE, SELECT, UPDATE ON SEQUENCES TO meldeplattform_runtime;

\connect meldeplattform_test
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE, CREATE ON SCHEMA public TO meldeplattform_migration;
SELECT format('ALTER TABLE %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind IN ('r', 'p')
\gexec
SELECT format('ALTER VIEW %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind = 'v'
\gexec
SELECT format('ALTER MATERIALIZED VIEW %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind = 'm'
\gexec
SELECT format('ALTER SEQUENCE %I.%I OWNER TO meldeplattform_migration', n.nspname, c.relname)
FROM pg_class AS c
JOIN pg_namespace AS n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relkind = 'S'
\gexec
SQL

unset MELDEPLATTFORM_BOOTSTRAP_RUNTIME_PASSWORD
unset MELDEPLATTFORM_BOOTSTRAP_MIGRATION_PASSWORD

runtime_has_ddl="$(
    PGPASSWORD="$runtime_password" psql -X -h "$POSTGRES_HOST" -p "$POSTGRES_PORT" \
        -U "$runtime_role" -d "$development_database" -Atqc \
        "SELECT has_schema_privilege(current_user, 'public', 'CREATE')"
)"
[[ $runtime_has_ddl == "f" ]] ||
    fail "Die Laufzeitrolle besitzt unerwartet DDL-Rechte im Schema public."

if [[ $APPLY_MIGRATIONS == true ]]; then
    command -v dotnet >/dev/null 2>&1 || fail "dotnet wurde für die Migration nicht gefunden."
    dotnet ef --version >/dev/null 2>&1 ||
        fail "dotnet-ef ist nicht verfügbar. Das .NET-EF-Tool installieren und --migrate erneut ausführen."

    (
        cd "$REPOSITORY_ROOT"
        MELDEPLATTFORM_MIGRATION_CONNECTION="Host=${POSTGRES_HOST};Port=${POSTGRES_PORT};Database=${development_database};Username=${migration_role};Password=${migration_password}" \
            dotnet ef database update \
                --project src/Meldeplattform.Infrastructure/Meldeplattform.Infrastructure.csproj \
                --startup-project src/Meldeplattform.Infrastructure/Meldeplattform.Infrastructure.csproj \
                --context ApplicationDbContext
    )
fi

printf 'OK: PostgreSQL 16 ist vorbereitet.\n'
printf 'Konfiguration: %s\n' "$ENV_FILE"
printf 'Dateirechte: 0600 (Berechtigungen) und keine Ausgabe von Zugangsdaten.\n'
printf 'Laden: set -a; . %q; set +a\n' "$ENV_FILE"
printf 'Integrationstests können nach dem Laden mit "dotnet test" ausgeführt werden.\n'
