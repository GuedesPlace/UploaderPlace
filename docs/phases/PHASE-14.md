# PHASE 14 – Backup und Restore

## Ziel

Verschlüsselte, konsistente, retention-konforme Backup- und getestete Restore-Prozeduren
bereitstellen.

## Anforderungen

`backup.sh`/`restore.sh`, PostgreSQL, lokaler File Storage, Konfiguration, Data-Protection-
Keys, Manifest/Hash/Version, Verschlüsselung, RPO/RTO, Retention, Pre-Restore Purge.

## Voraussetzungen / Abhängigkeiten

02/09/12–13; Backupmedien, Schlüsselprozess, RPO/RTO und Aufbewahrung bestimmt.

## Arbeitsschritte

1. Konsistenzpunkt und PG-/Storage-Sicherung implementieren.
2. Verschlüsselung, getrennter Key, restricted perms, Manifest/Hash.
3. Backupalter-/Retentionbereinigung und Monitoring.
4. Sicheres Restore mit explizitem Ziel, Readiness vor Nginx-Freigabe.
5. Schema-/Retention-Kompatibilität, Staging-Test und Runbook.

## Betroffene Projekte / Dateien

`deploy/linux/backup.sh`, `restore.sh`, Key-/Env-Vorlagen, OPERATIONS/RETENTION/
DEPLOYMENT, optionale Application-Migrations-/Purge-CLI.

## Sicherheitsanforderungen

Keine Backups im Webroot, Verschlüsselung at rest, Schlüssel getrennt, keinen `chmod 777`,
explizite Zielvalidierung, Restore sperrt abgelaufene Daten und temporäre Extraktion wird
vernichtet; Backupberechtigungen minimal.

## Tests

Backup/Restore auf leerer VM mit absichtlicher DB-/File-Mischung, Hashfehler, falscher
Schlüssel, abgelaufenes Rohdatum, Wiederholrun, Speicher voll, Datenintegrität und RTO-Messung.

## Akzeptanzkriterien / Definition of Done

Vier-Augen-/wiederholbarer Restore funktioniert; keine abgelaufene Datei wird bereitgestellt;
Backup manifestiert Version/Hash/Zeit; Monitoring und Runbook vollständig.

## Risiken

Inkonsistenz DB/File, Keyverlust, Restore bringt abgelaufene Daten zurück, RTO überschritten.
**Komplexität: XL.**

