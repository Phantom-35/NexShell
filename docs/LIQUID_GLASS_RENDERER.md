# Liquid Glass und iPhone Black

## Fenster unter Glas verschieben · 30. Dezember 2026 · lokal nach 0.36.12

Bei aktivem Mitlesen gibt der vorhandene Fensterbeobachter des Docks Positionsmeldungen zum Vordergrundfenster an `LiquidLens` weiter. Beim nächsten WPF-Bild liest die App die letzte Position eines bereits bekannten Fensters und aktualisiert nur betroffene Glasflächen. Die bisherige und die neue Lage zählen, damit das Glas auch nach dem Wegziehen stimmt. Die vorbereitete Island und der Rand der Linse sind einbezogen. Beim letzten Abmelden entfällt auch der ausstehende Zeichenauftrag.

Die regulären Prüfungen bleiben für neue Fenster, Reihenfolge, fehlenden Beobachter und verlorene Meldungen erhalten. Eine schnellere ständige Abfrage würde auch in Ruhe laufen. Wenn die Arbeit während schneller Bewegungen zu teuer wird, zunächst die Weiterleitung in `DockWorkspace.OnGeometryChanged` deaktivieren und [nachmessen](PERFORMANCE_AUDIT.md).

## Schnellsteuerung · 29. Dezember 2026 · lokal nach 0.36.12

Die klare Schnellsteuerung an Dock und Menüleiste hat beim Seitenwechsel keine deckende Zwischenfläche. Beim Wachsen wartete ihr Glas vier Zeichentakte auf WPF. Dadurch konnte der Titel bereits über dem scharfen Hintergrund stehen. Ein Takt ließ das Glas im Film vorauseilen. Zwei Takte für die separaten Glasflächen und ein sinusförmiger Verlauf bei gleicher Dauer begrenzen die Abweichung im [Versuch](PERFORMANCE_AUDIT.md). Die Regeln für die Island bleiben erhalten. Bei anderer Bildfrequenz und Skalierung beide Richtungen erneut filmen. Die Übergänge sind weiterhin von zwei getrennten Renderern abhängig.

## Laufende Layoutarbeit · 29. Dezember 2026 · lokal nach 0.36.11

WPF meldet Layoutänderungen auch an ausgeblendete Elemente. Unsichtbares Glas plant dafür keinen Zeichenauftrag mehr ein. Die Sichtbarkeitsmeldung entfernt die Fläche sofort und plant beim Einblenden eine neue Messung. Unveränderte einzelne Rechtecke verwenden das vorhandene Array. Die Trefferprüfung auf ein davorliegendes Fenster benötigt keine zweite Wallpaperauswahl.

Wenn mehrere Flächen dasselbe Fenster sehen, lesen sie seine Position pro 40-ms-Takt nur einmal. Bereits als Programme erkannte Fenster brauchen keine erneute Suche nach dem Desktop. Der nächste Takt liest wieder frisch. Bei falscher Zuordnung nach Verschiebungen zuerst die Positionswiederverwendung aussetzen. Aufnahmegrenzen, Intervall, Weichzeichnung und Brechung bleiben erhalten.

## Island vor dem Öffnen · 29. Dezember 2026 · lokal nach 0.36.9

Ben möchte das Glas vom ersten Bild an ohne Qualitätsverlust. Beim ersten Anlegen des Fensters stand die Größe der Hülle erst nach dem Zeichnen zur Verfügung. Damit konnte zunächst nur der kompakte Ausschnitt angefragt werden. Jetzt steht das Rechteck vor dem Zeichnen fest. Die geschlossene Island bereitet die Live-Fläche, die Brechung und das weichgezeichnete Farbraster für den Platz der offenen Island vor. Die kleine Form selbst behält ihr Milchglas.

Das Raster gehört zur jeweiligen Szene. Ändert sich die Messung, verliert die bisherige Unschärfe ihre Gültigkeit. Auch bei fast gleicher Helligkeit wird eine neue Farbe im kompakten Zustand vorbereitet. Die endgültige Tönung verwendet die tatsächliche Zielgröße. Die drei Durchgänge der Weichzeichnung, Messauflösung und 14 Ringe bleiben erhalten. Die Helligkeitsgrenzen der Bilddatei kommen nun wie die der Live-Fläche aus einem Histogramm.

Ein dauerndes zweites Aufnahmefenster wäre unnötig. Der bestehende Schalter, Aufnahmeschutz, Energiesparmodus und die Rückfälle bleiben wirksam. Vor der ersten gültigen Messung oder bei einem Gerätewechsel kann die Vorbereitung noch fehlen. Bei hoher Last durch bewegte Hintergründe die Kosten der Vorbereitung getrennt messen.

## 0.36.9 · 29. Dezember 2026 · lokal

`LiveScene.Want` prüft zuerst die Fläche samt Bewegungsreserve. Nur wenn das scheitert, prüft es die sichtbare Fläche allein. Die Aufnahmegrenzen gelten für beide Versuche. Eine Flächenänderung löst auch bei gleichbleibender Fensterliste einen neuen Bildaufbau aus. Nach einem Gerätefehler darf der Aufrufer kein inzwischen freigegebenes Bild mehr verwenden. Die alte Textur wird vor einer Neuzuweisung aus dem Zustand entfernt.

Eine reine Helligkeitsänderung aktualisiert die Tönung und lässt die Geometrie der 15 Schichten in Ruhe. Bei mehreren fälligen Größen pro Bild zählt die letzte. Verkleinert sich die Island sofort, verfallen ausstehende Vergrößerungen. Eine längere Warteschlange würde alte Größen nachträglich anzeigen. Bei einem sichtbaren Versatz erneut mit dem [Filmtest](TESTING.md) untersuchen.

## Linse seit 0.34.0

**28. Dezember 2026 · von Ben verlangt („das ist einfach nur grau“, „richtiges Liquid Glass“).** Das Glas bricht das Hintergrundbild geometrisch, statt es nur weichzuzeichnen.

- **Quelle.** `LiquidLens` liest über `IDesktopWallpaper` die Bilddatei, ihre Anordnung und die Hintergrundfarbe jedes Bildschirms und legt das Bild auf die Grafikkarte. Der Bildschirm wird nicht aufgenommen. Alle zwei Sekunden wird geprüft, ob sich Bild oder Anordnung geändert haben.
- **Brechung.** 14 ineinanderliegende gerundete Ringe zeigen das Bild zum Rand hin immer weiter aus der Mitte versetzt. Die Biegung folgt einem Viertelkreis (`LensModel.Bend`). Große Flächen streuen zur Mitte hin stärker, die Menüleiste bleibt ruhig.
- **Lesbarkeit.** `LensModel.Range` dunkelt nur so weit ab, wie es die hellste Stelle hinter der Fläche verlangt: im dunklen Modus höchstens 44 % Helligkeit, im hellen mindestens 69 %. Das prüft ein Kerntest.
- **Über Programmen.** Dort liegt die Linse mit 74 % und mehr Weichzeichnung über dem bisherigen Live-Hintergrund. Sie zeigt also weiter die Farben des Hintergrundbilds, nicht eine Brechung des Programms.
- **Bewegte Hintergründe** anderer Programme sind nicht die Datei, die Windows nennt. Auf diesem Bildschirm bleibt das bisherige Live-Glas. Dasselbe gilt, wenn die Grafikkarte ablehnt.
- **Ausnahmen seit 0.35.1.** Die geschlossene Island und Beschriftungen behalten das Milchglas (Ben: „richtig komisch“, soll aussehen „wie gestern“). Sie sind zu klein für eine Linse und liegen oft über anderem Glas.
- **Ohne Ladezeit seit 0.35.1.** Jeder Ring wird einmal je Programmlauf gebaut. Die Helligkeit für den Text regelt eine einfarbige Schicht darüber, vorher entstanden beim Aufklappen in jedem Bild 15 Effekte neu. Die Abdeckung der bewegten Island öffnet sich schon während der Bewegung. Gefilmt am Desktop: Glas sichtbar nach rund 0,15 statt 0,6 Sekunden.
- **Seitenwechsel seit 0.35.2.** Mit klarem Glas gibt es dabei keine Abdeckung mehr (Ben: „Warum hier grau soll nicht“). Mit Milchglas bleibt sie, weil dessen Nachlauf sonst auffällt. Die Namen im Dock waren bisher absichtlich deckend und liegen jetzt auf Milchglas, das ihnen beim Wechsel höchstens rund zwei Bilder nachläuft.
- **Suchfeld seit 0.35.3.** Es ist so niedrig wie das Dock und bekam deshalb kaum Weichzeichnung, helle Stellen wurden mattgrau. Es hat jetzt eine eigene Dichte `Search`: mindestens 20 Einheiten Weichzeichnung und eine Schicht in der mittleren Farbe der Umgebung statt neutralem Grau (`LensModel.Shade`). Verglichen vorher und nachher auf 18 Hintergründen, hell und dunkel: Bens Bild, Weiß, Schwarz, Streifen, Neon, Text, harte Kante, Verlauf und neun Windows-Bilder. Dazu am Desktop auf beiden Bildschirmen, mit Treffern und über hellem und dunklem Fenster. Mit eingeschaltetem Mitlesen kommt die Farbe seit 0.36.0 aus den gelesenen Zeilen.
- **Zurück.** „Klares Liquid Glass statt Milchglas“ in den Einstellungen unter Design stellt den Look bis 0.33.12 her.

Verworfen: Brechung des Live-Hintergrunds (Windows lehnt das Verschieben ab: „Backdrop brushes cannot be transformed“). Neu bewerten, wenn Windows den Hintergrundpinsel verschiebbar macht. [Apple zu Lensing](https://developer.apple.com/videos/play/wwdc2025/219/) · [CompositionBackdropBrush](https://learn.microsoft.com/uwp/api/windows.ui.composition.compositionbackdropbrush)

## Mitlesen seit 0.35.0

**28. Dezember 2026 · von Ben freigegeben („Ja mach das auf jeden Fall“, „als Schalter“, „Halte die Leistungsverbrauch gering“).** Seit 0.36.0 standardmäßig an (Ben: „Jaja das soll immer ein sein“). Einstellungen bis Version 17 werden einmal umgestellt, wer danach ausschaltet, behält das. `LiveScene` ersetzt über Programmen und bewegten Hintergründen die Bilddatei durch das, was dort wirklich liegt.

- **Quelle.** `Windows.Graphics.Capture` je Fenster (`CreateForWindow`), nie der ganze Bildschirm. Dadurch sieht das Glas sich nicht selbst, und NexShell bleibt in Bens eigenen Bildschirmfotos sichtbar. Der Desktop samt Symbolen und Wallpaper Engine kommt aus dem Fenster `Progman`.
- **Sparsam.** Aufgenommen wird nur, was unter einer sichtbaren Glasfläche liegt, höchstens etwa 30-mal je Sekunde. Windows schickt nur bei Änderungen ein Bild. Kopiert wird auf der Grafikkarte, nur 72 dünne Zeilen in 24 Gruppen (bis 0.35.3 acht Zeilen, danach bis 0.36.6 insgesamt 24) gehen für die Lesbarkeit an den Prozessor. Nach 1,5 Sekunden ohne Bedarf endet die Aufnahme, im Energiesparmodus läuft keine.
- **Ausnahmen.** Verbietet ein Fenster Aufnahmen, liegen mehr als sechs Fenster übereinander oder scheitert die Aufnahme, gilt wieder die Linse mit der Bilddatei.
- **Messung** am 28. Dezember 2026, zwei Bildschirme, rechts Wallpaper Engine, Release-Build, in Prozent eines Kerns: Ruhe 3,4 % (ausgeschaltet 0,0 %), Menü über einer bewegten Seite 5,9 %. Grafikkarte: NexShell 0,1 bis 0,2 %, `dwm` 0,8 % in Ruhe und 5,7 % mit Menü über der bewegten Seite. Privater Speicher nach achtmal Öffnen und Schließen nicht gewachsen.
- **0.36.0.** Bis das erste Bild da ist, bleibt der Live-Hintergrund von Windows stehen, vorher blitzte das Hintergrundbild auf. Die Helligkeit wird an der Glasfläche selbst gemessen, und die hellste und dunkelste Zeile zählen mit: Eine weiße Titelleiste unter einer Menüzeile war sonst zu klein, um das Glas abzudunkeln. Preis: Der Rest eines solchen Menüs wird etwas dunkler. Bleibt eine Seite nach einer Änderung stehen, wird ihr letztes Bild jetzt auch gemessen. Geprüft hell und dunkel über weißem, dunklem und buntem Fenster mit Suche, Start, Control Center und Menü. Ruhe an diesem Tag 2,1 % eines Kerns.
- **0.36.1.** Beim Aufklappen der Island wartet das Glas unter dem deckenden Körper, bis die großen Schritte vorbei sind (`LeapingLag`), der Körper deckt dafür bis 40 statt 22 % der Bewegung. Verworfen: nur mehr Verzögerung (das Glas lief in zwei von sechs Läufen weiter voraus) und ein weiches Schließen (das Hintergrundbild blitzte auf). Glas blendet 35 ms nach dem Inhalt ein. Über Programmen ist das Dock mindestens 12 Einheiten weich. Die Menüleiste ragt eine Einheit über ihren unteren Rand, weil das Glas eine Zeile vor seiner Fläche endet. Geprüft mit Bildfolgen des Bildschirms über einem weißen Fenster.
- **Fehler (28. Dezember 2026, 0.36.2).** Nach einem Fehler wartet das Glas kurz und länger bei Wiederholung, eine ruhige Minute setzt das zurück. Ein Fenster, das sich nicht lesen lässt, zählt zwei Sekunden lang nur für das Glas darüber. Früher schalteten wenige Fehler es bis zum Neustart ab. Durchsichtige Vollbild-Fenster, die nicht maximiert sind, werden übergangen, weil ihr Bild fast schwarz wäre.
- **Island (28. Dezember 2026, 0.36.3).** Geschlossen berührt sie kein Fenster. Das Bild für ihren ganzen Platz wird trotzdem schon gehalten und dort gemessen, sonst stand beim Öffnen kurz das hellere Live-Glas ohne Abdunklung. Verworfen: das Ersatz-Glas nur abdunkeln, weil die passende Helligkeit ohne Bild unbekannt ist.
- **Island in Bewegung (28. Dezember 2026, 0.36.4).** Das Glas folgt dem Körper einige Bilder später, deshalb deckt ihn eine Fläche ab. Sie zeigt jetzt den groben, weichen Hintergrund mit Abdunklung und Tönung der offenen Island. Quelle sind die Farbpunkte des Hintergrundbilds oder die wenigen Messzeilen der Fenster, nur im Arbeitsspeicher. Verworfen: die einfarbige Fläche, weil das Glas danach sichtbar umsprang, und gar keine Fläche, weil das Glas neben dem Körper vorläuft.
- **Menüs (28. Dezember 2026, 0.36.6).** Ein neues Menü wartet vier Bilder auf sein Glas und blendet in 80 ms ein. Sofort gezeigt war es zuerst grau. Der Wechsel zwischen offenen Menüs bleibt sofort. Über Programmen ist der Glasrand mindestens 8 Einheiten weich.
- **Grenze.** Springt ein Inhalt schlagartig von dunkel auf hell, passt sich die Abdunklung erst nach bis zu einer halben Sekunde an.

Verworfen: Aufnahme des ganzen Bildschirms, weil NexShell sich dafür aus allen Bildschirmfotos ausblenden müsste. Neu bewerten, wenn Virenscanner darauf reagieren. [Windows.Graphics.Capture](https://learn.microsoft.com/windows/uwp/audio-video-camera/screen-capture)

## Frühere Stände

**25. Dezember 2026 · Branch `design/liquid-glass`.** Eine Farbmatrix im Windows-Compositor ersetzt die mindestens 61 % deckende Tönung. Sie verstärkt die Sättigung und begrenzt die Helligkeit des weichgezeichneten Hintergrunds. Verworfen: geometrische Brechung, weil Windows Transform-Effekte auf Hintergrundpinseln ablehnt, und Bildschirmaufnahme wegen der Datenschutzgrenze. Ohne Live-Blur gilt weiterhin die deckendere Tönung aus `AdaptiveGlass.Opacity`. [Material und Regeln](LIQUID_GLASS_DESIGN.md)

**Von 0.12.0 bis 0.33.12, weiterhin als Einstellung.** Windows zeichnet die unmittelbar hinter dem gerundeten Overlay sichtbare Komposition live weich. WPF legt Materialtönung, analytische Reflexe und Inhalte darüber. Die folgenden älteren Versuche dienen als Architekturhistorie. [Renderer, Grenzen und gemessene Ausgabepixel](PRODUCT_ACCEPTANCE_0.12.0.md)

0.11.0 nutzt für alle Overlay-Hüllen eine gemeinsame analytische Glaskonstruktion. Die großen Panels und ihre Unterflächen lassen den sichtbaren Hintergrund durch. Das frühere Wallpaper-Sampling ist aus dem Produkt entfernt. Die unten dokumentierte Abtastung ist eine historische Entscheidung. [Aktueller Materialpfad und Desktop-Prüfung](PRODUCT_ACCEPTANCE_0.11.0.md#adaptives-glas)

Für die Island ersetzt 0.10.9 die Wallpaper-Textur durch neutrale, getrennte WPF-Glasdichten. Das Dock behält den im Folgenden dokumentierten 0.10.8-Pfad. [Vergleich und Architektur](VISUAL_QUALITY_AUDIT_0.10.9.md#island-material)

Stand 4. Dezember 2026 · 0.10.8 Beta. Die frühere Abtastung mischte im dunklen Modus in der Mitte nur etwa zwölf Prozent der Wallpaper-Textur in eine nahezu deckende Grundfläche. Der neutrale Farbanteil ließ die Form wie einen grauen Filter erscheinen.

Die aktuelle Fassung verwendet eine Linsenbreite, die mit der Fläche wächst. Die Normale der vorzeichenbehafteten Rundrechteckdistanz verschiebt die Bildprobe und gibt die Richtung der Lichtkante vor. Helle Kantenreflexe und ein dunkler Gegenrand machen die geometrische Brechung sichtbar. Die Tönung bewahrt deutlich mehr Farbe aus der jeweiligen Wallpaper-Probe. Eine kontrastabhängige Belichtung und Deckkraft lassen die Mitte transparenter, während die Kante die versetzte Textur stärker trägt. Der Pointer bewegt einen separaten Rahmenreflex. Bei neuer Geometrie überblendet der Renderer die berechneten Texturen kurz. Reduzierte Bewegung verwendet den direkten Wechsel.

## Aktuelle technische und visuelle Nachweise

| Versuch | Ergebnis und Entscheidung |
| --- | --- |
| Gleiches neutral erzeugtes Raster mit schrägen Linien, hellen Farbflächen, Kreis und Schrift über 0.10.7 und 0.10.8 | Die fertige 0.10.8-Fassung zeigt deutlichere Linienbiegung und mehr Farben. Beide Proben nutzten 295 × 118 Materialpixel. Bei jeweils zwölf warmen Stichproben lag der Median in dieser Ausführung bei etwa 6,4 ms für 0.10.7 und 4,5 ms für 0.10.8. Das misst nur die CPU-Abtastung dieser Geometrie. |
| Eigener neutraler DWM-Test mit per-Pixel-WPF-Fenster und normalem HWND | DWM war aktiv. Beide HWNDs akzeptierten Acrylic und gaben denselben gesetzten Attributwert zurück. Der Wert bestätigt die Konfiguration. Er belegt keine als Textur nutzbare Brechung. Der ältere visuelle Versuch am echten Overlay dokumentiert einen deckenden rechteckigen Ausschnitt. |
| Windows Composition und DirectComposition | HostBackdrop ist ein Systempinsel für Inhalte hinter dem Fenster. DirectComposition kann erlaubte Visuals und bereitgestellte Texturen bearbeiten. Eine dokumentierte frei lesbare Pixelquelle für beliebige fremde Fenster im bestehenden Layered-HWND wurde für diese Anwendung nicht nachgewiesen. |
| Desktop Capture | Eine Bildschirmaufnahme würde eine andere Datenschutzgrenze überschreiten. Der Produktpfad verwendet weiterhin das lokal zugängliche Wallpaper und die gewöhnliche Windows-Transparenz. |

Die Hybridvariante bleibt zurückgestellt, bis ein isolierter Versuch eine sauber geclippte Live-Komposition ohne Capture, passende Fokus- und Hit-Test-Eigenschaften sowie stabile Kosten nachweist. Andere Fenster sind durch das Material sichtbar. Ihre Pixel werden von NexShell weder gelesen noch gebrochen. Apple setzt Lensing und Materialstärke gemeinsam mit animierter Geometrie ein. Die Umsetzung unter Windows ist eigenständig. [Apple WWDC · Meet Liquid Glass](https://developer.apple.com/videos/play/wwdc2025/219/) · [DWM-Attribute](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute) · [Microsoft HostBackdrop](https://learn.microsoft.com/en-us/uwp/api/windows.ui.composition.compositor.createhostbackdropbrush) · [DirectComposition-Effekte](https://learn.microsoft.com/en-us/windows/win32/directcomp/effects)

## Materialwahl und Albumcover

**Settings Center → Dynamic Island → Island-Material** schaltet die sichtbare Island sofort um. **iPhone Black** verwendet eine deckende schwarze Grundfläche und bewahrt Radius, Text und Bedienung. Die erweiterten Glasparameter bleiben gespeichert und wirken nach dem Wechsel zurück. Beide Modi lassen das tatsächliche Mediencover in der erweiterten Island erscheinen. Im schwarzen Modus blendet das Bild in Schwarz aus. Windows-Kontrastdesigns verwenden ihre Systemfarben.

Maximal drei vorberechnete Texturen je Hülle, bis zu vier lokale Wallpaper-Quellen und die begrenzte WIC-Dekodierung bleiben erhalten. Die Rendering-Aufträge lassen sich abbrechen. Rechte, Taskleiste und persönliches Wallpaper werden vom Materialpfad nicht geändert. [Rendergrenzen](RENDERING_RESEARCH.md) · [Tests](TESTING.md)

## Klicks

**26. Dezember 2026, für 0.29.0.** Das Glasfenster einer Oberfläche in Bewegung deckt das ganze Fenster seines Besitzers ab. Beim Dock sind das rund 1000 × 840 Punkte in der unteren Bildschirmmitte, weil dort auch Menüs Platz brauchen. Es antwortete auf `WM_NCHITTEST` mit `HTTRANSPARENT`. Das reicht Klicks nur an Fenster desselben Threads weiter, für andere Programme gingen sie verloren.

Klicks an andere Programme lässt Windows nur bei `WS_EX_LAYERED` zusammen mit `WS_EX_TRANSPARENT` durch. `PassiveWindow` setzt deshalb beide Stile, sobald das Glasfenster größer als sein Glas ist. Ein WPF-Fenster (`HwndSource`) taugt dafür nicht, WPF entfernt `WS_EX_LAYERED` wieder. Verworfen: das Fenster auf die Glasform verkleinern, weil es der Form dann viele Bilder nachläuft.

Menüs ohne Einblendung zeigen ihr Glas jetzt ein Bild früher. Sonst stand der Text beim Wechsel zwischen zwei Menüs manchmal 26 ms ohne Glas da.

`--desktop-dock-hover` fragt aus einem eigenen Prozess, wer an 1160 Punkten über dem Dock den Klick bekäme. Vorher war jeder Punkt blockiert, danach keiner. Sie verlangt auch, dass das Glas da ist, denn ohne Glasfenster käme jeder Klick durch. Aus dem Prozess von NexShell heraus sieht die Frage immer gut aus und taugt nicht als Nachweis.
