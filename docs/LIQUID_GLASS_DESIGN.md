# Liquid Glass · Gestaltungsvorgabe

**Seit 0.34.0** bricht das Glas zusätzlich das Hintergrundbild. Was hier zum weichgezeichneten Hintergrund steht, gilt für den abschaltbaren früheren Look. [Linse](LIQUID_GLASS_RENDERER.md#linse-seit-0340)

**26. Dezember 2026 · helleres dunkles Glas für 0.25.0, Bens Rückmeldung „noch nicht so nativ Apple“.** Über einem dunklen, unruhigen Foto wirkte das Glas wie Rauch. Der Helligkeitsbereich beginnt jetzt bei .13 statt .10 und endet unverändert bei .44, der Kontrast der Schrift bleibt also gleich. Die Sättigung in der Fläche steigt von 1,2 auf 1,4. Das Randlicht läuft von einer Ecke zur gegenüberliegenden, weil eine gleichmäßige Linie wie ein gezeichneter Rahmen aussieht. Geprüft über einem dunklen Testmotiv: `--desktop-capture <Ordner> warm`.

**25. Dezember 2026 · in Arbeit auf `design/liquid-glass`.** Auslöser ist Bens Rückmeldung: Das Dock ist gut, das Glas und die Unterseiten von Start, Schnellsteuerung und Einstellungen wirken hingeklatscht.

## Material

**26. Dezember 2026 · klareres Glas für 0.22.0.** Das dunkle Glas vermischte sich mit dem Hintergrund zu trübem Braun und Grün. Jetzt weniger Sättigung, engerer Helligkeitsbereich und eine neutralere Tönung. Eine zweite Weichzeichnung im Compositor macht aus harten Farbflächen einen ruhigen Verlauf. Vier statt fünf Formen bilden den Rand. Eine Glasebene kann mehrere einzelne Stücke zeichnen (`OverlayChrome.Pieces`) und übernimmt deren Deckkraft. Die Island behält ihren eigenen Körper.

Der Windows-Compositor bearbeitet den weichgezeichneten Live-Hintergrund mit einer Farbmatrix: kräftigere Farben, begrenzte Helligkeit. Dadurch bleibt Text ohne fast deckende Tönung lesbar. Fünf ineinanderliegende Formen heben Licht und Sättigung zum Rand hin an. Das Glas liegt in einem eigenen Fenster direkt unter dem Inhalt. Beide Fenster halten diese Reihenfolge selbst ein. `PixelHost` legt Schrift und Linien bei jeder eingestellten Größe auf ganze Bildpunkte. NexShell erhält weiterhin keine Hintergrundpixel. [GlassEffect](../src/NexShell.Desktop/GlassEffect.cs) · [LiveBackdrop](../src/NexShell.Desktop/LiveBackdrop.cs)

Geometrische Brechung ist auf diesem Weg gesperrt. Windows lehnt einen Transform-Effekt auf dem Hintergrundpinsel ab: „Backdrop brushes cannot be transformed.“ (lokal geprüft am 25. Dezember 2026, Build 26300). Neu bewerten, wenn Windows eine solche Funktion dokumentiert.

## Regeln

1. **Eine Glasfläche je Panel.** Bausteine liegen als hellere Felder darauf und schweben nie einzeln über dem Desktop (26. Dezember 2026, Bens Vorgabe). Auf einem Panel liegen Gruppen (`GlassGroup`, Radius 16) mit Zeilen. Keine Gruppe in einer Gruppe, kein Rahmen um jedes Element.
2. **Konzentrische Rundungen.** Panel 26 bis 28, Gruppe oder Baustein 16, Zeile oder Knopf darin 10 bis 12, runde Symbolknöpfe voll rund.
3. **Größe nach Wichtigkeit.** Was oft benutzt wird, ist groß und trägt Name und Zustand in derselben Fläche. Seltenes steht kleiner darunter.
4. **Höhe nach Inhalt.** Keine leeren Restflächen.
5. **Raster 4 px.** Panel-Innenabstand 16, zwischen Gruppen 10 bis 12, Zeilenhöhe 44, Klickziel mindestens 32.
6. **Schrift.** Inter, große Titel und Uhren in Inter Display. Paneltitel 20 halbfett in `DisplayFont`, Gruppentitel 12 halbfett in `Muted`, Zeilen 13 bis 14, Nebentext 12. Nichts unter 11.
7. **Farbe hat Bedeutung.** `ControlTileOn` heißt eingeschaltet oder ausgewählt. Sonst neutral.
8. **Trennung durch Abstand.** Eine feine Linie nur zwischen Zeilen derselben Gruppe, eingerückt bis zum Text.
9. **Bewegung.** Seitenwechsel gleiten 12 px in Laufrichtung und blenden in 160 bis 220 ms ein. Reduzierte Bewegung schaltet sie ab.
10. **Zustände.** Hover, gedrückt, ausgewählt, Tastaturfokus, gesperrt, leer und Fehler sind sichtbar verschieden. Kein Fokusrahmen nach Mausklick.

**Ausnahme Island.** Die Island bleibt kompakt: Titel 15 halbfett, Zeilen ungefähr 40, Innenabstand 16. Der Island-Kopf nennt das Modul, der Inhalt wiederholt den Namen nicht. Gemeinsame Bausteine: [IslandParts](../src/NexShell.Desktop/IslandParts.cs)

**Material der Island.** Eigener, ruhigerer Glaskörper mit Licht von oben. Er lässt weniger Kontrast des Hintergrunds durch als das Dock, damit ein buntes Wallpaper die Fläche nicht fleckig macht. Während einer Formänderung ist der Körper kurz geschlossen. [Island](DYNAMIC_NOTCH.md)

**Heller Modus.** Ebenen werden durch durchscheinendes Weiß heller. Schwarze Schleier wirken auf hellem Glas grau.

Hell, Dunkel und Windows-Kontrast gelten überall. Farben kommen aus dynamischen Rollen.

## Prüfen

`NexShell.Desktop.Tests.exe --desktop-capture <Ordner> [start|control|island|dock|all]` fotografiert die echten Oberflächen über einem neutralen Testmotiv. `--desktop-settings <Ordner>` rendert die Einstellungen. Alle Bildschirmprüfungen teilen eine Sperre und laufen nacheinander. Die Bilder können Gerätenamen enthalten und gehören nicht ins Repo.
