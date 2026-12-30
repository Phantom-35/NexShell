# Aufbau der geöffneten Island

## Erste Öffnung · 30. Dezember 2026 · lokal nach 0.36.13

Das vorbereitete Bild unter der Island war schon vor dem ersten Öffnen vorhanden. Den ersten Aufbau der Steuerelemente erledigte WPF weiterhin beim Betreten. `PrepareLayout` misst Navigation und Inhalt einmal mit niedriger Priorität, solange die Island kompakt ist. Die beiden Bereiche sind dabei unsichtbar und anschließend wieder eingeklappt. Der Ablauf ändert weder Fokus noch aktuelle Seite. Wenn die Island schon geöffnet ist, entfällt die Vorbereitung. Bei einer Startverzögerung diesen einen Auftrag isoliert entfernen und die [erste Öffnung filmen](TESTING.md).

Ohne Medien baut der Auftrag auch die [Tageszeilen](ISLAND_DAY.md) aus bereits vorliegenden Daten auf. Beim Öffnen zählt der aktuelle Zustand. Die Größe wird weiterhin anhand dieses Inhalts bestimmt. Ein fester Zielwert könnte neu eingegangene Inhalte abschneiden.

## Öffnen · 29. Dezember 2026 · lokal

Bei der Aufnahme wuchs die Breite schneller als die Höhe. Die Unterkante zog noch nach, als die Breite schon fast stand. Die Höhe folgt beim Öffnen nun einer stärker gedämpften Feder über dieselbe Zeit. Die Einstellung für die Bewegungsgeschwindigkeit bleibt gültig. Nur die aktive Inhaltsansicht benötigt eine Höhenmessung, Seiten und Dateiablage haben eine eigene Höhe. Die gesamte Oberfläche vor jeder Größenentscheidung neu anzuordnen entfällt.

Die Endgröße festzuschreiben würde neue Inhalte abschneiden. Bei erneutem Nachziehen zuerst die Zielhöhen und den Bildschirmfilm vergleichen. [Messung](PERFORMANCE_AUDIT.md) und [Vorbereitung des Glases](LIQUID_GLASS_RENDERER.md).

**Stand 26. Dezember 2026, ab 0.30.0.** Bens Rückmeldung zu 0.29.0: „die Island, die braucht nochmal ein komplettes Rework. Vom Workflow, vom Design“, besonders die Unterseiten. Bis dahin lagen Schnellaktionen, Modulverzeichnis und Seitennavigation in drei verschiedenen Leisten am unteren Rand. Jede Seite hatte eine eigene Breite und Kopfzeile und stellte ihre Zeilen in einen zusätzlichen Kasten.

## Bedienung

| Tab | Seiten |
| --- | --- |
| Heute | Uhr oder Wetter, laufender Timer, Tagesliste, Eingabezeile, Modi. Das Wetter öffnet sich von hier. |
| Musik | Player und Quellen. Nur sichtbar, solange eine Mediensitzung besteht |
| Planen | Aufgaben, Kalender |
| Notizen | Liste, darin der Editor |
| Ablage | Zwischenablage, Dateien |
| Uhr | Timer, Weltuhr |
| Handy | [Phone Connect](PHONE_CONNECT.md) |
| System | Leistung, Datenschutz, Kamera, Streaming, Livechat |

- Die Tabs stehen immer oben und bewegen sich nie. Die Markierung gleitet zum gewählten Tab.
- Verwandte Seiten stehen als Titel nebeneinander. Ein Tab öffnet die zuletzt benutzte seiner Seiten.
- In einer Aufgabe, einer Notiz oder dem Wetter steht statt der Titel ein Zurückpfeil. Ein zweiter Klick auf den Tab führt ebenfalls zurück.
- Rechts neben dem Titel stehen höchstens vier Aktionen der Seite. Löschen fragt an derselben Stelle nach: Das Symbol wird für vier Sekunden zum Wort.
- Abgeschaltete Module haben keinen Tab. Während einer Handy-Kopplung sind die übrigen Tabs gesperrt.
- Der Pfeil oben rechts schließt immer. Bis 0.29.0 konnte er eine nur durch Überfahren geöffnete Island festhalten.
- Aufgaben speichern sofort. Die Frage nach ungespeicherten Änderungen entfällt. Fällig wird eine Aufgabe über **Heute**, **Morgen**, **Nächste Woche** oder getippt, zum Beispiel „Freitag 15 Uhr“.

## Regeln für neue Seiten

1. Eine Seite ist ein `UserControl` mit `IIslandPage`: Höhe, Unteransicht, Aktionen, Rückweg. Kopf, Tabs, Breite und Bewegung gehören der Hülle ([NotchWindow.Pages](../src/NexShell.Desktop/NotchWindow.Pages.cs)).
2. Alle Seiten sind gleich breit (`IslandLayout.Width`). Beim Wechsel bewegt sich nur die Unterkante. Höher als 400 Einheiten scrollt der Inhalt, eine Hauptaktion bleibt dabei sichtbar.
3. Zeilen, Felder, Auswahlknöpfe und leere Seiten kommen aus [IslandParts](../src/NexShell.Desktop/IslandParts.cs). Kein Kasten um eine Liste. Aktionen einer Zeile erscheinen beim Überfahren und mit Tastaturfokus.
4. Eine leere Seite sagt, was hier hingehört, und bietet höchstens eine Hauptaktion.

## Entscheidungen vom 26. Dezember 2026

| Entscheidung | Grund | Alternative | Neu bewerten, wenn |
| --- | --- | --- | --- |
| Tabs oben | Die Island hängt am oberen Rand. Unten würden sie bei jedem Seitenwechsel wandern | Leiste unten, wie bis 0.29.0 | die Island an anderer Stelle sitzen kann |
| Symbole mit Namen beim Überfahren statt Beschriftung | Acht Wörter passen nicht in eine Zeile | Weniger Tabs mit „Mehr“ | Symbole im Alltag verwechselt werden |
| Übersicht der Widgets entfällt, **Heute** übernimmt sie | Beide zeigten Wetter, Termine und Timer | Zwei Übersichten | – |
| Eine Breite für alles | Seitliche Sprünge beim Wechsel wirkten unruhig | Breite je Seite | eine Seite nachweislich mehr Platz braucht |

## Prüfung

`--desktop-capture <Ordner> island` nimmt jede Seite hell und dunkel auf, `--desktop-day` bedient Heute, Wetter und Kalender, `--desktop-island-return` prüft den ruhenden Zeiger beim Tabwechsel, `--desktop-island-pages` klickt mit echtem Zeiger durch alle Tabs und Seiten, schreibt eine Notiz und schließt über den Pfeil, `--desktop-layout` sucht überlappende und abgeschnittene Texte.

[Island im Alltag](ISLAND_DAY.md) · [Dynamic Island](DYNAMIC_NOTCH.md) · [Widgets](WIDGETS.md) · [Produktivität](PRODUCTIVITY.md)
