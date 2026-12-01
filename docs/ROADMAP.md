# Roadmap

Aufwände sind grobe Planungsgrößen für eine Person in konzentrierten Arbeitstagen. Die Machbarkeitsproben und die Verfügbarkeit passender Testgeräte bestimmen die Reihenfolge. Phasen 2 bis 5 können nach ihren jeweiligen Freigaben teilweise überlappen.

| Phase | Ergebnis | Aufwand | Abnahme |
| --- | --- | --- | --- |
| **0 · Recherche und Planung** | Produktumfang, Umgebung, Architektur, Risiken, Obsidian-Dokumentation und lokale Build-/API-Probe | Abgeschlossen | WPF und .NET 10 lokal als Basis geprüft. |
| **1 · Foundation** | Animierte Notch mit lokaler Zeit, Starter-Dock, Settings, Tray und Monitorwahl | Umgesetzt | Release-Build, automatisierte Tests und Desktop-Prüfung auf zwei Monitoren dokumentiert. |
| **2 · Smart Dock** | App-Suche, Pin-Verwaltung, Fenstergruppen und -aktionen, Schnellzugriffe, Auto-Hide, Vollbild und Vorschau | Umgesetzt | Desktop- und Store-Start, Fenstergruppen, Zeigerbedienung und zwei Monitore lokal geprüft. |
| **3 · Intelligent Dynamic Notch** | Windows-Medien, priorisierte Notch-Hinweise, Core Audio, Energie, optionale Bluetooth-Anzeige und Helligkeitsprüfung | Umgesetzt | Echte Browser- und native Mediensitzungen, HDMI-Endpunkte und Monitorverhalten lokal geprüft. Notebook und weitere Hardware stehen zur Abnahme aus. |
| **4 · Netzwerkfunktionen** | Phone Connect und optional OBS. Weitere externe Dienste nach eigener Machbarkeitsprüfung | 12–20 Tage | Kopplung, Widerruf, Dateitransfer und Transportvertrauen geprüft. Netzwerk nach Abschalten beendet. |
| **5 · Veröffentlichung** | Signiertes Paket, Update- und Deinstallationspfad, Leistungs- und Kompatibilitätsabnahme | 8–15 Tage | Installation, Updates, Rückweg und Deinstallation auf einem frischen Testsystem verifiziert. |

## Gelieferte Phase 1

Die Solution enthält Core, Windows-Adapter, WPF-Desktop und einen kleinen Test-Runner. Notch und Dock besitzen getrennte Sichtbarkeit und Größe, nutzen denselben gewählten Monitor und folgen dessen Arbeitsbereich. Der Settings-Prozess bleibt über den Infobereich erreichbar und nimmt Zweitstarts entgegen. Lokale Einstellungen werden atomar ersetzt und bei Bedarf aus der Sicherung gelesen.

Der Auftrag für Foundation legt den Schwerpunkt auf die visuelle und technische Basis. Nutzbare Uhren- und Dock-Aktionen ersetzen in dieser Phase die früher vorgesehenen Mediensitzungen als Inhalte. App-Pins werden über Schaltflächen im Settings Center sortiert. Die Desktop-Abnahme und verbleibende Hardwareprüfungen stehen im Teststand. [Tests](TESTING.md) · [Projektstatus](PROJECT_STATUS.md)

## Gelieferte Phase 2

Phase 2 erweitert das bestehende Dock zu App-Launcher und Fensterverwaltung. Die Arbeitsflächenreservierung wurde separat als lesender API-Test untersucht. Der Entwicklungsbericht dokumentiert die Grenzen beider Shell-Optionen. [Smart Dock](SMART_DOCK.md)

## Nächste Freigabe

Phase 4 wartet auf einen separaten Entwicklungsauftrag. File Shelf, Zwischenablage, Notizen, Kalender, Wetter, Gaming und weitere lokale Module bleiben im späteren Produktumfang. Für die erweiterte Desktop-Abnahme bleiben Spotify, Notebook-Hardware, Standby, reale Misch-DPI-Wechsel, Monitor-Hotplug, Narrator und Sonderfälle von Vollbild offen. [Dynamic Notch](DYNAMIC_NOTCH.md)

[Feature-Matrix](FEATURE_MATRIX.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
