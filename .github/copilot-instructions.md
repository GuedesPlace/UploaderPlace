# Copilot Arbeitsanweisung

Lies zuerst vollständig:

- docs/MASTERPLAN.md
- docs/ARCHITECTURE.md
- docs/SECURITY.md
- docs/DECISIONS.md
- docs/PROGRESS.md
- docs/phases/PHASE-XX.md

Prüfe die Voraussetzungen und Abhängigkeiten.

Implementiere ausschliesslich die Aufgaben der angegebenen Phase.

Halte dich an die festgelegte Architektur:

- C#
- .NET 10 LTS
- ASP.NET Core
- Blazor
- Microsoft Fluent UI
- ASP.NET Core Identity
- PostgreSQL
- Direkter Linux-Betrieb
- Kein Docker

Arbeite schrittweise.

## Branch-, CI- und Releaseprozess

Verwende für jede Implementierungsphase eine eigene Feature-Branch, die von `develop`
abzweigt. Die Bezeichnung folgt dem Schema `feature/phase-XX-kurzbeschreibung`.

1. Implementiere auf dieser Branch ausschliesslich die angegebene Phase.
2. Erstelle für die Änderung einen Pull Request nach `develop`.
3. Führe bei Pushes und Pull Requests mindestens Build, relevante Tests,
   PostgreSQL-Integrationstests, Secret-Scan, Abhängigkeitsprüfung und CodeQL aus.
   In CI-Workflows muss `actions/checkout` im PR-Fall den Head-Kontext verwenden
   (Head-Repository + Head-Ref), damit Re-Runs nicht von flüchtigen Merge-Refs abhängen
   und keine SHA-Längenannahme greift.
   Für SHA-256-Repositories muss vor `actions/checkout` global
   `init.defaultObjectFormat=sha256` gesetzt werden.
   Secret-Scans müssen ohne Enterprise-Lizenz ausführbar bleiben (OSS-Tooling).
4. Merge nicht direkt nach `develop`; die erforderlichen CI-Prüfungen und das Review
   müssen erfolgreich sein.
5. Über `develop` werden die Integrations- und Verifikationsprüfungen ausgeführt.
6. Nach erfolgreicher Verifikation wird ein separater Pull Request von `develop` nach
   `main` erstellt. Änderungen an `main` erfolgen ausschliesslich über diesen Prozess.
7. Nach dem Merge nach `main` wird über GitHub Actions eine semantische Version
   `vMAJOR.MINOR.PATCH`, ein GitHub Release sowie das geprüfte Linux-Artefakt mit
   SHA-256-Prüfsumme erstellt.

Produktive Secrets dürfen nicht im Repository oder in Workflow-Ausgaben stehen. Container-
oder OCI-Artefakte sind nicht Teil des Releaseprozesses. Beginne erst nach dem Abschluss
und der Freigabe einer Phase mit der nächsten.

Nach der Implementierung:

1. Kompiliere die Solution.
2. Führe die relevanten Tests aus.
3. Behebe festgestellte Fehler.
4. Prüfe die Akzeptanzkriterien.
5. Aktualisiere docs/PROGRESS.md.
6. Dokumentiere Architekturentscheidungen.
7. Aktualisiere betroffene Dokumentationen.

Falls eine Aufgabe nicht abgeschlossen werden kann, dokumentiere den Grund.

Markiere die Phase nur dann als COMPLETED, wenn alle Akzeptanzkriterien erfüllt sind.

Erstelle abschliessend eine Zusammenfassung:

- Implementierte Funktionen
- Geänderte Dateien
- Testergebnisse
- Offene Probleme
- Status der Phase

Beginne keine weitere Phase.

Warte auf meine nächste Anweisung.
