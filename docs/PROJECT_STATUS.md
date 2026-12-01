# Projektstatus

**Stand 2026-12-01.** Foundation bis Phase 4 sind umgesetzt. Die Windows-Anwendung hat Version 0.4.0. [Öffentliches Repository](https://github.com/Phantom-35/NexShell)

## Erledigt

- Ausführbare WPF-Anwendung für Windows 11 x64 mit Dynamic Notch, schwebendem Smart Dock und zentralen Einstellungen. Das Buildziel ist .NET 10 Desktop ab Windows-Build 26100.
- Instanzschutz mit Wiederöffnen des vorhandenen Settings Centers, Tray, geordnetem Beenden, lokalem Logging und wiederherstellbaren Einstellungen.
- Designsystem mit Windows, Hell, Dunkel und benutzerdefiniertem Modus, fünf Presets, eigenen Profilen und unabhängigen Overlay-Einstellungen. Live-Vorschau, Einstellungssuche, Textskalierung, Deutsch und Englisch. [Customization](CUSTOMIZATION.md)
- Unabhängige Monitorwahl, Positionierung im Arbeitsbereich, Dock-Ausrichtung unten links, mittig oder rechts und bis zu 32 Pins mit Überlauf. Die Windows-Taskleiste bleibt im Koexistenzmodus. [Smart Dock](SMART_DOCK.md)
- Konfigurierbare systemweite Kürzel mit Konfliktmeldung, expliziter Autostart für den aktuellen Benutzer und Layout-/Gesamtreset. [Customization](CUSTOMIZATION.md)
- Release-Build mit 0 Warnungen und 0 Fehlern, 35 von 35 Modelltests und praktischer Abnahme mit zwei physischen Monitoren bei 96 DPI. [Tests und Messungen](TESTING.md)
- Obsidian-Notizen an Scope, Entscheidungen und Ergebnisse angepasst. [Vault-Start](START.md)
- Windows-App-Katalog, Drag-and-drop, laufende Fenster mit Gruppen und aktivem Indikator, Fensterwechsel, Minimize/Restore, Uhr, Schnellzugriffe, Auto-Hide und optionale DWM-Vorschau. [Smart Dock](SMART_DOCK.md)
- Ereignisbasierte Dynamic Notch mit echter Mediensteuerung, Core Audio, Energiehinweisen, optionalem Bluetooth-Status und einer Capability-Prüfung für interne Helligkeit. Die priorisierten Hinweise und umschaltbaren Notch-Module sind im Einstellungsschema 4 enthalten. [Dynamic Notch](DYNAMIC_NOTCH.md)

## Offene Entscheidungen und Nachweise

| Thema | Benötigter Nachweis oder Entscheidung |
| --- | --- |
| Fenstertechnik | Reale Misch-DPI- und Hotplug-Prüfung, Explorer-Neustart sowie Abnahme auf Windows-Build 26100. |
| Bedienbarkeit | Komplettdurchlauf mit Narrator und Windows-Kontrastdesigns. |
| Medien und Hardware | Spotify, Notebook-Akku und Helligkeit, physisches Bluetooth-Pair und Standby/Wiederaufnahme auf geeigneter Hardware abnehmen. |
| Windows-Shell | AppBar und Taskleisten-Ersatz sind Untersuchungen. Für eine optionale Änderung fehlen der live geprüfte Rückbau und eine geeignete Testumgebung. |
| Performance | Bei 96 Sekunden Leerlauf stabilisierte sich Phase 4 um 180,5 MiB Working Set. Das Ziel von 150 MiB bleibt offen, ebenso lange Wiederholungstests, Heap-Zeitreihe, Kaltstart und Framezeiten. |
| Integrationen mit erhöhtem Aufwand | Windows-HUD-Unterdrückung, Taskleisten-Ersatz, systemweite Datenschutzindikatoren und Phone Connect vor Implementierung gesondert bewerten. |

Phase 5 wartet auf einen separaten Entwicklungsauftrag. Die Roadmap und die technische Recherche halten die offenen Arbeiten fest. [Roadmap](ROADMAP.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
