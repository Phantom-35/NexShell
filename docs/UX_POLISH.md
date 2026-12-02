# NexShell 0.10.1 · UX und Visual Polish

**Stand 2. Dezember 2026.** UX-Polish-Version 0.10.1 auf Basis der installierbaren Beta 0.10.0. Als stabiles Release auf GitHub veröffentlicht. Island First und Dock Second bestimmen die Aufteilung.

## Bedienung

- **Settings Center.** Flache Gruppen mit horizontalen Trennlinien, eine schmalere Navigation, eine pillenförmige Suche und kompakte Aktionen. Der Schalter bewegt seinen Griff in kurzer Zeit unmittelbar nach dem Klick. Fokus, Hover, gedrückte und deaktivierte Zustände sind unterscheidbar. Reduzierte Bewegung und Windows-Kontrastdesigns unterdrücken zusätzliche Animationen.
- **Dynamic Island.** Eine Leiste bietet Medien, Einstellungen, aktivierte Produktivitätsmodule und direkte Ziele für einzelne Widgets. Die Widget-Übersicht fasst Daten zusammen. Dateiablage und Zwischenablage haben kleine Standardansichten. Notizen und Aufgaben erhalten mehr Platz bei Auswahl oder Erstellung eines Eintrags. Die Zwischenablage zeigt im geöffneten Verlauf einen kurzen Textausschnitt oder ein kleines Bild. Die Vorschau folgt neuen Einträgen bis zur bewussten Auswahl eines Eintrags.
- **Smart Dock.** Suche und Pin-Überlauf öffnen eine kompakte Dock-Fläche. Ein Klick auf eine aktive App mit genau einem Fenster minimiert es. Ein weiterer Klick stellt es wieder her. Mehrere Fenster öffnen eine sortierte Liste im Dock. Rechtsklick öffnet dieselben Fensteraktionen und die verfügbaren Start- und Pin-Aktionen. Hover zeigt eine Titelzeile innerhalb des Dock-Fensters. Das Smart Dock behält Glas, Magnification und den Arbeitsbereich von Windows.
- **Schnellsteuerung.** **Audio** regelt den Windows-Standardausgang und Mute. **Verbindungen** zeigt den Status aktiver lokaler WLAN-/Ethernet-Adapter und eine Bluetooth-Gerätezahl. **Anzeige** zeigt den Dock-Bildschirm und gegebenenfalls Akku und unterstützte interne Helligkeit. Direkte Windows-Links ergänzen Pairing, WLAN-Wechsel und erweiterte Geräteverwaltung. Die Island behält Mediensteuerung und konfigurierbare Systemhinweise. Ihre Systemregler sind verfügbar, wenn die Dock-Schnellsteuerung ausgeblendet ist. Helligkeit für einen anderen Island-Monitor bleibt dort erreichbar.

## Entscheidungen vom 2. Dezember 2026

| Status | Entscheidung | Gründe und Neubewertung |
| --- | --- | --- |
| Umgesetzt | Eine Symbolleiste in der Island | Direkte Wechsel zwischen Ansichten nutzen die bestehende Navigation und den gemeinsamen Resize-Pfad. Notiz- und Aufgabenlogik behält Eingaben und Bestätigungen. Die Drop-Zone hat Vorrang. Aktive Phone-Connect-Kopplung sperrt direkte Modulwechsel. |
| Umgesetzt | App-Suche und Fensteraktionen als Dock-Inhalt | Der bestehende WPF-Dock-Host besitzt App-Suche, Pin-Überlauf, Fenstergruppen und Schnellsteuerung. Ausdrücklich aufgerufene App-Suche kann die Dock-Fläche temporär öffnen und bekommt kurz Tastaturfokus. Nach dem Schließen gelten die gespeicherten Sichtbarkeitsregeln. |
| Umgesetzt | Fenstertitel im Dock | Die früheren WPF-Tooltips am Dock und der separate DWM-Host sind mögliche Ursachen für schwarze Zusatzfenster. Beide Pfade wurden entfernt. Die frühere Vorschau-Einstellung schaltet jetzt die Einblendung von Fenstertiteln. Live-Bilder erst mit belastbarer Komposition im selben Host und einer tatsächlichen Desktop-Abnahme erneut bewerten. |
| Umgesetzt | Systemquellen je sichtbarer Schnellsteuerung | Audio und Bluetooth nutzen vorhandene Windows-Adapter. Das Verbindungssegment beobachtet lokale Adressänderungen nur solange es sichtbar ist. Der Adapterstatus belegt keine Internet-Erreichbarkeit. Anzeige liest Akkustand und interne WMI-Helligkeit beim Öffnen, externe Monitorhelligkeit bleibt abhängig von Windows und Hardware. Schließen und Segmentwechsel geben Listener frei und stornieren Abfragen. |

[Core Audio Endpoint Volume](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume) · [Windows-Netzwerkänderungen](https://learn.microsoft.com/en-us/dotnet/framework/network-programming/networkinformation)

## Abnahme

Release-Build und selbstenthaltender x64-Publish mit Warnungen als Fehler waren erfolgreich. 74 von 74 automatisierten Prüfungen bestanden. Die Layoutprüfung enthält neue Fälle für getrennte Modul-/Editorgrößen und die konfigurierte Mindestbreite. Unter Windows 11 Build 26300 startete das Settings Center mit einem isolierten Vorschauprofil. Der Zweitprozess endete mit Code 0 und die erste Instanz blieb ansprechbar. Das produktive Benutzerprofil, die Lautstärke und das Hintergrundbild wurden für die Prüfung nicht geändert.

Das unsignierte Setup und die SHA-256-Datei wurden mit dem vorhandenen Inno-Compiler erzeugt. Der veröffentlichte Build stammt exakt aus Commit `57203c4b213a298d5fbb84b41686c305d20fea08`; seine SHA-256-Prüfsumme steht im Release-Anhang. Die Update-Suche öffnet nach Verfügbarkeit die offizielle Release-Seite; Download und Installation bleiben manuelle Nutzerschritte. Praktische Installation und Upgrade bleiben Teil der manuellen Abnahme.

Die Windows-Oberflächenprüfung konnte NexShell starten und das Settings Center als tatsächlich laufendes Fenster identifizieren. Der Computer-Use-Zugriff auf NexShell wurde beim Abruf des Fensterzustands abgelehnt. Praktische Eingabe, Frame- und Fokusprüfung, Fenstertitel gegen den tatsächlichen Desktop, Toggle- und Hover-Gefühl sowie neutrale Screenshots stehen deshalb aus. Die Ursachenentscheidung zum schwarzen Zusatzfenster basiert auf Codeinspektion und Entfernung der separaten Anzeigewege. Die sichtbare Reproduktion bleibt offen. [Manueller Abnahmeplan](MANUAL_ACCEPTANCE.md)

Weiter offen bleiben physische Misch-DPI-Wechsel, Monitor-Hotplug, Windows-Kontrastdesigns, Narrator und reale Bluetooth-/Notebook-Tests. Das Release ist öffentlich verfügbar; die lokale Folgeversion 0.10.2 korrigiert die stabile Update-Suche.
