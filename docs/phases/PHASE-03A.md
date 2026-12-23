# PHASE 03A – Catch-up Gruppen und Umfragen

## Ziel

Die nachträglich eingeführte Gruppen- und Umfragedimension als konsistente Baseline
zwischen Phase 03 und Phase 04 herstellen.

## Anforderungen

Neue Entitäten `ReporterGroup`, `ReporterGroupMembership`, `Survey`, `SurveyParticipant`
und deren Beziehungen zu Einladung, Meldung und Resultat. Umfragen gehören genau einer
Gruppe. Teilnehmer werden bei Umfrageerzeugung als Snapshot gespeichert. `Report` und
`Result` sind verpflichtend über `SurveyId` gebunden.

## Voraussetzungen / Abhängigkeiten

03 abgeschlossen; Identity-Schema stabil; Phase-02-Basismodell vorhanden.

## Arbeitsschritte

1. Dokumente (`MASTERPLAN`, `DATABASE`, `ARCHITECTURE`, `DECISIONS`) konsistent erweitern.
2. Domaininvarianten für Gruppenmitgliedschaft, Umfragestatus und Snapshotaufnahme ergänzen.
3. EF-Konfiguration, Constraints, Indizes und neue Migration auf dem bestehenden Stand
   erzeugen.
4. Einladung um Gruppenzuweisung (mindestens eine Gruppe) und optionale Auswahl offener
   Umfragen erweitern.
5. `ResultRecipient` als separate Berechtigungsquelle entfernen oder migrationssicher in
   umfragegebundene Teilnahme überführen.
6. Unit-/Integrationstests für Snapshot, Eindeutigkeit, Migration und Upgradepfad ergänzen.

## Betroffene Projekte / Dateien

Domain, Application, Infrastructure (inklusive Migration), `docs/*`,
`tests/Meldeplattform.UnitTests`, `tests/Meldeplattform.IntegrationTests`.

## Sicherheitsanforderungen

Teilnahme und Resultatsichtbarkeit ausschließlich über `SurveyParticipant`; keine
dynamische Berechnung aus späteren Gruppenänderungen. Einladungen ohne Gruppe sind
ungültig. Keine schwächere Autorisierung durch Übergangslogik.

## Tests

Migration auf leerer Datenbank und vom Phase-03-Schema, Unique Constraints
(`GroupMembership`, `SurveyParticipant`, `Report(SurveyId, OwnerUserId)`), korrekte
Snapshotaufnahme bei Umfrageerzeugung, Einladung mit Gruppenauswahl und optionaler
Umfrageauswahl, Resultatsichtbarkeit nur für Teilnehmer.

## Akzeptanzkriterien / Definition of Done

Schema und Dokumentation sind konsistent, Migration ist reproduzierbar, Tests grün und
Phase 04 startet auf dem aktualisierten Modell ohne Rückbau von Phase-03-Ergebnissen.

## Risiken

Fehlerhafte Übergangsmigration, doppelte Berechtigungsquellen für Resultate, inkonsistente
Snapshotsemantik. **Komplexität: L.**
