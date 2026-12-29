# Einsaugeffekt und Dock-Aufbau

## Richtungswechsel · 29. Dezember 2026 · 0.36.11

Während des Flugs liegt das echte Fenster in beiden Richtungen minimiert vor. Bei einem Gegenklick fährt dasselbe Bild ab seiner aktuellen Position zurück. Nur während der Übergabe an Windows oder das Dock braucht es gegebenenfalls einen weiteren Flug. Die Zeiten für das Zeichnen des zurückkehrenden Fensters und die Überblendung bleiben erhalten.

Das erste Bild steht bereits vor dem Start der Uhr. Ab dem ersten Takt geht die Bewegung weiter. Die Zielverfolgung nutzt den Abstand zwischen zwei Takten. Bisher bekam sie nur die wenigen Mikrosekunden vom Ende der Schleife bis zum nächsten Anfang. Die horizontale Abtastung und die Deckkraft werden einmal je Teilbild berechnet. Streifenzahl, Filter und Doppelbuffer bleiben erhalten. Scheitert die Größenabfrage, werden auch die bereits registrierten DWM-Vorschauen freigegeben.

Bei Sprüngen oder einer falschen Endposition mit einer zweiten Anzeige die Umkehr separat zurücknehmen und mit dem [Ankunftsfilm](TESTING.md) vergleichen.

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

`SuctionModel` berechnet 32 bis 64 waagerechte Streifen, dichter an schrägen Kanten. `WindowSuction` lässt Windows das Fenster in diesen Streifen zeichnen (DWM-Vorschau) und verschiebt sie auf einem eigenen Thread. NexShell liest keine Pixel und lädt keinen Code in andere Programme. Die farbigen Punkte wandern als eigene Ebenen mit. Dauer 430 ms, abhängig von der eingestellten Bewegungsdauer.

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

**Grenze (Stand 0.32.0, durch die [Messung für 0.33.0](#messung-für-0330) überholt):** Jede Änderung eines Streifens kostet rund 0,03 ms, nacheinander. 240 Streifen passten auf dem Prüfrechner in jedes Bild, 400 nicht mehr. Die frühere Grenze von 110 galt vor dem festen Takt. NexShell misst die Zeit und passt die Zahl an. Zuschneiden über eine Fensterregion wirkt auf DWM-Vorschauen nicht. Am schmalen Hals bleiben dadurch in einzelnen Bildern Stufen von bis zu 4 Punkten am Rand. `--desktop-arrival` erwischt sie nicht in jedem Lauf und meldet sie dann als Fehler (gemessen am 26. Dezember 2026, unverändert seit 0.30.0).

Verworfen: Bildschirmaufnahme (Datenschutz), Code in fremden Programmen (Sicherheitsregel). Neu bewerten, wenn Windows eine öffentliche Verformung von Live-Bildern anbietet.

**Entscheidung, 27. Dezember 2026.** Auslöser war Bens „immer noch richtig pixelig und das buggt dann auch“, wenn das Fenster im Dock ankommt. Einzelbilder eines eigenen Testfensters zeigten diese Ursachen:

| Ursache | Lösung |
| --- | --- |
| Windows verkleinert Live-Bilder ohne Filter. Schrift und Linien flimmerten, schräge Seiten hatten harte Stufen. | Mehrere Bilder desselben Fensters liegen halbdurchsichtig übereinander und sind um Teile eines Bildpunkts versetzt. Das mittelt Schrift und Kanten. |
| Jeder Streifen war mindestens einen Bildpunkt hoch. 104 Streifen ergaben am Ziel ein bis zu 82 Punkte hohes Bild, das dann auf 24 Punkte sprang. | Am Ziel werden es weniger Streifen. Das Bild kommt genau in der Größe der Kachel an. |
| Der Trichter war bei breiten Fenstern zu flach. | Die Verjüngung ist begrenzt und verteilt sich auf mehr Bilder. |
| Windows nennt die Bildgröße ohne den unsichtbaren Fensterrand, zählt den Ausschnitt aber ab dessen Ecke. Das Bild stand 7 Punkte neben dem Fenster und zeigte den Rand mit. | `WindowGrip` rechnet den Rand ein. |
| Windows setzte ein Bild zusammen, während die Streifen noch wanderten. | Zwei Ebenen: Die nächste entsteht unsichtbar, dann tauschen beide. |
| Wartende Fenster verloren ihr Dock-Bild, bis sie an der Reihe waren. | Nur das Fenster in Bewegung gibt sein Dock-Bild ab. |
| Das Ziel kannte die Vergrößerung nicht, und eine Vorschau hob das Dock über das wandernde Bild. | Ziel und Dock-Bild nutzen dieselbe Rechnung. Das wandernde Bild bleibt vorn. |

Das Bild im Dock ist gefiltert, abgerundet und trägt unten rechts das Programmsymbol. Weil Windows Live-Bilder immer über den Inhalt eines Fensters legt, zeichnet `DockRestSheet` Rand und Symbol in ein eigenes, unsichtbares Fenster, das als weiteres Live-Bild darüberliegt.

| Eigenes Testfenster, 75 Hz, 96 DPI | 0.29.0 | Jetzt |
| --- | --- | --- |
| Größte Abweichung der Seite von einer glatten Linie, Minimieren | 3,2 Punkte | 1,1 bis 1,3 Punkte |
| Dasselbe beim Zurückholen | 6,3 Punkte | 1,1 bis 1,2 Punkte |
| Höhe des Bildes kurz vor der Ankunft (Kachel: 24) | bis 82 Punkte | 24 Punkte |
| Kachel eines wartenden Fensters fehlt | 975 bis 1248 ms | nie |
| Bilddauer Median und 95 % | 13,3 und 13,4 ms | 13,3 und 13,4 ms |

Verworfen: `Windows.UI.Composition`, weil es fremde Fenster nur über die gesperrte Aufnahme oder undokumentierte Aufrufe zeigt. Reines Verkleinern ohne Trichter, weil Ben das Einsaugen wünscht. Neu bewerten, wenn Windows eine öffentliche Verformung von Live-Bildern anbietet.

## Messung für 0.33.0

**Entscheidung, 27. Dezember 2026.** Auslöser war Bens „auch noch so ein bisschen laggy, dass also sich irgendwas verspringt“. Die früheren Zeiten kamen aus NexShell selbst und zeigten 13,3 ms je Bild. Ein Film des Bildschirms (Desktop Duplication, nur im Prüfwerkzeug) zeigte, dass Windows viele dieser Bilder nie ausgab.

| Ursache | Lösung |
| --- | --- |
| Windows zeichnet jeden Streifen einzeln. Bei 150 Streifen fiel etwa jedes zweite Bild aus, bei 110 jedes dritte. | Höchstens 64 Streifen. Die Verjüngung ist dafür flacher (`Bend` 190 statt 280). |
| Alle übereinanderliegenden Bilder teilen sich die Streifen. Drei Bilder mit je 21 Streifen verdoppelten die Schrift. | Je schräger die Seiten, desto weniger Bilder: im steilsten Moment eines, am Ziel bis zu zehn. |
| Die zweite Ebene entstand erst nach dem Minimieren. Das Bild stand solange still. | Beide Ebenen stehen vorher bereit. |
| Ein Programm verwirft seinen Inhalt beim Minimieren. Kam das vor dem nächsten Bild, flog eine schwarze Fläche ins Dock und blieb dort. | Der Befehl geht 4 ms vor dem nächsten Bild hinaus. |
| Beim Zurückholen verschwand das wandernde Bild hart, während das Programm noch zeichnete. | Es blendet in 90 ms aus. |

| Edge, 75 Hz, 96 DPI | 0.32.0 | 0.33.0 |
| --- | --- | --- |
| Abstand der Bilder im Mittel | 21,6 bis 26,1 ms | 13,0 bis 14,0 ms |
| Schwarzes Bild beim Minimieren | 3 von 9 | 0 von 9 |

Bei schnellem Minimieren direkt nach dem Zurückholen blieb das Bild in allen 27 Läufen mit 2, 4 und 7 ms Vorlauf erhalten.

**Abwägung:** Die Seiten weichen in der Bewegung um bis zu 3,2 statt 1,6 Punkte von einer glatten Linie ab. `--desktop-arrival` lässt deshalb 3,6 zu. Ein gleichmäßiger Lauf wiegt hier mehr als feinere Stufen, die niemand sieht, weil Windows jedes zweite Bild auslässt.

**Gelöst am 27. Dezember 2026 für 0.33.12**, nach Bens Hinweis „Dann verschwindet das Fenster … nochmal“. Direkt nach dem Zurückholen war ein Programm leer, weil Windows schon das neue, noch nicht gezeichnete Fenster zeigt: Explorer 28 bis 48 ms, Firefox bis 63 ms. Das wandernde Bild ist live und zeigte dasselbe. Jetzt steht für 110 ms das letzte Bild darüber und blendet in 90 ms aus. Grenzen und Freigabe stehen unter [Sicherheit](SECURITY.md).

- Gefilmt mit Explorer, Firefox, Chrome, Edge, Editor und Rechner, normal und teils maximiert, Explorer auch auf dem zweiten Bildschirm: kein leeres Bild.
- Maximierte Fenster ragen 8 Pixel über ihre Arbeitsfläche hinaus. Windows lässt diesen Teil im Bild weg, zählt ihn aber mit. Das Bild saß dadurch 8 Pixel zu tief. `WindowGrip` rechnet jetzt mit der Arbeitsfläche, und die Punkte werden oben beschnitten statt gestaucht.
- **Grenze:** Fenster mit Aufnahmeschutz und solche mit Administratorrechten kommen ohne diese Bewegung zurück.

## Prüfung

`--desktop-arrival [Bildordner]` filmt seit dem 27. Dezember 2026 eigene Testfenster beim Minimieren und Zurückholen, auch mit dem Zeiger auf dem Dock und mit mehreren Fenstern nacheinander. Es scheitert, wenn eine Seite mehr als 3,6 Punkte (bis 0.32.0: 1,6) von einer glatten Linie abweicht oder ein angekommenes Bild springt, doppelt erscheint oder fehlt.

**26. Dezember 2026, Windows-Build 26300, 96 DPI, zwei Bildschirme:** `--desktop-suction [Bildordner]` minimiert ein Fenster eines anderen Prozesses fünfmal und holt es zurück. Geprüft werden Bild in der Kachel, alter Platz, freier Weg, Knöpfe und das Ende mitten in der Bewegung. Seit 0.28.0 Bilddauer im Median 13,3 ms und 95 % unter 14 ms bei 75 Hz, davor 95 % unter 22 ms. Die längste Pause des Docks lag bei 28 bis 86 ms.

**Offen:** gemischte und höhere DPI, Spiele, Discord, längere Nutzung im installierten Build.
