# Datenbank und Persistenz

## Entwurf

PostgreSQL ist die einzige relationale Quelle. EF Core nutzt UTC-Zeitwerte, Migrationen,
optimistische Nebenläufigkeit (`RowVersion`/entsprechendes PostgreSQL-Muster), Constraints
und Indizes. `snake_case`-Namen sind zu entscheiden/konsequent zu verwenden. Identity
`IdentitySchemaVersions.Version3` ist für .NET-10-Passkeys erforderlich.

Die EF-Konfiguration verwendet die von Identity bereitgestellte Passkey-Persistenz
(`IdentityUserPasskey<TKey>` über den zuständigen `IUserPasskeyStore<TUser>`). Daraus
entsteht in der versionierten Migration die `AspNetUserPasskeys`-Tabelle bzw. der
frameworkseitige, providerkompatible Tabellenname. Credential-Identifikator, serialisierte
Passkeydaten, Benutzername/Anzeigehinweis und Referenz auf den Identity-Benutzer werden
nicht in einer eigenen Tabelle dupliziert. Vor Anwendung ist die von der tatsächlich
installierten .NET-10-Identity-Version erzeugte Modelkonfiguration in der Migration gegen
die offizielle API zu prüfen.

## Kernentitäten

### `ApplicationUser`

Identity-Konto plus interne Felder: Anzeigename, Aktivierungsstatus, `InvitedAt`,
`ActivatedAt`, `DeactivatedAt`, begrenzter Administrationsgrund und MFA-Setup-Status.
Passkey, TOTP und Recovery Codes bleiben in den Identity-Erweiterungen, nicht in Klartext.

### `Invitation`

`Id`, `UserId`, Token-Hash, `CreatedAtUtc`, `ExpiresAtUtc`, `UsedAtUtc`, Aussteller,
widerrufener Status. Einmaliger Partial/uniquer Index und keine Roh-Token im Audit.
Mindestens eine Gruppenzuweisung ist Pflicht. Optional kann der ADMIN offene Umfragen der
gewählten Gruppen zur Übernahme bei Annahme markieren.

### `ReporterGroup`

`Id`, Name, Beschreibung, `IsActive`, `CreatedAtUtc`, `UpdatedAtUtc`, Row Version.
Gruppen können leer sein, werden aber für Einladungen und Umfrageerzeugung verwendet.

### `ReporterGroupMembership`

Verbindung `ReporterGroupId` + `UserId`, `JoinedAtUtc`, optional `LeftAtUtc` oder
`IsActive`. Ein Melder kann in keiner, einer oder mehreren Gruppen sein.

### `Survey`

`Id`, `ReporterGroupId`, Titel, Beschreibung, Status (`Open`, `Closed`), `CreatedAtUtc`,
`ClosedAtUtc`, Ersteller, Row Version. Jede Umfrage gehört genau einer Gruppe.

### `SurveyParticipant`

Verbindung `SurveyId` + `UserId`, `AdmittedAtUtc`, `AdmissionSource` (z. B.
`SurveyCreated`, `InvitationAccepted`). Diese Entität ist der stabile
Autorisierungs-Snapshot einer konkreten Umfrage.

### `Report` (Meldung)

`Id`, `SurveyId`, Besitzer-`UserId`, `CreatedAtUtc`, `UpdatedAtUtc`, `ExpiresAtUtc`, Status
(`Created`, `Uploaded`, `Processing`, `Completed`, `Expired`), Beschreibung, optional
Verarbeitungsgrund, Row Version. `ExpiresAtUtc` ist nicht editierbar, wird aus erstem
erfolgreichen Upload bestimmt und darf nicht durch Statuswechsel verlängert werden. Pro
Umfrage und Besitzer ist genau eine Meldung zulässig.

### `UploadedFile`

`Id` (zufällig), `ReportId`, Originalname nur zur Anzeige, sicherer interner Speicherpfad
bzw. objektähnlicher Schlüssel, Länge, MIME-Kandidaten und validierter Medientyp,
Content-Hash, Storage-/Scanstatus, `UploadedAtUtc`, Lösch- und Prüfstatus. Internes Pfadfeld
darf nicht aus Nutzertext erzeugt werden. Ein Report kann in der ersten Version mehrere
Dateien erlauben, sofern Limits und UI klar festgelegt sind.

### `Result`

`Id`, `SurveyId`, Titel, Inhalt/Metadaten, Status,
`Created/Updated/Published/WithdrawnAtUtc`, Ersteller/letzter Admin, Row Version.
Statusübergänge werden fachlich validiert. Resultate enthalten keine Kopie geschützter
Rohdaten. Verweise auf Rohdateien sind verboten oder werden bei Ablauf unbrauchbar gemacht.
Resultatsichtbarkeit wird ausschließlich aus Veröffentlichungsstatus und
`SurveyParticipant` der zugehörigen Umfrage abgeleitet.

### `AuditEvent`

Append-only `Id`, `OccurredAtUtc`, Actor, Aktion, Ressourcentyp/-ID, Ergebnis, Korrelations-
ID und redigierte Kontextdaten. Rohinhalte/Secrets sind verboten. Optional Hashkette zur
Manipulationserkennung, aber nicht als Schutz vor DB-Admin missverstehen.

## Beziehungen und Constraints

- `ApplicationUser n:m ReporterGroup` über `ReporterGroupMembership`.
- `ReporterGroup 1:n Survey`.
- `Survey n:m ApplicationUser` über `SurveyParticipant` (Snapshot).
- `Survey 1:n Report`; `ApplicationUser 1:n Report`; `Report 1:n UploadedFile`.
- `Survey 1:n Result`.
- Löschkaskaden nur dort, wo Retention sie atomar und absichtlich erwartet; Konten werden
  wegen Auditnachweis eher deaktiviert als hart gelöscht.
- `Report.ExpiresAtUtc` und Datei-Uploaddatum sind nicht null nach Upload; Status wird
  eingeschränkt (`CHECK` oder Mapping).
- `Invitation` nur einmal verwendbar; mindestens eine Einladungsgruppe ist verpflichtend.
- `ReporterGroupMembership`, `SurveyParticipant` und `Report(SurveyId, OwnerUserId)` sind
  eindeutig je Paar.

Indizes mindestens auf Report-Besitzer, ExpiresAt, Status/ExpiresAt für Worker,
Datei/Report, Surveystatus, Surveygruppe, Teilnehmer und Resultstatus. Query-Filter oder
Repository-Guard verhindert Rückgabe abgelaufener Rohdaten. Ein zusätzlicher
Defence-in-Depth-SQL-Check ist zu prüfen.

## Migrationen und Umgebung

EF-Core-Migrationen werden versioniert und in CI gegen leere PostgreSQL-Instanz geprüft.
Deployments nehmen vor Appstart ein Backup, prüfen Datenbank, wenden Migrationen mit
least-privilege-Migrationsbenutzer an und behalten die Vorgängerversion für Rollback.
Produktionsmigrationen dürfen nicht automatisch veraltete Daten löschen. Destruktive
Migrationen benötigen explizites Runbook und Freigabe.

Die Laufzeitverbindung benutzt einen eigenen App-Benutzer ohne Superuser-/DDL-Rechte;
Migration nutzt eine getrennte Berechtigung. Lokale DB, TLS für Remote-Verbindungen und
starke Passphrasen sind Pflicht. Connection Strings werden nicht geloggt.

Die Initialmigration wird mit dem EF-Core-Tool erzeugt und angewendet:

```bash
export MELDEPLATTFORM_MIGRATION_CONNECTION='Host=localhost;Database=meldeplattform;Username=meldeplattform_migration;Password=<geschützt>'
dotnet ef database update \
  --project src/Meldeplattform.Infrastructure/Meldeplattform.Infrastructure.csproj \
  --startup-project src/Meldeplattform.Infrastructure/Meldeplattform.Infrastructure.csproj \
  --context ApplicationDbContext
```

Für eine lokale Entwicklerinstallation ist der reproduzierbare Einstieg:

```bash
./scripts/setup-postgres-dev.sh --migrate
```

Das Skript setzt PostgreSQL 16 voraus, richtet getrennte lokale Entwicklungs-/Testdatenbanken
sowie Laufzeit-/Migrationsrollen ein und schreibt die Connection Strings in eine geschützte
Datei ausserhalb des Repositorys. Der vollständige Ablauf, inklusive Installation unter
macOS/Debian/Ubuntu und Laden der Variablen, steht in
[`DEVELOPMENT.md`](DEVELOPMENT.md#lokale-postgresql-umgebung-einrichten).

Das Laufzeitmodell wird über `Meldeplattform:PostgresConnection` konfiguriert. In der
Produktionsumgebung wird der Wert ausschließlich aus einer geschützten Konfigurationsquelle
gelesen; er darf nicht in `appsettings*.json`, Kommandozeilenargumenten oder Logs stehen.
Die Migration verwendet bewusst einen separaten Benutzerschlüssel
`MELDEPLATTFORM_MIGRATION_CONNECTION`.

## Retention in DB

Bei Ablauf ist die erste Aktion: fachlichen Zugriff sperren. Danach Worker-Datei löschen,
Metadaten löschen und Audit-Löschprotokoll als minimiertes Retention-Ereignis schreiben.
Fehlgeschlagene Löschungen werden als Retry-Status geführt. Kein DB-Backup enthält Rohdaten
länger als die Policy; dafür werden gestaffelte Backups zeitlich kontrolliert und bei
Restore sofort neu bewertete/löschbare Daten importiert.

## Tests

Unit-Tests für Monatsaddition und Statusübergänge; PostgreSQL-Integrationstests für
Constraints, Indizes, Migrationen, Ownership-Queries, Expiry, Nebenläufigkeit und
Idempotenz. Produktionsnaher Testlauf muss PostgreSQL-Version und PostgreSQL-spezifische
Semantik verwenden.
