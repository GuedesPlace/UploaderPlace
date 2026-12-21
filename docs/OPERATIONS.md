# Betriebshandbuch – Plan

## Serviceobjekte

Die Anwendung läuft als `meldeplattform.service`, PostgreSQL als lokal gehärtete Instanz,
Nginx als Proxy/TLS-Endpunkt. Health Endpoints unterscheiden Liveness und Readiness;
Readiness prüft Datenbank, Storage-Schreibzugriff, Migration und Retention-Worker ohne
Geheimnisse oder Inhalte.

## Logging und Monitoring

Anwendungslogs nutzen `Microsoft.Extensions.Logging` nach Structured-Logging-Konvention.
`stdout/stderr` landen in journald:

```bash
journalctl -u meldeplattform --since "1 hour"
journalctl -u meldeplattform -f
journalctl -u nginx -p warning
```

Log-Level: Production überwiegend Information/Warning, personenbezogene Detailwerte nie
loggen. Korrelations-ID verbindet Web, Use Case und Audit; Request- und Dateiinhalt,
Passwörter, Cookies, Recovery/Invitation Tokens und Connection Strings werden maskiert.
journald-Retention wird begrenzt, Zugriff beschränkt und Sicherheitsereignisse
zielgerichtet überwacht. Systemlogrotation übernimmt journald/PostgreSQL/Nginx.

Metriken/Alarme mindestens: Service Down/Crash Loop, hoher 5xx-Anteil, DB nicht erreichbar,
freier Storage/DB-Platz, fehlende Migration, zu viele Loginfehler, Scanner nicht verfügbar,
abgelaufene nicht gelöschte Rohdaten, Backup-/Restore-Job fehlgeschlagen, Zertifikat
ablaufend, fehlende Datenlöschfortschritte. Schwellenwerte werden nach Lasttest festgelegt.

## Regelbetrieb

Täglich:

- Backupstatus, freie Kapazität, Service-/Health-/Zertifikatstatus,
  Retention-Fehler und Security-Warnungen prüfen.
- System-/App-Updates im freigegebenen Wartungsfenster beurteilen.

Wöchentlich: Login-/Audit-Anomalien, dauerhaft gesperrte Konten und Berechtigungsänderungen
prüfen; Backup-Stichprobe. Monatlich: Ablaufreport, Patchreview, Kontenberechtigung, Dateirechte
und Restore-Plan prüfen. Vierteljährlich: vollständiger Restore in isolierter Umgebung,
Behebung und dokumentierter Nachweis.

## Backup

`backup.sh` ruft PostgreSQL-Konsistenzbackup (z. B. `pg_dump` im gewünschten Format), eine
Snapshots/Manifest-basierte Dateisicherung und minimale Konfiguration inkl. Data-Protection-
Keys ab. Daten und Schlüssel werden getrennt verschlüsselt; Hash/Manifest, Uhrzeit und
Version werden protokolliert. Backup erfolgt bei Quiesce-fähigem Zustand oder mit klar
versioniertem Konsistenzpunkt. Kein Backup wird unverschlüsselt im Web- oder App-Verzeichnis
abgelegt. Offsite-Kopie ist betriebliche Empfehlung, aber kein Pflicht-Cloudanbieter.

Backup-Retention ist kurz und begründet. Jede Kopie wird nach festem Alter und insbesondere
vor dem Sechsmonatsende der enthaltenen Rohdaten entfernt. Die Restore-Routine blockiert
abgelaufene Rohdaten vor Appfreigabe.

## Restore

Nur auf sauberer, isolierter Zielinstallation. `restore.sh` verlangt explizites Ziel,
Bestätigung, erwartete Version, freie Kapazität und Hash/Schlüsselprüfung. Nie über eine
laufende Produktiv-DB oder aktiven Upload-Storage blind schreiben. Ablauf: Dienst/Proxy
anhalten, Validieren, Datenbank neu importieren, Storage verschlüsselt entpacken,
Data-Protection-Keys setzen, Retention-Purge/Migration ausführen, Integritäts-/Zugriffsprüfung,
dann Dienst/Readiness und erst zuletzt Nginx-Freigabe. Erfolgskriterien und Rollback werden
im Test protokolliert.

## Incident- und Recovery-Ablauf

1. Erkennen, Triage, Korrelations-ID und Zeit erfassen.
2. Exposition eindämmen: Nginx/Service sperren, Kompromiss verdächtigen Account deaktivieren,
   Netzwerk/SSH-Zugriffe prüfen.
3. Beweise sichern; keine Secrets/Dateien in Tickets kopieren.
4. Ursache beheben, Abhängigkeiten prüfen, Passkeys/Sessions/Secrets bei Bedarf rotieren.
5. Aus bekannt gutem Release/Backup wiederherstellen, Retention anwenden.
6. Abnahme, Monitoring und Datenschutz-/Sicherheitsmeldung nach betrieblicher Vorgabe.

## Updates und Notfall-Rollback

Release-Version, Datenbankschema, kryptografische Schlüssel und Backups werden gemeinsam
kompatibel behandelt. Update stoppt bei fehlgeschlagenem Backup, Hash, Migration oder Health.
Rollback auf ältere App ist nur mit kompatiblem Schema gestattet; Datenbank-Rollback darf nie
abgelaufene Daten wieder publizieren. Wartungsmodus verhindert parallele Schreibzugriffe.

## Betriebsverantwortungen

RACI wird vor Phase 16 benannt: Plattformbetrieb (OS/Runtime/Proxy), Datenbankbetrieb,
Anwendungssupport, Security/Incident, Datenschutz/Retention und Administratoren.
Vier-Augen-Prinzip gilt für Recovery, Kontowiederherstellung, Backup-Entfernung und
Produktionsfreigabe soweit organisatorisch möglich.

