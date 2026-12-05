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
- Eine neutral bestückte WPF-Island hielt Titel, Uhr und Position beim Pausieren und entfernte den Titel beim Wegfall der Sitzung. Die Probe belegt Darstellung und Zustandsübergang. Spotify bleibt eine separate manuelle Abnahme.
- Die Settings-Übersicht des Kandidaten wurde im laufenden WPF-Fenster mit neutralen Daten gerendert und visuell geprüft. Gemischte DPI, Hotplug, ein physisches Präzisions-Touchpad und die isolierte Wiederherstellungsmatrix für beide Taskleisten-Testvarianten bleiben offen. Der laufende produktive Taskleisten-Guard blieb für die Tests unangetastet.

## Beta und Upgrade

Version 0.15.0 wird als Vorabversion `0.15.0-beta.1` paketiert. Bestehende Dock- und Monitorwerte, Arbeitsprofile und lokale Moduldaten verwenden ihre vorhandenen Pfade und Formate. Die Vorabversionssuche in 0.14.0 liegt unter **System → Softwareupdate**. Die öffentliche Prüfung ruft den Release-Code aus dem 0.14.0-Paket auf und verifiziert getrennte Update-Signatur und vollständige Paketdatei. Die Installations- und Downloadprüfung erfolgen getrennt.
