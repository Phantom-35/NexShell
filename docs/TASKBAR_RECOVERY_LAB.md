# Taskleisten-Ersatz · isolierter Recovery-Versuch

**0.12.2:** Der Produktpfad verwendet einen getrennten Guard, schreibt ein Sitzungsjournal und hat einen zeitlich begrenzten Einstieg. Start, Arbeitsfläche und automatischer Rückbau wurden im kontrollierten Windows-Test geprüft. Diese Notiz dokumentiert den historischen Laboraufbau und die weiterhin offenen Crash-Szenarien. [Aktuelle Produktabnahme](PRODUCT_ACCEPTANCE_0.12.2.md)

**4. Dezember 2026 · Laborcode gebaut, Windows-Ausführung ausstehend.** Die öffentlichen Modi bleiben Koexistenz und Abstimmung auf die systemeigene Auto-Hide-Regel. Die Beta kann die Windows-Taskleiste nicht ausblenden und keine Arbeitsfläche reservieren.

## Aufbau und Rückweg

Der händisch kompilierte WPF-Test startet einen getrennten Guard-Prozess derselben Binärdatei. Der Guard ermittelt die von der Explorer-Shell besessenen Taskleisten und identifiziert sie über HWND, PID und Prozessstartzeit. Vor jedem Ausblenden legt er die Identität atomar in einem lokalen Sitzungsjournal ab. Er prüft Sichtbarkeit nach Änderungen und rollt auch bei teilweise ausgeführter Anforderung oder fehlerhafter AppBar-Registrierung zurück. Der Guard besitzt den AppBar-HWND, ermittelt per `ABM_QUERYPOS` die vorgeschlagene Position, fordert mit `ABM_SETPOS` den unteren Bereich an und entfernt die AppBar vor Wiederherstellung mit `ABM_REMOVE`. Das ist ein Reservierungsversuch. Der Test stellt dabei kein Produkt-Dock dar. [Microsoft AppBar](https://learn.microsoft.com/en-us/windows/win32/shell/application-desktop-toolbars) · [Microsoft ShowWindowAsync](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-showwindowasync)

Der Test bricht nach höchstens 60 Sekunden, bei Ende des Elternprozesses, auf manuelles Signal oder bei einem erkannten Monitor- bzw. Eigentumswechsel ab. Bei einem Guard-Absturz liest der Elternprozess das Journal und stellt die weiterhin eindeutig identifizierten Fenster wieder her. Wenn beide Prozesse beendet sind, kann die manuelle Wiederherstellung dasselbe Journal verwenden. Die Fensterprüfung verlangt eine passende Explorer-Identität. Ab-/Anmeldung, Suspend, Explorer-Neustart und AppBar-Bereinigung beim Absturz bleiben reale isolierte Prüfungen vor jeder Produktfreigabe.

## Ausführung und Notfall

Nur in einer separaten Windows-VM mit Checkpoint und zugänglicher VM-Konsole ausführen:

```powershell
dotnet build tests/NexShell.Desktop.Tests -c Release -p:NexShellTaskbarLab=true -o artifacts/taskbar-lab
.\artifacts\taskbar-lab\NexShell.Desktop.Tests.exe --taskbar-lab
```

Zur normalen Rückkehr im Labor Enter drücken oder die gleiche Binärdatei in einer zweiten Konsole mit `--taskbar-lab-restore` ausführen. Der Schalter signalisiert einen laufenden Guard oder verarbeitet das Journal in einer später geschlossenen Sitzung derselben Windows-Anmeldung. Wenn das scheitert, in der VM **Strg+Umschalt+Esc** nutzen und im Task-Manager **Windows-Explorer → Neu starten** wählen. Wenn auch der Shell-Neustart im Gast nicht zugänglich ist, VM aus dem Checkpoint wiederherstellen. Der Notfallweg wartet auf den tatsächlichen VM-Test.

| Prüfpunkt | Stand |
| --- | --- |
| Leere und bereits unsichtbare Ziele, teilweise ausgeführtes Ausblenden, fehlerhafte Reservierung | Modelltest für Rollback und Beibehaltung vorhandener Zustände |
| Geänderte Explorer-Identität, fehlgeschlagene Rückkehr, erneuter Versuch | Modelltest für Identitätsbindung, Retry und idempotente Wiederherstellung |
| Zeitpunkt des Checkpoints und Wiederherstellung über gespeicherte Identität | Modelltest prüft den Checkpoint vor der Mutation und die Wiederherstellung aus dem gespeicherten Zustand |
| Guard/AppBar-Code und Standard-Build ohne Schalter | Beide erfolgreich gebaut |
| Echte Windows-Sichtbarkeit, Arbeitsfläche und Vollbild, normaler Stopp und Abbruch, getrenntes Beenden von Elternprozess und Guard | VM-Prüfung offen |
| Neustart von Explorer, gesperrte Sitzung, Suspend, Ab- und Anmeldung, gemischte DPI und mehrere Monitore | VM-Prüfung offen. Der aktuelle Versuch lehnt mehrere Monitore ab. |

Die Entwicklungsumgebung stellte keine getrennte Windows-VM bereit. Für die spätere Produktintegration sind außerdem ein dauerhaft erreichbares Dock, Monitor- und Auto-Hide-Verhalten, Windows-Tasten-/Tray-Grenzen und eine Benutzerfreigabe mit Rückfallfrist praktisch nachzuweisen. Das Labor wird separat kompiliert und ist im Beta-Installer unerreichbar. [Sicherheitsvertrag](SECURITY.md)
