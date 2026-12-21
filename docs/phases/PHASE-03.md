# PHASE 03 – ASP.NET Core Identity

## Ziel

Lokale Benutzeridentität, sichere Cookies und persistierte .NET-10-Identity-Funktionen
einrichten; noch keine Freischaltungs-UI.

## Anforderungen

Identity mit PostgreSQL EF Store, `IdentitySchemaVersions.Version3` für Passkeys, starke
Hash-/Lockout-/Tokenprovider-Defaults, `SignInManager`, Data Protection, sichere Cookies, begrenzte
Benutzerfelder, keine externe Registrierung/IdP.

## Voraussetzungen / Abhängigkeiten

01–02 abgeschlossen, PostgreSQL-Migrationstest, Identity-API-Kompatibilität .NET 10 geprüft.

## Arbeitsschritte

1. `ApplicationUser`/Rollen, `IdentityUserPasskey<TKey>` und Identity-Schema migrieren.
2. `AddIdentity`/Cookie/DataProtection mit validierter Umgebung konfigurieren.
3. Systemstart bei fehlerhaften Keys/Connection fehlschlagen lassen.
4. Interne Login-/Logout-/Lockout-Use-Cases anlegen.
5. Seed nur für explizit geschützten Bootstrap-Admin entwerfen; kein statisches Passwort.

## Betroffene Projekte / Dateien

Domain, Infrastructure Identity, Application Ports, Web Identity-Komposition/Endpunkte,
Tests/IdentityFixtures, neue Migration, sichere Konfigurationsvorlagen.

## Sicherheitsanforderungen

Secure/HttpOnly/SameSite-Cookies, Antiforgery, neutrale Loginfehler, rate limit/Lockout,
Security Stamp-Revalidierung, persistente Data-Protection-Keys, keine eigene Krypto.

## Tests

Falsches Passwort/Konto, gesperrtes/deaktiviertes Konto, Tokenablauf, Cookieattribute,
Stempelwiderruf, Migration aus leerer DB, Concurrent Login/Lockout.

## Akzeptanzkriterien / Definition of Done

Lokale Anmeldung/Abmeldung technisch funktioniert, aber kein Konto kann ohne nachfolgende
Policies/MFA freigeschaltet produktiv genutzt werden; Security-Checks grün.

## Risiken

Fehlkonfigurierte Cookie-Sitzung, Identity-Schemaabweichung, Bootstrap-Backdoor.
**Komplexität: L.**
