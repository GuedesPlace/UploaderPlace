# PHASE 06 – Benutzerregistrierung und Profile

## Ziel

Admin-geführte Einladung, Aktivierung, Profil, Sperrung/Deaktivierung/Reaktivierung und sichere
Kontowiederherstellung umsetzen; keine öffentliche Registrierung.

## Anforderungen

ADMIN erstellt MELDER-Konto; gehashter, zufälliger, einmaliger und befristeter Link wird
manuell/aus Band übergeben. Bei jeder Einladung ist mindestens eine Gruppenzuweisung
verpflichtend; optional werden offene Umfragen dieser Gruppen ausgewählt, die bei
Annahme direkt als Teilnahme aufgenommen werden. Identitätsbestätigung, Anmeldesetup, MFA
und Freischaltung; Passwortänderung/-reset, Profilgrenzen, Sperrung und Reaktivierung.

## Voraussetzungen / Abhängigkeiten

03A–05 vollständig; Einladungskanal, Gruppenmodell und Profilfelder festgelegt; mindestens
ein Admin-Bootstrap ist sicher vorhanden.

## Arbeitsschritte

1. Use Cases/EF-Entität Einladung mit Token-/Ablauflogik.
2. Admin-Benutzerlisten/-formulare, Gruppenverwaltung und Melder-Pflichtfelder.
3. Aktivierungsseite, Identität und Anmeldesetup, danach MFA-Enrollment.
4. Passwortänderung/Reset und kontrollierte Konto-MFA-Wiederherstellung.
5. Deaktivierung, Session-Widerruf, Reaktivierung mit MFA-Statusprüfung.

## Betroffene Projekte / Dateien

Domain/User & Invitation, Application/UserServices, Infrastructure Identity/Repositories,
Web Admin- und Account-Seiten, neue Migrationen, Unit-/Integrationstests.

## Sicherheitsanforderungen

Keine Enumeration/Offenregistrierung; Token nur Hash/kurzer TTL; Einmalgebrauch; MFA lässt
sich beim Invite nicht überspringen; Recovery-Zwei-Personen-Prinzip; kein Token in Logs;
MELDER darf weder Rolle noch fremdes Profil ändern.

## Tests

Invite Ablauf, Mehrfachgebrauch, fremder Link, disabled User, Session-Widerruf, Profile-IDOR,
Gruppenzwang bei Einladung, optionale Auswahl offener Umfragen, Passwort-/MFA-Reset, kein
Selbstregistrierungs-Endpunkt, Adminrechte positiv/negativ.

## Akzeptanzkriterien / Definition of Done

Nur ADMIN kann Konto anlegen/freischalten; Aktivierung ohne vollständige MFA nicht möglich;
manuelle Übergabe funktioniert ohne E-Mail; alle Mutation/Audit-Hooks vorbereitet.

## Risiken

Tokenweitergabe, Enumeration, Administrations-Single-Point-of-Failure. **Komplexität: L.**
