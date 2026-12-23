# PHASE 07 – Meldungen und Dateiupload

## Ziel

Meldungserzeugung, sichere lokale Uploads, Owner-/Admin-Ansichten, Status und autorisierte
Downloads implementieren.

## Anforderungen

Report mit Pflichtfeldern/Status und `ExpiresAt`; verpflichtender `SurveyId`-Bezug;
maximal eine Meldung je Melder/Umfrage; Ergänzung nur bei offener Umfrage und vorhandener
Snapshot-Teilnahme. Zufällige Datei-IDs; erlaubte Typen, MIME/Signature/Größe,
Quarantäne/Scanner, atomare Speicherung außerhalb Webroot, Download mit Policy und
Ablaufprüfung, Multi-/Einzelfileentscheidung laut ADR.

## Voraussetzungen / Abhängigkeiten

04 und 06; Uploadtypen/Limit, Scanner und Storagepfade entschieden; Admin/Melder-Policies
getestet. Phase 03A liefert Umfragen und Teilnehmer-Snapshot. Phase 09 liefert Worker,
07 muss bereits Ablaufzugriff verhindern.

## Arbeitsschritte

1. Report/File Domainmodelle und Use Cases mit Survey-/Teilnahmebezug finalisieren.
2. Storage-Port und lokaler Adapter mit temp/quarantine/active-Lebenszyklus.
3. Streaming-Uploadlimits in Web/Nginx und Application (später Proxykonfiguration).
4. Scanner-Adapter fail-closed und Metadaten/Status-Transition.
5. Owner-/Adminlisten und nicht-öffentlichen, streamenden Downloadendpunkt.

## Betroffene Projekte / Dateien

Alle Projekte; EF-Migration, FileStorage/Scanner/Repositories, Web-Seiten/Endpoints,
Konfiguration, bösartige und große Testfixtures.

## Sicherheitsanforderungen

Kein Benutzerpfad, Traversal/Symlink-Schutz, temporäre Datei-Permissions, Content-Type/Typ
nicht vertrauen, Archive-/Bombengrenze, ETag/Cache mit Ablauf, NoSniff und Attachment,
Path nicht leaken, Antivirusfehler blockiert Freigabe.

## Tests

Uploadgrenze/-typ, Polyglot/Traversal, leere/doppelte Datei, Scannerfehler, teilweise
Dateisystem-/DBfehler, fremder Download, abgelaufener Zugriff, paralleler Upload/Delete,
Owner- und Admin-Ansichten, keine Anlage ohne Teilnahme, keine zweite Meldung pro Umfrage.

## Akzeptanzkriterien / Definition of Done

Nur Teilnehmer kann eigene Umfragemeldung anlegen/sehen/downloaden, ADMIN alle zulässig;
pro Umfrage existiert je Melder maximal eine Meldung; Dateien nie im Webroot; Ablauf wird
ab Upload zuverlässig gesetzt; Defekte Uploads werden nicht aktiv.

## Risiken

Malware, Speicher-/Inodesperre, große Requests, File/DB-Konsistenz. **Komplexität: XL.**
