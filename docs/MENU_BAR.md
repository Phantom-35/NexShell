# Menüleiste oben

**26. Dezember 2026 · 0.22.0, unveröffentlicht.** Eine schmale Glasleiste am oberen Rand jedes Bildschirms. Sie ist ab Werk aus. Einschalten unter **Smart Dock → Menüleiste oben** oder im Tray-Menü.

## Aufbau

| Bereich | Inhalt |
| --- | --- |
| Links | NexShell-Menü, aktives Programm, **Fenster**, **Anordnen** |
| Mitte | Island auf ihrem Bildschirm. In Ruhe bleibt sie leer und schmal, weil Uhrzeit und Datum schon rechts stehen. Musik, Modi, Timer und Meldungen erscheinen wie gewohnt. |
| Rechts | Infobereich (beim Taskleisten-Ersatz), USB-Geräte, Netzwerk, Lautstärke, Akku, Datum und Uhrzeit |

Die Kapsel neben dem Dock entfällt, solange die Leiste sichtbar ist. Der Statusbereich öffnet dieselbe [Schnellsteuerung](NATIVE_CONTROL_CENTER.md) wie das Dock, hier unter der Leiste. Ein Klick auf die Uhr öffnet die Windows-Mitteilungen, das Mausrad über dem Status ändert die Lautstärke.

## Menüs

- **NexShell-Menü:** Über diesen PC, Einstellungen, Updates, zuletzt benutzte Dateien, Programm sofort beenden, Energie sparen, Ruhezustand, Neu starten, Herunterfahren, Sperren, Abmelden. Gezeigt wird nur, was Windows auf diesem Gerät anbietet.
- **Programm:** neues Fenster, ausblenden, andere ausblenden, alle Fenster schließen.
- **Fenster:** minimieren, maximieren, Vollbild (mit eingeschalteten [Fensterknöpfen](WINDOW_BUTTONS.md)), schließen, Liste der offenen Fenster.
- **Anordnen:** Hälften und Viertel des Bildschirms.

Genau eine Zeile leuchtet blau mit weißer Schrift: die unter dem Zeiger oder, bei Tastaturbedienung, die fokussierte. Dieselbe Zeile verwenden Start, Dock und das Menü am grünen Fensterpunkt. Das Blau ist fest gewählt und folgt nicht dem Windows-Akzent, der Kontrast beträgt 5,3 zu 1 (26. Dezember 2026, Bens Vorgabe).

Ist ein Menü offen, wechselt der Zeiger ohne Klick zum nächsten. Escape, ein Klick daneben oder ein zweiter Klick schließen es. Pfeiltasten wandern durch die Zeilen.

## Entscheidungen vom 26. Dezember 2026

| Thema | Entscheidung | Grund und Neubewertung |
| --- | --- | --- |
| Platz | Die Leiste reserviert ihre Höhe über `SHAppBarMessage`. | Dokumentierte Schnittstelle. Maximierte Fenster beginnen darunter. Windows gibt den Platz auch nach einem Absturz zurück, geprüft mit einem beendeten Prozess. |
| Vollbild | Die Leiste weicht wie das Dock, der reservierte Platz bleibt. | Andere Fenster springen dadurch nicht. |
| Menüs fremder Programme | Keine Einträge wie Datei oder Bearbeiten. | Windows bietet dafür keine einheitliche Schnittstelle. Eingriffe in fremde Prozesse schließt [Sicherheit](SECURITY.md) aus. |
| Sofort beenden | Eigene Rückfrage mit Hinweis auf ungespeicherte Arbeit. Explorer und NexShell sind ausgenommen. | Nicht umkehrbar. |
| Zuletzt benutzt | Liest beim Öffnen die Verknüpfungen, die Windows selbst führt. | NexShell speichert und protokolliert keine Dateinamen und keine Fenstertitel. |
| Fokus | Das offene Menü hält die Tastatur und gibt sie vor jeder Aktion an das vorherige Programm zurück. | Fensterbefehle treffen das Programm, zu dem das Menü gehört. |

## Rückweg

Ausschalten in den Einstellungen oder im Tray-Menü entfernt die Leiste sofort. Kapsel, Island-Höhe und Arbeitsfläche kehren zurück. Die Windows-Taskleiste ist davon unabhängig. [Dock als Taskleiste](TASKBAR.md)

## Prüfung

`NexShell.Desktop.Tests.exe --desktop-menubar [Ordner]` prüft am echten Desktop: Lage und Höhe auf jedem Bildschirm, reservierten Platz, Island vor der Leiste, Vollbild und Rückkehr, alle Menüs, Herunterfahren genau einmal (Aktion ersetzt), Anordnen eines Testfensters, entfallene Kapsel sowie Rückgabe des Platzes beim Schließen und nach einem Absturz. Bestanden auf Windows-Build 26300 mit zwei Bildschirmen und 96 DPI.

Offen: Alltag im installierten Build, höhere und gemischte DPI, echte Vollbildspiele, Zusammenspiel mit dem dauerhaften Taskleisten-Ersatz über längere Zeit.
