# Projektstatus

**Stand 2026-12-02.** 0.8.0 ergänzt Gaming und Performance im lokalen Arbeitsbaum. Der öffentliche Stand ist 0.5.0 auf `6532a8c`. [Gaming](GAMING.md) · [Phone Connect](PHONE_CONNECT.md) · [Integrated Widgets](WIDGETS.md) · [Redesign](VISUAL_REDESIGN.md)

## Erledigt

- Ausführbare WPF-Anwendung für Windows 11 x64 mit Dynamic Notch, schwebendem Smart Dock und zentralen Einstellungen. Das Buildziel ist .NET 10 Desktop ab Windows-Build 26100.
- Instanzschutz mit Wiederöffnen des vorhandenen Settings Centers, Tray, geordnetem Beenden, lokalem Logging und wiederherstellbaren Einstellungen.
- Designsystem mit Windows, Hell, Dunkel und benutzerdefiniertem Modus, fünf Presets, eigenen Profilen und unabhängigen Overlay-Einstellungen. Live-Vorschau, Einstellungssuche, Textskalierung, Deutsch und Englisch. [Customization](CUSTOMIZATION.md)
- Unabhängige Monitorwahl, Positionierung im Arbeitsbereich, Dock-Ausrichtung unten links, mittig oder rechts und bis zu 32 Pins mit Überlauf. Die Windows-Taskleiste bleibt im Koexistenzmodus. [Smart Dock](SMART_DOCK.md)
- Konfigurierbare systemweite Kürzel mit Konfliktmeldung, expliziter Autostart für den aktuellen Benutzer und Layout-/Gesamtreset. [Customization](CUSTOMIZATION.md)
- Dateiablage per Windows-Drag-and-drop, optionaler verschlüsselbarer Zwischenablageverlauf, Notizen mit Autosave und Aufgaben mit Notch-Erinnerungen. In 0.5.1 sind die Produktivitätsansichten über die Island, Einstellungen und optionale globale Kürzel erreichbar. [Productivity](PRODUCTIVITY.md)
- Release-Build mit 0 Warnungen und 0 Fehlern sowie 67 bestandenen Prüfungen, einschließlich der echten Loopback-TLS-Verbindung und beider Transferrichtungen. [Tests und Messungen](TESTING.md)
- Gaming-Island, lokale Hardware- und Messsitzungen sowie optionale PresentMon-Quelle. [Messquellen](HARDWARE_MONITORING.md)
- Phone Connect mit lokaler WPF-Ansicht, privatem HTTPS, sitzungsgebundenen Transfers und lokal begrenzter Fernsteuerung. [Sicherheitsmodell](PHONE_CONNECT_SECURITY.md)
- Vier einzeln schaltbare Widgets, Kalenderterminliste mit lokalen Aufgaben, Wetter-Opt-in und Fokus-Timer neben Medien. Island First und Dock Second gelten projektweit. [Widget-Bericht](WIDGETS.md)
- Obsidian-Notizen an Scope, Entscheidungen und Ergebnisse angepasst. [Vault-Start](START.md)
- Windows-App-Katalog, Drag-and-drop, laufende Fenster mit Gruppen und aktivem Indikator, Fensterwechsel, Minimize/Restore, Uhr, Schnellzugriffe, Auto-Hide und optionale DWM-Vorschau. [Smart Dock](SMART_DOCK.md)
- Ereignisbasierte Dynamic Notch mit echter Mediensteuerung, Core Audio, Energiehinweisen, optionalem Bluetooth-Status und einer Capability-Prüfung für interne Helligkeit. Die priorisierten Hinweise und umschaltbaren Notch-Module bleiben in Einstellungsschema 5 erhalten. [Dynamic Notch](DYNAMIC_NOTCH.md)

## Offene Entscheidungen und Nachweise

| Thema | Benötigter Nachweis oder Entscheidung |
| --- | --- |
| Fenstertechnik | Reale Misch-DPI- und Hotplug-Prüfung, Explorer-Neustart sowie Abnahme auf Windows-Build 26100. |
| Bedienbarkeit | Komplettdurchlauf mit Narrator und Windows-Kontrastdesigns. |
| Medien und Hardware | Spotify, Notebook-Akku und Helligkeit, physisches Bluetooth-Pair und Standby/Wiederaufnahme auf geeigneter Hardware abnehmen. |
| Windows-Shell | AppBar und Taskleisten-Ersatz sind Untersuchungen. Für eine optionale Änderung fehlen der live geprüfte Rückbau und eine geeignete Testumgebung. |
| Performance | Phase 6 ergänzt den direkten Vergleich mit 0.5.1, einen Lauf mit 24 Widget-Wechseln, Managed-Heap-Zeitreihe sowie GPU-Engine-Stichproben. Phase 7 ergänzt Windows-Stichproben ohne Listener und einen separaten TLS-Integrationslauf. Phase 8 ergänzt einen zweiminütigen Desktop-Lauf mit 12 Modul- und Sitzungswechseln. 200,0 MiB Working Set bei deaktiviertem Monitoring und 273,5 MiB nach Interaktion und erneuter Deaktivierung. Das Ziel von 150 MiB, mehrstündige Reihen, native Allokationen und DWM-/GPU-Framezeiten bleiben offen. [Messwerte](TESTING.md) |
| Integrationen mit erhöhtem Aufwand | Windows-HUD-Unterdrückung, Taskleisten-Ersatz, systemweite Datenschutzindikatoren gesondert bewerten. Phone Connect benötigt reale Smartphone-Browser- und Fernsteuerungsabnahme. |

Die Nutzerabnahme des lokalen Builds 0.8.0 steht aus. Phase 9 benötigt einen separaten Entwicklungsauftrag. Die Roadmap und die technische Recherche halten die offenen Arbeiten fest. [Roadmap](ROADMAP.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
