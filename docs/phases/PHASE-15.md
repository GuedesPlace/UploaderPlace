# PHASE 15 – Automatisierte Tests und Sicherheitsprüfung

## Ziel

Gesamtsystem automatisiert prüfen, Risiko im Auth-/Upload-/Authorization-/Retention-/
Deployment-Pfad reduzieren und Restrisiken bewerten.

## Anforderungen

xUnit Unit-/Integrationstests, PostgreSQL-Migrations-/E2E-Tests, Architektur, Security
Header, Secret-/Dependency-/SAST/CodeQL, Accessibility-basierte UI-Prüfung, Threat-Model und
Penetrationstest. Fehlende Werkzeuge werden als Blocker dokumentiert.

## Voraussetzungen / Abhängigkeiten

01–14; reproduzierbare Testumgebung, sichere Testdaten, Release-Kandidat und CI.

## Arbeitsschritte

1. Testlücken gegen Phasen-Akzeptanzkriterien kartieren.
2. CI Build/Unit/Integration/Security/Artifact Gates festschreiben.
3. Negative IDOR/MFA/Invite/Group/Survey/Upload/Retention/Restore- und
   Concurrency-Szenarien.
4. Abhängigkeits-/Secret-/CodeQL-/Dynamic-/TLS-/Header-/Deploymentchecks ausführen.
5. Findings bewerten; fixen oder mit dokumentierter, terminiert übernommener Ausnahme
   behandeln; Retest.

## Betroffene Projekte / Dateien

Unit-/Integrationstests, CI-Dateien nur sofern Repo dafür vorgesehen, `.github`-Security-
Konfiguration nach Genehmigung, Testfixtures, SECURITY/DECISIONS/PROGRESS.

## Sicherheitsanforderungen

Keine echten Daten/Secrets in Fixtures, Malwarefixtures ungefährlich, Testlogs redigieren,
Pentest nur gegen isolierte freigegebene Instanz, Findings nicht im Produktionslog.

## Tests

Gesamte Matrix; Coverage als Signal, nicht Zielersatz; Mutation/Propertytests optional nach
Risiko. Deployment Smoke, Crash/Recovery und Restore werden wiederholt.

## Akzeptanzkriterien / Definition of Done

Keine offenen kritischen/hohen sicherheitsrelevanten Findings; alle Phasen-DoD geprüft;
bekannte mittlere/niedrige Risiken bewertet; Release artefakt/hash und Testbericht vorhanden.

## Risiken

False confidence, unzureichende E2E-Umgebung, Scannerblindheit. **Komplexität: XL.**
