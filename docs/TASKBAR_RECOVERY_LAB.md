# Taskleisten-Ersatz · isolierter Recovery-Versuch

**4. Dezember 2026 · Laborcode gebaut, Windows-Ausführung ausstehend.** Die öffentlichen Modi bleiben Koexistenz und Abstimmung auf die systemeigene Auto-Hide-Regel. Die Beta kann die Windows-Taskleiste nicht ausblenden und keine Arbeitsfläche reservieren.

## Aufbau und Rückweg

Der händisch kompilierte WPF-Test startet einen getrennten Guard-Prozess derselben Binärdatei. Nur der Guard schreibt Windows-Sichtbarkeit. Er ermittelt die von der Explorer-Shell besessenen Taskleisten und identifiziert sie über HWND, PID und Prozessstartzeit. Er merkt sich ausschließlich Zustände, die er selbst ändern will. Er prüft Sichtbarkeit nach Änderungen und rollt auch bei teilweise ausgeführter Anforderung oder fehlerhafter AppBar-Registrierung zurück. Der Guard besitzt den AppBar-HWND, ermittelt per `ABM_QUERYPOS` die vorgeschlagene Position, fordert mit `ABM_SETPOS` den unteren Bereich an und entfernt die AppBar vor Wiederherstellung mit `ABM_REMOVE`. Das ist ein Reservierungsversuch. Der Test stellt dabei kein Produkt-Dock dar. [Microsoft AppBar](https://learn.microsoft.com/en-us/windows/win32/shell/application-desktop-toolbars) · [Microsoft ShowWindowAsync](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-showwindowasync)

Der Test bricht nach höchstens 60 Sekunden, bei Ende des Elternprozesses, auf manuelles Signal oder bei einem erkannten Monitor- bzw. Eigentumswechsel ab. Er blendet nur die ursprünglich von ihm ausgeblendeten und noch eindeutig identifizierten HWNDs wieder ein. Eine wiederhergestellte oder ersetzte Explorer-Taskleiste wird nicht erneut ausgeblendet. Wenn der Guard selbst abrupt endet, gibt es in diesem Prototyp keinen weiteren unabhängigen, dauerhaft verfügbaren Wiederherstellungsprozess. Auch Ab-/Anmeldung, Suspend, Explorer-Neustart und wechselnde AppBar-Zustände benötigen eine reale isolierte Prüfung vor jeder Produktfreigabe. Taskleisten-Verhalten, Arbeitsfläche und Sichtbarkeit des Docks nach einem solchen Übergang sind offen.

## Ausführung und Notfall

Nur in einer separaten Windows-VM mit Checkpoint und zugänglicher VM-Konsole ausführen:

```powershell
dotnet build tests/NexShell.Desktop.Tests -c Release -p:NexShellTaskbarLab=true -o artifacts/taskbar-lab
.\artifacts\taskbar-lab\NexShell.Desktop.Tests.exe --taskbar-lab
```

Zur normalen Rückkehr im Labor Enter drücken oder die gleiche Binärdatei in einer zweiten Konsole mit `--taskbar-lab-restore` ausführen. Wenn der Guard ausfällt, in der VM **Strg+Umschalt+Esc** nutzen, den Task-Manager über die VM-Konsole auswählen und **Windows-Explorer → Neu starten**. Wenn auch der Shell-Neustart im Gast nicht zugänglich ist, VM aus dem Checkpoint wiederherstellen. Der unabhängige Notfallweg ist bis zur tatsächlichen VM-Prüfung ein Entwurf.

| Prüfpunkt | Stand |
| --- | --- |
| Leere und bereits unsichtbare Ziele, teilweise ausgeführtes Ausblenden, fehlerhafte Reservierung | Modelltest für Rollback und Beibehaltung vorhandener Zustände |
| Geänderte Explorer-Identität, fehlgeschlagene Rückkehr, erneuter Versuch | Modelltest für Identitätsbindung, Retry und idempotente Wiederherstellung |
| Guard/AppBar-Code und Standard-Build ohne Schalter | Beide erfolgreich gebaut |
| Echte Windows-Sichtbarkeit, Arbeitsfläche und Vollbild, normaler Stopp und Abbruch, getrenntes Beenden von Elternprozess und Guard | VM-Prüfung offen |
| Neustart von Explorer, gesperrte Sitzung, Suspend, Ab- und Anmeldung, gemischte DPI und mehrere Monitore | VM-Prüfung offen. Der aktuelle Versuch lehnt mehrere Monitore ab. |

Die Entwicklungsumgebung stellte keine getrennte Windows-VM bereit. Für die spätere Produktintegration sind außerdem ein dauerhaft erreichbares Dock, Monitor- und Auto-Hide-Verhalten, Windows-Tasten-/Tray-Grenzen und eine Benutzerfreigabe mit Rückfallfrist praktisch nachzuweisen. Das Labor wird separat kompiliert und ist im Beta-Installer unerreichbar. [Sicherheitsvertrag](SECURITY.md)
