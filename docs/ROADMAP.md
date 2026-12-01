# Roadmap

Aufwände sind grobe Planungsgrößen für eine Person in konzentrierten Arbeitstagen. Die Machbarkeitsproben und die Verfügbarkeit passender Testgeräte bestimmen die Reihenfolge.

| Phase | Ergebnis | Aufwand | Abnahme |
| --- | --- | --- | --- |
| **0 · Recherche und Planung** | Produktumfang, Umgebung, Architektur, Risiken, Obsidian-Dokumentation und lokale Build-/API-Probe | Abgeschlossen | WPF und .NET 10 lokal als Basis geprüft. |
| **1 · Foundation** | Animierte Notch mit lokaler Zeit, Starter-Dock, Settings, Tray und Monitorwahl | Umgesetzt | Release-Build, automatisierte Tests und Desktop-Prüfung auf zwei Monitoren dokumentiert. |
| **2 · Smart Dock** | App-Suche, Pin-Verwaltung, Fenstergruppen und -aktionen, Schnellzugriffe, Auto-Hide, Vollbild und Vorschau | Umgesetzt | Desktop- und Store-Start, Fenstergruppen, Zeigerbedienung und zwei Monitore lokal geprüft. |
| **3 · Intelligent Dynamic Notch** | Windows-Medien, priorisierte Notch-Hinweise, Core Audio, Energie, optionale Bluetooth-Anzeige und Helligkeitsprüfung | Umgesetzt | Echte Browser- und native Mediensitzungen, HDMI-Endpunkte und Monitorverhalten lokal geprüft. Notebook und weitere Hardware stehen zur Abnahme aus. |
| **4 · Customization und User Experience** | Themes, Presets und Profile, unabhängige Bildschirmwahl, Dock-Layout, Live-Einstellungen, Tastenkürzel, Sprache und Diagnose | Umgesetzt | Release-Build, 35 Modelltests, Windows-Desktop- und Ressourcenstichproben. [Entwicklungsbericht](CUSTOMIZATION.md) |
| **5 · Productivity** | Dateiablage, lokaler Zwischenablageverlauf, Notizen, Aufgaben und Erinnerungen, Einstellungen und Kurzbefehle | Umgesetzt | Windows-Dateidrop, Clipboard-Opt-in und DPAPI, Autosave, Neustart und echte Erinnerung geprüft. [Entwicklungsbericht](PRODUCTIVITY.md) |
| **Später · Veröffentlichung** | Signiertes Paket, Update- und Deinstallationspfad, Leistungs- und Kompatibilitätsabnahme | 8–15 Tage | Installation, Updates, Rückweg und Deinstallation auf einem frischen Testsystem verifizieren. |

## Gelieferte Phase 1

Die Solution enthält Core, Windows-Adapter, WPF-Desktop und einen kleinen Test-Runner. Notch und Dock besitzen getrennte Sichtbarkeit und Größe, nutzen denselben gewählten Monitor und folgen dessen Arbeitsbereich. Der Settings-Prozess bleibt über den Infobereich erreichbar und nimmt Zweitstarts entgegen. Lokale Einstellungen werden atomar ersetzt und bei Bedarf aus der Sicherung gelesen.

Der Auftrag für Foundation legt den Schwerpunkt auf die visuelle und technische Basis. Nutzbare Uhren- und Dock-Aktionen ersetzen in dieser Phase die früher vorgesehenen Mediensitzungen als Inhalte. App-Pins werden über Schaltflächen im Settings Center sortiert. Die Desktop-Abnahme und verbleibende Hardwareprüfungen stehen im Teststand. [Tests](TESTING.md) · [Projektstatus](PROJECT_STATUS.md)

## Gelieferte Phase 2

Phase 2 erweitert das bestehende Dock zu App-Launcher und Fensterverwaltung. Die Arbeitsflächenreservierung wurde separat als lesender API-Test untersucht. Der Entwicklungsbericht dokumentiert die Grenzen beider Shell-Optionen. [Smart Dock](SMART_DOCK.md)

## Nächste Freigabe

Phase 6 wartet auf einen separaten Entwicklungsauftrag. Phone Connect, OBS, Kalender, Wetter, Gaming, ein signiertes Paket und weitere Integrationen werden separat eingeplant und freigegeben. Spotify, Notebook-Hardware, Standby, reale Misch-DPI-Wechsel, Monitor-Hotplug, Narrator und Sonderfälle von Vollbild bleiben für die erweiterte Desktop-Abnahme offen. [Projektstatus](PROJECT_STATUS.md)

[Feature-Matrix](FEATURE_MATRIX.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
