# NexShell 0.12.2 · Taskleiste und Tastaturfokus

Stand 5. Dezember 2026. **Island First und Dock Second** bleiben die Gestaltungsregeln.

## Experimenteller Taskleisten-Ersatz

Unter **Smart Dock → Windows-Taskleiste** starten. Windows muss den unteren Rand des Dock-Monitors freigeben. Auf dem Testsystem war das mit Windows-Auto-Hide möglich. Bei fest reserviertem Rand bricht der Versuch vor einer Änderung der Explorer-Sichtbarkeit ab. Nach erfolgreicher Übernahme zeigt NexShell einen 25-Sekunden-Test mit **Für diese Sitzung beibehalten**. Jeder Neustart beginnt im bisherigen Koexistenz- oder Koordinationsmodus. Windows-Taste und Explorer bleiben verfügbar.

Ein separater NexShell-Prozess verwaltet die AppBar und schreibt vor dem Ausblenden ein atomisches, sitzungsbezogenes Journal. Ausgewählt werden ausschließlich die zur Explorer-Shell gehörenden Taskleisten des Dock-Monitors. HWND, PID und Prozessstartzeit schützen vor Wiederverwendung einer alten Identität. Die AppBar verhandelt den unteren Rand per `ABM_NEW`, `ABM_QUERYPOS` und `ABM_SETPOS`. Anschließend prüft der Guard den tatsächlichen Monitor-Arbeitsbereich. Die Höhe folgt der stabilen Dock-Grundgröße. Das sichtbare Dock verwendet die physischen Monitorgrenzen und bleibt im normalen Desktop-Betrieb verfügbar. Panelwechsel, Magnification und Fokusmodus verändern die Reservierung nicht. Die ausdrückliche Vollbildausnahme bleibt aktiv.

Die AppBar-Beziehung endet per `ABM_REMOVE`. Das Journal wird nach bestätigter Wiederherstellung entfernt. Der Guard beendet seine Übernahme bei verlorener Explorer-Identität, Monitor-/Arbeitsflächenänderungen, Sperren, Suspend, Hauptprozessende oder bei einer erneut sichtbaren Explorer-Taskleiste. Unter Windows-Auto-Hide akzeptiert er ausschließlich den bis zu zwei Pixel hohen Aufklappstreifen am Bildschirmrand. Weiteres Aufklappen löst Rückbau aus. Es gibt keine erneute Verbergungsschleife und keinen produktiven `ABM_SETSTATE`-Aufruf. Bei beendetem Guard versucht das Hauptprogramm die Journal-Recovery. Setup und Deinstallation warten auf den Guard oder bitten um Schließen der Anwendung.

Cairo/ManagedShell koppelt seine Sichtbarkeitsüberwachung an die Explorer-Auto-Hide-Einstellung. Seelen UI dokumentiert einen Explorer-Absturz durch wiederholte Ausblend- und Auto-Hide-Anfragen bei der Shell-Initialisierung. Deshalb verwendet NexShell eine begrenzte Übernahme mit Rückbau bei Abweichung. [Microsoft AppBar](https://learn.microsoft.com/en-us/windows/win32/shell/application-desktop-toolbars) · [Position und Arbeitsfläche](https://learn.microsoft.com/en-us/windows/win32/shell/abm-setpos) · [Cairo ExplorerHelper](https://github.com/cairoshell/ManagedShell/blob/master/src/ManagedShell.AppBar/ExplorerHelper.cs) · [Cairo AppBarManager](https://github.com/cairoshell/ManagedShell/blob/master/src/ManagedShell.AppBar/AppBarManager.cs) · [Seelen UI #1968](https://github.com/eythaann/Seelen-UI/issues/1968)

### Rückwege

- **Smart Dock → Windows-Taskleiste wiederherstellen** oder Rechtsklick auf freie Dock-Fläche und dieselbe Aktion wählen.
- **Strg+Alt+Umschalt+F12**, falls der Guard das Kürzel registrieren konnte.
- Aus Task-Manager **Neuen Task ausführen** oder `cmd.exe`: `"%LOCALAPPDATA%\Programs\NexShell\NexShell.exe" --restore-taskbar`. Der Befehl signalisiert einen laufenden Guard und versucht danach unabhängig vom Hauptprogramm die Journal-Wiederherstellung.
- Falls Explorer weiterhin keine Taskleiste zeigt und NexShell beendet ist, lässt sich die Shell über den Windows-Task-Manager neu starten. Dieser Notfallfall wurde auf dem persönlichen Desktop nicht ausgelöst.

## Globaler visueller Fokus

WPF setzt auch bei Mausaktivierung den Tastaturfokus. Die bisherigen Template-Trigger verwendeten diesen Zustand allein und zeichneten dadurch nach Klicks eine dauerhafte Linie. NexShell unterscheidet zentral die Eingabemethode über den WPF-Dispatcher, ohne globale Eingabeüberwachung. Tab, Navigations- und Aktivierungstasten schalten sichtbaren Fokus ein. Maus-, Stift- und Touch-Aktivierung schalten ihn aus. Die Templates prüfen zusätzlich weiterhin den echten Fokus des Elements. Texteditoren behalten Cursor und Eingabefokus. Hover, Pressed, Auswahl und aktive Systemaktionen behalten ihre eigenen Zustände.

Angepasst wurden allgemeine Buttons, freie Icon- und Textaktionen, Launcher- und Settings-Zeilen, Filter, Listen, Toggles, Slider, Comboboxen, Suchrahmen, Island-Header und Medien-Timeline. Die gemeinsam genutzten Stile gelten auch in Produktivitäts-, Widget-, Gaming- und Datenschutzansichten. [WPF-Fokus](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/focus-overview) · [Fokusdarstellung](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/styling-for-focus-in-controls-and-focusvisualstyle)

## Praktische Desktop-Prüfungen

Windows 11 Home mit zwei angeschlossenen Monitoren. Über das Settings Center des lokalen 0.12.2-Builds wurde der Test mit fester Windows-Taskleiste zunächst abgewiesen. Mit temporär aktiviertem Windows-Auto-Hide bestätigten unabhängige Win32-Abfragen die primäre Reservierung von **84 px**, ein sichtbares Dock **4 px** vom unteren Bildschirmrand, die Übernahme des Zielmonitors und das lokale Journal. Die primäre Taskleiste wurde als verborgen beobachtet. Windows legte später seinen zwei Pixel hohen Aufklappstreifen zurück. Der Versuch blieb aktiv und endete ohne Bestätigung nach rund 25 Sekunden. Der separate Wiederherstellungsbefehl lief erfolgreich. Die ursprüngliche Windows-Einstellung, beide sichtbaren Explorer-Taskleisten und beide Arbeitsbereiche wurden anschließend verifiziert. Die sekundäre AppBar wurde nicht separat als Ziel übernommen.

Die interaktive Fokusprobe verwendet das echte WPF-Launcher-Control über einem neutralen Testfenster. Tab zeigte den Rahmen am Power-Button. Anklicken und Wegbewegen ließen ihn verschwinden, während der Button weiter den Eingabefokus behielt. Geprüft wurde die gerenderte Template-Eigenschaft. Eine visuelle Einzelabnahme jedes Moduls steht aus.

Offen sind echte Ausfälle von Guard und Hauptprozess während der Übernahme, Explorer-Neustart, An-/Abmeldung, Suspend, Monitor-Hotplug, gemischte DPI, die Vollbildmatrix und ein Vergleich maximierter Drittprogramme. Für diese Fälle bleibt die [Recovery-Matrix](TASKBAR_RECOVERY_LAB.md) der Testplan.

## Installierte Anwendung und Veröffentlichung

Das Paket stammt aus Commit `17af5ac`. Der Release-Build hatte 0 Fehler und 0 Warnungen. 83 Core-Prüfungen, beide WPF-Prüfgruppen und GitHub Actions bestanden. Die Desktop-Regressionsprüfungen deckten Fokus, Live-Glas und Monitorwechsel, Power-Flyout, Audio-Theme, DWM-Vorschauen und den verzögerten Dock-App-Start ab.

Das Upgrade einer getrennten 0.12.1-Testinstallation wartete auf den App-Setup-Mutex, startete den installierten Build 0.12.2 erneut und erhielt die Einstellungen bytegenau. Die Taskleisten-Test- und Rückbauaktionen waren im installierten Settings Center vorhanden. Der mitinstallierte Befehl `--restore-taskbar` beendete sich bei intakter Windows-Taskleiste erfolgreich. Den Rückbau eines ausgefallenen aktiven Guards im installierten Paket deckt diese Prüfung nicht ab.

Die regulär installierte 0.12.1 zeigte nach der Suche auf dem Beta-Kanal **Herunterladen und installieren** für 0.12.2 Beta 1. Der Update-Code aus 0.12.1 bestätigte die RSA-PSS-Updatesignatur und lud 66.493.834 Byte mit der SHA-256-Prüfsumme des Release-Builds. Der stabile Kanal bleibt bei 0.10.5. [Beta-Release](https://github.com/Phantom-35/NexShell/releases/tag/0.12.2-beta.1) · [Windows-CI](https://github.com/Phantom-35/NexShell/actions/runs/47445782212)
