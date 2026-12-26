# NexShell Start

**26. Dezember 2026 · für 0.24.0.** Neu starten, Herunterfahren und Abmelden fragen im selben Flyout nach. Ein Klick auf ein laufendes Programm holt dessen Fenster nach vorn, „App starten“ im Kontextmenü öffnet ein weiteres. Beim Tippen durchsucht Start immer alle Programme, auch wenn eine Gruppe offen ist. Grund: So verhält sich das Dock am Mac, und ein versehentlicher Klick beendet nichts.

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
