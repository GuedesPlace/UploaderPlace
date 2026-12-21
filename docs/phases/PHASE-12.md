# PHASE 12 – Linux-Installationskonzept und Skripte

## Ziel

Reproduzierbare native Installation und Update auf ausgewählter Debian/Ubuntu-LTS-Version
mit sicheren, idempotenten Skripten und dokumentierten konkreten Kommandos.

## Anforderungen

OS-Härtung, .NET 10 Runtime, PostgreSQL, Benutzer/Verzeichnisse/Rechte, Buildtransfer,
Konfiguration, Migration, `install.sh`/`update.sh`, Firewall-/SSH-Hinweise. Kein Container.

## Voraussetzungen / Abhängigkeiten

01–11; Ziel-OS/Architektur, .NET/Microsoft-Repo-Quelle, Runtime/DB-Minorversion und
Konfigurationsschema entschieden und in ADR festgehalten.

## Arbeitsschritte

1. Installer als `bash` mit `set -euo pipefail`, Rootprüfung, Locking und Preflight.
2. OS-Pakete/Repos, Dienstkonto, Dirs/ACL, Releaseverzeichnis/Versionsprüfung.
3. PostgreSQL-Rollen/DB ohne eingebettete Secrets; Migration mit separater Rolle.
4. Idempotente Konfigurationsvorlagen und Environment-/Secret-Datei.
5. `update.sh` mit Backup-Hook, atomarem Symlink, Health-/Rollback-Entscheidungen.
6. Nginx/systemd werden vorbereitet, aber in Phase 13 installiert/aktiviert.

## Betroffene Projekte / Dateien

`deploy/linux/install.sh`, `update.sh`, Konfigurations-/Env-Vorlagen, Dokumentation
DEPLOYMENT/OPERATIONS/README. Produktive App-Codeänderung nur für Health/Installerbedarf.

## Sicherheitsanforderungen

Rootreduktion, sichere temporäre Dateien, keine `eval`/unchecked curl|bash, verifizierte
Signaturen/Hashes, umask, quoting, kein destruktives `rm`, kein Secret in args/history/log,
`systemd`/files mit least privilege.

## Tests

ShellCheck (bestehendes/zu diesem Zweck freigegebenes Tool), Syntax, zweimalige Installation,
negativer Preflight, beschädigtes Artefakt, laufender Update/Rollback in wegwerfbarer
Linux-VM, Dateirechteprüfung.

## Akzeptanzkriterien / Definition of Done

Kommando-Runbook stimmt mit Skripten überein; Wiederholbarkeit nachweisbar; Installation
scheitert sicher; Release kann ohne manueller Quelländerung aktualisiert werden.

## Risiken

OS-Paketdrift, Paketquellen-Manipulation, defekter Rollback, versteckte Nicht-Idempotenz.
**Komplexität: XL.**

