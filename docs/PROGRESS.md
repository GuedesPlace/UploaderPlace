# Projektfortschritt

Zulässige Status: `NOT_STARTED`, `IN_PROGRESS`, `BLOCKED`, `COMPLETED`.

| Phase | Status | Beginn | Abschluss | Ergebnis | Offene Punkte | Teststatus |
|---|---|---:|---:|---|---|---|
| 00 – Masterplan und Architektur | COMPLETED | 2026-12-21 | 2026-12-21 | Planungsdokumente, 18 Phasenspezifikationen (inklusive 03A-Catch-up) und Entscheidungsregister erstellt und geprüft. | 10 Entscheidungen vor Umsetzung; siehe DECISIONS.md | Dokumentationsprüfung erfolgreich; kein Anwendungscode/keine Tests vorgesehen |
| 01 – Solution und Projektstruktur | COMPLETED | 2026-12-21 | 2026-12-21 | .NET-10-Solution mit vier modularen src-Projekten, zwei Testprojekten, zentraler Paketverwaltung, Architekturtests und Web-Smoketest erstellt. | PR gegen `develop` manuell öffnen: https://github.com/GuedesPlace/UploaderPlace/pull/new/feature/phase-01-solution (lokales `gh` und PR-Erstellungswerkzeug nicht verfügbar). | `dotnet restore Meldeplattform.slnx`, `dotnet build Meldeplattform.slnx --configuration Release --no-restore` und `dotnet test Meldeplattform.slnx --configuration Release --no-build`: erfolgreich, 5 Tests; Gitleaks OSS: keine Leaks |
| 02 – Datenbank und EF Core | COMPLETED | 2026-12-21 | 2026-12-21 | Domain-/Application-Kernmodell, EF-Core/PostgreSQL-Persistenz, Initialmigration, separate Migration-/Runtime-Konfiguration, PostgreSQL-Integrationtests und reproduzierbares Entwickler-Provisionierungsskript umgesetzt. | Keine offenen Punkte für die Phase; lokale PostgreSQL 16-Integration erfolgreich, GitHub-Actions-PostgreSQL-Service ergänzt. | `dotnet restore Meldeplattform.slnx`, `dotnet build Meldeplattform.slnx --configuration Release --no-restore`, `dotnet test Meldeplattform.slnx --configuration Release --no-build` mit lokaler PostgreSQL-Verbindung und Gitleaks: erfolgreich; Entwickler-Skript prüft Erst-/Wiederholungslauf und Least Privilege; 10 Tests gesamt (7 Unit, 3 Integration) |
| 03 – Identity | COMPLETED | 2026-12-22 | 2026-12-23 | Lokale Identity auf PostgreSQL, sichere Cookies und Login/Logout wurden umgesetzt; kritische Security-Fixes gegen Login-Enumeration und Bootstrap-Admin-Deadlock ergänzt. | Kein MFA-/Rollen-Produktivpfad vor Phase 4/5. | `dotnet build Meldeplattform.slnx --configuration Release`, `dotnet test Meldeplattform.slnx --configuration Release` mit lokaler PostgreSQL-16-Testdatenbank: erfolgreich, 17 Tests gesamt (11 Unit, 6 Integration); Gitleaks: keine Leaks; NuGet Vulnerability Check: keine verwundbaren Pakete |
| 03A – Catch-up Gruppen/Umfragen | COMPLETED | 2026-12-23 | 2026-12-23 | Gruppen, Mitgliedschaften, Umfragen, Teilnehmer-Snapshots, Einladungsgruppen und migrationssichere Umfragebindungen wurden implementiert; `ResultRecipient` wurde entfernt. | Keine offenen Punkte für die Phase. | `dotnet test Meldeplattform.slnx --configuration Release` mit lokaler PostgreSQL-16-Testdatenbank: erfolgreich, 21 Tests gesamt (14 Unit, 7 Integration); PostgreSQL-Migration Up/Down und Snapshot-/Resultatsichtbarkeit geprüft. |
| 04 – Rollen und Berechtigungen | COMPLETED | 2026-12-23 | 2026-12-23 | Zentrale Rollen-/Policy-Konstanten, aktive Konto-/MFA-Guards, Resource-Based Authorization-Handler, Blazor-/Endpunktabsicherung und Policy-Matrix implementiert. | Keine offenen Punkte für die Phase. | `dotnet build Meldeplattform.slnx --configuration Release --no-restore`: erfolgreich; `dotnet test Meldeplattform.slnx --configuration Release --no-restore`: 28 Tests erfolgreich (20 Unit, 8 Integration); PostgreSQL-Integration mit lokaler dev.env-Testdatenbank erfolgreich: 8/8; Gitleaks OSS: keine Leaks; `dotnet list ... --vulnerable --include-transitive`: keine verwundbaren Pakete |
| 05 – MFA und Passkeys | BLOCKED | 2026-12-23 | – | Passkey-/TOTP-/Recovery-Endpunkte inklusive Rate-Limiting, Passkey-Limit, Session-Timeout-Konfiguration, stricte Cookie-Policies, Security-Stamp-Revalidierung und UI-Validierung sind umgesetzt. | Echte Browser-WebAuthn-E2E-Verifikation und der vollständige administrative Vier-Augen-Recovery-Prozess fehlen weiterhin. | Clean-Build und Enforce-Code-Style-Build erfolgreich; `dotnet test` mit lokaler PostgreSQL-16-Testdatenbank: 22 Unit- und 10 Integrationstests erfolgreich; Gitleaks OSS: keine Leaks; `dotnet list ... --vulnerable --include-transitive`: keine verwundbaren Pakete |
| 06 – Benutzerregistrierung und Profile | COMPLETED | 2026-12-23 | 2026-12-23 | Sichere Einladungs-, Aktivierungs-, Profil-, Passwort-/MFA-Reset-, Sperrungs- und Reaktivierungsabläufe auf Branch `feature/phase-06-benutzerprofile` umgesetzt. Kein öffentlicher Registrierungspfad. Profilumfang: `UserName`, `Email`, optionales `PhoneNumber`. | Bekannter Phase-05-BLOCKED-Restpunkt: Browser-WebAuthn-E2E und vollständiger Vier-Augen-Recovery-Prozess bleiben offen und werden nicht stillschweigend als abgeschlossen gewertet. | Release-Build erfolgreich; Unit-Tests 23/23; Integration-/Web-Smoke-Tests 11/11; lokale PostgreSQL-Integration erfolgreich; Gitleaks keine Leaks; NuGet Vulnerability Check keine verwundbaren Pakete |
| 07 – Meldungen und Dateiupload | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 08 – Resultatverwaltung | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 09 – Automatische Datenlöschung | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 10 – Audit-Logging | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 11 – Blazor und Fluent UI | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 12 – Linux-Installation | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 13 – Nginx, systemd und TLS | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 14 – Backup und Restore | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 15 – Tests und Sicherheitsprüfung | NOT_STARTED | – | – | – | – | nicht ausgeführt |
| 16 – Produktives Deployment und Abnahme | NOT_STARTED | – | – | – | – | nicht ausgeführt |

## Änderungsregel

Bei Phasenbeginn wird ausschließlich diese Phase auf `IN_PROGRESS`, Beginn und Auftrag
eingetragen. Bei Blockade wird Ursache, Eigentümer, Auswirkung und nächste Aktion in
„Offene Punkte“ dokumentiert. Abschluss verlangt `COMPLETED`, Abschlussdatum, konkretes
Ergebnis, Teststatus mit Befehlen/Ergebnis und relevante Commit-/Build-Referenz. Nach jeder
Phase ist zu stoppen und auf ausdrückliche Freigabe der nächsten zu warten.
