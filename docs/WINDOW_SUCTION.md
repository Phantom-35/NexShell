# Einsaugeffekt und Dock-Aufbau

**Umgesetzt am 26. Dezember 2026 für 0.21.0, von Ben freigegeben mit „Ja, dann macht das genauso“.** Fenster fließen beim Minimieren in das Dock und beim Klick wieder heraus. Das Dock ist flacher und kürzer.

## Dock

**Entscheidung, 26. Dezember 2026, für 0.25.0.** Alle Programmsymbole stehen auf derselben abgerundeten Kachel. Grund: Bens Vorgabe „genau wie bei Apple“, seit macOS 26 bekommt dort jedes Symbol diese Form. Alternative: gemischte Formen wie bisher, erreichbar über **Symbole auf einheitlichen Kacheln**. Neu bewerten, wenn Ben Programme schlechter wiedererkennt. `AppTile.cs` erkennt volle Symbole an ihrer Deckung und zeichnet alles lokal.

Alle Maße im Dock sind ganze Bildpunkte. Bei 105 % rundete das Layout eine Kachel von 44 auf 43,8 und schnitt ihr Bild am Platzrand ab, sobald die Vergrößerung es verschob. Die Prüfung `warm` fährt deshalb bei 100, 105 und 130 % über beide Enden.

| Teil | Aufbau |
| --- | --- |
| Raster | Symbol 40, Kachel Symbol + 4, Abstand 4. Vorher füllten die Symbole nur 57 % ihres Platzes. |
| Höhe | Symbol + 18, also rund 60 statt 73 |
| Laufende Programme | Kleiner Punkt unter dem Symbol, beim aktiven deutlicher. Fensterzahl steht im Namen für Bedienhilfen und in der Vorschau. |
| Vergrößerung | Nachbarn weichen aus, die Leiste wächst auf beiden Seiten gleich weit. Mehr unter [Vergrößerung](#vergrößerung). Ein startendes Programm bleibt groß, solange der Zeiger im Dock liegt. Alle 70 ms prüft NexShell die echte Zeigerposition, weil Windows das Verlassen nicht immer meldet. |
| Hinter der Linie | Bis zu fünf minimierte Fenster als kleine Bilder, dann der Papierkorb |
| Status und Uhr | Eigene Glaskapsel neben der Leiste |

Einstellungsschema 15 übernimmt die neuen Maße nur dort, wo noch der alte Standard stand. Symbolgröße bis 64.

Der Papierkorb öffnet den Windows-Papierkorb. „Papierkorb leeren …“ zeigt immer die Rückfrage von Windows. Start-Symbol und Papierkorb sind eigene Vektorzeichnungen in `DockArt.cs`.

## Vergrößerung

**Entscheidung, 26. Dezember 2026, für 0.29.0**, nach Bens Hinweis, dass beide Enden beim Überfahren wackeln. Ursache: Jede Kachel lief dem Zeiger einzeln hinterher. Der Zuwachs lag dadurch mal links, mal rechts vom Zeiger und schob beide Enden.

`DockMagnification` dehnt die Reihe jetzt als Ganzes um den Zeiger. Beide Enden stehen immer gleich weit außen. Nur das Öffnen und Schließen der Vergrößerung ist weich verzögert, die Größe folgt dem Zeiger direkt. Nahe einem Ende verteilt sich der fehlende Zuwachs als etwas Luft zwischen allen Kacheln. Der Punkt unter dem Zeiger steht still, außer auf den letzten Kacheln, dort bleibt er auf derselben Kachel. Die gewachsenen Enden gehören zum Klickbereich der ersten und letzten Kachel.

Verworfen: nur die Rundung auf ganze Bildpunkte dämpfen, das verdeckt die Ursache. Enden, die zum Zeiger hin schrumpfen, weil sie sich sichtbar bewegen.

`--desktop-dock-hover` fährt mit dem echten Zeiger langsam und schnell über das Dock und liest beide Enden in jedem Bild. Windows-Build 26300, 96 DPI: vorher bis zu 45 Punkte Bewegung, danach 0.

## Einsaugen

`SuctionModel` berechnet 104 waagerechte Streifen, dichter an schrägen Kanten. `WindowSuction` lässt Windows das Fenster in diesen Streifen zeichnen (DWM-Vorschau) und verschiebt sie auf einem eigenen Thread. NexShell liest keine Pixel und lädt keinen Code in andere Programme. Die farbigen Punkte wandern als eigene Ebenen mit. Dauer 430 ms, abhängig von der eingestellten Bewegungsdauer.

| Fall | Verhalten |
| --- | --- |
| Gelber Punkt, Minimieren und Zurückholen über das Dock | Einsaugeffekt |
| Windows-Knopf, Win + D, Programm minimiert sich selbst | Animation von Windows, danach Kachel im Dock |
| Administratorrechte, geschützter Inhalt, hängendes Programm, Animationen aus | Normales Minimieren |
| Schließen | Kein Effekt |

Für die Dauer der Bewegung schaltet NexShell die Windows-Animation dieses einen Fensters über `DWMWA_TRANSITIONS_FORCEDISABLED` ab und danach wieder ein.

**Entscheidung, 26. Dezember 2026, für 0.28.0.** Auslöser war Bens „noch ein bisschen so ruckelig“. Einzelbilder zeigten drei Ursachen:

| Ursache | Lösung |
| --- | --- |
| `DwmFlush` kehrt zu unregelmäßigen Zeiten zurück. Bilder dauerten 12 bis 28 ms, und eine Änderung verteilte sich auf zwei Bilder: Die Titelleiste riss ab. | Takt über das dokumentierte `DCompositionWaitForCompositorClock`, Zeichnen direkt danach. `DwmFlush` bleibt der Ersatz, falls Windows den Takt nicht liefert. |
| Die Ebene verschwand, bevor das Dock sein Bild zeigte: rund 60 ms Lücke. | Das wandernde Bild bleibt stehen, bis das Dock seine Kachel gemeldet hat, höchstens 180 ms. |
| Das Dock wurde schlagartig breiter. | Neue Kacheln öffnen ihren Platz in 240 ms, entfernte schließen ihn ebenso. Das Fenster folgt seinem Ziel. |

**Grenze:** Etwa 110 Streifen setzt Windows auf dem Prüfrechner in jedem Bild zusammen, bei 180 fielen Bilder aus. Neu bewerten auf langsameren Grafikchips. Zuschneiden über eine Fensterregion wirkt auf DWM-Vorschauen nicht.

Verworfen: Bildschirmaufnahme (Datenschutz), Code in fremden Programmen (Sicherheitsregel). Neu bewerten, wenn Windows eine öffentliche Verformung von Live-Bildern anbietet.

## Prüfung

**26. Dezember 2026, Windows-Build 26300, 96 DPI, zwei Bildschirme:** `--desktop-suction [Bildordner]` minimiert ein Fenster eines anderen Prozesses fünfmal und holt es zurück. Geprüft werden Bild in der Kachel, alter Platz, freier Weg, Knöpfe und das Ende mitten in der Bewegung. Seit 0.28.0 Bilddauer im Median 13,3 ms und 95 % unter 14 ms bei 75 Hz, davor 95 % unter 22 ms. Die längste Pause des Docks lag bei 28 bis 86 ms.

**Offen:** gemischte und höhere DPI, Spiele, Discord, längere Nutzung im installierten Build.
