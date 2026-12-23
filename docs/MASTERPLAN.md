# MASTERPLAN – Sichere Meldeplattform

## 1. Zweck und Geltungsbereich

Dieser Masterplan ist die verbindliche, noch nicht implementierende Spezifikation für die
native Linux-Webplattform „Meldeplattform“. Nach Phase 00 dürfen Code, Skripte und
Konfiguration ausschließlich auf Grundlage dieses Plans entstehen. Jede Abweichung muss
vor der Umsetzung in [`DECISIONS.md`](DECISIONS.md) festgehalten werden.

Die Plattform ermöglicht registrierten MELDERN das Erfassen von Meldungen und den
Upload lokaler Dateien. ADMINs verwalten Konten, Gruppen, Umfragen, Meldungen,
Resultate und den Betrieb. Öffentliche Selbstregistrierung, externe Identitätsanbieter
und Cloud-Speicher sind ausgeschlossen.

## 2. Verbindlicher Technologiestack

| Bereich | Entscheidung |
|---|---|
| Betrieb | Debian Stable oder Ubuntu Server LTS, direkt installiert; keine Container |
| Sprache / Runtime | C# auf .NET 10 LTS |
| Web | ASP.NET Core, Kestrel, Blazor Web App mit Interactive Server |
| UI | offizielle Microsoft Fluent UI Blazor Bibliothek |
| Identität | ASP.NET Core Identity, vollständig lokal |
| MFA | Passkey/WebAuthn/FIDO2 mit Benutzerverifikation; alternativ Passwort + TOTP |
| Datenbank | PostgreSQL, EF Core |
| Dateien | lokales Dateisystem außerhalb des Web-Roots |
| Proxy / TLS | Nginx, HTTPS, optional Let's Encrypt oder interne Zertifikate |
| Dienst | systemd |
| Logging | `Microsoft.Extensions.Logging`, Ausgabe in journald |
| Hintergrundarbeit | `BackgroundService` |
| Tests | xUnit |

### Fluent-UI-Feststellung

`FluentV9` bezeichnet nicht eine eigenständige verfügbare Blazor-Paketversion. Fluent UI
v9 ist die Bezeichnung der React-Komponentenlinie. Für Blazor wird das aktuelle stabile
offizielle Paket `Microsoft.FluentUI.AspNetCore.Components` in Version **5.1.0**
geplant. Diese Version veröffentlicht ein `net10.0`-Ziel und ist mit .NET 10 kompatibel.
Vor Phase 11 ist die Versionsauswahl erneut gegen die offizielle NuGet-Veröffentlichung
zu prüfen; Aktualisierung statt Erfindung weiterer Versionsnummern ist Pflicht. Die
Bibliothek wird als einzige Komponentenbibliothek eingesetzt und mit V9-nahem Fluent
Design genutzt. Bootstrap, MudBlazor oder Radzen sind verboten.

Prüfquellen der Planung: [offizielles Fluent-UI-Blazor-Repository](https://github.com/microsoft/fluentui-blazor),
[NuGet-Paket](https://www.nuget.org/packages/Microsoft.FluentUI.AspNetCore.Components)
und [Microsoft-Dokumentation zu ASP.NET Core Identity und Passkeys](https://learn.microsoft.com/aspnet/core/security/authentication/passkeys/).

## 3. Architektur

Ein modularer Monolith trennt Abhängigkeiten in Domain, Application, Infrastructure und
Web. Domain enthält Entitäten und Regeln; Application Use Cases, Ports und Policies;
Infrastructure PostgreSQL, Dateisystem, Identity-Stores und externe Systemintegration;
Web Blazor-Seiten, Endpunkte, Authentifizierung und Komposition. Details:
[`ARCHITECTURE.md`](ARCHITECTURE.md).

Geplante Zielstruktur:

```text
src/
  Meldeplattform.Domain/
  Meldeplattform.Application/
  Meldeplattform.Infrastructure/
  Meldeplattform.Web/
tests/
  Meldeplattform.UnitTests/
  Meldeplattform.IntegrationTests/
docs/
deploy/linux/
```

## 4. Sicherheitsgrundsätze

Standardmäßig verweigern, nur serverseitig autorisieren, Daten minimieren, Secrets nicht
in Git, sichere Identitäts- und Uploadpfade verwenden, alle Sicherheitsereignisse
auditieren, Löschung erzwingen und Wiederherstellung regelmäßig testen. Identity-Policies
und Resource-Based Authorization schützen jeden Use Case; UI-Verbergung ist nie
hinreichend. MFA ist für alle freigeschalteten Benutzer verpflichtend.

Ein Passkey mit Benutzerverifikation ist ein vollständiger, phishingresistenter
Anmeldepfad. Der andere unterstützte Pfad ist Passwort plus TOTP. Passkeys gelten deshalb
nicht als zusätzlicher, umgehbarer Schritt. Recovery Codes lösen keine Sitzung allein
aus und ersetzen die MFA-Einrichtung nicht.

## 5. Funktionale Bereiche

- Admin-geführtes Einladen, Aktivieren und Deaktivieren von MELDERN; keine offene
  Selbstregistrierung.
- MELDER können in mehreren Gruppen sein; bei jeder Einladung wird mindestens eine Gruppe
  ausgewählt. Gruppen dürfen initial leer sein.
- Umfragen werden durch ADMINs aus genau einer Gruppe erzeugt und sind `Open` oder `Closed`.
- Bei Umfrageerstellung wird aus den aktiven Gruppenmitgliedern ein Teilnehmer-Snapshot
  erzeugt; spätere Gruppenänderungen verändern diesen Snapshot nicht.
- MELDER verwalten nur ihr Profil und ihre Meldungen; ADMIN hat die ausdrücklich
  aufgeführten administrativen Rechte.
- Meldungen gehören genau einer Umfrage und haben `Created`, `Uploaded`, `Processing`,
  `Completed`, `Expired`.
- Uploads besitzen Metadaten, sichere zufällige IDs, Typ-/Größenprüfung, Quarantäne und
  autorisierten Download außerhalb des Web-Roots.
- Resultate haben `Draft`, `ReadyForPublication`, `Published`, `Withdrawn`, gehören genau
  einer Umfrage und werden nur veröffentlichten Teilnehmern dieser Umfrage gezeigt.
- `ExpiresAt = Uploadzeit + 6 Kalendermonate` in UTC; abgelaufene Daten werden ungeachtet
  des Worker-Laufs sofort unzugänglich.
- Idempotente Löschung umfasst Dateien, Metadaten, temporäre Dateien und rotierte Backups.

### Visuelles Datenmodell (fachliche Kernbeziehungen)

```mermaid
erDiagram
    APPLICATION_USER ||--o{ REPORTER_GROUP_MEMBERSHIP : member_of
    REPORTER_GROUP ||--o{ REPORTER_GROUP_MEMBERSHIP : includes
    REPORTER_GROUP ||--o{ SURVEY : owns
    SURVEY ||--o{ SURVEY_PARTICIPANT : snapshots
    APPLICATION_USER ||--o{ SURVEY_PARTICIPANT : participates
    SURVEY ||--o{ REPORT : contains
    APPLICATION_USER ||--o{ REPORT : owns
    REPORT ||--o{ UPLOADED_FILE : stores
    SURVEY ||--o{ RESULT : publishes
```

Invarianten:

- Bei Einladung wird mindestens eine Gruppe gewählt.
- Eine Umfrage gehört genau einer Gruppe.
- Teilnehmer einer Umfrage werden als Snapshot gespeichert und nicht dynamisch aus späteren
  Gruppenänderungen berechnet.
- Pro Umfrage hat ein MELDER maximal eine Meldung.
- Resultate sind umfragegebunden und nur für veröffentlichte Zustände plus Teilnehmer-Snapshot
  sichtbar.

## 6. Phasenübersicht

| Phase | Ziel | Primäre Abhängigkeit | Ausgangsstatus |
|---|---|---|---|
| 00 | Vollständiger Plan | keine | COMPLETE-Planung |
| 01 | Solution und Projekte | 00 | NOT_STARTED |
| 02 | Datenmodell / EF Core | 01 | NOT_STARTED |
| 03 | Identity | 02 | NOT_STARTED |
| 03A | Catch-up Gruppen/Umfragen | 03 | NOT_STARTED |
| 04 | Rollen und Policies | 03A | NOT_STARTED |
| 05 | MFA und Passkeys | 04 | NOT_STARTED |
| 06 | Benutzerabläufe / Profile | 05 | NOT_STARTED |
| 07 | Meldungen / Upload | 04, 06, 03A | NOT_STARTED |
| 08 | Resultate | 04, 07 | NOT_STARTED |
| 09 | Retention | 07 | NOT_STARTED |
| 10 | Audit | 04, 06–09 | NOT_STARTED |
| 11 | Fluent-UI-Oberfläche | 03–10 | NOT_STARTED |
| 12 | Linux-Installationspaket | 01–11 | NOT_STARTED |
| 13 | Nginx / systemd / TLS | 12 | NOT_STARTED |
| 14 | Backup / Restore | 02, 09, 12 | NOT_STARTED |
| 15 | Tests / Security Review | 01–14 | NOT_STARTED |
| 16 | Produktivdeployment / Abnahme | 15 | NOT_STARTED |

Die vollständigen, einzeln beauftragbaren Spezifikationen stehen in [`phases/`](phases/).
`PHASE-00` ist die einzige in diesem Auftrag durchgeführte Phase.

## 7. Abhängigkeiten und Meilensteine

Kritischer Pfad: **00 → 01 → 02 → 03 → 03A → 04 → 05 → 06 → 07 → 08 → 09/10 → 11 → 12 →
13 → 14 → 15 → 16**. Phase 10 und 14 können parallel mit geeigneten Vorgängern geplant,
aber niemals gleichzeitig umgesetzt werden. Eine Phase ist erst nach build, Tests,
Dokumentation, Fortschrittsaktualisierung und Freigabe abgeschlossen.

Meilensteine:

1. M1/Authentifizierung nach 05: lokale, MFA-gebundene Anmeldung.
2. M2/Fachkern nach 10: Meldung, Upload, Resultat, Retention und Audit.
3. M3/Produktionsbereitschaft nach 14: UI, native Installation, Proxy und Wiederherstellung.
4. M4/Abnahme nach 16: bewiesene Sicherheits-, Betriebs- und Restore-Fähigkeit.

## 8. Verbindliche Umsetzungsregeln

1. Vor jeder Implementierung sind Masterplan, betroffene Fachpläne und Phasendatei zu lesen.
2. Genau eine Phase darf gleichzeitig umgesetzt werden.
3. Eine Phase beginnt erst nach erfüllten Voraussetzungen und explizitem Auftrag.
4. Nach jeder Phase wird das Projekt kompiliert und getestet.
5. Fehler werden dokumentiert, korrigiert oder als Blocker mit Eigentümer und Nächster Schritt festgehalten.
6. Architekturänderungen werden in `DECISIONS.md` dokumentiert.
7. `PROGRESS.md` wird bei Beginn und Abschluss aktualisiert.
8. Sicherheitsanforderungen dürfen nicht zugunsten der Geschwindigkeit reduziert werden.
9. Fehlende Werkzeuge und nicht ausgeführte Tests sind ausdrücklich zu melden.
10. Nach Abschluss einer Phase stoppt Copilot und wartet auf den nächsten Auftrag.

Zusätzlich sind kleine, rückverfolgbare Commits, keine erfundenen Paketversionen,
keine destruktiven Deployment-Skripte ohne explizite Schutzprüfung und verpflichtende
Security-/Secret-Scans vor Freigaben einzuhalten.

## 9. Qualität, Nachweise und Definition of Done

Jede Phase verlangt relevante Unit- und Integrationstests, sichere Fehlerpfade, Dokumentation,
Review der Abhängigkeiten, keine Blocker und einen nachvollziehbaren Akzeptanznachweis.
Bei nicht-umsetzbaren Werkzeugtests gilt `BLOCKED`, nie stillschweigendes Überspringen.

## 10. Projektstatus

PHASE 00 ist abgeschlossen, sobald alle acht Fachpläne, alle 18 Phasendateien und
`PROGRESS.md` vorhanden, quergelesen und gegen die Anforderungen geprüft sind. Sämtliche
Implementierungsphasen bleiben `NOT_STARTED`. Aktueller Stand: [`PROGRESS.md`](PROGRESS.md).
