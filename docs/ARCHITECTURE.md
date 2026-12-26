# Architektur

Ab 0.15.0 behält `DockWorkspace` pro ausgewähltem Monitor eine Ansicht mit eigener HWND-Geometrie. Ein gemeinsamer Fenstertracker, Katalog und Icon-Cache versorgen die Ansichten. `Pins` und `StartPins` werden unabhängig gespeichert. [Architektur und Abnahme](PRODUCT_ACCEPTANCE_0.15.0.md#dock-und-start)

0.14.0 ordnet die vorhandenen Einstellungsbindungen neu, verwendet dasselbe Schema 13 und durchsucht tatsächliche Controls auch in eingeklappten Abschnitten. Die Island trennt Fokuswechsel, physischen Zeiger und Außenklick. [Architektur und Abnahme](PRODUCT_ACCEPTANCE_0.14.0.md)

0.13.0 ergänzt einen gemeinsamen Moduszustand für Fokus und Gaming. Die Island priorisiert ihn gegenüber der gewöhnlichen Medienansicht und hält explizite Navigation über Größenänderungen stabil. App- und Medienaktionen nutzen vorhandene lokale Dienste. Der Taskleisten-Guard besitzt die AppBar und gegebenenfalls die temporäre Windows-Auto-Hide-Änderung. Das Journal enthält die Wiederherstellung und liest das frühere Format. [Architektur und Abnahme](PRODUCT_ACCEPTANCE_0.13.0.md)

0.12.1 bereitet den nativen Layer der Dock-Inline-Fläche auf dem UI-Dispatcher vor und platziert ihn synchron zum ersten WPF-Layout. Launcher und Control Center teilen den Host. Der App-Start wartet auf dieselben Fensteridentitäten wie der Dock-Tracker. [Abnahme](PRODUCT_ACCEPTANCE_0.12.1.md)

0.12.0 kombiniert WPF-Eingaben mit einem passiven Windows-Composition-Backdrop pro sichtbarer Glashülle. Die Fenstergeometrie kommt aus dem bestehenden Layout. Das System komponiert und clippt den Hintergrund ohne Pixelquelle für NexShell. Island First und Dock Second gelten für Inhalte und Navigation. [Rendererentscheidung](PRODUCT_ACCEPTANCE_0.12.0.md)

0.11.0 verwendet für Island und Dock einen gemeinsamen Renderer aus analytischen Verläufen und WPF-Alpha-Komposition. Start, Control Center und Kontextaktionen bleiben Dock-Zustände. Die Taskleistenkoordination verändert nur die Position des eigenen Docks. [Produktabnahme](PRODUCT_ACCEPTANCE_0.11.0.md)

0.10.9 trennt die analytischen Glasdichten der Island von der Dock-Wallpaper-Textur. Native Live-Vorschaubilder hat ein passiver technischer Dock-Host mit begrenzten, ausschließlich temporären DWM-Beziehungen. [Audit](VISUAL_QUALITY_AUDIT_0.10.9.md)

0.10.8 verwendet eine gemeinsame OutputAudio-Lease für Island und Dock. Das Control Center hängt an derselben Dock-Oberfläche wie der Launcher. Funk- und Gerätezustände lesen dokumentierte Windows-Adapter. Der Glassampler und seine begrenzten Texturen laufen im bestehenden WPF-Compositor. [Control Center](NATIVE_CONTROL_CENTER.md) · [Rendering](LIQUID_GLASS_RENDERER.md)

0.10.5 hält die Dock-Slots im Layout stabil und animiert ausschließlich das Bild im jeweiligen Slot. Das Settings Center lädt passende GitHub-Pakete über einen begrenzten, vom Start des Installers getrennten Downloadpfad. [Interaktion](INTERACTION_STABILITY.md) · [Updates](UPDATE_SYSTEM.md)

## Laufzeit und Abhängigkeiten

Seit 0.10.4 trennen `Styles.xaml`, `Theme.cs`, `Motion.cs` und `Atmosphere.xaml` Controls, Farbrollen, Übergangskurve und Settings-Zeichnung. Das Settings Center bleibt direkt mit dem C#-Zustand verbunden. [Design Overhaul](DESIGN_OVERHAUL.md)

NexShell verwendet C#/.NET 10 mit WPF für Island, Dock und Settings. Der Prozess läuft einmal pro Windows-Benutzer und interaktiver Sitzung und besitzt einen WPF-Dispatcher. NexShell Start ist Inhalt im bestehenden Dock-HWND. Produktivitätsmodule und Widgets sind WPF-Inhalte innerhalb der Island. Ein integrierter WinForms-`NotifyIcon` hält Einstellungen, Launcher und Beenden aufrufbar. Die Solution verwendet das .NET-11-SDK für den Build von .NET-10-Artefakten.

```mermaid
flowchart LR
    Desktop["NexShell.Desktop · WPF"]
    Core["NexShell.Core · Zustände und Anwendungslogik"]
    Windows["NexShell.Windows · Win32, WinRT, WinForms"]
    OS["Windows"]
    Desktop --> Core
    Desktop --> Windows
    Windows --> Core
    Windows --> OS
```

| Baustein | Verantwortung |
| --- | --- |
| `NexShell.Core` | Einstellungsmodell, atomare Dateispeicherung, Notch-Projektion mit Medien und Hinweisen, Geometrie, App-Gruppierung und Pins. |
| `NexShell.Desktop` | App und Dispatcher, Fenster, UI-Ressourcen, Koordinatoren für Notch und Dock, Icon-Cache, Cover-Dekodierung und Logging. |
| `NexShell.Windows` | Windows-Systemsignale, WinEvents, Shell-Katalog, App-Start sowie Adapter für Medien, Lautstärke, Energie, Helligkeit und Bluetooth. |
| `NexShell.Phone` | Kestrel, eingeschränkte Routen über HTTPS oder versiegelt im WLAN (`PhoneSeal`), Pairing, Transfer-Streaming und eingebettete mobile Oberfläche. |
| `NexShell.Tests` | Konsolen-Runner für Core und Phone Connect mit temporären Daten und prozesslokaler TLS-Testkette. |

Die Ansichten führen UI-Ereignisse an App-Controller und Koordinatoren weiter. WPF und die Windows-Interop verwenden gemeinsame Modelltypen aus Core. Einstellungen werden als unveränderliche Snapshots weitergereicht.

## Start, Stopp und Fehler

1. Ein sitzungslokaler Mutex mit Benutzer-SID bestimmt die Instanz. Ein benanntes AutoReset-Event signalisiert einen Zweitstart. Die erste Instanz öffnet ihre Einstellungen auf dem Dispatcher. Die zweite beendet sich.
2. Einstellungen und Monitore laden, Tray und globale Kürzel anmelden, sichtbare Overlays erzeugen. Beim manuellen Standardstart erscheint das Settings Center. Der optionale Hintergrundstart lässt es geschlossen. Sein Schließen lässt die Anwendung weiterlaufen.
3. Einstellungen, Notch-Zustände und Shell-Signale laufen seriell am Dispatcher. Im ausgeblendeten Zustand laufen keine Notch-Anzeigetimer. Deaktivierte Module geben ihre Ressourcen frei. Das Dock hält App-Icons bei reinen Aktivitätswechseln stabil.
4. Explizites WPF-Shutdown schließt die Fenster. Die App speichert ausstehende Änderungen, deregistriert Hotkeys, meldet Tray und Systemsignale ab und gibt den Instanzschutz zuletzt frei. Fehler bei Positionierung und Programmstart werden im Settings Center gemeldet. Unerwartete Dispatcherfehler werden protokolliert und führen zu einem kontrollierten Ende.

Die Dock-Koordination verwaltet die gemeinsamen WinEvent-Hooks. Aktives Dock und App-Suche benötigen das Fensterinventar. Wenn nur die Notch eine Vollbildprüfung braucht, werden ausschließlich Vordergrund, relevante Geometrie und Schließen dieses Fensters beobachtet. Die Shell-Abfragen und Icon-Aufbereitung laufen über eine STA-Warteschlange.

Seit Phase 5 können reine Geometrieereignisse der Vordergrundanwendung den Vollbildstatus separat aktualisieren. Fenster- und Prozessinventar werden bei tatsächlichen Fenster- und Fokusereignissen neu erfasst. Unbeteiligte Positionsereignisse starten keinen vollständigen Durchlauf.

## Smart Dock

Der App-Katalog liefert `InstalledApp`-Einträge. Der Windows-Adapter liefert `TrackedWindow`-Snapshots. `DockModel.Project` führt beides mit der gespeicherten Pin-Reihenfolge zusammen. Unveränderte Fenstersnapshots lösen keinen neuen UI-Aufbau aus. Die UI hält Symbole bei reinen Aktivitäts- oder Titelwechseln stabil. Eine strukturelle Änderung während eines Menüs oder Drag-and-drop wird nach Ende der Interaktion sichtbar. `DockCapacity` begrenzt die angezeigten Symbole nach Bildschirmbreite und Layout. Der Überlauf verwendet die App-Suche mit einem Pin-Filter. Die App-Suche kann auch alle erkannten laufenden Gruppen anzeigen.

Der Vordergrundstatus ermittelt randloses Vollbild im tatsächlichen Monitorrechteck. Auto-Hide wird unabhängig davon über Zeiger und Timer gesteuert. Seit 0.10.1 teilen Fenstertitel, Fensteraktionen, App-Suche, Überlauf und Schnellsteuerung den bestehenden Dock-HWND. Die konkreten Entscheidungen und die Untersuchung zur Windows-Arbeitsfläche stehen im Entwicklungsbericht. [Smart Dock](SMART_DOCK.md)

In 0.10.7 nutzt `AppLibrary` die Fenstermodelle und den Shell-Katalog des Docks, um Empfehlungen, alphabetische Liste und Suche darzustellen. `LauncherModel` kapselt Ranking und Suchbewertung. `LauncherLearning` verarbeitet bestätigte, opt-in-basierte Vordergrundwechsel. Der verschlüsselte Speicher nutzt die bestehende, seriell geschriebene lokale Persistenz. [Launcher](INTELLIGENT_LAUNCHER.md) · [Lernmodell](APP_RECOMMENDATIONS.md)

## Verbindlicher UI-Vertrag

Island First nutzt den vorhandenen `ModuleHost`, die gemeinsame `NotchWorkspace`-Koordination und die animierte Glashülle. Dock Second bindet neue App- und Fensterfunktionen zusammenhängend an das Dock. Sichtbare Modulfenster, unabhängige Pop-ups und zusätzliche Taskleisten- oder Alt-Tab-Einträge brauchen ausdrückliche Freigabe. Settings Center und erforderliche native Windows-Dialoge bleiben zulässig. Technische Hilfs-HWNDs bleiben optisch Teil der Oberfläche. Der App-Katalog besteht aus einem UserControl im Dock. Nur die ausdrücklich aufgerufene Suche bekommt vorübergehend Tastaturfokus. Die Schnellsteuerung verwaltet Audio, Bluetooth und Netzwerk nur während der jeweiligen sichtbaren Ansicht.

## Fenster, DPI und Fokus

WPF rechnet das Layout in DIPs. Win32 liefert Arbeitsbereiche in Pixeln. Das Manifest aktiviert Per-Monitor-V2. Der Adapter verwendet die effektive HWND-DPI und berechnet die Position bei einem DPI-Wechsel erneut. Die Notch liegt oben mittig. Das Dock richtet sich unten links, mittig oder rechts aus. Beide haben standardmäßig 8 DIP Randabstand. Monitore werden unabhängig je Overlay über die verfügbare Geräteidentität gespeichert. Bei einem fehlenden Zielmonitor fällt das betreffende Overlay auf den Primärmonitor zurück und behält die Präferenz bei.

Die Overlays sind transparente, nicht aktivierende Toolfenster mit deckenden oder getönten WPF-Oberflächen. Die Notch animiert die sichtbare Karte innerhalb der Fensterfläche. Vollständig transparente Bereiche sind für Klicks durchlässig. Einstellungen und Tastaturalternativen liegen im aktivierbaren Hauptfenster. [Tests](TESTING.md)

## Zustandsmodell der Notch

`NotchState` verbindet die Basisinhalte Uhr und aktuelle Mediensitzung mit dem geöffneten Zustand, sichtbaren Hinweisen und Vollbildregeln. Kritischer Akku hat Vorrang vor niedrigem Akku, Lautstärke, Netzwechsel und Bluetooth. Gleichartige Statusereignisse ersetzen einander. Nach Ablauf werden Inhalte anhand des aktuellen Zustands neu gewählt. Die erweiterte Medienbedienung bleibt bei gewöhnlichen Hinweisen erhalten.

`NotchWorkspace` glättet Windows-Callbacks am Dispatcher, bindet Adapter beim Aktivieren und entfernt sie beim Abschalten. GSMTC-Metadaten und Coverlesevorgänge können storniert werden. Der Renderer verwendet bei sichtbar erweiterten laufenden Medien einen Fortschrittstimer. Vollbild und Deaktivierung stoppen die Darstellungstimer. `NotchState` projiziert auch den Datei-Drop, die Badge-Anzahl und Erinnerungshinweise. Die Adapter- und Hardwaregrenzen sind in den Entwicklungsberichten beschrieben. [Dynamic Notch](DYNAMIC_NOTCH.md) · [Productivity](PRODUCTIVITY.md)

## Produktivität

`ProductivityWorkspace` hält Modulzustand und Windows-Lebenszyklen auf dem Dispatcher. Ein regulärer WPF-Host in der Island zeigt jeweils eine von vier Ansichten. Das vorhandene Tool-HWND wird bei ausdrücklich benötigter Texteingabe oder per globalem Modul-Shortcut vorübergehend aktivierbar. Das Windows-Clipboard-Nachrichtenfenster existiert nur bei aktiver und unpausierter Erfassung. Shelf-Metadaten und Vorschaudekodierung laufen beim Öffnen im Hintergrund und werden beim Ansichtswechsel storniert. Nutzerdaten werden in unveränderlichen Snapshots auf den UI-Thread zurückgegeben. `ProductivityData<T>` serialisiert I/O-Aufträge je Moduldatei. Shutdown leert ausstehende Autosave-Aufträge und wartet auf die Schreibaufträge.

`QuickTask` hält lokalen Fälligkeitstag sowie optionalen Erinnerungszeitpunkt als `DateTimeOffset`. Der Koordinator berechnet den nächsten Termin bei Speichern, Wiederaufnahme und Zeitwechsel. Die Notch meldet, ob sie gerade Hinweise anzeigen kann. Offene fällige Zeitpunkte werden vor dem Hinweis verbucht.

## Widget-Laufzeit

`WidgetWorkspace` besitzt Konfiguration, Ergebnisse, Abbruchtoken, einen gemeinsamen Dispatcher-Timer und bei Bedarf den Open-Meteo-Client. `WidgetPanel` verwendet den normalen Island-Host und meldet Größenwechsel an `NotchWorkspace`. Es abonniert Änderungen beim Öffnen und meldet sie beim Schließen ab. Der Timer aktualisiert Text und Fortschritt direkt. Wetter, Weltzeit und Agenda erzeugen keine Notch-Ereignisse. Fokus-Abschlüsse verwenden `NotchState`. Parser, Zeitzonen und Zustandsmodell liegen in Core. `Ical.Net` ist der ICS-Parser. [Widget-Laufzeit und Entscheidungen](WIDGETS.md)

## Phone Connect

`PhoneWorkspace` steuert die aktive Serverlaufzeit und bindet sich für Sitzungsende, Strom- und Netzwerkereignisse an Windows an. `PhonePanel` verwendet den vorhandenen Island-Host. `PhoneNetworks.Home` wählt das Netz mit Router, `PhoneFirewall` liest die Windows-Regeln und legt auf Wunsch die eigene an. `PhoneServer` besitzt die kurzlebige Paarung, Zertifikat, Staging, Berechtigungsprüfung und die HTML-Antworten. Die UI autorisiert Datei-, Medien- und Eingabeoperationen. Nach dem Dispatch der Steueraktion wird nochmals auf dem WPF-Dispatcher geprüft. Empfangene Dateien werden erst durch lokale Bestätigung publiziert und als File-Shelf-Referenz übergeben. [Phone Connect](PHONE_CONNECT.md) · [Threat Model](PHONE_CONNECT_SECURITY.md)

## Gaming und Performance

`GamingWorkspace` hält Sitzung, begrenzte Ringpuffer, Warnungen und die Lebensdauer der Hardwarequelle. `DockWorkspace` liefert den Vordergrund aus vorhandenen Fensterereignissen. `HardwareMonitor` erfasst PDH, DXGI, Systemzeiten und optionale NVIDIA-Sensoren abseits des Dispatchers. `FrameCapture` besitzt ausschließlich den eigenen PresentMon-Prozess und die eigene ETW-Sitzung. `GamingPanel` aktualisiert Graph und Text im vorhandenen Island-Host. [Hardware-Monitoring](HARDWARE_MONITORING.md)

## Privacy und Streaming

`PrivacyWorkspace` verwendet den Core-Audio-Endpunktadapter für Eingabe und besitzt die explizite OBS-Sitzung. `PrivacyPanel` ist Teil des bestehenden Modulhosts und verwaltet den Kamera-Lifecycle. `WebcamPreview` hält einen wiederverwendeten CPU-Puffer und gibt WinRT-Capture und FrameReader beim Schließen frei. `ObsClient` kapselt Authentifizierung, den erlaubten Request-Satz und begrenzte WebSocket-Nachrichten. `ChatWorkspace` besitzt einen abbrechbaren, begrenzten Hintergrundkanal. `RtssFrames` liest lokale SDK-Daten ohne Schreibrecht. [Datenschutz](PRIVACY.md) · [OBS](OBS_INTEGRATION.md) · [Chat](CHAT_INTEGRATIONS.md)

## Beta-Start und Verteilung

Der Produktivpfad verwendet das Standardprofil. Eine explizite Entwickleroption trennt Vorschauprofile und deaktiviert dort Autostart-Eingriffe. Windows-Wallpaper kommt lesend aus Shell-COM. Revisions- und hüllenbezogene Caches begrenzen Dekodierung und Texturarbeit. Schema 11 trägt den Status der Ersteinrichtung. [Installer](INSTALLER.md) · [Audit](BETA_AUDIT.md)

## Einstellungen und Daten

Versioniertes JSON in `%LOCALAPPDATA%/NexShell/` speichert Präferenzen und Pins. Der Settings-Dienst validiert die Werte. Der Dispatcher fasst Änderungen für 350 ms zusammen und schreibt eine kleine temporäre Datei am selben Ort. Der Speichervorgang ersetzt die Hauptdatei erst nach erfolgreichem Schreiben. Bei Lesefehlern verwendet die App eine gültige Sicherung oder Standardwerte. Neuere Schema-Versionen bleiben erhalten und die Sitzung bleibt bedienbar.

Schema 10 ergänzt Privacy-Opt-ins, den neuen Standard-Mikrofonbefehl und die FPS-Quellenwahl. Schema 9 ergänzt standardmäßig deaktivierte Gaming-Einstellungen. Schema 8 übernimmt den Stand von 0.6.0 und ergänzt standardmäßig deaktivierte Phone-Einstellungen. Schema 7 fügt validierte Widget-Optionen hinzu. Timer und Wettercache verwenden eigene atomare Datendateien. Schema 6 migriert Standardmaterial und Hover-Vorgaben. Schema 5 übernimmt die Anpassungswerte, Ziel-IDs, Kürzel und Profile aus Schema 4 und ergänzt Produktivitätsoptionen. Die separate Profildatei nutzt Schema 1 für visuelle und verhaltensbezogene Felder. Produktivitätsinhalte haben separate, begrenzte Moduldateien in `productivity/`. `Hotkeys` meldet die Kombinationen an ein Win32-Nachrichtenfenster. `UserStartup` schreibt bei ausdrücklicher Freigabe den Autostart für das aktuelle Windows-Konto.

Lokale Logs rotieren ab rund 128 KiB und enthalten Zeitpunkte, Aktionsnamen und Fehlercodes. Ein eingebetteter Textkatalog versorgt XAML und dynamische UI-Texte auf Deutsch und Englisch. Uhr und Datum folgen der Windows-Benutzerkultur oder der manuell gewählten Sprache. [Entscheidungen für Phase 4](CUSTOMIZATION.md)

Das Material wird je Platzierung über einen abbrechbaren Bitmap-Job erzeugt. Das Dock interpoliert Rendertransforms nur bei Zeigerbewegung und bis zum Erreichen seines Ziels. [Rendering](RENDERING_RESEARCH.md) · [Redesign](VISUAL_REDESIGN.md)

## Architekturentscheidungen

| Entscheidung | Stand und Datum | Gründe und Neubewertung |
| --- | --- | --- |
| C#/.NET 10 LTS, WPF sowie Win32 und WinRT | Umgesetzt · 2026-12-01 | Lokaler Release-Build und Desktop-Abnahme stützen die Kombination. WinUI 3 bleibt bei später nachgewiesenen Grenzen ein Vergleichskandidat. |
| Ungepackter x64-Build ab Windows 11 Build 26100 | Umgesetzt · 2026-12-01 | Geringes Setup und .NET Desktop Runtime als Voraussetzung. Zugriff auf tatsächliche Windows-Mediensitzungen ist im lokalen ungepackten Build bestätigt. |
| Dokumentierte Overlay-Fenster und unangetastete Shell | Umgesetzt · 2026-12-01 | Arbeitsbereiche liefern die Anker. AppBar bleibt eine spätere getrennte Prüfung. |
| Zentrale UI-Ereignisse am App-Controller | Umgesetzt · 2026-12-01 | Die überschaubare Foundation hält den Einstellungszustand zentral. Bei komplexen Seiten oder asynchronen Modulen die Aufteilung neu bewerten. |
| WinForms-NotifyIcon im Windows-Adapter | Umgesetzt · 2026-12-01 | Windows-Bordmittel mit Tray-Menü und Freigabe über Dispose. Eigene NotifyIcon-Nachrichten wären zusätzlicher Interop-Code. |

[Technische Recherche](TECHNICAL_RESEARCH.md) · [Roadmap](ROADMAP.md) · [Sicherheit](SECURITY.md) · [Tests](TESTING.md)
