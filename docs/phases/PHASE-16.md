# PHASE 16 – Produktives Deployment und Abnahme

## Ziel

Freigegebenen Release reproduzierbar auf Produktionsserver installieren, gegen Risiken
abnehmen und verantworteten Betrieb übergeben, danach stoppen und Ergebnis melden.

## Anforderungen

Maintenance-/Go-Live-Plan, Backup, OS/.NET/PostgreSQL/Nginx/systemd/TLS, DNS/Firewall,
Migration, Smoke, Monitoring, Admin-Bootstrap, MFA, Restore-Nachweis, Rollback und formale
Abnahme.

## Voraussetzungen / Abhängigkeiten

00–15 `COMPLETED`; Zielserver, DNS/TLS, Backupziele, Betreiber/RACI, RPO/RTO, Freigabe
und Wartungsfenster; kritische Securityfindings geschlossen.

## Arbeitsschritte

1. Produktionsvorprüfung: OS, Pakete, Rechte, Zeit, Firewall/SSH, Ressourcen.
2. Finalen Artifact-/Migration-/Backup-/Rollbackplan vergleichen.
3. Install/Update ausführen, TLS/Service/Health/Retention/Logs verifizieren.
4. Sicheren ersten ADMIN einrichten, Passkey/MFA/Recovery und Zugang übergeben.
5. Melder-Upload→Download, Resultatfreigabe, Expiry-/Monitoring-/Backup smoke testen.
6. Abnahme, Betriebsübergabe, nichtkritische Restpunkte terminieren.

## Betroffene Projekte / Dateien

Keine ad-hoc-Produktivänderung; `deploy/linux/*`, Web-Artefakt und Migrationsbundle,
DEPLOYMENT/OPERATIONS/PROGRESS/DECISIONS. Hotfix nur als neue kontrollierte Phase.

## Sicherheitsanforderungen

Four-eyes, keine ad-hoc Secrets, minimale exposing surface, Produktionsdaten nicht in
Testlogs, Sitzungen/Keys rotieren wenn exponiert, Rollback und Incidentkontakt bereit.

## Tests

Alle Release-Smokes und TLS/Header/Permission/Health, Auth-MFA, IDOR, Virus-/Typupload,
Resultat, Retention-Query, Backup-/Restore-Arbeitsfähigkeit, Monitoring-Alarm.

## Akzeptanzkriterien / Definition of Done

Kunde/Betrieb akzeptiert dokumentierte Checkliste; produktiver Dienst über HTTPS stabil;
Backups/Restore überwacht; kein offener Blocker; PHASE 16 Progress und Übergabe abgeschlossen.

## Risiken

Produktionskonfigurationsdrift, DNS/TLS, Datenverlust, menschlicher Fehler im Cutover.
**Komplexität: XL.**
