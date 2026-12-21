# Entwicklungsarbeitsplatz

Der Repository-Workflow setzt `.NET 10`, Git und für Pull Requests die GitHub CLI (`gh`)
voraus. Keine Zugangsdaten werden in Projektdateien, VS-Code-Einstellungen oder Skripten
gespeichert.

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

## Voraussetzungen prüfen

```bash
./scripts/setup-dev.sh
```

Das Skript installiert keine Pakete und fragt keine Zugangsdaten ab. Es prüft `.NET 10`,
Git, `gh` und den Authentifizierungsstatus von `gh`.

In VS Code steht dieselbe Prüfung als Run-Task **Check development prerequisites** bereit.
Beim Öffnen des Repositorys empfiehlt VS Code außerdem die GitHub-Pull-Requests-, Copilot-
Chat- und C#-Erweiterungen.

## Pull Request erstellen

Auf einer Feature-Branch mit einem sauberen Arbeitsbaum:

```bash
./scripts/create-pr.sh
```

Das Skript veröffentlicht die aktuelle Feature-Branch, falls erforderlich, und erstellt
einen Pull Request gegen `develop` mit Commit-/Titelinformationen. Direkte Pull Requests
aus `develop` oder `main` werden verweigert.

Die VS-Code-Run-Task **Create pull request to develop** ruft denselben Ablauf auf.

## MCP-Werkzeuge

Ein GitHub-MCP-Server kann zusätzlich in der benutzerspezifischen VS-Code-Konfiguration
aktiviert werden. Die konkrete Authentifizierung ist jedoch eine Umgebungs-/Benutzer-
einstellung und wird nicht im Repository konfiguriert. Ein Workspace muss niemals
Personal Access Tokens oder andere produktive GitHub-Secrets enthalten.
