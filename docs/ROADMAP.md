# Roadmap

0.15.0 vereinfacht das Settings Center und liefert mehrere Docks, unabhängige Pins und einen gemeinsamen Launcher-Scrollbereich. Taskleisten-Test mit und ohne Reservierung braucht weitere Recovery-Abnahme. Gemischte DPI, Monitor-Hotplug, Spotify und Phone Connect bleiben Prüfziele. [Abnahme](PRODUCT_ACCEPTANCE_0.15.0.md)

0.14.0 bereitet Settings, Markenidentität und Island-Navigation zur Beta-Abnahme vor. Weitere DPI-, Hardware- und Recovery-Matrix bleiben eigene Prüfziele. [Abnahme](PRODUCT_ACCEPTANCE_0.14.0.md)

0.13.0 erprobt die reversible Taskleisten-Übernahme und liefert gemeinsame Arbeitsprofile. Die vollständige Crash- und Monitor-Matrix, praktische Spotify- und Phone-Connect-Abnahmen sowie weitere projektweite visuelle Nachweise bleiben offen. [Umfang](PRODUCT_ACCEPTANCE_0.13.0.md)

0.12.2 integriert den experimentellen Taskleisten-Ersatz für einen freigegebenen Monitorrand. Der lokale Test belegt AppBar und Timer-Rückbau. Die getrennte Crash-, Multi-Monitor-Ziel- und Vollbildabnahme bleibt offen. [Nachweise](PRODUCT_ACCEPTANCE_0.12.2.md)

0.12.1 prüft sofort verfügbare native Materialfenster und überarbeitet Start, Fokus sowie Dock-App-Start. Die Taskleistenprobe erhält einen zweiten Rückweg über ein Sitzungsjournal. VM-Abnahme und dauerhafte Dock-Arbeitsflächenreservierung bleiben eigene Freigabepunkte. [Abnahme](PRODUCT_ACCEPTANCE_0.12.1.md) · [Testmatrix](TASKBAR_RECOVERY_LAB.md)

0.12.0 bringt echten Live-Blur per Windows Composition. Weitere GPU-Messungen und eine dokumentierte Möglichkeit für geometrische Verzerrung des HostBackdrop bleiben offen. Das Taskleisten-Labor braucht echte VM-Prüfungen für Guard-Ausfall, Sichtbarkeit, Arbeitsfläche und Sitzungswechsel. [Produktabnahme](PRODUCT_ACCEPTANCE_0.12.0.md) · [Recovery-Matrix](TASKBAR_RECOVERY_LAB.md)

0.11.0 liefert eine Windows-Auto-Hide-Koordination ohne Windows-Mutation. AppBar-Reservierung, vollständiges Ausblenden und unabhängiger Recovery-Prozess bleiben an eine isolierte Crash- und Explorer-Testmatrix gebunden. [Taskleistenmatrix](PRODUCT_ACCEPTANCE_0.11.0.md#taskleistenintegration-und-rückweg)

0.10.9 prüft ein neutrales Island-Glas, gemeinsame Interaktionszustände und passive DWM-Live-Vorschauen. Die praktische Abnahme für geschützte Quellen, gemischte DPI und weitere Funkhardware bleibt offen. Eine geclippte Live-Hintergrundbrechung für beliebige Fenster braucht einen getrennten Machbarkeitsnachweis. [Audit 0.10.9](VISUAL_QUALITY_AUDIT_0.10.9.md)

0.10.8 führt das integrierte Control Center sowie zwei Island-Grundmaterialien zur Nutzerabnahme. Nächste technische Prüfpunkte sind geräteabhängige Funk- und Helligkeitsaktionen, Framezeiten und eine geeignete Live-Backdrop-Quelle ohne Capture. [Material](LIQUID_GLASS_RENDERER.md) · [System-Capabilities](NATIVE_CONTROL_CENTER.md)

0.10.7 Beta 1 liefert NexShell Start im Koexistenzmodus. Eine spätere optionale Taskleisten-Alternative benötigt geprüfte Arbeitsflächenreservierung und einen sicheren Rückweg, vollständige Multi-Monitor- und DPI-Tests sowie Konzepte für Tray und Windows-Benachrichtigungszugriff. [Launcher](INTELLIGENT_LAUNCHER.md)

0.10.5 liefert die [Interaktionsiteration](INTERACTION_STABILITY.md) zur Abnahme. Authentifizierung und Neustart eines automatisch gestarteten Installers sind weitere Schritte. Der lokale Installer bleibt nutzbar.

Aufwände sind grobe Planungsgrößen für eine Person in konzentrierten Arbeitstagen. Die Machbarkeitsproben und die Verfügbarkeit passender Testgeräte bestimmen die Reihenfolge.

| Phase | Ergebnis | Aufwand | Abnahme |
| --- | --- | --- | --- |
| **0 · Recherche und Planung** | Produktumfang, Umgebung, Architektur, Risiken, Obsidian-Dokumentation und lokale Build-/API-Probe | Abgeschlossen | WPF und .NET 10 lokal als Basis geprüft. |
| **1 · Foundation** | Animierte Notch mit lokaler Zeit, Starter-Dock, Settings, Tray und Monitorwahl | Umgesetzt | Release-Build, automatisierte Tests und Desktop-Prüfung auf zwei Monitoren dokumentiert. |
| **2 · Smart Dock** | App-Suche, Pin-Verwaltung, Fenstergruppen und -aktionen, Schnellzugriffe, Auto-Hide, Vollbild und Vorschau | Umgesetzt | Desktop- und Store-Start, Fenstergruppen, Zeigerbedienung und zwei Monitore lokal geprüft. |
| **3 · Intelligent Dynamic Notch** | Windows-Medien, priorisierte Notch-Hinweise, Core Audio, Energie, optionale Bluetooth-Anzeige und Helligkeitsprüfung | Umgesetzt | Echte Browser- und native Mediensitzungen, HDMI-Endpunkte und Monitorverhalten lokal geprüft. Notebook und weitere Hardware stehen zur Abnahme aus. |
| **4 · Customization und User Experience** | Themes, Presets und Profile, unabhängige Bildschirmwahl, Dock-Layout, Live-Einstellungen, Tastenkürzel, Sprache und Diagnose | Umgesetzt | Release-Build, 35 Modelltests, Windows-Desktop- und Ressourcenstichproben. [Entwicklungsbericht](CUSTOMIZATION.md) |
| **5 · Productivity** | Dateiablage, lokaler Zwischenablageverlauf, Notizen, Aufgaben und Erinnerungen, Einstellungen und Kurzbefehle | Umgesetzt | Windows-Dateidrop, Clipboard-Opt-in und DPAPI, Autosave, Neustart und echte Erinnerung geprüft. [Entwicklungsbericht](PRODUCTIVITY.md) |
| **0.5.1 · Visual & UX Redesign** | Integrierte Island, sofortiges Hover, eigenes Glasmaterial, Dock-Magnification und vereinfachte Einstellungen | Lokale Vorschau | Persönliche visuelle Abnahme steht aus. [Redesign](VISUAL_REDESIGN.md) |
| **6 · Integrated Widgets** | Wetter, ICS-Agenda, Weltuhren und Fokus-Timer in der Island | Lokale Vorschau 0.6.0 | Release und Desktop-Nachweise im [Widget-Bericht](WIDGETS.md). |
| **7 · Phone Connect** | Privates lokales HTTPS, Kopplung, Dateitransfer und begrenzte Steuerung | Lokale Vorschau 0.7.0 | Echte Smartphone- und PowerPoint-Abnahme offen. [Phone Connect](PHONE_CONNECT.md) |
| **8 · Gaming und Performance** | Hardware, Gaming-Island, optionale Present-Daten, Verlauf und Sitzungen | Lokale Vorschau 0.8.0 | Live-ETW, tatsächlicher Frame-Einfluss und Hardware-Matrix bleiben offen. [Gaming](GAMING.md) |
| **9 · Privacy und Streaming** | Mikrofon, Kamera, OBS, lesender Livechat, RTSS und Speicherreihe | Entwicklungsvorschau 0.9.0 | Reale Phase-9-Hardware-, Spiel- und externe Chat-Abnahmen offen. [Tests](TESTING.md) |
| **10 · Beta und Installer** | Desktop-Integration, Audit, Ressourcenmessung, Benutzer-Setup und Update-Hinweis | Beta 0.10.0 | Lokales Artefakt und getrennte Hardware-Abnahmen. [Abnahme](MANUAL_ACCEPTANCE.md) |
| **Später · Signierter und automatisierter Updatepfad** | Signiertes Paket, sichere Updateinstallation, Rollback und Kompatibilitätsabnahme | Offen | Installation und Rückweg auf einem frischen Testsystem verifizieren. |

## 0.10.1 · UX Polish

Der nachfolgende [Design Overhaul 0.10.4](DESIGN_OVERHAUL.md) ist zur lokalen Sichtprüfung vorgesehen. Die Freigabe zur finalen Phase folgt separat.

Die flachen Settings-Abschnitte, direkten Island-Ziele, kompaktere Produktivität und Dock-Flächen für Apps, Fenster und Schnellsteuerung sind in 0.10.1 enthalten. Das Release wurde auf GitHub veröffentlicht. Die praktische Freigabe von Eingaben, Fensteraktionen und Darstellungsübergängen steht aus. Die Hardware- und Integrationsprüfungen der Beta bleiben im bestehenden Abnahmeplan. [UX-Polish-Bericht](UX_POLISH.md) · [Manuelle Abnahme](MANUAL_ACCEPTANCE.md)

## Gelieferte Phase 1

Die Solution enthält Core, Windows-Adapter, WPF-Desktop und einen kleinen Test-Runner. Notch und Dock besitzen getrennte Sichtbarkeit und Größe, nutzen denselben gewählten Monitor und folgen dessen Arbeitsbereich. Der Settings-Prozess bleibt über den Infobereich erreichbar und nimmt Zweitstarts entgegen. Lokale Einstellungen werden atomar ersetzt und bei Bedarf aus der Sicherung gelesen.

Der Auftrag für Foundation legt den Schwerpunkt auf die visuelle und technische Basis. Nutzbare Uhren- und Dock-Aktionen ersetzen in dieser Phase die früher vorgesehenen Mediensitzungen als Inhalte. App-Pins werden über Schaltflächen im Settings Center sortiert. Die Desktop-Abnahme und verbleibende Hardwareprüfungen stehen im Teststand. [Tests](TESTING.md) · [Projektstatus](PROJECT_STATUS.md)

## Gelieferte Phase 2

Phase 2 erweitert das bestehende Dock zu App-Launcher und Fensterverwaltung. Die Arbeitsflächenreservierung wurde separat als lesender API-Test untersucht. Der Entwicklungsbericht dokumentiert die Grenzen beider Shell-Optionen. [Smart Dock](SMART_DOCK.md)

## Nächste Freigabe

Die Nutzerabnahme der Beta 0.10.0 steht aus. Phone Connect benötigt weiterhin iPhone/Safari, Android/Chrome, PowerPoint und Tests zu Netz- und Sitzungswechseln. Reale OBS-, Chat-, Mikrofon-, Kamera- und FPS-Nachweise sowie weitere Speicheranalyse bleiben offen. Island First und Dock Second gelten dauerhaft. Phase 11 benötigt einen separaten Entwicklungsauftrag. [Projektstatus](PROJECT_STATUS.md)

## 0.10.2 · Update-Suche

Die stabile Update-Suche verwendet GitHubs `/releases/latest`, damit das veröffentlichte stabile Release auch dann auffindbar ist, wenn die Releases-Sammlung noch leer zurückkommt. Vorabversionssuche nutzt weiterhin die Sammlung. Keine automatische Installation. [Update-Hinweis](UPDATE_SYSTEM.md)

[Feature-Matrix](FEATURE_MATRIX.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
