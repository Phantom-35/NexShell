# Menüleiste oben

## Wechsel zwischen Menüs · 30. Dezember 2026 · lokal nach 0.36.13

Beim Sprung zu einem anders positionierten Menü blieb gelegentlich die alte Glasfläche nach der Schrift stehen. Bei aktivem Mitlesen blendet die Menüleiste die bisherige native Glasfläche zusammen mit dem alten WPF-Bild aus. Für das neue Menü gelten dessen eigene Maße. Ein sofortiger Wechsel ohne Freigabe im Zeichentakt ließ die Abweichung im Film bestehen. Auch bei der gewählten Lösung kann zwischen beiden Menüs ein Bild mit freiem Hintergrund liegen. Bei Flackern oder zusätzlicher Last die Freigabe in `MenuPanel.Open` mit [beiden Filmvarianten](TESTING.md) prüfen.

Das kurze Dock-Menü beginnt mit aktivem Mitlesen nach drei statt vier Zeichentakten einzublenden. Ohne Mitlesen sowie für Start und Schnellsteuerung bleiben die bisherigen Zeiten. Falls zuerst graue Flächen erscheinen, die Änderung in `DockWindow.OpenInline` gesondert zurücknehmen.

**29. Dezember 2026 · lokal nach 0.36.11.** Bei vorbereiteter Wallpaper-Linse ohne Mitlesen stand bei einem kurzen Menü in einzelnen Bildern schon der stark gefärbte Hintergrund ohne Schrift. In diesem Fall beginnt die WPF-Einblendung einen Zeichentakt früher. Das Glas wartet dabei höchstens 35 ms auf die Schrift. Der normale Live-Pfad, Menüs ohne vorbereitete Linse und der Wechsel zwischen offenen Menüs behalten ihren bisherigen Ablauf. In den Vergleichsfilmen sank beim ersten Logo-Menü die Anzahl abweichender Bildpunkte von 1.288 auf 22 bzw. 401. Die Gesamtdauer war nicht kürzer. Wenn die Schrift vor der Hülle steht, die Ausnahme in `OverlayChrome.Fade` mit [beiden Filmvarianten](TESTING.md) erneut prüfen.

**29. Dezember 2026 · 0.36.11.** Bei eingeschalteter Leiste baut die Anwendung im Leerlauf einmal die unsichtbare Hülle und die Zeilen des Logo-Menüs auf. Vor jeder Wiederverwendung prüft sie Sprache und verfügbare Energieaktionen erneut. Beim Verlassen löst sie die Zeigerbehandlung und den Scrollbereich. Die Unterseite zum Beenden von Programmen verwirft die vorbereitete Liste. Beim Positionswechsel verschwinden der alte Inhalt und seine Glasfläche zusammen. Die neue Fläche wird im Zeichentakt freigegeben. Auch eine erneut geöffnete Hülle hält den Inhalt bis zum Einblenden zurück. Die Inhalte anderer Menüs entstehen weiterhin beim Aufruf. Menü, Suche und Seitenmenüs wiederholen die Größenberechnung nur nach einem Wechsel der DPI-Skalierung. Bei abgeschnittenen Zeilen zuerst die zweite Messung wieder aktivieren und auf beiden Monitoren prüfen.

**29. Dezember 2026 · 0.36.9, lokal.** Beim direkten Wechsel zwischen offenen Menüs bleibt das Glas sichtbar. Nach dem Layout übernimmt es die neuen Maße im selben Durchlauf wie die Beschriftung. Im Film stand vorher neuer Text über dem kurzen Glas des alten Menüs. Ein zusätzlicher Warteschritt zeigte dagegen eine leere Glasfläche. Bei erneutem Versatz beide Glasvarianten mit dem [Filmtest](TESTING.md) prüfen.

**26. Dezember 2026 · 0.22.0.** Eine schmale Glasleiste am oberen Rand jedes Bildschirms. Sie ist ab Werk aus. Einschalten unter **Smart Dock → Leiste & Fenster** oder im Tray-Menü.

## Aufbau

| Bereich | Inhalt |
| --- | --- |
| Links | NexShell-Menü, aktives Programm, **Fenster**, **Anordnen** |
| Mitte | Island auf ihrem Bildschirm. In Ruhe zeigt sie seit 0.27.0 Termin, Aufgaben oder Wetter und bleibt sonst leer und schmal, weil Uhrzeit und Datum schon rechts stehen. [Island im Alltag](ISLAND_DAY.md) Musik, Modi, Timer und Meldungen erscheinen wie gewohnt. Seit 0.26.0 ist sie 36 statt 30 Punkte hoch und bei Musik so breit wie ihr Inhalt, die Leiste 38 statt 34. Grund: Ben fand sie „gequetscht“. Alternative: Island unter die Leiste ragen lassen, das verdeckt Titelleisten. Seit 0.30.1 (26. Dezember 2026) hängt sie bündig am Bildschirmrand, oben gerade und unten rund, und endet bei jeder Island-Größe mit der Leiste. Grund: Ben sah in 0.30.0 einen Spalt oben und einen Überstand unten. Alternative: kleinere Kapsel mitten in der Leiste, das wirkt wieder gequetscht. |
| Rechts | Infobereich (beim Taskleisten-Ersatz), USB-Geräte, Netzwerk, Lautstärke, Akku, Datum und Uhrzeit |

Die Kapsel neben dem Dock entfällt, solange die Leiste sichtbar ist. Der Statusbereich öffnet dieselbe [Schnellsteuerung](NATIVE_CONTROL_CENTER.md) wie das Dock, hier unter der Leiste. Ein Klick auf die Uhr öffnet die Windows-Mitteilungen, das Mausrad über dem Status ändert die Lautstärke.

## Menüs

- **NexShell-Menü** in der Reihenfolge des Mac: Über diesen PC · Einstellungen und Updates · Zuletzt benutzt · Programm sofort beenden · Energie sparen, Ruhezustand, Neu starten, Herunterfahren · Sperren, Abmelden mit Namen. „Zuletzt benutzt“ öffnet ein Untermenü daneben, auch mit Pfeil rechts, Pfeil links führt zurück. Gezeigt wird nur, was Windows auf diesem Gerät anbietet.
- **Programm:** neues Fenster, ausblenden, andere ausblenden, alle Fenster schließen.
- **Fenster:** minimieren, maximieren, Vollbild (mit eingeschalteten [Fensterknöpfen](WINDOW_BUTTONS.md)), schließen, Liste der offenen Fenster.
- **Anordnen:** Hälften und Viertel des Bildschirms.

Genau eine Zeile leuchtet blau mit weißer Schrift: die unter dem Zeiger oder, bei Tastaturbedienung, die fokussierte. Dieselbe Zeile verwenden Start, Dock und das Menü am grünen Fensterpunkt. Das Blau steht im [Designsystem](DESIGN_SYSTEM.md).

Ist ein Menü offen, wechselt der Zeiger ohne Klick zum nächsten. Escape, ein Klick daneben oder ein zweiter Klick schließen es. Pfeiltasten wandern durch die Zeilen, links und rechts wechseln zum Nachbarmenü, ein Buchstabe springt zur nächsten passenden Zeile. Der Wechsel per Zeiger gilt seit 0.24.0 auch für Geräte und Status. Eine offene Rückfrage bleibt dabei stehen, und eine gehaltene Eingabetaste beantwortet sie nicht. Lange Listen scrollen im Menü.

## Bewegung

**Seit 0.28.0, 26. Dezember 2026.** Ben: „dann kommt immer erst irgendwas anderes kurz“. Zwei Ursachen waren in Einzelbildern sichtbar:

- Alle Menüs teilen ein Fenster. Windows zeigte beim Öffnen für ein Bild dessen letzten Inhalt. Der wird jetzt vor dem Anzeigen verworfen (`UpdateLayeredWindow` mit Deckkraft 0). Alternative: ein Fenster je Menü, das kostet Speicher und Zeit beim ersten Öffnen.
- Das Dock-Fenster wuchs mit seinem Panel nach oben. Windows verschob dabei zuerst das alte Bild, das Dock sprang. Das Fenster behält jetzt die Größe, die Panels brauchen. Leere Flächen lassen Klicks durch.

Menüs stehen sofort und blenden kurz aus, wie auf dem Mac. Start und Schnelleinstellungen blenden in 145 ms ein und schneller aus. Glas und Inhalt beginnen erst, wenn der Inhalt gezeichnet ist. „Animationen reduzieren“ schaltet beides ab. Start behält sein Raster zwischen zwei Öffnungen im Speicher.

## Statussymbole

**Seit 0.28.0.** NexShell zeichnet Akku, WLAN, Netzwerk, Ton und USB selbst (`StatusSymbols.cs`). Gerade Kanten liegen auf ganzen Bildpunkten. Vorher kamen sie aus Segoe Fluent Icons, deren dünne Linien zwischen zwei Punkten lagen und grau und ausgefranst wirkten. Der Akku zeigt den echten Füllstand, rot bis 20 % und grün beim Laden. Keine Zeichnung stammt von Apple. Neu bewerten bei weiteren Symbolen.

## Entscheidungen vom 26. Dezember 2026

| Thema | Entscheidung | Grund und Neubewertung |
| --- | --- | --- |
| Platz | Die Leiste reserviert ihre Höhe über `SHAppBarMessage`. | Dokumentierte Schnittstelle. Maximierte Fenster beginnen darunter. Windows gibt den Platz auch nach einem Absturz zurück, geprüft mit einem beendeten Prozess. |
| Vollbild | Die Leiste weicht wie das Dock, der reservierte Platz bleibt. | Andere Fenster springen dadurch nicht. |
| Menüs fremder Programme | Keine Einträge wie Datei oder Bearbeiten. | Windows bietet dafür keine einheitliche Schnittstelle. Eingriffe in fremde Prozesse schließt [Sicherheit](SECURITY.md) aus. |
| Sofort beenden | Eigene Rückfrage mit Hinweis auf ungespeicherte Arbeit. Explorer und NexShell sind ausgenommen. | Nicht umkehrbar. |
| Ausschalten | Neu starten, Herunterfahren und Abmelden stehen direkt im Menü und fragen vor der Aktion nach. Kein Untermenü, kein Countdown. | So steht es auch auf dem Mac. Der dort übliche Countdown entfällt, damit ein versehentlicher Klick nichts schließt. Start behält sein eigenes Menü am Ein-/Aus-Knopf. |
| Zuletzt benutzt | Liest beim Öffnen die Verknüpfungen, die Windows selbst führt. | NexShell speichert und protokolliert keine Dateinamen und keine Fenstertitel. |
| Fokus | Das offene Menü hält die Tastatur und gibt sie vor jeder Aktion an das vorherige Programm zurück. | Fensterbefehle treffen das Programm, zu dem das Menü gehört. |

## Rückweg

Ausschalten in den Einstellungen oder im Tray-Menü entfernt die Leiste sofort. Kapsel, Island-Höhe und Arbeitsfläche kehren zurück. Die Windows-Taskleiste ist davon unabhängig. [Dock als Taskleiste](TASKBAR.md)

**27. Dezember 2026, für 0.33.11.** Beim Ausschalten blieb der reservierte Streifen leer, auf jedem Bildschirm 38 Pixel. Ursache: NexShell meldete ihn erst ab, als das Fenster der Leiste schon weg war. Windows nimmt die Abmeldung nur von einem vorhandenen Fenster an. Sie kommt jetzt vor dem Schließen. Die Desktop-Symbole rücken mit der Leiste um deren Höhe und behalten Reihen und Abstände. Gemessen mit 65 Symbolen auf zwei Bildschirmen: aus, an, beendet, abgestürzt und neu gestartet.

## Prüfung

`NexShell.Desktop.Tests.exe --desktop-smooth [Ordner]` filmt Öffnen und Schließen von Menüs, Schnelleinstellungen, Dock-Menü und Start und zählt Bildpunkte, die weder zum Bild davor noch zum Bild danach gehören. `--symbols <Datei>` zeichnet alle Statussymbole vergrößert.

`NexShell.Desktop.Tests.exe --desktop-menubar [Ordner]` prüft am echten Desktop: Lage und Höhe auf jedem Bildschirm, reservierten Platz, Island vor der Leiste, Vollbild und Rückkehr, alle Menüs, Untermenü, Rückfrage und Herunterfahren genau einmal (Aktion ersetzt), Anordnen eines Testfensters, entfallene Kapsel sowie Rückgabe des Platzes beim Schließen und nach einem Absturz. Bestanden auf Windows-Build 26300 mit zwei Bildschirmen und 96 DPI.

Offen: Alltag im installierten Build, höhere und gemischte DPI, echte Vollbildspiele, Zusammenspiel mit dem dauerhaften Taskleisten-Ersatz über längere Zeit.

## Rückfrage in 0.32.0

**27. Dezember 2026.** Die Frage vor Herunterfahren, Neustart, Abmelden und sofortigem Beenden steht in der Mitte des Bildschirms statt klein unter dem Logo. Ben fand sie „noch nicht so schön“. Oben steht das Zeichen der Aktion oder das Symbol des Programms, darunter die Symbole der offenen Programme, höchstens sieben und danach die Zahl der übrigen. Abbrechen schließt die Frage ganz. Sie bleibt im Fenster des Menüs, ein weiteres Fenster gibt es nicht. Eine Frist wie am Mac, nach der der PC von selbst herunterfährt, gibt es bewusst nicht: Ein versehentlicher Klick soll nichts beenden.

Die Reihenfolge des NexShell-Menüs entspricht weiter der des Mac und blieb unverändert.

## Fenster unter der Leiste

**27. Dezember 2026, 0.33.7.** Ben: „auf dem Laptop […] sind die drei bunten Punkte zum schließen immer oben unter der Leiste verschwunden“. **Ursache:** Die Einstellungen öffneten mittig mit fester Höhe von 800 Einheiten. Ein Laptop mit 1920 × 1080 und 150 % hat nur 720, die Titelzeile lag über dem oberen Rand. Andere Programme merken sich außerdem Plätze aus der Zeit ohne Leiste.

**Entscheidung:**
- Die Einstellungen werden beim Öffnen so klein wie nötig und stehen zwischen Leiste und Dock.
- `TopClearance` holt Fenster einmal herunter, wenn sie erscheinen, nach vorn kommen, losgelassen werden oder die Leiste neu dazukommt. Zu hohe Fenster mit veränderbarer Größe werden dabei auf den freien Platz gekürzt.
- Unberührt bleiben Vollbild, maximierte und minimierte Fenster, Fenster ohne Titelzeile und solche, deren Titelzeile auf dem Bildschirm darüber zu sehen ist. Programme mit Administratorrechten lehnen das Verschieben ab.

**Alternative:** Fenster ständig verfolgen. Verworfen, weil NexShell dann mit Programmen um die Lage streiten könnte.

**Geprüft** mit `--desktop-menubar` und der Zeichentabelle bei laufendem NexShell. Der kleine Bildschirm wurde über einen kleineren Arbeitsbereich nachgestellt, nicht auf dem Laptop.
