# Island im Alltag

## Höhe nach Eingaben · 30. Dezember 2026 · lokal nach 0.36.13

Mit Timer und drei rasch eingegebenen Aufgaben schnitt die Island unten vier bis sechs Pixel des Hinweises und der Bestätigung ab. WPF hatte die Änderung der verschachtelten Zeilen noch nicht bis zur synchronen Höhenmessung weitergegeben. Bei geänderten Zeilen oder ein- und ausgeblendeter Eingabe werden die drei umgebenden Panels ausdrücklich zur Messung markiert. Somit bleibt die übrige Oberfläche unberührt. Keine pauschale Zusatzhöhe. Falls sich der Aufbau ändert, den Weg von `Day` bis `Details` nachziehen. `--desktop-day` in Hell und Dunkel auf Windows 11 bei 96 DPI bestanden. Die Aufnahme mit Timer zeigt beide vollständigen Texte.

**Stand 26. Dezember 2026, ab 0.27.0.** Auslöser war Bens Auftrag, die Island „wirklich im Alltag sinnvoll nutzen“ zu können. Seit 0.30.0 ist das der Tab **Heute** im neuen [Aufbau der Island](ISLAND_REWORK.md). Bis 0.26.0 war sie in der Menüleiste ein leerer Streifen, öffnete sich mit einer zweiten großen Uhr, und Wetter und Termine erschienen erst nach dem Öffnen ihrer Ansicht.

## In Ruhe

Die Island zeigt genau eine Sache. Was weiter oben steht, gewinnt:

| Rang | Inhalt | Bedingung |
| --- | --- | --- |
| 1 | Hinweis, Musik, Modus oder laufender Timer | wie bisher |
| 2 | Termin oder Erinnerung mit Uhrzeit | beginnt in den nächsten 60 Minuten |
| 3 | „3 heute“ | offene Aufgaben, die heute oder früher fällig sind |
| 4 | Wetter mit Temperatur | Ort gewählt, Daten jünger als zwei Stunden |
| 5 | Datum, in der Menüleiste ein leerer schmaler Streifen | sonst |

Pausierte Musik verlässt die Island nach drei Minuten. Geöffnet ist sie seit 0.30.0 über den Tab **Musik** erreichbar.

## Geöffnet

- Oben links steht die Temperatur, rechts daneben Zeit, Wetter und Grad der nächsten fünf Stunden. Ohne Menüleiste steht links die große Uhr mit Datum, rechts „Jetzt“ und drei Stunden. Ein Klick öffnet das Wetter.
- Darunter stehen bis zu vier Zeilen: Überfälliges, Termine und Aufgaben von heute und morgen, dann Aufgaben ohne Datum. Der Kreis hakt eine Aufgabe direkt ab.
- Die Eingabezeile versteht eine Aufgabe, eine Aufgabe mit Datum und einen Timer. Rechts steht vor dem Absenden, was daraus wird.
- Die Modi stehen als zwei schmale Knöpfe ganz unten. Was ein Modus tut, steht im Tooltip und in seiner Ansicht.
- Fehlt Wetter oder Kalender, lädt je eine Zeile zum Einrichten ein. Das Kreuz blendet sie dauerhaft aus.

| Eingabe | Ergebnis |
| --- | --- |
| `Brot kaufen` | Aufgabe |
| `10 min Pizza`, `Wäsche in 45 min` | Timer mit Namen, höchstens drei Stunden |
| `morgen 15 Uhr Zahnarzt`, `Freitag Bericht`, `Steuer 15.1.` | Aufgabe mit Datum, mit Uhrzeit auch Erinnerung |
| `Müll heute abend` | Erinnerung um 19 Uhr |

Datum und Uhrzeit zählen nur am Anfang oder Ende, damit „Karte für guten Morgen malen“ ein Titel bleibt. Läuft schon ein Timer, wird der nächste zur Erinnerung zum selben Zeitpunkt. Das Tastenkürzel **Island öffnen oder schließen** setzt den Cursor gleich in die Zeile, Esc schließt.

## Hinweise

- Timer und Erinnerungen nennen ihren Titel und spielen den Windows-Hinweiston. Der Ton folgt dem Windows-Soundschema und kommt auch hinter einem Vollbildfenster an. Ein abgelaufener Timer bleibt bis zu einer Minute sichtbar oder kurz nach dem Darüberfahren.
- Zehn Minuten vor einem Termin erscheint ein Hinweis, wenn Erinnerungen eingeschaltet sind.
- Ein fertiger Download erscheint als Hinweis und zehn Minuten als Zeile. Ein Klick zeigt die Datei im Ordner und startet sie nie.

## Kalender verbinden

Google, Outlook und iCloud geben eine geheime Adresse im iCal-Format heraus. Sie wird im Kalender der Island eingefügt. NexShell ruft sie einmal ab und speichert sie nur, wenn ein lesbarer Kalender antwortet. Danach liest sie den Kalender alle 15 Minuten. Eine lokale ICS-Datei geht weiterhin.

## Entscheidungen vom 26. Dezember 2026

| Entscheidung | Grund | Alternative | Neu bewerten, wenn |
| --- | --- | --- | --- |
| iCal-Adresse statt Kontoanmeldung | Keine Kosten, keine App-Registrierung, nur Lesezugriff | Google- und Microsoft-Schnittstellen mit Anmeldung | Termine auch geändert werden sollen |
| Adresse mit DPAPI in `calendar-address.dat`, in den Einstellungen nur ein Merker | Wer die Adresse kennt, liest den Kalender | Adresse in `settings.json` | – |
| Wetter und Kalender laden im Hintergrund, sobald eine Quelle gewählt ist | Sonst zeigt die ruhende Island alte oder keine Daten | Nur bei offener Ansicht, wie bis 0.26.0 | Abrufe stören oder der Anbieter Grenzen ändert |
| Ein Timer, der zweite wird Erinnerung | Die Island bleibt bei einer Zahl | Liste mehrerer Timer | Ben mehrere gleichzeitig braucht |
| Downloads über den Namenswechsel im Ordner Downloads | Passiv, kein Dateiinhalt, keine Browsererweiterung | Browser-Erweiterung mit Fortschritt | Browser andere Endungen verwenden |

## Prüfung

`NexShell.Desktop.Tests --desktop-day [Ordner]` bedient die echte Island: Einladung ausblenden, tippen, abhaken, Wetter und Kalender ohne geöffnete Ansicht, verschlüsselte Adresse, Downloads. Die Kernprüfungen decken Texterkennung, Rangfolge, pausierte Musik, benannte Timer und einen Kalender mit 4000 alten Terminen ab. Echte Google-, Outlook- und iCloud-Adressen sind nicht geprüft.

## Neugestaltung in 0.31.0

**26. Dezember 2026, umgesetzt.** Ben fand die Island insgesamt sehr gut, die Übersicht aber ausdrücklich nicht und wollte sie komplett neu.

| Problem bis 0.30.3 | Jetzt | Verworfen |
| --- | --- | --- |
| Wetter links, rechte Hälfte leer | Nächste Stunden füllen die Breite | Zweite Spalte mit Terminen: zu eng, Titel abgeschnitten |
| Graues Eingabefeld schwerer als die Liste | Letzte Zeile der Liste in denselben Spalten | Eingabe nur auf Klick: ein Schritt mehr |
| Zwei hohe umrandete Kästen für die Modi, meist mit „Einmal einrichten“ | Zwei Knöpfe mit 44 px Höhe | Modi in einen eigenen Tab: ein Klick mehr für eine Schnellaktion |

Neu bewerten, wenn mehr als vier Modi möglich werden oder die Stundenwerte einer anderen Wetterquelle fehlen. `--desktop-day` nimmt die Seite mit und ohne Modi, mit und ohne Menüleiste sowie hell und dunkel auf.

[Dynamic Island](DYNAMIC_NOTCH.md) · [Widgets](WIDGETS.md) · [Datenschutz](SECURITY.md)
