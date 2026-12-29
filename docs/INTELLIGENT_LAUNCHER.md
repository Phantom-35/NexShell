# NexShell Start

## Wiederholtes Öffnen · 29. Dezember 2026 · lokal nach 0.36.11

WPF hat beim Abtrennen der Startansicht die sichtbaren Kacheln wieder verworfen. Die Liste im Arbeitsspeicher zu behalten reichte nicht. Der Messpunkt um `Settle(Position)` erfasste beim erneuten Öffnen 9,38 MB von insgesamt 9,87 MB auf dem UI-Thread. Deshalb bleibt die Ansicht in der eingeklappten Hülle des Docks. Auch die erste Vorbereitung misst jetzt dort. Die Hülle ist geschlossen weder sichtbar noch fokussierbar. Ein anderes Menü kann den Platz jederzeit übernehmen.

Auf einem anderen Bildschirm muss die alte Hülle Start freigeben. Solange die alte Ansicht ausblendet, kann eine neue Ansicht entstehen. Beim Schließen des zugehörigen Docks wird die gespeicherte Zuordnung entfernt. Beim Sprachwechsel wird die alte Ansicht verworfen. Bei sichtbarem Dock aktualisiert das Öffnen nur die Startdaten. Ein ausgeblendetes oder temporäres Dock braucht den vollständigen Durchlauf.

Bei dauerhaft höherem Speicherbedarf oder Problemen mit Fokus und Monitorwechsel zuerst das Behalten des Inhalts beim Schließen zurücknehmen. Mit [wiederholtem Öffnen, realem Katalog und zwei Monitoren](TESTING.md) nachprüfen.

**29. Dezember 2026 · 0.36.11.** Nach dem Katalog lädt ein sichtbares Dock im Leerlauf einmal die Startansicht und berechnet im nächsten Leerlauf ihr Layout mit der üblichen Inhaltsgröße. Beim Öffnen aktualisiert Start weiterhin Fenster, Pins und Vorschläge und misst mit den tatsächlichen Monitorgrenzen. Sind Suche und Filter schon leer, setzt der Fokus nur Auswahl und Scrollposition zurück. Nach vollständiger Vorbereitung wartet das erste Einblenden drei Zeichenzyklen. Bei einem Start während des Ladens bleibt der direkte Aufbau mit bisher vier Zyklen möglich. Später bleiben es zwei. Bei leerem Glas vor dem Inhalt wieder auf vier zurückgehen. Bei Störungen direkt nach der Anmeldung den Vorlauf in `PrepareLibrary` getrennt abschalten und die [Bildschirmzeiten](PERFORMANCE_AUDIT.md) vergleichen.

**29. Dezember 2026 · 0.36.9, lokal.** Die Suche in Start reagiert auch auf laufende Fenster ohne Katalogeintrag und auf geänderte Pins. Zuvor blieb der Treffer nach dem Schließen des letzten Fensters stehen. Der WPF-Test reproduzierte den Fehler mit dem unveränderten leeren Katalog und bestand nach der Korrektur. Das Zurücksetzen von Suchtext und Pinfilter löst eine gemeinsame Filterung aus. Unveränderte Gruppen behalten ihre Beschriftung. Bei neuen Suchquellen den Vergleich in `AppLibrary.Update` ergänzen.

## Neugestaltung in 0.32.0

**27. Dezember 2026.** Ben wünschte Start „wirklich komplett“ neu, nach dem Vorbild von Apple, und ohne die doppelte Möglichkeit zum Herunterfahren. Dieser Abschnitt ersetzt ältere Angaben weiter unten zu Maßen, Fußleiste und Filtern.

- **Eine Kopfzeile.** Suche, Filter und Menü stehen nebeneinander, ohne Rahmen um das Suchfeld. Ihre Enden liegen über den Außenkanten der Symbole. Beim Tippen weichen die Filter, weil die Suche immer alles durchsucht.
- **Keine Fußleiste.** Konto und Ein/Aus stehen mit Menüleiste nur im NexShell-Menü. Ohne Menüleiste bietet ein Knopf in der Kopfzeile dieselben Aktionen in derselben Reihenfolge, sonst gäbe es beim Taskleisten-Ersatz keinen Weg zum Herunterfahren.
- **Größere Symbole.** 64 statt 52 Punkte, sechs Spalten auf 780 Punkten. Mehr Namen passen ganz in die Zeile. Abstand und Überschriften gliedern, Trennlinien entfallen. Angeheftetes steht ohne Überschrift zuerst.
- **Drei Filter.** Alle, Spiele, Windows-Tools. „Laufend“ zeigt das Dock schon, „Programme“ war fast dasselbe wie „Alle“. Ausgeblendete Apps öffnet das Menü.
- **Meldungen** erscheinen kurz unten über der Liste, nur wenn es etwas zu sagen gibt.

Alternativen: Vollbild wie das frühere Launchpad, das verdeckt alles für einen kleinen Handgriff. Gruppen wie „Produktivität“ oder „Soziales“, die NexShell aus Namen raten müsste; das war in 0.22.0 oft falsch.

## Ältere Entscheidungen

**26. Dezember 2026 · für 0.24.0.** Neu starten, Herunterfahren und Abmelden fragen im selben Flyout nach. Ein Klick auf ein laufendes Programm holt dessen Fenster nach vorn, „App starten“ im Kontextmenü öffnet ein weiteres. Beim Tippen durchsucht Start immer alle Programme, auch wenn eine Gruppe offen ist. Grund: So verhält sich das Dock am Mac, und ein versehentlicher Klick beendet nichts.

**27. Dezember 2026 · Ordner, Filter und sofortige Symbole.** Jedes Programm steht in der Grundansicht genau einmal: angeheftet, empfohlen oder unter **Weitere Apps**. Einträge desselben Startmenü-Ordners bilden eine Ordnerkachel, die sich unter ihrer Zeile aufklappt. Ein Ordner mit nur einem Programm entfällt. Die Windows-eigenen Ordner bilden gemeinsam **Windows-Tools**. Dokumente, Weblinks und Deinstallierer fehlen im Raster und bleiben über die Suche erreichbar. Die Regeln stehen in `StartCatalog` und sind ohne Windows prüfbar.

- **Doppelte.** Gemessen an einem echten Katalog mit 251 Einträgen gab es drei Ursachen: Empfehlungen und Pins standen erneut unter allen Apps, der Explorer kam aus Windows und aus NexShell, und ein Programm war unter zwei App-Identitäten gemeldet. NexShell führt Einträge nur zusammen, wenn Name, Ziel und Argumente gleich sind. Gleicher Name allein reicht nicht, weil Web-Apps und Desktop-Programme denselben Namen tragen können. Die zweite Identität bleibt als Alias gültig, damit Pins und Fenster passen. Gleichnamige Treffer zeigen in der Suche ihren Ordner.
- **Filter.** **Alle**, **Laufend**, **Programme**, **Spiele**, **Windows-Tools** und, falls vorhanden, **Ausgeblendet**. Die früheren Gruppen Arbeit, Medien und Internet entfallen, weil sie aus Namen geraten waren. Spiele erkennt NexShell an Spielordnern, Startadressen und der Spieldatei der Microsoft-Store-Pakete, Windows-Tools am Startmenü-Ordner und am Windows-Verzeichnis.
- **Ausblenden.** Rechtsklick auf eine App oder einen Ordner. `HiddenApps` speichert höchstens 512 Schlüssel. Die Schemaversion bleibt gleich: Ein fehlendes Feld bedeutet eine leere Liste, und eine ältere Version kann die Datei weiter lesen. Angeheftete Apps lassen sich erst nach dem Lösen ausblenden.
- **Symbole.** `icons.cache` im lokalen Profil hält fertige Symbole mit Größe und Änderungszeit der Quelle, höchstens 600 Einträge und 32 MiB. Eine beschädigte Datei gilt als leer. Nach dem Laden des Katalogs werden alle Symbole im Hintergrund vorbereitet. Messung vom 26. Dezember 2026 auf einem PC mit Windows 11 Build 26300: Bis alle sichtbaren Symbole stehen, vergingen beim ersten Öffnen vorher 672 bis 873 ms, jetzt 229 bis 236 ms. Sie sind im ersten Bild von Start da, geöffnet 2,5 Sekunden nach dem Laden des Katalogs. Der Katalog lädt weiterhin in rund einer Sekunde, weil die Startmenü-Ordner parallel gelesen werden. Die Datei bleibt auf dem PC, und die Deinstallation entfernt sie zusammen mit den lokalen Daten. Geprüfte Alternative: eine PNG-Datei je Symbol. Sie braucht hunderte Dateizugriffe und lässt sich schlechter begrenzen.

**26. Dezember 2026 · 0.22.0.** Start besteht aus einem Raster mit sechs Spalten und gleich großen Symbolen. Angeheftete Apps stehen vorne, danach Empfehlungen und alle Apps von A bis Z. Beim Tippen erscheinen Treffer als Liste. Unter der Suche filtern **Alle**, **Angeheftet**, **Laufend** und erkannte Gruppen (Arbeit, Spiele, Medien, Internet, System). Eine Gruppe erscheint ab zwei Apps. `AppGroups` ordnet nur nach Name und Pfad zu, lokal und ohne Abfrage im Netz. Unbekannte Programme stehen unter **Alle**. Buchstabenzeilen entfallen, weil sie das Raster zerteilen. Pfeiltasten gehen Zeile und Spalte durch, auch über den sichtbaren Rand hinaus. Aktualisieren und Launcher-Einstellungen liegen unten hinter einem Knopf neben dem Ein-/Aus-Symbol. Die folgenden Abschnitte beschreiben den Weg dorthin.

**25. Dezember 2026 · Branch `design/liquid-glass`.** Start verwendet eine runde Suche, fünf Pin-Spalten, eine Gruppe für Empfehlungen und Filter für alle, laufende und angeheftete Apps. Enter bei leerem Suchfeld startet keine App, weil dann kein Treffer sichtbar ausgewählt ist. Pfeil nach unten wechselt weiterhin in die Liste. [Gestaltungsvorgabe](LIQUID_GLASS_DESIGN.md)

Seit 0.15.0 scrollen unabhängige Start-Pins, Empfehlungen und der alphabetische Katalog gemeinsam. Der vorhandene Dock-Overflow verwendet die separate Dock-Pin-Liste. [Launcher-Architektur](PRODUCT_ACCEPTANCE_0.15.0.md#dock-und-start)

0.12.1 verankert Energie-, Konto- und App-Aktionen in kompakten Flyouts. Die Fußleiste bleibt an Ort und Stelle. Außenklick und Escape schließen zuerst das Flyout. Die Power-Auswahl löst die unterstützte Windows-Aktion direkt aus. [Produktabnahme](PRODUCT_ACCEPTANCE_0.12.1.md)

0.11.0 verwendet bis zu 636 × 610 DIP. Das neue Raster enthält die vorhandenen Dock-Pins. Die Empfehlungen bleiben ein eigener Bereich für lokale Lernsignale. Unten öffnen Benutzerkonto und Energieaktionen eingebettete Ansichten. [Startmenü und Capabilities](PRODUCT_ACCEPTANCE_0.11.0.md#start-und-control-center)

Stand 3. Dezember 2026 · Ziel 0.10.7 Beta 1.

Öffne **NexShell Start** über das Raster am Dock, den Infobereich, das Settings Center oder das konfigurierbare Kürzel für die App-Suche. Der Launcher gehört zum bestehenden Dock-Fenster. Das Suchfeld erhält beim Öffnen den Fokus. Pfeil nach unten wechselt in die Liste, Enter und Klick öffnen den ausgewählten Eintrag. Escape und Außenklick schließen den Launcher. Rechtsklick oder die Kontextmenütaste öffnet die zugehörigen Aktionen am Fuß derselben Ansicht. So lassen sich Apps anpinnen, lösen oder bei aktivierter Personalisierung aus Vorschlägen ausblenden.

Der Katalog übernimmt klassische und paketierte Einträge aus Windows `AppsFolder`. Die vorhandene Shell-STA lädt und startet bekannte App-Identitäten. Der Katalog wird beim Start des aktiven Docks oder auf ausdrückliches Aktualisieren gelesen. NexShell öffnet zusätzliche portable Ziele über vorhandene EXE-Pins. Die A–Z-Liste sortiert gemäß gewählter Sprache. Zahlen und Sonderzeichen landen unter **#**. Unterschiedliche Windows-Identitäten bleiben eigenständig, auch bei gleichem Anzeigenamen. **Nur laufende Apps** behält Fensteraktionen bei und **Nur angeheftete Apps** ist auch der Einstieg über den Dock-Überlauf.

Exakter Name, Präfix, Initialen oder EXE-Alias, Wortanfang und Teilwort bilden die Suchstufen. Ab vier Zeichen je fehlertolerantem Wort akzeptiert die letzte Stufe eine Einfügung, Auslassung, Ersetzung oder Vertauschung benachbarter Buchstaben. Der Vergleich ignoriert Großschreibung und diakritische Zeichen. Bei gleicher Relevanz erscheinen Pins zuerst. Die Suche wertet jeden Begriff lokal aus und startet ausschließlich einen ausgewählten Katalogeintrag oder einen bereits freigegebenen Pin.

Das feste Panelmaß von bis zu 600 × 594 DIP richtet sich nach der verfügbaren Monitor-Arbeitsfläche. Die Liste verwendet Pixel-Scrollen und recycelte Zeilen. Ganze Mausradrasten setzen ein Ziel mit 125 ms Auslauf. Beim Richtungswechsel beginnt die Bewegung vom aktuellen Offset. Feine Deltas setzen den Offset direkt. Tastatur, native Scrollbar und WPF-Panning bleiben verfügbar. Render-Callbacks werden beim Schließen, bei Tastatureingaben und bei neuen Zeigeraktionen abgemeldet. Reduzierte Bewegung verwendet direkte Offsets. Die vorhandene Dock-Magnification pausiert bei offenem Panel.

## Entscheidungen

| Thema | Entscheidung vom 3. Dezember 2026 | Neubewertung |
| --- | --- | --- |
| Fenster | Bestehendes Dock-HWND und dessen Schließregeln nutzen. | Bei belastbaren Daten zu kleinen Hochformat-Arbeitsflächen Maße neu abstimmen. |
| Katalog | Windows-App-Identitäten beibehalten, manuelle Aktualisierung und Icon-Cache weiterverwenden. | Bei messbarer Duplikatlast Startziele mit gleicher verifizierter Identität prüfen, ohne App-Profile zu verschmelzen. |
| Liste | Buchstaben als kompakte nicht auswählbare Zeilen im virtuellen Datenstrom. | Alphabet-Sprung anbieten, falls lange Kataloge ihn bei Nutzungstests brauchen. |
| Taskleiste | NexShell Start erweitert den Koexistenzmodus. | Ein künftiger optionaler Ersatz braucht einen geprüften Rückweg, Arbeitsflächenreservierung und eigene Abnahme. [Roadmap](ROADMAP.md) |

[Empfehlungen und Datenschutz](APP_RECOMMENDATIONS.md) · [Oberflächen-Audit](VISUAL_QUALITY_AUDIT.md) · [Prüfprotokoll](TESTING.md)

## Neue und entfernte Apps (26. Dezember 2026, 0.30.2)

Start und die App-Auswahl der Einstellungen lesen den Katalog beim Öffnen still neu, wenn er älter als eine Minute ist. Die Ansicht ändert sich nur bei einem Unterschied. Alternative war ein Beobachter der Startmenü-Ordner. Er sieht Store-Apps nicht und liefe dauernd mit. Einträge, deren Name auf „ Uninstaller“ endet, gelten nur dann als Deinstallierer, wenn ihre Datei oder ihre Argumente es sagen.

Seit 0.30.3 hat das stille Lesen einen eigenen Shell-Thread. Starts und App-Symbole teilen sich weiter den bisherigen und warten nicht mehr darauf. Ein Aktualisieren während des stillen Lesens läuft direkt danach. `--desktop-start` prüft beides.
