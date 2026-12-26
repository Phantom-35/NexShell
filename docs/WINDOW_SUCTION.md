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
| Vergrößerung | Nachbarn weichen aus, die Leiste wächst mit. Der Punkt unter dem Zeiger bleibt stehen, die Klickflächen ändern sich nicht. Ein startendes Programm bleibt groß, solange der Zeiger im Dock liegt. Alle 70 ms prüft NexShell die echte Zeigerposition, weil Windows das Verlassen nicht immer meldet. |
| Hinter der Linie | Bis zu fünf minimierte Fenster als kleine Bilder, dann der Papierkorb |
| Status und Uhr | Eigene Glaskapsel neben der Leiste |

Einstellungsschema 15 übernimmt die neuen Maße nur dort, wo noch der alte Standard stand. Symbolgröße bis 64.

Der Papierkorb öffnet den Windows-Papierkorb. „Papierkorb leeren …“ zeigt immer die Rückfrage von Windows. Start-Symbol und Papierkorb sind eigene Vektorzeichnungen in `DockArt.cs`.

## Einsaugen

`SuctionModel` berechnet 58 waagerechte Streifen, dichter an schrägen Kanten. `WindowSuction` lässt Windows das Fenster in diesen Streifen zeichnen (DWM-Vorschau) und verschiebt sie auf einem eigenen Thread. NexShell liest keine Pixel und lädt keinen Code in andere Programme. Die farbigen Punkte wandern als eigene Ebenen mit. Dauer 430 ms, abhängig von der eingestellten Bewegungsdauer.

| Fall | Verhalten |
| --- | --- |
| Gelber Punkt, Minimieren und Zurückholen über das Dock | Einsaugeffekt |
| Windows-Knopf, Win + D, Programm minimiert sich selbst | Animation von Windows, danach Kachel im Dock |
| Administratorrechte, geschützter Inhalt, hängendes Programm, Animationen aus | Normales Minimieren |
| Schließen | Kein Effekt |

Für die Dauer der Bewegung schaltet NexShell die Windows-Animation dieses einen Fensters über `DWMWA_TRANSITIONS_FORCEDISABLED` ab und danach wieder ein.

**Grenze:** In Standbildern sind an schrägen Kanten Stufen zu sehen. Mehr Streifen kosten Bildrate (160 Streifen: 26 ms je Bild). Zuschneiden über eine Fensterregion wirkt auf DWM-Vorschauen nicht.

Verworfen: Bildschirmaufnahme (Datenschutz), Code in fremden Programmen (Sicherheitsregel). Neu bewerten, wenn Windows eine öffentliche Verformung von Live-Bildern anbietet.

## Prüfung

**26. Dezember 2026, Windows-Build 26300, 96 DPI, zwei Bildschirme:** `--desktop-suction [Bildordner]` minimiert ein Fenster eines anderen Prozesses fünfmal und holt es zurück. Geprüft werden Bild in der Kachel, alter Platz, freier Weg, Knöpfe und das Ende mitten in der Bewegung. Bilddauer im Median 13 bis 14 ms, 95 % unter 22 ms. Die längste Pause des Docks lag bei 28 bis 86 ms.

**Offen:** gemischte und höhere DPI, Spiele, Discord, längere Nutzung im installierten Build.
