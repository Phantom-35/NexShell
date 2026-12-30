# Performance-Audit

## Erste Island-Öffnung und Menüs · 30. Dezember 2026 · lokal nach 0.36.13

Windows 11 x64, zwei Anzeigen mit 96 DPI, Hauptanzeige 74 Hz. Release-Prüfprogramm bei beendeter installierter App. Drei Starts mit je drei Öffnungen, lokaler Filmtest `artifacts/film14-1.log` bis `film14-3.log`. Alle neun Öffnungen hatten nur eine Zielhöhe von 104 Einheiten und das vorbereitete Glasbild beim ersten geprüften Größenwechsel.

| Erste Öffnung | Lauf 1 | Lauf 2 | Lauf 3 |
| --- | ---: | ---: | ---: |
| Erste sichtbare Zunahme um mehr als vier Pixel | 111 ms | 67 ms | 92 ms |
| Letzte Abweichung vom Endbild um mehr als vier Pixel | 299 ms | 279 ms | 253 ms |

Wiederholungen lagen bei 250 bis 257 ms bis zur letzten Abweichung. Vor der [Vorbereitung](ISLAND_REWORK.md) waren es in einem früheren Lauf 166 ms bis zur ersten Zunahme und 328 ms bis zur letzten Abweichung. Zwischen zwei Messpunkten liegen etwa 27 ms. Ein einzelner Vergleichslauf und der inzwischen zuverlässiger platzierte Testhintergrund erlauben keine allgemeine Prozentangabe. Verdeckte Bildstreifen wurden verworfen.

Die [Menüfilme](MENU_BAR.md) mit und ohne Mitlesen bestanden im letzten Durchlauf. Mit Mitlesen lagen beim Dock-Menü zweimal 0 Bildpunkte außerhalb der Farbbereiche des Anfangs- und Endbilds. Beim Wechsel zum Logo waren es zweimal 340 gegenüber vorher bis zu 823. Der Kontaktbogen des Zwischenstands `move14/switch-to-logo1.png` zeigt nach 26 ms kurz freien Hintergrund zwischen den Menüs. Die frühere Glasfläche ohne Schrift ist hier verschwunden. Einzelne Auffälligkeiten auf anderen Systemen sind weiter möglich.

## Verschieben unter Glas · 30. Dezember 2026 · lokal nach 0.36.12

Windows 11 x64, zwei Anzeigen mit 96 DPI, Hauptanzeige 74 Hz. Release-Prüfprogramm bei beendeter installierter App. [Farbstreifentest](TESTING.md) mit 94 Bildschirmbildern je Durchgang. Der Median des sichtbaren Abstands lag in allen Läufen bei 0 Pixeln. Das 95. Perzentil lag mit bisherigen Abfragen bei 51, 34 und 39 Pixeln, mit den zusätzlichen Positionsmeldungen jeweils bei 0. In jedem Vergleich kamen 91 Meldungen für das rote Fenster aus dem zweiten Prozess an. Lokales Protokoll in `artifacts/external13.log`. Der erste Versuch mit direkt eingespeisten Meldungen im eigenen Prozess ergab 20, 19 und 19 gegenüber jeweils 0 Pixeln. Die Werte beschreiben die Position der Farbkante in diesem Aufbau. Sie messen weder die Eingabelatenz noch die Dauer fremder Zeichenoperationen.

Die [Knöpfe](WINDOW_BUTTONS.md) erschienen nach 21 ms am neuen Testfenster. `--desktop-glass-placement` bestand den Wechsel auf die zweite Anzeige und zurück. Beim Dock lagen beide Enden in 939 Bildern still. Von 1.200 Punkten oberhalb waren 0 blockiert. Die Island hatte beim Öffnen dreimal ein vorbereitetes Bild und eine Zielhöhe. Die letzte Abweichung im Bildschirmfilm lag bei 328, 251 und 254 ms. Das erste Öffnen blieb langsamer.

Bei Zwischenständen waren im gemischten Menüfilm einzelne auffällige Bilder beim Öffnen der Schnellsteuerung, bei Menüwechseln und beim Schließen von Start zu sehen. Insbesondere das Schließen von Start war auch in früheren Versionen [unregelmäßig](INTERACTION_STABILITY.md). Im letzten Lauf bestand der Film ohne Mitlesen. Mit Mitlesen meldete der Test 650 abweichende Bildpunkte beim Dock-Menü nach 123 ms und 823 beim Wechsel zum Logo-Menü nach 31 ms. Start und die Schnellsteuerung blieben in diesem Lauf innerhalb der Grenzen. Keine Prüfschwellen geändert.

## Größenwechsel der Schnellsteuerung · 29. Dezember 2026 · lokal nach 0.36.12

Windows 11 x64, zwei Anzeigen mit 96 DPI, Hauptanzeige 74 Hz. Release-Prüfprogramm am Desktop mit eigenem Testfenster. `--desktop-controls` lief mit statischer Linse. Die Höhen stammen aus den Layouts von WPF. Auf diesem PC entspricht eine Einheit einem Pixel.

| Öffnen am Dock | Übersicht | Kleinste Höhe beim Wechsel | Ziel |
| --- | ---: | ---: | ---: |
| Echte Bluetooth-Liste vorher | 382 | 341 | 568 |
| Echte Bluetooth-Liste korrigiert | 382 | 382 | 568 |
| Liste nach 210 ms vorher | 382 | 255 | 602 |
| Liste nach 210 ms korrigiert | 382 | 382 | 602 |

Der neue Test schlug vor der Korrektur an. Mit Mitlesen erreichten beide Listen ebenfalls ihr Ziel ohne vorheriges Schrumpfen. Lokale Protokolle unter `artifacts/before13.log`, `done13-controls.log` und `done13-controls-live.log`.

Der Bildschirmfilm zeigte nach Korrektur der Höhe noch einen zweiten Fehler. Beim Öffnen lag der weiche Hintergrund in einem Bild 90 Pixel unter dem oberen Rand. Auf dem blauen Testhintergrund wurde in der Mitte des Ausschnitts ab der hellen Kontur die erste Zeile mit Blauwert unter 157 gesucht. Nach der [Glasanpassung](LIQUID_GLASS_RENDERER.md) betrug der größte beobachtete Abstand beim Öffnen mit echter Liste 9 Pixel, mit Mitlesen 25 Pixel. Beim Schließen ohne Mitlesen stand in einem Bild Glas rund 14 Pixel über. Einzelne Stichproben aus jeweils rund zehn Bildern, keine garantierten Obergrenzen. Aufnahmen aus `after13` und `done13-controls*` vor der separaten Audiokorrektur.

Die [Island](ISLAND_REWORK.md) meldete bei drei Öffnungen jeweils ein Ziel von 104 Einheiten und ein vorbereitetes Bild. Der Film zeigte die letzte Abweichung nach 308, 306 und 256 ms. Beim ersten Öffnen blieb die Unterkante länger im kompakten Bereich. Die Messung belegt keinen zweiten Zielwechsel.

## Start am selben Dock · 29. Dezember 2026 · 0.36.12

Windows 11 x64, zwei Anzeigen mit 96 DPI, Release-Builds, installierte Instanz beendet. Die Vergleichskopie aus 6452d9c erhielt nur den neuen [Test](TESTING.md). `--desktop-start-repeat` filmt bei Live-Glas nach einer Vorlaufzeit sieben Öffnungen und Schließvorgänge. Lokal liegen die Ergebnisse in `artifacts/control12-start-repeat.log` und `artifacts/done12-start-repeat.log`.

| Messung | 0.36.11 | 0.36.12 |
| --- | ---: | ---: |
| Erster Aufruf auf dem UI-Thread | 116 ms | 37 ms |
| Erstes Endbild | 312 ms | 243 ms |
| UI-Thread ab dem zweiten Aufruf, Median | 28,5 ms | 11 ms |
| Erste sichtbare Änderung ab dem zweiten Aufruf, Median | 110 ms | 84 ms |
| Endbild ab dem zweiten Aufruf, Median | 190,5 ms | 163,5 ms |
| Zuweisungen auf dem UI-Thread beim erneuten Aufruf, Median | 9.781.688 Bytes | 323.360 Bytes |

Für die Tabelle ein Lauf je Build, sechs Wiederholungen pro Median. Der Film misst ungefähr alle 27 ms. Eine erste Änderung kann auch die Hervorhebung einer Taste sein. Bei dazwischen geöffneten anderen Menüs muss WPF die Kacheln ggf. erneut aufbauen. Die Zuweisungen sind die während des Aufrufs erzeugten verwalteten Daten. Aus dem geringeren Wert folgt keine entsprechende Einsparung an dauerhaft belegtem Speicher. Für die CPU in Ruhe ließ sich keine Verbesserung belegen. Im Fünf-Sekunden-Intervall verbrauchte das gesamte Prüfprogramm einschließlich Testfenster 109 bzw. 188 ms CPU-Zeit.

Zuvor meldete der Test in beiden Codeversionen gelegentlich [Abweichungen beim Schließen](INTERACTION_STABILITY.md). Mit übereinstimmender Fensterzuordnung bestanden zwei Serien mit je sieben Paaren. In der vorausgehenden Serie mit zusätzlicher Diagnose (`artifacts/handoff12-start-repeat.log`) lag der Median der sechs Wiederholungen bei 11 ms UI-Zeit, 83 ms bis zur ersten sichtbaren Änderung und 163 ms bis zum Endbild. Der UI-Thread reservierte dabei im Median 323.388 Bytes. Im zugehörigen Leerlaufintervall waren es 141 ms CPU-Zeit.

Vor der Beschränkung der Fensterzuordnung auf die Fokusrückgabe lief ein Dauertest. Über 90 Zyklen mit Statuskapsel blieben 53 GDI-Objekte und nach dem Aufwärmen 47 USER-Objekte erhalten. Nach 30 Sekunden Ruhe waren es 53 bzw. 44. Beim Suspendieren blieb die Island wie erwartet allein sichtbar. Beim Schließen waren alle nativen Materialfenster freigegeben. Die Zeit zwischen WPF-Rückrufen lag im Median bei 13,3 ms und im 95. Perzentil bei 13,5 ms. Diese Werte messen keine tatsächlich präsentierten Frames.

Die [Glasprüfung](TESTING.md) mit statischer Linse ohne Mitlesen verfehlt auf beiden Ständen dieselbe Farbgrenze. Der separate native Test bestand. Der Test mit Mitlesen zeigte beim Dock einen Streifenkontrast von 234 vor und 1 nach der Weichzeichnung. Die ursprüngliche Schwelle wurde nicht geändert.

## Fenster und Menüs · 29. Dezember 2026 · 0.36.11

Windows 11 Home 26300, RTX 4060, 1920 × 1080 bei 74 Hz, daneben 1920 × 1200. Release-Builds des Prüfprogramms mit Testfenster, installierte Instanz beendet. Die Tabelle vergleicht zwei Durchläufe von `--desktop-smooth-live` mit rund 27 ms zwischen den Bildern. Alle Angaben in ms ab Aufruf. Einzelne Bilder Unterschied sind kein gesicherter Geschwindigkeitsgewinn.

| Oberfläche | Erste Änderung 0.36.10 → 0.36.11 | Endbild 0.36.10 → 0.36.11 |
| --- | --- | --- |
| Start erstmals | 214 → 193 | 323 → 284 |
| Start erneut | 81 → 112 | 190 → 202 |
| Logo erstmals | 94 → 80 | 268 → 215 |
| App-Menü zum Logo | 28 → 27 | 57 → 54 |
| Schnellsteuerung erstmals | 107 → 109 | 242 → 243 |
| Dock-Menü erstmals | 123 → 109 | 148 → 134 |

Start belegte den UI-Thread beim ersten Aufruf 84 statt 129 ms. Beim zweiten waren es 31 statt 29 ms. Das erneute Öffnen blieb im Vergleich langsamer. Die Schnellsteuerung reagierte ähnlich. Beim Test mit dem lokalen Katalog waren 27 von 27 sichtbaren Symbolen beim ersten Layout da. Keine Verringerung der Glasqualität. Ein kürzerer Vorlauf ohne fertiges Layout birgt das Risiko, leeres Glas zu zeigen.

In Zwischenständen zeigte der Film beim Wechsel zur größeren Liste eine abgeschnittene Glasfläche und vereinzelt Abweichungen bei Status, Logo und Dock. Allein das frühere Positionieren der Glasfläche half nicht und wurde verworfen. Der letzte Live-Film mit wiederverwendeter Liste und vorbereitetem Einblenden bestand beide Runden ohne Änderung der Grenzwerte. Rohdaten lokal in `artifacts/flight-before-smooth-live.log` und `artifacts/rc3611-smooth-live.log`.

Die fünf normalen Fensterpaare und die Umkehr in beiden Richtungen bestanden. Interne Takte im letzten Fenstertest über 417 Bilder lagen im Median bei 13,3 ms, im 95. Perzentil bei 13,4 ms und höchstens bei 26,7 ms. Median und Perzentil blieben gegenüber dem Ausgangstest gleich. Der Ankunftsfilm zeigte keinen Sprung. Die längste gemessene Dock-Pause schwankte zwischen 34 und 63 ms. Weitere Bildraten, andere GPUs und eine Abnahme nach Installation bleiben offen.

## Öffnen der Island · 29. Dezember 2026 · lokal nach 0.36.9

Windows 11 Home 26300, RTX 4060, 1920 × 1080, 74 Hz. Vergleich des veröffentlichten Pakets und des lokalen Release-Builds mit getrennten Vorschauprofilen, Menüleiste, Standardmodi, 100 % Skalierung, Live-Glas, ohne Medien und Wetter. Das Skript `artifacts/island-motion.py` bewegt den Zeiger und vergleicht Bildschirmzeilen mit der geschlossenen Ansicht. Die unterste veränderte Zeile mit mehr als 68 abweichenden Pixeln war in beiden Läufen 151. Die Messung erfasst auch Schatten und Inhalt.

| Erste Aufnahme mit der endgültigen Unterkante | 0.36.9 | Lokaler Build |
| --- | ---: | ---: |
| Erstes Öffnen | 396 ms | 320 ms |
| Zweites Öffnen | 373 ms | 296 ms |

Einzelmessungen aus `artifacts/hover-release.log` und `artifacts/hover-dev.log`, etwa 27 ms zwischen den Bildern. Die erste sichtbare Reaktion blieb fast gleich. Der Gewinn liegt im früheren Erreichen der Endgröße. Im isolierten Test gab es bei statischem Inhalt jeweils nur eine Zielhöhe. Eine nachträgliche echte zweite Vergrößerung durch neue Inhalte ist damit nicht ausgeschlossen. Ben beschrieb eine spürbare Pause, keine gemessene Sekunde.

[Reproduzierbarer Test](TESTING.md) · [Glas](LIQUID_GLASS_RENDERER.md). Nachtrag vom selben Tag. Die Änderungen an der Island sind in 0.36.10 veröffentlicht. Der [Update-Test](UPDATE_SYSTEM.md) aus 0.36.9 ist bestanden. Der Vergleich erfolgte vor der abschließenden Änderung am Dock. Im finalen Test mit kompakter Menüleistenhöhe, einfarbiger Testfläche und jeweils 55 Aufnahmen lag die letzte Abweichung über vier Pixel bei 360, 279 und 229 ms. Alle drei Durchgänge hatten vor Hover ein vorbereitetes Raster, beim Öffnen einen Bildpinsel und genau eine Zielhöhe. Beide Menüfilme, Tastaturfokus und Dock-Hover bestanden. Frühere Läufe zeigten zeitweise abweichende Zwischenbilder. Weitere Bildraten und langsame GPUs sind offen.

## 0.36.9 · 29. Dezember 2026 · lokaler Kandidat

Windows 11 Home 26300, RTX 4060, 1920 × 1080 bei gemeldeten 74 Hz, .NET SDK 11.0.101, Release x64. Ausgangspunkt 9afbfd0 mit bereits vorhandener lokaler Änderung zur Fokusrückgabe. Geprüft wurden projektweit Build, Abhängigkeiten, Regressionen, Timer, blockierende Aufrufe und Updateweg. Die Detailprüfung betraf vor allem Glas, Start, Dock und Menüleiste.

- **Helligkeit.** Ein Histogramm mit 256 Einträgen ersetzt die Sortierung der Messpunkte. Bei 72 × 275 zufälligen Helligkeitswerten lagen zwei warme Durchgänge zu je 500 Wiederholungen bei 710–724 µs mit Sortieren und Wiederbefüllen der Liste und 8,6–8,9 µs mit Histogramm. Bei 72 × 549 Werten waren es 1370–1454 bzw. 18,2–18,5 µs. Lokaler Versuch in `artifacts/contrast-audit.cs`, Seed 368. Der Test `LensContrast` vergleicht 30 Fälle mit sortierten Referenzwerten. Kein Maß für die gesamte Bildzeit. Die Farbdaten gehen direkt ins Zielarray, ohne zweite Kopie.
- **Start.** Vier Renderdurchläufe vor der ersten Einblendung statt sechs. Zwei hatten früher eine leere Fläche gezeigt. Im [Filmtest](TESTING.md) ohne Live-Glas erschien die erste Änderung nach 242 statt 269 ms, das fertige Bild nach 322 statt 348 ms. Mit Live-Glas vor und nach dem letzten Optimierungsschritt 283 und 230 ms bis zur ersten Änderung, 363 und 312 ms bis zum fertigen Bild. Beim erneuten Öffnen mit Live-Glas 109 ms bis zur ersten Änderung. Einzelmessungen in `artifacts/base.log`, `check-smooth-live.log` und `final-smooth*.log`. Die erste Aktion selbst braucht weiter rund 126 ms. Bei leeren Flächen auf langsamerer Hardware die Wartezeit erneut prüfen.
- **Desktop.** Beide abschließenden Filme bestanden mit jeweils 20 Übergängen. In früheren Läufen verschwand beim Schließen von Start vereinzelt das Glas für ein Bild. Ursache offen, bei Wiederkehr Fokus und Fensterreihenfolge prüfen. Beim direkten Menüwechsel beseitigte die gemeinsame Darstellung den im Ausgangsfilm sichtbaren Versatz. Dock-Hover über 919 Bilder ohne Bewegung der Enden, 0 von 1200 Punkten blockiert. Test mit 1000 Apps, zwei Dock-Platzierungen, Island-Rückkehr und zwölf Seiten bestanden.

Keine Abnahme des installierten Kandidaten. Der frühere Hänger von 0.36.1 ist weiter ungeklärt. Ein echter Treiberneustart, längere GPU-Last und andere Bildwiederholraten wurden nicht geprüft.

0.13.0 begrenzt die neue visuelle Gaming-Kurve auf 45 vorhandene GPU-Stichproben. App-Aktionen laufen nur bei Profilstart. Automatische Erkennung verwendet das bestehende Vordergrundsignal und einen kurzen, bedarfsgesteuerten Timer. Die eigene Leistung sowie die bisherigen GPU- und Langzeitspeicherfragen brauchen weiterhin zusammenhängende Messläufe. [Abnahmegrenzen](PRODUCT_ACCEPTANCE_0.13.0.md)

## 0.13.0 · Desktop-Regression

Der getrennte Desktop-Test wechselte 90-mal zwischen kompakter und erweiterter Island und öffnete und schloss jeweils den Launcher. Die native Glasfläche des Launchers wurde wiederverwendet. Beim Stoppen wurden alle im Test erzeugten Materialfenster freigegeben.

| Stichprobe | Working Set | Private Bytes | Managed belegt | GDI / USER |
| --- | ---: | ---: | ---: | ---: |
| Warm | 147,5 MiB | 131,8 MiB | 13,8 MiB | 44 / 60 |
| Nach 30 Wechseln | 186,0 MiB | 153,5 MiB | 13,2 MiB | 44 / 61 |
| Nach 60 Wechseln | 187,0 MiB | 182,0 MiB | 6,9 MiB | 44 / 61 |
| Nach 90 Wechseln | 182,4 MiB | 154,5 MiB | 16,2 MiB | 44 / 62 |
| Nach weiteren 30 s Ruhe | 182,3 MiB | 154,3 MiB | 18,1 MiB | 44 / 60 |

Die WPF-Callbackintervalle lagen bei 13,5 ms im Median und 27,0 ms am 95. Perzentil bei 2.478 Messpunkten. Die Stichprobe erfasst den Testprozess mit animierten Windows-Overlays. Dauerlast, native Heap-Ursachen, DWM-Kosten und Spiel-FPS bleiben offen.

## 0.12.0 · Nachprüfung mit 90 Wechseln

Am 4. Dezember 2026 lief auf Windows 11 Home Build 26300 und RTX 4060 ein eigener Desktop-Testprozess mit echten NexShell-Overlays. Ein Zyklus erweitert und verkleinert die Island animiert, öffnet den Launcher mit dessen bestehendem Klickpfad und schließt ihn wieder. `--desktop-glass-soak` zählt eigene native Materialfenster und prüft, dass der Launcher denselben HWND wiederverwendet. Bei geschlossenem Launcher ist nur dieser Layer verborgen. Das Deaktivieren des Docks und Schließen der Island gibt alle nativen Materialfenster frei.

| Stichprobe | Working Set | Private Bytes | Managed belegt | GDI / USER |
| --- | ---: | ---: | ---: | ---: |
| Nach erstem Wechsel | 145,5 MiB | 139,0 MiB | 12,5 MiB | 45 / 41 |
| 30 Zyklen | 181,9 MiB | 180,7 MiB | 6,4 MiB | 45 / 43 |
| 60 Zyklen | 184,3 MiB | 185,8 MiB | 12,9 MiB | 47 / 43 |
| 90 Zyklen | 180,3 MiB | 187,7 MiB | 18,9 MiB | 48 / 44 |
| Nach 30 Sekunden Ruhe | 181,3 MiB | 192,4 MiB | 8,9 MiB | 50 / 41 |

Die 2.951 Intervalle der WPF-Render-Callbacks hatten einen Median von 13,3 ms und ein 95. Perzentil von 13,5 ms. Diese Zeitbasis misst WPF-Callbacks. Die Zeit bis zur tatsächlichen Bildschirmpräsentation bleibt offen. Acht begleitende Windows-Stichproben ergaben für den Testprozess 0,44–1,05 % CPU, normiert auf alle logischen Prozessoren, und 0–1 % für dessen jeweils am stärksten ausgelastete GPU-Engine. Sekundengenaue Treiberzähler erfassen keine kurzen Spitzen. Die CPU-Zeit des DWM war aus dieser Sitzung nicht lesbar. Ein plattformübergreifender oder direkter DWM/GPU-Kostenvergleich ist damit nicht belastbar.

Die vorangegangene Vergleichsausführung mit dem unveränderten Beta-Renderer erreichte 30 Zyklen mit 188,0 MiB Working Set und 175,1 MiB Private Bytes und brach danach an der Prüfung der sichtbaren Layerzahl ab. Die Ursache dafür ist offen. Die Modi sind daher nur für die nachgewiesene Wiederverwendung des Layers vergleichbar. Private Bytes stiegen im vollständigen Lauf trotz rückläufigem Managed-Speicher in der Ruhephase weiter. Die Messung belegt weder ein Plateau noch ein Leak. Einen belastbaren Nachweis würde eine längere Messreihe mit nativer Heap-Auswertung liefern. [Produktabnahme](PRODUCT_ACCEPTANCE_0.12.0.md#nachprüfung-nach-beta-1)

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
