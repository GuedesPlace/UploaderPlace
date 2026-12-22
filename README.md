# UploaderPlace – Sichere Meldeplattform

UploaderPlace ist das Repository für eine selbst betriebene, webbasierte Meldeplattform.
Registrierte `MELDER` erfassen Meldungen und laden Daten hoch. `ADMIN` verwalten Benutzer,
Meldungen, Dateien und veröffentlichte Resultate. Die Plattform wird ohne externe
Identity-Provider und ohne Container direkt unter Debian Stable oder Ubuntu Server LTS
mit .NET 10, PostgreSQL, Nginx und systemd betrieben.

Der verbindliche Projektumfang, die Architektur und die Sicherheitsanforderungen sind im
Planungsverzeichnis dokumentiert. PHASE 01 und PHASE 02 sind abgeschlossen. PHASE 03 darf
erst nach einem neuen expliziten Auftrag begonnen werden; bis dahin ist der Stand
integrationstauglich, aber noch ohne Identity-Fachfunktionen.

## Dokumentation

- [Masterplan](docs/MASTERPLAN.md)
- [Architektur](docs/ARCHITECTURE.md)
- [Sicherheitskonzept](docs/SECURITY.md)
- [Datenmodell](docs/DATABASE.md)
- [Datenaufbewahrung](docs/RETENTION.md)
- [Linux-Deployment](docs/DEPLOYMENT.md)
- [Betrieb](docs/OPERATIONS.md)
- [Architekturentscheidungen](docs/DECISIONS.md)
- [Projektfortschritt](docs/PROGRESS.md)
- [Entwicklungsarbeitsplatz](docs/DEVELOPMENT.md)
- [Implementierungsphasen](docs/phases/)

Vor Arbeiten an einer Phase sind zusätzlich der Masterplan, die Architektur-, Sicherheits-,
Entscheidungs- und Fortschrittsdokumente sowie die passende Datei
`docs/phases/PHASE-XX.md` vollständig zu lesen. Verbindliche Regeln für Copilot stehen in
[`copilot-instructions.md`](.github/copilot-instructions.md).

## Projektstruktur

```text
src/
  Meldeplattform.Domain/
  Meldeplattform.Application/
  Meldeplattform.Infrastructure/
  Meldeplattform.Web/
tests/
  Meldeplattform.UnitTests/
  Meldeplattform.IntegrationTests/
```

Die Abhängigkeitsrichtung ist `Web -> Infrastructure -> Application -> Domain`.

## Lokaler Build

Die Solution wird mit dem .NET 10 SDK gebaut und getestet:

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```

PostgreSQL-bezogene Tests benötigen eine lokale, isolierte PostgreSQL-Testinstanz.
Die Installation, das idempotente lokale Provisionierungsskript und die Migrationsbefehle
sind in [`docs/DEVELOPMENT.md`](docs/DEVELOPMENT.md#lokale-postgresql-umgebung-einrichten)
dokumentiert. Produktive Zugangsdaten dürfen weder in Konfigurationsdateien noch in
Befehlen, Logs oder dem Repository abgelegt werden; produktionsnahe Betriebsbefehle werden
separat in [`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md) und
[`docs/OPERATIONS.md`](docs/OPERATIONS.md) gepflegt.

## Entwicklungs- und CI-Prozess

Der Entwicklungsprozess folgt einem phasenweisen Branch-Modell:

```text
feature/phase-XX-kurzbeschreibung -> develop -> Pull Request -> main -> GitHub Release
```

1. Jede Phase erhält eine eigene Feature-Branch auf Basis von `develop`, zum Beispiel
   `feature/phase-01-solution`.
2. Es wird ausschliesslich die Spezifikation der aktuellen Phase umgesetzt.
3. Änderungen werden per Pull Request nach `develop` integriert. Direkte Pushes nach
   `develop` oder `main` sind nicht vorgesehen.
4. Für Pushes und Pull Requests führt CI mindestens Restore, Build, relevante Unit- und
   Integrationstests, PostgreSQL-Migrationstests, Secret-Scan, Abhängigkeitsprüfung und
   CodeQL aus. Zusätzlich werden betroffene Akzeptanzkriterien der Phase geprüft.
5. Eine Feature-Branch wird erst nach erfolgreichen Checks und Review nach `develop`
   integriert. Auf `develop` erfolgt die vollständige Integrations- und
   Verifikationsprüfung.
6. Nach erfolgreicher Verifikation erstellt ein separater Pull Request von `develop` nach
   `main` den Freigabevorschlag. `main` bleibt damit produktionsbereit.
7. Nach dem Merge nach `main` erzeugt GitHub Actions ein Versionsartefakt mit semantischer
   Version `vMAJOR.MINOR.PATCH`, SHA-256-Prüfsumme und GitHub Release. Es werden keine
   Docker-, OCI- oder anderen Containerartefakte veröffentlicht.

`develop` und `main` müssen durch Branch-Regeln geschützt werden: Pull Requests
obligatorisch, erforderliche Statusprüfungen erfolgreich, Review vor Merge und keine
direkten Pushes. Fehlgeschlagene Checks oder nicht erfüllte Akzeptanzkriterien verhindern
den Merge.

Die Workflows liegen unter `.github/workflows/ci.yml` und
`.github/workflows/release.yml`. Die CI-Prüfung darf während PHASE 00 ohne vorhandene
Solution nur dann erfolgreich enden, wenn PHASE 01 in `docs/PROGRESS.md` weiterhin
`NOT_STARTED` ist. Mit Beginn von PHASE 01 werden Build, Tests, Dependency Review und
CodeQL verbindlich. Der Release-Workflow veröffentlicht ebenfalls erst ab Vorhandensein
der .NET-Solution und erhöht die Patch-Version der letzten semantischen Release-Version.

## Phasenfortschritt

Genau eine Phase darf gleichzeitig in Umsetzung sein. Eine Phase ist nur `COMPLETED`, wenn
ihre Akzeptanzkriterien erfüllt sind, Build und relevante Tests erfolgreich waren und
`docs/PROGRESS.md` aktualisiert wurde. Nach Abschluss wird die nächste Phase nicht
automatisch begonnen; es wird auf eine neue Anweisung gewartet.

## Lizenz

Siehe [LICENSE](LICENSE).