# Datenaufbewahrung und Löschung

## Verbindliche Policy

Gemeldete Rohdaten dürfen höchstens sechs Kalendermonate gespeichert werden.
Technischer Referenzzeitpunkt ist der Zeitpunkt des **ersten erfolgreichen Uploads**.
`ExpiresAtUtc = Uploadzeitpunkt + 6 Kalendermonate`. Technische Speicherung und Vergleich
erfolgen in UTC; die fachliche Inputzeitzone bleibt UTC, sofern für Melder ein explizites
Business-Kalenderprofil später entschieden wird.

## Monatsendenregel

Die Addition ist kalenderarithmetisch: Monat plus sechs, Tag auf den letzten gültigen Tag
des Zielmonats begrenzen. Beispiele:

- 31.08. + 6 Monate → 28.02. bzw. 29.02. im Schaltjahr, gleiche Uhrzeit UTC.
- 30.11. + 6 Monate → 30.05.
- 29.02. + 6 Monate → 29.08.

Die Funktion wird in einer zentralen Domain-Komponente umgesetzt und mit Grenzfällen und
Zeitzoneninvarianten getestet. `ExpiresAt` wird nach Upload nie durch Neuverarbeitung,
Korrektur, Download oder Veröffentlichung verlängert.

## Sofortige Zugriffssperre

Einzelne Queries sind nicht ausreichend. Meldungs-/Dateirepositories, Resultatzuordnung,
Download-Endpunkt und fachliche Policies prüfen `ExpiresAt > UtcNow` in jedem Zugriffspfad.
Einfachster sicherer Default ist `where expiry > now`; fehlende/ungültige Werte werden nicht
zugelassen. Eine Meldung kann nach Ablauf nur in minimierter administrativer
Lösch-Administration auftauchen. Cache-Key/ETag darf nie das Ablaufdatum umgehen.

## Lösch-Worker

Ein `BackgroundService` läuft periodisch mit konfigurierbarer, kleiner/skalierbarer Charge.
Er:

1. sperrt/markiert fällige Meldungen transaktional als zu löschend,
2. entfernt temporäre/quarantänisierte Dateien,
3. löscht oder überschreibt Dateien entsprechend Storage-Medium und verifiziert Verschwinden,
4. löscht zugehörige Metadaten/Blobs bei erfolgreichem File-Delete,
5. schreibt minimales Retention-Audit ohne Rohdaten,
6. plant fehlgeschlagene Vorgänge mit exponentiellem, begrenztem Retry und Alarm.

Alle Schritte sind idempotent und dürfen nach Restart wiederholt werden. Fehlende Datei gilt
als bereits gelöscht; inkonsistente Zustände werden sichtbar, nicht still ignoriert.
Konkurrenz wird mittels Claim-Lease/Versionsprüfung verhindert. Worker-Ausfall alarmiert;
eine Zugriffssperre bleibt trotzdem wirksam.

## Datenklassen und getrennte Regeln

- **Rohdaten und Meldungsdateien:** höchstens sechs Kalendermonate; kein Verlängerungsweg.
- **Technische Metadaten:** nur unverzichtbare Lösch-/Auditdaten; personenbezogene Inhalte,
  Dateinamen und Hashes nach Ablauf löschen.
- **Publizierte Resultate:** eigener, vom Betreiber genehmigter Zeitraum, aber sie dürfen
  keine Rohdaten, Datei-Kopien, Originalbeschreibungen oder unzulässige abgeleitete
  Datensätze enthalten. Ein Resultat wird zurückgezogen/angepasst, wenn sein Inhalt nur
  mit Rohdaten verifiziert oder gesetzlich geschützt bleiben müsste.
- **Konten/Audit:** getrennte minimalistische Policy; niemals als Ersatz zur Aufbewahrung
  gemeldeter Rohdaten benutzen.

## Backups und Restore

Backups liegen verschlüsselt, mit Versionsbestand, separaten Schlüsseln und Zugriff nur für
Recovery-Rollen. Datenbank- und Dateispeicher-Backup werden konsistent versioniert.
Die Aufbewahrung jedes Backups plus Restore-Fenster darf nicht dazu führen, dass gemeldete
Daten länger als sechs Monate produktionszugänglich sind. Ziel ist eine kurze Rollierfolge;
Backups, die das Ablaufdatum übersteigen, müssen entweder gelöscht oder vor Rückspeichern
so verarbeitet werden, dass alle abgelaufenen Rohdaten aus DB und Files entfernt werden.
Nach Restore läuft sofort „expired purge“ **vor Freischaltung des Dienstes**.

Backup-Verschlüsselungsschlüssel, Data-Protection-Keys und Daten haben getrennte
zugriffsgeschützte Ablage. Restore-Staging ist nicht mit Web/Pfad verbunden. Löschprotokoll,
temporäre Dumps, entpackte Archive, Upload-Temp und lokale Recovery-Kopien folgen derselben
Frist bzw. werden sofort nach Prüfung vernichtet.

## Tests und Nachweise

Zeitreise-Tests für Monatsende, Anfrage exakt bei Ablauf, vor Worker-Lauf, mehrere Dateien,
partielle Löschung, Wiederholung, Worker-Restart, fehlende Datei, Datenbankfehler und
gleichzeitige Downloads. Restore-Test setzt absichtlich abgelaufene Daten ein und prüft,
dass der Dienst sie nicht bereitstellt und der Worker sie entfernt. Operativ werden
monatlich Ablaufbericht, Backup-Alter und Lösch-Fehler überwacht; vierteljährlich Restore.

