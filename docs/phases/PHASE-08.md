# PHASE 08 – Resultatverwaltung

## Ziel

Administrativen Entwurfs-/Publikationsworkflow und MELDER-zentrierte Freigabe von Resultaten
bereitstellen, ohne Rohdatenretention zu umgehen.

## Anforderungen

Status Draft/ReadyForPublication/Published/Withdrawn; mehrere Empfänger; erlaubte
Übergänge; Veröffentlichung/Entzug; keine Rohdateiinhalte; MELDER nur eigene publizierte
Freigabe.

## Voraussetzungen / Abhängigkeiten

04, 06, 07 und Resultatdatenmodell; Format/Content-Policy aus ADR-Entscheidung.

## Arbeitsschritte

1. Result-/Recipient-Aggregate, DTOs und Zustandsmaschine.
2. Admin Create/Edit/Ready/Publish/Withdraw Use Cases.
3. Atomare Empfängerzuordnung und publizierter Snapshot für freigegebenen Inhalt.
4. MELDER-Liste/Detail mit Resource-Based Authorization.
5. Entzug, Nutzerdeaktivierung und Zuordnungsänderung sofort wirksam machen.

## Betroffene Projekte / Dateien

Domain, Application Result services, Infrastructure EF mapping/migration, Web Admin/Melder
Seiten, Unit-/Integrationstests.

## Sicherheitsanforderungen

Nur ADMIN publiziert/zieht zurück, CSRF/Antiforgery, XSS-sichere Anzeige/Encoding, Concurrency,
IDOR-negativ, Datenschutz: kein Rohdaten-Upload im Resultat, keine unzulässige Ableitung.

## Tests

Alle Statusübergänge, doppelte/mehrfache Empfänger, nicht zugeordneter/publizierter Zugriff,
Concurreny, Rückzug, XSS-Payload, deaktivierter Benutzer.

## Akzeptanzkriterien / Definition of Done

Workflow atomar und auditierbar; Entwurf nicht sichtbar; veröffentlichte Zuordnung sichtbar;
Rückzug sofort wirksam; Resultate enthalten/verlängern keine geschützten Rohdaten.

## Risiken

Versehentliche Datenkopie, falsche Multi-Empfängerlogik, Timing/Cache-Leaks. **Komplexität: L.**

