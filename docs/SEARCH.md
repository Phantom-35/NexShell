# Suche in der Bildschirmmitte

**27. Dezember 2026 · seit 0.32.0.** Ben wünschte eine Suche wie auf dem Mac, „die dann in der Mitte so auftaucht“ und Apps und Dateien findet.

## Bedienung

- Öffnen mit **Alt + Leertaste** oder der Lupe in der Menüleiste. Das Kürzel lässt sich unter Allgemein, Tastenkürzel ändern.
- Oben stehen bis zu vier Apps, darunter bis zu fünf Dateien und Ordner mit ihrem Ort. Der erste Treffer ist gewählt.
- Pfeiltasten wählen, Enter öffnet, Strg + Enter zeigt eine Datei im Ordner, Esc oder ein Klick daneben schließt. Eine laufende App kommt nach vorn, statt ein zweites Mal zu starten.
- Enter vor der Antwort wartet auf sie. Die Eingabezeile bleibt an ihrem Platz, die Liste wächst nach unten.

## Entscheidungen

- **Windows-Suchindex** über den dokumentierten Anbieter `Search.CollatorDSO`. NexShell liest selbst keine Ordner. Gefunden wird, was in den Windows-Einstellungen indiziert ist. Alternative war ein eigener Index: mehr Last, mehr Speicher und eine zweite Kopie privater Dateinamen.
- **Nur Namen, keine Inhalte.** Das hält die Liste kurz und verständlich. Neu bewerten, wenn Ben nach Inhalten suchen will.
- **Privat.** Eingaben und Treffer werden weder gespeichert noch protokolliert und verlassen den PC nicht. An Windows gehen nur Buchstaben und Ziffern, so kann keine Eingabe die Abfrage verändern.
- **Ausgelassen** sind Verknüpfungen, weil sie Apps doppeln, das Windows-Startmenü, Ordner mit Punkt am Anfang sowie `node_modules`, `bin` und `obj`. In der Abnahme mit echten Dateien füllten sonst Zwischendateien aus Programmierprojekten die Liste.
- **Eigene Fläche in der Mitte** ist eine von Ben gewünschte Ausnahme von „Island First“. Sie nutzt das Fenster und Glas der Menüs.
- **Alt + Leertaste** liegt am nächsten an der Mac-Belegung. Das Fenstermenü von Windows ist weiter über einen Rechtsklick auf die Titelleiste erreichbar. Hat ein anderes Programm das Kürzel, zeigen die Einstellungen den Konflikt. Ist es in NexShell schon vergeben, bleibt es dort. Im Vollbild ist es frei, weil Spiele beide Tasten brauchen.

## Prüfung

`NexShell.Desktop.Tests.exe --desktop-search [Ordner]` prüft Platz, Tastatur, Treffer, fehlende Antwort und Schließen mit eigenen Apps und Dateien. Vom echten Index gibt es nur Anzahl und Dauer aus. Lokal auf Windows-Build 26300 bei 96 DPI: 135 bis 176 ms je Abfrage.
