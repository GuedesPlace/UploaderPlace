# Architekturentscheidungen

Dieses Register dokumentiert jede bindende Architekturentscheidung. Neue Einträge verwenden
ID, Datum, Status, Kontext, Entscheidung, Konsequenzen und geprüfte Alternativen.

## ADR-001 – Modularer Monolith

**Entschieden:** Projektgrenzen Domain/Application/Infrastructure/Web in einer
Deployment-Einheit. **Begründung:** geringe Betriebs- und Transaktionskomplexität auf einem
Linux-Server. **Alternative:** Microservices (verworfener hoher Betriebsaufwand). **Folge:**
Projektabhängigkeiten und Modulgrenzen werden durch Tests überwacht.

## ADR-002 – Blazor Web App, Interactive Server

Serverseitige Interaktivität hält Fach- und Autorisierungslogik auf dem Server und vermeidet
eine separate öffentlich erreichbare SPA/API. **Alternativen:** WebAssembly (größere
Client-Vertrauensfläche, Offline-State), klassische MVC (mehrfaches UI-Modell). **Folge:**
Persistent WebSocket/HTTP-Verbindung, Circuit-Timeout und Lasttests sind erforderlich.

## ADR-003 – Microsoft Fluent UI Blazor

`Microsoft.FluentUI.AspNetCore.Components` 5.1.0 ist für Phase 11 geplant, weil sein
stabiler NuGet-Release ein `net10.0`-Asset besitzt. `FluentV9` ist keine Blazor-Paketversion;
es bezeichnet insbesondere die React-v9-Linie. Deshalb wird die aktuelle stabile Microsoft
Fluent UI Blazor Bibliothek statt eines erfundenen `FluentV9`-Pakets genutzt. Vor Umsetzung
wird NuGet erneut geprüft. Alternativ: Web Components direkt (mehr Integrationsaufwand) oder
andere UI-Bibliotheken (verbindlich ausgeschlossen).

Quellenstand 2026-12-21: <https://www.nuget.org/packages/Microsoft.FluentUI.AspNetCore.Components>
und <https://github.com/microsoft/fluentui-blazor>.

## ADR-004 – Lokales ASP.NET Core Identity

Keine externe Authentifizierung. Identity nutzt PostgreSQL/EF. **Konsequenz:** lokaler
Identity-Betrieb, sichere Token-, Key- und Recovery-Prozesse werden Teil des Produkts.
**Alternative:** externe IdP, explizit ausgeschlossen.

## ADR-005 – Zwei MFA-Pfade

Bevorzugter Pfad: Passkey mit Benutzerverifikation. Vollwertiger Alternativpfad:
Passwort plus TOTP. Recovery Codes starten nur sichere Wiederherstellung. **Grund:** .NET
10 implementiert Passkeys als primäre Authentisierung und nicht als Identity-2FA-Claim nach
beliebiger Konvention. Deshalb darf der Passkeypfad nicht künstlich zusätzlich TOTP
fordern, und Recovery darf kein direkter Dritter Pfad werden.

## ADR-006 – PostgreSQL und lokale Dateien

Metadaten in PostgreSQL, Binaries außerhalb des Webroots auf dem lokalen Dateisystem.
Storage-Port ermöglicht späteren Austausch. **Alternative:** BLOBs in DB
(größere/teure DB-Backups) oder Cloud (ausgeschlossen). Dateien erfordern getrennte
Konsistenz-, Backup- und Löschlogik.

## ADR-007 – Kalenderbasierte Retention

Upload + sechs Kalendermonate ist die bindende maximale Lebenszeit. Ablauf ist unabhängig
von Worker-Lauf eine Zugriffsinvariante. **Alternative:** 180 Tage (nicht deckungsgleich mit
Kalendermonaten) verworfen. **Folge:** Monate und Backup-/Restore-Vorbereitung testen.

## ADR-008 – Keine Container

Direktes OS-Deployment, systemd/Nginx/PostgreSQL lokal. **Begründung:** verbindliche
Betriebsanforderung und einfache Linux-Administration. **Alternative:** Container ausgeschlossen.

## ADR-009 – Secure-by-default Deployment

Idempotente, nicht-destruktive Skripte, Dienstbenutzer, Daten-/Key-Verzeichnis mit
Minimalrechten, Loopback-Kestrel und geschütztes Secret-Handling. **Konsequenz:** Installation
ist als Teil jeder funktionalen Abnahme prüfbar.

## ADR-010 – Audit Append-only, redigiert

Mutationstransaktionen erzeugen redigierte Auditereignisse. Logtexte dürfen keine Secrets
oder Uploadinhalte enthalten. Eine Datenbank-Hashkette ist optional; sie ersetzt keine
extern gesicherte Logablage.

## ADR-011 – SourceLink für SHA-256-Repositories deaktiviert

**Entschieden:** `EnableSourceLink` und `PublishRepositoryUrl` bleiben in
`Directory.Build.props` deaktiviert. **Kontext:** Das Repository verwendet
SHA-256-Object-IDs (64 Zeichen), während das vorhandene Microsoft.SourceLink-GitHub-Target
commithashspezifisch eine 40-Zeichen-SHA-1-Annahme trifft. **Alternative:** SourceLink
aktivieren und eine künstliche SHA-1-Konvention erzwingen (verworfen). **Folge:** Release-
Builds bleiben unabhängig von Quellcode-Metadaten; zukünftige Toolketten müssen SHA-256-
kompatibles SourceLink und deterministische Revision-Metadaten ausdrücklich prüfen.

## ADR-012 – EF Core und PostgreSQL in der Infrastructure

**Entschieden:** Npgsql + EF Core 10 bilden den einzigen relationalen Datenzugriff.
**Begründung:** Das Technologiegerüst verlangt PostgreSQL, EF-Migrationen und
provider-spezifische Semantik. Domain und Application bleiben frameworkfrei; die
Provider-Abhängigkeit liegt ausschließlich in Infrastructure.
**Alternative:** PostgreSQL direkt via Npgsql oder ein alternatives ORM (verworfen wegen
fehlender Migration- und Modellierungsintegration).
**Folge:** CI verwendet einen PostgreSQL-Service für Migration und Integrationstests.
Produktcontainer werden nicht eingeführt. Laufzeit- und Migrationverbindungen bleiben
separat konfiguriert. Referenzbeziehungen bleiben standardmäßig auf `DeleteBehavior.Restrict`,
damit Löschungen keine unbeabsichtigten Kaskaden bei sicherheitsrelevanten Daten (z. B.
Empfängerzuordnungen und Upload-Metadaten) auslösen.

## ADR-013 – Lokale Identity mit Passkey-Schema Version 3

**Entschieden:** Phase 3 verwendet einen GUID-basierten `ApplicationUser` mit dem
PostgreSQL-Identity-Store, `IdentitySchemaVersions.Version3`, `SignInManager`,
Security-Stamp-Revalidation und persistenten Data-Protection-Schlüsseln.
**Begründung:** Diese Konfiguration bildet die lokale .NET-10-Identity mit Vorbereitungs-
unterstützung für Passkeys ab, ohne Rollen, MFA oder Freischaltung vorzuwegnehmen.
**Alternativen:** Externe IdPs oder Identity-Tabellen außerhalb von EF (verworfener
Verstoß gegen lokale Identität bzw. Migration-/Store-Integration).
**Folge:** Der Bootstrap-Admin wird nur über explizite Konfiguration und ein externes
Einmal-Secret erstellt und erhält `EmailConfirmed=true` sowie `IsActive=true`, damit kein
Deadlock mit `RequireConfirmedAccount` entsteht. Rollen- und MFA-Pflichten werden erst
nach Abschluss von Phase 4 bzw. Phase 5 produktiv freigeschaltet.

## ADR-014 – DB-unabhängige Standard-Testausführung

**Entschieden:** Die Standard-Testausführung (`dotnet test` ohne spezielle
Umgebungskonfiguration) läuft ohne obligatorisches Datenbank-Backend. Web-/Smoke-Tests
mocken Identity-Sign-In und deaktivieren den Bootstrap-Seedpfad. PostgreSQL-Integrationstests
bleiben als optionale, umgebungsabhängige Verifikation erhalten und werden nur ausgeführt,
wenn `MELDEPLATTFORM_TEST_CONNECTION` gesetzt ist und eine Verbindung tatsächlich verfügbar ist.
**Begründung:** Das entkoppelt die Basistestausführung von flüchtiger CI-/Runner-DB-Infrastruktur
und verhindert falsch-negative Pipelinefehler durch nicht verfügbare oder anders konfigurierte
Datenbankdienste.
**Alternative:** Alle Integrationstests weiterhin zwingend gegen eine live PostgreSQL-Instanz
ausführen (verworfen wegen erhöhter Fragilität und Infrastrukturkopplung).
**Folge:** DB-spezifische Semantik wird weiterhin explizit in PostgreSQL-Integrationstests
abgedeckt, aber nicht mehr als harte Voraussetzung für jeden Testlauf.

## ADR-015 – Gruppenbasierte Umfragen mit Teilnehmer-Snapshot

**Entschieden:** Umfragen werden gruppenbasiert erstellt. Eine Umfrage gehört genau einer
`ReporterGroup`. Bei Erzeugung wird aus aktiven Gruppenmitgliedern ein
`SurveyParticipant`-Snapshot gebildet. Spätere Änderungen an Gruppenmitgliedschaften
ändern bestehende Umfrageteilnahmen nicht automatisch.
**Begründung:** Das trennt organisatorische Gruppierung von der revisionssicheren
Teilnahmeentscheidung einer konkreten Umfrage. Zusätzlich werden Berechtigungen bei
Meldungen und Resultaten stabil und auditierbar.
**Alternative 1:** Dynamische Berechnung der Teilnehmer aus aktueller Gruppenzuordnung
(verworfen wegen rückwirkender, schwer nachvollziehbarer Berechtigungsänderungen).
**Alternative 2:** Direkte Melder-Umfrage-Zuordnung ohne Gruppen (verworfen, da
Anforderung explizit gruppenbasiert ist).
**Folge:** Einladungen erzwingen mindestens eine Gruppenzuweisung. Der ADMIN kann beim
Annehmen einer Einladung offene Umfragen der gewählten Gruppen gezielt zuweisen.
`Report` und `Result` werden verpflichtend über `SurveyId` gebunden. `ResultRecipient`
wird nicht als zweite, parallele Berechtigungsquelle fortgeführt.

## ADR-016 – Zentralisierte Rollen und Resource-Authorization

**Entschieden:** Rollennamen, named Policies und Authorization-Requirements werden in
`Meldeplattform.Application.Authorization` zentral definiert. ASP.NET-Handler in
`Meldeplattform.Infrastructure.Identity` erzwingen aktiven Kontostatus, MFA-Konfiguration,
Rollen, Ownership, Umfrageteilnahme und veröffentlichte Ergebnissichtbarkeit.
**Begründung:** Eine gemeinsame Policy- und Handlerbasis verhindert divergierende UI-,
Endpoint- und Fachprüfungen. Serverseitige Prüfung bleibt für jeden Resource-Zugriff
verbindlich.
**Alternative:** Nur Rollenattribute oder ausschließlich UI-Ausblendung (verworfen wegen
unvollständiger Schutzwirkung und IDOR-Risiko).
**Folge:** Standardmäßig wird ein aktiver Principal verlangt; MFA wird über die explizite
Policy `ActiveMfaAccount` für sensitive Operationen erzwungen. Blazor
`AuthorizeRouteView` und Endpunkt-Policies verwenden dieselben Guards. Ressourcenspezifische
Entscheidungen berücksichtigen Umfrage-Snapshot, Eigentümer, Status und Ablauf.

### ADR-016 Nachtrag (Phase 04 Hotfix)

Die `DefaultPolicy` verlangt bewusst nur `ActiveAccountRequirement` und **keine**
MFA-Anforderung. Hintergrund ist das MFA-Onboarding in Phase 05: Benutzer müssen sich vor
konfigurierter MFA anmelden und Einrichtungsabläufe erreichen können. Für sensitive
Operationen wird stattdessen die benannte Policy `ActiveMfaAccount` explizit eingesetzt.
Der Logout-Endpunkt bleibt absichtlich bei `Authenticated`, weil hier kein zusätzlicher
MFA-Schutz benötigt wird.

## ADR-017 – MFA als Primär- und Zweitfaktorpfad

**Entschieden:** Passkey mit Benutzerverifikation ist der bevorzugte primäre
Authentisierungspfad. Passwort plus TOTP ist der ausdrückliche Alternative-Pfad.
Recovery-Codes lösen keine Sitzung aus und erlauben ausschließlich die kontrollierte
Neuregistrierung eines Faktors.
**Begründung:** Identity .NET 10 behandelt Passkeys als eigenen primären Faktor und nicht
als generischen 2FA-Schritt. TOTP bleibt für Konten mit Passwortpfad erhalten.
**Alternative:** Passkey künstlich hinter TOTP hängen (verworfen, da der Security-Pfad
keine echte Passkey-Primärauthentisierung bildet).
**Folge:** MFA-Konfiguration wird vor sensiblen Operationen geprüft. Session-Cookies
erhalten absolute und idle Laufzeiten; Security-Stamp- und Faktoränderungen widerrufen
bestehende Sitzungen.

## ADR-018 – Session-Timeouts, RP-ID und Passkey-Limit

**Entschieden:** Sitzungen verwenden ein 30-Minuten-Idle-Timeout mit Sliding Expiration
plus 8 Stunden absolutes Cookie-Maximalalter. Auth-Cookies bleiben `Secure`, `HttpOnly`
und `SameSite=Strict`.
**Entschieden:** Die Passkey-RP-ID (`Meldeplattform:Passkey:ServerDomain`) ist in jeder
Umgebung explizit zu setzen; Entwicklung verwendet `localhost`, Produktion die feste
öffentliche Primärdomain.
**Entschieden:** Pro Benutzer sind maximal fünf Passkeys zulässig
(`Meldeplattform:Passkey:MaxPerUser`).
**Begründung:** Die Kombination begrenzt Session-Hijacking-Fenster, erzwingt eindeutige
WebAuthn-Origin-Bindung und schützt den Store vor ungebremstem Credential-Wachstum.
**Folge:** Challenge-Endpunkte validieren das Passkey-Limit bereits vor der Erstellung.
MFA- und Passkey-Endpunkte verwenden zusätzlich serverseitige Rate-Limits.

## ADR-019 – ADMIN-geführte Benutzerverwaltung und Einladungen

**Entschieden:** Benutzer werden ausschließlich über ADMIN-Einladungen angelegt.
Einladungen verwenden einen 256-Bit-CSPRNG-Token, speichern nur den SHA-256-Hash, haben
eine Lebensdauer von 24 Stunden, verbrauchen sich einmalig und verlangen mindestens eine
aktive Reporter-Gruppe.
**Entschieden:** Der Profilumfang umfasst `UserName`, `Email` und optionales
`PhoneNumber`; fremde Profile dürfen nur durch ADMINs geändert werden.
**Entschieden:** Aktivierung setzt Identität und Passwort, übernimmt Gruppenmitgliedschaften
und optional ausgewählte offene Umfragen als Snapshot. Der Account bleibt bis zur MFA-
Einrichtung gesperrt.
**Entschieden:** Passwort-/MFA-Reset widerruft Security Stamps, entfernt Passkey-
Credentials, deaktiviert TOTP und sperrt den Account erneut.

**Entschieden:** Die Benutzerverwaltung führt pro Nutzer den Status der neuesten Einladung
(`Ausstehend`, `Angenommen`, `Abgelaufen`, `Widerrufen`) und deren Ablaufzeit. Für einen
noch nicht aktivierten Account kann ein neuer Link erzeugt werden. Dabei werden alle
offenen Einladungen desselben Nutzers widerrufen und eine neue 24-Stunden-Einladung mit
den bisherigen Gruppen-/Umfrageauswahlen angelegt.
**Begründung:** Einladungsnutzung und Anmeldung werden getrennt; Aktivierung ohne MFA wird
technisch verhindert, und Identity-Felder bilden die verbindliche Profilbasis.
**Alternative:** Öffentliche Registrierung oder zusätzliche interne Anzeigenamen (verworfen
wegen Security- und Scope-Anforderung).
**Folge:** Phase 05 ist mit dem implementierten TOTP-/Passkey-/Recovery-Pfad und der lokalen
TOTP-Browserverifikation abgeschlossen; Browser-WebAuthn-Hardwaretests sind als regelmäßige
Produktions-/Kompatibilitätsprüfung außerhalb des statischen Abnahmeabschlusssatzes
einzuordnen.

## ADR-020 – Mehrdatei-Upload und ClamAV-Quarantäne

**Entschieden:** Phase 07 erlaubt mehrere Dateien je Meldung. Erlaubt sind PDF, JPG/JPEG,
PNG, DOCX und XLSX. Jede Datei ist auf 25 MB, die Gesamtsumme je Meldung auf 100 MB
begrenzt.
**Entschieden:** ClamAV ist der verbindliche Scanner. Jede Signaturaktualisierung,
Scanner-Ausnahme, Zeitüberschreitung oder nicht eindeutige Befundlage wird fail closed
behandelt; ein Upload wird erst nach erfolgreichem Scan aktiviert.
**Entschieden:** Fehlgeschlagene oder abgelaufene Quarantänedateien werden nach 24 Stunden
idempotent aus temporärem und Quarantänespeicher entfernt.
**Begründung:** Die Kombination deckt die geforderten Büro-/Bildformate ab, begrenzt
Speicher- und Request-Risiko und verhindert, dass ein Scanner-Ausfall Malware aktivieren lässt.
**Alternative:** Einzeldatei-Upload (verworfen zugunsten mehrerer Anhänge) und
Scanner-Ausnahme als best-effort (verworfen wegen Fail-closed-Sicherheit).
**Folge:** Typprüfung nutzt Allowlist plus Datei-Signatur. ZIP-basierte DOCX/XLSX werden auf
Grenzen und erwartete Archivstruktur geprüft. Quarantäne und temporäre Dateien werden niemals
über den Webroot oder Benutzerpfade adressiert.

## ADR-021 – Sichere Resultatinhalte und Zustandsworkflow

**Entschieden:** Resultate enthalten ausschließlich einen Titel und unformatierten Textinhalt
mit maximal 255 beziehungsweise 100.000 Zeichen. Rückzüge benötigen eine verpflichtende
Begründung mit maximal 2.000 Zeichen. Die Zustandsfolge ist
`Draft -> ReadyForPublication -> Published -> Withdrawn`; direkte oder rückläufige Übergänge
sind nicht zulässig. Veröffentlichung ist nur für offene Umfragen möglich.
**Begründung:** Das verhindert Rohdatenkopie, HTML-/Script-Verarbeitung und unkontrollierte
Multi-Empfängerlogik. Plain-Text-Razor-Ausgabe wird automatisch HTML-encoded.
**Alternative:** HTML/Markup oder Dateiupload als Resultatformat (verworfen wegen XSS- und
Datenableitungsrisiko). Mehrere Empfängertabellen (verworfen wegen paralleler
Berechtigungsquelle; Teilnahme bleibt der Umfrage-Snapshot).
**Folge:** Entwürfe und bereite Resultate dürfen bearbeitet werden. Publizierte und zurückgezogene
Resultate sind unveränderlich. Rückzugsbegründungen werden persistent gespeichert.
Rückzug, Umfrageschließung und deaktivierte Konten machen
Meldersicht sofort unwirksam.

## ADR-022 – Restart-sicherer Retention-Purge

**Entschieden:** Abgelaufene Meldungen werden durch einen periodischen
`BackgroundService` in begrenzten Batches purged. Der Purge setzt zuerst
`Expired`/`PendingDelete`, speichert diesen Zwischenzustand, löscht danach Dateiartefakte
und entfernt erst anschließend Dateimetadaten und Meldungsdatensatz. Wiederholungen
akzeptieren fehlende Dateien und bereits gelöschte Metadaten als idempotenten Abschluss.
**Begründung:** Dateisystem und Datenbank sind nicht atomar. Ein persistierter
Löschzustand ermöglicht Kompensations- und Restart-Semantik, ohne einen abgeschlossenen
Dateireferenzdatensatz auf ungesicherte Daten verweisen zu lassen.
**Alternative:** Sofortiges Löschen nur aus dem Worker (verworfen wegen nicht
kompensierbarer Fehler) oder Datenbanklöschung ohne Dateibeseitigung (verworfen wegen
Rohdatenrest). **Folge:** Der Worker läuft bei Start und stündlich, sammelt keine
Storage-Pfade oder Dateiinhalte in Logs und ergänzt den bestehenden Quarantäne-Cleanup.
Für Upload und Purge werden Survey- und Report-Zeilen in derselben Sperrreihenfolge
abgesichert. Lokale Löschoperationen bleiben auf den konfigurierten Storage-Root begrenzt;
Symlinks außerhalb des Roots werden verweigert.

## ADR-023 – Audit-Feldkatalog, Retention und Export

**Entschieden:** Phase 10 verwendet ein append-only Auditmodell mit UTC-Zeit,
`ActorUserId`, Aktion, Ressourcentyp, Ressource, Outcome und Korrelations-ID.
Redigierte Kontextdaten werden auf einen festen Schlüsselkatalog begrenzt; Passwörter,
Tokens, TOTP-Geheimnisse, Passkey-Challenges, E-Mail-Adressen, Telefonnummern,
Dateinamen und Datei-/Rohinhalte werden niemals gespeichert.
**Entschieden:** Auditdaten werden 36 Monate aufbewahrt. Die Retention läuft täglich
in begrenzten Batches und ist restart-sicher.
**Entschieden:** Berechtigte Administratoren erhalten eine paginierte ADMIN-Ansicht
sowie CSV- und JSON-Exporte über serverseitige, `AdminOnly`-geschützte Endpunkte.
**Entschieden:** Exporte sind auf maximal 10.000 Einträge begrenzt. Überschreitungen
werden abgeschnitten und als Metadaten (`X-Audit-Export-Limit`,
`X-Audit-Export-Truncated`) gekennzeichnet.
**Entschieden:** Optionale Felder bleiben formatkonsistent: JSON serialisiert
`null` explizit, CSV verwendet ein leeres Feld (`""`).
**Entschieden:** `RedactedContextJson` speichert ein flaches JSON-Objekt
`{ "<key>": "<value>" }` mit allowlist-gesteuerten Schlüsseln und auf 128 Zeichen
begrenzten Werten.
**Begründung:** Die Kombination macht Auditereignisse korrelierbar und für Betrieb/
Abnahme auswertbar, ohne Secrets oder personenbezogene Payloads in den Log-Store zu
übertragen.
**Alternative:** Unstrukturierte freie JSON-Kontexte oder langlebige Auditdaten
(verworfen wegen Geheimnislecks und undefinierter Aufbewahrung). Clientseitiger Export
(verworfen wegen fehlender zentraler Policy-Grenze).
**Folge:** Normale EF-Speichervorgänge verweigern Auditänderungen und -löschung.
Retention-Deletion erfolgt ausschließlich als begrenzte, administrative
Batchoperation. Manipulationsschutz gegenüber Datenbankprivilegien ersetzt kein
externes Log-/Backup-Sicherheitskonzept.

## Offene Entscheidungen

Die Entscheidungen müssen vor der jeweils genannten Phase getroffen und hier protokolliert
werden:

1. Debian Stable vs. Ubuntu LTS, Zielrelease/Architektur (vor 12).
2. At-rest-Dateiverschlüsselung via FS/Volume und Schlüsselverwaltung (vor 12/14).
3. Lockout-Grenzen vervollständigen (vor 15). Audit-Aufbewahrung ist durch ADR-023 entschieden.
4. Resultatformat und ggf. gesetzliche Aufbewahrung abseits Rohdaten (vor 08).
5. Backup-RPO/RTO, Retention-Dauer, Offsite und Vier-Augen-Verfahren (vor 14).
6. Produktions-PostgreSQL-/Nginx-/Runtime-Minorversion und Fluent-UI-Neuprüfung (vor 12).
7. Monitoring-Integration: journald-basiert ausreichend oder externer Collector? (vor 16)
8. Ob Dateidownloads mit eng begrenzten kurzlebigen Zugriffstoken gestreamt werden, falls
    Blazor kein direkter Stream passt; serverseitiger Kontrollpfad bleibt Pflicht (vor 11).
