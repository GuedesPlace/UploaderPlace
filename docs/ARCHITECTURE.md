# Architektur

## Zielbild

Die Anwendung ist ein modularer Monolith. Eine einzelne ASP.NET-Core-Deployment-Einheit
vereinfacht Betrieb und Transaktionen, während Projektgrenzen die spätere Änderung einzelner
Adapter ermöglichen. Serverseitiges Rendering und Interactive Server vermeiden einen
öffentlichen Anwendungs-API-Client; alle Browser-Ereignisse landen in autorisierten
Server-Handlern.

## Projektverantwortung

### `Meldeplattform.Domain`

Nur fachliche Entitäten, Value Objects, Enums, Domänenereignisse und Invarianten. Keine
Abhängigkeit von EF Core, Identity, Dateisystem, HTTP oder Blazor. Gruppen,
Gruppenmitgliedschaft, Umfrage, Umfrageteilnahme (Snapshot), Meldung, Datei-Metadatum,
Resultat und Retention-Regeln leben hier.

### `Meldeplattform.Application`

Anwendungsfälle und orchestrierende Dienste, DTOs, Validierung, Repository-/Storage-Ports,
Authorization-Requirements und Transaktionsgrenzen. Keine Nginx-, systemd- oder
UI-Abhängigkeit. Upload und Ergebnisveröffentlichung werden als transaktionale Use Cases
modelliert.

### `Meldeplattform.Infrastructure`

Implementiert EF-Core-Repositories, PostgreSQL-Mapping, Identity-Stores, lokale Storage-
Adapter, Antivirus-Adapter, Warteschlange/Retry, Audit-Ausgabe und `BackgroundService`.
Framework-spezifische Abhängigkeiten bleiben hier. Datenbankverbindungs- und
Schlüsselmaterialien werden nur aus geschützten Laufzeitquellen gelesen.

### `Meldeplattform.Web`

Blazor Web App (Interactive Server), Composition Root, `Identity`-Integration, Fluent-UI-
Komponenten, autorisierte Endpunkte, Cookie-/CSRF-Konfiguration, Health Checks und
Fehlerseiten. UI-Seiten prüfen keine Berechtigung ausschließlich im Client.

## Zielbaum

```text
src/
  Meldeplattform.Domain/
  Meldeplattform.Application/
  Meldeplattform.Infrastructure/
  Meldeplattform.Web/
tests/
  Meldeplattform.UnitTests/
  Meldeplattform.IntegrationTests/
docs/
  phases/
deploy/linux/
```

Abhängigkeitsrichtung: `Web → Application → Domain`; `Infrastructure → Application/Domain`;
`Web` komponiert `Infrastructure`. Domain bleibt frameworkfrei. Architekturtests verhindern
spätere unzulässige Referenzen.

## Laufzeitkomponenten

```text
Browser --HTTPS--> Nginx --loopback HTTP--> Kestrel/Blazor
                                             |-- PostgreSQL (lokal/loopback)
                                             |-- lokaler Dateispeicher
                                             |-- Data Protection Keys
                                             `-- journald
```

Nginx terminiert TLS, begrenzt Request-Größe und Header und leitet nur an Loopback weiter.
Kestrel ist nicht öffentlich. Die Datenbank akzeptiert nur lokale Verbindungen, sofern kein
begründetes Remote-Setup freigegeben wurde.

## Zentrale Datenflüsse

1. **Anmeldung:** Identity validiert Benutzerstatus, Sperre und einen der zwei erlaubten
   Faktorenpfade (Passkey+UV oder Passwort+TOTP). Das Session-Cookie wird erst danach
   ausgestellt. Recovery ist ein kontrollierter Neusetup-Pfad, keine direkte Authentisierung.
2. **Einladung:** ADMIN erzeugt Konto und einmaligen, zufälligen, gehashten, befristeten
   Token, weist mindestens eine Gruppe zu und kann offene Umfragen dieser Gruppen für die
   Übernahme bei Annahme auswählen. Der MELDER setzt Zugangsdaten/MFA auf und wird erst
   nach MFA-Bestätigung aktiviert.
3. **Umfrage:** ADMIN erstellt eine Umfrage aus genau einer Gruppe. Dabei wird ein
   Teilnehmer-Snapshot aus den aktiven Gruppenmitgliedern erzeugt. Spätere Änderungen an
   Gruppenmitgliedschaften ändern bestehende Teilnehmer-Snapshots nicht.
4. **Upload:** Request-Limit, MIME/Magic/Dateinamensvalidierung, Virusscan-Quarantäne und
   atomarer Stream in eine neue zufällige Datei. Metadaten und `Uploaded`-Status werden
   transaktional gespeichert; niemals wird ein Nutzerpfad verwendet.
5. **Zugriff:** Jeder Download prüft Benutzerstatus, Policy, Besitzer/Umfrageteilnahme,
   Umfragestatus und
   `ExpiresAt > now`; danach wird die Datei streamend, ohne Browserpfad oder offenes
   Static-File-Verzeichnis, ausgegeben.
6. **Resultat:** ADMIN arbeitet im Entwurf, markiert bereit, validiert den
   Teilnehmer-Snapshot der Umfrage und publiziert atomar. MELDER sieht ausschließlich
   `Published` und eigene Umfrageteilnahme.
7. **Retention:** Vor jeder Abfrage wird Ablauf geprüft; ein Worker löscht idempotent Datei,
   DB-Metadaten und bezieht fehlgeschlagene Vorgänge in Retry ein. Backups altern unabhängig
   und dürfen Rohdaten nie länger als sechs Monate wiederherstellen.
   8. **Retention-Purge:** Der `RetentionPurgeHostedService` prüft beim Start und stündlich
     begrenzte Batches abgelaufener Meldungen. `PendingDelete` wird vor Dateibeseitigung
     persistiert; fehlende Dateien und Wiederholungen bleiben idempotent. Nach Dateilöschung
     werden Dateimetadaten und Meldungsdatensatz gemeinsam aus der Datenbank entfernt.

## Transaktionen und Konsistenz

EF Core bündelt Metadaten- und Statusänderungen. Das Dateisystem ist nicht transaktional;
deshalb werden temporäre Dateien, `Stored/PendingDelete`-Zustände und idempotente
Kompensationsschritte verwendet. Nie darf ein abgeschlossener Dateireferenzdatensatz auf
fehlende oder unsichere Daten verweisen.

## Deploymentmodell

Release-Artefakte werden signiert/verifiziert, in versionsierte Verzeichnisse unter
`/opt/meldeplattform` eingespielt, über einen Symlink atomar umgeschaltet, mit Migrationen
und Health Check validiert. Konfiguration liegt unter `/etc/meldeplattform`, Daten unter
`/var/lib/meldeplattform`, Logs im Journal. Der Dienstbenutzer besitzt kein Login-Shell,
kein Home und keine Schreibrechte außerhalb seiner Daten-/Key-Verzeichnisse.

## Erweiterbarkeit und Nichtziele

Ports kapseln Dateispeicher und Scanner, damit eine spätere Umsetzung möglich bleibt,
ohne den Fachkern zu ändern. Microservices, Cloud-Identity, öffentliche APIs, Event
Streaming und Container sind Nichtziele. Interaktive Blazor-Verbindungen müssen für
gewünschte Lastgrenzen getestet und bei Bedarf horizontal skaliert werden; hierfür sind
Data-Protection- und Session-Persistenz früh kompatibel zu gestalten.
