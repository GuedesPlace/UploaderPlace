# PHASE 04 – Rollen und Berechtigungen

## Ziel

ADMIN/MELDER-Policies und Resource-Based Authorization zentral und vollständig erzwingen.

## Anforderungen

Identity-Rollen, named Policies, Ownership-/Resource-Handler, Administration, aktiver/MFA-
Status. Jede künftige Operation nutzt dieselben Authorization-Guards für Gruppen,
Umfragen, Umfrageteilnahmen, Meldungen, Uploads und Resultate.

## Voraussetzungen

03A abgeschlossen und gültige Identity-Principals verfügbar.

## Abhängigkeiten

04 ist Voraussetzung für 05–11; Rechteobjekte werden bei Gruppen/Umfragen/Reports/Results
erweitert.

## Arbeitsschritte

1. Rollen und Policy-Namen in Application zentralisieren.
2. `IAuthorizationHandler` für Eigentum, Gruppenverwaltung, Snapshot-Teilnahme und
   Ablaufregeln implementieren.
3. Sensible Endpoints und Blazor-Use-Cases autorisieren.
4. Policy-Matrix als Testdaten und Dokumentation pflegen.
5. Account-/MFA-Anforderung nach Status modellieren.

## Betroffene Projekte / Dateien

Application/Authorization, Infrastructure/Identity, Web Endpoints/Components,
Unit-/Integrationstests.

## Sicherheitsanforderungen

Default-deny, serverseitige Resource-ID-Prüfung, keine Rollenmanipulation durch UI,
neutrale 403/404-Strategie gegen Enumeration, keine Zeit-/Expiry-Lücke.

## Tests

Positiv/negativ pro Rolle und Ressource: fremde Gruppe/Umfrage/Teilnahme/Meldung/Datei/
Resultat, deaktiviertes Konto, fehlende MFA, nicht veröffentlichte Ergebnisse, direkte
Handler-/Endpoint-Nutzung.

## Akzeptanzkriterien / Definition of Done

Matrix vollständig; jeder sensible Handler verweigert ohne autorisiertem Principal; Tests
decken IDOR; kein „nur UI ausgeblendet“-Pfad.

## Risiken

Policy-Doppelung und versäumte neue Endpunkte. **Komplexität: L.**
