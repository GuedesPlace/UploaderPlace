# PHASE 13 – Nginx, systemd und TLS

## Ziel

Produktionsfähigen Reverse Proxy, TLS, Härtungsheader, systemd-Lebenszyklus und journald-
Betrieb bereitstellen.

## Anforderungen

Kestrel Loopback/Unix Socket, Nginx HTTPS/Redirect, Forwarded Headers vertrauensbegrenzt,
Uploadlimit/Timeout/WebSocket, systemd Restart/Hardening, TLS-Zertifikatsablauf/Erneuerung,
journald.

## Voraussetzungen / Abhängigkeiten

12; Domain/DNS, Zertifikatsweg, Uploadgrenze, OS-/Nginx-/systemd-Version und Firewallplan.

## Arbeitsschritte

1. Produktionskonfiguration für Kestrel und Forwarded Headers.
2. `meldeplattform.service` mit Start-/Health-/ReadWrite-/Sandboxoptionen.
3. `nginx.conf` Site mit TLS, Redirect, Headern, Limits, Proxy und Blazor-Circuit.
4. ACME/interne PKI-Erneuerung plus Alert/Permissions.
5. Installer/-Update-Hooks, `nginx -t`, Unit-Verifikation und Smoke-Test.

## Betroffene Projekte / Dateien

`deploy/linux/meldeplattform.service`, `nginx.conf`, install/update-Hooks, Web
ForwardedHeader/HSTS-Settings, DEPLOYMENT/OPERATIONS.

## Sicherheitsanforderungen

HSTS/CSP/Nosniff/Frame/Referrer/Permissions, TLS 1.2+, keine schwachen Cipher, nur
vertrauenswürdige Proxy-IPs, Kestrel nicht extern, minimale systemd-Sandbox, keine
Zertifikatsschlüssel im Git oder mit falschen Rechten.

## Tests

Systemd Unit `verify`, Nginx Syntax und HTTP/TLS-Integration, Header-/Redirect-Tests,
Blazor Circuit/Upload über Proxy, Rechte/Capabilities, Restart bei Crash, TLS-Renewal-Test.

## Akzeptanzkriterien / Definition of Done

Externer Zugriff nur HTTPS; Service startet automatisch und restartet; Kestrel ist intern;
Security-Header und Erneuerung funktionieren; Logs im Journal.

## Risiken

Falsches Forwarded-Trust, TLS-Unterbrechung, zu enger systemd-Sandbox, Circuit-Timeout.
**Komplexität: XL.**

