# Technische Recherche

Stand 2026-12-02. API-Dokumentation belegt die Schnittstellen. Beobachtungen aus lokalen Proben gelten für die hier genannte Umgebung.

## Erkenntnisse aus 0.12.0

Windows Composition zeichnet per HostBackdrop in einem separaten, gerundeten, passiven HWND den vorhandenen Hintergrund weich. WPF Shader Model 3 kann ein bereitgestelltes Bild geometrisch verschieben. Der dokumentierte DWM-Backdrop liefert keine App-seitig abtastbare Fremdfenstertextur. AppBar und Shell-Sichtbarkeit wurden als getrennte Laborarchitektur mit einem unabhängig laufenden Guard vorbereitet. [Prototypen](PRODUCT_ACCEPTANCE_0.12.0.md) · [Recovery](TASKBAR_RECOVERY_LAB.md)

## Erkenntnisse aus Phase 10

IDesktopWallpaper liefert Pfad, Bounds und Layout ohne Bildschirmaufnahme. Die eigene Hüllentextur bleibt begrenzt und orientiert sich am jeweiligen Monitor. Inno Setup und Self-contained Publish erfüllen den Benutzerpfad. Der Update-Client prüft begrenzte GitHub-Metadaten. [Audit](BETA_AUDIT.md) · [Deployment](DEPLOYMENT.md)

## Erkenntnisse aus Phase 9

Windows Core Audio liefert Mute und Endpunktwechsel. Berechtigungen und Zugriffshistorien liefern keinen belastbaren globalen Echtzeitstatus für fremde Aufnahmearten. MediaCapture mit SharedReadOnly liefert ausdrücklich gezogene Video-Frames. Ein gemeinsamer Puffer begrenzt dessen Allokationen. OBS nutzt v5-Loopback ohne eigenen Server. Twitch EventSub und YouTube Live-Daten benötigen autorisierte Nutzer-Tokens. RTSS stellt eine veröffentlichte lesbare v2-Mapping-Struktur bereit. Eine externe Installation und ihre Anwendungskompatibilität bleiben Voraussetzungen. [Datenschutz](PRIVACY.md) · [OBS](OBS_INTEGRATION.md) · [Chat](CHAT_INTEGRATIONS.md) · [FPS](HARDWARE_MONITORING.md)

## Erkenntnisse aus Phase 8

- Gemeinsame PDH-Abfrage und DXGI-Adapter-LUID verbinden Windows-GPU-Engine und Speicherzähler mit der ausgewählten Hardware. DXGI-Prozessbudget und physische Kapazität sind eigenständige Größen.
- Der optionale NVIDIA-Abfragepfad wurde auf einer RTX 4060 geprüft. Die Werte hängen vom Windows-Treiber ab. Live-ETW mit PresentMon 2.6.0 wurde für das Standardkonto abgewiesen. Die Capture-Laufzeit wird separat vom WPF-Dispatcher gehalten. [Quellen und Grenzen](HARDWARE_MONITORING.md)

## Erkenntnisse aus Phase 7

- Kestrel wird ohne Paketserver und mit nur einem gebundenen HTTPS-Endpunkt gestartet. HTTP mit gerahmten Requests und ablaufenden Attachments deckt Dateiübertragungen und kleine Steuerdaten ab. WebSocket und SignalR würden weitere dauerhafte Zustände hinzufügen. [Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel?view=aspnetcore-10.0)
- Windows Network List Manager kategorisiert Schnittstellen. Private Kategorie allein gibt keinen Rückschluss auf Firewall-Freigabe. Browservertrauen kann der lokale PC nicht für fremde Geräte einstellen. iOS vertraut manuell bereitgestellten Profilen für TLS nicht automatisch. [Windows-Netzwerkkategorien](https://learn.microsoft.com/en-us/windows/win32/api/netlistmgr/ne-netlistmgr-nlm_network_category) · [Apple](https://support.apple.com/en-ie/102390)
- SendInput respektiert UIPI. Die Steuerung prüft die lokale Konsolensitzung und den Eingabedesktop. Die Präsentation ist auf eine ausgewählte PowerPoint-Bildschirmpräsentation begrenzt. [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) · [PowerPoint](https://support.microsoft.com/en-us/accessibility/powerpoint/use-keyboard-shortcuts-to-deliver-powerpoint-presentations)

## Erkenntnisse aus Phase 6

- Open-Meteo stellt HTTPS-Geocoding und Forecast ohne Schlüssel für nichtkommerzielle Nutzung bereit. Die Anbieterbedingungen führen für öffentliche Endpunkte unter 10.000 Abrufe pro Tag, 5.000 pro Stunde und 600 pro Minute auf. Kommerzielle Nutzung des Endpunkts braucht einen geeigneten kostenpflichtigen Tarif. Die Qualitätsanforderung wird lokal mit echten Daten für Berlin geprüft. Ein internationaler Modellvergleich steht aus. [Open-Meteo-Bedingungen](https://open-meteo.com/en/terms) · [Forecast](https://open-meteo.com/en/docs) · [Geocoding und GeoNames](https://open-meteo.com/en/docs/geocoding-api)
- Lokale ICS-Dateien benötigen weder Konto noch Paket-Identität. Für den ungepackten Desktop-Build ist der Zugriff auf fremde Windows-Kalender nicht belegt. Microsoft führt `appointments` als Paket-Capability. Ical.Net übernimmt RFC-Strukturen und Wiederholungen. Ein eigener Parser wäre für DST, Ausnahmen und Zeitzonenregeln wartungsintensiver. [Microsoft Capabilities](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations) · [RFC 5545](https://www.rfc-editor.org/rfc/rfc5545) · [Ical.Net](https://www.nuget.org/packages/Ical.Net/5.2.4)
- Der Focus-Adapter verwendet explizit `GetTickCount64`. Die dokumentierte Win32-Zeitbasis zählt Schlaf und Ruhezustand mit und schützt die Semantik bei einem späteren Wechsel auf .NET 11. [Windows-Zeit](https://learn.microsoft.com/en-us/windows/win32/sysinfo/windows-time) · [Microsoft .NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/environment-tickcount-windows-behavior)

## Erkenntnisse aus 0.5.1

Die separate DWM-Backdrop-Probe lieferte auf dem passiven WPF-Overlay einen sichtbaren rechteckigen Ausschnitt. Die App verwendet eine individuell berechnete Abtastung des lokalen Desktop-Hintergrundbilds auf der animierten Form. [Rendering-Untersuchung](RENDERING_RESEARCH.md)

## Erkenntnisse aus Phase 5

- Native Windows-Dateidrops funktionieren an der passiven WPF-Notch. Der Explorer-QA-Lauf übergab zwei Dateien. Der Rückweg verwendete das standardisierte Dateiformat und bot Kopieren an. Virtuelle Drag-Quellen brauchen ein separates Datenmodell. [Microsoft · WPF Drag-and-drop](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/drag-and-drop-overview)
- Der Clipboard-Adapter verwendet `AddClipboardFormatListener`, Sequenznummer und registrierte Ausschlussformate. Persistenz bindet DPAPI an das Benutzerkonto. Der praktische Test empfing Texte und eine DIB, respektierte einen Ausschlussmarker und las den verschlüsselten Verlauf nach Neustart. [Microsoft · Clipboard](https://learn.microsoft.com/en-us/windows/win32/dataxchg/using-the-clipboard) · [Microsoft · DPAPI](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata)
- Der integrierte .NET-Meter liefert die Heap-Größe zum Zeitpunkt der letzten Garbage Collection. Private Bytes erfassen auch übrigen privaten Commit. Die getrennten Zeitreihen lassen Wachstum im Heap und im gesamten Prozess vergleichen. [Microsoft · .NET Runtime Metrics](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/built-in-metrics-runtime)

[Datenhaltung und Entscheidungen](PRODUCTIVITY.md) · [Messwerte](TESTING.md)

## Erkenntnisse aus Phase 4

- Die WPF-Overlays bleiben passive transparente Fenster. Der getönte WPF-Verlauf liefert in dieser Fenstertechnik eine stabile Materialdarstellung. Microsofts System-Backdrop-Dokumentation bezieht sich auf Windows App SDK und begründet allein keine Unterstützung an diesen WPF-Fenstern. [Microsoft · System Backdrops](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/system-backdrop-controller)
- `RegisterHotKey` meldete in der Windows-Desktop-Abnahme einen außerhalb von NexShell belegten Akkord. Nach Freigabe ließ er sich erneut registrieren. Die App verwendet registrierte Hotkey-Nachrichten. [Microsoft · RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)
- Der Autostart verwendet den benutzerspezifischen Run-Schlüssel mit quotiertem EXE-Pfad. Windows kann den Zeitpunkt nach der Anmeldung verzögern. Positionierung und DPI nutzen das Per-Monitor-V2-Manifest und die effektive Fenster-DPI. Zwei reale Monitore wurden bei 96 DPI geprüft. Misch-DPI-Wechsel sind zusätzlich als Modellfall abgedeckt. [Microsoft · Run und RunOnce](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys) · [Microsoft · High DPI Desktop Application Development](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows)

[Entscheidungen, Alternativen und Neubewertung](CUSTOMIZATION.md)

## Entwicklungsumgebung

| Prüfung | Lokales Ergebnis |
| --- | --- |
| Projektordner | Vor Beginn leer, ohne Git-Metadaten oder Anwendungsquellcode. |
| Windows | Windows 11 Home x64, Build 26300, Intel Core i7-14700F. |
| .NET | x64-SDKs 11.0.100 und 8.0.428, MSBuild aus SDK 11 und WPF-Templates vorhanden. Desktop-Runtimes und WPF-Referenzpakete für .NET 8, 10 und 11 sind vorhanden. Ein 10er-SDK erschien in der x64-Liste nicht. |
| Visual Studio und native SDKs | Visual Studio Community 2026 18.12.1 mit Managed Desktop und C++-x86/x64-Tools. Windows-SDK-Header 10.0.26100.0 und 10.0.28000.0 vorhanden. Die abgefragte ältere Universal-Workload wurde nicht gefunden. Ein WinUI-Build ist offen. |
| Weitere Werkzeuge | Git 2.56.1, Node.js 24.22.3, Python 3.13.17, winget und Obsidian vorhanden. |

### Lokaler Build- und Laufzeittest

Ein temporäres, ungepacktes WPF-Projekt außerhalb des Projektordners zielte auf `net10.0-windows10.0.26100.0`. Das vorhandene SDK 11.0.100 baute es in Release mit 0 Warnungen und 0 Fehlern. Die Ausführung initialisierte WPF und konnte per `GlobalSystemMediaTransportControlsSessionManager.RequestAsync()` auf die Sitzungsverwaltung zugreifen. Die Aufzählung ergab 0 sichtbare Sitzungen. Windows-Mediensteuerung, Ereignisse und Metadaten tatsächlicher Player bleiben daher offen. Das Probeprojekt wurde nach Ausführung entfernt.

## Stack-Vergleich

| Stack | Stärken | Kosten und Risiken für NexShell |
| --- | --- | --- |
| **C# / .NET 10 / WPF** | Direkter Zugriff auf HWND-Anbindung, XAML, UI Automation, Animationen und vorhandene lokale Toolchain. WinRT und Win32 lassen sich in geeigneten Adaptern aufrufen. | Per-Pixel-Transparenz beeinflusst Rendering und Hit-Testing. Blur und mehrere DPI-Stufen erfordern eine reale Probe. [WPF-Fenstertransparenz](https://learn.microsoft.com/dotnet/api/system.windows.window.allowstransparency) · [WPF-Rendering](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/graphics-rendering-tiers) · [WinRT-Interop mit .NET](https://learn.microsoft.com/windows/apps/desktop/modernize/winrt-com-interop-csharp) |
| **C# / WinUI 3** | Moderne Fluent-Steuerelemente, Windows App SDK, SystemBackdrop und AppWindow. | Auch hier erfordern Fokus, Eingabe, individuelle Fensterform und DPI ein HWND-Experiment. Windows App SDK bringt eigene Laufzeit- und Paketanforderungen. [WinUI 3](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/) · [System-Backdrops](https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops) · [Packaging-Modelle](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/packaging/) |
| **C++ / Win32 / DirectComposition** | Feinkontrolle über Fenster und Rendering. Geeignet für eine gezielte native Korrektur, falls Messungen das erfordern. | Settings-UI, Barrierefreiheit, Ressourcenverwaltung und Testbarkeit erfordern mehr eigene Infrastruktur. [DirectComposition](https://learn.microsoft.com/en-us/windows/win32/directcomp/directcomposition-portal) |
| **C# / Avalonia** | Flexible XAML-ähnliche UI und plattformübergreifende Rendering-Schicht. | Die Kernfunktionen bleiben Windows-spezifisch. Interop und Fenstereffekte müssen auch hier lokal geprüft werden. [Avalonia Window](https://docs.avaloniaui.net/controls/primitives/window) |
| **Electron** | Web-UX-Werkzeuge und bekannte Animationstechniken. | Chromium und mehrere Prozesse erhöhen den Ausgangsaufwand für ein dauerhaft laufendes Desktop-Werkzeug. Für die Windows-Integration wäre eine native Brücke nötig. Der Ressourcenvergleich ist eine Architekturannahme. [Electron-Prozessmodell](https://www.electronjs.org/docs/latest/tutorial/process-model) |

Empfehlung ist WPF mit .NET 10 LTS als Anwendungsziel und dem vorhandenen SDK 11 für den ersten reproduzierbaren Build. Microsoft führt .NET 10 als LTS und .NET 11 als STS. Beide haben derzeit dasselbe veröffentlichte Support-Enddatum. .NET 10 ist als Ziel zusammen mit der lokalen Desktop-Runtime bereits geprüft. Die SDK-Version wird bei Projektanlage explizit festgelegt. [Microsoft-Support-Lebenszyklus](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

## Windows-APIs und technische Risiken

| Bereich | Geprüfte Schnittstellen und Folgerung |
| --- | --- |
| Fensterfokus und Eingabe | `WS_EX_NOACTIVATE`, `WM_MOUSEACTIVATE` und nicht aktivierende Positionswechsel sind dokumentiert. Zeigereingabe und transparente Außenflächen sind getrennt zu prüfen. Für Tastatur und Screenreader ist ein regulär aktivierbarer Zugriff vorgesehen. [Erweiterte Fensterstile](https://learn.microsoft.com/en-us/windows/win32/winmsg/extended-window-styles) · [WM_MOUSEACTIVATE](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mouseactivate) |
| DPI und Monitore | Per-Monitor-V2, `WM_DPICHANGED`, Monitorzuordnung und Arbeitsbereich liefern die Grundlagen. Geometrie bei negativen Koordinaten, in Remote-Sitzungen und beim Hotplug bleibt eine lokale Testaufgabe. [High-DPI-Entwicklung](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows) · [WM_DPICHANGED](https://learn.microsoft.com/en-us/windows/win32/hidpi/wm-dpichanged) · [MonitorFromWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-monitorfromwindow) |
| Transparenz, Blur und Rendering | WPF unterstützt frei geformte transparente Fenster. DWM dokumentiert System-Backdrops ab Windows 11 Build 22621. Die Kombination mit einem transparenten Overlay ist eine Machbarkeitsfrage. Deckende Flächen sind der vorgesehene Rückfall. [WPF-Technologieregionen](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/technology-regions-overview) · [DWM-Fensterattribute](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute) · [DWM-Backdrop-Typen](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwm_systembackdrop_type) |
| Medien | GSMTC bietet Sitzungsliste, Wechselereignisse, Wiedergabe- und Timeline-Informationen. Aktionen nach den Fähigkeiten der Sitzung aktivieren und Rückgabewerte berücksichtigen. Manager-Zugriff lokal bestätigt, Medien-Apps und Paketkontext bleiben je Zielumgebung zu testen. [GSMTC Manager](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager) · [GSMTC Session](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssession) |
| System-HUD | Core Audio liefert Lautstärke/Mute und Endpoint-Wechsel. Helligkeit hängt von Display und Treiber ab. Microsoft warnt bei Monitorsteuerung über DDC/CI vor uneinheitlicher Hardwareunterstützung. Systemakku und Bluetooth-GATT sind getrennte Datenquellen. [Core Audio](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume) · [Endpoint-Wechsel](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nn-mmdeviceapi-immnotificationclient) · [WMI-Helligkeit](https://learn.microsoft.com/en-us/windows/win32/wmicoreprov/wmimonitorbrightnessmethods) · [DDC/CI](https://learn.microsoft.com/en-us/windows/win32/api/highlevelmonitorconfigurationapi/nf-highlevelmonitorconfigurationapi-setmonitorbrightness) · [Systemakku](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getsystempowerstatus) · [Bluetooth GATT](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/gatt-client) |
| Dock und Fenster | `EnumWindows`, ausprozessige WinEvents und `DWMWA_CLOAKED` können Kandidaten erkennen. AppUserModelID ist, wenn verfügbar, ein Gruppierungssignal. Mehrprozess-Apps, virtuelle Desktops und Randlos-Vollbild brauchen Tests. `SetForegroundWindow` kann abgelehnt werden. Fensteraktionen zeigen in dem Fall den tatsächlichen Ausgang. DWM-Thumbnails hängen am Zielfenster. Seit 0.10.1 verwendet das Dock integrierte Fenstertitel und ruft die Thumbnail-API nicht auf. [EnumWindows](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumwindows) · [WinEvents](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook) · [AppUserModelID](https://learn.microsoft.com/en-us/windows/win32/shell/appids) · [Fokusregeln](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow) · [Thumbnails](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmregisterthumbnail) |
| Arbeitsfläche und Systemanzeigen | `SHAppBarMessage` kann eine zusätzliche Leiste registrieren und Bildschirmfläche reservieren. Registrierung, Positionsupdates und Abmeldung müssen nachgewiesen werden. Für universellen Taskleisten-Ersatz und Unterdrückung beliebiger Windows-HUDs wurde keine geeignete öffentliche Schnittstelle identifiziert. [AppBar-Dokumentation](https://learn.microsoft.com/en-us/windows/win32/shell/application-desktop-toolbars) |
| Dateien, Zwischenablage, Meetings | WPF bietet Drag-and-drop. Der Clipboard-Listener unterstützt Ereignisse und Windows-Clipboard-Formate enthalten Hinweise für Speicherung und Weitergabe. `RegisterHotKey` kann bei Konflikten fehlschlagen. Ein Core-Audio-Mute beschreibt den gewählten Endpunkt. Kamera- und Capture-Dokumentation begründet keine vollständige appübergreifende Aktivitätserkennung. [Datei-Drop](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/drag-and-drop-overview) · [Clipboard Listener](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-addclipboardformatlistener) · [Clipboard-Formate](https://learn.microsoft.com/en-us/windows/win32/dataxchg/clipboard-formats) · [Hotkeys](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) · [Kamera-Berechtigungen](https://support.microsoft.com/en-us/windows/privacy/manage-app-permissions-for-a-camera-in-windows) · [Windows Graphics Capture](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture) |
| Gaming, Streaming und Performance | OBS dokumentiert ein WebSocket-Protokoll. PresentMon dient als mögliche externe Messreferenz für Frame-Zeiten. Erfassbarkeit und Berechtigungen sind je Zielsystem zu prüfen. Temperaturen und Gaming-FPS bleiben hardware- und treiberabhängig. [OBS WebSocket](https://github.com/obsproject/obs-websocket) · [PresentMon](https://github.com/GameTechDev/PresentMon) · [Windows Performance Toolkit](https://learn.microsoft.com/en-us/windows-hardware/test/wpt/) |
| Distribution | Ungepacktes, frameworkabhängiges x64-Artefakt für interne Tests, Desktop-Runtime als Voraussetzung. Self-contained und signiertes MSIX oder signierter Installer werden anhand sauberer Windows-Installationen verglichen. Package Identity wird bei bedarfstreibenden APIs separat geprüft. [Bereitstellungsmodelle](https://learn.microsoft.com/en-us/dotnet/core/deploying/) · [WPF mit MSIX](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/dotnet/package-app) · [MSIX-Signierung](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview) |

## Machbarkeitsproben und Status

| Probe | Zeitpunkt | Bestanden, wenn |
| --- | --- | --- |
| Fenster, Fokus und DPI | Phase 1 | Notch und Dock sitzen lokal korrekt auf beiden aktiven 96-DPI-Monitoren. Per-Monitor-V2, Fokus beim Notch-Klick und transparente Ecken sind geprüft. Andere DPI- und Hotplug-Konfigurationen bleiben Hardwareprüfungen. |
| Medien und Sitzungswechsel | Phase 3 | Chrome, Edge und ein nativer Windows-Mediaplayer liefern Metadaten über GSMTC im ungepackten Build. Quellenwechsel, Befehle und Modulstopp wurden live geprüft. Spotify bleibt ein gesonderter Endgerätetest. [Dynamic Notch](DYNAMIC_NOTCH.md) |
| Transparenz und Animation | Phase 1 | Form und Text bleiben auf dunklem und hellem Desktop lesbar. Keine dauerhafte Render-Schleife im Idle. Vergleich eines deckend gestalteten Overlays mit einer Variante mit transparenten Rändern. Bei Bedarf folgt ein kleiner WinUI-3-Gegenversuch am selben Szenario. |
| Fensterinventar und Vollbild | Phase 2 | Zwei Explorer-Fenster und die paketierte Rechner-App wurden lokal erkannt. Normales Maximieren, randloses Vollbild und die Auswirkung pro Monitor sind verifiziert. Spezialfälle stehen im Entwicklungsbericht. [Smart Dock](SMART_DOCK.md) |
| System-Audio und Energie | Phase 3 | MMDevice und Endpoint Volume wurden an zwei HDMI-Ausgängen geprüft. Energieereignisse und Zustandsabbildung sind implementiert. Lokale Hardware meldet keinen Akku und keine kompatible WMI-Bildschirmhelligkeit. Bluetooth-Watcher lieferten eine echte leere Verbindungsliste. [Dynamic Notch](DYNAMIC_NOTCH.md) |
| Phone Connect, AppBar und Veröffentlichung | Vor der jeweiligen Phase | Browservertrauen und Gerätekopplung, Abschalten und Fehler-Rückbau bzw. Signierung und Paketidentität erfüllen die Nachweise aus [Sicherheit](SECURITY.md) und [Tests](TESTING.md). |

[Feature-Matrix](FEATURE_MATRIX.md) · [Architektur](ARCHITECTURE.md) · [Roadmap](ROADMAP.md)
