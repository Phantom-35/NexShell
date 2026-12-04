# Performance-Audit

## 0.12.0 · Live-Backdrop-Stichprobe

Windows 11 Home Build 26300, RTX 4060. Der eigenständige Desktop-Testprozess öffnete zuerst Dock, Launcher, Control Center, Detail und Island. Im warmen erweiterten Island-Zustand lagen Working Set und Private Bytes bei 191,9 und 121,0 MiB. Nach zwölf animierten Wechseln kompakt/erweitert und 0,7 Sekunden Ruhe lagen sie bei 201,5 und 168,1 MiB. Der verwaltete belegte Speicher stieg von 7,8 auf 19,2 MiB. GDI 32 und USER 59 blieben konstant. Erfassung mit Prozesszählern und `GC.GetTotalMemory(false)`, ohne Trimmen oder erzwungene GC. Das ist eine kurze Stichprobe des Testprozesses mit WPF und nativen Komponenten. Ursache und längerfristiges Plateau des Private-Bytes-Anstiegs sind offen. Eine vergleichbare Messreihe für DWM-/GPU-Kosten, Framezeiten und kompletten Produktprozess folgt. [Testaufbau](PRODUCT_ACCEPTANCE_0.12.0.md)

0.11.0 entfernt Wallpaper-Decoding, Abtastung und Oberflächentextur-Caches aus dem normalen Betrieb. Hintergründe verwenden lokale WPF-Pinsel und zeitlich begrenzte Animationen. Das belegt den entfallenen Arbeitspfad. GPU-, DWM- und Langzeit-Messungen bleiben offen. [Materialtest](PRODUCT_ACCEPTANCE_0.11.0.md#adaptives-glas)

0.10.9 erzeugt im Island-Glaspfad keine Wallpaper-Bitmaps mehr. Materialstopps animieren nur während eines Zustandswechsels. Vorschauen halten höchstens fünf DWM-Beziehungen und nutzen einen Zeigertimer nur während der Hover-Sequenz. Der native Test prüfte Aktualisierung und Freigabe. Ein isolierter CPU-/GPU-/DWM-Langzeitvergleich bleibt offen. [Audit](VISUAL_QUALITY_AUDIT_0.10.9.md)

0.10.8 begrenzt die optische Arbeit weiterhin auf die bestehende Geometrie und die begrenzte Texturgröße. Ein kurzes CPU-Sampling-Mikrobenchmark zeigte bei gleicher Rastergeometrie rund 4,5 ms statt 6,4 ms Median. Die Messung erfasst weder DWM noch GPU-Durchsatz. Ein neuer Langzeitvergleich bleibt offen. [Mikrobenchmark und Prototypen](LIQUID_GLASS_RENDERER.md)

0.10.7 virtualisiert App-Zeilen und Buchstabenmarken in derselben Liste. Animiertes Mausrad-Scrollen hängt nur während der kurzen Bewegung am Renderereignis. Bilddekodierung für Medien ist auf eine gleichzeitige Arbeitseinheit und 360 Pixel Kantenlänge begrenzt. Der Übergang hält höchstens zwei dekodierte Cover im Bildhintergrund. Die Desktop-Stichprobe prüfte funktionale Übergänge. Eine vergleichbare CPU-, GPU- und Frametime-Messreihe steht aus. [Launcher](INTELLIGENT_LAUNCHER.md) · [Prüfprotokoll](TESTING.md)

Die Settings-Zeichnung in 0.10.4 besteht aus statischen Geometrien und Verläufen. Seitenwechsel nutzen eine begrenzte WPF-Animation. Die bestehenden Overlay-Caches ändern sich dadurch nicht. Der Testbericht trennt Startstichproben von längeren Messreihen. [Design Overhaul](DESIGN_OVERHAUL.md) · [Tests](TESTING.md)

Stand 2. Dezember 2026. Die früheren **150 MiB Working Set** bleiben ein historischer Richtwert. Stabile Nutzung und Qualität der Glas-, Hover- und Dock-Animationen sind die Kriterien der Beta. Die App erzwingt weder Working-Set-Trims noch Collections.

Begrenzt sind vier dekodierte Wallpaper-Quellen pro Revision und drei bereits gerenderte Texturen je Hülle. Umschalten zwischen vorhandenen Größen verwendet dieselbe gerenderte Qualität. Ein Cache verwirft Einträge beim Wechsel von Material oder Wallpaper. Neue Renderanfragen brechen veraltete Jobs ab. Der Quellpfad wird nur nach Dokumentationssignalen oder geänderter Anzeigegeometrie invalidiert. OBS, Chat, Phone, Kamera und Gaming behalten ihre bisherigen Laufzeitgrenzen.

Die Vergleichsserie verwendet selbstenthaltende x64-Builds desselben Systems, den echten Windows-Desktop, dieselben isolierten Profile, wiederholte Modulwechsel und Ruhephasen. Working Set bezeichnet residente Prozessseiten. Private Bytes sind eine separate Messgröße. Ein erhöhter Working Set nach Interaktion ist allein kein Leck. Gepufferte und reservierte Seiten können im Prozess bleiben. Native Allokationen und DWM-Kosten brauchen getrennte Messwerkzeuge. [Messwerte](TESTING.md) · [Glas-Rendering](RENDERING_RESEARCH.md)
