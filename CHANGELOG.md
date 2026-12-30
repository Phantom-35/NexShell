# Changelog

## 0.36.15 · Updates

- Die Einstellungen zeigen alle Änderungen direkt mit Überschriften und Listen. Lange Versionshinweise bleiben vollständig.
- Version, Datum, Größe und Download stehen über den Änderungen. Der Nutzungshinweis folgt darunter.

## 0.36.14 · Island und Menüs

- Die kompakte Island bereitet Navigation und Tagesansicht im Leerlauf vor, damit sie beim ersten Öffnen schneller reagiert.
- Nach mehreren schnellen Eingaben bleibt die unterste Zeile der Tagesansicht vollständig lesbar.
- Mit Live-Glas blendet sich das kurze Dock-Menü früher ein. Beim Wechsel in der Menüleiste verschwindet das Glas des alten Menüs zusammen mit dessen Inhalt.

## 0.36.13 · Fensterbewegung und Schnellsteuerung

- Beim Verschieben eines Fensters folgt das Live-Glas seiner Position. Die Fensterknöpfe bewegen sich mit, ohne den Titel erneut auszulesen.
- Die Bluetooth-Seite behält beim Laden die Höhe der Übersicht. Klassische und Bluetooth-LE-Geräte werden parallel abgefragt.
- Die Schnellsteuerung liest in der Übersicht nur den Namen der aktuellen Audioausgabe.
- Sobald ein USB-Gerät angeschlossen ist, verschwindet die Meldung über die leere Geräteliste.

## 0.36.12 · Start und Glas

- Start behält beim Schließen am selben Dock die vorbereiteten App-Kacheln. Das spart beim nächsten Öffnen Zeit und Speicherzuweisungen.
- Beim Zurückgeben des Tastaturfokus bleiben die Glasflächen mit dem Dock zusammen.
- Unsichtbare Glasflächen überspringen unnötige Berechnungen. Bei der statischen Linse blendet die Menüleiste den Inhalt früher ein.

## 0.36.11 · Fenster und Menüs

- Ein zweiter Klick während der Fensteranimation kehrt die Bewegung direkt um. Das Bild folgt bewegten Dock-Kacheln genauer.
- Start bereitet die erste Ansicht im Leerlauf vor und spart eine doppelte Filterung.
- Die Menüleiste verwendet die Zeilen des Logo-Menüs erneut. Menüs und Suche sparen bei gleicher Skalierung eine Messung.
- Die Schnellsteuerung baut zuerst ihre Oberfläche auf und fragt anschließend die verbundenen Geräte ab.

## 0.36.10 · Flüssigere Island

- Die geschlossene Island bereitet das Glas für die offene Ansicht vor.
- Die Höhe folgt beim Öffnen früher der Breite. Die Unschärfe und die Brechung am Rand bleiben erhalten.
- Das Dock richtet sein Glas beim Fokuswechsel direkt wieder aus. Kurze Menüs blenden ihren Hintergrund früher ein.

## 0.36.9 · Start und Glas

- Start erscheint beim ersten Öffnen früher. Die Suche entfernt Treffer auch dann, wenn das zugehörige Programm nur über ein offenes Fenster bekannt war.
- Beim Wechsel zwischen Menüs der oberen Leiste erscheinen Text und Glas zusammen.
- Das Glas berechnet die Helligkeit schneller und überspringt überholte Größen beim Verkleinern der Island. Nach einem Grafikfehler greift es nicht mehr auf bereits freigegebene Bilder zu.

## 0.36.8 · Menüs im Dock

- Untermenüs und die Menüs im Dock erscheinen gleich in den Farben ihres Hintergrunds statt zuerst grau.
- Esc schließt jetzt auch die Rechtsklick-Menüs im Dock. Vorher blieben sie stehen.
- Wird die Island beim Seitenwechsel kleiner, blitzt unten kein heller Streifen mehr auf.

## 0.36.7 · Ruhiger Seitenwechsel

- Wechselt die Island die Seite, schimmern keine verschmierten Textzeilen aus dem Fenster dahinter mehr durch.
- Auf der Seite „Leistung“ hat jeder Wert von Anfang an seinen Platz. Vorher sprangen vier Werte erst nach der ersten Messung hinein.

## 0.36.6 · Saubere Übergänge in Menüs und Island

- Menüs in der Leiste erscheinen gleich in den Farben ihres Hintergrunds statt zuerst dunkelgrau.
- Wächst die Island beim Seitenwechsel, bleibt die alte Unterkante nicht mehr als heller Streifen stehen.
- Text aus Fenstern dahinter macht keine hellen Flecken mehr im Glasrand.

## 0.36.5 · Island ohne sichtbaren Übergang

- Beim Öffnen der Island passen Unschärfe und Tönung jetzt vom ersten Bild an genau zum fertigen Glas. Vorher war der obere Teil zuerst weicher und dunkler.

## 0.36.4 · Island öffnet gleich in Glas

- Die Island zeigt beim Öffnen vom ersten Bild an die Farben, die hinter ihr liegen. Vorher war sie zuerst einfarbig dunkel, und das Glas kam erst danach dazu.

## 0.36.3 · Island ohne Umspringen

- Das Glas der Island springt beim Öffnen nicht mehr um. Sie zeigt sofort den endgültigen Effekt statt zuerst einen helleren.

## 0.36.2 · Glas und Tastatur bleiben zuverlässig

- Das Glas schaltet sich nach einzelnen Fehlern nicht mehr bis zum Neustart ab. Schließt sich ein Fenster im falschen Moment, betrifft das nur das Glas darüber, und es versucht es kurz danach wieder.
- Suche, Kontrollzentrum und Menüs bekommen die Tastatur auch dann, wenn vorher die Mitteilungszentrale offen war. Sie schließt sich jetzt wie bei der Windows-Taskleiste, und Esc schließt das Menü zuverlässig.
- Fast unsichtbare Vollbild-Fenster anderer Programme, etwa Einblendungen, machen das Glas nicht mehr dunkel.

## 0.36.1 · Saubere Übergänge über Fenstern

- Die Island klappt über hellen Fenstern als eine Form auf. Vorher war daneben kurz eine zweite, graue Fläche zu sehen.
- Startmenü, Suche und Kontrollzentrum erscheinen zusammen mit ihrem Inhalt statt zuerst als graue Fläche.
- Schrift aus einem Fenster steht nicht mehr gespiegelt und scharf im Rand des Docks.
- Die Unterkante der Menüleiste ist sauber. Dort schien eine Zeile des Hintergrundbilds durch.

## 0.36.0 · Glas zeigt, was darunter liegt

- Das Glas zeigt jetzt von Haus aus, was wirklich darunter liegt. Über einem Programm bricht es dieses Programm und nicht mehr das Hintergrundbild.
- NexShell liest dafür laufend die Fenster unter sichtbaren Glasflächen mit. Die Bilder bleiben auf deinem PC und werden nie gespeichert oder verschickt. Geschützte Fenster werden nicht gelesen.
- Das Update schaltet das einmal ein. Ausschalten: **Einstellungen → Design → Glas zeigt, was wirklich darunter liegt**. Danach bleibt es aus.
- Beim Öffnen blitzt über Programmen kein Hintergrundbild mehr auf.
- Menüzeilen bleiben auch über einer hellen Titelleiste lesbar.

## 0.35.3 · Ruhiges Suchfeld

- Das Suchfeld ist weicher und nimmt die Farben seiner Umgebung an. Auf hellen Hintergründen wirkt es nicht mehr mattgrau.
- Muster und Schrift im Hintergrundbild stören die Eingabe nicht mehr.

## 0.35.2 · Durchgehend Glas

- Beim Seitenwechsel in der Island und im Kontrollzentrum bleibt das Glas durchgehend klar. Vorher erschien kurz eine graue oder schwarze Fläche.
- Die Namen über den Symbolen im Dock sind jetzt auch aus weichem Glas.
- Klappt die Island zu, verschwindet eine offene Beschriftung sofort mit.

## 0.35.1 · Ruhige Island

- Die geschlossene Island sieht wieder ruhig und dunkel aus wie vor 0.34.0.
- Klappst du die Island auf, ist das Glas sofort da. Vorher blieb sie gut eine halbe Sekunde schwarz.
- Beschriftungen beim Darüberfahren sind wieder weiches Glas und zeigen nicht mehr das scharfe Hintergrundbild.
- Der Rand von Menüs biegt das Bild weicher, ohne harte Streifen.

## 0.35.0 · Glas mit Durchblick

- Neuer Schalter **Einstellungen → Design → Glas zeigt, was wirklich darunter liegt**, von Anfang an aus. Damit biegt das Glas auch Programme und bewegte Hintergründe, zum Beispiel von Wallpaper Engine.
- NexShell nimmt dafür nur die Fenster auf, die unter dem Glas liegen. Die Bilder bleiben im Arbeitsspeicher und auf der Grafikkarte und werden nie gespeichert oder verschickt. Fenster, die Aufnahmen verbieten, bleiben ausgenommen.
- Ohne Bewegung unter dem Glas ruht die Aufnahme, im Energiesparmodus ist sie aus.

## 0.34.0 · Echtes Liquid Glass

- Dock, Menüleiste, Island, Startmenü und Menüs sind klares Glas statt grauem Milchglas, auch im dunklen Modus. Die Farben deines Hintergrundbilds bleiben erhalten und biegen sich an den Rändern wie in einer Linse.
- Liegt ein Programm unter dem Glas, scheint es weich durch. Lichtkante und Farben bleiben.
- Dir gefällt das Milchglas besser? **Einstellungen → Design → Klares Liquid Glass statt Milchglas** ausschalten, dann sieht alles wieder aus wie vorher.

## 0.33.12 · Weiches Zurückholen

- Holst du ein Fenster aus dem Dock zurück, verschwindet es am Ende der Bewegung nicht mehr kurz. Das gilt für alle Programme, deren Fenster sich aufnehmen lassen.
- NexShell hält dafür das letzte Bild des Fensters weniger als eine halbe Sekunde im Arbeitsspeicher fest. Es wird nie gespeichert oder verschickt.
- Maximierte Fenster springen beim Minimieren und Zurückholen nicht mehr um einige Pixel.

## 0.33.11 · Menüleiste gibt ihren Platz zurück

- Schaltest du die Menüleiste oben aus, bleibt dort kein leerer Streifen mehr. Vorher begannen maximierte Fenster weiter darunter.
- Desktop-Symbole behalten beim Ein- und Ausschalten der Menüleiste ihre Anordnung und ihre Abstände.

## 0.33.10 · Ruhige Fensterknöpfe

- Neben den drei Punkten blitzt das rote X von Windows nicht mehr auf, zum Beispiel im Explorer.
- Schließt du ein Fenster mit dem roten Punkt, dem Dock oder der Menüleiste, erscheinen dabei nicht mehr kurz die Windows-Knöpfe.

## 0.33.9 · Desktop-Symbole bleiben, wo sie sind

- Schaltest du das Dock auf einem weiteren Bildschirm ein oder aus, behalten die Desktop-Symbole Platz und Abstand. Bisher ordnete Windows sie neu, manchmal sogar auf dem anderen Bildschirm.
- Die Update-Suche bietet die Version, die schon installiert ist, nicht mehr an. In 0.33.8 kam dabei eine Meldung über eine ungültige Prüfsumme, obwohl das Paket in Ordnung war.

## 0.33.8 · Aktuelle Version auf GitHub

- Die neueste Version steht auf GitHub jetzt als aktuelle Version, nicht mehr als Vorabversion. NexShell bleibt trotzdem in Arbeit.
- README, Setup und Einstellungen sagen deutlich, dass die Nutzung auf eigene Gefahr geschieht.

## 0.33.7 · Titelzeilen bleiben erreichbar · Beta

- Die NexShell-Einstellungen passen sich kleinen Bildschirmen an. Auf Laptops lag die Titelzeile mit den drei Punkten sonst unter der Menüleiste.
- Auch Fenster anderer Programme rutschen unter der Leiste hervor, wenn sie sich darunter öffnen oder dort abgelegt werden. [Fenster unter der Leiste](docs/MENU_BAR.md#fenster-unter-der-leiste)
- Phone Connect: Im eigenen WLAN gibst du das Trackpad nach dem Verbinden mit einem eigenen Klick am PC frei. [Sicherheit](docs/PHONE_CONNECT_SECURITY.md)

## 0.33.6 · Sicherheitsdurchsicht · Beta

- NexShell startet Explorer und Task-Manager nur noch aus dem Windows-Ordner. Eine gleichnamige Datei, etwa in Downloads, kommt nicht mehr zum Zug.
- Updates ohne gültige NexShell-Signatur lassen sich nicht mehr herunterladen.
- Ein fremder Kalender mit übertrieben vielen Wiederholungen lastet den PC nicht mehr aus.
- Die Suche zeigt für Links ein eigenes Symbol und lädt keines nach.
- Phone Connect: Ein einzelnes Gerät kann nicht mehr alle Verbindungen belegen. Scrollen vom Handy wirkt nicht auf NexShell selbst. [Durchsicht](docs/SECURITY_AUDIT.md)

## 0.33.5 · Ruhiger Autostart, gründliche Deinstallation · Beta

- NexShell legt für den Autostart keine zusätzliche Windows-Aufgabe mehr an. Eine vorhandene verschwindet beim nächsten Start. Wer es schneller mag, schaltet unter Einstellungen → System **Schneller starten** ein. [Autostart](docs/INTERACTION_STABILITY.md#autostart)
- Die Deinstallation räumt auch dann auf, wenn ein Virenscanner NexShell.exe schon gesperrt oder entfernt hat. [Entfernen](docs/INSTALLER.md#entfernen)

## 0.33.4 · Taskleiste kommt immer zurück · Beta

- Ist die Sicherungsdatei für die Windows-Taskleiste beschädigt, zum Beispiel nach einem Stromausfall, holt NexShell die Taskleiste trotzdem zurück. Der Taskleisten-Ersatz bleibt nicht mehr gesperrt. [Beschädigtes Protokoll](docs/TASKBAR.md#beschädigtes-rückgabeprotokoll)

## 0.33.3 · Schnelles Klicken · Beta

- Schnelles Klicken im Dock verliert keinen Klick mehr: Wer ein Fenster minimiert und sofort noch einmal klickt, bekommt es zurück. [Schnelles Klicken](docs/INTERACTION_STABILITY.md#schnelles-klicken-ab-0333)
- Ungeduldiges Klicken beim Start einer App minimiert das neue Fenster nicht mehr und startet sie nicht doppelt.
- Ein Klick auf ein Fenster, das gerade verschwunden ist, öffnet nicht mehr die Einstellungen.
- Ein Doppelklick auf Löschen überspringt die Rückfrage nicht mehr.
- Die Suche behält deine Auswahl, wenn Dateien etwas später dazukommen.
- Ist die Einstellungsdatei beim Start gesperrt, wird sie nicht mehr überschrieben. Eine beschädigte bleibt als Kopie erhalten.

## 0.33.2 · Flüssige Island · Beta

- Die Island öffnet und schließt flüssiger. Sie bekommt ihren Takt jetzt vom Bildschirm statt von einem groben Windows-Zeitgeber. [Messung](docs/INTERACTION_STABILITY.md#island-im-takt-des-bildschirms)
- Beim ersten Öffnen von Start erscheint kein leerer Kasten mehr, bevor die Apps zu sehen sind.

## 0.33.1 · Saubere Deinstallation · Beta

- NexShell lässt sich direkt in der App entfernen: Einstellungen → System → Deinstallieren. [Installieren und entfernen](docs/INSTALLER.md#entfernen)
- Die Deinstallation schließt ein laufendes NexShell selbst. Bisher brach sie ab und verwies auf den Infobereich, den der Taskleisten-Ersatz ausblendet.
- Heruntergeladene Updates, Zwischenspeicher, Protokolle, Autostart und die Firewall-Freigabe für Phone Connect verschwinden mit. Einstellungen und Notizen nur nach deinem Ja.

## 0.33.0 · Tempo und Stabilität · Beta

- Mit eingeschaltetem Autostart kommt NexShell direkt nach der Anmeldung. Bisher ließ Windows es warten, bis es die übrigen Autostart-Programme an der Reihe hatte. [Autostart](docs/INTERACTION_STABILITY.md#autostart)
- Das Dock auf dem zweiten Bildschirm kehrt an den unteren Rand zurück, wenn Windows es verschiebt, zum Beispiel nach dem Aus- und Einschalten der Bildschirme. [Mehrere Bildschirme](docs/INTERACTION_STABILITY.md#dock-auf-mehreren-bildschirmen)
- Minimieren und Zurückholen läuft mit jedem Bild des Bildschirms statt mit etwa jedem zweiten und beginnt schneller. [Einsaugen](docs/WINDOW_SUCTION.md)
- Beim Minimieren fliegt seltener ein schwarzes statt des echten Fensterbilds ins Dock.
- Die farbigen Punkte bleiben beim Minimieren und Zurückholen sichtbar. Bei bekannten Programmen stehen sie sofort beim Öffnen. [Fensterknöpfe](docs/WINDOW_BUTTONS.md)

## 0.32.0 · Neues Startmenü und Suche · Beta

- Neue Suche in der Bildschirmmitte für Apps, Dateien und Ordner: Alt + Leertaste oder die Lupe in der Menüleiste. Strg + Enter zeigt eine Datei im Ordner. [Suche](docs/SEARCH.md)
- Start ist neu gestaltet: Suche, Filter und Menü stehen in einer Zeile, darunter nur noch Apps mit größeren Symbolen und mehr Platz für die Namen. [Startmenü](docs/INTELLIGENT_LAUNCHER.md#neugestaltung-in-0320)
- Mit Menüleiste gibt es Herunterfahren und Abmelden nur noch im NexShell-Menü oben links. Ohne Menüleiste bleibt der Ein-/Aus-Knopf in Start.
- Die Rückfrage vor Herunterfahren, Neustart, Abmelden und sofortigem Beenden steht groß in der Bildschirmmitte und zeigt, welche Programme geschlossen werden. [Menüleiste](docs/MENU_BAR.md#rückfrage-in-0320)
- Ausgeblendete Apps stehen im Menü von Start statt als eigener Filter.

## 0.31.1 · Gaming-Anzeige und Stabilität · Beta

- Im Gaming-Modus steht die ruhende Island sauber in einer Zeile. Nichts ist abgeschnitten oder umgebrochen, und fehlende Werte wie FPS ohne Messquelle nehmen keinen Platz weg. [Hardware-Monitoring](docs/HARDWARE_MONITORING.md#anzeige-in-der-ruhenden-island)
- Offene NexShell-Einstellungen stehen als Symbol im Dock, solange sie offen sind. [Smart Dock](docs/SMART_DOCK.md#einstellungen-im-dock)
- Ein einzelner unerwarteter Fehler beendet NexShell nicht mehr. Häufen sich Fehler, startet NexShell von selbst neu. [Stabilität](docs/INTERACTION_STABILITY.md#stabilität-ab-0311)
- Menüleiste, Musik, Bluetooth, Download-Hinweise, Glas und FPS-Messung kommen nach Störungen von Windows selbst zurück.
- Ein hängendes Programm hält weder die Zwischenablage noch den Start anderer Apps auf.

## 0.31.0 · Neue Übersicht in der Island · Beta

- Der Tab „Heute“ ist neu gestaltet. Oben steht groß, wie warm es ist, daneben die nächsten fünf Stunden. Ohne Menüleiste steht dort die Uhr mit den nächsten drei Stunden. [Island im Alltag](docs/ISLAND_DAY.md)
- Die Eingabe für Aufgaben und Timer ist die letzte Zeile der Liste statt eines grauen Felds.
- Fokus und Zocken sind zwei schmale Knöpfe statt zweier großer Kästen.

## 0.30.3 · Zuverlässigere App-Liste · Beta

- Apps starten direkt nach dem Öffnen von Start ohne Warten. Das Suchen nach neuen Programmen läuft jetzt getrennt davon. [Startmenü](docs/INTELLIGENT_LAUNCHER.md)
- „Aktualisieren“ in Start wirkt immer, auch während NexShell gerade nach neuen Programmen sucht.
- Eine alte Fehlermeldung über nicht geladene Apps verschwindet, sobald das Lesen wieder klappt.
- Deinstallierer mit der Datei `uninst.exe` stehen nicht mehr zwischen den Programmen.

## 0.30.2 · Fehlersuche und aufgeräumte Schnelleinstellungen · Beta

- Aufgaben gehen nicht mehr verloren, wenn Erinnerungen ausgeschaltet sind. Vorher konnte die erste neue Aufgabe nach einem Neustart die gespeicherte Liste überschreiben. [Produktivität](docs/PRODUCTIVITY.md)
- Passt eine Aufgabe nicht mehr in die Liste, bleibt der Text stehen und der Grund erscheint. Erledigte Aufgaben lassen sich alle sehen und auf einmal löschen.
- Neu installierte und entfernte Apps erscheinen beim nächsten Öffnen von Start ohne Neustart. [Startmenü](docs/INTELLIGENT_LAUNCHER.md)
- Programme, die „Uninstaller“ heißen, stehen wieder in Start.
- Schnelleinstellungen: keine abgeschnittenen Texte, Flugmodus und Nachtmodus öffnen direkt die Windows-Einstellung, einheitliche Namen. [Control Center](docs/NATIVE_CONTROL_CENTER.md)
- Kleinere Fehler in Weltuhr, Wettersuche und bei Notiz-Favoriten behoben.

## 0.30.1 · Island am Bildschirmrand, keine Musik im Dock · Beta

- Mit eingeschalteter Menüleiste sitzt die Island jetzt bündig am oberen Bildschirmrand, oben gerade und unten rund. Vorher hatte sie oben einen Spalt und ragte bei größeren Einstellungen unten über die Leiste. [Menüleiste](docs/MENU_BAR.md)
- Im Dock erscheint bei Musik keine eigene Kachel mehr. Musik steht in der Island und in den Schnelleinstellungen. [Smart Dock](docs/SMART_DOCK.md)
- Die Zahl der Dateien in der Ablage zeigt die Island mit einem klaren Ordnersymbol statt eines pixeligen Pfeils.

## 0.30.0 · Neue Island, Startmenü ohne Doppelte, schärferes Dock · Beta

- Die Island ist von Grund auf neu aufgebaut. Oben stehen feste Tabs: Heute, Musik, Planen, Notizen, Ablage, Uhr, Handy und System. Verwandte Seiten liegen nebeneinander, jede Seite ist gleich breit, nichts springt mehr seitlich. [Aufbau der Island](docs/ISLAND_REWORK.md)
- Alle Unterseiten sind neu gestaltet, ohne Kästen in Kästen: Wetter mit Stunden und Tagen, Kalender nach Tagen, Timer als Ring, Notizen mit großem Editor, Leistung mit klickbaren Werten.
- Aufgaben speichern sofort und verstehen „Freitag 15 Uhr“. Ein Klick in der Zwischenablage kopiert, Dateien lassen sich aus der Ablage ziehen. Löschen fragt an Ort und Stelle nach.
- Fehler behoben: Der Pfeil oben rechts schließt die Island jetzt immer. Vorher hielt er sie manchmal offen.
- Startmenü: Jede App steht nur noch einmal da. Zusammengehörige Apps wie Git liegen in einem Ordner, Hilfen und Deinstallierer findet nur die Suche. [Startmenü](docs/INTELLIGENT_LAUNCHER.md)
- Neue Filter Programme, Spiele und Windows-Tools. Apps lassen sich per Rechtsklick ausblenden und wieder anzeigen.
- App-Symbole werden gespeichert und stehen beim Öffnen sofort da.
- Einstellungen: Apps hinzufügen zeigt eine eigene Liste mit Plus und Haken. Das Startmenü öffnet sich dabei nicht mehr, und keine App startet. [Einstellungen](docs/SETTINGS_REDESIGN.md)
- Trackpad am Handy: deutlich weniger Verzögerung, kein Ruckeln bei schnellen Bewegungen. Tippen klickt, zwei Finger scrollen oder klicken rechts, zweimal tippen und halten zieht. [Phone Connect](docs/PHONE_CONNECT.md)
- Minimieren: Das Fenster wird geglättet verkleinert und landet genau in seiner Kachel neben dem Papierkorb. Vorher kam es zu groß an und sprang. Wartende Kacheln verschwinden nicht mehr kurz. [Einsaugeffekt](docs/WINDOW_SUCTION.md)
- Minimierte Fenster zeigen beim Überfahren dieselbe Vorschau wie laufende Apps.
- Neues Namensschild über den Dock-Symbolen, mittig und mit kleiner Spitze. [Smart Dock](docs/SMART_DOCK.md)

## 0.29.0 · Phone Connect im eigenen WLAN · Beta

- Fehler behoben: Klicks kamen in WhatsApp und anderen Programmen nicht an. Über dem Dock lag eine unsichtbare Glasfläche, die Klicks abfing. Sie lässt jetzt jeden Klick durch. [Material](docs/LIQUID_GLASS_RENDERER.md#klicks)
- Fehler behoben: Die beiden Enden des Docks wackelten beim Darüberfahren. Sie stehen jetzt fest, nur die Symbole bewegen sich. [Dock](docs/WINDOW_SUCTION.md#vergrößerung)
- Phone Connect braucht kein Tailscale mehr. PC und Handy müssen nur im selben WLAN sein: QR-Code scannen, Code vergleichen, bestätigen. Kein Konto, keine App, keine Browserwarnung. [Phone Connect](docs/PHONE_CONNECT.md)
- Der QR-Code enthält einen Schlüssel, der nur für diese Kopplung gilt. Damit ist alles verschlüsselt, was zwischen Handy und PC läuft. [Sicherheitsmodell](docs/PHONE_CONNECT_SECURITY.md)
- Beim ersten Mal richtet **Zugriff erlauben** die nötige Firewall-Regel ein. Sie gilt nur für NexShell und nur für Geräte im eigenen Netz.
- Klappt auch, wenn Windows das Heimnetz als „Öffentlich“ führt.
- Tailscale bleibt für unterwegs: **Von unterwegs mit Tailscale**.
- Der QR-Code ist schärfer und steht neben der Anleitung. Fehlt ein Schritt, zeigt die Island nur diesen Schritt.

## 0.28.1 · Hinweise ohne Überlappen · Beta

- Fehler behoben: Beim Ändern der Lautstärke lag das Wort „Systemlautstärke“ über dem Pegelbalken. Jeder Hinweis in der Island ist jetzt so breit wie sein Inhalt, lange Namen enden mit Punkten. [Dynamic Island](docs/DYNAMIC_NOTCH.md)
- Die Island bleibt ruhig stehen, während sich die Lautstärke ändert, auch bei 100 % und stumm.
- Fehler behoben: Verschwand ein Hinweis, blieb kurz ein größerer Glasrand hinter der Island stehen.
- Fehler behoben: Beim Öffnen lag die untere Symbolreihe kurz über den Modus-Kacheln, beim Schließen die Uhr über altem Text.
- Der Text eines Hinweises steht sofort an seinem Platz und blendet ein, statt beim Aufgehen zu wandern und abgekürzt zu werden.

## 0.28.0 · Flüssig, scharf und aufgeräumt · Beta

- Einsaugen läuft im Takt des Bildschirms, mit feineren Kanten. Das Fenster zerreißt nicht mehr, und am Ziel gibt es keine Lücke mehr, bevor das kleine Bild im Dock erscheint. Das Dock macht weich Platz. [Einsaugeffekt](docs/WINDOW_SUCTION.md)
- Fehler behoben: Beim Öffnen eines Menüs blitzte kurz das vorherige auf, und das ganze Dock sprang für ein Bild nach oben. [Menüleiste](docs/MENU_BAR.md#bewegung)
- Start und Schnelleinstellungen blenden weich ein und aus, Glas und Inhalt zusammen. Start steht beim zweiten Öffnen deutlich schneller.
- Akku, WLAN, Lautstärke, USB und Netzwerk sind neu gezeichnet und liegen bei jeder Skalierung auf ganzen Bildpunkten. Der Akku zeigt seinen echten Stand.
- Einstellungen: rund ein Drittel der Bedienelemente entfällt, die Island hat nur noch eine Seite, alles hat mehr Luft. Bisherige Werte bleiben gültig. [Einstellungen](docs/SETTINGS_REDESIGN.md)

## 0.27.0 · Eine Island für den Alltag · Beta

- Die Island zeigt in Ruhe, was gerade zählt: den nächsten Termin, heute fällige Aufgaben oder das Wetter. In der Menüleiste war sie bisher leer. [Island im Alltag](docs/ISLAND_DAY.md)
- Geöffnet steht dort der Tag: Wetter, Termine und Aufgaben, die sich direkt abhaken lassen. Eine zweite große Uhr neben der Menüleiste entfällt.
- Eine Zeile zum Tippen: „10 min Pizza“ startet einen Timer, „morgen 15 Uhr Zahnarzt“ wird eine Erinnerung, alles andere eine Aufgabe.
- Kalender von Google, Outlook oder iCloud lassen sich mit ihrer iCal-Adresse verbinden. Die Adresse liegt verschlüsselt auf dem PC. [Widgets](docs/WIDGETS.md)
- Wetter und Termine bleiben von selbst aktuell, vorher luden sie nur in ihrer eigenen Ansicht.
- Timer und Erinnerungen nennen ihren Namen und geben einen Ton. Vorher stand dort nur „1 Erinnerung“.
- Fertige Downloads erscheinen als Hinweis und führen in den Ordner. Abschaltbar unter Dynamic Island.
- Pausierte Musik verschwindet nach drei Minuten aus der ruhenden Island.

## 0.26.0 · Fensterknöpfe in mehr Programmen und ruhigere Hover-Effekte · Beta

- Fehler behoben: Startete ein Programm im falschen Moment, verschwanden die farbigen Fensterknöpfe in allen Programmen bis zum Neustart von NexShell. [Fensterknöpfe](docs/WINDOW_BUTTONS.md)
- Die Knöpfe erscheinen jetzt auch in PowerPoint und liegen in Spotify auf der richtigen Höhe, statt die alten Knöpfe hervorschauen zu lassen.
- Die Island in der Menüleiste ist höher und so breit wie ihr Inhalt. Die Leiste wächst dafür von 34 auf 38 Punkte. [Menüleiste](docs/MENU_BAR.md)
- WLAN und Bluetooth heben in den Schnelleinstellungen die ganze Kachel hervor, statt ein Feld im Feld zu zeigen.
- Symbole im Dock bleiben nicht mehr groß stehen, wenn der Zeiger schon weg ist. Beim Start eines Programms bleibt sein Symbol groß und hüpft, solange der Zeiger auf ihm liegt.

## 0.25.0 · Einheitliche Symbole und helleres Glas · Beta

- Alle Programme stehen in Dock, Start und Suche auf derselben abgerundeten Kachel. Volle Symbole füllen sie aus, andere bekommen eine helle Platte, weiße Zeichen eine dunkle. Abschaltbar unter Smart Dock. [Einsaugeffekt und Dock](docs/WINDOW_SUCTION.md)
- Fehler behoben: Beim Darüberfahren schnitt das Dock Start, Papierkorb und andere Symbole ab, sobald seine Größe nicht genau 100 % war.
- Dunkles Glas ist heller und farbiger statt rauchig. Der Rand fängt Licht an zwei Ecken, statt überall gleich zu leuchten. [Liquid Glass](docs/LIQUID_GLASS_DESIGN.md)
- Minimierte Fenster im Dock haben eine feine helle Kante und wirken nicht mehr wie schwarze Löcher.

## 0.24.0 · Großer Durchgang durch alle Ecken · Beta

**Aussehen**

- Ein Blau überall: Auswahl, Fortschritt, Fokusrahmen und Regler. Ausgeschaltete Schalter haben auf jedem Glas einen weißen Knopf auf grauer Bahn.
- Auswahlreihen in der Island sind Segmente statt unterstrichener Wörter. „Zurück“ ist überall derselbe Winkel.
- Weniger Leere und Doppeltes: kein zweiter Titel unter dem ersten, keine Reihen aus Strichen ohne Messwerte, keine Knöpfe ohne Wirkung bei Wetter und Kalender.
- Einstellungen: Seiten springen beim Wechsel nicht mehr zur Seite, die Symbole der schmalen Seitenleiste sind nicht mehr abgeschnitten, ein Schalter statt zwei für Animationen.

**Bedienung**

- Menüs: Links und Rechts wechseln zum Nachbarmenü, Buchstaben springen zur passenden Zeile, lange Listen lassen sich scrollen. Eine gehaltene Eingabetaste beantwortet keine Rückfrage mehr. [Menüleiste](docs/MENU_BAR.md)
- Start: Herunterfahren und Neustart fragen nach, laufende Programme kommen nach vorn, die Suche findet immer alle Programme. [NexShell Start](docs/INTELLIGENT_LAUNCHER.md)
- Modi überstehen Sperren und Standby. [Modi](docs/MODES.md)
- Die Update-Suche findet Betas ohne Zusatzschalter. [Updates](docs/UPDATE_SYSTEM.md)
- Mikrofon umschalten liegt jetzt auf Strg+Alt+Umschalt+M. Vorher blockierte es auf deutschen Tastaturen das µ.

**Fehler behoben**

- Das Dock erschien über einem Vollbildvideo, sobald ein anderer Bildschirm den Fokus bekam.
- Das Einsaugen zielte bei mehreren Docks auf den falschen Bildschirm.
- Die Wiedergabetaste im Dock erschien und verschwand nicht mit der Musik. Der Papierkorb zeigt seinen Füllstand sofort.
- Ein Vollbildfenster sprang beim Ziehen vom Zeiger weg oder landete nach dem Abziehen eines Bildschirms im Nichts.
- „Bis zum Dock füllen“ aus dem Vollbild, Ziehen aus dem grünen Punkt und Fensterpunkte an sehr kleinen Fenstern.
- Ein Modul, das aus der Einrichtung eines Modus geöffnet wurde, zeigte dessen Titel und Größe.
- Ungespeicherte Profiländerungen und zugeordnete Aufgaben gingen verloren.
- Schnelle Helligkeitsänderungen gingen verloren.
- Weitere kleine Fehler bei Schatten, Fokus, Uhrkorrektur, beschädigter Timer-Datei und Autostart.

## 0.23.0 · Neue Schrift und ein klares Blau · Beta

- Inter ersetzt Instrument Sans in allen Oberflächen. Große Uhren und Titel verwenden den engeren Schnitt Inter Display. [Designsystem](docs/DESIGN_SYSTEM.md)
- Menüs in Leiste, Start, Dock und am grünen Fensterpunkt: Die Zeile unter dem Zeiger wird blau mit weißer Schrift. Menüs unter der Leiste sind enger und haben Rand und Schatten.
- Ein Blau für alles Eingeschaltete und Ausgewählte. Wer die Akzentquelle Windows wählt, bekommt überall die Windows-Farbe.
- Einstellungen: farbige Symbole in der Seitenleiste, die gewählte Seite ist blau hinterlegt.
- Schnellsteuerung: ein gemeinsames Glas-Panel hinter allen Bausteinen, gefüllte Musiktasten, Regler in Blau auf hellem und Weiß auf dunklem Glas. [Control Center](docs/NATIVE_CONTROL_CENTER.md)
- Weichere Schrift: Buchstaben werden aus ihren Umrissen gezeichnet, ohne harte Stufen, in ruhigerer Grundstärke.
- NexShell-Menü in der Reihenfolge des Mac. „Zuletzt benutzt“ öffnet sich daneben, Neustart, Herunterfahren und Abmelden fragen vorher nach. [Menüleiste](docs/MENU_BAR.md)

## 0.22.0 · Klares Glas, neue Schnellsteuerung, Start und Menüleiste · Beta

- Ruhigeres, neutraleres Glas in allen Oberflächen. Harte Farbflächen hinter dem Glas laufen weich ineinander. [Liquid Glass](docs/LIQUID_GLASS_DESIGN.md)
- Schnellsteuerung aus einzelnen schwebenden Bausteinen: WLAN, Bluetooth, Fokus, Musik, Helligkeit, Ton. Ein Baustein wächst beim Öffnen an Ort und Stelle zu seiner Seite. [Control Center](docs/NATIVE_CONTROL_CENTER.md)
- Neu in der Schnellsteuerung: Fokus ein- und ausschalten, laufende Musik mit Cover steuern.
- Start als ein großes App-Raster mit gleich großen Symbolen. Oben die Suche, darunter Gruppen wie Arbeit, Spiele, Medien und Internet, die NexShell lokal am Programm erkennt. [NexShell Start](docs/INTELLIGENT_LAUNCHER.md)
- Kleine Programmsymbole mit leerem Rahmen erscheinen in voller Größe.
- Menüleiste oben, einschaltbar unter Smart Dock und im Tray-Menü: NexShell-Menü mit Neustart und Herunterfahren, aktives Programm, Fensterbefehle, Status und Uhr. Die Island sitzt in der Mitte. [Menüleiste](docs/MENU_BAR.md)

## 0.21.0 · Einsaugeffekt und schlankes Dock · Beta

- Fenster fließen beim Minimieren über den gelben Punkt oder das Dock in das Dock hinein und beim Klick wieder heraus. [Einsaugeffekt und Dock](docs/WINDOW_SUCTION.md)
- Minimierte Fenster liegen als kleine Bilder rechts im Dock, daneben der Papierkorb.
- Dock flacher und kürzer: größere Symbole, engeres Raster, kleine Punkte für laufende Programme. Beim Darüberfahren weichen die Nachbarn aus. Status und Uhr stehen in einer eigenen Kapsel.
- Fensterpunkte mit frischeren Farben, feinem Rand und weich eingeblendeten Symbolen. Die Kapsel bei Explorer und Edge ist schmaler und ruhiger.
- Fehler behoben: Nach dem Ziehen einer Titelleiste ging gelegentlich der nächste Klick auf einen Punkt verloren.
- Fehler behoben: Beim Ende des Taskleisten-Ersatzes konnte die Windows-Taskleiste in seltenen Fällen ausgeblendet bleiben.

## 0.20.0 · Farbige Fensterknöpfe und glatte Schrift · Beta

- Drei farbige Punkte statt der Windows-Fensterknöpfe, einschaltbar unter Smart Dock → Fensterknöpfe und im Tray-Menü. Ausschalten bringt die Windows-Knöpfe sofort zurück. [Fensterknöpfe](docs/WINDOW_BUTTONS.md)
- Grün füllt den ganzen Bildschirm, Dock und Island weichen und kommen am Rand zurück. Ein zweiter Klick stellt die vorherige Größe her.
- Zeiger auf Grün zeigt Hälften, Viertel, „Bis zum Dock füllen“ und Vollbild. Alt + Grün füllt bis zum Dock.
- Einzelne Programme lassen sich ausnehmen.
- Schrift in allen Oberflächen in beide Richtungen geglättet und etwas kräftiger. Vorher hatten Buchstaben in Dock und Island sichtbare Stufen.

## 0.19.0 · Scharfes Dock, einfaches Phone Connect · Beta

- Schrift, Linien und Symbole in Dock und Island liegen bei jeder Größe auf ganzen Bildpunkten. Bei 105 % wirkten sie vorher unscharf.
- Fehler behoben: Die Glasschicht konnte vor ihren Inhalt rutschen. Dann war Text verwischt oder eine Fläche leer.
- Rechte Dock-Seite neu: eine Fläche mit Windows-Symbolen für Infobereich, USB, Netzwerk, Lautstärke und Akku, daneben Uhr und Datum.
- Cover mit Play/Pause im Dock, sobald etwas läuft. Mausrad oder Rechtsklick wechselt den Titel.
- Phone Connect ohne Adresse, Port und Zertifikat: Tailscale auf PC und Handy, QR-Code scannen, Code vergleichen, fertig. [Phone Connect](docs/PHONE_CONNECT.md)
- Fast alle Funktionen sind von Anfang an eingeschaltet. Ein vorhandenes Profil bekommt sie beim Update einmalig, spätere Änderungen bleiben. Mikrofon, Kamera und Zwischenablage behalten dort ihren Stand.
- Der Infobereich versucht es ein zweites Mal, wenn Windows das erste Tastenkürzel verschluckt.

## 0.18.0 · Dock als Taskleiste und neue Island · Beta

- Dynamic Island hochwertiger gestaltet: eigenes, ruhigeres Glas mit feiner Lichtkante, größere Uhr, großes Cover mit passendem Farbschein und klarere Modus-Kacheln.
- Kompakte Island mit Cover und Balken bei laufender Wiedergabe, Ring für den Fokus-Timer und Symbol des laufenden Modus.
- Federnde Übergänge: Uhr und Cover wandern zwischen kleiner und großer Island mit.
- Das Dock kann die Windows-Taskleiste dauerhaft ersetzen. Ein Schalter genügt, danach übernimmt es bei jedem Start von NexShell. Der zeitbegrenzte Test entfällt. [Dock als Windows-Taskleiste](docs/TASKBAR.md)
- USB-Geräte im Dock öffnen und sicher auswerfen.
- Neu im Dock: Infobereich, Netzwerk- und Lautstärkesymbole mit Mausrad, Mitteilungszentrale über die Uhr, Sekunden, Aufgabenansicht, Desktop anzeigen und ein Hinweis bei wartenden Apps.
- Rechtsklick auf Start oder das Dock öffnet Task-Manager, Einstellungen und mehr. Mittelklick öffnet ein neues Fenster, das App-Menü schließt Fenster.
- Bei mehreren Bildschirmen zeigt jedes Dock auf Wunsch nur seine eigenen Fenster.

## 0.17.0 · Liquid Glass, neue Island und Modi · Beta

- Dynamic Island neu aufgebaut: große Uhr, Datum, zwei Modus-Kacheln und ein Modulraster.
- Modi mit echten Aktionen: Apps öffnen, Spotify-Playlist abspielen, Lautstärke, Fenster, Dock und Timer. Beim Beenden stellt NexShell den alten Zustand wieder her. [Modi](docs/MODES.md)
- „Zocken“ kann auf Wunsch von selbst mit einem Spiel starten.
- Neue Schrift Instrument Sans in allen Oberflächen.
- Neues Live-Glas: Die Farben hinter Dock, Island und Panels bleiben sichtbar, der Rand trägt Licht. Text bleibt durch eine begrenzte Hintergrundhelligkeit lesbar.
- NexShell Start mit runder Suche, App-Raster, gruppierten Empfehlungen und hervorgehobenem besten Treffer. Enter bei leerer Suche startet keine App mehr.
- Schnellsteuerung mit runden Schaltern, sichtbarem Zustand, großem Lautstärkeregler und gruppierten Detailseiten.
- Einstellungen mit durchscheinender Seitenleiste, einheitlichen Zeilen und neuer Desktop-Vorschau.
- Die Helligkeitsabfrage bricht auf PCs ohne internen Bildschirm nicht mehr ab.
- Island-Module mit gemeinsamem Aufbau, gruppierten Zeilen, Höhe nach Inhalt und einem einheitlichen Rückweg.
- Schalter und Bildlaufleisten in allen Oberflächen angeglichen.

## 0.16.0 · Neue Windows-Einstellungen · Beta

- Native WPF-Oberfläche mit Titanmotiv, Desktop-Vorschau, kompakter Seitenleiste und festen Untermenüs.
- Schnellzugriff auf Island, Dock, Bildschirme, Design, Arbeitsprofile und Updates. Die deutsch-englische Suche öffnet den passenden Unterbereich und markiert das gefundene Steuerelement.
- Getrennte Pin-Editoren für Dock und Start, eigener Datenschutzbereich und direkter Einstieg zur Wiederherstellung der Windows-Taskleiste.
- Gemeinsame Materialauswahl für die Island und getrennte Bereiche für Designprofile, Fokus und Gaming. [Entwurf und Verzeichnis](docs/SETTINGS_REDESIGN.md)

## 0.15.0 · Vereinfachte Desktop-Bedienung · Beta

- Horizontale Settings-Navigation, gemeinsame Desktop-Vorschau, grafische Monitorübersicht und weniger technische Einstellungscontrols.
- Getrennte Pins für Dock und Start. Stabile Start- und Control-Center-Aktionen beim Anheften und Umsortieren.
- Mehrere Docks mit gemeinsamen App-Daten. Wahl zwischen reserviertem und schwebendem Dock innerhalb des experimentellen Taskleisten-Tests.
- Eine virtualisierte Startliste mit flüssigerem projektweitem Scrollen. Native Vorschauen nach ungefähr 600 ms ohne dazwischenliegenden Namenshinweis.
- Pausierte Medien bleiben in der Island erreichbar.

## 0.14.0 · Settings Center, App-Symbol und Island · Beta

- Sieben Settings-Seiten mit kontextbezogenen Details, visuellen Vorschauen und zweisprachiger Direktsuche.
- Eigenes NexShell-Symbol für EXE, Settings, Tray und Installer.
- Große Uhr links in der kompakten Island. Rücknavigation berücksichtigt Zeiger und Fokus separat.

## 0.13.0 · Adaptive Island und Arbeitsprofile · Beta

- Die experimentelle Taskleisten-Übernahme bereitet den Windows-Bildschirmrand vor und stellt die ursprüngliche Einstellung beim Rückbau wieder her.
- Die Dynamic Island hält absichtliche Rücknavigation offen und zeigt aktuelle Aktivitäten über den Schnellaktionen.
- Konfigurierbare Gaming- und Fokusprofile unterstützen lokale App-Starts, Aufgaben, Timer sowie gezielte Spotify-Aktionen.
- Startmenü, Systemdetails und Produktivitätsansichten erhalten gemeinsame Abstände und größere Interaktionsziele.

## 0.12.2 · Experimenteller Taskleisten-Ersatz und Fokus · Beta

- Begrenzter Taskleisten-Test mit Arbeitsflächenreservierung und unabhängiger Wiederherstellung.
- Fokusrahmen für Tastaturnavigation. Maus, Stift und Touch behalten Signale für Hover und Druck.

## 0.12.1 · Shell und Bedienung · Beta

- Live-Glas folgt Positions- und DPI-Änderungen auch bei gleichbleibender Fenstergröße.
- Das Dock pausiert den nativen Layer eines geschlossenen Panels und verwendet ihn beim nächsten Öffnen wieder. Beim Deaktivieren und Beenden des Docks wird die Ressource freigegeben.
- Vorbereitete Glashülle, lesbarere Audioanzeigen und Windows-Akzent für bestätigt aktive Funkkacheln.
- Kompakte Flyouts für Energie, Konto und App-Aktionen im Startmenü.
- Dock-Startanimation mit beobachtetem Fensterwechsel, Fehlerbehandlung und reduziertem Bewegungsmodus.
- Ein Fokus-Countdown pro Ansicht und ruhiger Fokus für NexShell.
- Sitzungsjournal für den getrennt gebauten Taskleisten-Recovery-Versuch.

## 0.12.0 · Live Glass · Beta

- Echtzeit-Weichzeichnung des sichtbaren Hintergrunds auf Island, Dock, Start, Control Center, Fenstervorschau und Overlay-Hinweisen.
- Gemeinsame passive Composition-Flächen mit abgerundetem Clip. Kontrastdesigns, deaktivierte Windows-Transparenz und iPhone Black behalten eigene Darstellungen.
- Lokaler GPU-Prototyp für geometrische Verschiebung einer neutralen Testtextur. Die Beta liefert die dokumentierte Live-Unschärfe.
- Separat kompilierbarer Versuch für Taskleisten-Sichtbarkeit, AppBar-Reservierung und unabhängigen Rückbau. Produktfreigabe erst nach isolierter Windows-Abnahme. [Abnahmebericht](docs/PRODUCT_ACCEPTANCE_0.12.0.md)

## 0.11.0 · Adaptives Glas, Dock-Zuverlässigkeit und NexShell Start · Beta

- Adaptives Island- und Dock-Glas über der tatsächlich sichtbaren Desktop-Komposition. Der Wallpaper-Samplingpfad entfällt.
- Überarbeiteter Hover-Pfad für native Fenstervorschauen mit realen Fenstern, App-Icons und beibehaltener Vorschauwahl für bestehende Profile.
- Stabile Text- und Gerätezeilen im Control Center. NexShell Start bietet Pins, Empfehlungen, die App-Liste, Konto und bestätigte Energieaktionen.
- Optionale Koordination mit Windows-Auto-Hide. Der vollständige experimentelle Ersatz bleibt gesperrt.

## 0.10.10 · Control-Center-Korrektur · Beta

- WLAN-, Bluetooth- und Barrierefreiheitsseiten verwenden jetzt einen animierbaren Transform pro Schalter. Das behebt einen WPF-Absturz beim Öffnen dieser Ansichten in 0.10.9 Beta 1.
- Ein WPF-Regressionstest prüft die tatsächliche Vorlage, den Statuswechsel und die zugängliche Aktion.

## 0.10.9 · Glas, Interaktion und Fenstervorschau · Beta

- Neutrales Island-Glas mit eigenen Materialdichten für Kapsel, Module und Player. Wallpaper-Brechung bleibt im Dock.
- Beleuchtung und Druckanimation für freistehende Aktionen. Sichtbare Schalter für WLAN, Bluetooth und unterstützte Bedienungshilfen.
- Passive DWM-Live-Vorschauen über laufenden Dock-Apps, mehrere Fenster mit direkten Aktionen und Fallback bei nicht verfügbarer Bildquelle.

## 0.10.8 · Liquid Glass und Control Center · Beta

- Geometrieabhängige Glasbrechung mit kräftigerer Hintergrundfarbe, klarer Kante und kurzem Materialübergang.
- Eigenständige schwarze Island-Grundfläche mit unverändertem bildbasiertem Medienplayer und Vorschau.
- Größeres Control Center mit geteilten Funkaktionen, eingebetteten Geräte- und Systemansichten sowie gemeinsamen Windows-Audiowerten.
- Settings-Fokus am Schalter statt auf der ganzen Zeile. Flachere Widget-Links, Auswahllisten, Navigation und Größenwahl.

## 0.10.7 · NexShell Start · Beta

- Integrierter Dock-Launcher mit A–Z-Übersicht, Tippfehlersuche, Tastaturbedienung und ruhigem Pixel-Scrollen.
- Lokale App-Vorschläge mit Opt-in, zeit- und kontextabhängiger Rangfolge, DPAPI, Ausschlüssen und Löschaktion.
- Eigene Vektorsymbole, freistehende Modulfunktionen, flache Aufgabenfilter und getrennte Fokus- und Hover-Zustände.
- Player mit tatsächlichem Windows-Albumcover, weichem Bildübergang, neuer Seek-Leiste und Restzeit.

## 0.10.6 · UX und Fokus · Beta

- Dock-Suche mit direktem Öffnen, Schnellsteuerung mit freien Icons und gemeinsamem Schließverhalten.
- Lesbare Island-Modulauswahl, zurückhaltende Player-Aktionen und Tönung aus dem Albumcover.
- Fokusphase mit gefilterten NexShell-Hinweisen und optional ausgeblendetem Dock.
- Kompakter Notizeditor und gemessene Widget-Höhen.

## 0.10.5 · Interaktion und Stabilität

- Feste Dock-Klickflächen, stabil bemessene App-Suche und Schnellsteuerung, transparenzerhaltende Shell-Icons.
- Konfigurierbare Island-Schnellaktionen, breiter Quick-Note-Editor, Dateiablage als Kacheln und gemessene Weltuhr-Ansicht.
- Update-Download im Settings Center mit Fortschritt und Abbruch. Neuere Pakete mit gültiger NexShell-Signatur werden nach Nutzeraktion installiert. NexShell startet anschließend erneut.

## 0.10.4 · Design Overhaul zur lokalen Abnahme

- Settings Center mit gezeichneter Glasbühne, schwebender Navigation, skalierbaren Vorschauen und direkten Größenstufen.
- Gemeinsame Eingabe-, Slider- und Aktionsformen für Island, Dock und Settings Center. Neue Dock-Schnellzugriffsleiste und optisch zusammenhängende Island-Navigation.
- Freiwilliger Kopierhinweis ohne Inhalte in der kompakten Island.

## 0.10.3 · Startkorrektur

- Das Settings Center verwendet für animierte Schalter eigene, veränderbare WPF-Transforms. Dadurch kann es beim Laden der Schalter geöffnet werden.

## 0.10.2 · Update-Suche

- Die stabile Update-Suche nutzt den offiziellen GitHub-Endpunkt für das neueste stabile Release. Die optionale Vorabversionssuche nutzt weiterhin die Release-Liste.
- Release-Metadaten dürfen wie von GitHub geliefert ein einzelnes Release-Objekt oder eine Liste enthalten.

## 0.10.1 · UX Polish

- Flache Settings-Abschnitte, animierte Schalter und klarer Tastaturfokus. Suche, Kategorien und **Erweitert** behalten ihre Funktion.
- Gemeinsame Island-Symbolleiste mit direkten Widget-Zielen, kompakte Produktivitätsansichten und kurze Clipboard-Vorschau innerhalb des Verlaufs.
- App-Suche, Pin-Überlauf, Fenstergruppen, Fenstertitel und System-Schnellsteuerung in derselben Dock-Oberfläche. [UX-Polish-Bericht](docs/UX_POLISH.md)

## 0.10.0 · Beta

- Selbstenthaltendes Windows-x64-Setup für das aktuelle Konto, optionale Verknüpfung und datenerhaltende Deinstallation.
- Echter Windows-Desktop, per Monitor gelesene Windows-Wallpaper-Quelle, unveränderte Glasqualität und begrenzte Texturwiederverwendung.
- Überspringbare Ersteinrichtung, manuelle Update-Suche und Diagnoseexport.
- Engere PresentMon- und Autostart-Vertrauensgrenzen sowie bessere Phone-Connect-Fehlerbehandlung. [Beta-Audit](docs/BETA_AUDIT.md)

## 0.9.0 · Entwicklungsvorschau

- Core-Audio-Mikrofon-Mute und konfigurierbares Ctrl + Alt + M. Integrierte Datenschutzansicht mit expliziter Kamera-Vorschau.
- OBS v5 über authentifiziertes Loopback mit Aufnahme-, Stream-, Replay-, Szenen- und Audiofunktionen. Autorisierte, lesende Twitch- und YouTube-Chats sind optional.
- Lesende RTSS-Datenquelle mit PID- und Frischeprüfung neben PresentMon. Grenzen und offene Praxisabnahmen stehen im [Phase-9-Testbericht](docs/TESTING.md#phase-9--privacy-und-streaming).

## 0.8.0 · Entwicklungsvorschau

- Kompakte Gaming-Island und integrierte Performance-Ansicht mit passiven Hardwarequellen, Verlauf, Richtwerthinweisen und lokaler Messung.
- Optionale PresentMon-Integration für gemessene Present-Abstände mit klarer Anzeige bei fehlenden Windows-ETW-Rechten. [Entwicklungsbericht](docs/GAMING.md)

## 0.7.0 · Lokale Vorschau

- Phone Connect in der Dynamic Island mit lokaler Smartphone-Weboberfläche, TLS-Kopplung, Berechtigungen, Dateiablage und begrenzter Fernsteuerung.
- Dateitransfers in beide Richtungen mit lokaler Annahme, File-Shelf-Integration und Widerruf.
- [Phone Connect](docs/PHONE_CONNECT.md) · [Sicherheitsmodell](docs/PHONE_CONNECT_SECURITY.md)

## 0.6.0 · Lokale Vorschau

- Wetter, ICS-Agenda, Weltuhr und Fokus-Timer in der Island. [Integrated Widgets](docs/WIDGETS.md)

## 0.5.1 · Lokale Vorschau

- Geschlossene Glashülle, unmittelbares Hover, integrierte Produktivität, Dock-Magnification und einfachere Einstellungen. [Visual & UX Redesign](docs/VISUAL_REDESIGN.md)

## 0.5.0

- Dateiablage, Zwischenablage, Notizen und Aufgaben. [Productivity](docs/PRODUCTIVITY.md)
