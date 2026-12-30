# Fensterknöpfe, Vollbild und Dock

## Verschieben · 30. Dezember 2026 · lokal nach 0.36.12

Bei gleichbleibender Größe, Skalierung, Maximierung und Anzeige verschiebt `FollowWindow` die vorhandenen Knöpfe und die Titelleiste um den gemessenen Abstand. Dadurch entfallen beim reinen Ziehen Titelabfrage, erneute Gestaltung und eine LINQ-Kopie. Die Positionen für die Fensteranimation werden weiterhin gemeinsam aktualisiert. Andere Änderungen, neue Titel und Aktivierung laufen über den bisherigen Aufbau. Bei stehen gebliebenen Teilen zuerst die Abkürzung in `FollowWindow` mit dem vollständigen `Draw` vergleichen.

Windows 11 x64, 96 DPI, `--desktop-window-buttons` mit zwei eigenen Testfenstern. Ziehen am überlagerten Streifen, Anordnen, Vollbild, Minimieren, Rückkehr und Aufräumen bestanden. Beide Testfenster nutzten eine ganze Leiste. Die Variante mit Knöpfen allein und verschiedene DPI bleiben offen.

**Umgesetzt am 25. Dezember 2026 für 0.20.0, von Ben freigegeben mit „Halte das Risiko gering“.** Drei farbige Punkte ersetzen auf Wunsch die Windows-Knöpfe. Ab Werk aus.

## Verhalten

| Aktion | Wirkung |
| --- | --- |
| Rot | Schließanfrage wie vom Windows-Knopf. Die meisten Programme enden dabei. |
| Gelb | Fenster fließt ins Dock, Klick auf seine Kachel holt es zurück. [Einsaugeffekt](WINDOW_SUCTION.md) |
| Grün | Ganzer Bildschirm. Dock und Island weichen und erscheinen, solange der Zeiger am unteren Rand oder oben in der Mitte ist. Noch einmal Grün stellt die vorherige Größe her. |
| Zeiger auf Grün oder Grün halten | Hälften, Viertel, bis zum Dock füllen, Vollbild |
| Alt + Grün, Doppelklick auf die Titelleiste | Füllt den Arbeitsbereich, das Dock bleibt |
| Zeiger über den Punkten | Alle drei zeigen ihr Symbol, auch bei grauen Punkten im Hintergrund |

Vorbild: [Apple, Vollbild](https://support.apple.com/guide/mac-help/use-apps-in-full-screen-mchl9c21d2be/mac) und [Apple, Fenster anordnen](https://support.apple.com/guide/mac-help/tile-app-windows-mchlef287e5d/mac). Aussehen nach einem Foto von Ben. Alle Formen zeichnet NexShell selbst als Vektor. Das Produkt enthält keine Dateien und keine Namen von Apple. Ein Restrisiko wegen des ähnlichen Aussehens bleibt.

**Unterschied zum Mac:** Die Titelleiste bleibt im Vollbild sichtbar. Sie ist der Rückweg, falls NexShell endet. Es gibt keinen eigenen Bereich je Vollbildfenster.

## Entscheidung: abdecken statt verändern

Der erste Plan entfernte `WS_SYSMENU` am fremden Fenster und brauchte dafür Journal und Guard. Umgesetzt ist eine reine Abdeckung durch eigene, passive Fenster. NexShell ändert weder Stil noch Besitzer und lädt keinen Code in andere Programme. Nach Beenden oder Absturz liegen die Windows-Knöpfe wieder frei. Ein eigener Notfallweg entfällt deshalb.

| Fenster | Darstellung |
| --- | --- |
| Eigene Titelleiste über dem Inhalt (Zeichentabelle, Paint) | Neutrale Leiste, Punkte links, Titel mittig |
| Tabs oder Inhalt in der Titelleiste (Explorer, Edge, Firefox, Rechner) | Deckende Kapsel rechts über den alten Knöpfen. Links würde sie Tabs verdecken. |
| Kein erkannter Knopfstreifen, Dialoge, Administratorrechte, ausgenommene Programme | Unverändert |

- **Erkennung:** `WM_NCHITTEST` mit 60 ms Grenze, dieselbe Frage wie bei jeder Mausbewegung. Ohne klare Antwort bleibt das Fenster, wie es ist. Programme mit ganz eigenen Knöpfen können deshalb unverändert bleiben.
- **Vollbild:** Windows hält maximierte Fenster im Arbeitsbereich. NexShell gibt einem normalen Fenster die Größe des Bildschirms und merkt sich die vorherige. Runde Ecken und Rahmenlinie schaltet es dafür über dokumentierte DWM-Attribute (33, 34) ab und danach wieder ein. Endet NexShell durch einen Absturz, bleibt das Fenster groß und lässt sich an der Titelleiste verkleinern.
- **Eigener Thread:** Die Punkte folgen dem Fenster unabhängig vom Rest der App. Ein Fehler dort beendet nur die Punkte.
- **Datenschutz:** Der Fenstertitel wird nur gezeichnet. Gespeichert werden die Prozessnamen ausgenommener Programme.

Verworfen: Code in fremde Programme laden (Sicherheitsregel, Anti-Cheat), Pixel fremder Fenster lesen, fremde Fenster als Besitzer setzen (koppelt die Eingabe beider Programme).

## Prüfung

**25. Dezember 2026, Windows-Build 26300, 96 DPI, zwei Bildschirme:**

- Nachlauf beim Ziehen mit 1500 px/s und 125 Hz: 98 bis 99 % der Bilder ohne Versatz, höchstens 12 px. Gemessen an zwei eigenen Testfenstern.
- `--desktop-window-buttons [Bildordner]`: Reihenfolge, Folgen, Ziehen, echte Mausklicks auf alle drei Punkte, Vollbild und zurück, Füllen, Hälfte, Ausnahme, Abbau ohne Reste.
- `--desktop-window-buttons-dock`: Dock und Island im Vollbild eines anderen Prozesses, Rand oben und unten, Rückkehr, Ausschalten im Vollbild.
- Angesehen an Zeichentabelle, Paint, Explorer, Rechner, Edge und Firefox, normal und maximiert.

**26. Dezember 2026:** neue Farben mit feinem Rand, Symbole blenden weich ein, schmalere Kapsel ohne Kontur. Ein gezogener Griff gab die Maus manchmal nicht frei und schluckte den nächsten Klick, behoben. 24 Läufe in Folge bestanden. Ein installiertes NexShell bemalt dieselben Testfenster, deshalb vor der Prüfung beenden.

**26. Dezember 2026, für 0.26.0**, nach Bens Hinweis auf PowerPoint, Einstellungen und Spotify:

- Absturz behoben. Während NexShell ein Fenster fragt, stellt Windows wartende Ereignisse zu. Ein zweiter Durchlauf im ersten trug dasselbe Fenster doppelt ein, danach fehlten die Knöpfe überall. Durchläufe warten jetzt aufeinander. Nach einem Fehler baut sich der Teil neu auf, erst der vierte in einer Minute beendet ihn. Nachgestellt mit ständig startenden Fenstern: vorher zwei von zwei Läufen abgestürzt, danach keiner von zwei.
- Office meldet die ganze Leiste als Titelleiste und zeichnet die Knöpfe in einem Unterfenster. Die Abfrage geht dafür tiefer.
- Die Höhe des Knopfstreifens wird gemessen. Spotify zeichnet ihn 64 statt 32 Punkte hoch.
- Angesehen an PowerPoint maximiert, Windows-Einstellungen und Spotify.

**26. Dezember 2026, für 0.29.0:** Ben meldete blockierte Klicks in WhatsApp und anderen Programmen und vermutete die Punkte. Die Ursache war die Glasfläche des Docks, siehe [Material](LIQUID_GLASS_RENDERER.md#klicks). Mit eingeschalteten Punkten kamen danach 169 von 169 echten Klicks im Fenster eines anderen Prozesses an, vorher 85. In WhatsApp selbst nicht geklickt.

**27. Dezember 2026, für 0.33.0**, nach Bens Hinweis, dass die Punkte beim Öffnen nicht direkt erscheinen:

- NexShell merkt sich während der Sitzung je Programm und Fensterart, wo die Knöpfe sitzen. Weitere Fenster desselben Programms bekommen die Punkte sofort, die Erkennung prüft danach nach. Gemerkt wird nur im Arbeitsspeicher.
- Das erste Fenster eines Programms wird in kurzen Abständen statt nach festen 600 ms erneut geprüft.
- Während Einsaugen und Zurückholen bleiben die Punkte farbig.
- Zeit vom sichtbaren Fenster bis zu den Punkten: Explorer 600 auf 375 ms beim ersten und 3 ms bei weiteren Fenstern, Edge 157 und 73 ms auf 94 und 14 ms. `--desktop-window-buttons` verlangt für ein bekanntes Programm unter 250 ms.

**27. Dezember 2026, für 0.33.10**, nach Bens Hinweis auf das aufblitzende rote X. Mit einem Film des Bildschirms am Explorer nachgestellt, drei Ursachen:

- Rechts blieb eine Pixelspalte frei. Kam der Zeiger dort vorbei, wurde das X rot und schaute neben der Kapsel hervor. Die Kapsel deckt den Rand jetzt mit ab.
- Der Explorer hält die Abfrage der Knöpfe für einen Zeiger und zeigte bei jeder Nachfrage etwa 50 ms lang ein rotes X. NexShell meldet danach, dass kein Zeiger da ist, und fragt nach zwei gleichen Antworten nicht erneut. Bei anderer Skalierung oder Fenstergröße (maximiert) fragt es wieder.
- Windows blendet geschlossene Fenster etwa 0,2 Sekunden aus, die Punkte waren da schon weg. Abgedeckte Fenster schließen jetzt ohne dieses Ausblenden (`DWMWA_TRANSITIONS_FORCEDISABLED`). Bleibt ein Programm offen, bekommt es das Ausblenden nach 2,5 Sekunden zurück.
- Ergebnis: vorher rote Bilder in drei von fünf Durchläufen, danach in keinem von zehn. Beim Schließen verschwinden Punkte und Fenster im selben Bild.
- **Grenze:** Beim Schließen mit der Tastatur (Alt + F4, Strg + W) oder durch das Programm selbst blendet Windows weiter aus. Die Animation dauerhaft abzuschalten hätte auch die Übergänge beim Maximieren entfernt.

**Offen:** gemischte und höhere DPI, Discord und Spotify, Spiele, Programme mit Administratorrechten in der Praxis, längere Nutzung im installierten Build.
