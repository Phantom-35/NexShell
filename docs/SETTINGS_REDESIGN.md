# NexShell · Neuentwurf der Windows-Einstellungen

## 30.12.2026 · System → Updates

Umgesetzt auf Bens Wunsch. Installierte Version und Suchoption bleiben zusammen. Eine zweite Gruppe zeigt die gefundene Version, Datum, Paketgröße und Aktionen vor den vollständigen Änderungen. Eingerückte Listen, Überschriften und ein dezenter Nutzungshinweis ersetzen die Markdown-Ausgabe. Keine eingeklappte Kurzfassung. Bei neuen Formaten der [Versionshinweise](UPDATE_SYSTEM.md) die Darstellung erneut prüfen.

**6. Dezember 2026 · 0.16.0 Beta 1.** Die Einstellungen laufen im vorhandenen nativen WPF-Fenster. Die Beta verwendet die bestehende Build- und Installer-Kette für Windows x64. [Projektstatus](PROJECT_STATUS.md) · [Installer](INSTALLER.md)

## Bestandsanalyse

0.15.0 hat sieben Einstiege und eine horizontale Hauptnavigation. Bildschirmzuordnung und Tastenkürzel sind unter System eingeklappt. Produktivität, Phone Connect und Datenschutz teilen eine lange Seite mit weiteren Ebenen. Gestaltung bietet mehrere Einstiege für gleichartige Vorlagen und Profile. Bei Island und Dock konkurrieren häufige Controls mit Geometrie, Materialdetails und Experimenten. Dock- und Start-Pins sind im Datenmodell bereits getrennt. Direkt bearbeitbar ist im alten Einstellungsfenster die Dock-Liste. [Bestand 0.15.0](PRODUCT_ACCEPTANCE_0.15.0.md#settings-center) · [Bestand 0.14.0](PRODUCT_ACCEPTANCE_0.14.0.md#informationsarchitektur)

Der Zeilenabgleich berücksichtigt XAML, programmgenerierte Untergruppen, direkte und bedingte Aktionen, dynamische Listen, Tastenkürzel sowie die deutsche und englische Suche. Die Reihenfolge folgt typischen Aufgaben aus den dokumentierten Bedienwegen. Für die Priorisierung liegen keine gemessenen Nutzungsdaten vor.

| Aufgabe | Platzierung und Aktion |
| --- | --- |
| Island oder Dock zeigen und ausblenden | Zwei Schalter in der Übersicht mit sichtbarem Zustand. Die Beschriftung links öffnet unabhängig davon das passende Untermenü. |
| Bildschirm zuordnen | Bildschirme in der Hauptnavigation. |
| Größe oder Material ändern | **Dynamic Island** bzw. **Smart Dock → Ansicht**. Vorschau, Größenregler und Materialwahl. |
| Häufige Apps anheften und sortieren | **Smart Dock → Apps & Start**. Dock und Start erhalten getrennte, eigenständig bedienbare Listen. |
| Aussehen oder Arbeitsprofil ändern | Zwei Übersichtseinstiege führen zu **Design** und **Modi & Profile**. Die Übersicht zeigt das Farbschema und ein laufendes Arbeitsprofil, wenn eines aktiv ist. |
| Update prüfen | Feste Schaltfläche in der Kopfzeile und direkter Einstieg aus der Übersicht. Beide öffnen **System → Updates** am Prüfbutton. Der Netzwerkabruf erfolgt bei der eigentlichen Update-Suche. |
| Windows-Taskleiste zurückholen | Direkter Einstieg aus Übersicht und Systemdiagnose. Suchbegriffe wie „Recovery“ öffnen das tatsächliche Rückbau-Control. Schutzprozess und systemweite Notfallfunktion gehören zur Taskleistenintegration. [Taskleisten-Labor](TASKBAR_RECOVERY_LAB.md) |
| Seltene oder abhängige Einstellungen | Materialfarben, Sensorquellen, Speichergrenzen und Netzwerkdetails stehen im passenden Untermenü. Die Suche springt durch Zwischenebenen direkt zum Feld. |

## Visuelles System

**25. Dezember 2026 · Status: umgesetzt, noch nicht veröffentlicht.** Diese Gestaltung ersetzt die Titanbühne, Bahnschrift und die umrandeten Kästen aus 0.16.0. Grundlage sind die [Gestaltungsregeln für Liquid Glass](LIQUID_GLASS_DESIGN.md).

- **Fenster.** Titelleiste und Seitenleiste liegen auf dem dokumentierten DWM-Systemmaterial Acrylic (`DWMWA_SYSTEMBACKDROP_TYPE`). Der native Rahmen bleibt, damit Snap, Größenänderung und Titelschaltflächen von Windows kommen. Ein halbdeckender Schleier hält die Beschriftungen lesbar. Bei Kontrastdesigns, ausgeschalteten Transparenzeffekten oder fehlender Unterstützung gilt eine deckende Fläche.
- **Inhalt.** Die Seite ist ruhig und deckend. Jede Seite hat einen Titel, darunter die Unterbereiche als Kapselauswahl. Einstellungen stehen in Gruppen aus Zeilen: Beschriftung links, Control rechts, eingerückte Haarlinie dazwischen, Hinweise unter der Gruppe.
- **Eine Zeile für alles.** `SettingsSection`, `SettingsRows`, `SettingsRow` und `SettingsNote` in `SettingsWindow.Rows.cs` tragen alle neun Seiten. Die Haarlinien zeichnet `SettingsRows` selbst, ausgeblendete Zeilen hinterlassen deshalb keine doppelten Linien. Die Suche liest Gruppentitel aus derselben Struktur.
- **Aktionen.** Zusammengehörige Aktionen stehen rechts in einer Zeile, die wichtigste zuletzt. Löschen und Zurücksetzen sind rot beschriftet.
- **Übersicht.** Blickpunkt ist ein Miniatur-Desktop mit Island und Dock in der aktuellen Einstellung. Der Hintergrund ist in `Atmosphere.xaml` gezeichnet und dient auch den Vorschauen für Vorlagen, Bildschirme und Taskleisten-Test.
- **Farben.** Schalter, Primäraktionen und die gewählte Seite nutzen seit 0.23.0 das NexShell-Blau, bei Akzentquelle Windows den Windows-Akzent, so weit abgedunkelt, dass Weiß darauf mindestens 4,5:1 erreicht. Jede Hauptseite hat ein eigenes farbiges Symbol.

**Alternativen.** Mica zeigt nur das Hintergrundbild und wirkt weniger wie Glas. Ein eigener Fensterrahmen mit `WindowChrome` müsste Snap-Layouts und Titelschaltflächen nachbauen. **Neubewertung,** wenn Windows das Systemmaterial ändert oder Lesbarkeitsprobleme über echten Hintergründen auftreten.

**Prüfung.** `NexShell.Desktop.Tests.exe --desktop-settings <Ordner>` nimmt alle Seiten und Unterbereiche in Dunkel, Hell und bei 730 × 510 mit 130 % Text auf Englisch auf, dazu das Material und den deckenden Rückfall vom Bildschirm. Die Liste der Suchziele liegt daneben. Windows-Kontrastdesigns wurden nicht am Bildschirm geprüft.

## Aufgeräumt in 0.28.0

**26. Dezember 2026 · Status: umgesetzt.** Ben: „viel zu viele Einstellungen“, es soll „weniger kompakter“ sein. Die Zahl der auffindbaren Einträge sank von 336 auf rund 220, Zeilen sind 50 statt 44 Punkte hoch, der Abstand zwischen Gruppen wuchs.

| Regel | Beispiele |
| --- | --- |
| Pixelmaße, Farbwerte und Messgrenzen haben keinen Regler mehr. | Breite, Höhe und Randabstände, Hexfarben, Deckkraft, Messintervall, Limits für Bilder, Dateien und Sitzungen |
| Jede Einstellung steht nur an einem Ort. | Automatisches Ausblenden, Bildschirme, Zwischenablage, Fokus-Timer |
| Aktionen bleiben dort, wo man sie benutzt. | Musiksteuerung, Notizen, Aufgaben, Reihenfolge der Widgets und Wettercache in der Island |
| Seltenes liegt eingeklappt. | Ausnahmen der Fensterknöpfe, weitere Tastenkürzel, Designprofile, eigenes Zertifikat |

Gespeicherte Werte der entfallenen Regler gelten weiter. **Alle Einstellungen zurücksetzen** bringt sie auf den Standard. Alternative war ein Bereich „Erweitert“ mit allem, der hätte die Menge nur verschoben. Neu bewerten, wenn eine entfallene Einstellung im Alltag fehlt.

## Verzeichnis der Einstellungen

| Ziel | Einstellungen, Aktionen und Zustände |
| --- | --- |
| Übersicht | Island, Dock und Menüleiste ein- und ausschalten. Wege zu Erscheinungsbild und Taskleisten-Rückweg. |
| Dynamic Island | Sichtbarkeit, Größe, Material, Öffnen beim Überfahren, Ausblenden bei Vollbild. Medien, Systemhinweise und Downloads. |
| Smart Dock › Ansicht | Sichtbarkeit, Größe, Vergrößerung, Material, automatisches Ausblenden, Fenstervorschau. |
| Smart Dock › Apps & Start | Dock-Pins und Start-Pins getrennt bearbeiten. App-Vorschläge und Löschen ihrer Daten. |
| Smart Dock › Leiste & Fenster | Menüleiste oben. Farbige Fensterknöpfe mit eingeklappten Ausnahmen. |
| Smart Dock › Windows-Taskleiste | Ersatz, Platz für maximierte Fenster, Aufgabenansicht, Uhr, Sekunden und Desktop anzeigen. Wiederherstellung. |
| Bildschirme | Anordnung, Ziele für Island und Dock. Weitere Docks nur bei mehreren Bildschirmen. |
| Design | Vorlagen, Farbmodus, Akzentfarbe oder Windows-Akzent, weniger Bewegung, Textgröße. Designprofile eingeklappt. |
| Modi & Profile | Arbeitsprofile starten und bearbeiten. Fokus-Timer mit Dauer und Pausen. Messwerte, Spielerkennung und FPS-Quelle. |
| Module | Aufgaben, Notizen, Dateiablage und Löschen ihrer Daten. Wetter, Kalender und Weltuhr. Phone Connect mit Freigaben, Empfangsordner und eingeklapptem eigenen Zertifikat. |
| Datenschutz | Mikrofon, Kamera und Hinweise. Zwischenablageverlauf mit Aufbewahrung und Löschen. OBS, Twitch und YouTube. |
| System | Autostart, Sprache, Beenden. Sieben häufige Tastenkürzel, weitere eingeklappt. Updates. Diagnose, Rückweg und Zurücksetzen. |

## Entscheidungen vom 6. Dezember 2026

| Status | Entscheidung | Grund, Alternative und Neubewertung |
| --- | --- | --- |
| Lokal umgesetzt | Native WPF-Oberfläche mit festen Bereichen und Untermenüs | Bestehende Fokus-, Automation- und Installationspfade sind direkt verfügbar. Horizontale Hauptnavigation bietet weniger Raum für längere Kategorien. Eine Liste ohne Untermenüs erschwert tiefe Einstellungen. Prüfe bei neuer Kategorie, ob sie eine eigenständige Nutzeraufgabe abdeckt. |
| Lokal umgesetzt | Gemeinsames Materialfeld für die Island | Das bisherige Grundmaterial und die Materialauswahl in den Details beschrieben dieselbe sichtbare Entscheidung. Das gemeinsame Feld bildet vorhandene Werte und gespeicherte Profile reversibel auf die Oberfläche ab. iPhone Black bewahrt das hinterlegte Flächenmaterial und die Farbwerte. Bei neuen Materialtypen zuerst das vorhandene Feld erweitern. |
| Lokal umgesetzt | Direkter Start-Pin-Editor | Dock und Start sind getrennte Ziele und werden entsprechend bearbeitet. Der App-Katalog liefert gültige Einträge. Vorhandene Pins bleiben über ihre gespeicherte Identität bearbeitbar. Bei nachgewiesenen Problemen mit großen Katalogen die App-Auswahl mit der vorhandenen Katalogsuche abgleichen. |
| Lokal umgesetzt | Suche aus tatsächlichen Controls | Deutsche und englische Titel, Pfad, Synonyme und dynamisch verfügbare Aktionen liefern ein gemeinsames Ziel. Ein separater handgepflegter Textkatalog kann mit aktiven Controls auseinanderlaufen. Ranking anhand konkreter wiederkehrender Suchbegriffe nachprüfen. |
| Lokal umgesetzt | Native Desktop-Bühne | Ein eingebettetes Motiv trägt die Übersicht und Island-Vorschau. Ein fensterfüllendes Motiv auf jeder Detailseite hätte die Kontrastarbeit und die visuelle Dichte erhöht. Varianten anhand nachgewiesener Erkennbarkeit oder Vorschauqualität bewerten. |

## App-Auswahl vom 27. Dezember 2026

**Apps hinzufügen** klappt direkt in der Seite auf: Suchfeld, Symbol, Name und ein Plus, das nach dem Klick zum Haken wird. Ein weiterer Klick entfernt die App wieder. Die Auswahl startet nie ein Programm und bleibt für mehrere Apps offen. Dock-Pins, Start-Pins und die Apps der Modi verwenden dasselbe Element (`SettingsWindow.AppPicker.cs`). Dokumente und Deinstallierer stehen nicht zur Wahl.

Grund: Der bisherige Knopf am Dock öffnete NexShell Start, wo ein Klick die App startet. Start und Modi hatten dagegen lange Auswahllisten ohne Suche und Symbole. Alternative war ein Auswahlmodus in NexShell Start. Er hätte zwei Bedeutungen für denselben Klick geschaffen und die Einstellungen verdeckt. Neu bewerten, falls Kataloge mit mehreren hundert Programmen eine Gruppierung brauchen.

## Nachweise

- Windows 11 Build 26300, Windows-x64-Release, null Fehler und Warnungen. 89 Kernprüfungen und drei WPF-Prüfgruppen bestanden. Die WPF-Prüfung deckt alle neun Seiten, zweisprachige Navigation zur FPS-Quelle, Taskleisten-Rückweg, Zwischenablage- und Updateziele sowie unabhängiges Anheften und Lösen der Start-Pins ab.
- Unter Windows zeigte die Probe das WPF-Fenster mit neutralem App-Katalog und zwei Testbildschirmen. Visuell geprüft wurden Übersicht, Island, Monitore, App-Listen, Datenschutz und der geöffnete Suchtreffer für die FPS-Quelle. Zusätzlich wurde die helle Übersicht bei 130 % Textgröße und Mindestbreite begutachtet. [Desktop-Prüfung](../tests/NexShell.Desktop.Tests/Program.cs)
- Der lokale Vorabtest verpackte den Kandidaten mit Assembly-Version 0.15.0 per Inno Setup 6.7.4. Ein Upgrade mit eigener QA-App-ID installierte die Anwendungsdateien über 0.14.0 und erhielt Testeinstellungen und Testnotizen bytegenau. Ein zweiter Test wartete auf den echten NexShell-Setup-Mutex und startete die installierte Anwendung automatisch mit dem separaten Testprofil. Beide Testinstallationen wurden entfernt. Vollständige Narrator-, Kontrastdesign- und Misch-DPI-Durchläufe stehen aus. [Deployment](DEPLOYMENT.md)

## Veröffentlichung

Am 6. Dezember 2026 wurde **0.16.0 Beta 1** aus `becba51` als Vorabversion für Windows 11 x64 veröffentlicht. Der selbstenthaltende Build, die Windows-CI, 89 Kernprüfungen und drei WPF-Prüfgruppen bestanden. Das Setup, die abgetrennte RSA-PSS-Updatesignatur und die SHA-256-Datei wurden beim Upload mit dem lokalen Build verglichen. [GitHub-Release](https://github.com/Phantom-35/NexShell/releases/tag/0.16.0-beta.1) · [Windows-CI](https://github.com/Phantom-35/NexShell/actions/runs/47635388107)

Ein Upgrade von 0.15.0 mit eigener QA-App-ID wartete auf den NexShell-Setup-Mutex, installierte das unveränderte Kandidatenprogramm und öffnete die native App. Das Testprofil blieb bytegenau erhalten. Die Testinstallation wurde entfernt. Der Updater aus dem veröffentlichten 0.15.0-Build fand die Beta über die öffentliche GitHub-API, akzeptierte die RSA-PSS-Signatur und lud alle 66.803.923 Bytes mit passender SHA-256-Prüfsumme herunter. Die stabile GitHub-Route zeigt weiterhin 0.10.5. [Update-Verfahren](UPDATE_SYSTEM.md)
