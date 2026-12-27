# Das Dock als Windows-Taskleiste

**26. Dezember 2026 · für 0.24.0.** Endet die Windows-Sitzung vor der Wiederherstellung, räumt der Wächter beim nächsten Start den Rest der alten Sitzung auf. So bleibt das automatische Ausblenden der Taskleiste nicht dauerhaft an. Er liest nur Zustandsdateien von Sitzungen, die nicht mehr laufen.

**Entscheidung, 25. Dezember 2026, Ben.** Das Dock ersetzt die Windows-Taskleiste dauerhaft, wenn der Schalter dafür an ist. Die Übernahme beginnt mit jedem Start von NexShell. Der zeitbegrenzte Test aus 0.12.2 mit 25 Sekunden und Bestätigung je Sitzung entfällt.

**Gründe.** Eine Taskleiste, die man jedes Mal neu bestätigen muss, ist kein Ersatz. **Alternativen:** Shell Launcher ersetzt die ganze Explorer-Shell und fehlt in Windows Home. Ein Eingriff in den Explorer-Prozess scheidet nach [Sicherheit](SECURITY.md) aus. **Neu bewerten,** wenn Windows die Fensterklassen `Shell_TrayWnd` oder `Shell_SecondaryTrayWnd` ändert oder eine offizielle Schnittstelle anbietet.

## Einschalten und zurück

Einstellungen → Smart Dock → Windows-Taskleiste → „Windows-Taskleiste durch das Dock ersetzen“. Der Schalter ist ab Werk aus und schaltet beim Einschalten auch die Uhr im Dock an, weil sie zur Mitteilungszentrale führt.

| Rückweg | Wirkung |
| --- | --- |
| Schalter aus, Tray-Menü oder Rechtsklick auf das Dock | Taskleiste zurück, bleibt auch beim nächsten Start |
| Strg + Alt + Umschalt + F12 | wie oben, unabhängig von der App |
| `NexShell.exe --restore-taskbar` | wie oben, auch ohne laufendes NexShell |
| NexShell beenden | Taskleiste zurück, der nächste Start übernimmt wieder |
| Absturz von NexShell | Der getrennte Guard-Prozess stellt alles zurück |

## Ablauf

1. Die App startet den Guard (`--taskbar-guard <pid> <token>`) seit 0.33.0 schon vor dem Dock, damit beide gleichzeitig fertig werden. Die Taskleiste bleibt stehen, bis das Dock sichtbar ist, höchstens 5 Sekunden.
2. Der Guard schreibt Fenster und Auto-Hide-Zustand in `%LOCALAPPDATA%\NexShell\Recovery` und ändert danach etwas.
3. Er schaltet Windows-Auto-Hide ein, blendet die Taskleisten aller Bildschirme aus und reserviert je Dock eine AppBar. Die Höhe liest er aus der Fenstereigenschaft `NexShell.DockSpace`. Größe, Bildschirm und automatisches Ausblenden wechseln dadurch ohne neue Übernahme.
4. Alle 150 ms, bis zur Übernahme alle 60 ms, prüft er, ob Windows die Taskleiste wieder zeigt. Nach einem Neustart des Explorers beginnt er mit den neuen Fenstern von vorn.
5. Fällt der Guard aus, stellt die App die Taskleiste zurück und startet ihn neu. Nach drei Ausfällen in fünf Minuten hört sie auf und lässt die Windows-Taskleiste stehen.

## Funktionen

| Windows-Taskleiste | Im Dock |
| --- | --- |
| Hardware sicher entfernen | Geräte-Knopf mit Laufwerk, freiem Platz, Öffnen und Auswerfen. Er erscheint nur bei angeschlossenem Gerät. |
| Ausgeblendete Symbole | Pfeil im Dock. Er nutzt Win + B und Enter und öffnet die Windows-Fläche. |
| Netzwerk, Lautstärke, Akku | Statussymbole mit Schnellsteuerung. Das Mausrad ändert die Lautstärke. |
| Uhr und Mitteilungen | Uhr öffnet die Mitteilungszentrale (Win + N). Sekunden sind wählbar. |
| Aufgabenansicht, Desktop anzeigen | Wählbare Elemente und Rechtsklick-Menü |
| Task-Manager per Rechtsklick | Rechtsklick auf Start oder freie Dock-Fläche |
| Mittelklick öffnet ein neues Fenster | Gleich |
| Fenster schließen | Rechtsklick auf die App |
| Blinkende App | Warnfarbener Balken und ein einmaliges Hüpfen |
| Mehrere Bildschirme | Dock je Bildschirm, wahlweise nur mit den Fenstern dieses Bildschirms |

**Nicht möglich oder nicht enthalten:** Sprunglisten und Zähler anderer Apps haben keine öffentliche Schnittstelle. Die Windows-Taste öffnet weiter das Windows-Startmenü. Fenstertitel neben den Symbolen fehlen.

## Auswerfen

`RemovableDevices` ordnet Laufwerke über die Datenträgernummer ihrem Gerät zu und sucht das übergeordnete Gerät, das Windows als entfernbar meldet. Das Systemlaufwerk ist ausgenommen. `CM_Request_Device_Eject` überlässt Windows die Entscheidung: Offene Dateien führen zu „wird noch benutzt“. Es gibt kein erzwungenes Auswerfen.

## Prüfung

`NexShell.Desktop.Tests.exe --desktop-taskbar [Bildordner]` blendet die echte Taskleiste kurz aus und stellt sie immer zurück. Nur von Hand starten. Es wirft nichts aus.

**25. Dezember 2026, Windows-Build 26300, zwei Bildschirme mit 96 DPI, bestanden:** Übernahme beider Taskleisten in etwa 2,5 Sekunden, 84 px reservierter Platz, Dock am Rand, erneutes Ausblenden nach simulierter Einblendung, Größe und Auto-Hide im Betrieb, Infobereich und Mitteilungszentrale bei ausgeblendeter Taskleiste, Ersatz eines beendeten Guards, Notfallweg und Rückkehr nach Absturz der App.

**Offen:** echtes Auswerfen eines Sticks, Neustart des Explorers, Abstecken eines Bildschirms, Standby, Abmelden, gemischte DPI und die Abnahme im installierten Build.

## Beschädigtes Rückgabeprotokoll

**27. Dezember 2026, 0.33.4.** Bevor der Ersatz etwas ausblendet, schreibt er nach `Recovery\taskbar-<Sitzung>.json`, was zurückzugeben ist. War diese Datei unlesbar, gab er bisher nichts zurück und startete auch nicht mehr, bis jemand sie löschte.

**Entscheidung:** Ohne lesbares Protokoll zeigt NexShell alle vorhandenen Taskleisten wieder an. War eine ausgeblendet, stammt auch das automatische Ausblenden vom Ersatz und wird abgeschaltet, außer das Protokoll sagt lesbar etwas anderes. Erst wenn die Taskleisten stehen, wird die Datei in `.broken` umbenannt. **Folge:** Wer vorher selbst automatisches Ausblenden nutzte, muss es in diesem seltenen Fall neu einschalten. **Alternative:** die Datei nur löschen. Verworfen, weil die Taskleiste dann ausgeblendet bliebe. Umgeleitete Ordner und Dateien lehnt der Ersatz weiterhin ab.

**Prüfung:** `--desktop-taskbar` beendet App und Wächter gleichzeitig und beschädigt die Datei auf drei Arten: nur Nullen, halbe Datei, leer. Die Taskleisten kehren jedes Mal zurück, und der nächste Start übernimmt wieder. An Bens PC mit zwei Bildschirmen bestanden.

## Desktop-Symbole

**27. Dezember 2026, ab 0.33.9.** Explorer speichert je Aufteilung des Bildschirmplatzes eine eigene Anordnung der Symbole. Reserviert das Dock auf einem weiteren Bildschirm Platz, holte Explorer eine andere hervor: Zeilenabstand 106 statt 104 px, auf dem Test-PC lagen alle Symbole auf dem anderen Bildschirm. NexShell merkt sich deshalb vor einer solchen Änderung die Plätze und legt die Symbole danach über `IFolderView` zurück. Den Zeilenabstand stellt es mit `LVM_SETICONSPACING` wieder her.

- **Grenzen:** Passt ein Symbol nicht mehr in den freien Platz, bleibt die Anordnung von Explorer. Das gilt auch bei **Symbole automatisch anordnen** und bei geänderter Auflösung. Startet NexShell neu, rechnet Explorer den Zeilenabstand selbst aus.
- **Alternative:** auf allen Bildschirmen immer gleich viel Platz reservieren. Verworfen, weil ohne Dock eine Lücke unter maximierten Fenstern bliebe.
- **Prüfung:** Windows-Build 26300, zwei Bildschirme mit 96 DPI, 65 Symbole, mehrfach ein und aus: Positionen vorher und nachher identisch.
