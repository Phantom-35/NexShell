# Tests und Messungen

## Phase 5 · Productivity am 1. Dezember 2026

Geprüft wurde der ungepackte Release-x64-Build auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die zwei physischen Bildschirme liefen mit 1920 × 1080 und 1920 × 1200 Pixeln, beide bei 96 DPI.

### Build und automatisierte Modelltests

`dotnet build NexShell.slnx -c Release --nologo -warnaserror` lieferte 0 Warnungen und 0 Fehler. Der Konsolen-Runner bestand **43 von 43** Prüfungen. Die acht neuen Fälle decken Schema-4-Migration und Privacy-Defaults, sichere Shelf-Referenzen und Originaldateien, Verlaufssuche, Deduplizierung, Kapazität, Ablauf, DIB-Validierung, atomare Datendateien und beschädigte Inhalte, Fälligkeit, Neustartzustand, Zeitrücksprung, die Berliner Sommerzeitlücke sowie die Notch-Priorität beim Datei-Drop ab.

### Windows-Desktop und angeschlossene Hardware

| Bereich | Ergebnis |
| --- | --- |
| File Shelf | Zwei eigens erstellte PNG-Dateien direkt aus Explorer auf die sichtbare Notch gezogen. Die Drop-Zone öffnete sich. Bildvorschauen erschienen im Panel. Eine Referenz wurde per Windows-Drag-and-drop an eine zweite WinForms-Anwendung übergeben. Ein entfernter Eintrag ließ sein Original bestehen. Eine verschobene Datei wurde als nicht verfügbar angezeigt und ihre Referenz blieb beim Neustart erhalten. |
| Clipboard | Opt-in nach Migration bestätigt. Harmlose Testtexte und eine kompatible DIB kamen über echte Windows-Clipboard-Updates an. Windows-Ausschlussmarker, Suche, Favorit, Deduplizierung, Einzelklick und die Kopieraktion funktionierten. Pause und Deaktivierung unterbanden neue Erfassung. Verschlüsselter Verlauf wurde nach Neustart gelesen und auf ausdrückliche Bestätigung gelöscht. |
| Notizen | Der konfigurierte globale Shortcut öffnete eine neue Notiz. Mehrzeiliger Text wurde automatisch gespeichert und nach Neustart wieder angezeigt. Ein nativer Medienplayer blieb während der Notizbearbeitung sichtbar. Eine tatsächliche Lautstärkeänderung ließ den Fokus im Editor. Der Lautstärkewert wurde wiederhergestellt. |
| Aufgaben und Erinnerungen | Aufgabe mit sofort fälliger Erinnerung gespeichert und den Hinweis an der echten Notch gesehen. Erledigen und Wiederöffnen wurden geprüft. Nach Neustart blieb die Aufgabe vorhanden und der gemeldete Hinweis erschien kein zweites Mal. |
| Einstieg und Sprache | Navigation von der Notch und aus den Einstellungen geprüft. Das Produktivitätsfenster zeigte in Englisch übersetzte Bedienelemente. Die Testläufe verwendeten isolierte Testdaten und stellten die vorgefundenen Einstellungen wieder her. |
| Produktivitätsfenster auf zweitem Monitor | Die Notch wechselte auf den zweiten physischen Monitor. Das Produktivitätsfenster öffnete dort bei X=2510 und Y=71 mit 740 × 525 Pixeln bei 96 DPI. Das Dock blieb am ersten Monitor. |
| Regressionen | Release 0.5.0 übernahm 24 alte Pins. App-Suche, Overflow, Auto-Hide, Dock-Ausrichtung, getrennte Ziele, Vollbild und Rückkehr, native Medienbefehle, Settings-Shortcut-Konflikt, Profil-Import und -Export sowie reguläres Ende funktionierten. Die Geometrie der Windows-Taskleiste blieb gleich. |

Die Datenschutzkennzeichnung wurde mit einem gezielt gesetzten Windows-Format getestet. Das Verhalten einzelner Passwortmanager und Bildformate außerhalb des unterstützten DIB-Formats hängt vom jeweiligen Windows-Angebot ab. Offen bleiben physischer Standby mit fälliger Erinnerung, Uhrzeit- und Zeitzonenwechsel am echten Desktop, reale Misch-DPI-Wechsel, Monitor-Hotplug, Narrator, Spotify, physisches Akku-/Bluetooth- und internes Helligkeitsverhalten. Zeit und DST wurden in den Modelltests simuliert. Das Projekt installiert keinen Hintergrunddienst für Erinnerungen.

### Ressourcenmessung

Zwei getrennte Starts mit geschlossenem Settings Center und jeweils 120 Sekunden Leerlauf. Beide Overlays waren sichtbar. Ein Lauf deaktivierte alle Produktivitätsmodule. Der andere aktivierte sie mit einer lokalen Testablage von acht PNGs und einem kleinen, eigens für die Abnahme erzeugten Clipboard-Verlauf. Danach folgten 18 Zyklen mit Modulwechseln, Notch öffnen und schließen, Theme-Wechsel und Settings neu öffnen. Der Leerlauf am Ende dauerte 25 Sekunden.

Working Set und privater Commit stammen aus dem Windows-Prozesszustand. Die Heap-Reihen stammen aus einem temporär installierten `dotnet-counters` 10.0.750501 mit fünf Sekunden Auflösung. Der Heap-Wert gilt für die letzte GC und kann vor der ersten gemeldeten Collection bei null liegen. Zusätzlich wurden GDI-, USER- und allgemeine Handles aufgezeichnet. [Microsoft · .NET Runtime Metrics](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/built-in-metrics-runtime)

| Szenario | Working Set | Private Bytes | GDI / USER / Handles |
| --- | ---: | ---: | ---: |
| Phase 4, 96 Sekunden Leerlauf | 180,5 MiB | 89,4 MiB | 75 / 43 / 896 |
| Phase 5, Module aus, 120 Sekunden Leerlauf | 181,8 MiB | 92,0 MiB | 75 / 43 / 917 |
| Phase 5, Module an, 120 Sekunden Leerlauf | 180,5 MiB | 92,0 MiB | 79 / 45 / 941 |
| Nach 6 Bedienzyklen | 254,3 MiB | 144,8 MiB | 90 / 59 / 996 |
| Nach 12 Bedienzyklen | 265,4 MiB | 154,6 MiB | 90 / 59 / 996 |
| Nach 18 Bedienzyklen | 268,1 MiB | 152,3 MiB | 90 / 61 / 998 |
| 25 Sekunden später, Fenster geschlossen | 267,6 MiB | 144,1 MiB | 90 / 51 / 984 |

Die beiden Leerlaufproben verbrauchten seit ihrer ersten Probe jeweils ungefähr 0,33 und 0,45 Sekunden CPU-Zeit. Die 18 Bedienzyklen beanspruchten rund 14,1 Sekunden CPU-Zeit. Während der Bedienung stieg der gemessene verwaltete Heap von 16,9 MiB nach einer frühen Collection auf 30,8 MiB in der letzten Stichprobe. Der GC meldete zuletzt 48,2 MiB zugesicherten Speicher. Die privaten Bytes gingen nach der Bedienung teilweise zurück. GDI blieb während der drei Interaktionsstichproben bei 90. Diese Reihe ordnet die Phase-4-Beobachtung ein. Ob ein Leck vorliegt, erfordert längere Reihen mit Heap- und nativen Allokations-Traces. Das Ziel von 150 MiB Working Set bleibt offen. Der Lauf erzwingt keine Garbage Collection und leert den Working Set nicht.

Die lokale Clipboard-Testdatei belegte verschlüsselt rund 27 KiB. Für Datei-Shelf werden keine Originale oder Vorschaubilder kopiert. Acht kleine PNG-Vorschauen wurden beim Öffnen erzeugt. Schaltereignisse stoppen Clipboard-Listener, Vorschaujobs und inaktive Timer. Die Dock-Fenstererkennung verwendet bei reinen Positionsereignissen nur die erforderliche Vordergrundprüfung. Unterschiede zwischen Phasen und Laufbedingungen sind Momentaufnahmen.

Für eine Wiederholung den Release-Build mit `--background` starten, in **Produktivität** die Module für den jeweiligen Lauf einstellen und vor der Messung das Settings Center schließen. In einer zweiten PowerShell lassen sich Prozessgröße, CPU-Zeit und Handles parallel zum Laufzeit-Meter abfragen.

```powershell
Get-Process NexShell | Select-Object CPU, WorkingSet64, PrivateMemorySize64, HandleCount
dotnet-counters collect -p (Get-Process NexShell).Id --duration 00:00:02:00 --refresh-interval 5 --format csv --counters 'System.Runtime[dotnet.gc.last_collection.heap.size,dotnet.gc.last_collection.memory.committed_size]' --output nexshell-metrics.csv
```

## Phase 4 · Customization und User Experience am 1. Dezember 2026

Geprüft wurde der ungepackte Release-x64-Build auf Windows 11 Home Build 26300 mit .NET SDK 11.0.100 und .NET Desktop Runtime 10.0.15. Die zwei physischen Monitore liefen mit 1920 × 1080 bzw. 1920 × 1200 Pixeln, beide bei 96 DPI.

### Build und automatisierte Modelltests

`dotnet build NexShell.slnx -c Release --nologo -warnaserror` lieferte 0 Warnungen und 0 Fehler. Der paketfreie Runner bestand **35 von 35** Prüfungen. Die sieben neuen Fälle behandeln Schema-3-Migration, Wiedererkennung eines getrennten Ziels, Positionierung bei modellierten negativen Koordinaten und 150 % DPI, Validierung von Layouts und Farben, Profil-Import und -Export, Dock-Überlauf und gültige beziehungsweise ungültige Shortcut-Belegungen. Die vorherigen 28 Fälle prüfen weiterhin Speicherung, Fehlerbehandlung, Notch-Zustandslogik und Dock-Fenstermodell.

### Windows-Desktop und angeschlossene Hardware

| Bereich | Ergebnis |
| --- | --- |
| Settings Center und Darstellung | Hell und Dunkel sichtbar geprüft. Glass auf den echten Overlays angewendet. Randabstand von 21 DIP sofort gemessen. Wechsel zu Englisch und Suche nach dem Akzent funktionierten per UI Automation. |
| Persistenz und Profile | Ein Schema-3-Testprofil mit 24 Pins wurde migriert. Profil im Windows-Dateidialog exportiert, entfernt und erneut importiert. Eine Datei mit unbekanntem Befehlsfeld wurde abgelehnt. Sprache und gespeichertes Profil blieben nach Neustart erhalten. Das ursprüngliche Benutzerprofil und seine Sicherung wurden bytegenau wiederhergestellt. |
| Monitor und DPI | Notch links bei Fensterkoordinaten X=733 und Y=21, Dock rechts bei X=2644 und Y=1070. Beide HWNDs meldeten 96 DPI. Rechts- und Linksausrichtung beim selben Dock geprüft. |
| Dock und Shell | Der Überlauf zeigte alle 24 Testpins. Suche, Auto-Hide und Einblenden per Griff bestanden. Randloses Vollbild im Vordergrund blendete beide Overlays am Ziel aus. Schließen stellte sie wieder her. Die Geometrie der Windows-Taskleiste blieb gleich. |
| Notch und Medien | Globales Auf- und Zuklappen sowie Abschalten geprüft. Ein nativer Testplayer veröffentlichte eine echte Windows-Mediensitzung. Titel und Pause am Player wurden über NexShell bestätigt. |
| Tastenkürzel und Prozessende | Ein separater Testprozess reservierte zuerst das Settings-Kürzel. NexShell meldete den Konflikt und registrierte das Kürzel nach Freigabe und Wiederholungsversuch. Getestet wurden Settings, Suche, Notch und Dock. Beim Abschalten der Notch und nach Programmende ließ sich ihr Kürzel extern registrieren. Die Zweitinstanz endete und der ursprüngliche Prozess blieb erreichbar. |

Der Hintergrundstart wurde im Leerlaufversuch praktisch verwendet. Ein echter Windows-Anmeldezyklus mit aktivem Autostart wurde ausgelassen. Offen bleiben Narrator und Windows-Kontrastdesigns, eine vollständige Tastaturbegehung, Heißwechsel und Standby, reale Misch-DPI- und Hochformatkonfigurationen, Spotify und hardwareabhängige Notebook-Funktionen. Die Simulation des 150-%-Monitors ersetzt keinen echten Windows-DPI-Wechsel. Frühere Ergebnisse für App-Starts, Fensteraktionen, DWM-Vorschau, HDMI-Audio und Browser-Medien stehen weiter unten.

### Ressourcenmessung

Frischer Prozess pro Phase, dieselbe Windows-Sitzung und das vorhandene Benutzerprofil, Settings geschlossen. Gemessen wurden Working Set, privater Commit, CPU-Zeit, GDI- und USER-Objekte, Handles und Threads. Es handelt sich um einzelne Stichproben auf einem benutzten Desktop. Andere Vordergrundereignisse und Schwankungen des Window Managers sind möglich. CPU-Werte geben die zusätzlich verbrauchte Prozessorzeit seit der ersten Probe an. Speicherwerte stehen für den Zeitpunkt am Ende des Intervalls.

| Build und Dauer | CPU-Zeit | Working Set | Private Bytes | GDI / USER |
| --- | ---: | ---: | ---: | ---: |
| Phase 3, 36,07 s | 1.250 ms | 213,2 MiB | 136,2 MiB | 78 / 47 |
| Phase 4, 36,05 s | 78 ms | 180,3 MiB | 89,2 MiB | 75 / 43 |
| Phase 4, 96,11 s | 141 ms | 180,5 MiB | 89,4 MiB | 75 / 43 |

Phase 4 lag zwischen Sekunde 36 und 96 bei 180,3 bis 180,5 MiB Working Set und 89,2 bis 89,4 MiB privatem Commit. Am Ende zählte der Prozess 896 Handles und 13 Threads. Das Working-Set-Ziel von 150 MiB bleibt offen. Der Unterschied zur Phase-3-Stichprobe erlaubt wegen einzelner Messläufe keine allgemeine Leistungszusage.

Im separaten Desktop-Durchlauf mit 24 Testpins, Dateidialogen, Vollbild und nativer Medienprobe wurden anschließend acht Zyklen mit Theme-Wechsel, Notch-Interaktion und Schließen und Wiederöffnen des Settings Centers durchgeführt. Das Working Set stieg von 282,5 auf 294,2 MiB. Private Bytes stiegen von 161,3 auf 206,2 MiB. GDI ging von 113 auf 109, USER von 83 auf 82 und die Handles von 1.400 auf 1.389. Der private Anstieg bleibt ein Messpunkt für längere Serien und Heap-Analyse. Diese Stichprobe belegt keine stetige Zunahme von GUI-Objekten. Es gab keine erzwungene Garbage Collection und kein künstliches Leeren des Working Sets.

Die Codeprüfung fand reguläre Uhr-Timer nur für sichtbare Inhalte. Der Fortschrittstimer läuft bei erweiterter Notch und laufender Medientimeline. Die übrigen Timer bedienen Ereignisgruppen, Hover, verzögertes Speichern und die kurze Lebensdauer geöffneter Vorschauen. Der Dock-Icon-Cache fasst 256 Einträge. DWM-Vorschauen werden bei Stopp, Ablauf oder neuer Vorschau freigegeben. Identische Fenstersnapshots lösen keinen weiteren Dock-Render aus. Für eine langfristige Abnahme fehlen wiederholte längere A/B-Läufe, Heap-Zeitreihen, Framezeiten und ein separater Vergleich mit deaktivierten Modulen.

Working Set und privater Commit lassen sich nach einem frischen Hintergrundstart jederzeit in PowerShell abfragen.

```powershell
Get-Process NexShell | Select-Object CPU, @{n='WorkingMiB';e={[math]::Round($_.WorkingSet64 / 1MB, 1)}}, @{n='PrivateMiB';e={[math]::Round($_.PrivateMemorySize64 / 1MB, 1)}}, HandleCount
```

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
