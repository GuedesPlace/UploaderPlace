# PHASE 02 – Datenbank und Entity Framework Core

## Ziel

PostgreSQL-Persistenz, Kernmodell und reproduzierbare Migrationen mit Retention/Ownership-
Constraints bereitstellen.

## Anforderungen

EF Core, `Npgsql`, UTC, `ApplicationDbContext`, Audit-/Report-/File-/Result-/Invitation-
Modelle gemäß DATABASE, optimistische Concurrency, Migrationen und getrennte Laufzeit-/
Migrationsberechtigung. Nachträgliche Erweiterungen für Gruppen/Umfragen erfolgen als
Catch-up in Phase 03A auf Basis dieser Phase.

## Voraussetzungen / Abhängigkeiten

01 abgeschlossen; PostgreSQL in Testumgebung verfügbar; OS-/Produktionsversion noch offen,
Schemaentscheidung in ADR dokumentiert.

## Arbeitsschritte

1. Domain-Enities/Enums und Application-Ports definieren.
2. EF-Konfiguration, Constraints, Indizes und Query-Hooks umsetzen.
3. Initiale Migration erzeugen; Migrationskommando dokumentieren.
4. Testcontainer extern oder vorbereitete CI-DB-Nutzung festlegen; keine neuen
   Betriebscontainer im Produkt einsetzen.
5. Monatsberechnung als Domainregel und DB-Zeitprüfung implementieren.

## Betroffene Projekte / Dateien

Domain, Application, Infrastructure, `Meldeplattform.Web`-DI-Registrierung,
`tests/*`-Fixtures; Migrationen unter Infrastructure-Persistence; Konfigurationsbeispiel ohne
produktives Secret.

## Sicherheitsanforderungen

Keine Klartext-/String-interpolierten SQL; least privilege; Ablauf als DB-Query-Invariante;
keine Kaskade, die Audit/Konten ungewollt entfernt; keine produktiven Connection Strings im Git.

## Tests

Unit-Tests Domaininvarianten/Monatsende. PostgreSQL-Integrationstests: Migration up/down auf
leerem Schema, Referenzen, Unique/Index, Owner-Filter, Expiry, Concurrency, Rollback.

## Akzeptanzkriterien / Definition of Done

Frische DB migriert, CRUD-Test läuft, Schema entspricht DATABASE, produktive Laufzeitrolle
hat keine DDL und Ablaufabfragen sind negativ getestet.

## Risiken

Provider-/Zeitsemantik, Schema-Migration späterer Identity-Version, nicht testbare
Produktionsunterschiede. **Komplexität: L.**
