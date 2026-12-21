# PHASE 05 – MFA und Passkeys

## Ziel

Für alle Konten verpflichtende, nicht umgehbare MFA mittels Passkey+UV oder Passwort+TOTP,
Recovery und sichere Sessions realisieren.

## Anforderungen

.NET-10 Identity Passkey-APIs und `IUserPasskeyStore<TUser>`, TOTP/QR, Recovery Codes,
MFA-Registrierungs-/Reauth-Flows, Brute-Force-Schutz, Session-Zeitout, bevorzugte Admin-Passkeys. Passkey ist primäre
phishingresistente Authentisierung; TOTP ergänzt Passwort. Recovery meldet allein nicht an.

## Voraussetzungen / Abhängigkeiten

03–04; HTTPS-fähige Domain für WebAuthn; `IdentitySchemaVersions.Version3` und
`AspNetUserPasskeys`-Migration; Passkey-RP-ID/Origin-Entscheid.

## Arbeitsschritte

1. Zwei explizite Sign-in-Flows und gemeinsame Freischaltungsinvariante implementieren.
2. Passkey Registration/Assertion mit Identity `SignInManager`-APIs und Benutzerverifikation.
3. TOTP-Einrichtung/Bestätigung und gehashte Recovery Codes.
4. Wiederherstellung mit Vier-Augen-/MFA-Neusetup-Prozess, Session-Stempel widerrufen.
5. Absolute/Idle-Timeouts, frische Auth für sensible Aktionen, Rate Limits konfigurieren.

## Betroffene Projekte / Dateien

Application Auth use cases, Infrastructure Identity options/store/migration, Web Identity
Pages/JS-Minimalbrücke für WebAuthn, Tests; Konfigurationsdokumentation.

## Sicherheitsanforderungen

RP-ID/Origin/Challenge/UV strikt, keine Challenge-/Tokenlogs, keine eigene Kryptografie,
TOTP-Secrets/Recovery nur während Setup anzeigen, Lockout und Schritt-limitiert, kein
Passwort-Reset, Einladung oder Magic-Link umgeht MFA.

## Tests

Passkey-Options/negatives Assertion-Result, TOTP gültig/abgelaufen/Replay, Recovery ein-/mehrfach,
MFA-Pflicht pro Endpunkt, Session-Timeout, Stempelwiderruf, Brute-Force, CSRF.

## Akzeptanzkriterien / Definition of Done

Kein freigeschaltetes Konto meldet sich ohne vollständigen Pfad an; Passkey+UV und
Passwort+TOTP end-to-end erfolgreich; Recovery führt nur zur Neuregistrierung; Threat-
Review dokumentiert.

## Risiken

Falsche RP-ID, Browser-/Authenticator-Kompatibilität, Verwechslung Passkey und 2FA.
**Komplexität: XL.**
