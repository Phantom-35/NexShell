---
aliases:
  - NexShell Phase 5
---

# Productivity · Phase 5

**Seit 0.30.0** speichern Aufgaben sofort, die Eingabezeile legt sie mit Datum an, und ein Klick auf einen Eintrag der Zwischenablage kopiert ihn. Dateien lassen sich aus der Liste ziehen, ein Klick zeigt ihren Ordner. Filter und Fortschrittsanzeige entfallen, Erledigtes liegt eingeklappt am Ende. [Aufbau der Island](ISLAND_REWORK.md)

0.10.5 zeigt die Dateiablage als Kachelbereich, öffnet Quick Notes im breiten Editor und bietet direkte Aufgabenabschlüsse in der Liste. [Interaktion und Abnahme](INTERACTION_STABILITY.md)

NexShell 0.5.0 ergänzt die Dynamic Notch um Dateiablage, einen optionalen Zwischenablageverlauf, Notizen und Aufgaben. Die erweiterte Notch zeigt Schaltflächen für aktivierte Module. Sie öffnen ein gemeinsames Tastatur- und Mausfenster am Zielbildschirm der Notch. Dieses Fenster übernimmt den Fokus beim ausdrücklichen Öffnen. Dateidrops, Hinweise und Erinnerungen übernehmen keinen Fokus. Mit Esc oder über das Fensterkreuz geht es zurück zum vorherigen Fenster. Mediensteuerung und Systemanzeigen bleiben Teil der Notch.

Seit 0.5.1 erscheinen dieselben Ansichten innerhalb der erweiterten Island. Der nächste Abschnitt dokumentiert die inhaltliche Bedienung. [Redesign](VISUAL_REDESIGN.md)

Die Vorschau 0.10.1 führt die Module in derselben Island-Symbolleiste. Die Zwischenablage öffnet mit einer kurzen Vorschau des jüngsten Eintrags. Eine ausdrücklich gewählte Zeile bleibt beim Eingang neuer Inhalte stabil. Notizen und Aufgaben erhalten Editorhöhe, sobald ein Eintrag erstellt oder ausgewählt wird. [UX-Polish-Bericht](UX_POLISH.md)

## Bedienung

| Modul | Bedienung |
| --- | --- |
| Dateiablage | Lokale Dateien oder Ordner aus Explorer oder kompatiblen Programmen auf den sichtbaren Notch-Kopf ziehen. Die Drop-Zone klappt auf. Der Kopf bestätigt die Anzahl und trägt in Ruhe bei gefüllter Ablage eine kleine Zahl. Im Fenster Eintrag auswählen, Pfad kopieren, Speicherort öffnen oder einen Eintrag per Drag-and-drop als Kopierangebot weitergeben. Bei fehlender Quelle hilft **Verfügbarkeit prüfen**. **Dateien auswählen** bietet einen tastaturbedienbaren Zugriff und bleibt bei ausgeschalteten Notch-Drops verfügbar. |
| Zwischenablage | Unter **Einstellungen → Produktivität** ausdrücklich einschalten. Einträge suchen, kopieren, favorisieren oder entfernen. Ein Klick kopiert. Tastaturnutzer können einen Eintrag auswählen und die Kopieraktion auslösen. Mehrzeiliger Text und URLs bleiben Text. Bildeinträge zeigen eine begrenzte Vorschau. Die App stellt Inhalte über die Windows-Zwischenablage zur weiteren Nutzung bereit. |
| Notizen | **Neue Notiz**, optionaler Titel, mehrzeiliger Text. Der Editor speichert Änderungen automatisch und bietet die normale WPF-Textauswahl und Rückgängig-Funktion. Die Liste zeigt Favoriten zuerst und sortiert nach letzter Bearbeitung. Einträge sind durchsuchbar und lassen sich kopieren, löschen oder als Textdatei exportieren. |
| Aufgaben | **Neue Aufgabe** öffnet die Felder für Titel, Beschreibung, Priorität, Fälligkeit und Erinnerung. **Aufgabe speichern** übernimmt Änderungen. Fälligkeitsfelder erwarten das angegebene Datumsformat und Erinnerungen eine gültige Ortszeit. Filter trennen alle, offene und erledigte Aufgaben. Die Liste zeigt Fortschritt als erledigte und gesamte Anzahl. Überfällige Erinnerungen können geschlossen, um zehn Minuten verschoben oder durch Erledigen der Aufgabe beendet werden. |

In **Einstellungen → Produktivität** lassen sich die vier Module unabhängig abschalten. Abschalten bewahrt Daten. Löschaktionen sind ausdrücklich als solche beschriftet und verlangen bei vollständiger Löschung eine Bestätigung. Neue globale Shortcuts für Dateiablage, Zwischenablage, Notizen, neue Notiz und Aufgaben sind anfangs unbelegt. Die bestehenden Medien- und Fenstertasten behalten ihre Belegung. Kürzel nutzen dieselbe Konfliktanzeige und werden beim Abschalten des Moduls freigegeben.

## Datenhaltung und Schutz

| Datei unter %LOCALAPPDATA%/NexShell/productivity/ | Inhalt und Lebensdauer |
| --- | --- |
| shelf.json | Bis zu 64 lokale Dateireferenzen bei ausdrücklich aktivierter Persistenz. Standardmäßig endet die Ablage mit der Sitzung. Die Liste enthält Pfade und berührt die Originale beim Ablegen und Entfernen nicht. |
| clipboard.dpapi | Optionaler Verlauf, geschützt durch Windows DPAPI für das aktuelle Benutzerkonto. Der Standard ist deaktivierte Erfassung und sitzungsbasierte Speicherung. Die konfigurierbare Aufbewahrung beträgt 1–168 Stunden und gilt auch für Favoriten. Der Verlauf hält höchstens 60 Einträge und 12 MiB Nutzdaten. |
| notes.json | Bis zu 100 Notizen mit maximal 12.000 Zeichen Text pro Eintrag. Der Editor bündelt Schreibvorgänge für 450 ms und schreibt die letzte Änderung beim regulären Beenden. |
| tasks.json | Bis zu 150 Aufgaben mit Fälligkeits- und Zustellzustand für Erinnerungen. Der Editor speichert über die Schaltfläche. |

Die Produktivitätsdateien verwenden ein von den Einstellungen getrenntes Schema 1. Das Einstellungsschema 5 übernimmt alte Theme- und Modulwerte. Gewöhnliche Profile enthalten keine Produktivitätspräferenzen oder Nutzungsdaten. Ein einzelner Hintergrund-Schreibpfad je Datei schreibt über eine temporäre Datei mit atomarem Austausch. Unvollständige Schreibvorgänge hinterlassen höchstens einen eigenen Staging-Namen. Eine beschädigte oder unbekannte Dateiversion wird beim Laden gemeldet und vor automatischem Überschreiben geschützt. Bewusstes Leeren kann die Datei und eigene Staging-Dateien entfernen. Die JSON-Dateien für Notizen, Aufgaben und Pfade stützen sich auf die Zugriffsrechte des Windows-Benutzerprofils. [Sicherheit](SECURITY.md)

Die Windows-Zwischenablage liefert Änderungen über einen Listener, der beim Pausieren und Abschalten entfernt wird. Angebotsformate für den Ausschluss aus Windows History oder Cloud Clipboard werden berücksichtigt. Eigene Kopieraktionen kennzeichnet NexShell für Windows und seinen Listener. Unterstützt sind Unicode-Text mit höchstens 32.768 UTF-16-Codeeinheiten und kompatible, unkomprimierte 24-/32-Bit-Bitmaps in einem begrenzten DIB-Format. Die Einstellung zur Bildgröße begrenzt eine Bitmap auf 1–4 MiB. Sensible Inhalte aus Anwendungen, die kein Ausschlusskennzeichen mitgeben, können im Verlauf erscheinen. Pausieren und Leeren stehen unabhängig von der Wahl der Persistenz zur Verfügung. Beim Ausschalten der Persistenz bleibt eine bereits vorhandene Datei bis zur ausdrücklichen Löschung oder erneuten Aktivierung erhalten. Aufbewahrung wird beim Start des aktivierten Moduls und während seiner Laufzeit angewendet. [Microsoft · Clipboard Formats](https://learn.microsoft.com/en-us/windows/win32/dataxchg/clipboard-formats) · [Microsoft · Using the Clipboard](https://learn.microsoft.com/en-us/windows/win32/dataxchg/using-the-clipboard) · [Microsoft · DPAPI](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata)

Die Dateiablage hält ausschließlich Referenzen aus dem Windows-Dateidrop. UNC-, Geräte-, Netzlaufwerks- und virtuelle Dateipfade bleiben ausgeschlossen. Reparse Points und symbolische Links werden bei der Metadaten- und Vorschauprüfung als nicht verfügbar behandelt. Verschobene und entfernte Dateien bleiben als erkennbare Einträge stehen, bis der Nutzer sie entfernt. Optionale Vorschauen dekodieren begrenzte JPEG- und PNG-Dateien erst im geöffneten Panel. Ordner und andere Typen erhalten ein Symbol. Beim Schließen entfallen Vorschaujobs und Bildcache. Fehlende Berechtigungen erscheinen als nicht verfügbare Quelle. [Microsoft · WPF Drag-and-drop](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/drag-and-drop-overview)

## Erinnerungen und Ereignisse

Die Notch-Zustandsprojektion räumt einem laufenden Dateidrag die Darstellung der Drop-Zone ein. Sie stellt danach die aktuelle Mediensitzung oder Uhr und gültige Hinweise wieder her. Niedrige und kritische Akkuwerte sowie Lautstärke haben bei vorübergehenden Hinweisen Vorrang vor Erinnerungen und Ablagebestätigungen. Das getrennte Produktivitätsfenster bleibt bei Medienwechsel, Lautstärke und Erinnerungen bedienbar. Eine Erinnerung zeigt eine Anzahl, sodass Titel von Aufgaben auf der Notch privat bleiben.

Erinnerungszeitpunkte werden mit Zeitzonenoffset gespeichert. Bei einer doppelt vorkommenden Ortszeit gilt das frühere der beiden Vorkommen. Eine übersprungene Ortszeit muss korrigiert werden. Wiederaufnahme und Änderungen der Systemzeit planen die nächste fällige Prüfung neu. Gleichzeitige Erinnerungen werden zusammengefasst. Beim aktiven Vollbildschutz oder Drag wartet das System mit der Zustellung. Nach Start werden noch nicht gemeldete fällige Aufgaben gesammelt. Bereits verbuchte Zeitpunkte werden nach einem Neustart nicht erneut angezeigt. Die Aufgabenliste enthält weiterhin fällige Einträge, auch wenn ein Hinweis auf dem Desktop abgelaufen ist. Bei geschlossenem NexShell gibt es keine Benachrichtigung zum Termin. Die Implementierung verwendet keine Wiederholungsaufgaben und keinen Hintergrunddienst.

## Entscheidungen vom 1. Dezember 2026

| Status | Entscheidung | Gründe und Neubewertung |
| --- | --- | --- |
| Umgesetzt | Ein aktivierbares Produktivitätsfenster neben der passiven Notch | Mehrzeilige Eingabe, Listen und Dateidialoge brauchen Platz und regulären Fokus. Ein Editor im passiven Overlay würde die bestehende Medien- und Fokusarchitektur verändern. Bei späterem Bedarf können einzelne reine Leseansichten direkt in die Notch wandern. |
| Umgesetzt | Referenzbasierte Shelf | Keine Kopie vor dem Drop, begrenzte Metadatenkosten und einfache Datenlöschung der Ablage. Virtuelle OLE-Dateiübertragungen würden ein eigenes, abgesichertes Kopier- und Bereinigungsmodell erfordern. |
| Umgesetzt | Ereignisbasierter Clipboard-Listener und DPAPI | Die Erfassung ist Opt-in, die Eingangsformate sind begrenzt und der gespeicherte Verlauf ist an das Windows-Konto gebunden. Eine verlässliche Ausschlussliste nach Quellprogramm braucht einen separat geprüften Herkunftsnachweis. |
| Umgesetzt | Versionierte atomare Moduldateien | Unabhängige Grenzen und Lebensdauer, keine Datenbank-Abhängigkeit, beliebige Reihenfolge beim Aktivieren. Eine Datenbank neu bewerten, wenn Volltextindex, große Datenmengen oder gemeinsame Transaktionen nötig werden. |
| Umgesetzt | Erinnerungen über den vorhandenen Notch-Zustand | Zeitabhängige Einmalereignisse laufen bei sichtbarer Notch und werden vor Zustellung verbucht. Ein Programmende zwischen Verbuchung und Anzeige kann den temporären Hinweis kosten. Die fällige Aufgabe bleibt sichtbar. Eine Windows-Benachrichtigungsintegration erfordert eine getrennte Abnahme. |

[Architektur](ARCHITECTURE.md) · [Designsystem](DESIGN_SYSTEM.md) · [Tests und Messungen](TESTING.md)

## Phone Connect ab 0.7.0

Bestätigte Uploads werden im lokalen Empfangsordner mit Windows-Zonenmarkierung gespeichert und als Referenz ins aktive File Shelf übernommen. Beim Senden wird eine ausdrücklich gewählte Shelf-Datei für genau eine Sitzung angeboten. Transfers, Auswahl und Entscheidungen bleiben in der Dynamic Island. [Phone Connect](PHONE_CONNECT.md)

## Laden vor dem Schreiben (26. Dezember 2026, 0.30.2)

Aufgaben und Notizen gelten erst als bereit, wenn ihre Datei gelesen ist. Vorher nimmt `ProductivityWorkspace` nichts an. Aufgaben lädt es, sobald das Modul an ist, auch ohne Erinnerungen, weil „Heute“ sie zeigt. Grund: Mit ausgeschalteten Erinnerungen schrieb die erste neue Aufgabe eine leere Liste über die alte. `AddTask` nennt bei einer Ablehnung den Grund, und die Eingabezeile behält den Text. Prüfung: `--desktop-day`.
