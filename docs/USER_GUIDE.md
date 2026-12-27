# NexShell benutzen

> NexShell ist noch in Arbeit, du nutzt es auf eigene Gefahr. [Hinweis zu Garantie und Haftung](../README.md)

Benötigt Windows 11 x64 ab Build 26100. Öffne die lokal bereitgestellte NexShell-Setup-Datei und folge den Schritten. Die Beta enthält die benötigten .NET-Laufzeiten. Der Eintrag **NexShell** im Windows-Startmenü öffnet das Settings Center. Das Setup bietet optional eine Desktop-Verknüpfung und einen Start nach Abschluss.

Die Dynamic Island sitzt am oberen Bildschirmrand. Fahre mit der Maus darüber, um Medien und aktivierte Module zu öffnen. Die Symbolleiste oben öffnet einzelne Widgets und Produktivitätsansichten direkt. Die Lupe im Smart Dock öffnet die App-Suche. Bei einem aktiven Einzelfenster minimiert ein Klick auf sein Dock-Symbol das Fenster. Ein weiterer Klick stellt es wieder her. Mehrere Fenster erscheinen als Liste im Dock. Die Schnellsteuerung am rechten Dock-Ende bietet Audio, Verbindungszustand und Anzeige. Über das NexShell-Symbol im Infobereich lässt sich die App öffnen oder beenden. Im Settings Center kannst du Bildschirme, Darstellung, Module, Startverhalten und Tastenkürzel einstellen.

Die geöffnete Island zeigt deinen Tag. Tippe in die Zeile darunter: „10 min Pizza“ startet einen Timer, „morgen 15 Uhr Zahnarzt“ wird eine Erinnerung, „Brot kaufen“ eine Aufgabe. Ein Klick auf den Kreis hakt sie ab. Wetter und Kalender richtest du über die Zeilen in der Island ein. [Island im Alltag](ISLAND_DAY.md)

Optionale Integrationen benötigen eigene Voraussetzungen. Webcam und Mikrofon setzen passende Windows-Geräte voraus. OBS muss lokal laufen und WebSocket-Authentifizierung verwenden. Chats brauchen eigene autorisierte API-Zugänge. Phone Connect benötigt PC und Handy im selben WLAN und beim ersten Mal eine Windows-Bestätigung. Für unterwegs geht Tailscale mit demselben Konto auf beiden Geräten. Spiel-FPS benötigen eine passende aktive RTSS-Quelle oder Windows-ETW-Zugriff für PresentMon.

Das Raster im Smart Dock öffnet **NexShell Start**. Suche nach Namen, nutze die alphabetische Übersicht oder starte angeheftete Apps. Unter **Smart Dock → Apps & Start** kannst du Dock- und Start-Pins separat bearbeiten, personalisierte Vorschläge einschalten und ihre lokalen Nutzungsdaten löschen. Das Reglersymbol rechts öffnet die Schnellsteuerung. Unter **Dynamic Island → Ansicht** lässt sich das Material der Island auswählen. [Launcher](INTELLIGENT_LAUNCHER.md) · [Control Center](NATIVE_CONTROL_CENTER.md)

Soll das Dock die Windows-Taskleiste ersetzen, schalte es unter **Einstellungen → Smart Dock → Windows-Taskleiste** ein. NexShell übernimmt dann bei jedem Start. Zurück geht es mit demselben Schalter, per Rechtsklick auf das Dock oder mit **Strg + Alt + Umschalt + F12**. [Dock als Windows-Taskleiste](TASKBAR.md)

Über **Updates** in der Kopfzeile gelangst du zu **System → Updates**. Aktiviere **Vorabversionen einbeziehen**, wenn du Betas finden möchtest. In der regulären Installation lädt **Herunterladen und installieren** das von NexShell geprüfte Update, startet die Installation und öffnet NexShell danach erneut. Windows kann beim Setup eine Sicherheitsabfrage anzeigen. [Update-Verfahren](UPDATE_SYSTEM.md)

Wähle **NexShell-Einstellungen → System → Deinstallieren** oder **Windows-Einstellungen → Apps → Installierte Apps**. NexShell schließt sich dabei selbst. Einstellungen und lokale Moduldaten bleiben standardmäßig erhalten. Beim interaktiven Entfernen kannst du der Löschung der erkannten NexShell-Profildateien zustimmen. Persönliche Originaldateien und empfangene Dateien werden dabei nicht gelöscht.
