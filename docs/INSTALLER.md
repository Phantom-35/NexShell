# NexShell installieren und entfernen

Für 0.10.5 bleibt die AppId gleich. Das unsignierte lokale Setup kann 0.10.4 aktualisieren. Die Update-Oberfläche kann passende Pakete speichern, der Setup-Start erfolgt separat. [Updates](UPDATE_SYSTEM.md)

Für die lokale Abnahme des Redesigns ist **NexShell-Setup-0.10.4-x64.exe** vorgesehen. Das Paket verwendet dieselbe AppId und erlaubt ein Upgrade von 0.10.3. [Design Overhaul](DESIGN_OVERHAUL.md)

Das aktuelle Paket heißt **NexShell-Setup-0.10.3-x64.exe**. Es installiert unter Windows 11 x64 ab Build 26100 für das aktuelle Konto nach **%LOCALAPPDATA%/Programs/NexShell**. Es bündelt WPF, .NET und ASP.NET Core und benötigt für den normalen Start ein Windows-Benutzerkonto. Startmenü-Eintrag ist Standard. Desktop-Verknüpfung und Start nach der Installation sind optional. Autostart wird im Settings Center ausgewählt. [Anleitung](USER_GUIDE.md)

Das Setup verwendet eine konstante AppId, kontrolliert laufende Prozesse und blockiert die Installation eines älteren Pakets über eine neuere Programmversion. Vor Upgrade und Deinstallation NexShell über den Infobereich beenden. Das Programm speichert Änderungen, meldet Windows-Benachrichtigungen ab und gibt den Setup-Mutex zuletzt frei. Der Installer verwendet die Wiederherstellung und Uninstall-Verwaltung von Inno Setup.

Deinstallation über **Installierte Apps** oder den zugehörigen Uninstaller entfernt installierte Programmdateien, Verknüpfungen und einen auf diese Installation verweisenden Autostart. Daten bleiben standardmäßig erhalten. Die interaktive, optionale Löschung umfasst nur bekannte Einstellungs-, Wetter-, Fokus-, Clipboard-, Notiz-, Aufgaben-, Shelf-, OBS- und Log-Dateien des Standardprofils. Abgebrochene Transferreste und externe Originale oder empfangene Dateien verbleiben erhalten. Die stille Deinstallation erhält Daten.

Die lokale Beta ist **unsigniert**. Build-Manifest und SHA-256 prüfen den referenzierten Build. Für die spätere öffentliche Verteilung ist Authenticode-Signierung mit einem geeigneten Code-Signing-Zertifikat und RFC-3161-Zeitstempel vorgesehen. Windows SmartScreen bleibt aktiv. [Deployment](DEPLOYMENT.md) · [SignTool](https://learn.microsoft.com/windows/win32/seccrypto/using-signtool-to-sign-a-file)
