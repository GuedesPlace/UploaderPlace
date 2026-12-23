# Entwicklungsarbeitsplatz

Der Repository-Workflow setzt `.NET 10`, Git und für Pull Requests die GitHub CLI (`gh`)
voraus. PostgreSQL 16 ist der Referenzstand der CI- und lokalen Integrationstests. Keine
Zugangsdaten werden in Projektdateien, VS-Code-Einstellungen oder Skripten gespeichert.

## Werkzeuge installieren

Unter macOS:

```bash
brew install gh
```

Unter Debian oder Ubuntu:

```bash
sudo apt update
sudo apt install gh
```

Danach einmalig anmelden:

```bash
gh auth login
gh auth setup-git
```

Die Anmeldung wird durch `gh` beziehungsweise den Betriebssystem-Schlüsselspeicher
verwaltet. Tokens gehören nicht in `.env`-Dateien, `mcp.json`, Workflows oder Befehle mit
Logausgabe.

## PostgreSQL 16 installieren

Der Entwickler richtet PostgreSQL direkt auf dem Arbeitsplatz ein. Container werden weder
für die lokale Entwicklung noch für den Produktivbetrieb eingeführt.

Unter macOS mit Homebrew:

```bash
brew install postgresql@16
brew services start postgresql@16
pg_isready
```

Unter Debian oder Ubuntu:

```bash
sudo apt-get update
sudo apt-get --assume-yes install postgresql postgresql-client
sudo systemctl enable --now postgresql
pg_isready
```

Prüfe danach die tatsächliche Hauptversion. Falls die Distribution noch nicht PostgreSQL 16
bereitstellt, ist eine entsprechend verwaltete PostgreSQL-16-Paketquelle zu verwenden; das
Projekt soll nicht stillschweigend gegen eine abweichende produktionsnahe Datenbankversion
getestet werden.

```bash
psql --version
```

## Lokale PostgreSQL-Umgebung einrichten

Aus dem Repository ausführen:

```bash
./scripts/setup-postgres-dev.sh --migrate
```

Das Skript installiert keine Pakete. Es setzt eine laufende lokale PostgreSQL-16-Instanz
voraus und richtet idempotent ein:

| Ressource | Wert | Zweck |
|---|---|---|
| Entwicklungsdatenbank | `meldeplattform_dev` | lokales Ausführen der Anwendung |
| Testdatenbank | `meldeplattform_test` | PostgreSQL-Integrationstests und Migration up/down |
| Migrationsrolle | `meldeplattform_migration` | Eigentümer der Datenbanken und DDL/Migrationen |
| Laufzeitrolle | `meldeplattform_runtime` | Verbindung sowie Daten lesen und schreiben, aber kein DDL |

Das Skript erkennt zunächst einen administrativen lokalen PostgreSQL-Zugang. Unter Homebrew
wird typischerweise der lokale Clusteradministrator des aktuellen Benutzers verwendet;
unter Debian/Ubuntu wird bei Bedarf `sudo -u postgres` für den administrativen `psql`-Aufruf
angefordert. Das gesamte Skript darf nicht als `root` oder mit `sudo` gestartet werden.

Die erzeugten Entwicklungspasswörter bleiben außerhalb des Repositorys in
`${XDG_CONFIG_HOME:-$HOME/.config}/meldeplattform/dev.env`. Die Datei wird mit `0600` und
das Verzeichnis mit `0700` angelegt. Das Skript gibt Passwörter und vollständige Connection
Strings nicht aus und verwendet vorhandene verwaltete Passwörter bei Wiederholungsläufen.
Die Datei darf nicht nach Git oder an weitere Nutzer kopiert werden.

Zum Laden der lokalen Variablen:

```bash
set -a
. "${MELDEPLATTFORM_DEV_ENV_FILE:-${XDG_CONFIG_HOME:-$HOME/.config}/meldeplattform/dev.env}"
set +a
```

Die Datei setzt:

- `Meldeplattform__PostgresConnection` für die Webanwendung,
- `MELDEPLATTFORM_MIGRATION_CONNECTION` für EF-Core-Migrationen,
- `MELDEPLATTFORM_TEST_CONNECTION` für Integrationstests.

Ein Wiederholungslauf ohne `--migrate` provisioniert Rollen, Datenbanken und Rechte erneut,
ohne Tabellen oder Daten zu löschen. Zum Anwenden oder Aktualisieren der Entwicklungsmigration
ist `--migrate` zu verwenden. Ohne das EF-Core-CLI-Werkzeug bricht dieser optionale Schritt
mit einem expliziten Hinweis ab; die Rollen-/DB-Provisionierung selbst wird davon nicht
verschleiert.

Alternativer Pfad nur für die geschützte lokale Konfigurationsdatei:

```bash
MELDEPLATTFORM_DEV_ENV_FILE="$HOME/.config/meldeplattform/alternativ.env" \
  ./scripts/setup-postgres-dev.sh --migrate
```

`MELDEPLATTFORM_POSTGRES_HOST` und `MELDEPLATTFORM_POSTGRES_PORT` dürfen für eine lokale
Loopback-Verbindung überschrieben werden. Das Setup ist bewusst nur für die
Entwicklungsumgebung gedacht; es ist kein Produktionsinstallationsskript.

## Voraussetzungen prüfen

```bash
./scripts/setup-dev.sh
```

Das Skript installiert keine Pakete und fragt keine Zugangsdaten ab. Es prüft `.NET 10`,
Git, `gh` und den Authentifizierungsstatus von `gh`. PostgreSQL wird separat mit
`scripts/setup-postgres-dev.sh` vorbereitet.

In VS Code steht dieselbe Prüfung als Run-Task **Check development prerequisites** bereit.
Der Task **Set up local PostgreSQL** führt den Provisionierer mit `--migrate` aus.
Beim Öffnen des Repositorys empfiehlt VS Code außerdem die GitHub-Pull-Requests-, Copilot-
Chat- und C#-Erweiterungen.

## Lokalen Testserver starten

Nach dem PostgreSQL-Setup kann die Webanwendung über ein Skript gestartet werden:

```bash
./scripts/start-local-test-server.sh
```

Optional kann ein Bootstrap-Admin für lokale Login-Tests aktiviert werden:

```bash
./scripts/start-local-test-server.sh --bootstrap-admin
```

Dabei generiert das Skript automatisch ein starkes Passwort und gibt Benutzername sowie
Passwort im Terminal aus.

Mit `--url` lässt sich die Listener-URL überschreiben (Standard: `http://localhost:5121`):

```bash
./scripts/start-local-test-server.sh --url http://localhost:5210
```

## PostgreSQL-Tests ausführen

Nach dem Laden der verwalteten lokalen Variablen:

```bash
dotnet test Meldeplattform.slnx --configuration Release
```

`MELDEPLATTFORM_TEST_CONNECTION` steuert ausschließlich die Integrationstests. Die Tests
wenden die Migration auf der Testdatenbank an, prüfen eine leere Ausgangslage und entfernen
keine Entwicklungsdaten.

Die Laufzeitrolle darf weder Tabellen erzeugen noch das Schema ändern. Eine
Berechtigungsprüfung im Provisionierer kontrolliert diesen Zustand direkt nach dem Setup. Produktions-
Connection-Strings und die dafür zuständigen Secrets gehören niemals in diese lokale Datei,
in Shell-Historie, VS-Code-Einstellungen, Logs oder das Repository.

## Pull Request erstellen

Auf einer Feature-Branch mit einem sauberen Arbeitsbaum:

```bash
./scripts/create-pr.sh
```

Das Skript veröffentlicht die aktuelle Feature-Branch, falls erforderlich, und erstellt
einen Pull Request gegen `develop` mit Commit-/Titelinformationen. Direkte Pull Requests
aus `develop` oder `main` werden verweigert.

Die VS-Code-Run-Task **Create pull request to develop** ruft denselben Ablauf auf.

Nach einem erfolgreichen Merge eines Pull Requests nach `develop` löscht GitHub Actions
automatisch den Head-Branch, sofern er mit `feature/` beginnt und aus demselben Repository
stammt. Branches aus Forks werden nicht gelöscht.

## MCP-Werkzeuge

Ein GitHub-MCP-Server kann zusätzlich in der benutzerspezifischen VS-Code-Konfiguration
aktiviert werden. Die konkrete Authentifizierung ist jedoch eine Umgebungs-/Benutzer-
einstellung und wird nicht im Repository konfiguriert. Ein Workspace muss niemals
Personal Access Tokens oder andere produktive GitHub-Secrets enthalten.
