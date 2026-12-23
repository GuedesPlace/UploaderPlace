# PHASE 00 – Masterplan und Architekturplanung

## Ziel

Sämtliche fachlichen, technischen, Sicherheits- und Betriebsanforderungen vor jeder
Implementierung in einem prüfbaren Masterplan festhalten.

## Anforderungen

Vollständige Pläne für Architektur, Identität, MFA, Rollen, Upload, Resultate, Retention,
Fluent UI, Linux-Installation, Betrieb, Backup/Restore und alle Phasen. Keine Software
installieren oder Anwendung implementieren.

## Voraussetzungen / Abhängigkeiten

Problemstellung und leeres Repository; keine technische Vorgängerphase. Offizielle
Fluent-UI-/NuGet- und .NET-10-Quellen werden bei Planung verifiziert.

## Arbeitsschritte

1. Acht Fachpläne und Masterplan erstellen.
2. 18 einzeln umsetzbare Phasenspezifikationen erstellen (inklusive `PHASE-03A`).
3. Architekturentscheidungen, offene Fragen und Risiken dokumentieren.
4. Fortschritt initialisieren und Anforderungsabdeckung querprüfen.

## Betroffene Projekte / zu erstellende Dateien

Kein `src`/`tests`-Projekt. Dateien: alle `docs/*.md`, `docs/phases/PHASE-00.md` bis
`PHASE-16.md` sowie `docs/phases/PHASE-03A.md`.

## Sicherheitsanforderungen

Security-by-design, keine erfundenen Paketversionen/Secrets, kein Produktivzugriff,
dokumentierte Trust Boundaries, MFA-Pfade und Retention-Invarianten.

## Tests

Dokumentationsprüfung: Dateien vorhanden, keine Platzhalter, Statuswerte gültig, alle
Phasen enthalten Pflichtabschnitte, Anforderungsmatrix quergelesen. Kein Build erforderlich.

## Akzeptanzkriterien / Definition of Done

Alle im Auftrag geforderten Dateien existieren; `PROGRESS.md` markiert 00 `COMPLETED` und
01–16 `NOT_STARTED`; Anforderungen, Risiken und offene Entscheidungen sind auffindbar;
keine Implementierungs-/Deployänderung.

## Risiken

Zukünftige Paket-/Patchänderungen und unentschiedene Betriebsparameter. **Komplexität: M.**
