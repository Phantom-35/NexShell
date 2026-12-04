# Glass-Rendering unter Windows

0.12.0 belegt praktischen Live-Blur im Produkt und GPU-Displacement auf einer selbst erzeugten Textur im Test. Der HostBackdrop steht dem WPF-Shader nicht als frei abtastbare Textur zur Verfügung. [Aktueller Technikvergleich](PRODUCT_ACCEPTANCE_0.12.0.md)

0.11.0 vereinheitlicht die visuelle Komposition über sechs praktisch geprüfte Dock- und Island-Ansichten. Windows komponiert den Live-Hintergrund per Alpha, zusätzlich sind analytische Kantenlichter aktiv. Ein verifizierter, geclippter Live-Acrylic-Host bleibt offen. Frühere Wallpaper-Prototypen sind historische Entscheidungen. [Aktueller Stand](PRODUCT_ACCEPTANCE_0.11.0.md#adaptives-glas)

0.10.8 dokumentiert die neu abgestimmte Lichtbrechung, den Vergleich am neutralen Raster und den isolierten DWM-Gegenversuch. Der Renderer kompensiert Deckkraft und Tönung abhängig von der Helligkeit des Wallpaper-Samples. [Technischer Vergleich und Anzeigegrenzen](LIQUID_GLASS_RENDERER.md)

0.10.4 ergänzt eine separat gezeichnete, statische Settings-Komposition. Die Zeichenebene benötigt weder Zugriff auf Bildschirmbilder noch ein zusätzliches Fenster. Grenzen für Glassampling in Island und Dock gelten unverändert. [Entscheidung](DESIGN_OVERHAUL.md)

**2026-12-01 · Technischer Stand der lokalen Vorschau 0.5.1.**

## Untersuchte Wege

| Option | Ergebnis und Neubewertung |
| --- | --- |
| DWM-System-Backdrop | Ein reversibler Versuch mit `DWMWA_SYSTEMBACKDROP_TYPE` und `DWMSBT_TRANSIENTWINDOW` am echten passiven HWND meldete HRESULT 0. Der Bildschirmvergleich zeigte aber einen deckenden rechteckigen Fensterausschnitt um die Island. Der Pfad bleibt aus dem Produktcode. Neu bewerten, wenn eine separat geclippte Materialoberfläche mit gleicher Hit-Test-Geometrie verifiziert ist. |
| Windows Composition HostBackdrop | Dokumentierte Quelle hinter dem Fenster, die App bekommt keine Pixel zum freien Auslesen. Die Quelle hat eigene Hit-Test- und Windows-Transparenzeigenschaften. Ein zweites compositorbasiertes HWND würde eine gesonderte Prüfung für transparente Ränder, Fokus, DPI, Z-Reihenfolge und Nachrichten erfordern. |
| WPF ShaderEffect, Direct2D und DirectComposition | GPU-Effekte können bereitgestellte Texturen deformieren. Die vorhandene transparente WPF-Oberfläche stellt keinen lesbaren Live-Desktop-Backdrop als Shader-Eingang bereit. Ein weiterer GPU-Pfad lohnt sich bei nachgewiesenem Zugriff und Messvorteil. |
| Desktop-Capture | Ein frei lesbarer Echtzeit-Eingang hätte Datenschutz-, Benutzerfreigabe- und Sitzungsfolgen. Der Vorschaupfad verwendet ausschließlich ein lokales Hintergrundbild und unveränderte WPF-Komposition. |

[DWM-Fensterattribute](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute) · [Microsoft HostBackdrop](https://learn.microsoft.com/en-us/uwp/api/windows.ui.composition.compositor.createhostbackdropbrush) · [Microsoft DirectComposition-Effekte](https://learn.microsoft.com/en-us/windows/win32/directcomp/effects)

## Implementierung

- Der dokumentierte Windows-Aufruf `SPI_GETDESKWALLPAPER` liefert den Dateipfad. Der Renderer dekodiert ein begrenztes lokales Bild einmal für beide Oberflächen. Er verweigert Netzwerkpfade und Reparse Points und verwendet bei fehlendem Bild eine eigene Lichtkante auf der Grundfarbe.
- Die Oberfläche berechnet die vorzeichenbehaftete Distanz zur abgerundeten Box und deren Normalen. Sie tastet den Hintergrund nahe den Rändern versetzt ab. Der Abstand zur Kante bestimmt Ablenkung, Deckkraft und Tönung. Bilineare Abtastung mit zusätzlichen Nachbarproben glättet den Eingang. Eine kleine kanalabhängige Verschiebung und eine beleuchtete Bevel-Kante geben der Oberfläche Tiefe. Ein separater, positionsabhängiger Reflex reagiert auf die Maus.
- Eine asynchrone CPU-Abtastung erzeugt pro Geometrie bis zu 360 × 360 Pixel. Der eingefrorene WPF-Bitmap-Pinsel wird vom vorhandenen Renderer zusammen mit der Fläche skaliert. Bei neuer Geometrie oder Materialwechsel wird ein alter Job abgebrochen. Es gibt keinen durchgängigen Material-Renderloop. Windows-Kontrastdesigns verwenden deckende Systemfarben. **Einfarbig** bleibt als manuelle reduzierte Variante verfügbar.
- Das Desktopbild wird über den Zielarbeitsbereich zentriert und auf dessen Fläche eingepasst. Exaktes Mapping aller Windows-Bildmodi, Hintergründe pro Monitor, Slideshow, HDR, Videoinhalte und fremde Fenster sind eigenständige offene Fälle. Bei anderen Fenstern wirkt weiterhin die native Alpha-Komposition.

**Einordnung.** Die Vorschau liefert räumlich variierende Abtastung und eine animierbare optische Kante. Das Ergebnis ist ein eigener Windows/WPF-Materialpfad mit begrenzter Hintergrundquelle. Es nutzt keine Apple-Ressourcen, keine fremden Fensterpuffer und keine Bildschirmaufzeichnung im Produkt. [Visueller Bericht](VISUAL_REDESIGN.md)

## Beta · Windows-Wallpaper

Der reguläre Start kennt keinen Demo-Hintergrund. Die bestehende Glashülle berechnet optische Kanten aus einer lesend erhaltenen Windows-Wallpaper-Quelle pro Monitor. Windows liefert den Layoutmodus. Fremde Fenster bleiben durch die vorhandene Transparenz sichtbar. Dynamische Brechung und Erfassung fremder Fensterinhalte sind außerhalb dieses Pfads. [Beta-Audit](BETA_AUDIT.md)

## Phase 6 · Widgets in derselben Glashülle

Die Widget-Ansichten verwenden den vorhandenen Island-Host, das vorhandene Material und seine Bewegungsoption. Wechsel und Größenänderungen erzeugen dieselben Glas-Abtastungen wie andere Änderungen der Hülle. Wetterzeilen, Weltzeit und Countdown aktualisieren Text und Daten innerhalb des Layouts. Der sekündliche Countdown animiert die Glasschicht nicht. Rechnerlast und Grenzen der Phase-6-Desktop-Stichprobe stehen im Teststand. [Tests und Messungen](TESTING.md#phase-6--integrated-widgets) · [Widget-Architektur](WIDGETS.md)
