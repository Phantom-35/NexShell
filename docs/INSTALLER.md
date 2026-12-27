# NexShell installieren und entfernen

0.14.0 integriert das NexShell-Mehrgrößen-ICO in Setup, Produkt-EXE und Verknüpfungen. Die bestehende AppId und die Zielpfade bleiben erhalten. [Markenidentität](PRODUCT_ACCEPTANCE_0.14.0.md#gestaltung-und-markenidentität)

Das Beta-Paket heißt **NexShell-Setup-0.10.8-x64.exe**. Es installiert unter Windows 11 x64 ab Build 26100 für das aktuelle Konto nach **%LOCALAPPDATA%/Programs/NexShell**. Es bündelt WPF, .NET und ASP.NET Core. Das Setup erstellt einen Startmenü-Eintrag und optional eine Desktop-Verknüpfung. Autostart wird im Settings Center ausgewählt. Ab 0.10.5 kann die regulär installierte App signierte Nachfolgepakete über das Settings Center installieren. [Anleitung](USER_GUIDE.md) · [Updates](UPDATE_SYSTEM.md)

Das Setup verwendet eine konstante AppId, kontrolliert laufende Prozesse und blockiert die Installation eines älteren Pakets über eine neuere Programmversion. Beim In-App-Update fährt NexShell selbst herunter und das Setup wartet auf die Freigabe des Mutex. Das Programm speichert beim Beenden Änderungen und meldet Windows-Benachrichtigungen ab. Der Installer verwendet die Wiederherstellung und Uninstall-Verwaltung von Inno Setup.

## Entfernen

Entweder **NexShell-Einstellungen → System → Deinstallieren** oder **Windows-Einstellungen → Apps → Installierte Apps → NexShell**. Beide starten dasselbe Programm.

**Entscheidung, 27. Dezember 2026.** Auslöser war Bens „Es ist auch noch nicht so klar wo man deinstalliert“. Bis 0.33.0 brach die Deinstallation bei laufendem NexShell ab und verwies auf den Infobereich. Den blendet der Taskleisten-Ersatz aus. Jetzt bittet sie NexShell nach der Rückfrage mit `--quit`, sich zu schließen, und wartet bis zu 15 Sekunden auf App und Taskleisten-Wächter. Ein von Hand gestartetes Setup macht es ab 0.33.1 genauso.

| Was | Wann es verschwindet |
| --- | --- |
| Programmdateien, Verknüpfungen, Eintrag in Windows | immer |
| Autostart: Run-Eintrag, sein Zustand im Task-Manager und die Aufgabe | immer, wenn sie auf diese Installation zeigen |
| Heruntergeladene Updates, Symbol- und Wetterspeicher, Protokolle | immer |
| Firewall-Freigabe für Phone Connect | wenn es eine gibt und die Windows-Abfrage bestätigt wird, nicht bei stiller Deinstallation |
| Einstellungen, Pins, Notizen, Aufgaben, Zwischenablage, gelernte Apps, OBS- und Kalenderzugang | nur nach „Ja“ auf die Frage am Ende |
| Empfangene Dateien und eigene Originale | nie |

Der Ordner `%LOCALAPPDATA%\NexShell` wird nur gelöscht, wenn er danach leer ist. Unbekannte Dateien darin und Ordner, die nur Verweise sind, bleiben unberührt. **Alternative:** den ganzen Ordner löschen. Verworfen, weil dort auch Dateien liegen könnten, die nicht von NexShell stammen.

**Geprüft am 27. Dezember 2026** mit dem Testpaket (eigene AppId, eigener Ordner, Wegwerfdaten) bei laufendem NexShell mit Taskleisten-Ersatz: NexShell schließt sich, die Windows-Taskleiste kommt zurück, „Nein“ behält die Daten, „Ja“ löscht sie, eine fremde Datei bleibt. Programmordner, Startmenü und Eintrag in Windows sind weg. Autostart-Eintrag und Aufgabe entfernte `--remove-traces` an der regulären Installation. Die reguläre Installation selbst wurde nicht deinstalliert. **Offen:** Entfernen einer vorhandenen Firewall-Freigabe.

**Ohne NexShell.exe, 0.33.5.** Bis 0.33.4 entfernte NexShell.exe Aufgabe und Firewall-Freigabe selbst (`--remove-traces`). Sperrte ein Virenscanner die Datei, blieben sie zurück. Jetzt macht das die Deinstallation allein: Sie bittet NexShell über das Ereignis `Local\NexShell.SetupExit`, sich zu schließen, löscht über die Aufgabenplanung nur Aufgaben, die genau diese Installation starten, und fragt nach Administratorrechten nur, wenn es eine Firewall-Regel für diese Datei gibt. **Geprüft** mit dem Testpaket bei laufendem NexShell und gelöschter EXE sowie mit gesperrter EXE: Aufgabe, Autostart, Verknüpfung und Windows-Eintrag sind weg, eine fremde Aufgabe mit ähnlichem Namen bleibt. Eine noch gesperrte Datei bleibt liegen, das Programm sagt es. **Offen:** Firewall-Regel mit echter Administratorabfrage.

Das Setup der Beta hat keine Authenticode-Signatur. GitHub liefert SHA-256 und die getrennte NexShell-Signatur für die eingebaute Update-Prüfung. Windows SmartScreen bleibt aktiv. [Deployment](DEPLOYMENT.md) · [SignTool](https://learn.microsoft.com/windows/win32/seccrypto/using-signtool-to-sign-a-file)
