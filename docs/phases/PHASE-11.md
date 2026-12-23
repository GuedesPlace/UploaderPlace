# PHASE 11 – Blazor und Fluent UI Oberfläche

## Ziel

Vollständige deutsche, responsive, barrierearme Admin-/Melder-Oberfläche mit Interactive
Server und ausschließlich Microsoft Fluent UI erstellen.

## Anforderungen

Offizielle `Microsoft.FluentUI.AspNetCore.Components`, aktuelle vor Umsetzung verifizierte
stabile Version (Plan 5.1.0), Fluent-Komponenten für Navigation, Formular, Tabelle, Dialog,
Toast, Tabs, Eingaben/Validierung; keine zweite Bibliothek.

## Voraussetzungen / Abhängigkeiten

03–10; funktionale Use Cases und Policies; Fluent-NuGet erneut geprüft.

## Arbeitsschritte

1. Shell/Layout/Navigation, Theme/Brand, responsive Breakpoints und Fehlergrenzen.
2. Admin Dashboard, User/Groups/Surveys/Reports/Results/Audit/Settings; Melder Dashboard,
   eigene Surveys/Reports/Results, Profile/MFA.
3. Fluent-Validierung, Lade-/Fehler-/Leerzustände, Dialogbestätigung und Hinweise.
4. Barriereprüfung Tastatur, Fokus, Labels, Kontrast, Live-/Statusregionen.
5. UI- und Endpunkt-Authorization wiederverwenden; Circuit-/Timeout/Downloadstream prüfen.

## Betroffene Projekte / Dateien

Web Components/Pages/CSS, Application DTOs, optionale Minimalicons, Tests/Playwright-E2E nur
wenn Projektwerkzeug festgelegt. Keine Änderungen an deploy.

## Sicherheitsanforderungen

Kein Client-Trust, Antiforgery, HTML-URL-Encoding, CSP, sichere Datei-Downloads, sensible
Aktionen reauthentifiziert, generische Fehler, keine Tokens in UI/URL.

## Tests

Component-/Application-Tests, Browser E2E für Rollen/negative Navigation, Tastatur,
Responsive, Upload und Publikationsstatus; WCAG-orientierter Audit (mindestens wichtige Pfade).

## Akzeptanzkriterien / Definition of Done

Alle in Auftrag genannten Dashboards vorhanden; ausschließlich eine UI-Komponentenbibliothek;
deutsche Texte; autorisierte und barrierearme Hauptabläufe auf Desktop/Mobil.

## Risiken

Interactive-Server-Circuitlast, Komponentenversionswechsel, Accessibility-Lücken.
**Komplexität: XL.**
