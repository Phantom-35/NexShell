# Projektstatus

**Stand 2026-12-01.** Foundation, Smart Dock und Phase 3 Dynamic Notch sind umgesetzt und lokal geprüft.

## Erledigt

- Ausführbare WPF-Anwendung für Windows 11 x64 mit Dynamic Notch, schwebendem Smart Dock und zentralen Einstellungen. Das Buildziel ist .NET 10 Desktop ab Windows-Build 26100.
- Instanzschutz mit Wiederöffnen des vorhandenen Settings Centers, Tray, geordnetem Beenden, lokalem Logging und wiederherstellbaren Einstellungen.
- Designsystem mit Dunkel/Hell/System, fünf Akzenten, Größenreglern, unabhängiger Sichtbarkeit und reduzierter Bewegung.
- Gemeinsame Monitorwahl und Positionierung im Windows-Arbeitsbereich. Die Windows-Taskleiste blieb bei der lokalen Prüfung geometrisch unverändert.
- Release-Build mit 0 Warnungen und Fehlern, 12 von 12 automatisierten Prüfungen, Live-Prüfung auf zwei Monitoren mit 96 DPI und erfolgreichen Starts aus dem Dock. [Tests und Messungen](TESTING.md)
- Obsidian-Notizen an Scope, Entscheidungen und Ergebnisse angepasst. [Vault-Start](START.md)
- App-Suche für Windows-Apps, Icon-Cache, bis zu zwölf Pins, Drag-and-drop, laufende Fenster mit Gruppen und aktivem Indikator, Fensterwechsel, Minimize/Restore, Uhr, Schnellzugriffe, Auto-Hide und optionale DWM-Vorschau. Build und Prüfergebnisse stehen im Testprotokoll. [Smart Dock](SMART_DOCK.md) · [Testprotokoll](TESTING.md)
- Ereignisbasierte Dynamic Notch mit echter Mediensteuerung, Core Audio, Energiehinweisen, optionalem Bluetooth-Status und einer Capability-Prüfung für interne Helligkeit. Umschaltbare Notch-Module, priorisierte Hinweise und Schema 3 für die Einstellungen. Release mit 0 Warnungen und 0 Fehlern, 28 von 28 automatisierten Prüfungen bestanden. [Dynamic Notch](DYNAMIC_NOTCH.md) · [Tests](TESTING.md)

## Offene Entscheidungen und Nachweise

| Thema | Benötigter Nachweis oder Entscheidung |
| --- | --- |
| Fenstertechnik | Reale Misch-DPI- und Hotplug-Prüfung, Explorer-Neustart sowie Abnahme auf Windows-Build 26100. |
| Bedienbarkeit | Komplettdurchlauf mit Narrator und Windows-Kontrastdesigns. |
| Medien und Hardware | Spotify, Notebook-Akku und Helligkeit, physisches Bluetooth-Pair und Standby/Wiederaufnahme auf geeigneter Hardware abnehmen. |
| Windows-Shell | AppBar und Taskleisten-Ersatz sind Untersuchungen. Für eine optionale Änderung fehlen der live geprüfte Rückbau und eine geeignete Testumgebung. |
| Performance | Kurze Leerlaufstichproben liegen vor. CPU, RAM, Kaltstart und Framezeiten noch nach dem vollständigen Messplan erheben. |
| Integrationen mit erhöhtem Aufwand | Windows-HUD-Unterdrückung, Taskleisten-Ersatz, systemweite Datenschutzindikatoren und Phone Connect vor Implementierung gesondert bewerten. |

Phase 4 wartet auf einen separaten Entwicklungsauftrag. Die Roadmap und die technische Recherche halten die offenen Arbeiten fest. [Roadmap](ROADMAP.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
