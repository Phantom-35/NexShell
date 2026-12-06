# NexShell · Neuentwurf der Windows-Einstellungen

**6. Dezember 2026 · 0.16.0 Beta 1.** Die Einstellungen laufen im vorhandenen nativen WPF-Fenster. Die Beta verwendet die bestehende Build- und Installer-Kette für Windows x64. [Projektstatus](PROJECT_STATUS.md) · [Installer](INSTALLER.md)

## Bestandsanalyse

0.15.0 hat sieben Einstiege und eine horizontale Hauptnavigation. Bildschirmzuordnung und Tastenkürzel sind unter System eingeklappt. Produktivität, Phone Connect und Datenschutz teilen eine lange Seite mit weiteren Ebenen. Gestaltung bietet mehrere Einstiege für gleichartige Vorlagen und Profile. Bei Island und Dock konkurrieren häufige Controls mit Geometrie, Materialdetails und Experimenten. Dock- und Start-Pins sind im Datenmodell bereits getrennt. Direkt bearbeitbar ist im alten Einstellungsfenster die Dock-Liste. [Bestand 0.15.0](PRODUCT_ACCEPTANCE_0.15.0.md#settings-center) · [Bestand 0.14.0](PRODUCT_ACCEPTANCE_0.14.0.md#informationsarchitektur)

Der Zeilenabgleich berücksichtigt XAML, programmgenerierte Untergruppen, direkte und bedingte Aktionen, dynamische Listen, Tastenkürzel sowie die deutsche und englische Suche. Die Reihenfolge folgt typischen Aufgaben aus den dokumentierten Bedienwegen. Für die Priorisierung liegen keine gemessenen Nutzungsdaten vor.

| Aufgabe | Platzierung und Aktion |
| --- | --- |
| Island oder Dock zeigen und ausblenden | Zwei Schalter in der Übersicht mit sichtbarem Zustand. Die Beschriftung links öffnet unabhängig davon das passende Untermenü. |
| Bildschirm zuordnen | Bildschirme in der Hauptnavigation, als Hauptaktion auf der Übersicht und als Direktlink am jeweiligen Overlay. Die Direktlinks markieren das jeweilige Auswahlfeld. |
| Größe oder Material ändern | **Dynamic Island → Ansicht** bzw. **Smart Dock → Ansicht**. Vorschau, Größenregler und Materialwahl stehen vor den Detailmaßen. |
| Häufige Apps anheften und sortieren | **Smart Dock → Apps & Start**. Dock und Start erhalten getrennte, eigenständig bedienbare Listen. |
| Aussehen oder Arbeitsprofil ändern | Zwei Übersichtseinstiege führen zu **Design** und **Modi & Profile**. Die Übersicht zeigt das Farbschema und ein laufendes Arbeitsprofil, wenn eines aktiv ist. |
| Update prüfen | Feste Schaltfläche in der Kopfzeile und direkter Einstieg aus der Übersicht. Beide öffnen **System → Updates** am Prüfbutton. Der Netzwerkabruf erfolgt bei der eigentlichen Update-Suche. |
| Windows-Taskleiste zurückholen | Direkter Einstieg aus Übersicht und Systemdiagnose. Suchbegriffe wie „Recovery“ öffnen das tatsächliche Rückbau-Control. Schutzprozess und systemweite Notfallfunktion gehören zur Taskleistenintegration. [Taskleisten-Labor](TASKBAR_RECOVERY_LAB.md) |
| Seltene oder abhängige Einstellungen | Materialfarben, Sensorquellen, Speichergrenzen und Netzwerkdetails stehen im passenden Untermenü. Die Suche springt durch Zwischenebenen direkt zum Feld. |

## Visuelles System

Die Übersicht nutzt eine asymmetrische Bühne aus tiefem Blau, Titan und einer schmalen Lichtkante. Links stehen ein großer Titel und die Bildschirmaktion. Rechts zeigen die reale Uhr und schematische NexShell-Overlays sichtbar die Einstellungen. Die Kacheln darunter haben separate Hit-Tests für Navigation und Schalter. In langen Detailansichten bleiben Bereich, Untermenüs und Suche sichtbar. Auswahlen, Schieberegler und Eingaben stehen in beschrifteten Zeilen. Die Suche markiert das gefundene Control.

Das eingebettete Titanmotiv entstand mit dem eingebauten ImageGen. Es zeigt gefaltete Titanflächen mit polierter Nickelkante und einer kobaltblauen Lichtfuge. Im Hellmodus wird es dezent eingeblendet. Windows-Kontrastdesigns unterdrücken es zugunsten der Systemfarben. [Titanmotiv](../src/NexShell.Desktop/Assets/SettingsTitanium.jpg)

<details>
<summary>ImageGen-Prompt</summary>

> Create ONLY the background artwork, no text, no UI, no lettering, landscape 3:2, for the premium Windows desktop utility NEXSHELL. Art direction: a bespoke industrial design studio's macro product photograph of two broad precision-machined obsidian titanium planes folding diagonally into an architectural ribbon, one glossy nickel bevel following a flowing diagonal, one narrow luminous icy ultramarine blue seam. Single strong form. Object enters from bottom right, rises toward upper right with a sloping outline; all visually dense detail concentrated in the RIGHT 62 percent; left 38 percent fades completely into an almost black midnight navy (#0b0e19) blank negative space. Dramatic grazing metallic edge light, precision brushed metal texture, a small soft cobalt shine, low exposure with enough sharp silver accents to create depth. Object should extend off edges right/bottom. High-end automotive launch campaign photography x future industrial computing, theatrical controlled light, editorial premium, tasteful. Color: black, dark navy, steel, cold blue. Absolutely no text, letters, logos, stars, humans, cars, cockpit gauges, gameplay, frame, cables or excessive lens flare. Composed to be cropped 3:1 as a cinematic banner. The artwork should look elegant and visually arresting even when cropped.

</details>

RSI lieferte die Referenz für eine dunkle Anwendungsbühne mit räumlicher Tiefe. F1 lieferte die Referenz für entschiedene Typografie, eine klare aktive Auswahl und aufgabenbezogene Detailmenüs. NexShell verwendet das eigene Symbol, seine Funktionsicons und die Schrift Bahnschrift mit Segoe UI als Rückfall. [RSI Launcher](https://support.robertsspaceindustries.com/hc/en-us/articles/115013373508-Install-the-RSI-Star-Citizen-Launcher) · [EA SPORTS F1 25](https://www.ea.com/games/f1/f1-25/accessibility)

## Verzeichnis der Einstellungen

| Ziel | Einstellungen, Aktionen und Zustände |
| --- | --- |
| Dynamic Island › Ansicht | Sichtbarkeit, Vorschau ein- und ausklappen, Zielbildschirm. Liquid Glass, iPhone Black, einfarbig oder getönt. Drei Größenstufen und genauer Maßstab. Kompakte Breite und Höhe, erweiterte Breite, oberer Abstand, Hintergrund, Rahmen, Deckkraft und Layout-Rücksetzung. |
| Dynamic Island › Bedienung | Beim Überfahren öffnen, beim Verlassen einklappen, bei Vollbild ausblenden und im Ruhezustand anzeigen. Schnellaktionen für Mikrofon, Gaming, Fokus-Timer, neue Notiz und Zwischenablage. |
| Dynamic Island › Medien & Hinweise | Medienanzeige mit Mischzustand. Vorheriger Titel, Wiedergabe oder Pause, nächster Titel und Medienquelle für die vorhandene Sitzung. Gemeinsamer Schalter für Lautstärke-, Helligkeits- und Bluetooth-Hinweise mit Mischzustand. Separater Schalter für Akku und Laden. |
| Smart Dock › Ansicht | Sichtbarkeit, Zielbildschirm, Maßstab, Material, Farbe, Rahmen, Deckkraft und Ausrichtung. Symbolgröße und -abstand, Innen- und Randabstand. Layout zurücksetzen. |
| Smart Dock › Apps & Start | Dock-Pins mit App-Suche, EXE-Auswahl, Starten, Umsortieren und Entfernen. Start-Pins separat aus dem App-Katalog auswählen, hinzufügen, umsortieren und lösen. Personalisierung der App-Vorschläge und Löschung von Nutzungsdaten und Ausschlüssen. |
| Smart Dock › Fenster & Hover | Automatisches Ausblenden, Vollbildverhalten und Fenstervorschau. Rand-Hover und Symbolvergrößerung. Uhr und Datum, System-Schnellzugriffe, laufende Apps, Balken oder Punkt als Aktivitätsmarkierung und ihre Größe. |
| Smart Dock › Windows-Taskleiste | Koexistenz oder Abstimmung mit Windows-Auto-Hide, erkannter Windows-Status, Windows-Einstellungen und Wiederherstellung. Im Testabschnitt Status, reservierte Fläche oder schwebendes Dock, Test auslösen und bedingt für die Sitzung übernehmen. |
| Bildschirme | Physische Anordnung, Primärmarkierung und aktuelle Ziele von Island und Dock. Separate Auswahl für beide, alle Bildschirme oder einzelne weitere Docks. Automatische Zuordnung enthält die bisherige gemeinsame Vorgabe und den Status bei getrenntem Bildschirm. |
| Design › Farben & Vorlagen | Windows, Dunkel, Hell und benutzerdefinierter Modus. Fünf Designvorlagen mit Miniaturvorschau, Auswahl der Akzentfarbe und Akzentquelle. Eigene Akzent- und Hintergrundfarbe als Hexwert. Standarddesign zurücksetzen. |
| Design › Lesbarkeit & Bewegung | Bewegungsreduktion, Animationen, Animationsgeschwindigkeit und Textgröße. |
| Design › Designprofile | Name, aktuellen Look speichern, vorhandenes Profil wählen, anwenden, importieren, exportieren und entfernen. Die Vorlagen haben einen gemeinsamen Einstieg unter Farben & Vorlagen. |
| Modi & Profile › Starten & bearbeiten | Arbeitsprofil auswählen, App- und Aufgabenübersicht, starten, beenden und anlegen. Editor für Name, Typ, Routinehinweise, Fokus-Timer, Aufgabe, Apps und Spotify. Speichern und Entfernen eigener Profile. |
| Modi & Profile › Fokus-Timer | Aktivierung, Standarddauer, weniger Hinweise und Dock während Fokus ausblenden. Kurze und lange Pausen sowie automatische Phasenwechsel. |
| Modi & Profile › Gaming & Performance | Monitoring, Gaming-Freigabe, Erkennung, Vollbildplatzierung, Warnungen und Island-Einstieg. Bis zu drei Werte, bevorzugte Apps und deren Entfernung. Messintervall, Historie, FPS-Quelle, Auswahl und Abschalten von PresentMon. |
| Module › Produktivität | Dateiablage mit Drop, Neustartverhalten, Bildvorschau, Limit, Öffnen und Leeren. Notizen mit Aktivierung, Öffnen und Löschen. Aufgaben mit Aktivierung, Erinnerungen, Anzeigedauer, Vorlauf, Öffnen und Löschen. Direktlink zur Zwischenablage. |
| Module › Widgets | Widgets aktivieren und sortieren. Wetter mit Datenhinweis, Ort in der Island und Cache löschen. Lokale ICS-Quelle und Weltuhren in der Island, Auswahl des Uhrzeitformats. Link zu den Fokus-Timer-Einstellungen. |
| Module › Phone Connect | Aktivierung, Voraussetzung für privates Netz und HTTPS, Einstieg in die Island. Freigabeoptionen für Dateiübertragung, Medien, Trackpad und Präsentation, Empfangsordner, Dateilimit, Sitzungsdauer und bestätigtes Löschen der Verbindungsdaten. Schnittstelle, lokale IP, Zertifikatsname, Fingerabdruck, Port und Speichern im Netzwerkabschnitt. |
| Datenschutz › Mikrofon & Kamera | Steuerung des Standardmikrofons, Mikrofon-Tastenkürzel, Datenschutzindikatoren, Kameravorschau, Spiegelung und Island-Einstieg. Der eigentliche Kamerastart erfolgt in der Island. |
| Datenschutz › Zwischenablage | Aktivieren, pausieren, Kopierhinweis ohne Inhalte und verschlüsselte Persistenz. Erfassungsformate, Anzahl, Aufbewahrung und Bildlimit. Öffnen und bestätigtes Löschen. |
| Datenschutz › Streaming | OBS aktivieren, Loopback-Port, Passwort speichern und löschen. Getrennte Twitch- und YouTube-Abschnitte mit Freigabe, Zielkennung, Sitzungstoken, Autorisierung und Widerruf. |
| System › Allgemein | Autostart für das Windows-Konto, Hintergrundstart, Sprache und NexShell beenden. |
| System › Tastenkürzel | Globale Aktivierung. Zuordnungen für Island, Dock, App-Suche, Einstellungen, Medien, Dateiablage, Zwischenablage, Notizen, Aufgaben, Widgets, Kalender, Fokus, Gaming, Performance, Mikrofon und Messsitzung. Registrierungsstatus, Standards und erneute Registrierung. |
| System › Updates | Installierte Version, Vorabversionsauswahl und Update-Suche. Bedingte Zustände für Ergebnis, Paketgröße, Release-Notizen und Release-Seite. Download oder signierte In-App-Installation, Fortschritt und Abbruch. |
| System › Diagnose & Rückbau | Einstieg zum Taskleisten-Rückbau, Laufzeitdaten, Bericht exportieren, Log-Verzeichnis, bestätigtes Zurücksetzen und Über NexShell. |

## Entscheidungen vom 6. Dezember 2026

| Status | Entscheidung | Grund, Alternative und Neubewertung |
| --- | --- | --- |
| Lokal umgesetzt | Native WPF-Oberfläche mit festen Bereichen und Untermenüs | Bestehende Fokus-, Automation- und Installationspfade sind direkt verfügbar. Horizontale Hauptnavigation bietet weniger Raum für längere Kategorien. Eine Liste ohne Untermenüs erschwert tiefe Einstellungen. Prüfe bei neuer Kategorie, ob sie eine eigenständige Nutzeraufgabe abdeckt. |
| Lokal umgesetzt | Gemeinsames Materialfeld für die Island | Das bisherige Grundmaterial und die Materialauswahl in den Details beschrieben dieselbe sichtbare Entscheidung. Das gemeinsame Feld bildet vorhandene Werte und gespeicherte Profile reversibel auf die Oberfläche ab. iPhone Black bewahrt das hinterlegte Flächenmaterial und die Farbwerte. Bei neuen Materialtypen zuerst das vorhandene Feld erweitern. |
| Lokal umgesetzt | Direkter Start-Pin-Editor | Dock und Start sind getrennte Ziele und werden entsprechend bearbeitet. Der App-Katalog liefert gültige Einträge. Vorhandene Pins bleiben über ihre gespeicherte Identität bearbeitbar. Bei nachgewiesenen Problemen mit großen Katalogen die App-Auswahl mit der vorhandenen Katalogsuche abgleichen. |
| Lokal umgesetzt | Suche aus tatsächlichen Controls | Deutsche und englische Titel, Pfad, Synonyme und dynamisch verfügbare Aktionen liefern ein gemeinsames Ziel. Ein separater handgepflegter Textkatalog kann mit aktiven Controls auseinanderlaufen. Ranking anhand konkreter wiederkehrender Suchbegriffe nachprüfen. |
| Lokal umgesetzt | Native Desktop-Bühne | Ein eingebettetes Motiv trägt die Übersicht und Island-Vorschau. Ein fensterfüllendes Motiv auf jeder Detailseite hätte die Kontrastarbeit und die visuelle Dichte erhöht. Varianten anhand nachgewiesener Erkennbarkeit oder Vorschauqualität bewerten. |

## Nachweise

- Windows 11 Build 26300, Windows-x64-Release, null Fehler und Warnungen. 89 Kernprüfungen und drei WPF-Prüfgruppen bestanden. Die WPF-Prüfung deckt alle neun Seiten, zweisprachige Navigation zur FPS-Quelle, Taskleisten-Rückweg, Zwischenablage- und Updateziele sowie unabhängiges Anheften und Lösen der Start-Pins ab.
- Unter Windows zeigte die Probe das WPF-Fenster mit neutralem App-Katalog und zwei Testbildschirmen. Visuell geprüft wurden Übersicht, Island, Monitore, App-Listen, Datenschutz und der geöffnete Suchtreffer für die FPS-Quelle. Zusätzlich wurde die helle Übersicht bei 130 % Textgröße und Mindestbreite begutachtet. [Desktop-Prüfung](../tests/NexShell.Desktop.Tests/Program.cs)
- Der lokale Vorabtest verpackte den Kandidaten mit Assembly-Version 0.15.0 per Inno Setup 6.7.4. Ein Upgrade mit eigener QA-App-ID installierte die Anwendungsdateien über 0.14.0 und erhielt Testeinstellungen und Testnotizen bytegenau. Ein zweiter Test wartete auf den echten NexShell-Setup-Mutex und startete die installierte Anwendung automatisch mit dem separaten Testprofil. Beide Testinstallationen wurden entfernt. Vollständige Narrator-, Kontrastdesign- und Misch-DPI-Durchläufe stehen aus. [Deployment](DEPLOYMENT.md)

## Veröffentlichung

Am 6. Dezember 2026 wurde **0.16.0 Beta 1** aus `becba51` als Vorabversion für Windows 11 x64 veröffentlicht. Der selbstenthaltende Build, die Windows-CI, 89 Kernprüfungen und drei WPF-Prüfgruppen bestanden. Das Setup, die abgetrennte RSA-PSS-Updatesignatur und die SHA-256-Datei wurden beim Upload mit dem lokalen Build verglichen. [GitHub-Release](https://github.com/Phantom-35/NexShell/releases/tag/0.16.0-beta.1) · [Windows-CI](https://github.com/Phantom-35/NexShell/actions/runs/47635388107)

Ein Upgrade von 0.15.0 mit eigener QA-App-ID wartete auf den NexShell-Setup-Mutex, installierte das unveränderte Kandidatenprogramm und öffnete die native App. Das Testprofil blieb bytegenau erhalten. Die Testinstallation wurde entfernt. Der Updater aus dem veröffentlichten 0.15.0-Build fand die Beta über die öffentliche GitHub-API, akzeptierte die RSA-PSS-Signatur und lud alle 66.803.923 Bytes mit passender SHA-256-Prüfsumme herunter. Die stabile GitHub-Route zeigt weiterhin 0.10.5. [Update-Verfahren](UPDATE_SYSTEM.md)
