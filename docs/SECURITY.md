# Sicherheitskonzept

## Trust Boundaries und Leitprinzip

Internet → Nginx → Kestrel → autorisierte Fachlogik → PostgreSQL/Dateisystem sind getrennte
Vertrauenszonen. Jede Eingabe wird als nicht vertrauenswürdig behandelt. Standard ist
Verweigerung, temporäre Rechte werden nicht erteilt, und UI-Entscheidungen ersetzen niemals
serverseitige Authorization.

## Authentifizierung

ASP.NET Core Identity ist der einzige Identitätsdienst. Neue Konten werden ausschließlich
durch ADMINs eingeladen. Das Konto ist gesperrt, bis Einladung, Identitätsbestätigung und
MFA-Einrichtung abgeschlossen sind. Passwörter nutzen die integrierten Identity-Hasher,
Passwortregeln und integrierten Tokenprovider; eigene Kryptografie ist verboten.

Einladungen verwenden mindestens 128 Bit CSPRNG-Zufallsdaten, URL-sichere Kodierung, werden
gehasht gespeichert, haben kurze Ablaufzeit, verbrauchen sich bei Erfolg und werden bei
Deaktivierung/Neuausstellung ungültig. Links werden nicht gemailt oder geloggt, sondern vom
ADMIN über einen getrennten vertrauenswürdigen Kanal übergeben. Antiforgery und neutrale
Antworten begrenzen Enumeration.

### MFA

Freigeschaltete Konten benötigen einen von zwei Pfaden:

1. **Passkey mit Benutzerverifikation:** Bevorzugt; Identity-Passkey-APIs erstellen/prüfen
   Challenges, Signaturen, RP-ID/Origin und User Verification. Attestation ist kein
   Identitätsersatz und wird nur bei dokumentiertem Bedarf ausgewertet.
2. **Passwort + TOTP:** Eingebauter Identity-TOTP-Zeitrahmen, Replay-Abwehr soweit verfügbar,
   begrenzte Versuche, QR-Geheimnis nur während Einrichtung, anschließend nicht ausgeben.

Recovery Codes sind hohe Geheimnisse, werden nur gehasht gespeichert und nur in begrenzter
Anzahl ausgegeben. Sie unterstützen ausschließlich einen kontrollierten Prozess: Konto
bestätigen, Session widerrufen, Passwort ggf. neu setzen, neuen zweiten Faktor registrieren
und MFA vor Freischaltung verifizieren. Ein Recovery Code allein meldet nicht an.

Bei MFA-Wiederherstellung gelten mindestens zwei unabhängige menschliche/administrative
Prüfschritte. ADMINs werden bevorzugt Passkeys zugewiesen; kein ADMIN darf seine eigene
Kontowiederherstellung vollständig freigeben.

## Autorisierung

Rollen `ADMIN` und `MELDER` werden über Identity und Policies erzwungen. Feingranulare
Policies schützen Ressourcen:

- ADMIN verwaltet Gruppen, Gruppenmitgliedschaften, Umfragen und deren Teilnehmer-Snapshots.
- Ein MELDER kann in keiner, einer oder mehreren Gruppen sein; bei jeder Einladung ist
  mindestens eine Gruppenzuweisung Pflicht.
- Eine Umfrage gehört genau einer Gruppe; Teilnehmer werden bei Erzeugung als Snapshot
  gespeichert.
- Melder meldet nur `UserId == principal user id`.
- ADMIN darf alle Meldungen, Dateien, Resultate und Audits verwalten.
- MELDER sieht nur eigene Meldungen/Dateien.
- MELDER sieht nur publizierte, umfragegebundene Resultate mit eigener
  `SurveyParticipant`-Zuordnung.
- Pro Umfrage hat ein MELDER maximal eine Meldung; Ergänzungen sind nur bei offener Umfrage
  erlaubt.
- Aktive Rolle, Konto und MFA-Status werden zusätzlich bei jedem sensitiven Use Case geprüft.
- Rückzug, Freischaltung, Reset, Rollenänderung und Einstellungen benötigen explizite Policies.

### Phase-04-Policy-Matrix

| Operation | ADMIN | MELDER | Zusätzlicher Guard |
|---|---|---|---|
| Anmeldestatus prüfen | Ja | Ja | Konto aktiv und E-Mail bestätigt |
| MFA-geschützte Operation | Ja | Ja | TOTP oder Passkey konfiguriert |
| Gruppe verwalten | Ja | Nein | Gruppe aktiv |
| Umfrage-/Teilnahmesicht | Ja | Nur Snapshot-Teilnahme | Keine dynamische Neuberechnung |
| Offene Umfrage bearbeiten | Ja | Nein | Umfragestatus `Open` |
| Meldung/Datei ansehen | Ja | Nur Eigentümer | Ablauf bei jedem Zugriff prüfen |
| Ergebnis verwalten | Ja | Nein | Umfragegebundene Resultatstatuslogik |
| Veröffentlichtes Ergebnis ansehen | Ja | Nur veröffentlichter Snapshot-Teilnehmer | `Published` und Teilnahme erforderlich |

Die named Policies heißen `Authenticated`, `ActiveAccount`, `ActiveMfaAccount`,
`AdminOnly`, `ReporterOnly` und `AdminOrReporter`. Resource-Handler prüfen zusätzlich
serverseitige Benutzerstatus-, Rollen-, Eigentums-, Teilnahme- und Ablaufdaten. UI-
Verbergung oder Rollenbehauptung im Client ersetzt diese Checks nicht.

Blazor-UI und API-Endpunkte verwenden dieselben Application-Services/Authorization-Handler.
Download-Endpunkte setzen `Content-Disposition: attachment`, `nosniff` und akzeptieren nur
serverseitig ermittelte Datei-IDs.

## Session- und Browser-Schutz

Cookies sind `Secure`, `HttpOnly`, `SameSite=Lax` oder strenger, mit Host-spezifischem
Namen/Pfad. Absolute und inaktive Session-Timeouts sind kurz; sensible Aktionen erzwingen
frische MFA-Reauthentifizierung. Bei Passwort/MFA/Deaktivierung werden Sessions/Stamps
widerrufen. Data-Protection-Keys liegen persistent außerhalb des Web-Contents, sind
dateisystemgeschützt und Bestandteil eines verschlüsselten Backups.

Blazor Interactive Server und Formularendpunkte nutzen Antiforgery. Nginx setzt HSTS,
CSP mit so wenig Ausnahmen wie möglich, `X-Content-Type-Options`, Referrer- und
Permissions-Policy sowie sichere Frame-Regeln. Secrets gelangen über rootlesbare
Umgebungs-/systemd-Credentials-Datei und nie in Git, Kommandozeile oder Logs. PostgreSQL
verwendet least privilege.

## Upload- und Dateisicherheit

- Keine benutzerdefinierten Pfade; zufällige serverseitige Datei-ID und interne Verzeichnisteilung.
- Erlaubnisliste für Formate, Größenlimit in Nginx/Kestrel/Fachlogik, Streaming ohne
  unkontrolliertes In-Memory-Laden.
- Suffix, Content-Type und Datei-Signatur prüfen; Polyglot-/ZIP-Bomben-Größen und ggf. Archive
  nach Vorgabe behandeln.
- In Quarantäne schreiben, Malware-Scan ausführen, danach atomar in produktiven Speicher
  verschieben. Bei Scanner-Ausfall fail closed.
- Dateirechte `0600`, Verzeichnisse `0700` für Dienstbenutzer; keine Ausführung oder symlink.
- Optional At-Rest-Verschlüsselung über bewährtes OS/Volume-Konzept; Schlüssel getrennt von Daten.
- Downloads/Abfragen prüfen Ablauf vor jedem Zugriff.

## Brute Force, Missbrauch und Audit

Identity-Lockout, IP-/Konto-Rate-Limits und Nginx-Limits ergänzen sich. Wiederherstellung und
Einladung werden verzögert und geben keine Kontoexistenz preis. Audit protokolliert Ereignis,
Zeit UTC, Actor, Ziel, Ergebnis und Korrelations-ID, aber nie Passwörter, TOTP, Tokens,
Passkey-Challenges oder Dateiinhalte. Mutationen sind unveränderlich zusätzlich zur
Plausibilitätsprüfung des Logs. Personen- und Datei-Metadaten werden nur zweckgebunden
gespeichert.

## Bedrohungsmodell und Mindestkontrollen

| Risiko | Kontrolle | Nachweis |
|---|---|---|
| Kontoübernahme | Passkey bevorzugt, TOTP, Rate-Limit, sichere Recovery | Security- und E2E-Tests |
| IDOR / Rechteausweitung | Policies + Ownership-Handler | negative Integrationstests |
| Upload-Malware / Traversal | Allowlist, Scanner, neue IDs, Quarantäne | bösartige Fixtures |
| Session-/CSRF-Angriff | Cookie-Härtung, Antiforgery, CSP | Security-Header-/E2E-Tests |
| Datenüberschreitung | Query-Level-Expiry, Worker, Backup-Retention | Zeitreise-/Restore-Tests |
| Secret-Leak | Permissions, Secret-Scan, Redaction | CI-/Deployment-Checks |
| Datenbank-/OS-Kompromittierung | Härtung, least privilege, Firewall, Updates | Install-/Härtungscheck |
| Lösch-/Restore-Fehler | Idempotenz, Hash/Counts, Restore-Drill | operative Tests |

Vor Phase 16 erfolgen Threat-Model-Review, Abhängigkeits-/Secret-/SAST-/CodeQL-Prüfung,
Penetrationstest relevanter Auth-/Upload-/IDOR-Pfade und dokumentierte Behebung. Risiken,
die nicht beseitigt werden, benötigen bewusste Annahme mit Eigentümer und Ablaufdatum.
