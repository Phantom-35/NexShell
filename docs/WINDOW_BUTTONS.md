# Fensterknöpfe links, Vollbild und Dock

**Plan vom 25. Dezember 2026, wartet auf Freigabe.** Wunsch von Ben: Schließen, Minimieren und Vergrößern als drei farbige Punkte, mit demselben Verhalten wie auf dem Mac und mit einem Weg zurück zu Windows.

## Vorbild

Quelle: [Apple, Vollbild](https://support.apple.com/guide/mac-help/use-apps-in-full-screen-mchl9c21d2be/mac), [Apple, Fenster anordnen](https://support.apple.com/guide/mac-help/tile-app-windows-mchlef287e5d/mac).

| Aktion | Mac | NexShell |
| --- | --- | --- |
| Rot | Schließt das Fenster, das Programm läuft oft weiter | Normale Windows-Schließanfrage. Die meisten Programme enden dabei. |
| Gelb | Legt das Fenster ins Dock | Minimiert, Klick im Dock holt es zurück |
| Grün | Vollbild, Menüleiste und Dock weichen | Ganzer Bildschirm bis zum unteren Rand, Dock und Island weichen. Zeiger an den Rand holt sie zurück. |
| Grün halten | Auswahl zum Anordnen | Hälften, Viertel, Füllen, Vollbild |
| Alt + Grün, Doppelklick auf die Titelleiste | Füllt den Platz, Dock bleibt | Füllt bis zum Dock, Dock bleibt |
| Ziehen | Frei, das Dock bleibt sichtbar | Gleich |
| Zeiger über den Punkten | Alle drei zeigen ihr Symbol | Gleich |
| Fenster im Hintergrund | Punkte grau, farbig unter dem Zeiger | Gleich |

Genaue Maße und Farbtöne des Vorbilds sind noch an einer Quelle zu prüfen. Formen und Symbole zeichnet NexShell selbst, ohne Dateien oder Namen von Apple.

## Machbarkeit

Versuch auf Windows-Build 26300 mit frisch geöffneten Testfenstern: `WS_SYSMENU` entfernen, Bild vergleichen, vergrößern, wiederherstellen.

| Programm | Windows-Knöpfe verschwinden | Rückkehr |
| --- | --- | --- |
| Zeichentabelle, Explorer, Paint | ja | ja |
| Rechner, Edge | nein, sie zeichnen eigene Knöpfe | ja |
| Firefox | unklar, das Fenster war beim Vergleich noch nicht fertig geladen | ja |

- **Gruppe A, Windows zeichnet die Knöpfe:** Knöpfe ausblenden. Bei einfacher Titelleiste legt NexShell eine eigene darüber: Punkte links, Titel mittig. Im Explorer beginnen links die Tabs, dort gilt die Anordnung von Gruppe B.
- **Gruppe B, das Programm zeichnet selbst:** Die Punkte sitzen in einer deckenden Fläche rechts über den alten Knöpfen. Links würden sie Tabs oder Menüs verdecken. Programme mit wählbarer Windows-Titelleiste können zu Gruppe A wechseln.
- **Ausgenommen:** Spiele, Vollbildprogramme, Programme mit Administratorrechten, Dialoge und eine eigene Ausnahmeliste.

Verworfen: Code in fremde Programme laden (Sicherheitsregel, Risiko bei Anti-Cheat) und Pixel fremder Fenster lesen.

## Rückweg

1. Schalter in den Einstellungen. Aus stellt alle Fenster sofort zurück.
2. Notfallkürzel und Startparameter wie beim [Taskleisten-Ersatz](TASKBAR.md).
3. Journal vor jeder Änderung mit Fenster, Prozess, Startzeit und ursprünglichem Stil. Der getrennte Guard stellt nach einem Absturz alles zurück.
4. Die Änderung gilt nur für offene Fenster. Nach einem Neustart sind die Windows-Knöpfe ohnehin da.

## Schritte

1. Prototyp an Testfenstern: Nachlauf der Punkte beim Ziehen messen. Bleibt er sichtbar, wird vor dem Weiterbau neu entschieden.
2. Rückweg und Guard, mit Absturztest.
3. Gruppe A, danach Gruppe B.
4. Grün als Vollbild mit weichendem Dock, Füllen und Anordnen.
5. Einstellungen, Ausnahmeliste, Prüfung mit alltäglichen Programmen und zwei Bildschirmen.
