#!/usr/bin/env bash

set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
REPOSITORY_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
ENV_FILE="${MELDEPLATTFORM_DEV_ENV_FILE:-${XDG_CONFIG_HOME:-${HOME}/.config}/meldeplattform/dev.env}"
ENABLE_BOOTSTRAP_ADMIN=false
LOCAL_URL="${MELDEPLATTFORM_LOCAL_SERVER_URL:-http://localhost:5121}"

fail() {
    printf 'FEHLER: %s\n' "$*" >&2
    exit 1
}

usage() {
    cat <<EOF
Verwendung: $0 [--bootstrap-admin] [--url URL]

Startet die lokale Webanwendung mit der verwalteten Entwicklungs-Konfiguration
aus scripts/setup-postgres-dev.sh.

Optionen:
  --bootstrap-admin  Aktiviert Bootstrap-Admin beim Start.
                     Erwartet MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD in der Umgebung.
  --url URL          Überschreibt ASPNETCORE_URLS (Standard: ${LOCAL_URL}).
  -h, --help         Zeigt diese Hilfe an.
EOF
}

while (($# > 0)); do
    case "$1" in
        --bootstrap-admin)
            ENABLE_BOOTSTRAP_ADMIN=true
            ;;
        --url)
            shift
            [[ $# -gt 0 ]] || fail "--url benötigt einen Wert."
            LOCAL_URL="$1"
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

command -v dotnet >/dev/null 2>&1 || fail "dotnet wurde nicht gefunden."
[[ -f "$ENV_FILE" ]] || fail "Konfigurationsdatei fehlt: ${ENV_FILE}. Zuerst scripts/setup-postgres-dev.sh ausführen."

set -a
. "$ENV_FILE"
set +a

if [[ "$ENABLE_BOOTSTRAP_ADMIN" == "true" ]]; then
    : "${MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD:?MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD muss gesetzt sein.}"
    export Meldeplattform__Identity__EnableBootstrapAdmin=true
    export Meldeplattform__Identity__BootstrapAdminUserName="${MELDEPLATTFORM_BOOTSTRAP_ADMIN_USERNAME:-admin@example.local}"
fi

export ASPNETCORE_URLS="$LOCAL_URL"

printf 'Starte lokalen Testserver auf %s\n' "$ASPNETCORE_URLS"
exec dotnet run --project "${REPOSITORY_ROOT}/src/Meldeplattform.Web/Meldeplattform.Web.csproj"
