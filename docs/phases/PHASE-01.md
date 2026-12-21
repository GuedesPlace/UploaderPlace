# PHASE 01 – Solution und Projektstruktur

## Ziel

Die .NET-10-Solution mit modularen, kompilierbaren Projektgrenzen und Testprojekten
einrichten, ohne Fachfunktion.

## Anforderungen

Projekte gemäß Masterplan, `Directory.Build.*`/Versionierung, Nullable, TreatWarnings
angemessen, zentrale Paketverwaltung, EF-/Identity- etc. Versionen noch nicht vorauseilen.
Keine UI-Bibliotheken hinzufügen, sofern nicht genutzt.

## Voraussetzungen / Abhängigkeiten

PHASE 00 freigegeben; .NET 10 SDK in Build-Umgebung; offene Entscheidungen dokumentiert.

## Arbeitsschritte

1. Solution und vier `src`-/zwei `tests`-Projekte erstellen.
2. Referenzrichtung Domain ← Application ← Infrastructure/Web konfigurieren.
3. Buildkonfiguration, `.gitignore`, Style/Analyse nach Repositorystandard ergänzen.
4. Architekturtest für Abhängigkeiten und Smoke-Test für Web-Start anlegen.
5. README mit sicheren Build-/Testbefehlen und Phasenregel aktualisieren.

## Betroffene Projekte / Dateien

Alle sechs Projekte; `Meldeplattform.slnx` oder `.sln`, csproj-Dateien,
`Directory.Build.props/targets`, `Directory.Packages.props`, `global.json` falls nötig,
`tests/**/ArchitectureTests.cs`; keine `deploy`-Skripte.

## Sicherheitsanforderungen

Keine Secrets in Beispielen; minimale Standardkonfiguration; Architekturtest verhindert
Domain-Frameworkkopplung; Releasekonfiguration berücksichtigt Trimming/AOT nur wenn offiziell
unterstützt (nicht ungeprüft aktivieren).

## Tests

`dotnet restore`, `dotnet build --configuration Release`, `dotnet test` für leere/
architektonische Testfälle; Secret-Scan und Dependency Review.

## Akzeptanzkriterien / Definition of Done

Solution baut warnungsfrei unter .NET 10; Referenzen entsprechen ADR-001; Tests laufen;
keine Fachlogik; Progress/Entscheidungen aktualisiert.

## Risiken

Nicht kompatible SDK-/Paketkombination, versehentliche Frameworkkopplung. **Komplexität: S.**

