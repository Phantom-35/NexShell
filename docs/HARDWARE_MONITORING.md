# Hardware-Monitoring

Stand 2026-12-02. Phase 8 nutzt passive, lokale Messquellen. Werte werden als unbekannt behandelt, wenn Treiber, Berechtigungen oder Stichproben fehlen. Die gemessenen Einheiten haben in der Island feste Bedeutungen.

| Messwert | Quelle und Bedeutung |
| --- | --- |
| CPU gesamt | Differenz von GetSystemTimes. Kernelzeit enthält Idle. Auslastung ist 1 minus Idle-Differenz geteilt durch Kernel- plus User-Differenz. Der erste Wert braucht eine zweite Abfrage. |
| Logische CPUs und aktiver Prozess | PDH Processor pro logischer Einheit. Prozesszeit als Anteil über alle logischen CPUs und Prozess-Working-Set über die normale Windows-Prozessabfrage. Keine Angabe bei Zugriffs- oder Fokuswechsel, bis neue Deltas vorliegen. |
| CPU-Modell und weitere Sensoren | Modell aus der Windows-Hardwarebeschreibung. CPU-Takt, Temperatur und CPU-Leistungsaufnahme sind in dieser Phase nicht verfügbar. Solche Werte erfordern eine verlässliche hardwarespezifische Quelle und werden nicht aus ACPI-Zonen, Basistakt oder Last abgeleitet. |
| RAM | GlobalMemoryStatusEx für physische Gesamtkapazität und verfügbare Bytes. Verwendet = gesamt minus verfügbar. Prozess-Working-Set ist davon getrennt. |
| GPU | DXGI enumeriert reale Adapter mit LUID. PDH summiert Lastanteile je Engine; das Maximum ist die Auslastung des am stärksten belegten Engines, mit getrenntem 3D-Maximum. Es ist kein Mittel aller Engines und keine Herstellermetrik. |
| VRAM | DXGI liefert dedizierte physische Kapazität und maximalen gemeinsam nutzbaren Systemspeicher. PDH GPU Adapter Memory liefert dedizierte bzw. gemeinsam genutzte Belegung des Adapters. Prozent = dedizierte Belegung / dedizierte Kapazität. Keine Prozentangabe für Adapter ohne diese Kapazität. Reservierung und dynamisches WDDM-Budget werden nicht berechnet. DXGI QueryVideoMemoryInfo wäre pro aufrufendem Prozess und kann keine systemweite Belegung ersetzen. |
| NVIDIA-Temperatur, Takt, Leistung, Lüfter | Vertrauenswürdige System32-Installation von nvidia-smi im reinen Abfragemodus. Nur eindeutig dem DXGI-Modell zuordenbare Reihen. Abfrage etwa alle fünf Sekunden. N/A bleibt unbekannt. Lüfterwert ist Prozent, keine Drehzahl. AMD- und Intel-Grafik nutzen den gemeinsamen DXGI-/PDH-Pfad. Hersteller-Zusatzsensoren sind dort in dieser Version nicht verfügbar. |

### Frames

PresentMon 2.6.0 beobachtet den explizit durch die aktuelle Ansicht, die aktive Gaming-Regel oder eine Messsitzung gewählten Vordergrundprozess von außen. NexShell übergibt die PID, verwendet einen eindeutigen eigenen Sitzungsnamen und schaltet Eingabe-, GPU-Dauer- und Display-Tracking ab. Der Adapter verarbeitet **MsBetweenPresents** mit Zeit und Swapchain. Die Anzeige beschreibt Anwendungs-Presents. Sie unterscheidet weder sichtbar dargestellte von verworfenen Frames noch native von durch Frame Generation erzeugten Bildern. Bildschirm-Hz fließen nie in die FPS-Anzeige ein.

- Die aktuelle Reihe verwendet maximal zwei Sekunden gültiger Abstände einer aktiven Swapchain. Auswahl nach verfügbaren aktuellen Samples und Bindung an dieselbe Kette während der Messsitzung. Nach zwei Sekunden ohne Events bleibt das Live-Ergebnis leer. Ungültige, nicht endliche sowie Abstände über 1000 ms werden verworfen. Ein Quellen- oder Prozesswechsel leert das entsprechende Live-Fenster.
- FPS = 1000 geteilt durch den arithmetischen Mittelwert der gültigen Abstände in ms. Frametime ist der zuletzt gemessene Abstand. Ab zehn gültigen Intervallen erscheint FPS. 1% Low erscheint ab 100 Intervallen und entspricht 1000 geteilt durch die mittlere Dauer der langsamsten aufgerundeten 1 %.
- Die Sitzung berechnet den FPS-Mittelwert aus Summe und Anzahl. Zeitklassen von 0,25 ms halten die 1%-Low-Berechnung begrenzt; sie verwendet die obere Grenze der Klasse und kann deshalb geringfügig konservativer liegen. Die Sitzung hält keine Rohdatei und endet bei Prozesswechsel, Abschalten oder Standby.
- Windows kann ETW auf vorhandene geeignete Rechte oder die Gruppe Performance Log Users begrenzen. NexShell startet ohne Anforderung administrativer Rechte, merkt den verweigerten Zugriff bis zur Änderung der Quelle oder einem Neustart und wechselt auf die vorhandenen Hardwarewerte. Die Praxisabnahme der Live-FPS bleibt getrennt von vorbereiteten Testdaten.

### RTSS ab 0.9.0

Die bei RTSS mitgelieferte SDK-Dokumentation `SDK/Include/RTSSSharedMemory.h` beschreibt `RTSSSharedMemoryV2`. NexShell öffnet ausschließlich eine bestehende Zuordnung mit Leserecht. Signatur, v2-Hauptversion, Eintragsgrenzen, aktueller PID und Messalter von höchstens vier Sekunden müssen passen. FPS ergeben sich aus gemeldeten Frames und Zeitfenster. Der letzte Frame wird separat aus Mikrosekunden angezeigt, falls RTSS ihn liefert. Das Mapping enthält in dieser Integration keine lückenlose Einzelbildfolge für Frametime-Graph oder 1 % Low. Wechsel der Quelle setzen den FPS-Verlauf zurück. Messsitzungen behalten PresentMon-Frame-Statistik als getrennte Quelle.

NexShell verteilt keine RTSS-Binärdateien, Quelltexte, Header oder MSI-Komponenten. MSI beschreibt Afterburner als kostenlos nutzbar. Eine Weiterverteilungsfreigabe wurde daraus nicht abgeleitet. Die mitgelieferten SDK-Datenlayout-Fakten dienen zur Interoperabilität mit der vorhandenen Installation. RTSS kann für eigene Spielmessungen eine zusätzliche, vom Hersteller bereitgestellte Einbindung verwenden. NexShell startet RTSS nicht, ändert keine Profile und lädt keine Hooks in Spiele. Frame Generation und tatsächlich sichtbare Frames sind so nicht belastbar trennbar. Eine RTSS-Installation in Version 7.3.5.28314 war auf dem Testsystem vorhanden, ohne laufende RTSS-Sitzung. Das Live-Ergebnis bleibt offen. [Herstellerseite MSI Afterburner](https://www.msi.com/Landing/afterburner/graphics-cards)

### Laufzeit und Entscheidung

GameTarget verwendet die bestehenden Dock-Fensterereignisse. Bei aktivierter Automatik oder Zweitmonitor-Option gleicht die App einmal pro Sekunde ausschließlich das Vordergrundfenster ab, um ausbleibende Fensterereignisse auszugleichen. Dieser Abgleich enumeriert weder Fenster noch Prozesse und stoppt mit dem Gaming-Modus. PDH läuft mit einer gemeinsamen Abfrage im Hintergrund und nur bei sichtbarer Ansicht, aktiver Gaming-Island oder laufender Messung. Die UI aktualisiert Zahlen und begrenzte Ringpuffer unabhängig von den einzelnen Frame-Ereignissen. Frame-Helfer, PDH-Handles und Hintergrundarbeit enden bei Ausblenden ohne anderen Bedarf, Modulstopp oder Beenden. Es werden keine Sensorverläufe, Prozesslisten oder Frame-Daten in Logs, Profilen oder im Netz gespeichert.

Entscheidung 2026-12-02. DXGI, PDH, Windows-Systemzeiten und bestehende optionale NVIDIA-Software decken die beobachtete Hardware ohne neue Treiber ab. WMI-Durchläufe je Sample, LibreHardwareMonitor mit möglichen privilegierten Quellen und eine eigene ETW-Swapchain-Rekonstruktion wurden wegen Aufwand, Sensorsemantik beziehungsweise Abnahmerisiko zurückgestellt. PresentMon verwendet eine freigegebene MIT-Konsolenfassung außerhalb der App. Neue Sensoren werden nur nach dokumentiertem Nutzungsweg, Genauigkeitsprüfung und Ressourcennachweis ergänzt. Keine Aussage über universelle Anti-Cheat-Kompatibilität. [Windows-Leistungszähler](https://learn.microsoft.com/en-us/windows/win32/perfctrs/about-performance-counters) · [DXGI-Budget](https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_4/nf-dxgi1_4-idxgiadapter3-queryvideomemoryinfo) · [NVIDIA SMI](https://docs.nvidia.com/deploy/nvidia-smi/) · [PresentMon-Konsole](https://github.com/GameTechDev/PresentMon/blob/v2.6.0/README-ConsoleApplication.md) · [PresentMon-Lizenz](https://github.com/GameTechDev/PresentMon/blob/v2.6.0/LICENSE.txt)

## Anzeige in der ruhenden Island

**26. Dezember 2026 · 0.31.1.** Ben sah auf dem Laptop „FPS —“ abgeschnitten und „VRAM 78 %“ umgebrochen. Die Breite war fest, die Texte nicht.

- Jeder Wert ist eine eigene Zelle aus Name und Zahl ohne Umbruch. Die Island ist so breit wie die sichtbaren Zellen. Reicht der Platz nicht, entfällt die rechte Zelle.
- Unbekannte Werte entfallen. Ist noch nichts bekannt, steht dort der Name des Modus.
- Mit Menüleiste fehlt die Uhr, weil sie schon rechts steht. Deckt ein Vollbildspiel die Leiste ab, erscheint sie in der Island.
- Alternative: kleinere Schrift bei fester Breite. Das bricht beim nächsten langen Wert wieder.

Geprüft mit `--desktop-menubar`: laufende Messwerte, hell und dunkel, mit und ohne verdeckte Leiste.
