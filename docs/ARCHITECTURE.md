# Architektur

## Laufzeit und Abhängigkeiten

NexShell verwendet C#/.NET 10 mit WPF für die Fenster. Der Prozess läuft einmal pro Windows-Benutzer und interaktiver Sitzung und besitzt einen WPF-Dispatcher. Notch, Dock, Settings und App-Suche sind eigene Top-Level-Fenster. Ein integrierter WinForms-`NotifyIcon` hält Einstellungen, App-Suche und Beenden aufrufbar. Die Solution verwendet das .NET-11-SDK für den Build von .NET-10-Artefakten.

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
| `NexShell.Windows` | Windows-Systemsignale, WinEvents, Shell-Katalog, App-Start, DWM-Vorschauen sowie Adapter für Medien, Lautstärke, Energie, Helligkeit und Bluetooth. |
| `NexShell.Tests` | Paketfreier Konsolen-Runner für das Core-Projekt. Tests verwenden ein eigenes temporäres Verzeichnis. |

Die Ansichten führen UI-Ereignisse an App-Controller und Koordinatoren weiter. WPF und die Windows-Interop verwenden gemeinsame Modelltypen aus Core. Einstellungen werden als unveränderliche Snapshots weitergereicht.

## Start, Stopp und Fehler

1. Ein sitzungslokaler Mutex mit Benutzer-SID bestimmt die Instanz. Ein benanntes AutoReset-Event signalisiert einen Zweitstart. Die erste Instanz öffnet ihre Einstellungen auf dem Dispatcher. Die zweite beendet sich.
2. Einstellungen und Monitore laden, Tray anmelden und sichtbare Overlays erzeugen. Beim manuellen Start erscheint das Settings Center. Sein Schließen beendet die Anwendung nicht.
3. Einstellungen, Notch-Zustände und Shell-Signale laufen seriell am Dispatcher. Im ausgeblendeten Zustand laufen keine Notch-Anzeigetimer. Deaktivierte Module geben ihre Ressourcen frei. Das Dock hält App-Icons bei reinen Aktivitätswechseln stabil.
4. Explizites WPF-Shutdown schließt die Fenster. Die App speichert ausstehende Änderungen, meldet Tray und Systemsignale ab und gibt den Instanzschutz zuletzt frei. Fehler bei Positionierung und Programmstart werden im Settings Center gemeldet. Unerwartete Dispatcherfehler werden protokolliert und führen zu einem kontrollierten Ende.

Die Dock-Koordination verwaltet die gemeinsamen WinEvent-Hooks. Aktives Dock und App-Suche benötigen das Fensterinventar. Wenn nur die Notch eine Vollbildprüfung braucht, werden ausschließlich Vordergrund, relevante Geometrie und Schließen dieses Fensters beobachtet. Die Shell-Abfragen und Icon-Aufbereitung laufen über eine STA-Warteschlange.

## Smart Dock

Der App-Katalog liefert `InstalledApp`-Einträge. Der Windows-Adapter liefert `TrackedWindow`-Snapshots. `DockModel.Project` führt beides mit der gespeicherten Pin-Reihenfolge zusammen. Die UI hält Symbole bei reinen Aktivitäts- oder Titelwechseln stabil. Eine strukturelle Änderung während eines Menüs oder Drag-and-drop wird unmittelbar nach Ende der Interaktion sichtbar. Die App-Suche kann alle erkannten laufenden Gruppen anzeigen.

Der Vordergrundstatus ermittelt randloses Vollbild im tatsächlichen Monitorrechteck. Auto-Hide wird unabhängig davon über Zeiger und Timer gesteuert. Die optionale DWM-Vorschau ist ein separates passives Fenster mit zeitlich begrenzter Lebensdauer. Die konkreten Entscheidungen und die Untersuchung zur Windows-Arbeitsfläche stehen im Entwicklungsbericht. [Smart Dock](SMART_DOCK.md)

## Fenster, DPI und Fokus

WPF rechnet das Layout in DIPs. Win32 liefert Arbeitsbereiche in Pixeln. Das Manifest aktiviert Per-Monitor-V2. Der Adapter verwendet die effektive HWND-DPI und berechnet die Position bei einem DPI-Wechsel erneut. Der Mittelpunkt liegt horizontal im Arbeitsbereich. Notch und Dock erhalten je 8 DIPs Abstand zu dessen oberer bzw. unterer Kante. Monitore werden nach Möglichkeit über ihre Geräteidentität gespeichert. Ein fehlender Zielmonitor fällt auf den Primärmonitor zurück und behält die Präferenz bei.

Die Overlays sind transparente, nicht aktivierende Toolfenster mit gezeichneten, deckenden Karten. Die Notch animiert die sichtbare Karte innerhalb der Fensterfläche. Vollständig transparente Bereiche sind für Klicks durchlässig. Einstellungen und Tastaturalternativen liegen im aktivierbaren Hauptfenster. [Tests](TESTING.md)

## Zustandsmodell der Notch

`NotchState` verbindet die Basisinhalte Uhr und aktuelle Mediensitzung mit dem geöffneten Zustand, sichtbaren Hinweisen und Vollbildregeln. Kritischer Akku hat Vorrang vor niedrigem Akku, Lautstärke, Netzwechsel und Bluetooth. Gleichartige Statusereignisse ersetzen einander. Nach Ablauf werden Inhalte anhand des aktuellen Zustands neu gewählt. Die erweiterte Medienbedienung bleibt bei gewöhnlichen Hinweisen erhalten.

`NotchWorkspace` glättet Windows-Callbacks am Dispatcher, bindet Adapter beim Aktivieren und entfernt sie beim Abschalten. GSMTC-Metadaten und Coverlesevorgänge können storniert werden. Der Renderer verwendet bei sichtbar erweiterten laufenden Medien einen Fortschrittstimer. Vollbild und Deaktivierung stoppen die Darstellungstimer. Die Adapter- und Hardwaregrenzen sind im Entwicklungsbericht beschrieben. [Dynamic Notch](DYNAMIC_NOTCH.md)

## Einstellungen und Daten

Versioniertes JSON in `%LOCALAPPDATA%/NexShell/` speichert Präferenzen und Pins. Der Settings-Dienst validiert die Werte. Der Dispatcher fasst Änderungen für 350 ms zusammen und schreibt eine kleine temporäre Datei am selben Ort. Der Speichervorgang ersetzt die Hauptdatei erst nach erfolgreichem Schreiben. Bei Lesefehlern verwendet die App eine gültige Sicherung oder Standardwerte. Neuere Schema-Versionen bleiben erhalten und die Sitzung bleibt bedienbar.

Lokale Logs rotieren ab rund 128 KiB und enthalten Zeitpunkte, Aktionsnamen und Fehlercodes. Phase 1 verwendet deutsche UI-Texte in XAML und Code. Uhr und Datum folgen der Windows-Benutzerkultur. Ein Ressourcenmodell für weitere Sprachen ist eine spätere Erweiterung.

## Architekturentscheidungen

| Entscheidung | Stand und Datum | Gründe und Neubewertung |
| --- | --- | --- |
| C#/.NET 10 LTS, WPF sowie Win32 und WinRT | Umgesetzt · 2026-12-01 | Lokaler Release-Build und Desktop-Abnahme stützen die Kombination. WinUI 3 bleibt bei später nachgewiesenen Grenzen ein Vergleichskandidat. |
| Ungepackter x64-Build ab Windows 11 Build 26100 | Umgesetzt · 2026-12-01 | Geringes Setup und .NET Desktop Runtime als Voraussetzung. Zugriff auf tatsächliche Windows-Mediensitzungen ist im lokalen ungepackten Build bestätigt. |
| Dokumentierte Overlay-Fenster und unangetastete Shell | Umgesetzt · 2026-12-01 | Arbeitsbereiche liefern die Anker. AppBar bleibt eine spätere getrennte Prüfung. |
| Zentrale UI-Ereignisse am App-Controller | Umgesetzt · 2026-12-01 | Die überschaubare Foundation hält den Einstellungszustand zentral. Bei komplexen Seiten oder asynchronen Modulen die Aufteilung neu bewerten. |
| WinForms-NotifyIcon im Windows-Adapter | Umgesetzt · 2026-12-01 | Windows-Bordmittel mit Tray-Menü und Freigabe über Dispose. Eigene NotifyIcon-Nachrichten wären zusätzlicher Interop-Code. |

[Technische Recherche](TECHNICAL_RESEARCH.md) · [Roadmap](ROADMAP.md) · [Sicherheit](SECURITY.md) · [Tests](TESTING.md)
