# Tests und Messungen

## Phase 3 · Dynamic Notch am 1. Dezember 2026

Geprüft wurde der ungepackte Release-x64-Build auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die beiden Bildschirme liefen mit 1920 × 1080 bzw. 1920 × 1200 Pixeln und jeweils 96 DPI.

### Automatisierte Modelltests

`dotnet build NexShell.slnx -c Release -warnaserror` lieferte 0 Warnungen und 0 Fehler. Der paketfreie Runner bestand **28 von 28** Prüfungen. Zehn zusätzliche Modellfälle decken Sitzungsauswahl, gleichzeitige Hinweise, verspätete und schnelle Lautstärkeereignisse, Rückkehr zur aktuellen Sitzung, Hidden/Expanded, Steuerungsfähigkeiten bei lückenhaften Metadaten, Timeline und Seeking, modellierte Akkuschwellen sowie die Übernahme früherer Einstellungen und Pins ab.

### Windows-Desktop und angeschlossene Hardware

| Bereich | Ergebnis |
| --- | --- |
| Chrome und Edge | Beide Browser veröffentlichten laufende lokale QA-Dateien in Windows. Phase 3 erkannte beide Sitzungen und wechselte zwischen ihnen. Browserbefehle Play/Pause, Vor und Zurück sowie ein Seek auf 1:05 wurden angenommen und in der Notch angezeigt. |
| Nativer Windows-Player | Der Testplayer spielte eine lokale WAV-Datei über Windows MediaPlayer und meldete Titel, Interpret, Album und ein eigenes Testcover. Die Notch zeigte das Bild. Nicht angebotene Titelsprungbefehle waren deaktiviert. |
| System-Audio | Ein externer Core-Audio-Schreibvorgang und eine automatisiert ausgelöste Windows-Lautstärketaste erschienen im HUD. Lautstärke und Mute aus NexShell änderten den echten Standardausgang. Die Wahl des anderen HDMI-Ausgangs in Windows wurde verfolgt. Ausgang, Lautstärke und Mute wurden nach den Tests wiederhergestellt. |
| Zustandswechsel | Beim Ablauf des HUD erschien die aktuelle Sitzung. Nach Beenden des Players während des HUDs folgte die Uhr. Der Lautstärkehinweis verdrängte die erweiterte Medienbedienung nicht. |
| Aktivierung und Hardwaregrenzen | Medien aus- und einschalten meldete eine echte Sitzung ab und danach wieder an. Das deaktivierte Lautstärkemodul zeigte bei realer Änderung keinen Hinweis. Der Desktop zeigte weder Akku noch Helligkeitsregler. Der aktivierte Bluetooth-Status erkannte eine leere Verbindungsliste. |
| Overlay und Foundation | Echter Zeigerklick auf Pause ohne Vordergrundwechsel, Hover-Öffnen und automatisches Einklappen, schnelle Klickfolgen, Monitorwahl, Vollbild am Zielmonitor und Rückkehr nach Schließen getestet. Bei deaktiviertem Dock wurde die Rückkehr aus Vollbild nach einem Korrekturlauf verifiziert. App-Suche, Zweitstart, reguläres Beenden und Start mit den ursprünglichen Einstellungen bestanden. |

Echte Akku-, Lade- und Helligkeitsänderungen, eine physische Bluetooth-Verbindungsänderung, Spotify-Wiedergabe, Standby, Misch-DPI, Hotplug und exklusives Spielvollbild bleiben offen. Akkuschwellen und Prioritätskonflikte im Runner sind modellierte Fälle.

### Leerlaufstichprobe

Kurzer Vergleich auf demselben Rechner. Jeweils frischer Start, Settings nach zwei Sekunden geschlossen, nach weiteren zwei Sekunden ungefähr fünf Sekunden Leerlauf ohne Mediensitzung. CPU-Zeit ist die Differenz der Prozess-CPU-Zeit. Working Set enthält auch gemeinsam genutzte Seiten, Private Bytes erfasst privaten Commit.

| Build | Intervall | CPU-Zeit | Working Set | Private Bytes |
| --- | ---: | ---: | ---: | ---: |
| Phase 2 | 5,004 s | 0 ms | 188,7 MiB | 101,6 MiB |
| Phase 3 | 5,007 s | 46,88 ms | 191,0 MiB | 104,9 MiB |

Die Stichprobe zeigt rund 2,3 MiB mehr Working Set und 3,3 MiB mehr Private Bytes. Sie ersetzt die längere Messung der privaten residenten Speicherseiten, CPU-Last, Kaltstartzeit und Bildwiederholrate nicht. Der gesamte Working Set lag bei beiden Stichproben über 150 MiB. [Entwicklungsbericht Dynamic Notch](DYNAMIC_NOTCH.md)

## Phase 2 · Smart Dock am 1. Dezember 2026

Release x64 wurde auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET 10 Desktop Runtime 10.0.15 geprüft. Die beiden Bildschirme liefen mit 1920 × 1080 bzw. 1920 × 1200 Pixeln und jeweils 96 DPI. Der Release-Build hatte **0 Warnungen und 0 Fehler**. Der paketfreie Runner bestand **18 von 18** Prüfungen. Die zusätzlichen Tests decken Schema-1-Migration, App-Identität und Gruppierung, fehlende Einträge, Pin-Reihenfolge und Vollbild-Geometrie ab.

| Bereich | Beobachtetes Ergebnis |
| --- | --- |
| App-Katalog, Suche und Icons | Die App-Suche zeigte 250 Windows-Einträge. `7-Zip File Manager` startete aus seinem klassischen Startmenü-Eintrag, Rechner aus dem paketierten Eintrag. Der native Adapter lieferte PNG-Bilder für beide. |
| Fensterfilter | Ein separates Prüfformular erschien im Snapshot. Sein sichtbares Toolfenster und sein unsichtbares Hilfsfenster fehlten. Alle verwendeten WinEvent-Hooks registrierten sich. |
| Fenstergruppen und Aktionen | Zwei Datei-Explorer-Fenster erschienen in einer Gruppe. Ein ausgewähltes Gruppenfenster erhielt den Vordergrund. Rechner wurde anhand seiner App-ID seinem Pin zugeordnet und per Dock fokussiert, minimiert und wiederhergestellt. |
| Pins | Hinzufügen und Entfernen im Katalog und Menü geprüft. Mehrfaches Ziehen zwischen zwei echten Dock-Tasten aktualisierte die Anzeige und die gespeicherte Reihenfolge. Der Test deckte auf, dass der Dock-Dienst beim ersten Speichern zu früh freigegeben wurde. Nach der Korrektur blieben Dock und Suche über mehrere Schreibvorgänge nutzbar. |
| Schnellzugriffe und Vorschau | Das Systemmenü zeigte Audio, Netzwerk, Bluetooth und Anzeige. Audio öffnete die Windows-Seite für Sound. Die Vorschau zeigte den tatsächlichen Rechner-Inhalt im separaten, passiven Fenster. |
| Auto-Hide und Vollbild | Der Griff öffnete per Hover und erschien nach dem Verlassen wieder. Normales Maximieren ließ das Dock sichtbar. Randloses Vollbild blendete es auf demselben Monitor aus. Beim Schließen erschien es wieder. Auf Monitor 2 blieb das Dock während Vollbild auf Monitor 1 sichtbar. |
| Arbeitsfläche | Separater, lesender AppBar-Test meldete die primäre Taskleiste bei `(0,1032)–(1920,1080)`. Die App verwendet den Windows-Arbeitsbereich im Koexistenzmodus. |
| Foundation | Notch-Aufklappen, Monitorwechsel, Settings, Dock-Sichtbarkeit, Zweitstart und reguläres Beenden bestanden weiterhin. Die finale Release-Version übernahm einen gespeicherten App-Pin nach Neustart. Das ursprüngliche Benutzerprofil wurde nach dem Test bytegenau wiederhergestellt. |

Offene manuelle Abnahmen sind exklusives Spielvollbild, andere Windows-Editionen oder Versionen, andere physische DPI, Hotplug und erhöhte Anwendungen. [Entwicklungsbericht Smart Dock](SMART_DOCK.md)

## Phase 1 · Prüfungen vom 1. Dezember 2026

Umgebung war Windows 11 Home x64 Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die beiden physischen Bildschirme hatten 1920 × 1080 und 1920 × 1200 Pixel, jeweils 96 DPI. Der Release-Build der Solution endete mit 0 Warnungen und 0 Fehlern.

```powershell
dotnet build NexShell.slnx -c Release
dotnet run --project tests/NexShell.Tests/NexShell.Tests.csproj -c Release --no-build
```

Der paketfreie Runner meldete **12 von 12** bestandene Prüfungen. Er deckt Validierung, Speichern und Wiederherstellung, Schutz neuerer Dateien und sicheres Scheitern beim Schreiben, Monitorauswahl, Rechenfälle mit 96/144 DPI und negativen Koordinaten und Verkleinerung bei geringer Arbeitsfläche ab. Die Live-Prüfung verwendete den Release-Build, Windows UI Automation und Zeigereingaben.

| Bereich | Beobachtetes Ergebnis |
| --- | --- |
| Start, Instanzschutz und Tray | Einstellungen können geschlossen werden, während die Overlays weiterlaufen. Zweitstart beendet sich und öffnet die Einstellungen im ursprünglichen Prozess. Tray öffnet sie ebenfalls. Beenden über Tray und Settings räumte die Fenster auf. Der Prozess protokollierte Exitcode 0 und ließ sich erneut starten. |
| Fokus und Hit-Testing | Ein realer Zeigerklick klappte die Notch auf und änderte das Vordergrundfenster nicht. Eine vollständig transparente Ecke ließ den Klickbereich darunter erreichbar. Kompakte und erweiterte Darstellungen wurden sichtbar geprüft. |
| Position und DPI | Beide Overlays wechselten gemeinsam zwischen den realen Monitoren. Per-Monitor-V2 wurde am HWND bestätigt. Die Notch begann bei Y=8 Pixel, das Dock endete 8 Pixel über dem jeweiligen Arbeitsbereich. 125 % machten die Notch-Fensterfläche 555 statt 444 Pixel breit. Die Taskleisten-Geometrie blieb bei Tray-Beenden gleich. |
| Einstellungen und Bedienbarkeit | Hell, Dunkel, System, Akzent und Sichtbarkeit wurden an der laufenden App gewechselt. Hell/Dunkel wurden visuell geprüft. Gewählter Monitor, Größe und Erscheinungsbild blieben beim Neustart erhalten. UI Automation konnte beide Sichtbarkeitsschalter bedienen. |
| Dock | Hover vergrößerte einen Button von 46 auf etwa 52 Pixel. Reduzierte Bewegung hielt ihn bei 46 Pixel. Ein lokal ausgewähltes `winver.exe` erschien als Pin, wurde tatsächlich gestartet und ließ sich aus dem Dock entfernen. |
| Lokaler Start | Der in der README dokumentierte PowerShell-Befehl öffnete die drei Fenster ohne erhöhte Rechte. Die App hatte keinen TCP-Listener, und der Startbefehl endete nach dem Beenden mit Exitcode 0. |

Offen sind der reale Wechsel zwischen unterschiedlichen DPI, physisches Abziehen und Wiederanschließen, Explorer-Neustart, weitere Taskleisten- und Kontrastkonfigurationen sowie eine Abnahme mit Narrator. Performance-Zielwerte wurden noch nicht nach dem folgenden Messplan geprüft. Medien- und Notch-Ereignisprüfungen folgen im späteren Medienpfad.

## Leistung messen

Messe Release x64 ohne Debugger. Notiere CPU, GPU, Windows-Build, Bildwiederholrate, DPI und aktive Module. Verwende ein typisches Testsystem und ein zweites System oder eine VM für Kompatibilitätstests. GPU- und Animationswerte werden auf realer Hardware erhoben. [Windows Performance Toolkit](https://learn.microsoft.com/en-us/windows-hardware/test/wpt/)

| Zielwert | Vorgehen |
| --- | --- |
| Ø CPU unter 1 % im Leerlauf | Nach 60 Sekunden Aufwärmzeit drei Läufe von je fünf Minuten. Vergleiche den prozentualen Anteil an der gesamten logischen CPU-Kapazität. Protokolliere zusätzlich absolute CPU-Zeit und separat eine laufende Mediensitzung. |
| Möglichst unter 150 MB RAM | Privaten Working Set nach Aufwärmen und Peak bei aktiver Nutzung erfassen. Nach wiederholtem Öffnen, Schließen und Modulwechsel auf dauerhaftes Wachstum prüfen. |
| Mindestens 60 FPS auf geeigneter Hardware | Auf geeignetem Display dieselben Auf- und Zuklapp- sowie Hover-Animationen mehrfach erfassen. Frame-Zeiten, 95. Perzentil und ausgelassene Frames auswerten. Im Idle auf einen dauerhaft aktiven Rendering-Callback prüfen. |
| Start möglichst unter zwei Sekunden | Zeit vom Prozessstart bis zur sichtbaren, bedienbaren ersten Oberfläche messen. Kalte und warme Starts getrennt in mindestens fünf Läufen berichten. System- und Medieninitialisierung auch bei langsamen Quellen beobachten. |

## Spätere Abnahmen

- **Fensterintegration** mit mehreren Fenstertypen, virtuellen Desktops, erhöht gestarteten Apps und echten Vollbild-/Randlos-Szenarien prüfen. Bei AppBar zusätzlich Absturz und Explorer-Neustart testen.
- **Lokale Module** bei fehlender Hardware, verweigerten Berechtigungen und schnellem Deaktivieren prüfen. Clipboard-Löschung und ausgeschlossene Formate mit synthetischen Testdaten verifizieren.
- **Phone Connect** mit Android und iOS, nicht bestätigtem Gerät, abgelaufener Kopplung, Widerruf, unterbrochener Übertragung, ungewöhnlichen Dateinamen und Größenlimits prüfen.
- **Verteilung** auf frischem Windows als Standardbenutzer testen. Installation, Upgrade, unterbrochenes Update, Wiederherstellung und Deinstallation mit ihren Artefakten protokollieren.

[Projektstatus](PROJECT_STATUS.md) · [Roadmap](ROADMAP.md) · [Sicherheit](SECURITY.md)
