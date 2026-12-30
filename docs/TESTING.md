# Tests und Messungen

## 30.12.2026 · Updateansicht

Windows 11 x64, 96 DPI. --desktop-updates artifacts/updates15 artifacts/notes3614.md öffnet das WPF-Settings-Fenster mit lokaler Antwort und inaktivem Direktinstallationspfad. Dunkel und hell bei Mindestbreite geprüft, Liste und letzter Hinweis lesbar. Testdaten sind keine öffentliche Folgeversion. Der Kerntest prüft auch einen Unicode-Übergang an der alten Grenze und den Richtungsfilter.

## Erste Bewegung der Island · 30. Dezember 2026

`--desktop-island-open` dokumentiert zusätzlich den ersten Messpunkt mit mehr als vier Pixeln Wachstum. Vor dem Öffnen müssen die vorbereiteten Elemente eingeklappt und ohne Tastaturfokus sein. Das Testfenster wird vor dem Maximieren auf die Hauptanzeige gesetzt. Erreicht der gemessene Inhalt das Ende des 540 Pixel langen Bildstreifens, wird der Lauf als unbrauchbar gemeldet. Zuvor konnten konstante 539 Pixel als bereits erreichte Zielgröße durchgehen. Die bisherigen Anforderungen an das erste Glasbild, die Zielgröße und das Ende der Bewegung gelten weiterhin.

## Verschieben · 30. Dezember 2026

`--desktop-glass-move` bewegt ein eigenes rotes Fenster vor einem blauen unter einer klaren Glasfläche. Eine Bildschirmkopie pro Stichprobe enthält die Farbkante innen und darunter. Auswertung im Speicher. Erst mit regulären Abfragen, danach mit Positionsmeldungen. Das rote Fenster gehört zu einem separaten Prüfprozess. Der Fensterbeobachter muss im zweiten Durchgang mindestens 20 echte Positionsmeldungen für genau dieses Fenster liefern. Die sichtbare Bewegung wird über dieselbe Bildregion in beiden Durchgängen gemessen. Zusätzlich `--desktop-glass-placement` für Monitorwechsel und `--desktop-window-buttons` für das Ziehen über die eigene Titelleiste ausführen.

## Öffnen der Schnellsteuerung · 29. Dezember 2026

`--desktop-controls` und `--desktop-controls-live` prüfen die Übersicht, die echte Bluetooth-Seite und die Rückkehr. Beim zweiten Öffnen liefert der Test nach 210 ms 16 zusätzliche Testgeräte. Die Unterkante soll stehen bleiben und die Fläche darf zwischen Übersicht und langer Liste nicht schrumpfen. Die WPF-Höhenfolge im Protokoll dient der Layoutprüfung. Für die tatsächliche Glasposition den optionalen Ausgabeordner angeben und die Bildschirmbilder auf Abstand zwischen heller Kontur und Glas untersuchen. Lokale Aufnahmen können Gerätenamen enthalten. Der Test prüft außerdem die USB-Leeranzeige mit einem virtuellen Eintrag ohne Gerätezugriff.

## Start und Glas · 29. Dezember 2026 · lokal nach 0.36.11

- `--desktop-start-repeat` nutzt den Bildschirmfilm mit Live-Glas und sieben Öffnungen ohne andere Menüs dazwischen. Die erste Runde separat auswerten. Vorher und nachher jeweils fünf Sekunden Prozess-CPU und Speicherzuweisungen des UI-Threads messen. Unmittelbar nach dem Programmstart läuft die Vorbereitung der Symbole noch. Die zugewiesenen Bytes sind keine Messung des bleibenden Speichers. Mit einem optionalen Zielordner werden lokale Kontaktbögen angelegt. Sie können App-Namen enthalten.
- `--desktop-start <Ordner>` prüft zusätzlich, dass die geschlossene Ansicht am selben Dock bleibt und den Fokus freigibt. `--desktop-simplification` prüft das Freigeben für ein anderes Dock.
- `--desktop-glass-native` prüft die Farben und den Streifenkontrast ohne Wallpaper-Linse. `--desktop-glass-live` verwendet die Linse mit Mitlesen. Der bisherige Aufruf `--desktop-glass` bleibt ein eigener Vergleich mit Wallpaper-Linse ohne Mitlesen. Er erwartet die gleiche Farbantwort wie der native Test, obwohl sich hier [74 Prozent Wallpaper](LIQUID_GLASS_RENDERER.md) mit dem echten Hintergrund mischen. Die Prüfschwellen bleiben gleich.
- `--desktop-glass-soak` zählt neben Dock, Start und Island genau dann eine weitere Glasfläche, wenn die separate Statuskapsel sichtbar ist. Die Prüfung umfasst auch deren Position, das Ausblenden der Startfläche und die Freigabe sämtlicher Fenster beim Beenden.

**29. Dezember 2026 · 0.36.11.** `--desktop-suction` prüft ohne Bildordner zusätzlich beide Gegenklicks mit 80 ms Abstand zum erkannten Flug. Im Testprozess zählen die Starts, die ursprüngliche Fensterposition und die Rückkehr der Dock-Kachel. Bei Filmaufnahmen mit Bildordner bleibt der bisherige langsame Ablauf erhalten. Die gemeldeten Taktwerte sind interne Messungen. Für die sichtbare Landung auch `--desktop-arrival` ausführen.

**29. Dezember 2026 · lokaler Island-Test.** `--desktop-island-open` nutzt den primären Bildschirm, eine einfarbige Testfläche, die kompakte Höhe der Menüleiste und echtes Hover. Er verlangt vor jedem der drei Öffnungsvorgänge ein vorbereitetes Live-Raster und beim ersten Größenwechsel ein Hintergrundbild. Über 1,45 Sekunden vergleicht er den per Bildschirmkopie erfassten Rand mit der letzten Aufnahme. Nur eine Zielhöhe ist erlaubt. Die letzte Abweichung über vier Pixel darf höchstens 500 ms nach Beginn liegen. Das ist eine Prüfgrenze für diese Testszene, keine vom Nutzer vorgegebene Wartezeit. Live-Glas muss auf dem Testsystem verfügbar sein.

**29. Dezember 2026 · 0.36.9.** `--desktop-smooth-live` schaltet vor dem vorhandenen Filmtest die Linse und das Live-Glas ein. `--desktop-smooth` behält seine bisherige Konfiguration als Vergleich. Als zweites Argument ist jeweils ein lokaler Ausgabeordner für die Bildfolgen möglich. Beide Läufe nacheinander ohne zweite NexShell-Instanz am interaktiven Windows-Desktop ausführen. Die Tests bewegen den Zeiger und erfassen Bildschirmbereiche. Die Live-Variante erlaubt weiterhin den normalen Rückfall auf die Bilddatei. [Messwerte und Grenzen](PERFORMANCE_AUDIT.md)

0.29.0 ergänzt `--desktop-phone-home` (Phone Connect im eigenen WLAN mit einem echten Browser ohne sicheren Kontext, 20 MiB hin und 5 MiB zurück) und `--desktop-dock-hover` (beide Dock-Enden in jedem Bild, Klickdurchlass aus einem fremden Prozess). Offen bleiben ein echtes Smartphone und die Windows-Rückfrage bei **Zugriff erlauben**.

0.15.0 ergänzt Pin-/Monitor-Migration und den interaktiven Windows-Test `--desktop-simplification` für zwei Dock-Platzierungen, Panelrouting, 1.000 virtuelle App-Zeilen und eine neutrale pausierte Mediensitzung. `--desktop-preview` prüft zusätzlich die Wartezeit ohne Titelblitz. [Abnahme](PRODUCT_ACCEPTANCE_0.15.0.md#prüfungen)

0.14.0 ergänzt die WPF-Prüfung für Settings-Routen, Suche und Windows-Icons. `--desktop-island-return` benutzt echte Mausklicks und prüft tatsächliche Zeigerposition, Rücknavigation, Wiederbetreten und Außenklick. [Bericht](PRODUCT_ACCEPTANCE_0.14.0.md)

## 0.13.0 · Adaptive Island

Die getrennte Desktop-Prüfung umfasst den Rückweg **Standard → Module → Notizen → Module → Standard**, echte Zeigerbewegung, tatsächliche Hardwaremesswerte, Start sowie Control Center und Bluetooth im experimentellen Ersatzmodus. Die vollständige Abnahme trennt diese Beobachtungen von Modelltests und offenen Hardware- sowie Crash-Szenarien. [Protokoll](PRODUCT_ACCEPTANCE_0.13.0.md)

88 Core-Prüfungen, beide WPF-Prüfgruppen und Windows-CI bestanden. Der lokale Pakettest bestätigte die Installation von 0.12.2 auf 0.13.0 mit Neustart und Datenerhalt. Der alte Update-Code nahm den veröffentlichten Download mit passender Signatur an. [Paketabnahme](PRODUCT_ACCEPTANCE_0.13.0.md#veröffentlichung)

Die nachgelagerte Desktop-Regression bestand für Live-Glass, Auflösung und Position auf zwei Monitoren mit 96 DPI, echte native Vorschauen, App-Start und die Freigabe nach 90 Animationen. Das Tastatur-Fixture erhielt beim ersten Durchlauf keine Tastenereignisse. Nach einem echten Klick in die Suche und verifiziertem Windows-Vordergrund bestanden Tab-Navigation und Mausklick-Fokus. [Messwerte](PERFORMANCE_AUDIT.md#0130--desktop-regression)

## 0.12.2 · Taskleisten-Test und Fokus

`--desktop-focus` führt echtes Tab und einen Mausklick im neutralen Launcher-Fenster aus. Der zeitbegrenzte Taskleisten-Test aus dem regulären Settings Center umfasste Blockade bei festem Rand, vorübergehende 84-Pixel-Reservierung, 4-Pixel-Dock-Abstand, Journal, nach 25 Sekunden freigegebenen Arbeitsbereich und Wiederherstellung der ursprünglichen Windows-Einstellung. [Testprotokoll](PRODUCT_ACCEPTANCE_0.12.2.md)

83 Core-Prüfungen, beide WPF-Prüfgruppen und Windows-CI bestanden. Ein getrenntes Upgrade von 0.12.1 auf 0.12.2 bestätigte Setup-Wartezeit, Neustart und Datenerhalt. In der regulären 0.12.1 bot das Settings Center die Beta an. Deren Update-Code verifizierte öffentliche Signatur und Prüfsumme. [Installierte Anwendung](PRODUCT_ACCEPTANCE_0.12.2.md#installierte-anwendung-und-veröffentlichung)

## 0.12.1 · Desktop und Start

`--desktop-glass` prüft zusätzlich die erste Host-Platzierung, die tatsächliche Flyout-Geometrie, drei Audio-Themes und eine einzige Fokus-Anzeige. `--desktop-launch` prüft Start und Windows-Fensterübergang mit einem zeitverzögerten neutralen Prozess sowie Fehler und reduzierte Bewegung mit einem Testadapter. Energieaktionen werden automatisiert über einen Adapter geprüft. [Abnahme](PRODUCT_ACCEPTANCE_0.12.1.md)

**27. Dezember 2026:** `--desktop-glass` meldete beim Control Center eine zu schwache Hintergrundreaktion (35 statt 36). Das Glas war in Ordnung. Der Mauszeiger stand noch auf der WLAN-Kachel, die dann wie vorgesehen aufleuchtet, und einzelne Messungen lasen noch den vorherigen Hintergrund. Die Prüfung stellt den Zeiger jetzt an den Rand und wartet, bis sich die Farbe geändert hat. Die Grenzwerte sind unverändert. Drei Läufe mit verschiedenen Startpositionen des Zeigers bestanden.

Der installierte Ausgangsbuild 0.12.0 zeigte die Beta im Settings Center. Der öffentliche Download bestand die Signatur- und SHA-256-Prüfung mit dem Code aus 0.12.0. Das getrennte Setup-Upgrade erhielt das Testprofil und startete 0.12.1 automatisch. NexShell Start wurde dort über das reguläre Suchkürzel geöffnet. [Installierte Anwendung](PRODUCT_ACCEPTANCE_0.12.1.md#installierte-anwendung-und-veröffentlichung)

## 0.12.0 · Nachprüfung nach Beta 1

`--desktop-glass-placement` reproduzierte auf dem Beta-Stand eine verzögerte bzw. fehlende Positionsaktualisierung ohne Größenänderung. Nach der Korrektur stimmten die Windows-Rechtecke auf beiden angeschlossenen Bildschirmen mit 96 DPI, beim Verschieben ohne Resize, beim Bildschirmwechsel und nach erneutem Einblenden. `--desktop-glass-soak` kontrollierte bei 90 animierten Wechseln native Fensteranzahl, Identität, Sichtbarkeit und Freigabe. Die separate Produktabnahme von gemischter DPI, mehreren Windows-Versionen und VM-Recovery bleibt offen. [Versuchsaufbau](PRODUCT_ACCEPTANCE_0.12.0.md#nachprüfung-nach-beta-1) · [Ressourcen](PERFORMANCE_AUDIT.md#0120--nachprüfung-mit-90-wechseln)

Der lokale Release-Build startete mit eigenem QA-Profil und öffnete Settings Center, Dynamic Island und Smart Dock mit zwei sichtbaren nativen Materialfenstern. Die Desktop-Regressionsprüfungen bestätigten Live-Blur, beide DWM-Fensterbilder und die Freigabe beim Wechsel zu iPhone Black. Beim Zurückschalten kehrte der Live-Blur zurück. 83 Core-Prüfungen und beide WPF-Prüfgruppen bestanden bei einem Build ohne Fehler oder Warnungen.

## 0.12.0 · Live-Weichzeichnung und Recovery-Modell

83 Core-Prüfungen und beide WPF-Prüfgruppen bestanden. Der Desktop-Test prüfte die Weichzeichnung über neutralen echten Hintergründen sowie zwei native DWM-Livebilder im Dock. Der GPU-Versuch hat Kantenverschiebung einer eigenen Textur nachgewiesen. Der unabhängige Taskleisten-Guard wurde gebaut. Windows-Shell-Wiederherstellung ist weiterhin eine separate VM-Abnahme. [Prüfprotokoll](PRODUCT_ACCEPTANCE_0.12.0.md) · [Recovery-Matrix](TASKBAR_RECOVERY_LAB.md)

Die Windows-CI für `0300944` war erfolgreich. Die installierte 0.11.0 zeigte bei aktiviertem Beta-Kanal „Vorabversion 0.12.0-beta.1 verfügbar“ und „Herunterladen und installieren“. Deren Update-Code verifizierte die RSA-PSS-Signatur und lud 66.488.975 Byte mit übereinstimmendem SHA-256. Der isolierte Inno-Test verwendete eine separate Produkt-ID und denselben 0.12.0-Payload. Er wartete auf den Guard, startete 0.12.0, stellte aktive Material-HWNDs für Dock und Island bereit, behielt die Einstellungen bytegenau und ließ sich danach sauber entfernen. [GitHub Actions](https://github.com/Phantom-35/NexShell/actions/runs/47356972354)

## 0.11.0 · Gemeinsames Glas und echter Dock-Hover

Windows 11 x64. Der echte Dock-Slot mit Magnification öffnete eine Live-Vorschau mit zwei externen neutralen HWNDs. Zwei unterschiedliche Bildfarben, Zeigerübergang, Klick-Aktivierung und Host-Freigabe wurden geprüft. Der Glasversuch prüfte kompakte und erweiterte Island, Dock, Launcher, Control Center und Bluetooth unter drei Live-Hintergründen. Automatische Tests materialisieren WPF-Schalter und Launcher und verwenden für Energieaktionen Testadapter. Gemischte DPI, geschützte Vorschauquellen und isolierter Windows-Crash bleiben offen. [Ablauf](PRODUCT_ACCEPTANCE_0.11.0.md)

82 Core-Prüfungen und beide WPF-Prüfgruppen bestanden. Release und CI liefen ohne Buildfehler oder Warnungen. Das QA-Setup verwendete eine separate Produkt-ID und denselben veröffentlichten App-Build. Das Upgrade von 0.10.10 wartete auf den Setup-Guard, startete 0.11.0 neu und erhielt die Einstellungen bytegenau. Über das echte globale App-Suchkürzel wurde der Launcher der installierten Beta geöffnet. Die regulär installierte 0.10.10 zeigte die Beta und die Schaltfläche „Herunterladen und installieren“. Deren veröffentlichter Updater-Code akzeptierte die RSA-PSS-Signatur und lud alle 66.480.502 Byte mit passendem SHA-256. [GitHub Actions](https://github.com/Phantom-35/NexShell/actions/runs/47349744437)

## 0.10.10 · Korrigierter WPF-Schalter

Eine praktische Kontrolle der Control-Center-Komponente mit dem Windows-Bluetooth-Adapter reproduzierte in 0.10.9 den Zugriff auf einen durch die WPF-Vorlage eingefrorenen TranslateTransform. Jede Schalterinstanz erzeugt ihren Transform nach dem Anwenden der Vorlage. Der neue WPF-Test instanziiert das tatsächliche Template, prüft den unbekannten Zustand, bestätigte Statuswechsel und die Accessible-Toggle-Aktion. Der Regressionstest ist Teil von Beta-Build und CI.

Mit der korrigierten Produktkomponente wurden Bluetooth, WLAN, Audio, Barrierefreiheit, Anzeige, Energie, Flugzeugmodus, Nachtmodus, weitere Aktionen und die Startseite auf Windows geöffnet. Bluetooth meldete einen bestätigten Funkzustand. WLAN zeigte in der Testumgebung seinen nicht verfügbaren Zustand. Keine Funk-, Lautstärke- oder Berechtigungsänderungen ausgelöst.

Der installierte 0.10.8-Build zeigte „Vorabversion 0.10.10-beta.1 verfügbar“ und „Herunterladen und installieren“. Dessen Update-Code prüfte die veröffentlichte RSA-PSS-Signatur und lud alle 66.474.326 Byte mit passendem SHA-256. Der getrennte QA-Installer aktualisierte 0.10.9 auf 0.10.10, wartete auf die Freigabe des Setup-Guards, startete die App neu und bewahrte die Testeinstellungen bytegenau. [GitHub Actions](https://github.com/Phantom-35/NexShell/actions/runs/47305761331)

## 0.10.9 · Glas und Vorschauen

Release-Build und 82 automatisierte Prüfungen einschließlich Island-Dichte und Vorschauanordnung. Desktop-Vergleich des installierten 0.10.8-Programms und des 0.10.9-Builds. Der native DWM-Test mit drei neutralen WPF-Fenstern bestätigte zwei sichtbare Bilder, eine Live-Aktualisierung des Bildinhalts, einen Titel-Fallback für das minimierte Fenster sowie Fokus- und Ressourcenverhalten. [Versuchsaufbau und offene Abnahme](VISUAL_QUALITY_AUDIT_0.10.9.md#abnahme)

Die produktiv installierte 0.10.8 zeigte nach Wahl der Vorabversionen „Vorabversion 0.10.9-beta.1 verfügbar“ und „Herunterladen und installieren“. Deren veröffentlichter Updater-Code akzeptierte Metadaten und RSA-PSS-Signatur. Der öffentliche Installer hatte 66.476.448 Byte und entsprach dem lokalen Release-SHA-256. Der separate Installer-Test mit eigener Produkt-ID bestätigte Wartesynchronisation, Upgrade, Neustart und identische Profileinstellungen. Das normale Installationsverzeichnis wurde dabei nicht umgeschrieben. [Prüflauf auf GitHub](https://github.com/Phantom-35/NexShell/actions/runs/47304733175)

## 0.10.8 · Glas, Control Center und Interaktion

Windows 11 x64 Build 26300. Release-Build mit 0 Warnungen und 0 Fehlern. 80 automatisierte Prüfungen einschließlich Glasdichte, kompakter und erweiterter Linse, Konfigurationsmigration sowie unabhängig gespeichertem iPhone-Black-Modus.

Mit neutralem Vorschauprofil im Windows-Desktop geprüft: Control Center, zwei echte aktive Audioausgänge mit markiertem Standardgerät, Bluetooth-Funkstatus und Detailseite, fehlender WLAN-Funkpfad, Rücknavigation und Escape, Barrierefreiheitsansicht, Anzeigezielwahl auf zwei Bildschirmen, manueller Wechsel zu Schwarz sowie Maus- und Tastaturinteraktion an einem Settings-Schalter. Die Audioeinstellungen wurden nur gelesen. Funk, Barrierefreiheit und Hardwarehelligkeit wurden während dieser Prüfung nicht umgeschaltet.

Mit eigener stummer Browser-Mediensitzung wurden in der schwarzen Island zwei unterschiedliche echte Cover, Quellenwahl, vorheriger und nächster Titel sowie ein Sprung auf Sekunde 60 geprüft. Windows lieferte für ein Medium ohne eigenes Cover das Browserlogo. Das dient als gemeldeter Quelleneingang. Die Glashülle sowie der Schwarzmodus wurden visuell mit neutralen Vergleichsdaten geprüft.

Die kurze Prozessstichprobe mit Settings und beiden Overlays lag bei 191,0 MiB Working Set und 130,3 MiB Private Bytes vor dem Öffnen, bei 204,9/146,2 MiB mit offenem Control Center und bei 236,3/197,9 MiB nach mehreren Ansichtswechseln und der Settings-Vorschau. Das sind Zustände innerhalb einer einzelnen Bedienfolge, keine Leckaussage. Nicht verifiziert sind Langzeitverhalten, GPU-Framezeiten, gemischte DPI, WLAN-Verbindungswechsel und DDC/CI-Schreibvorgänge.

Der Vergleich am neutralen Raster und DWM-Attributversuch sind separat dokumentiert. Win+A ließ sich in der Desktop-Sitzung auslösen, der transiente Windows-Systemhost war für die gezielte Fensterinspektion nicht adressierbar. Der Layoutvergleich verwendet die Benutzerreferenz und die dokumentierte Windows-Bedienlogik. [Render- und Prototypbericht](LIQUID_GLASS_RENDERER.md) · [Control Center](NATIVE_CONTROL_CENTER.md)

Automatisierter GitHub-Windows-Build aus `02827f4` erfolgreich. Die installierte Version 0.10.7 fand im Beta-Kanal 0.10.8 und zeigte **Herunterladen und installieren**. Der ausgelieferte 0.10.7-Downloader bezog 66.472.062 Bytes von GitHub, prüfte SHA-256 und setzte die Internetmarkierung. Die abgetrennte RSA-PSS-Signatur wurde mit dem eingebetteten Schlüssel und dem tatsächlichen Tag geprüft. Die getrennte QA-Installation bestätigte Warten auf den Mutex, Upgrade, Neustart und bytegleiche Einstellungen. Die reguläre Installation blieb bei 0.10.7. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.8-beta.1) · [GitHub Actions](https://github.com/Phantom-35/NexShell/actions/runs/47299769646)

## 0.10.7 · Launcher und Medien

Windows 11 x64 Build 26300. Der Release-Build hatte 0 Warnungen und 0 Fehler. 78 von 78 automatisierten Prüfungen bestanden, darunter benannte, abgekürzte und fehlertolerante Suche, zeitabhängige Rangfolge, erlernte Übergänge, ausgeschlossene oder entfernte Apps, begrenzte Historie und Löschung. Die Rangfolgenprüfung verwendete kontrollierte lokale Testdaten.

Mit neutralem Vorschauprofil im Windows-Desktop geprüft: 251 erkannte Apps, A–Z-Liste, Maus- und Tastaturöffnung, stabiler Launcher-Umriss beim Wechsel zur Tippfehlersuche, Richtungswechsel am Mausrad, Escape, Außenklick, tatsächlicher Calculator-Start per Enter, Modulauswahl und flache Aufgabenfilter. Beim Öffnen ohne Opt-in entstand keine Lernhistorie.

Mit dem fertig veröffentlichten App-Build funktionierte auch das Anpinnen eines Windows-Katalogeintrags über die per Rechtsklick eingeblendete Inline-Aktion.

Die Lernprobe nutzte tatsächliche Vordergrundwechsel zwischen Calculator und einem eigenen Testbild in Paint. Danach erschienen personalisierte Vorschläge. Entschlüsselte Stichproben des separat erstellten DPAPI-Speichers bestätigten vier bis fünf Ereignisse und mindestens einen Übergang. Der Rechtsklick-Ausschluss wurde gespeichert. Die Löschaktion in den Launcher-Einstellungen entfernte die DPAPI-Datei.

Chrome lieferte eine tatsächliche Windows-Mediensitzung mit lokalem, stummem Testaudio. Zwei eigene Testcover waren im Thumbnail und großflächig in der Island sichtbar. Next und Previous wechselten Titel und Cover. Der Sprung in der Mitte der 2-Minuten-Wiedergabe wurde sowohl vom Browser als auch in der Island mit 1:00 bestätigt. Ohne Artwork-Metadaten lieferte Chrome sein Quellenlogo als Bild. Der neutrale Zustand greift, wenn Windows kein Bild liefert. Spotify, physisches Precision-Touchpad, Narrator, gemischte DPI und eine vollständige Frame- oder Gerätematrix bleiben offen.

Das Settings Center der regulär installierten 0.10.6 meldete **0.10.7-beta.1** und bot **Herunterladen und installieren** an. Die Suche im stabilen Kanal blieb bei 0.10.5. Der 0.10.6-Downloader bezog 66.454.210 Bytes vom öffentlichen GitHub-Release und bestätigte SHA-256 und Windows-Internetmarkierung. Die abgetrennte RSA-PSS-Signatur stimmte mit dem eingebetteten 0.10.6-Schlüssel überein und war an den exakten Beta-Tag gebunden. Die getrennte QA-Installation prüfte 0.10.6 → 0.10.7, Warten auf den Abschalt-Mutex, automatischen Neustart, unveränderte Profilbytes und Entfernung des QA-Setups. Auf der regulären Installation wurde die angebotene Installation nicht ausgelöst. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.7-beta.1) · [GitHub Actions](https://github.com/Phantom-35/NexShell/actions/runs/47187533622)

## 0.10.6 · Desktop und Fokus

Windows 11 x64 Build 26300. Der Release-Build und der self-contained Windows-x64-Publish mit NuGet-Audit waren erfolgreich. 0 Build-Warnungen, 0 Build-Fehler, 75 von 75 automatisierten Prüfungen bestanden.

Mit neutralem Vorschauprofil geprüft: konstante Dock-Geometrie beim Überfahren von sechs Slot-Positionen, App-Suche und Escape, Klick auf das Dock-Zahnrad, Gaming und Fokus, Dock beim Fokusstart ausgeblendet und nach Pause wieder sichtbar, Schließen der Weltuhr durch Außenklick, Wechsel zwischen Weltuhr, Dateiablage und Aufgaben sowie Quick Note. Screenshots zeigen Suche, Fokus und Notizeditor. Offen bleiben echte Medienwiedergabe mit Coverwechsel und Seek, Mikrofon, WLAN-Namensabfrage, Bluetooth-Hardware, gemischte DPI und längere Laufzeitmessungen.

Öffentliche Release-Prüfung mit dem Parser und Downloader von 0.10.5. Die GitHub-Liste lieferte `0.10.6-beta.1` ausschließlich mit aktivierter Vorabversionsoption. Die stabile Route lieferte 0.10.5. Die RSA-PSS-Signatur war mit dem eingebetteten Schlüssel gültig und wurde für einen anderen Tag verworfen. Der Downloader übertrug 66.446.298 Bytes, prüfte SHA-256 und setzte die Windows-Internetmarkierung.

Praktischer Upgrade-Test mit separater QA-AppId und neutralem Profil. Setup 0.10.6 wartete auf den gehaltenen Abschalt-Mutex, ersetzte nach Freigabe 0.10.5 und startete 0.10.6 mit demselben Testprofil. Die Einstellungsdatei blieb bytegleich. Die QA-Installation wurde anschließend entfernt. Netzdownload und Installer-Übergabe wurden getrennt geprüft.

## 0.10.5 · Interaktion und Stabilität

Windows 11 x64 Build 26300. Release-Build mit 0 Warnungen und 0 Fehlern. Alle 74 Prüfungen bestanden, einschließlich zusätzlicher Fälle für Paketname/-quelle, Kanal, Größe und Digest. Mit neutralem Vorschauprofil waren im Windows-Desktop die Dock-Fenstergrenzen bei zwölf Zeigerbewegungen konstant. Die Suche blieb bei verlassenem Panel an ihrer Position geöffnet. Ein tatsächlicher Klick auf das Zahnrad in der Schnellsteuerung öffnete das Settings Center. Gaming und Fokus wurden direkt in der Island umgeschaltet. Weltuhr, Dateiablage, Aufgaben und Quick Note wurden über die integrierte Navigation geöffnet und als Fensterausschnitte geprüft. Kein Schreibzugriff auf persönliche Produktivitätsdaten.

Der integrierte Downloadpfad übertrug das veröffentlichte 0.10.4-Paket real von GitHub. Dateigröße, SHA-256 und Windows-Internetmarkierung waren korrekt. Ein kontrollierter falscher SHA-256 bei realer Übertragung erzeugte keine Setup-Datei und ließ keine Teildatei zurück. Ein vorab abgebrochener Request erzeugte ebenfalls kein Setup.

Der Signaturlauf von 0.10.5 bestätigte den eingebetteten öffentlichen Schlüssel, eine gültige RSA-PSS-Signatur und die Ablehnung derselben Signatur für einen anderen Tag. Die Upgrade-Übergabe in der QA-Installation blieb beim gehaltenen Mutex stehen. Nach Freigabe wurde von 0.10.4 auf 0.10.5 aktualisiert, NexShell neu gestartet und das Testprofil blieb bytegleich. Die vollständige Kette mit zwei öffentlichen, signierten Folgeversionen steht noch aus.

Mit separater QA-AppId praktisch geprüft: 0.10.4 installieren, auf 0.10.5 aktualisieren, Settings Center über das Ziel der Startmenü-Verknüpfung starten und die QA-Installation wieder entfernen. Die neutrale Konfiguration und die Einstellungsdatei der regulären Installation blieben bytegleich. Das normale Inno-Paket verwendet denselben 0.10.5-Payload.

Offen sind eine belastbare Frameanalyse, längere Wechselzyklen, echte Mikrofon-Hardware, Store-Icon-Matrix, gemischte DPI, Drag-and-drop, Fensterwechsel/Minimieren und die visuellen Gerätefälle früherer Phasen.

## 0.10.4 · Design Overhaul

Windows 11 x64 Build 26300. Der Release-Build mit Warnungen als Fehler meldete 0 Warnungen und 0 Fehler. 74 automatisierte Prüfungen bestanden. Die Notch-Prioritätsprüfung deckt zusätzlich das Opt-in, das Ausblenden des Kopierhinweises bei erweiterter Island und den Vorrang anderer Hinweise ab.

Mit einem neutralen lokalen Profil in UI Automation geprüft: Settings-Fensterstart, Navigation zu Dynamic Island, Speichern der Größenstufe 120 %, zwei schnelle Toggle-Aktionen und Einzelinstanz. Aufnahmen stammen ausschließlich aus dem Settings-Fenster. Dunkel, hell und 0.10.3 wurden als getrennte Vergleichsaufnahmen geprüft. In kurzen Stichproben lag das Working Set mit ausgeblendeten Overlays bei etwa 181 MiB (0.10.3 und 0.10.4). Nach der Interaktionsstichprobe lag 0.10.4 bei rund 186 MiB. Das ist keine Framezeit- oder Langzeitmessung. Bewegungsqualität per Frameanalyse, Overlay-Modulabnahmen, reale DPI-Wechsel und Hardwarefälle stehen weiter aus.

Mit separater QA-AppId praktisch geprüft: frische Installation und Deinstallation von 0.10.4, Installation von 0.10.0, Upgrade auf 0.10.4, Start des Ziels der Startmenü-Verknüpfung mit isoliertem Profil, Einzelinstanz und erneute Deinstallation. Die neutralen Einstellungen blieben beim Upgrade und beim Deinstallieren bytegleich erhalten. Die Einstellungen der regulär installierten Version 0.10.3 blieben ebenfalls bytegleich. Das normale Paket wurde separat aus demselben Quellcommit gebaut und liegt unsigniert mit SHA-256-Datei vor.

Mit aktivierten Overlays meldete Windows UI Automation im selben Prozess beide Overlay-Fenster. Zwei unmittelbar aufeinanderfolgende Aufrufe der Island-Aktion mit 90 ms Abstand liefen ohne protokollierten Fehler. Der Working Set lag in dieser einzelnen Stichprobe bei 214,8 MiB. Der Test misst keine visuellen Frames und ersetzt weder die Hover- noch die Magnification-Abnahme.

## 0.10.3 · Startkorrektur

Windows 11 x64 Build 26300. Das lokale Protokoll von 0.10.2 dokumentierte eine `InvalidOperationException` in `SettingsSwitchState` beim Laden des Settings Centers. Nach der Korrektur öffnete der Release-Build das Settings Center mit einem neutralen Testprofil und ausgeblendeter Island sowie ausgeblendetem Dock. Das Startprotokoll meldete die Oberflächen als bereit und der Prozess blieb aktiv.


## 0.10.1 · UX Polish

Release-Build und Regressionstests im Checkout von 0.10.1. Die vorhandene Layoutprüfung deckt zusätzlich kompakte Modulmaße, Wachstum beim Bearbeiten und konfigurierten Medienplatz ab. Den Umfang des Prozessstarts und die offenen Prüfungen am tatsächlichen Desktop dokumentiert der [UX-Polish-Bericht](UX_POLISH.md).

## 0.10.2 · Update-Suche

Windows 11 x64 Build 26300. Öffentliche HTTPS-Abfrage am 2. Dezember 2026: `/releases?per_page=20` lieferte `[]`, während `/releases/latest` und `/releases/tags/0.10.1` das stabile Release mit Setup und SHA-256-Anhang lieferten. Die stabile Suche wechselt daher auf `/releases/latest`; JSON-Auswahl akzeptiert sowohl ein einzelnes Release-Objekt als auch eine Liste. Modelltests decken gleich-versionige stabile Releases ab, damit NexShell seine eigene installierte Version nicht erneut als Update meldet. Danach bestand der Windows-Release-Build mit Warnungen als Fehler mit 0 Warnungen und 0 Fehlern; 74 von 74 automatisierten Prüfungen bestanden. Das selbstenthaltende Setup 0.10.2 wurde gebaut und auf GitHub als stabiles Release mit SHA-256-Datei veröffentlicht. Die GitHub-Action wurde beim Push nicht ausgelöst; die Releaseprüfung lief lokal mit `scripts/Build-Beta.ps1` einschließlich Build, Tests, Publish und Installerkompilierung.

## Phase 10 · Beta und Installer

- Windows 11 x64 Build 26300. .NET SDK 11.0.100 und Microsoft .NET, Desktop und ASP.NET Core 10.0.15. Windows-Release-Build ohne Warnungen und Fehler. 74 automatisierte Fälle einschließlich Phone-TLS, OBS-Loopback, Onboarding-Migration und Update-Validierung. NuGet Audit sah keine bekannten Paket-Advisories.
- Vergleich und Installationsprüfung liefen ohne künstliches Hintergrundfenster. Beide Overlay-HWNDs waren sichtbar, der Wallpaper-Pfad und das Taskleisten-HWND blieben gleich. Das installierte QA-Paket startete seine beiden Overlays und zeigte im frischen Profil die Willkommen-Karte. Nach dem Schließen blieb sie beim Neustart ausgeblendet. In einem migrierten 0.9.0-Profil blieb sie ebenfalls geschlossen. Der zweite Prozess aktivierte die vorhandene Settings-Instanz und beendete sich.
- Windows-Setup mit eigenem QA-AppId, Programmpfad, Startmenü-/Desktop-Einträgen und Testprofil. Neuinstallation von 0.9.0, Upgrade auf 0.10.0, Schutz vor Downgrade, geordneter Stopp, erneuter Start und anschließende Deinstallation bestanden. Der Startmenü-Link adressierte direkt NexShell.exe. Der QA-Uninstaller entfernte seine Registrierung, Dateien, beide Verknüpfungen und ausschließlich seinen Run-Eintrag. Der Profilmarker und die im Testprofil gespeicherte Konfiguration blieben erhalten. Interaktive Datenlöschung und ein echter Anmeldezyklus waren nicht Bestandteil dieses Laufs.
- Die manuelle Update-Suche erreichte auf dem Windows-Desktop die offizielle GitHub-API. Das Repository lieferte eine leere Release-Liste. Die UI zeigte deshalb keinen verfügbaren Download an. Entwurf, Kanalwahl, Downgrade und fremde URLs wurden mit lokalen Metadatenfällen geprüft.
- Echte ETW-Erfassung ist für den vorliegenden Standardbenutzer weiterhin nicht abgenommen. Der PresentMon-CSV-Replay und der RTSS-Provider mit kontrollierten Daten bleiben getrennt von Spielmessungen. Reales iOS, Android, PowerPoint, Live-OBS, Kamera, Mikrofon und autorisierte Chat-Konten bleiben offen. [Vollständige Abnahmematrix](MANUAL_ACCEPTANCE.md)

### Vergleich 0.9.0 / 0.10.0

Selbstenthaltende Builds mit je rund 137 Sekunden auf demselben tatsächlichen Desktop. 55 Sekunden Leerlauf, 18 Wechsel zwischen Datenschutz und Medien, Dock-Hover und 55 Sekunden Ruhe. Die CPU-Angabe ist die kumulierte Prozesszeit seit Programmstart. Messpunkte stammen aus einem einzelnen Lauf je Version.

| Zustand | Working Set 0.9.0 / 0.10.0 | Private Bytes 0.9.0 / 0.10.0 | CPU 0.9.0 / 0.10.0 | GDI / USER 0.9.0 → 0.10.0 |
| --- | ---: | ---: | ---: | --- |
| Fenster bereit, je ca. 1,2 s | 188,1 / 189,7 MiB | 108,8 / 111,2 MiB | 1,22 / 1,31 s | 46 / 58 → 46 / 59 |
| Leerlauf, ca. 57 s | 202,8 / 204,6 MiB | 113,2 / 116,2 MiB | 1,53 / 1,61 s | 82 / 49 → 82 / 51 |
| Nach 18 Wechseln | 244,0 / 240,5 MiB | 172,1 / 156,5 MiB | 8,50 / 7,48 s | 82 / 55 → 82 / 52 |
| Nach erneuter Ruhe | 239,9 / 241,5 MiB | 170,7 / 156,6 MiB | 8,55 / 11,52 s | 82 / 49 → 82 / 55 |

Der zuletzt gemeldete Managed Heap lag bei 11,3 / 9,2 MiB. GC-Commit am Ende 30,5 / 31,7 MiB. Private Bytes waren in der Beta nach den Wechseln 15,6 MiB niedriger. Im Ruheabschnitt enthielt die Beta zusätzliche Prozess-CPU-Zeit. Aus dieser Einzelreihe lässt sich weder ein genereller CPU-Vorteil noch Leckfreiheit ableiten. DWM-, GPU- und native Allokationskosten müssen separat erhoben werden. Die Qualitätseinstellungen wurden für den Vergleich beibehalten. [Performance-Audit](PERFORMANCE_AUDIT.md)

## Phase 9 · Privacy und Streaming

### Baseline und automatisierte Prüfungen

Windows 11 x64 Build 26300, .NET SDK 11.0.100, Release gegen .NET 10 Desktop. Der geprüfte 0.8.0-Stand hatte 0 Warnungen, 0 Fehler und 67 von 67 Tests. Commit `d3291cb` wurde auf `Phantom-35/NexShell:main` gepusht und mit dem Remote-Hash verglichen. 0.9.0 erreicht 0 Warnungen, 0 Fehler und 72 von 72 Prüfungen. Die zusätzlichen Prüfungen decken Opt-in, Kürzel, Profilausschluss, Zeitgrenze und separate OBS-Bestätigung, Zustandspriorität, RTSS-Bounds/Ziel/Frische, Chat-Textgrenzen und einen echten lokalen WebSocket mit synthetischem OBS-Protokoll ab.

### Windows-Desktop

- Die bestehende Island zeigte die integrierte Datenschutzansicht, Kamera, Streaming und Chat. **Ctrl + Alt + M** erreichte NexShell im Windows-Desktop und zeigte das fehlende Standardmikrofon. Der Core-Audio-Aufruf bestätigte **NoDevice**. WinRT listete **0** Videoaufnahmegeräte. Mute-Wechsel, Wechsel des Standardaufnahmegeräts und echte Webcam-Bilder bleiben für geeignete Geräte zur Abnahme offen.
- Ein dedizierter lokaler OBS-v5-Testserver nutzte temporäre, synthetische Zugangsdaten. Die laufende Island verband sich per Loopback, zeigte den simulierten Aufnahmezustand, bestätigte dessen Stopp in der Island und trennte die Sitzung. Der automatisierte Protokolltest bestätigte Szenen- und Audioanfragen. DPAPI für das aktuelle Windows-Konto bestand einen separaten nativen Roundtrip. Auf dem Testsystem war keine verwendbare OBS-Studio-Instanz verfügbar. Es gab keinen öffentlichen Stream, keine reale Aufnahme und keinen Kontozugriff.
- Die Chat-Ansicht blieb ohne Autorisierung getrennt. Twitch und YouTube benötigten für eine echte Abnahme eigene freigegebene Projekte, Tokens und einen zugänglichen Stream. Die 7.3.5.28314-Installation von RTSS war vorhanden, jedoch ohne laufende RTSS-Sitzung. Der RTSS-Test nutzt kontrollierte Daten. Live-Spiel-FPS, RTSS-Frametime, Zugriff auf Live-ETW und Frame Generation bleiben offen.
- Die Tests lasen den Wiedergabepegel ausschließlich aus. Beim ursprünglichen Lauf wurden **0 %** abgelesen, beim späteren Abschlusslauf **50 %**. NexShell und die Testbefehle änderten die Wiedergabelaustärke dabei nicht.

Ein Nachlauf mit den direkt in der Island ausklappenden Geräte-, Szenen- und OBS-Audio-Listen bestätigte Anzeige, separate OBS-Bestätigung, Kürzel, Trennung, sechs Modulwechsel und reguläres Prozessende. Die neutralen Ansichten wurden visuell geprüft. Relative Markdown-Pfade und vollständige deutsche und englische Einträge wurden ebenfalls geprüft.

### Speicher- und Ressourcenreihe

Der etwa vierminütige Desktop-Lauf verwendete ein isoliertes Profil, 70 Sekunden zwischen den beiden Leerlaufproben, eine Loopback-OBS-Sitzung, 24 Wechsel zwischen Datenschutz, Kamera und Medien und erneut 70 Sekunden Ruhe nach Moduldeaktivierung. Die Kamera war mangels Gerät inaktiv, Chats waren getrennt. Private Bytes und Working Set stammen vom Windows-Prozesszustand. Die GPU-Angabe ist eine einzelne PDH-Engine-Stichprobe, CPU-Zeit kumuliert. Die Managed-Heap-Reihe nutzt `dotnet-counters` im Fünf-Sekunden-Takt. Die Prämissen für den Nachlauf sind in den Zahlen enthalten.

| Zustand | Working Set | Private Bytes | CPU-Zeit | GDI / USER / Handles | GPU |
| --- | ---: | ---: | ---: | ---: | ---: |
| Leerlauf am Anfang | 200,4 MiB | 113,6 MiB | 1,34 s | 82 / 53 / 984 | 0 % |
| Leerlauf nach 70 s | 201,9 MiB | 113,8 MiB | 1,47 s | 82 / 48 / 969 | 0 % |
| OBS-Testserver verbunden | 258,6 MiB | 144,0 MiB | 7,47 s | 86 / 56 / 1066 | 0,007 % |
| Nach 24 Modulwechseln | 274,7 MiB | 210,6 MiB | 16,53 s | 86 / 57 / 1072 | 0,003 % |
| Wieder deaktiviert, 70 s Ruhe | 273,8 MiB | 146,2 MiB | 18,72 s | 86 / 51 / 1056 | 0 % |

Der Managed Heap nach der jeweils zuletzt gemeldeten Collection lag anfangs bei 2,8 MiB, erreichte 20,5 MiB und lag in den letzten Proben bei 18,3 MiB. Der GC-Commit ging im selben Lauf von 8,2 auf 40,5 MiB. Private Bytes sanken in der Ruhephase um 64,4 MiB, der Working Set blieb erhöht. Die Reihe zeigt Last- und Ruhephasen, identifiziert aber kein konkretes Speicherleck. Es gab keine erzwungene GC oder Working-Set-Trims. Das Ziel von 150 MiB bleibt offen.

Für eine nächste freigegebene Untersuchung sind getrennte Setting-, Modul- und Glashüllen-Läufe mit identischen Profilen, längere Ruhephasen und native Allokationsstacks für WPF/WIC sinnvoll. DWM-Ressourcen, GPU-Speicher, aktive Webcam, tatsächliche Live-Chats und RTSS-Spielszenen benötigen getrennte Läufe. Die Reihen der Phase 8 weiter unten enthalten die Referenz für deaktiviertes und aktives Gaming. [OBS](OBS_INTEGRATION.md) · [Datenschutz](PRIVACY.md)

## Phase 8 · Gaming und Performance

### Release-Build und automatisierte Prüfungen

Windows 11 x64, ungepackter Release, .NET SDK 11.0.100 und Windows-Desktop-Runtime 10.0.15. Der mit Warnungen als Fehler konfigurierte Build meldete 0 Warnungen und 0 Fehler. Der Runner bestand 67 von 67 Prüfungen. Die sechs neuen Prüfungen decken Aktivierung und Einstellungen, RAM-/VRAM-Semantik und Mehradapterwahl, PresentMon-CSV und Prozessfilter, FPS und 1 % Low, begrenzte Historien und Sitzungen, Warnhysterese sowie die Priorität von Kopplungsanfragen und Datei-Drops ab.

Zusätzlich lieferte das offizielle, aufgezeichnete PresentMon-2.6.0-Referenz-CSV 43 auswertbare Intervalle für den ausgewählten Prozess. Die lokalen Modellfälle verwenden kontrollierte Testwerte. Der Referenz-Replay prüft Datenformat und Berechnung. Für Live-Presents ist die ETW-Aufzeichnung separat erforderlich. [PresentMon-Referenzdatei](https://github.com/GameTechDev/PresentMon/blob/v2.6.0/Tests/Gold/test_case_1_v1.csv)

### Windows-Desktop und Spiele

Das isolierte Desktop-Profil lief auf Windows 11 mit RTX 4060. In einem Testfenster wurden CPU, GPU, RAM, dedizierte VRAM-Nutzung und NVIDIA-Temperatur in der laufenden Island abgelesen. Eine Beispielprobe zeigte CPU 5 %, GPU 1 %, RAM 10,6 von 31,8 GiB, VRAM 0,6 von 7,8 GiB und 49 °C. Windows verweigerte dem Standardkonto die ETW-Live-Aufzeichnung. Der direkte PresentMon-Start und die Island meldeten dies. FPS und Frametime blieben unverfügbar. Die Windows-Lautstärke des aktiven Multimedia-Endpunkts wurde für die Tests auf 0 % gesetzt und geprüft.

Die praktische Prüfung bestätigte, dass die Einstellungssuche das Modul findet, dass der neue Inhalt im vorhandenen Island-HWND bleibt und dass der physische Klick zum Aktivieren des Gaming-Modus dem neutralen Vordergrundfenster den Fokus lässt. Die kompakte Anzeige zeigte gemessene GPU-/VRAM-Werte, Hover öffnete die Details und Verlassen klappte sie ein. Eine lokale Messung ließ sich starten und beenden. Neutrale Screenshots wurden für die dunkle Detailansicht, den CPU-Verlauf, die Sitzungszusammenfassung und den Kompaktmodus geprüft. Nach zwölf Hover- und Sitzungswechseln sowie Deaktivierung war kein PresentMon-Hilfsprozess mehr vorhanden. Die isolierte Anwendung beendete sich regulär.

Ein randloses Windows-Testfenster füllte den primären Bildschirm mit 1920 × 1080 Pixeln. Nach Aktivierung durch die Vollbild-Automatik wanderte dasselbe Island-HWND auf den physischen Zweitmonitor mit 1920 × 1200 Pixeln. Nach Verkleinerung des Testfensters auf 800 × 540 Pixel kehrte die Island zurück, und der Gaming-Modus endete. Der Test bestätigt randlose Fenstergeometrie unter DWM.

Euro Truck Simulator 2 wurde zweimal mit separatem Testverzeichnis gestartet und erzeugte vorübergehend ein Fenster. Dieses ließ sich in der Testumgebung nicht stabil als aktives Spielfenster verwenden. Eine belastbare Vergleichsfahrt für ETS2 und ein Lauf mit Microsoft Flight Simulator 2024 sind offen. Aus dem Spielstart und dem Referenz-Replay lassen sich keine Aussagen über Spiel-FPS, Frame Generation oder Anti-Cheat-Kompatibilität ableiten.

### Ressourcen und offene Abnahme

Desktop-Lauf mit getrenntem Profil, neutralem Grafik-Hintergrund und lokalen .NET-Laufzeitzählern im 5-Sekunden-Takt. Die Prozess-CPU-Zeit ist kumuliert. GPU-Werte sind Einzelproben der höchsten NexShell-Engine aus Windows-Leistungszählern.

| Zustand | Working Set | Private Bytes | Prozess-CPU | GDI / USER / Handles | GPU-Engine |
| --- | ---: | ---: | ---: | ---: | ---: |
| Monitoring deaktiviert, 24 s | 200,0 MiB | 111,7 MiB | 1,42 s | 82 / 49 / 980 | 0 % |
| Geöffnete Performance-Ansicht, 24 s | 250,5 MiB | 188,6 MiB | 6,48 s | 89 / 57 / 1123 | 0,009 % |
| Kompakter Gaming-Modus, 24 s | 252,9 MiB | 157,8 MiB | 8,05 s | 86 / 57 / 1104 | 0 % |
| Nach zwölf Panel- und Sitzungswechseln | 265,4 MiB | 200,8 MiB | 11,63 s | 86 / 60 / 1104 | 0,006 % |
| Wieder deaktiviert, 24 s | 273,5 MiB | 211,4 MiB | 12,67 s | 86 / 50 / 1079 | 0 % |

In den rund zwei Minuten lag der Managed Heap nach der jeweils letzten GC anfangs bei 2,8 MiB, zwischenzeitlich bei 17,3 MiB und im letzten Abschnitt bei 16,6 MiB. Der GC-Commit ging von 8,0 auf 39,5 MiB. Settings Center, UI Automation, WPF-Erstnutzung und wiederholte Modulwechsel liegen im selben Lauf. Der Anstieg lässt sich damit nicht allein dem Monitoring zuordnen. USER- und allgemeine Handles gingen nach Deaktivierung zurück. Der Working Set blieb erhöht. Die kurze Reihe weist kein bestimmtes Leck nach und erreicht das Ziel von 150 MiB nicht. Es wurden weder GC noch Working-Set-Trims erzwungen.

### Animierter Windows-Vergleich

Die gleiche neutral animierte WinForms-Szene lief je 16 Sekunden bei ausgeschaltetem, eingeschaltetem und wieder ausgeschaltetem Monitoring. Die beobachteten Abstände stammen von Zeichenaufrufen der Testszene. Sie beschreiben weder Frames eines Spiels noch tatsächlich dargestellte Frames.

| Reihenfolge | Zeichenintervalle | Mittel | P95 | NexShell-CPU pro logischem Kern | Working Set / Private Bytes |
| --- | ---: | ---: | ---: | ---: | ---: |
| Aus vor Gaming | 279 | 57,23 ms | 58,49 ms | 0,39 % | 197,4 / 112,7 MiB |
| Gaming an | 280 | 57,01 ms | 58,13 ms | 1,76 % | 246,6 / 146,1 MiB |
| Wieder aus | 280 | 57,01 ms | 58,07 ms | 0,10 % | 257,4 / 157,5 MiB |

Die drei GPU-Engine-Einzelproben für NexShell lagen bei 0 %. Der Vergleich dokumentiert den Aufwand der App in dieser Testszene. Für den Einfluss auf Spiel-FPS und DWM-Framezeiten fehlt eine Live-Aufzeichnung. Die helle kompakte Island und die ETW-Fehleranzeige mit isolierter PresentMon-Kopie wurden am finalen Windows-Build bestätigt.

Längere isolierte Reihen, DWM-Kosten, native Allokations-Traces, vergleichbare Spielszenen mit Live-ETW, exklusives Vollbild, unterschiedliche DPI, Monitor-Hotplug, Standby, Narrator, Spotify, DWM-Vorschauen, gleichzeitiger Fokus-Timer mit Spiel und die separate Alt-Tab-/Taskleistenabnahme bleiben offen. Die Smartphone- und PowerPoint-Abnahme aus Phase 7 bleibt ebenfalls offen.

[Gaming-Ansicht und Bedienung](GAMING.md) · [Datenquellen und Berechnungen](HARDWARE_MONITORING.md)

## Phase 7 · Phone Connect

### Release-Build und automatisierte Prüfungen

Ungepackter Windows-x64-Release mit .NET SDK 11.0.100, Desktop- und ASP.NET-Core-Runtime 10.0.15. Der mit Warnungen als Fehler konfigurierte Build endete ohne Warnungen oder Fehler. Der Runner bestand 61 von 61 Prüfungen einschließlich aller 56 bisherigen Regressionen. Ein separater selbstenthaltender Windows-x64-Publish wurde ebenfalls erzeugt. Phase 7 prüft Konfigurationsmigration und Profiltrennung, Pairinglaufzeit, Einmalverwendung, Widerruf, individuelle Berechtigungen, Pfadvalidierung, Größen- und Parallelitätsgrenzen, Abbrechen und Staging-Bereinigung.

Der Integrationstest verwendet einen echten Kestrel-HTTPS-Listener mit prozesslokaler Test-CA und einem passenden Zertifikat. Ein Client ohne CA-Vertrauen scheitert. Ein separat vertrauender Client prüft Host, Origin, Cookie, PC-Bestätigung, Upload mit expliziter lokaler Annahme und Zonenmarkierung, bytegenauen Download und Sitzungsabbruch. Nach Disposal ist der Socket geschlossen. Der native Windows-Steueradapter wird dabei durch einen Testadapter vertreten. Der Test installiert kein Root-Zertifikat und deaktiviert die normale TLS-Host-Prüfung nicht.

### Windows-Desktop und Smartphone

- Windows-Desktop mit isoliertem Profil. Phone Connect war nach Installation beziehungsweise Migration ausgeschaltet. Die Einstellungssuche fand das Modul. Nach dem Opt-in zeigte dasselbe Island-HWND den Phone-Connect-Bereich. Ein Startversuch ohne Zertifikats- und Netzkonfiguration wurde angezeigt und öffnete keinen Listener. Die Testinstanz ließ sich regulär beenden.
- Windows zeigte ein öffentliches physisches Ethernet-Netz und ein privates virtuelles Profil ohne passende RFC1918-Adresse. Die Anwendung meldete daher keine geeignete private Schnittstelle. Netzwerkprofile, Firewall und Zertifikatsspeicher wurden nicht verändert.
- Die mobile Oberfläche wurde als statische Vorschau in Desktop-Edge mit emulierten Touch-Viewports in Dunkel (390 CSS-Pixel) und Hell (360 CSS-Pixel) dargestellt. Beide Ansichten blieben ohne horizontalen Überlauf. Die tatsächliche QR-Aufnahme, eine LAN-Sitzung, die vollständige Shelf-Bedienkette mit einem Telefon, Dateiauswahl und Downloadverhalten auf iPhone/Safari und Android/Chrome, GSMTC über das Telefon, Mausgesten, PowerPoint sowie reale Netzwerk-, Sperr- und Standby-Wechsel bleiben zur Abnahme offen. Die Testumgebung hatte keine verbundenen physischen Smartphones.
- Ein isolierter Test des nativen Windows-Adapters bestätigte eine reale relative Cursorbewegung und die Ablehnung ungültiger Aktionen. Der PowerPoint-Test erzeugte eine leere Bildschirmpräsentation. Da das Fenster im Test nicht zuverlässig den Vordergrund hielt, wurde keine Foliensteuerung bestätigt.
- Die Vorphasenprüfungen für gemischte DPI, Monitor-Hotplug, Narrator, Spotify, DWM-Vorschauen und die separate Alt-Tab-/Taskleistenabnahme sind weiterhin offen. Die Phase erzeugt kein neues Modul-HWND.

### Ressourcenstichproben

| Windows-Desktop, 15 Sekunden | Working Set | Private Bytes | GDI / USER / Handles |
| --- | ---: | ---: | ---: |
| Standard, Phone Connect ausgeschaltet | 204,4 MiB | 131,6 MiB | 82 / 53 / 959 |
| Nach Einstellungen und geöffneter Island, Phone Connect eingeschaltet ohne Listener | 238,0 MiB | 188,7 MiB | 86 / 57 / 983 |

Ein Kontrolllauf aus dem tatsächlichen Repository lieferte nach zehn Sekunden 200,5 MiB Working Set und 111,7 MiB private Bytes bei ausgeschaltetem Modul sowie 235,6 und 178,0 MiB nach derselben Interaktion ohne Listener. Der zweite Desktop-Messpunkt folgt auf Settings Center und Island-Interaktionen. Er eignet sich nicht zur Isolation des Modulverbrauchs. Im ausgeschalteten Zustand und nach einem abgewiesenen Startversuch wurde kein Listener beobachtet. Lastmessungen mit eingeschalteter Fernsteuerung, wiederholten realen Kopplungen und DWM-/GPU-Animationen stehen aus. Das Ziel von 150 MiB bleibt offen.

| Separater TLS-Konsolenrunner | Working Set | Private Bytes | Prozess-CPU kumuliert |
| --- | ---: | ---: | ---: |
| Listener ohne Client | 78,1 MiB | 31,2 MiB | 688 ms |
| Authentifizierter Client | 83,3 MiB | 32,3 MiB | 750 ms |
| Nach Transfer und Test-Steuerbefehlen | 84,8 MiB | 33,7 MiB | 766 ms |
| Direkt nach Listener-Disposal | 86,1 MiB | 34,3 MiB | 781 ms |

Die Konsolenwerte stammen aus dem gesamten Testprozess einschließlich der zuvor ausgeführten Modelle und Kryptografie. Der Heap-Indikator war vor einer erfassten Collection in allen vier kurzen Stichproben bei null. Diese Werte zeigen die Lebenszyklusstationen und lassen keine Leckdiagnose zu. Der Code erzwingt keine Collection und trimmt den Speicher nicht. Mit dem Umgebungswert NEXSHELL_PHONE_TEST_METRICS=1 zeigt der reguläre Runner diese Stichproben an. [Threat Model](PHONE_CONNECT_SECURITY.md) · [Phone Connect](PHONE_CONNECT.md)


## Phase 6 · Integrated Widgets

Geprüft wurde der ungepackte WPF-Release x64 auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die Läufe verwendeten getrennte Profile, einen neutralen Hintergrund, eine synthetische lokale ICS-Datei und für den Wetterabruf die explizite Teststadt Berlin.

### Automatisierte Modelltests

Mit `-warnaserror` ergab der Release-Build 0 Warnungen und 0 Fehler. Der Konsolen-Runner bestand 56 von 56 Prüfungen. Die neun neuen Fälle prüfen die Migration, Opt-in, Trennung von Designprofilen und Nutzerdaten, ungültige und große Antworten, Timeout und Cancellation, Cache-Alter und Standortbezug, ICS-Wiederholungen, Ausnahmen und Grenzen, Zeitumstellungen und Viertelstunden, Timerfristen, Neustart und Hinweispriorität. HTTP-Verbindungsfehler und Zeit-/Standby-Sprünge sind dort simuliert.

### Tatsächliche Desktop- und Sichtprüfung

| Szenario | Beobachtung |
| --- | --- |
| Aufruf und Navigation | Eintritt über Desktop-Hover. Übersicht, Wetter, Agenda, Weltuhren und Timer teilen dasselbe UIA-HWND. In der Stichprobe meldete UI Automation genau die sichtbaren Hauptoberflächen Island und Dock. |
| Wetter | Echte Stadtsuche und HTTPS-Vorhersage für Berlin. Zustand, Wind, stündliche Zeile und Tagesvorhersage ergaben eine echte Datenansicht. Ein isolierter ungültiger Proxy erzwang einen Verbindungsfehler. Der echte lokale Forecast blieb sichtbar und trug Veraltet- und Fehlerhinweis. |
| Kalender und Weltuhr | Der laufende Prozess las lokale Termine aus einer neutralen ICS-Datei, einschließlich Ganztag. Die vorkonfigurierten Weltuhren waren ohne externe Datenquelle sichtbar. Die Suche ergänzte die Windows-Zeitzone für Nepal mit Viertelstundenversatz. |
| Timer | Ein echter Ein-Minuten-Zyklus durchlief Start, Pause, Fortsetzen und Abschluss, während eine Notizansicht geöffnet blieb. Der kompakte Header zeigte den laufenden Countdown zusammen mit Titel und Status einer nativen GSMTC-Testsitzung mit lokalem Audio. Die Mediensteuerung blieb per Hover erreichbar. |
| Eingabe und Neustart | Beim Ablauf einer laufenden, in einem isolierten Profil wiederhergestellten Phase behielt der offene Notizeditor Vordergrund und Text. Ein pausierter Timer wurde nach regulärem Neustart mit Fortsetzen angeboten. |
| Tastenkürzel und Quellenlinks | Ein lokal belegter Windows-Akkord öffnete die Widget-Übersicht beziehungsweise den Fokus-Timer. Open-Meteo und die CC-BY-Lizenz wurden als Links in derselben Island angezeigt. |
| Fenster- und Medien-Lebenszyklus | Die Desktop-Abnahme fand Randfälle bei WPF-Fokusfreigabe beim Schließen und bei fehlenden Metadaten einer beendeten GSMTC-Sitzung. Der Fensterschluss blockiert neue Layoutanforderungen, der Medienadapter akzeptiert vorübergehend fehlende WinRT-Daten. |
| Sichtprüfung | Lokale Ausschnitte von Übersicht, Wetter, Kalender, Weltuhr, Timer, kompaktem Countdown und Abschluss in der Notiz. Helle Ansicht, englische Navigation und die Suche nach Wetterstandort im Settings Center wurden zusätzlich geprüft. |

Die Vollständigkeitsprüfung für Alt-Tab und Taskleiste mit physischer Tastatur, gemischte DPI, Monitor-Hotplug, Standby, Narrator, Spotify, DWM-Vorschauen und die langfristige GPU-Spur bleiben offen. Die integrierte Implementierung erzeugt kein neues Widget-HWND. Die Browser- und Hardwaregrenzen früherer Phasen bleiben in ihren Abschnitten erhalten.

### Leistung und Ressourcen

Gleiche Profile bis auf Widget-Optionen und Schema. Nach Prozessstart wurde das Settings Center geschlossen. Verglichen wurden 30 Sekunden Leerlauf sowie 16 Durchläufe mit Übersicht, Weltuhr, Kalender und Rückweg. Der aktive Lauf enthielt zusätzlich echte Wetterabfragen, Temperaturdaten, einen Ein-Minuten-Timer und die Notizansicht. Idle-Samples mit `Get-Counter` meldeten für die gefundenen GPU-Engine-Instanzen des NexShell-Prozesses jeweils 0 %. Der Desktop Window Manager ist ein separater Prozess und die kurze Probe erfasst weder seine Kosten noch Spitzen bei Animationen.

| Szenario | Working Set | Private Bytes | GDI / USER / Handles |
| --- | ---: | ---: | ---: |
| 0.5.1 nach 30 s Leerlauf | 195,4 MiB | 109,4 MiB | 82 / 50 / 968 |
| 0.6.0 mit deaktivierten Widgets nach 30 s | 196,6 MiB | 110,1 MiB | 82 / 49 / 964 |
| 0.6.0 mit aktivierten Widgets nach 30 s | 201,8 MiB | 120,8 MiB | 82 / 49 / 971 |
| Nach Erstnutzung der vier Module | 253,9 MiB | 147,5 MiB | 85 / 55 / 1153 |
| Nach 16 Modulwechsel-Zyklen | 269,2 MiB | 208,0 MiB | 83 / 55 / 1137 |
| Nach weiteren 30 s Ruhe | 268,9 MiB | 164,2 MiB | 83 / 50 / 1114 |

Der Idle-Lauf mit aktivierten Widgets verbrauchte zwischen den zwei Stichpunkten rund 63 ms Prozess-CPU. Die 16 Modulwechsel verbrauchten rund 6,5 s CPU-Zeit. Der Prozess hält weiter rund 54 MiB mehr privaten Commit als im Leerlauf mit aktivierten Widgets. GDI blieb nahe dem Startwert, USER und allgemeine Handles gingen nach Ende der Interaktionen zurück. Für eine Leckdiagnose fehlen längere Reihen, Vergleich anhand verwalteter und nativer Allokationen und DWM-/GPU-Framezeiten. Das Ziel von 150 MiB Working Set bleibt offen. Der Lauf erzwingt keine Collection und trimmt den Speicher nicht.

Ein zweiter Lauf startete mit 30 Sekunden Leerlauf, schaltete 24-mal zwischen Widget-Übersicht, Weltuhr, Kalender und Medien und beobachtete 45 Sekunden Ruhe. Eine bestehende `dotnet-counters`-Installation erfasste den Managed Heap und den von der GC zugesicherten Speicher mit fünf Sekunden Auflösung. Der Heap nach letzter Collection lag im Anfangsbereich bei 2,5 MiB, stieg in der aktiven Serie kurz auf 18,0 MiB und lag in den letzten vier Proben bei 12,5 MiB. Der GC-Commit ging im gleichen Lauf von 7,1 auf zuletzt 32,5 MiB. Heap-Größe und private Bytes messen unterschiedliche Speicherbereiche.

| Messpunkt des zweiten Laufs | Working Set | Private Bytes | GDI / USER / Handles |
| --- | ---: | ---: | ---: |
| 30 s Leerlauf | 203,5 MiB | 118,3 MiB | 82 / 47 / 967 |
| 8 Zyklen | 246,6 MiB | 192,5 MiB | 84 / 56 / 1024 |
| 16 Zyklen | 255,0 MiB | 200,1 MiB | 84 / 55 / 1019 |
| 24 Zyklen | 248,0 MiB | 192,6 MiB | 82 / 57 / 1023 |
| Weitere 45 s Ruhe | 247,7 MiB | 176,9 MiB | 82 / 49 / 1000 |

Die maximal gemeldete Auslastung einer der 14 gefundenen GPU-Engine-Instanzen des Prozesses lag in den einzelnen Messfenstern zwischen 0 % und 0,004 %. Die Proben lagen zwischen den Zyklen und während der Ruhephase. Die GPU-Arbeit beim eigentlichen Übergang und im DWM bleibt damit offen. Der Prozess beendete sich am Ende dieser Messung regulär.

Der Code verwendet einen Dispatcher-Impuls für alle Widgets. Solange weder eine Widget-Ansicht offen ist noch ein Fokus-Timer läuft, stoppt er. Der deaktivierte Wetterdienst verwendet keinen HTTP-Client. Der cachegestützte Forecast hält bis zu 48 Stundenwerte, sieben Tageszeilen und höchstens eine versionierte Datei von 192 KiB. Der ICS-Pfad besitzt eine feste Obergrenze von 1 MiB, die eigentlichen Kalenderdaten bleiben im Arbeitsspeicher. [Widget-Bericht](WIDGETS.md) · [Glas-Rendering](RENDERING_RESEARCH.md)

## Lokale Vorschau 0.5.1 · Visual & UX Redesign

Geprüft wurde der ungepackte WPF-Release auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die Abnahme verwendet isolierte Profilordner und selbst erzeugte helle und dunkle Testhintergründe. Die Hintergrundbilder wurden in einem lokalen Testfenster dargestellt. Das Windows-Hintergrundbild wurde dabei nicht umgestellt.

### Automatisierte Modelltests

Der Release-Build mit `-warnaserror` lieferte 0 Warnungen und 0 Fehler. Der Runner bestand 47 von 47 Prüfungen. Vier neue Fälle prüfen den Hover-Zustandswechsel und das fixierte Modul, Abstandskurve und seitliches Packen, optische Kantenablenkung, Anpassung des alten Standardprofils und Erhalt persönlicher Werte. Plattformtests aus der Phase-5-Abnahme gelten weiterhin als historische Ergebnisse.

### Tatsächliche Desktop-Prüfung

| Szenario | Beobachtung |
| --- | --- |
| Sofortiges Hover | Expandiert bei der ersten Abfrage nach 60 ms. Eine Messung einschließlich UI Automation lag bei 67 ms. Verlassen änderte den Zielzustand innerhalb der Messprobe unter 100 ms. Erneutes Betreten während der Rückbewegung kehrte den Zustand um. |
| Integrierte Module und Fokus | Ein unverändertes Island-HWND zeigte Notizen, Dateiablage, Zwischenablage und Aufgaben. Eine neue Notiz erhielt Windows-Tastaturfokus. Der Editor blieb beim Verlassen offen und speicherte den Testtext. **Zurück zur Island** gab den Vordergrundfokus ab. Bei einer ungespeicherten Aufgabe erschienen Abbrechen und Bestätigen innerhalb der Island. Abbrechen behielt den Editor und Bestätigen führte zurück. |
| Dateiablage | Ein Testfenster stellte tatsächlich einen Windows-FileDrop bereit. Der Zug auf die Island öffnete ihre integrierte Drop-Zone. Die neue Referenz wurde gespeichert. |
| Dock | UI Automation meldete vergrößerte Icon-Grenzen beim Hover. Die Bildschirmbilder zeigen die seitlichen Abstände und freien Windows-Symbole. |
| Settings und Auto-Hide | Die Standardnavigation blendete Bildschirmdetails aus. Der Schalter für erweiterte Einstellungen machte die individuellen Bildschirmziele sichtbar. Das Einschalten von Auto-Hide zeigte den Dock-Griff. |
| Hülle | Kompakte und erweiterte Geometrie, Notiztext, Dateiablage, Zwischenablage, Aufgaben, Einstellungen sowie Dock wurden für den direkten Vorher-Nachher-Vergleich aufgenommen. Die DWM-Probe ergab einen sichtbaren rechteckigen Ausschnitt. [Rendering-Untersuchung](RENDERING_RESEARCH.md) |

Praktisch offen bleiben die vollständige erneute Abnahme mit aktiver Medienwiedergabe und System-HUD während der Texteingabe, Clipboard-Wiederherstellung mit echten Daten, Dock-DWM-Vorschau, Multi-Monitor-Misch-DPI, Hotplug und Narrator. Die Einstellungen und Datenmodelle dieser Funktionen werden durch den Runner abgedeckt, soweit sie Windows-unabhängig sind.

### Ressourcenvergleich

Werte am selben Desktop nach 30 Sekunden mit geschlossenem Settings Center. Der frühere Prozess war ein 0.5.0-Referenzbuild mit ausschließlich auf den isolierten Testprofilpfad angepasster Startkonfiguration. Der Redesign-Prozess durchlief danach 12 Zyklen mit Island öffnen, drei Modulen, Zurück und Settings öffnen bzw. schließen. Die Wiedergabe- und GPU-Frames wurden nicht instrumentiert. Working Set beinhaltet gemeinsam genutzte Seiten.

| Szenario | Working Set | Private Bytes | GDI / USER / Handles |
| --- | ---: | ---: | ---: |
| 0.5.0, 30 Sekunden Leerlauf | 196,0 MiB | 109,5 MiB | 86 / 50 / 964 |
| 0.5.1, 30 Sekunden Leerlauf | 198,6 MiB | 110,0 MiB | 86 / 51 / 964 |
| Nach 12 Zyklen | 247,9 MiB | 203,4 MiB | 86 / 64 / 1002 |
| Nach 20 Sekunden Abkühlzeit | 247,5 MiB | 126,4 MiB | 86 / 52 / 986 |

Die zusätzliche Leerlauf-CPU-Zeit betrug in der Stichprobe rund 78 ms. Während der 12 Zyklen vergingen 18,2 Sekunden und der Prozess verbrauchte rund 7,8 Sekunden CPU-Zeit. Bei unveränderter Geometrie produziert das Material keine neuen Abtastungen. Die Dock-Animation meldet sich nach Beruhigung ab. GDI blieb stabil. Private Bytes sanken in der Ruhephase, der Working Set blieb erhöht. Die Stichproben zeigen keine belastbare Langzeitaussage zur GPU-Last oder zu Lecks. Das ursprüngliche Ziel von 150 MiB Working Set bleibt offen.

## Phase 5 · Productivity am 1. Dezember 2026

Geprüft wurde der ungepackte Release-x64-Build auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die zwei physischen Bildschirme liefen mit 1920 × 1080 und 1920 × 1200 Pixeln, beide bei 96 DPI.

### Build und automatisierte Modelltests

`dotnet build NexShell.slnx -c Release --nologo -warnaserror` lieferte 0 Warnungen und 0 Fehler. Der Konsolen-Runner bestand **43 von 43** Prüfungen. Die acht neuen Fälle decken Schema-4-Migration und Privacy-Defaults, sichere Shelf-Referenzen und Originaldateien, Verlaufssuche, Deduplizierung, Kapazität, Ablauf, DIB-Validierung, atomare Datendateien und beschädigte Inhalte, Fälligkeit, Neustartzustand, Zeitrücksprung, die Berliner Sommerzeitlücke sowie die Notch-Priorität beim Datei-Drop ab.

### Windows-Desktop und angeschlossene Hardware

| Bereich | Ergebnis |
| --- | --- |
| File Shelf | Zwei eigens erstellte PNG-Dateien direkt aus Explorer auf die sichtbare Notch gezogen. Die Drop-Zone öffnete sich. Bildvorschauen erschienen im Panel. Eine Referenz wurde per Windows-Drag-and-drop an eine zweite WinForms-Anwendung übergeben. Ein entfernter Eintrag ließ sein Original bestehen. Eine verschobene Datei wurde als nicht verfügbar angezeigt und ihre Referenz blieb beim Neustart erhalten. |
| Clipboard | Opt-in nach Migration bestätigt. Harmlose Testtexte und eine kompatible DIB kamen über echte Windows-Clipboard-Updates an. Windows-Ausschlussmarker, Suche, Favorit, Deduplizierung, Einzelklick und die Kopieraktion funktionierten. Pause und Deaktivierung unterbanden neue Erfassung. Verschlüsselter Verlauf wurde nach Neustart gelesen und auf ausdrückliche Bestätigung gelöscht. |
| Notizen | Der konfigurierte globale Shortcut öffnete eine neue Notiz. Mehrzeiliger Text wurde automatisch gespeichert und nach Neustart wieder angezeigt. Ein nativer Medienplayer blieb während der Notizbearbeitung sichtbar. Eine tatsächliche Lautstärkeänderung ließ den Fokus im Editor. Der Lautstärkewert wurde wiederhergestellt. |
| Aufgaben und Erinnerungen | Aufgabe mit sofort fälliger Erinnerung gespeichert und den Hinweis an der echten Notch gesehen. Erledigen und Wiederöffnen wurden geprüft. Nach Neustart blieb die Aufgabe vorhanden und der gemeldete Hinweis erschien kein zweites Mal. |
| Einstieg und Sprache | Navigation von der Notch und aus den Einstellungen geprüft. Das Produktivitätsfenster zeigte in Englisch übersetzte Bedienelemente. Die Testläufe verwendeten isolierte Testdaten und stellten die vorgefundenen Einstellungen wieder her. |
| Produktivitätsfenster auf zweitem Monitor | Die Notch wechselte auf den zweiten physischen Monitor. Das Produktivitätsfenster öffnete dort bei X=2510 und Y=71 mit 740 × 525 Pixeln bei 96 DPI. Das Dock blieb am ersten Monitor. |
| Regressionen | Release 0.5.0 übernahm 24 alte Pins. App-Suche, Overflow, Auto-Hide, Dock-Ausrichtung, getrennte Ziele, Vollbild und Rückkehr, native Medienbefehle, Settings-Shortcut-Konflikt, Profil-Import und -Export sowie reguläres Ende funktionierten. Die Geometrie der Windows-Taskleiste blieb gleich. |

Die Datenschutzkennzeichnung wurde mit einem gezielt gesetzten Windows-Format getestet. Das Verhalten einzelner Passwortmanager und Bildformate außerhalb des unterstützten DIB-Formats hängt vom jeweiligen Windows-Angebot ab. Offen bleiben physischer Standby mit fälliger Erinnerung, Uhrzeit- und Zeitzonenwechsel am echten Desktop, reale Misch-DPI-Wechsel, Monitor-Hotplug, Narrator, Spotify, physisches Akku-/Bluetooth- und internes Helligkeitsverhalten. Zeit und DST wurden in den Modelltests simuliert. Das Projekt installiert keinen Hintergrunddienst für Erinnerungen.

### Ressourcenmessung

Zwei getrennte Starts mit geschlossenem Settings Center und jeweils 120 Sekunden Leerlauf. Beide Overlays waren sichtbar. Ein Lauf deaktivierte alle Produktivitätsmodule. Der andere aktivierte sie mit einer lokalen Testablage von acht PNGs und einem kleinen, eigens für die Abnahme erzeugten Clipboard-Verlauf. Danach folgten 18 Zyklen mit Modulwechseln, Notch öffnen und schließen, Theme-Wechsel und Settings neu öffnen. Der Leerlauf am Ende dauerte 25 Sekunden.

Working Set und privater Commit stammen aus dem Windows-Prozesszustand. Die Heap-Reihen stammen aus einem temporär installierten `dotnet-counters` 10.0.750501 mit fünf Sekunden Auflösung. Der Heap-Wert gilt für die letzte GC und kann vor der ersten gemeldeten Collection bei null liegen. Zusätzlich wurden GDI-, USER- und allgemeine Handles aufgezeichnet. [Microsoft · .NET Runtime Metrics](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/built-in-metrics-runtime)

| Szenario | Working Set | Private Bytes | GDI / USER / Handles |
| --- | ---: | ---: | ---: |
| Phase 4, 96 Sekunden Leerlauf | 180,5 MiB | 89,4 MiB | 75 / 43 / 896 |
| Phase 5, Module aus, 120 Sekunden Leerlauf | 181,8 MiB | 92,0 MiB | 75 / 43 / 917 |
| Phase 5, Module an, 120 Sekunden Leerlauf | 180,5 MiB | 92,0 MiB | 79 / 45 / 941 |
| Nach 6 Bedienzyklen | 254,3 MiB | 144,8 MiB | 90 / 59 / 996 |
| Nach 12 Bedienzyklen | 265,4 MiB | 154,6 MiB | 90 / 59 / 996 |
| Nach 18 Bedienzyklen | 268,1 MiB | 152,3 MiB | 90 / 61 / 998 |
| 25 Sekunden später, Fenster geschlossen | 267,6 MiB | 144,1 MiB | 90 / 51 / 984 |

Die beiden Leerlaufproben verbrauchten seit ihrer ersten Probe jeweils ungefähr 0,33 und 0,45 Sekunden CPU-Zeit. Die 18 Bedienzyklen beanspruchten rund 14,1 Sekunden CPU-Zeit. Während der Bedienung stieg der gemessene verwaltete Heap von 16,9 MiB nach einer frühen Collection auf 30,8 MiB in der letzten Stichprobe. Der GC meldete zuletzt 48,2 MiB zugesicherten Speicher. Die privaten Bytes gingen nach der Bedienung teilweise zurück. GDI blieb während der drei Interaktionsstichproben bei 90. Diese Reihe ordnet die Phase-4-Beobachtung ein. Ob ein Leck vorliegt, erfordert längere Reihen mit Heap- und nativen Allokations-Traces. Das Ziel von 150 MiB Working Set bleibt offen. Der Lauf erzwingt keine Garbage Collection und leert den Working Set nicht.

Die lokale Clipboard-Testdatei belegte verschlüsselt rund 27 KiB. Für Datei-Shelf werden keine Originale oder Vorschaubilder kopiert. Acht kleine PNG-Vorschauen wurden beim Öffnen erzeugt. Schaltereignisse stoppen Clipboard-Listener, Vorschaujobs und inaktive Timer. Die Dock-Fenstererkennung verwendet bei reinen Positionsereignissen nur die erforderliche Vordergrundprüfung. Unterschiede zwischen Phasen und Laufbedingungen sind Momentaufnahmen.

Für eine Wiederholung den Release-Build mit `--background` starten, in **Produktivität** die Module für den jeweiligen Lauf einstellen und vor der Messung das Settings Center schließen. In einer zweiten PowerShell lassen sich Prozessgröße, CPU-Zeit und Handles parallel zum Laufzeit-Meter abfragen.

```powershell
Get-Process NexShell | Select-Object CPU, WorkingSet64, PrivateMemorySize64, HandleCount
dotnet-counters collect -p (Get-Process NexShell).Id --duration 00:00:02:00 --refresh-interval 5 --format csv --counters 'System.Runtime[dotnet.gc.last_collection.heap.size,dotnet.gc.last_collection.memory.committed_size]' --output nexshell-metrics.csv
```

## Phase 4 · Customization und User Experience am 1. Dezember 2026

Geprüft wurde der ungepackte Release-x64-Build auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die zwei physischen Monitore liefen mit 1920 × 1080 bzw. 1920 × 1200 Pixeln, beide bei 96 DPI.

### Build und automatisierte Modelltests

`dotnet build NexShell.slnx -c Release --nologo -warnaserror` lieferte 0 Warnungen und 0 Fehler. Der paketfreie Runner bestand **35 von 35** Prüfungen. Die sieben neuen Fälle behandeln Schema-3-Migration, Wiedererkennung eines getrennten Ziels, Positionierung bei modellierten negativen Koordinaten und 150 % DPI, Validierung von Layouts und Farben, Profil-Import und -Export, Dock-Überlauf und gültige beziehungsweise ungültige Shortcut-Belegungen. Die vorherigen 28 Fälle prüfen weiterhin Speicherung, Fehlerbehandlung, Notch-Zustandslogik und Dock-Fenstermodell.

### Windows-Desktop und angeschlossene Hardware

| Bereich | Ergebnis |
| --- | --- |
| Settings Center und Darstellung | Hell und Dunkel sichtbar geprüft. Glass auf den echten Overlays angewendet. Randabstand von 21 DIP sofort gemessen. Wechsel zu Englisch und Suche nach dem Akzent funktionierten per UI Automation. |
| Persistenz und Profile | Ein Schema-3-Testprofil mit 24 Pins wurde migriert. Profil im Windows-Dateidialog exportiert, entfernt und erneut importiert. Eine Datei mit unbekanntem Befehlsfeld wurde abgelehnt. Sprache und gespeichertes Profil blieben nach Neustart erhalten. Das ursprüngliche Benutzerprofil und seine Sicherung wurden bytegenau wiederhergestellt. |
| Monitor und DPI | Notch links bei Fensterkoordinaten X=733 und Y=21, Dock rechts bei X=2644 und Y=1070. Beide HWNDs meldeten 96 DPI. Rechts- und Linksausrichtung beim selben Dock geprüft. |
| Dock und Shell | Der Überlauf zeigte alle 24 Testpins. Suche, Auto-Hide und Einblenden per Griff bestanden. Randloses Vollbild im Vordergrund blendete beide Overlays am Ziel aus. Schließen stellte sie wieder her. Die Geometrie der Windows-Taskleiste blieb gleich. |
| Notch und Medien | Globales Auf- und Zuklappen sowie Abschalten geprüft. Ein nativer Testplayer veröffentlichte eine echte Windows-Mediensitzung. Titel und Pause am Player wurden über NexShell bestätigt. |
| Tastenkürzel und Prozessende | Ein separater Testprozess reservierte zuerst das Settings-Kürzel. NexShell meldete den Konflikt und registrierte das Kürzel nach Freigabe und Wiederholungsversuch. Getestet wurden Settings, Suche, Notch und Dock. Beim Abschalten der Notch und nach Programmende ließ sich ihr Kürzel extern registrieren. Die Zweitinstanz endete und der ursprüngliche Prozess blieb erreichbar. |

Der Hintergrundstart wurde im Leerlaufversuch praktisch verwendet. Ein echter Windows-Anmeldezyklus mit aktivem Autostart wurde ausgelassen. Offen bleiben Narrator und Windows-Kontrastdesigns, eine vollständige Tastaturbegehung, Heißwechsel und Standby, reale Misch-DPI- und Hochformatkonfigurationen, Spotify und hardwareabhängige Notebook-Funktionen. Die Simulation des 150-%-Monitors ersetzt keinen echten Windows-DPI-Wechsel. Frühere Ergebnisse für App-Starts, Fensteraktionen, DWM-Vorschau, HDMI-Audio und Browser-Medien stehen weiter unten.

### Ressourcenmessung

Frischer Prozess pro Phase, dieselbe Windows-Sitzung und das vorhandene Benutzerprofil, Settings geschlossen. Gemessen wurden Working Set, privater Commit, CPU-Zeit, GDI- und USER-Objekte, Handles und Threads. Es handelt sich um einzelne Stichproben auf einem benutzten Desktop. Andere Vordergrundereignisse und Schwankungen des Window Managers sind möglich. CPU-Werte geben die zusätzlich verbrauchte Prozessorzeit seit der ersten Probe an. Speicherwerte stehen für den Zeitpunkt am Ende des Intervalls.

| Build und Dauer | CPU-Zeit | Working Set | Private Bytes | GDI / USER |
| --- | ---: | ---: | ---: | ---: |
| Phase 3, 36,07 s | 1.250 ms | 213,2 MiB | 136,2 MiB | 78 / 47 |
| Phase 4, 36,05 s | 78 ms | 180,3 MiB | 89,2 MiB | 75 / 43 |
| Phase 4, 96,11 s | 141 ms | 180,5 MiB | 89,4 MiB | 75 / 43 |

Phase 4 lag zwischen Sekunde 36 und 96 bei 180,3 bis 180,5 MiB Working Set und 89,2 bis 89,4 MiB privatem Commit. Am Ende zählte der Prozess 896 Handles und 13 Threads. Das Working-Set-Ziel von 150 MiB bleibt offen. Der Unterschied zur Phase-3-Stichprobe erlaubt wegen einzelner Messläufe keine allgemeine Leistungszusage.

Im separaten Desktop-Durchlauf mit 24 Testpins, Dateidialogen, Vollbild und nativer Medienprobe wurden anschließend acht Zyklen mit Theme-Wechsel, Notch-Interaktion und Schließen und Wiederöffnen des Settings Centers durchgeführt. Das Working Set stieg von 282,5 auf 294,2 MiB. Private Bytes stiegen von 161,3 auf 206,2 MiB. GDI ging von 113 auf 109, USER von 83 auf 82 und die Handles von 1.400 auf 1.389. Der private Anstieg bleibt ein Messpunkt für längere Serien und Heap-Analyse. Diese Stichprobe belegt keine stetige Zunahme von GUI-Objekten. Es gab keine erzwungene Garbage Collection und kein künstliches Leeren des Working Sets.

Die Codeprüfung fand reguläre Uhr-Timer nur für sichtbare Inhalte. Der Fortschrittstimer läuft bei erweiterter Notch und laufender Medientimeline. Die übrigen Timer bedienen Ereignisgruppen, Hover, verzögertes Speichern und die kurze Lebensdauer geöffneter Vorschauen. Der Dock-Icon-Cache fasst 256 Einträge. DWM-Vorschauen werden bei Stopp, Ablauf oder neuer Vorschau freigegeben. Identische Fenstersnapshots lösen keinen weiteren Dock-Render aus. Für eine langfristige Abnahme fehlen wiederholte längere A/B-Läufe, Heap-Zeitreihen, Framezeiten und ein separater Vergleich mit deaktivierten Modulen.

Working Set und privater Commit lassen sich nach einem frischen Hintergrundstart jederzeit in PowerShell abfragen.

```powershell
Get-Process NexShell | Select-Object CPU, @{n='WorkingMiB';e={[math]::Round($_.WorkingSet64 / 1MB, 1)}}, @{n='PrivateMiB';e={[math]::Round($_.PrivateMemorySize64 / 1MB, 1)}}, HandleCount
```

## Phase 3 · Dynamic Notch am 1. Dezember 2026

Geprüft wurde der ungepackte Release-x64-Build auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die beiden Bildschirme liefen mit 1920 × 1080 bzw. 1920 × 1200 Pixeln und jeweils 96 DPI.

### Automatisierte Modelltests

`dotnet build NexShell.slnx -c Release -warnaserror` lieferte 0 Warnungen und 0 Fehler. Der paketfreie Runner bestand **28 von 28** Prüfungen. Zehn zusätzliche Modellfälle decken Sitzungsauswahl, gleichzeitige Hinweise, verspätete und schnelle Lautstärkeereignisse, Rückkehr zur aktuellen Sitzung, Hidden/Expanded, Steuerungsfähigkeiten bei lückenhaften Metadaten, Timeline und Seeking, modellierte Akkuschwellen sowie die Übernahme früherer Einstellungen und Pins ab.

### Windows-Desktop und angeschlossene Hardware

| Bereich | Ergebnis |
| --- | --- |
| Chrome und Edge | Beide Browser veröffentlichten laufende lokale QA-Dateien in Windows. Phase 3 erkannte beide Sitzungen und wechselte zwischen ihnen. Browserbefehle Play/Pause, Vor und Zurück sowie ein Seek auf 1:05 wurden angenommen und in der Notch angezeigt. |
| Nativer Windows-Player | Der Testplayer spielte eine lokale WAV-Datei über Windows MediaPlayer und meldete Titel, Interpret, Album und ein eigenes Testcover. Die Notch zeigte das Bild. Nicht angebotene Titelsprungbefehle waren deaktiviert. |
| System-Audio | Ein externer Core-Audio-Schreibvorgang und eine automatisiert ausgelöste Windows-Lautstärketaste erschienen im HUD. Lautstärke und Mute aus NexShell änderten den echten Standardausgang. Die Wahl des anderen HDMI-Ausgangs in Windows wurde verfolgt. Ausgang, Lautstärke und Mute wurden nach den Tests wiederhergestellt. |
| Zustandswechsel | Beim Ablauf des HUD erschien die aktuelle Sitzung. Nach Beenden des Players während des HUDs folgte die Uhr. Der Lautstärkehinweis verdrängte die erweiterte Medienbedienung nicht. |
| Aktivierung und Hardwaregrenzen | Medien aus- und einschalten meldete eine echte Sitzung ab und danach wieder an. Das deaktivierte Lautstärkemodul zeigte bei realer Änderung keinen Hinweis. Der Desktop zeigte weder Akku noch Helligkeitsregler. Der aktivierte Bluetooth-Status erkannte eine leere Verbindungsliste. |
| Overlay und Foundation | Echter Zeigerklick auf Pause ohne Vordergrundwechsel, Hover-Öffnen und automatisches Einklappen, schnelle Klickfolgen, Monitorwahl, Vollbild am Zielmonitor und Rückkehr nach Schließen getestet. Bei deaktiviertem Dock wurde die Rückkehr aus Vollbild nach einem Korrekturlauf verifiziert. App-Suche, Zweitstart, reguläres Beenden und Start mit den ursprünglichen Einstellungen bestanden. |

Echte Akku-, Lade- und Helligkeitsänderungen, eine physische Bluetooth-Verbindungsänderung, Spotify-Wiedergabe, Standby, Misch-DPI, Hotplug und exklusives Spielvollbild bleiben offen. Akkuschwellen und Prioritätskonflikte im Runner sind modellierte Fälle.

### Leerlaufstichprobe

Kurzer Vergleich auf demselben Rechner. Jeweils frischer Start, Settings nach zwei Sekunden geschlossen, nach weiteren zwei Sekunden ungefähr fünf Sekunden Leerlauf ohne Mediensitzung. CPU-Zeit ist die Differenz der Prozess-CPU-Zeit. Working Set enthält auch gemeinsam genutzte Seiten, Private Bytes erfasst privaten Commit.

| Build | Intervall | CPU-Zeit | Working Set | Private Bytes |
| --- | ---: | ---: | ---: | ---: |
| Phase 2 | 5,004 s | 0 ms | 188,7 MiB | 101,6 MiB |
| Phase 3 | 5,007 s | 46,88 ms | 191,0 MiB | 104,9 MiB |

Die Stichprobe zeigt rund 2,3 MiB mehr Working Set und 3,3 MiB mehr Private Bytes. Sie ersetzt die längere Messung der privaten residenten Speicherseiten, CPU-Last, Kaltstartzeit und Bildwiederholrate nicht. Der gesamte Working Set lag bei beiden Stichproben über 150 MiB. [Entwicklungsbericht Dynamic Notch](DYNAMIC_NOTCH.md)

## Phase 2 · Smart Dock am 1. Dezember 2026

Release x64 wurde auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET 10 Desktop Runtime 10.0.15 geprüft. Die beiden Bildschirme liefen mit 1920 × 1080 bzw. 1920 × 1200 Pixeln und jeweils 96 DPI. Der Release-Build hatte **0 Warnungen und 0 Fehler**. Der paketfreie Runner bestand **18 von 18** Prüfungen. Die zusätzlichen Tests decken Schema-1-Migration, App-Identität und Gruppierung, fehlende Einträge, Pin-Reihenfolge und Vollbild-Geometrie ab.

| Bereich | Beobachtetes Ergebnis |
| --- | --- |
| App-Katalog, Suche und Icons | Die App-Suche zeigte 250 Windows-Einträge. `7-Zip File Manager` startete aus seinem klassischen Startmenü-Eintrag, Rechner aus dem paketierten Eintrag. Der native Adapter lieferte PNG-Bilder für beide. |
| Fensterfilter | Ein separates Prüfformular erschien im Snapshot. Sein sichtbares Toolfenster und sein unsichtbares Hilfsfenster fehlten. Alle verwendeten WinEvent-Hooks registrierten sich. |
| Fenstergruppen und Aktionen | Zwei Datei-Explorer-Fenster erschienen in einer Gruppe. Ein ausgewähltes Gruppenfenster erhielt den Vordergrund. Rechner wurde anhand seiner App-ID seinem Pin zugeordnet und per Dock fokussiert, minimiert und wiederhergestellt. |
| Pins | Hinzufügen und Entfernen im Katalog und Menü geprüft. Mehrfaches Ziehen zwischen zwei echten Dock-Tasten aktualisierte die Anzeige und die gespeicherte Reihenfolge. Der Test deckte auf, dass der Dock-Dienst beim ersten Speichern zu früh freigegeben wurde. Nach der Korrektur blieben Dock und Suche über mehrere Schreibvorgänge nutzbar. |
| Schnellzugriffe und Vorschau | Das Systemmenü zeigte Audio, Netzwerk, Bluetooth und Anzeige. Audio öffnete die Windows-Seite für Sound. Die Vorschau zeigte den tatsächlichen Rechner-Inhalt im separaten, passiven Fenster. |
| Auto-Hide und Vollbild | Der Griff öffnete per Hover und erschien nach dem Verlassen wieder. Normales Maximieren ließ das Dock sichtbar. Randloses Vollbild blendete es auf demselben Monitor aus. Beim Schließen erschien es wieder. Auf Monitor 2 blieb das Dock während Vollbild auf Monitor 1 sichtbar. |
| Arbeitsfläche | Separater, lesender AppBar-Test meldete die primäre Taskleiste bei `(0,1032)–(1920,1080)`. Die App verwendet den Windows-Arbeitsbereich im Koexistenzmodus. |
| Foundation | Notch-Aufklappen, Monitorwechsel, Settings, Dock-Sichtbarkeit, Zweitstart und reguläres Beenden bestanden weiterhin. Die finale Release-Version übernahm einen gespeicherten App-Pin nach Neustart. Das ursprüngliche Benutzerprofil wurde nach dem Test bytegenau wiederhergestellt. |

Offene manuelle Abnahmen sind exklusives Spielvollbild, andere Windows-Editionen oder Versionen, andere physische DPI, Hotplug und erhöhte Anwendungen. [Entwicklungsbericht Smart Dock](SMART_DOCK.md)

## Phase 1 · Prüfungen vom 1. Dezember 2026

Umgebung war Windows 11 Home x64 Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die beiden physischen Bildschirme hatten 1920 × 1080 und 1920 × 1200 Pixel, jeweils 96 DPI. Der Release-Build der Solution endete mit 0 Warnungen und 0 Fehlern.

```powershell
dotnet build NexShell.slnx -c Release
dotnet run --project tests/NexShell.Tests/NexShell.Tests.csproj -c Release --no-build
```

Der paketfreie Runner meldete **12 von 12** bestandene Prüfungen. Er deckt Validierung, Speichern und Wiederherstellung, Schutz neuerer Dateien und sicheres Scheitern beim Schreiben, Monitorauswahl, Rechenfälle mit 96/144 DPI und negativen Koordinaten und Verkleinerung bei geringer Arbeitsfläche ab. Die Live-Prüfung verwendete den Release-Build, Windows UI Automation und Zeigereingaben.

| Bereich | Beobachtetes Ergebnis |
| --- | --- |
| Start, Instanzschutz und Tray | Einstellungen können geschlossen werden, während die Overlays weiterlaufen. Zweitstart beendet sich und öffnet die Einstellungen im ursprünglichen Prozess. Tray öffnet sie ebenfalls. Beenden über Tray und Settings räumte die Fenster auf. Der Prozess protokollierte Exitcode 0 und ließ sich erneut starten. |
| Fokus und Hit-Testing | Ein realer Zeigerklick klappte die Notch auf und änderte das Vordergrundfenster nicht. Eine vollständig transparente Ecke ließ den Klickbereich darunter erreichbar. Kompakte und erweiterte Darstellungen wurden sichtbar geprüft. |
| Position und DPI | Beide Overlays wechselten gemeinsam zwischen den realen Monitoren. Per-Monitor-V2 wurde am HWND bestätigt. Die Notch begann bei Y=8 Pixel, das Dock endete 8 Pixel über dem jeweiligen Arbeitsbereich. 125 % machten die Notch-Fensterfläche 555 statt 444 Pixel breit. Die Taskleisten-Geometrie blieb bei Tray-Beenden gleich. |
| Einstellungen und Bedienbarkeit | Hell, Dunkel, System, Akzent und Sichtbarkeit wurden an der laufenden App gewechselt. Hell/Dunkel wurden visuell geprüft. Gewählter Monitor, Größe und Erscheinungsbild blieben beim Neustart erhalten. UI Automation konnte beide Sichtbarkeitsschalter bedienen. |
| Dock | Hover vergrößerte einen Button von 46 auf etwa 52 Pixel. Reduzierte Bewegung hielt ihn bei 46 Pixel. Ein lokal ausgewähltes `winver.exe` erschien als Pin, wurde tatsächlich gestartet und ließ sich aus dem Dock entfernen. |
| Lokaler Start | Der in der README dokumentierte PowerShell-Befehl öffnete die drei Fenster ohne erhöhte Rechte. Die App hatte keinen TCP-Listener, und der Startbefehl endete nach dem Beenden mit Exitcode 0. |

Offen sind der reale Wechsel zwischen unterschiedlichen DPI, physisches Abziehen und Wiederanschließen, Explorer-Neustart, weitere Taskleisten- und Kontrastkonfigurationen sowie eine Abnahme mit Narrator. Performance-Zielwerte wurden noch nicht nach dem folgenden Messplan geprüft. Medien- und Notch-Ereignisprüfungen folgen im späteren Medienpfad.

## Leistung messen

Messe Release x64 ohne Debugger. Notiere CPU, GPU, Windows-Build, Bildwiederholrate, DPI und aktive Module. Verwende ein typisches Testsystem und ein zweites System oder eine VM für Kompatibilitätstests. GPU- und Animationswerte werden auf realer Hardware erhoben. [Windows Performance Toolkit](https://learn.microsoft.com/en-us/windows-hardware/test/wpt/)

| Zielwert | Vorgehen |
| --- | --- |
| Ø CPU unter 1 % im Leerlauf | Nach 60 Sekunden Aufwärmzeit drei Läufe von je fünf Minuten. Vergleiche den prozentualen Anteil an der gesamten logischen CPU-Kapazität. Protokolliere zusätzlich absolute CPU-Zeit und separat eine laufende Mediensitzung. |
| Möglichst unter 150 MB RAM | Privaten Working Set nach Aufwärmen und Peak bei aktiver Nutzung erfassen. Nach wiederholtem Öffnen, Schließen und Modulwechsel auf dauerhaftes Wachstum prüfen. |
| Mindestens 60 FPS auf geeigneter Hardware | Auf geeignetem Display dieselben Auf- und Zuklapp- sowie Hover-Animationen mehrfach erfassen. Frame-Zeiten, 95. Perzentil und ausgelassene Frames auswerten. Im Idle auf einen dauerhaft aktiven Rendering-Callback prüfen. |
| Start möglichst unter zwei Sekunden | Zeit vom Prozessstart bis zur sichtbaren, bedienbaren ersten Oberfläche messen. Kalte und warme Starts getrennt in mindestens fünf Läufen berichten. System- und Medieninitialisierung auch bei langsamen Quellen beobachten. |

## Spätere Abnahmen

- **Fensterintegration** mit mehreren Fenstertypen, virtuellen Desktops, erhöht gestarteten Apps und echten Vollbild-/Randlos-Szenarien prüfen. Bei AppBar zusätzlich Absturz und Explorer-Neustart testen.
- **Lokale Module** bei fehlender Hardware, verweigerten Berechtigungen und schnellem Deaktivieren prüfen. Clipboard-Löschung und ausgeschlossene Formate mit synthetischen Testdaten verifizieren.
- **Phone Connect** mit Android und iOS, nicht bestätigtem Gerät, abgelaufener Kopplung, Widerruf, unterbrochener Übertragung, ungewöhnlichen Dateinamen und Größenlimits prüfen.
- **Verteilung** auf frischem Windows als Standardbenutzer testen. Installation, Upgrade, unterbrochenes Update, Wiederherstellung und Deinstallation mit ihren Artefakten protokollieren.

[Projektstatus](PROJECT_STATUS.md) · [Roadmap](ROADMAP.md) · [Sicherheit](SECURITY.md)
