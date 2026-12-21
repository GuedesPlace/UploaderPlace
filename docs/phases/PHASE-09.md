# PHASE 09 – Automatische Datenlöschung

## Ziel

Sechs-Kalendermonate-Retention technisch erzwungen, idempotent und über Backups/Restarts
hinweg operierbar machen.

## Anforderungen

Kalendermonate-Addition, `ExpiresAt`, Query-/Endpoint-Sperre, `BackgroundService`,
File/Temp/Metadatenlöschung, Retry/Alarm, idempotente Zustände und Restore-Preflight.

## Voraussetzungen / Abhängigkeiten

02/07 abgeschlossen; Retention-Zeitzone und Storagezustände definiert; PHASE 14 nutzt die
gleiche Retentionbibliothek.

## Arbeitsschritte

1. Gemeinsame kalendarische Expiry-Implementierung und Constraints.
2. Ablauf-Filter in allen Repositories/Download-/Resultpfaden.
3. Worker-Claim, Batch, Retry und Löschzustandsmaschine.
4. Dateisystem- und DB-Idempotenz/Kompensation.
5. Statusmetriken, minimales Audit, Wartungsbefehl und Recovery-Purge.

## Betroffene Projekte / Dateien

Domain Retention, Application purge use case, Infrastructure BackgroundService/Storage/EF,
Web Health/Worker-DI, EF-Migration, Unit-/Integration-/Worker-Tests.

## Sicherheitsanforderungen

Fail closed, Race-sicher, keine Ablaufverlängerung, symlinkfrei löschen, minimierte
Auditdaten, keine direkte DB-Backdoor, Worker-Secretzugriff minimal.

## Tests

Monatsenden/Schaltjahr, exakter Ablauf, Zugriff vor Worker, Restart, Datei fehlt,
DB-/Filesystemfehler, paralleler Download, Retry, Batchwiederholung, temporäre Datei und
spätere Wiederherstellungsprüfung.

## Akzeptanzkriterien / Definition of Done

Nach Ablauf ist jede Rohdateneingabe und jeder Download unmöglich; wiederholte Purge lässt
keine Rohdatei/Metadaten zurück; Fehler werden sichtbar und alarmierbar.

## Risiken

Partielle Löschung, Race mit Upload/Download, Uhr-/Zeitzonenfehler. **Komplexität: XL.**

