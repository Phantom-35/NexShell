# NexShell 0.10.5 · Interaktion, Stabilität und Produktivität

## USB-Liste · 29. Dezember 2026 · lokal nach 0.36.12

Bei leerer Liste speicherte das Panel den Leertext als dauerhafte Rückmeldung. Nach dem Anschließen blieb er unter dem neuen Gerät stehen und vergrößerte das Panel. Der Leertext folgt jetzt nur der aktuellen Liste. Echte Rückmeldungen zum Auswerfen bleiben erhalten. [Prüfung](TESTING.md)

## Fensterreihenfolge beim Schließen · 29. Dezember 2026 · lokal nach 0.36.11

Im Film lag nach der Fokusrückgabe für ein Bild die Testfläche zwischen dem Dock und seinen Glasflächen. Die Symbole blieben sichtbar. Der Test meldet solche Abweichungen pauschal als Bewegung. Ein zusätzliches Sortieren im Aktivierungsereignis, ein zweites Sortieren im Zeichentakt und eine geänderte Reihenfolge bei der Fokusübergabe halfen nicht zuverlässig. Alle drei Versuche wurden zurückgenommen.

Bei einem Dock mit eigenem WPF-Besitzer übernimmt das passive Glas dessen Fensterzuordnung für die Dauer der Fokusrückgabe. Unmittelbar danach wird die Zuordnung wieder gelöst. Eine dauerhafte Zuordnung schob im Bluetooth-Test zwischenzeitlich zwei der drei Flächen hinter das Testfenster. Windows kann damit den gesamten Verbund zusammen anheben. Die Anwendung verwendet nur das von WPF zugeordnete eigene Fenster. Normale eigenständige Overlays behalten ihre bisherige Zuordnung. Kein fremdes Vordergrundfenster wird zum Besitzer. Die bestehende Freigabe bei WM_NCDESTROY bleibt erhalten.

Die Testfläche ist ein eigenes maximiertes Fenster im Vordergrund. Der [Film](TESTING.md) belegt diesen Aufbau. Ein Effekt bei beliebigen anderen Programmen ist damit nicht bewiesen. Bei Problemen mit der Reihenfolge oder dem Schließen des Besitzers die Zuordnung in `LiveBackdrop.MatchOwner` isoliert zurücknehmen und mit denselben Filmen vergleichen.

## Dock nach 0.36.9 · 29. Dezember 2026 · lokal

Bei der Rückgabe der Tastatur an das oberste Testfenster verschwanden die Glasflächen des Docks in einzelnen Aufnahmen für ein Bild. Eine Korrektur allein während des Aktivierungsereignisses kam zu früh. Das Dock stellt die bestehende Reihenfolge von Inhalt und Glas unmittelbar nach dem Wechsel des Tastaturmodus wieder her. Der folgende Layoutdurchgang bleibt als zweite Kontrolle erhalten. Die Steuerelemente ändern dabei weder ihren Platz noch den Fokus. Bei kurzen Einblendungen wartet das Glas höchstens 30 Prozent der Animationsdauer, weiterhin maximal 35 ms. In den letzten Filmen mit und ohne Live-Glas bestand jeder Übergang. Zuvor gab es einzelne Zwischenbilder beim Menüwechsel und beim Öffnen und Schließen von Start. Bei erneutem Aufblitzen mit dem [Filmtest](TESTING.md) die Fensterreihenfolge und die Glasfläche getrennt prüfen.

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

## Tempo und Stabilität ab 0.33.0

**27. Dezember 2026.** Bens Auftrag: „komplett Wert auf Performance und Stabilität von dem ganzen System“. Einsaugen und Punkte stehen in [Einsaugeffekt](WINDOW_SUCTION.md#messung-für-0330) und [Fensterknöpfe](WINDOW_BUTTONS.md).

### Autostart

Windows startet Programme aus dem Run-Schlüssel nacheinander und erst nach dem Desktop. Auf dem Prüfrechner kamen sie 33 bis 64 Sekunden nach dem Explorer. NexShell selbst braucht unter einer Sekunde bis zum Dock.

**Geändert am 27. Dezember 2026, 0.33.5.** Avira meldete auf Bens Laptop bei der Deinstallation `NexShell.exe` als `Drop.Win64.RegStar…`. Bei VirusTotal schlug am selben Tag keiner von 68 Scannern beim Setup von 0.33.4 an. Vermutung, nicht belegt: der doppelte Eintrag aus Run-Schlüssel und Aufgabe sieht nach Schadsoftware aus. **Entscheidung (Ben):** Standard ist nur der Run-Eintrag, NexShell kommt damit später nach der Anmeldung. Die Aufgabe gibt es als Einstellung **Schneller starten** (`EarlyStartup`) mit Hinweis auf Virenscanner. Aufgaben aus 0.33.0 bis 0.33.4 entfernt der nächste Start. **Alternative:** nur die Aufgabe ohne Run-Eintrag. Verworfen, weil Windows sie im Task-Manager nicht als Autostart zeigt. **Offen:** Probe mit Avira auf dem Laptop.

Das Folgende gilt für die eingeschaltete Einstellung.

**Entscheidung vom selben Tag, 0.33.0:** Der Schalter legt zusätzlich eine Aufgabe in der Windows-Aufgabenplanung an, die NexShell direkt bei der Anmeldung startet (`--background --logon`). Sie gehört nur dem angemeldeten Konto, läuft mit normalen Rechten und braucht keine Administratorfreigabe.

- Der Run-Eintrag bleibt als Schalter, den man in Windows sieht, und als Ersatz, falls sich die Aufgabe nicht anlegen lässt. Kommt er später an die Reihe, beendet sich der zweite Start sofort.
- Wer den Autostart im Task-Manager abschaltet, schaltet auch die Aufgabe ab: NexShell liest den Eintrag beim Start, entfernt die Aufgabe und endet.
- Die Deinstallation entfernt sie selbst, ohne NexShell.exe zu starten.
- NexShell wartet bis zu 20 Sekunden auf Desktop und Taskleiste.

**Alternativen:** `StartupDelayInMSec` ändert Windows für alle Programme und ist nicht dokumentiert. Ein Dienst bräuchte Administratorrechte. **Neu bewerten,** wenn NexShell als MSIX mit eigener Startaufgabe erscheint.

Der Start selbst ist kürzer, weil Einstellungen nebenher geladen werden, das Dock nicht auf Kalenderdaten wartet und der Code vorübersetzt ausgeliefert wird: Dock 0,79 auf 0,65 s, Island 1,14 auf 1,00 s (Median aus vier Starts, warm, ohne den ersten Start nach dem Kopieren).

### Dock auf mehreren Bildschirmen

Schaltet sich ein Bildschirm ab und wieder ein, verschiebt Windows Fenster von sich aus. Nachgestellt mit einer Verschiebung von außen: 0.32.0 ließ das Dock auf dem höheren zweiten Bildschirm dort stehen, genau um den Höhenunterschied von 120 Punkten in der Luft. Jetzt kehren Dock, Island und Menüleiste an ihren Platz zurück, und die Glasfläche folgt keiner fremden Verschiebung. 1,5 Sekunden nach einem Bildschirmwechsel liest NexShell die Bildschirme noch einmal, weil Windows die Größe manchmal zu früh meldet.

`--desktop-displays` verschiebt und verkleinert auf jedem Bildschirm ein eigenes Fenster und erwartet es am alten Platz zurück.

**Offen:** Start nach einem echten Neustart und echtes Aus- und Einschalten der Bildschirme.

### Island im Takt des Bildschirms

**27. Dezember 2026, 0.33.2.** Filme des Bildschirms mit 75 Hz zeigten: Menüs oben und Suche liefern alle 13 ms ein neues Bild, die Island beim Öffnen nur etwa alle 18 bis 28 ms, mit Pausen bis 54 ms.

**Ursache:** WPF weckt sich für das nächste Bild einer Animation über einen Zeitgeber von Windows, der grob in Schritten von etwa 16 ms arbeitet. Gemessen lagen 20 bis 32 ms zwischen zwei Bildern, ohne dass NexShell beschäftigt war. Kein Unterschied durch Abschalten des Schattens, feineren Systemzeitgeber (`timeBeginPeriod`) oder Zeichnen ohne Grafikkarte.

**Entscheidung:** Solange die Island ihre Form ändert, wartet ein eigener Faden mit `DwmFlush` auf jedes Bild des Bildschirms und stößt das Zeichnen an (`FramePulse`). Danach endet er, in Ruhe kostet er nichts. Ergebnis: WPF zeichnet alle 13 ms, am Bildschirm kommt beim Öffnen im Mittel alle 14 bis 18 ms ein neues Bild. Einzelne ausgelassene Bilder bleiben, die längste Pause im installierten Build war 51 ms. **Alternative:** die Island ohne WPF zeichnen. Verworfen, zu großer Umbau für den kleinen Rest.

**Start:** Beim ersten Öffnen kam das Glas ein Bild vor den Symbolen, weil diese erst zur Grafikkarte müssen. Start wartet beim ersten Mal drei Bilder länger.

**Aufblitzen beim Schließen:** 198 Filme vom Öffnen und Schließen der Menüs oben, kein fremdes Bild. Die einmalige Meldung der Prüfung vom selben Tag ließ sich nicht wiederholen, ihre Ursache ist nicht belegt.

**Dauerlauf:** rund acht Minuten am laufenden Programm, davon etwa sechs mit ständigem Öffnen und Schließen von Island, Start, Suche und Menüs. Privater Speicher pendelt zwischen 190 und 285 MB und fällt danach auf 208 MB zurück, Handles bleiben bei 1.140 bis 1.190. In Ruhe 0,1 Sekunden Prozessorzeit in zwei Minuten. Ein Lauf über Stunden oder Tage steht aus.

## Schnelles Klicken ab 0.33.3

**27. Dezember 2026.** Ganzer Code in vier Bereichen auf Fehler, Abstürze und fehlende Fehlertoleranz gelesen, dazu ein Belastungstest am laufenden Programm. Der Test fand keinen Absturz und kein hängen gebliebenes Fenster. Die folgenden Fehler stammen fast alle aus dem Lesen.

| Auslöser | Vorher | Jetzt |
|---|---|---|
| Zweiter Klick, während ein Fenster ins Dock fliegt | ging verloren | der letzte Klick gilt, das Fenster fliegt danach zurück |
| Fenster wird während des Flugs anders zurückgeholt | ein maximiertes Fenster konnte schrumpfen | der Befehl zum Wiederherstellen geht nur noch an minimierte Fenster |
| Mehrere Klicks beim Start einer App | das neue Fenster landete minimiert im Dock | Klicks in der ersten Sekunde minimieren es nicht |
| Langsame App ohne eigene Kachel zweimal gestartet | startete doppelt | vier Sekunden Sperre, bis ihr Fenster da ist |
| Klick auf ein gerade geschlossenes Fenster, „Nein“ bei der Frage nach Administratorrechten | Einstellungen sprangen auf | nichts, das Dock liest die Fenster neu |
| Doppelklick auf Löschen | löschte ohne Rückfrage | die Bestätigung zählt erst nach 0,6 Sekunden |
| Doppelklick auf den Pfeil für die Symbole im Infobereich | zwei Tastenfolgen gleichzeitig | nur eine |
| Dateien erscheinen in der Suche nach der Auswahl | Auswahl sprang auf die erste Zeile | Auswahl bleibt, Schließen verwirft späte Antworten |
| Einstellungsdatei beim Start gesperrt oder beschädigt | wurde mit Standardwerten überschrieben | gesperrt: eine Sekunde warten, dann nicht speichern. Beschädigt: Kopie `settings.json.broken` |
| Bildschirmwechsel mit mehreren Signalen | konnte den Taskleisten-Ersatz ausschalten | nur zeitlich getrennte Versuche zählen |

Weiter behoben: eine einzelne OBS-Aktion zur Zeit, Empfangsordner nur auf lokalen Laufwerken, Sprachwechsel bricht einen laufenden Update-Download sauber ab, Fehler beim Beenden halten den Neustart nicht auf, ein langsames Programm hält die Suche nach den Fensterknöpfen höchstens rund eine Viertelsekunde auf.

**Entscheidung:** `WindowSuction` merkt sich je Fenster die zuletzt gewünschte Richtung und dreht nach dem Ende der Bewegung um. **Alternative:** mitten im Flug umkehren. Zurückgestellt, weil das Fenster dabei schon minimiert ist und Windows es erst wieder zeichnen muss.

**Prüfung:** Am PC mit dem Build dieser Version. Zwei und drei Klicks auf ein maximiertes Fenster im Abstand von 80 bis 600 ms: zehn von zehn Fällen enden wie zuletzt geklickt, das Fenster bleibt maximiert. Ein, drei und zehn Klicks auf den Explorer: jeweils genau ein sichtbares Fenster. 124 zufällige Wechsel bei sechs Fenstern, 40-mal Start, 80 Klicks in der Menüleiste, 60-mal Island, 40 Fenster auf und zu: kein Absturz, kein hängendes Fenster, längste Antwort 42 ms. Klick auf ein gerade beendetes Fenster: Einstellungen bleiben zu. Kernprüfungen 111 von 111, neu darin gesperrte und beschädigte Einstellungsdatei. `--desktop-smooth` meldet beim ersten Öffnen von Start in manchen Läufen einen Wert knapp über seiner Grenze. Im Vergleich mit 0.33.2 sind die Messwerte gleich, es ist die weiche Einblendung des Glases. Nur gelesen und nicht nachgestellt: abgelehnte Administratorfrage, Doppelklick auf den Pfeil im Infobereich, Bildschirmwechsel mit mehreren Signalen.

**Offen:** Der Aufgaben-Editor speichert bei jedem Buchstaben. `WindowTracker` liest bei vielen Fenstern jeden Prozess neu, gemessen ist kein spürbarer Nachteil.
