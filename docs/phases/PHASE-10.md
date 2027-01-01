# PHASE 10 – Audit-Logging

## Ziel

Sicherheitsrelevante und administrative Aktionen unveränderlich, redigiert und korrelierbar
protokollieren, ohne Secrets oder Dateiinhalte.

## Bindende Entscheidungen

- Aufbewahrung: 36 Monate.
- Exportformate: CSV und JSON.
- ADMIN-only Ansicht und Exporte.
- Kein frei strukturierter, unsanitierter Kontext.

## Anforderungen

Append-only Auditmodell, Actor/Ziel/Aktion/Outcome/Zeit/Korrelation, Events für Login, MFA,
Invite, Gruppenzuordnung, Umfrageerzeugung, Snapshot-Aufnahme, Meldung/Download,
Publikation, Einstellungen und Löschung; Admin-Ansicht und Exporteinschränkung.

## Voraussetzungen / Abhängigkeiten

04–09; Feldkatalog, Auditaufbewahrung, Administratorzugriff und Exportformat entschieden.

## Arbeitsschritte

1. Audit-Port/Record und central event creation mit Redaction.
2. Transaktionale Infrastruktur und fehlertolerante Auswertung fachlicher Mutationen.
3. Identity-/Authorization-/Retention-/Upload-Events integrieren.
4. Adminfilter, Paginierung und Berechtigungsprüfung.
5. Betriebs-/Manipulationshinweis und Monitoring integrieren.

## Betroffene Projekte / Dateien

Domain/Application Audit, Infrastructure EF/Identity/Logging, Web Admin-Seite, Migrationen,
Tests und Dokumentation.

## Sicherheitsanforderungen

No sensitive values, minimale personenbezogene Daten, Append-only DB-Rechte soweit möglich,
Integrity Hash optional dokumentiert, XSS-sichere Darstellung, ADMIN-only.

## Tests

Jedes Security-Event, Role-/Owner-Negativ, Redaction von Tokens/Passwords/Files/PII,
Transaktionsrollback, fehlender Actor, Pagination und UTC-Reihenfolge.

## Akzeptanzkriterien / Definition of Done

Definierte Ereignismatrix ist vollständig und Tests beweisen fehlende Geheimnisse; Audit
ist nur berechtigten Admins sichtbar und regelmäßig lösch-/aufbewahrbar.

## Risiken

Logvolumen/PII, Übertragungsverlust, falsche Sicherheit durch manipulierbare DB-Audits.
**Komplexität: L.**
