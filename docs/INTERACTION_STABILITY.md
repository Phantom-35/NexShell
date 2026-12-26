# NexShell 0.10.5 · Interaktion, Stabilität und Produktivität

Stand 3. Dezember 2026. Diese Iteration setzt den Auftrag nach 0.10.4 um. Die visuelle Zielrichtung des Settings Centers bleibt bestehen.

## Dock

In 0.10.4 animierte das Dock den Button selbst, einschließlich seiner Klickfläche. Die per Hover ein- und ausgeblendete Beschriftung änderte außerdem die Höhe des HWND. 0.10.5 reserviert die Beschriftungszeile im Grundzustand und vergrößert ausschließlich den nicht klickbaren Bildinhalt, ausgehend von festen Slots. Typische Pointerbewegungen stoßen dadurch keinen Fenstergrößenwechsel an.

App-Suche und Schnellsteuerung besitzen feste Panelgrößen relativ zum Arbeitsbereich. In der Desktop-Probe war die natürliche Größe der Schnellsteuerung zunächst so klein, dass das Zahnrad visuell außerhalb der klickbaren Hülle lag. Explizite Panelmaße und das Öffnen des Settings Centers nach dem Schließen des Panels beheben diesen Pfad. Der Settings-Lifecycle verwendet weiterhin eine Instanz und stellt minimierte Fenster vor der Aktivierung wieder her. Escape oder derselbe Dock-Button schließt die Suche. Zeigerbewegung alleine schließt das Panel nicht.

Shell-Icons behalten bei 32-Bit-Bitmaps ihren Alpha-Kanal. Der frühere Pfad über `Image.FromHbitmap` machte Transparenz unzuverlässig. Fehlt nutzbares Alpha, fällt NexShell auf die klassische Extraktion oder das Standardsymbol zurück. Es gibt keine Farbmaske auf Schwarz. Echte dunkle Icon-Bestandteile bleiben erhalten. [Windows-Shell-API](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ishellitemimagefactory-getimage)

## Dynamic Island

Der Hover-Zustand priorisiert direkte Aktionen für Mikrofon (wenn ein Aufnahmegerät vorhanden ist), Gaming, Fokus, neue Notiz und Clipboard. Aktive Zustände stammen aus den jeweiligen Diensten. **Module** öffnet die bestehenden Detailziele. Detailansichten haben einen gemeinsamen Rückweg. Die Schnellaktionen sind einzeln unter **Dynamic Island → Erweiterte Einstellungen** einstellbar. Reihenfolge bleibt fest. Medien und Hinweise weiterhin im vorhandenen Zustandsmodell, Kopplung und aktive Eingaben behalten ihre Schutzregeln.

Die Dateiablage zeigt eine kurze leere Ansicht oder Kacheln in einer begrenzten Liste. Quick Note öffnet einen breiten Editor mit Autosave. Die Aufgabenübersicht bietet Abschluss direkt an der Zeile. Die Weltuhr ordnet Ort und Abweichung links und die Zeit rechts an. Die Höhe dieser Ansicht wird aus der gemessenen Content-Höhe begrenzt. Datenänderungen starten keine neue Inhaltsblende.

## Updates

Ab 0.10.5 kann die installierte Anwendung neuere Pakete mit verifizierter NexShell-Signatur nach Nutzeraktion starten. [Vertrauensmodell](UPDATE_SYSTEM.md) · [Prüfungen](TESTING.md)

## Stabilität ab 0.31.1

**26. Dezember 2026.** Durchsicht des Codes auf Zustände, aus denen NexShell nicht zurückfand.

| Störung | Vorher | Jetzt |
| --- | --- | --- |
| Unerwarteter Fehler in der Oberfläche | NexShell endete | Bis zu zwei Fehler je Minute laufen weiter, danach Neustart. Tritt der Fehler in den ersten zwei Minuten auf, bleibt es beim Ende, damit keine Startschleife entsteht. |
| Bildschirmwechsel während des Platzierens | Fehler bis zum Programmende | zweiter Versuch nach 900 ms |
| Explorer startet neu | Platz der Menüleiste verloren | Platz wird neu angemeldet |
| Leiste während eines Vollbildspiels | konnte wieder erscheinen | bleibt aus |
| Mediendienst von Windows bricht ab | Musik fehlte bis zum Neustart | neue Verbindung nach 5 bis 60 s |
| Bluetooth-Beobachtung endet | Geräte fehlten bis zum Neustart | neue Beobachtung nach 30 s |
| FPS-Messung nach einer Stunde | endete still | beginnt neu |
| Glas nach einem Grafikfehler | blieb aus | bis zu drei neue Versuche |
| Download-Ordner kurz weg | keine Hinweise mehr | Beobachtung beginnt neu |
| Programm liefert die Zwischenablage nicht | Oberfläche stand | Lesen läuft daneben |
| Start eines Programms hängt | weitere Starts und Symbole warteten | jeder Start läuft für sich |

Alternative zum Weiterlaufen: immer sofort neu starten. Das kostet bei einem harmlosen Einzelfehler Timer und offene Ansichten. Grenze: Der Zeitgeber, in dem ein Fehler auftritt, kann bis zum nächsten Start stehen bleiben.

**Praktisch geprüft am PC:** Weiterlaufen nach einem Fehler, Neustart nach drei Fehlern und nach einem harten Absturz (Testbau mit verkürzter Wartezeit), Lesen der Zwischenablage, Programmstart, Dock, Menüleiste. **Nur im Code geprüft:** Neustart des Explorers, Abbruch von Medien- und Bluetooth-Dienst, Bildschirmwechsel, eine Stunde FPS-Messung, Grafikfehler, hängende Programme.
