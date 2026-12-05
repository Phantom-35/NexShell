# NexShell 0.15.0 · Vereinfachte Desktop-Bedienung

Stand 5. Dezember 2026. **Island First und Dock Second** bleiben die dauerhaften Regeln. Das Settings Center bleibt ein Windows-Fenster.

## Settings Center

Eine überarbeitete Seitenleiste hätte wenig Platz für die gemeinsame Desktop-Vorschau geschaffen. Eine einzige lange Einstellungsseite hätte häufige Ziele weiter auseinandergezogen. Die horizontale Navigation hält die Suche fest erreichbar und gibt der Vorschau und den Detailseiten die volle Breite. Die originäre Horizontgrafik ist ein Settings-Motiv. Die Vorschau zeigt beide vorhandenen Oberflächen an ihren typischen Positionen und spiegelt deren Sichtbarkeit, Material und Maßstab. Die Monitorübersicht verwendet die tatsächlichen Bildschirmrechtecke und zeigt Primärstatus, Island und Dock. Zusätzliche Docks können pro Bildschirm oder für alle Bildschirme aktiviert werden.

Medien haben eine Hauptentscheidung. Die gewöhnlichen Lautstärke-, Helligkeits- und Bluetooth-Hinweise teilen einen Regler. Der Akkuschalter bleibt getrennt. Bestehende Teilkonfigurationen bleiben gespeichert, und die UI stellt den Mischzustand dar. Erst ein expliziter Wechsel übernimmt denselben Wert in alle Optionen der Gruppe. Meldungsdauer, Dock-Ein-/Ausblendverzögerung und die Materialparameter Eckenradius, Rahmendicke und Schattengröße haben keine eigenen Controls mehr. Gespeicherte Werte, Presets und Profile behalten ihre Wirkung. Datenschutz, reduzierte Bewegung, Tastenkürzel, Recovery und Diagnose bleiben erreichbar.

## Dock und Start

Die vorherige Aktualisierung räumte sämtliche Dock-Children und Lens-Transforms ab. 0.15.0 hält feste Aktionen als dieselben Controls und gleicht App-Tiles nach App-ID ab. Nur neue oder entfernte Einträge ändern ihren Lifecycle. Die Reihung bleibt unabhängig vom visuellen Hover-Transform. Das Dock schützt die laufende Inline- oder Ziehinteraktion und gleicht anschließend den aktuellen Stand ab. Ein asynchrones Icon-Ergebnis muss vor dem Austauschen zur aktiven Tile-Revision passen.

`DockWorkspace` besitzt die montierten DockWindow-Ansichten und teilt ein Inventar, einen Icon-Cache, einen Fenstertracker und die bestehenden Systemdienste. Die Ansicht am jeweiligen Monitor positioniert und öffnet Start, Control Center, Details und Vorschauen. Das Öffnen eines Panels schließt ein anderes Dock-Panel, während das andere Dock sichtbar bleibt. Jedes Dock reagiert separat auf Vollbild im eigenen Bildschirmbereich. Monitorauswahl und Island-Auswahl werden separat aufgelöst. Die Ansicht am für das Haupt-Dock gewählten Bildschirm ist der einzige mögliche Teilnehmer des Taskleisten-Tests.

`Pins` bewahrt die bestehenden Dock-Einträge und ihre Reihenfolge. `StartPins` beginnt leer, da das ältere gespiegelte Layout keine gesonderte Nutzerentscheidung enthielt. Das Start-Kontextmenü bietet getrennte Anheft- und Löseaktionen. Beide Listen unterstützen eine eigene Ziehreihenfolge. Der Dock-Overflow verwendet die Dock-Pin-Liste weiter. Schema 13 bleibt additiv lesbar, und Designprofile enthalten diese Listen weiterhin nicht.

Pins, Empfehlungen und die alphabetischen Apps belegen eine WPF-Scrollfläche. Die Liste virtualisiert App-Zeilen im Recyclingmodus. Der einzelne Abschnittskopf wird bei Bedarf an den realisierten Listeneintrag gebunden. Suche und Fußzeile bleiben stehen. Der gemeinsame Scrollweg zählt normale Radimpulse zusammen, verarbeitet feinere Deltas direkt und gibt Randbewegungen an einen äußeren Scrollbereich weiter. WPF behält Tastatur, Scrollbar und Touch-Panning. Reduzierte Bewegung deaktiviert die Rad-Tweening-Animation.

Live-Vorschauen werden erst nach etwa 600 ms über einem geeigneten App-Eintrag geöffnet. Während der Wartezeit bleibt der Titelhinweis ausgeblendet. Wenn Vorschauen deaktiviert sind oder der Host nicht geöffnet werden kann, dient der App-Name als ruhiger Rückfall. DWM-Vorschauen bleiben passive, anklickbare Dock-Flächen.

## Arbeitsfläche

Windows liefert einen rechteckigen Arbeitsbereich (`rcWork`) pro Bildschirm. Eine Bottom-AppBar reserviert einen Streifen für maximierte Fenster. Reservierung und schwebende Darstellung gelten bei 0.15.0 innerhalb des ausdrücklich aktivierten, monitorbegrenzten Taskleisten-Tests. Die Reservierung bleibt dessen bisherige Voreinstellung. Schwebend überspringt der Guard die AppBar-Registrierung. Er prüft stattdessen, dass der untere Rand freigegeben ist, und behält Bestätigung, Timeout, Hotkey und Wiederherstellung. Schlechtere Sichtbarkeit hinter einem schwebenden Dock ist möglich. Normale Koexistenz benutzt die Windows-Arbeitsfläche ohne zusätzliche AppBar.

Das Verhalten von maximierten Fenstern folgt Windows. Ob das Codex Pet seine Position tatsächlich aus `rcWork` ableitet, bleibt eine Hypothese. Eine AppBar kann keinen nur mittig ausgesparten Rand in `rcWork` ausdrücken. Änderungen an Guard oder Explorer-Komposition weiterhin auf einer getrennten Testumgebung prüfen. [AppBar-Grundlagen](https://learn.microsoft.com/en-us/windows/win32/shell/application-desktop-toolbars) · [ABM_SETPOS](https://learn.microsoft.com/en-us/windows/win32/shell/abm-setpos) · [SHAppBarMessage](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage)

## Medien

GSMTC liefert die verfügbaren Sitzungen. Die Regression trat zwischen Sitzungswahl und sichtbarer Aktivität auf. `NotchState.Activity` wählte Medien standardmäßig nur bei „Playing“. Eine vorhandene „Paused“-Sitzung läuft nun durch dieselbe Standardansicht. Uhr, Titel und vorhandenes Cover sind kompakt erreichbar. Erweitert bleiben Steuerung und die pausierte Zeitposition verfügbar. Bei geschlossener Quelle endet die kompakte Medienanzeige. Ein aktives Gaming- oder Fokusprofil behält seine bestehende Priorität. Medien bleiben dort als gezielt gewählte Ansicht erreichbar.

## Prüfungen

- Windows 11, zwei physische Bildschirme. Der Desktop-Test positionierte je ein Dock, prüfte 13 schnelle Pin-/Overflow-Änderungen und die Identität von Start, Control Center, App-Tile und Magnification. Ein Panel öffnete auf dem zugehörigen Bildschirm und schloss das andere Panel. Der Test scrollte durch einen neutralen Katalog mit 1.000 Apps, prüfte Virtualisierung, feste Kopf- und Fußzeile, gerundete und feinere Radimpulse sowie den wieder sichtbaren Abschnittskopf.
- Windows-Desktop-Test mit zwei realen DWM-Quellfenstern. Die Vorschau blieb nach 320 ms geschlossen und zeigte in dieser Zeit keinen Namenshinweis. Die echten Bildpunkte beider Vorschauen, Zeigerübergang, Klickaktivierung und Freigabe bestanden.
- Eine neutral bestückte WPF-Island hielt Titel, Uhr und Position beim Pausieren und entfernte den Titel beim Wegfall der Sitzung. Separat bestätigte eine reale Spotify-Sitzung den Wechsel Playing → Paused → Playing über die NexShell-Windows-Medienintegration. Titel und Cover waren beim Pausieren weiter verfügbar. Ein Klick in der installierten Island, mehrminütige Pause und echtes Schließen von Spotify bleiben in der manuellen Matrix.
- Die Settings-Übersicht des Kandidaten wurde im laufenden WPF-Fenster mit neutralen Daten gerendert und visuell geprüft. Gemischte DPI, Hotplug, ein physisches Präzisions-Touchpad und die isolierte Wiederherstellungsmatrix für beide Taskleisten-Testvarianten bleiben offen. Die Prüfungen lösten keine Taskleisten-Übernahme aus.

- Rücknavigation aus Notiz, Aufgabe und Kalender, physische Zeigerrückkehr und Außenklick bestanden im Desktop-Test.
- Der WPF-Testprozess absolvierte 90 animierte Glas-/Modulzyklen. Private Bytes lagen beim Warm-up bei 131,0 MiB, nach Zyklus 90 bei 184,0 MiB und nach 30 Sekunden Ruhe wieder bei 131,0 MiB. Working Set 146,6 → 183,1 → 183,0 MiB. GDI blieb bei 44, USER lag bei 41 → 43 → 40. 2.796 WPF-Framecallbacks ergaben Median 13,5 ms und p95 27,0 ms. Der Kurztest misst den Probeprozess. GPU-Kosten, Langzeitverhalten und produktiver Working Set bleiben gesonderte Fragestellungen.

## Beta und Upgrade

[0.15.0-beta.1](https://github.com/Phantom-35/NexShell/releases/tag/0.15.0-beta.1) ist als öffentliche Vorabversion aus `f7e6aae` verfügbar. Der Release-Build hatte 0 Fehler und 0 Warnungen. 89 Kernprüfungen, drei WPF-Prüfgruppen und Windows-CI bestanden. [Windows-CI](https://github.com/Phantom-35/NexShell/actions/runs/47546565062)

Bestehende Dock- und Monitorwerte, Arbeitsprofile und lokale Moduldaten verwenden ihre vorhandenen Pfade und Formate. Das getrennte Inno-Upgrade wartete auf die Freigabe des Test-Guards, installierte die unveränderten Kandidatenbytes und erhielt die neutralen Datenfixtures. Eine zweite isolierte Installation prüfte mit dem echten Installer-Guard den automatischen Neustart des 0.15.0-Builds. Der neu gestartete Prozess nutzte ausschließlich das Testprofil. Beide QA-Installationen wurden danach entfernt. Die SettingsStore-Migration prüfte zusätzlich die Reihenfolge der Dock-Pins, die zunächst leere Start-Liste und die unabhängigen Monitor- und Medienwerte.

Für die öffentliche Prüfung wurde die veröffentlichte 0.14.0-Assembly geladen und ihre Methode `SettingsWindow.ReadReleases` mit beiden Kanaleinstellungen ausgeführt. Vorabversionen lieferten 0.15.0 Beta 1, während Stable bei 0.10.5 blieb. Die 0.14.0-Signaturprüfung akzeptierte die öffentliche RSA-PSS-Signatur. Ihr `UpdateDownload.Save` lud alle 66.638.370 Bytes, deren SHA-256 dem Build und dem GitHub-Digest entsprach. Die Prüfung brauchte weder Computer Use noch eine Änderung der regulären Installation. Der Installer verwendet die eigenständige NexShell-Signatur für Updates.

Unter **System → Softwareupdate** die Option **Vorabversionen einbeziehen** einschalten und **Nach Updates suchen** wählen. Eine registrierte Installation zeigt danach die Installationsaktion.
