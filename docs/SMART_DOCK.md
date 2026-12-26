# Smart Dock · Entwicklungsbericht Phase 2

**Seit 0.30.1 (26. Dezember 2026)** zeigt das Dock keine Musik-Kachel mehr. Grund: Ben empfand sie als doppelte App. Musik bleibt in der [Island](ISLAND_REWORK.md) und in den Schnelleinstellungen.

**Seit dem 25. Dezember 2026 ersetzt das Dock die Windows-Taskleiste auf Wunsch dauerhaft.** Es gilt [Dock als Windows-Taskleiste](TASKBAR.md). Die folgenden Absätze beschreiben frühere Stände.

**Namen und Vorschau, 27. Dezember 2026.** Auslöser war Bens Kritik am Schriftzug über den Symbolen. `DockLabel` zeichnet eine 28 Punkte hohe Kapsel mit kleiner Spitze, mittig über dem vergrößerten Symbol und immer 5 bis 6 Punkte darüber. Von Symbol zu Symbol wechselt sie sofort und blendet nur am Anfang und Ende. Die Fläche ist fast deckend. Alternative war Glas wie bisher, verworfen, weil es seinem Inhalt einige Bilder hinterherläuft und auf hellen Hintergründen schlechter lesbar ist. Minimierte Fenster neben dem Papierkorb zeigen dieselbe Vorschau wie laufende Programme, mit Zurückholen und Schließen. Neu bewerten, wenn Ben Glas wünscht. Prüfung: `--desktop-dock-label [Bildordner]`.

0.15.0 kann mehrere Docks aus einem Workspace anzeigen. Pins und laufende Fenster sind gemeinsam, Start-Pins eigenständig. Das Startmenü hat eine Scrollfläche, seine Suche und sein Fußbereich bleiben stehen. Live-Vorschauen öffnen nach etwa 600 ms. Der explizite Taskleisten-Test bietet auf dem Haupt-Dock reservierten oder schwebenden Betrieb. [Abnahme](PRODUCT_ACCEPTANCE_0.15.0.md)

0.13.0 kann beim ausdrücklich gestarteten Taskleisten-Test den unteren Rand durch temporäres Windows-Auto-Hide freigeben. Die AppBar und ein eigenes physisches Dock-Koordinatensystem halten die Position stabil. Der unabhängige Guard stellt die ursprüngliche Einstellung wieder her. [Versuch und Rückwege](PRODUCT_ACCEPTANCE_0.13.0.md)

0.12.2 enthält einen monitorbezogenen experimentellen Taskleisten-Ersatz mit 25-Sekunden-Test, AppBar-Reservierung und eigenständig startbarer Recovery. Der untere Rand muss für die Reservierung freigegeben sein. Die Übernahme gilt höchstens bis zum Ende der NexShell-Sitzung. [Bedienung und Rückwege](PRODUCT_ACCEPTANCE_0.12.2.md)

0.11.0 aktiviert Live-Fenstervorschauen für neue Profile. Bestehende Werte bleiben erhalten. NexShell Start verwendet die gleiche Pin-Reihenfolge wie das Dock. Der Windows-Auto-Hide-Modus lässt am Rand Raum für den nativen Zugriff. [Produktabnahme](PRODUCT_ACCEPTANCE_0.11.0.md)

0.10.8 ersetzt die verstreuten Systemaktionen durch ein eingebettetes Control Center. Die Bedienlogik orientiert sich an den Windows-Schnelleinstellungen. Die übrigen Dock-Ansichten folgen dem NexShell-Design. [Funktionsmatrix und technische Grenzen](NATIVE_CONTROL_CENTER.md)

0.10.7 erweitert die Suche zu **NexShell Start** im bestehenden Dock. Einstieg über das Raster, den Infobereich, das Settings Center oder das Suchkürzel. Geöffnete Ansichten zeigen Vorschläge, die Übersicht A–Z und laufende oder angeheftete Apps als Filter. Rechtsklick und die Kontextmenütaste öffnen integrierte Aktionen. Das kompakte Dock behält Abmessungen, Material und Magnification. [Launcher](INTELLIGENT_LAUNCHER.md)

0.10.6 schließt gewöhnliche Panels bei Fokuswechsel, Außenklick oder Escape im aktiven Panel. Die Suche öffnet Treffer mit einem Klick oder Enter. Lautstärke und Verbindungsstatus nutzen kompakte Systemansichten. [Bedienung und Fokus](UX_REFINEMENT_0.10.6.md)

0.10.5 trennt Klickflächen und Icon-Animation und reserviert den Fenstertitel im Grundzustand. Die App-Suche hält ihre Größe bis zum Schließen. [Interaktion und Stabilität](INTERACTION_STABILITY.md)

**Stand 2026-12-02 · Windows 11 x64**

Seit 0.5.1 nutzt das Dock eine kontinuierliche Entfernungskurve und eine zusammenhängende Glasfläche. [Redesign](VISUAL_REDESIGN.md)

## Bedienung

- Die Lupe, der Eintrag **App-Suche öffnen** im Tray und die Smart-Dock-Einstellungen öffnen den App-Katalog. Tippe einen App-Namen ein und drücke Enter zum Starten. **Nur laufende Apps** zeigt die Fenstergruppen, die Windows auf dem aktuellen Desktop meldet. **Aktualisieren** liest Windows-Apps erneut ein.
- **Anpinnen** und **Vom Dock lösen** sind im Katalog und im Kontextmenü verfügbar. Pins zwischen zwei angehefteten Symbolen ziehen. Ihre Reihenfolge lässt sich auch im Settings Center ändern. **EXE hinzufügen** steht für portable Programme bereit. Seit Phase 4 unterstützt das Dock bis zu 32 Pins und passt die sichtbaren Plätze an die Bildschirmbreite an. **Weitere Apps** öffnet die vollständige Pin-Liste in der App-Suche. [Customization](CUSTOMIZATION.md)
- Bei einem einzelnen Fenster aktiviert ein Klick das Fenster oder stellt es wieder her. Ein erneuter Klick auf das aktive Einzelfenster minimiert es. Bei mehreren Fenstern öffnet ein Klick die Gruppenliste. Der längere Indikator markiert die aktive Gruppe, die Zahl mehrere Fenster.
- Uhr und Datum öffnen die Windows-Seite für Datum und Uhrzeit. Die Schnellsteuerung bietet nativ Pegel und Mute, WLAN-/Ethernet-Adapterstatus, Bluetooth-Gerätezahl und Anzeigeinformationen. Unterstützte interne Bildschirme bieten einen Helligkeitsregler, Systeme mit Akku einen Ladestand.
- In den Smart-Dock-Einstellungen lassen sich Auto-Hide und die Vollbildregel getrennt steuern. Auto-Hide reduziert das Dock bei inaktivem Zeiger auf einen schmalen Griff im Arbeitsbereich. **Fenstertitel beim Zeigen einblenden** ergänzt den App-Namen um den Titel des aktiven oder ersten verfolgten Fensters. Ein Rechtsklick öffnet Fenster- und Pin-Aktionen im Dock.

## Entscheidungen vom 1. Dezember 2026

| Status | Entscheidung | Gründe und Neubewertung |
| --- | --- | --- |
| Umgesetzt | Windows Shell-App-Katalog als Quelle | AppsFolder enthält Startmenü- und paketierte Anwendungen. Die gespeicherte Shell-Identität wird vor Start gegen den aktuellen Katalog geprüft. Ein STA-Hintergrundthread hält Shell-Bindung und Icon-Anfragen vom UI-Dispatcher fern. Portable Programme behalten den lokalen EXE-Pfad. |
| Umgesetzt | Shell-Bilder mit begrenztem Sitzungscache | Shell-Bilder werden für Windows-Einträge angefragt, lokale EXE-Icons dienen als Rückfall und ein eingebautes Symbol steht sofort bereit. Bis zu 256 Ergebnisse werden im Arbeitsspeicher geteilt. Katalogaktualisierung räumt den Cache. Eine persistente Icon-Dateiablage wäre erst bei konkretem Bedarf sinnvoll. |
| Umgesetzt | Ereignisbasierte Fensterliste | Ausprozessige WinEvents lösen zusammengefasste Snapshots aus. HWND, Prozess-ID, Fenstertitel und Sichtbarkeit werden geprüft. Die Gruppierung nutzt AppUserModelID, eindeutige Programmzuordnung und lokalen Pfad. Paketierte Frames können die App-ID ihres eingebetteten Fensters liefern. |
| In 0.10.9 wieder integriert | DWM-Live-Vorschau | Opt-in. Passiver DWM-Bildhost mit begrenzten, anklickbaren Vorschauen und Titel-Fallback. Eingebettete Fensterliste weiterhin erreichbar. [Lifecycle](VISUAL_QUALITY_AUDIT_0.10.9.md#dock-vorschau) |
| Umgesetzt | Schema 2 für Pins und Dock-Verhalten | Vorhandene EXE-Pins bleiben verwendbar. Neue Pins können Shell-Identitäten speichern. Die Einstellungen bleiben atomar gespeichert und neuere Schemata geschützt. |
| Offen | Optionale Arbeitsflächenreservierung und Taskleisten-Ersatz | Ein isolierter Lesetest bestimmte die vorhandene primäre Windows-Taskleiste bei Pixel `0,1032–1920,1080`. Für eine spätere AppBar sind eigene Fensterregistrierung, Positionsaushandlung, Abmeldung und Rückbau bei Absturz bzw. Explorer-Neustart nachzuweisen. |

[Windows-App-Katalog](https://learn.microsoft.com/windows/configuration/store/find-aumid) · [Shell-Start](https://learn.microsoft.com/en-us/windows/win32/shell/folderitem-invokeverb) · [Shell-Icons](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ishellitemimagefactory) · [Windows-Ereignisse](https://learn.microsoft.com/en-us/windows/win32/winauto/event-constants) · [DWM-Vorschau](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmregisterthumbnail)

## Windows-Arbeitsfläche und Taskleiste

Die AppBar-Dokumentation beschreibt `ABM_NEW`, `ABM_QUERYPOS`, `ABM_SETPOS` und `ABM_REMOVE` für zusätzliche Leisten. Der isolierte Test führte ausschließlich `ABM_GETTASKBARPOS` aus. Die Foundation-Geometrie im bestehenden Windows-Arbeitsbereich gilt weiterhin für das Dock. [AppBar-Dokumentation](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage)

Windows Shell Launcher ersetzt die gesamte Explorer-Shell bei der Anmeldung und ist auf bestimmte Windows-Editionen begrenzt. Daraus ergibt sich kein verifizierter Taskleisten-Ersatz für den normalen Windows-11-Desktop. Ein späterer Versuch erfordert eine getrennte Testumgebung und explizite Aktivierung nach einem nachgewiesenen Rückweg. [Shell Launcher und unterstützte Editionen](https://learn.microsoft.com/en-us/windows/configuration/shell-launcher/)

## Grenzen der örtlichen Abnahme

- Portables ohne Startmenü-Eintrag lassen sich manuell als EXE anpinnen. Der Katalog übernimmt die von Windows bereitgestellten Einträge, einschließlich einzelner Hilfe- oder Verwaltungstools.
- Die Fenstererkennung filtert leere, unsichtbare, durch DWM verdeckte, viele besitzergesteuerte und als Toolfenster markierte Fenster sowie bekannte Shell-Klassen und Systemprozesse. Programme mit eigener Fensteridentität können eine Sonderzuordnung benötigen.
- Fokus und Fensteraktionen unterliegen den Windows-Berechtigungen. Bei Ablehnung erscheint eine Meldung. Fenstertitel stammen aus der bestehenden Fensterverfolgung. Minimierte Fenster können über die Gruppenliste wiederhergestellt werden.
- Die Vollbildregel prüft das Vordergrundfenster und den Bildschirm, den sein Rahmen vollständig abdeckt. Geprüft sind normales Maximieren und randloses Vollbild. Spezialfälle wie exklusives Spielvollbild, erhöht gestartete Ziele, physischer DPI-Wechsel und Hotplug bleiben offene Hardware- und Kompatibilitätsprüfungen.

[Architektur](ARCHITECTURE.md) · [Tests und Messungen](TESTING.md) · [Projektstatus](PROJECT_STATUS.md)

## Einstellungen im Dock

**26. Dezember 2026 · 0.31.1.** Öffnet man die NexShell-Einstellungen, erscheint ihr Symbol wie das jedes anderen Programms im Dock, auch minimiert. Beim Schließen verschwindet es. Ben wollte es nur bei aktiv geöffneten Einstellungen, deshalb kennt die Fensterliste genau dieses eine eigene Fenster. Alternative: alle eigenen Fenster zulassen, dann stünden Dock und Island selbst im Dock. „Programm sofort beenden“ bietet NexShell nicht an.

Geprüft in der gebauten App: öffnen, minimieren, wiederherstellen, schließen.
