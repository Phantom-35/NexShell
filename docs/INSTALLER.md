# NexShell installieren und entfernen

0.14.0 integriert das NexShell-Mehrgrößen-ICO in Setup, Produkt-EXE und Verknüpfungen. Die bestehende AppId und die Zielpfade bleiben erhalten. [Markenidentität](PRODUCT_ACCEPTANCE_0.14.0.md#gestaltung-und-markenidentität)

Das Beta-Paket heißt **NexShell-Setup-0.10.8-x64.exe**. Es installiert unter Windows 11 x64 ab Build 26100 für das aktuelle Konto nach **%LOCALAPPDATA%/Programs/NexShell**. Es bündelt WPF, .NET und ASP.NET Core. Das Setup erstellt einen Startmenü-Eintrag und optional eine Desktop-Verknüpfung. Autostart wird im Settings Center ausgewählt. Ab 0.10.5 kann die regulär installierte App signierte Nachfolgepakete über das Settings Center installieren. [Anleitung](USER_GUIDE.md) · [Updates](UPDATE_SYSTEM.md)

Das Setup verwendet eine konstante AppId, kontrolliert laufende Prozesse und blockiert die Installation eines älteren Pakets über eine neuere Programmversion. Bei einem manuell gestarteten Upgrade oder einer Deinstallation NexShell zuvor über den Infobereich beenden. Beim In-App-Update fährt NexShell selbst herunter und das Setup wartet auf die Freigabe des Mutex. Das Programm speichert beim Beenden Änderungen und meldet Windows-Benachrichtigungen ab. Der Installer verwendet die Wiederherstellung und Uninstall-Verwaltung von Inno Setup.

Deinstallation über **Installierte Apps** oder den zugehörigen Uninstaller entfernt installierte Programmdateien, Verknüpfungen und einen auf diese Installation verweisenden Autostart. Daten bleiben standardmäßig erhalten. Die interaktive, optionale Löschung umfasst nur bekannte Einstellungs-, Wetter-, Fokus-, Clipboard-, Notiz-, Aufgaben-, Shelf-, OBS- und Log-Dateien des Standardprofils. Abgebrochene Transferreste und externe Originale oder empfangene Dateien verbleiben erhalten. Die stille Deinstallation erhält Daten.

Das Setup der Beta hat keine Authenticode-Signatur. GitHub liefert SHA-256 und die getrennte NexShell-Signatur für die eingebaute Update-Prüfung. Windows SmartScreen bleibt aktiv. [Deployment](DEPLOYMENT.md) · [SignTool](https://learn.microsoft.com/windows/win32/seccrypto/using-signtool-to-sign-a-file)
