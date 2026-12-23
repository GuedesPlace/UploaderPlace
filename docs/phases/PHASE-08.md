# PHASE 08 – Resultatverwaltung

## Ziel

Administrativen Entwurfs-/Publikationsworkflow und MELDER-zentrierte Freigabe von
umfragegebundenen Resultaten bereitstellen, ohne Rohdatenretention zu umgehen.

## Anforderungen

Status Draft/ReadyForPublication/Published/Withdrawn; verpflichtender `SurveyId`; erlaubte
Übergänge; Veröffentlichung/Entzug; keine Rohdateiinhalte; MELDER sieht nur publizierte
Resultate zu Umfragen mit eigener `SurveyParticipant`-Teilnahme.

## Voraussetzungen / Abhängigkeiten

04, 06, 07 und 03A; Resultatdatenmodell mit Survey-Bindung; Format/Content-Policy aus
ADR-Entscheidung.

## Arbeitsschritte

1. Result-Aggregat mit Survey-Bindung, DTOs und Zustandsmaschine.
2. Admin Create/Edit/Ready/Publish/Withdraw Use Cases.
3. Autorisierung ausschließlich über `SurveyParticipant` und publizierten Status.
4. MELDER-Liste/Detail mit Resource-Based Authorization.
5. Entzug, Nutzerdeaktivierung und Umfrageschließung sofort wirksam machen.

## Betroffene Projekte / Dateien

Domain, Application Result services, Infrastructure EF mapping/migration, Web Admin/Melder
Seiten, Unit-/Integrationstests. Keine zweite Berechtigungsquelle über `ResultRecipient`.

## Sicherheitsanforderungen

Nur ADMIN publiziert/zieht zurück, CSRF/Antiforgery, XSS-sichere Anzeige/Encoding, Concurrency,
IDOR-negativ, Datenschutz: kein Rohdaten-Upload im Resultat, keine unzulässige Ableitung.

## Tests

Alle Statusübergänge, Zugriff ohne Umfrageteilnahme, Zugriff auf nicht publizierte Resultate,
Concurrency, Rückzug, XSS-Payload, deaktivierter Benutzer.

## Akzeptanzkriterien / Definition of Done

Workflow atomar und auditierbar; Entwurf nicht sichtbar; veröffentlichte Resultate nur für
Teilnehmer sichtbar; Rückzug sofort wirksam; Resultate enthalten/verlängern keine
geschützten Rohdaten.

## Risiken

Versehentliche Datenkopie, falsche Multi-Empfängerlogik, Timing/Cache-Leaks. **Komplexität: L.**
