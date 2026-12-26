---
aliases:
  - Integrated Widgets
  - Phase 6
---

# Integrated Widgets · Phase 6

**Seit 0.30.0** gibt es keine eigene Widget-Übersicht mehr. Wetter gehört zu **Heute**, Kalender zu **Planen**, Timer und Weltuhr zu **Uhr**. [Aufbau der Island](ISLAND_REWORK.md)

**Seit 0.27.0** laden Wetter und Kalender mit gewählter Quelle im Hintergrund, der Kalender nimmt auch eine iCal-Adresse, und der Timer kann einen Namen tragen. Wo Angaben unten älter sind, gilt [Island im Alltag](ISLAND_DAY.md).

Seit 0.13.0 integriert die Standardansicht vorhandene Wetter- und Kalenderdaten. Das Arbeitsprofil kann einen optionalen Timer starten und eine offene Aufgabe hervorheben. Der bestehende eigenständige Timer und seine Persistenz bleiben zugänglich. [Adaptive Island](PRODUCT_ACCEPTANCE_0.13.0.md)

0.10.6 erweitert die Fokusphase um weniger NexShell-Hinweise und optionales vorübergehendes Ausblenden des Docks. Pausen und Ende stellen die temporäre Dock-Sichtbarkeit wieder her. [Bedienung und Fokus](UX_REFINEMENT_0.10.6.md)

Seit 0.10.5 kann die Schnellaktion den Fokus-Timer starten, pausieren oder fortsetzen. Die Weltuhr misst ihren Inhalt bis zur Obergrenze und stellt Zeiten in einer eigenen Spalte dar. [Interaktion](INTERACTION_STABILITY.md)

**Stand 2026-12-02.** Version 0.6.0 ist für lokale Nutzerabnahme vorbereitet und verwendet das vollständige [Redesign 0.5.1](VISUAL_REDESIGN.md). Die vier Widget-Ansichten teilen die Dynamic Island, ihre Navigation und das neutrale Glasmaterial.

Die Vorschau 0.10.1 gibt Wetter, Kalender, Weltuhr und Fokus-Timer direkte Ziele in der Island-Symbolleiste. Die Widget-Übersicht bleibt als Zusammenfassung erreichbar. [UX-Polish-Bericht](UX_POLISH.md)

## Bedienung

| Widget | In der Übersicht | In derselben Island |
| --- | --- | --- |
| Wetter | Temperatur, Zustand und Hinweis auf alte Daten | Standortsuche, aktuelle Daten mit gefühlter Temperatur und Wind, sechs Stunden und fünf Tage mit Höchst- und Tiefsttemperatur, Niederschlag und Abrufzeit |
| Kalender | Nächster laufender oder bevorstehender Termin | Laufende und anstehende Ereignisse für heute und die folgenden 13 Tage, Dauer, Ort, ganztägige Termine und offene lokale Aufgaben mit Fälligkeitsdatum |
| Weltuhr | Bis zu zwei der gewählten Uhrzeiten | Bis zu acht Zonen, lokale Zeitdifferenz, abweichender Tag, Suche, Entfernen und Umsortieren. Windows liefert Zonen und unterschiedliche Sommerzeitregeln. |
| Fokus-Timer | Restzeit einer aktiven Phase bzw. Standarddauer | Start, Pause, Fortsetzen, Beenden und Neustart. Fokus, kurze oder lange Pause. Default 25/5/15 Minuten, einstellbar. Optional automatische Folge und lange Pause nach vier Fokusphasen. |

**Widgets** öffnet die Übersicht aus der erweiterten Island. Die Details bieten den Rückweg zur Übersicht und zu Medien. Esc folgt der Widget-Hierarchie. Das Settings Center bündelt aktivierte Widgets, Quellen, Reihenfolge und Dauer unter **Produktivität → Widgets**. Format und seltene Optionen sind ausklappbar. Vier Aktionen lassen sich unter **Tastenkürzel** belegen. Standardmäßig ist für Widgets kein globaler Akkord belegt.

## Quellen und Datenschutz

**Wetter.** Der direkte HTTPS-Zugriff beginnt erst nach Opt-in. Geocoding sendet die eingegebene Stadt und die UI-Sprache, eine Vorhersage die gewählten Koordinaten mit vier Nachkommastellen. Die Verbindungs-IP ist beim Anbieter sichtbar. Laut dessen Datenschutzhinweisen können Serverlogs Koordinaten enthalten und werden nach 90 Tagen gelöscht. Die API bezieht Daten aus mehreren regionalen Wettermodellen. Die internationale Modellqualität wurde in dieser Phase nicht verglichen. Die Anzeige verlinkt Open-Meteo, GeoNames und die CC-BY-Lizenz direkt bei den Wetterdaten und kennzeichnet gerundete Werte. Datennutzung erfolgt unter CC BY 4.0 mit Attribution. Für den kostenlosen öffentlichen Dienst gelten laut Anbieter weniger als 10.000 Abrufe am Tag, 5.000 pro Stunde und 600 pro Minute sowie nichtkommerzielle Nutzung. Ein kommerzieller Distributionspfad benötigt einen passenden Zugang und eine separat geprüfte Schlüssel- und Kostenlösung. [Open-Meteo-Bedingungen](https://open-meteo.com/en/terms) · [Open-Meteo-Lizenz und Quellen](https://open-meteo.com/en/licence) · [Open-Meteo Forecast](https://open-meteo.com/en/docs) · [Geocoding und GeoNames](https://open-meteo.com/en/docs/geocoding-api) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)

**Kalender.** Eine ausgewählte lokale UTF-8-Datei mit `.ics` ist die Quelle. Die Originaldatei bleibt am Ort. Eine offene Ansicht prüft die Quelle bei Bedarf und rund alle zwei Minuten. Die ICS-Verarbeitung übernimmt `Ical.Net` 5.2.4 mit TZID, UTC, gleitender lokaler Zeit, Ganztag, Wiederholungen und Ausnahmen. Termine werden anhand ihrer UID, Zeit und Anzeigedaten dedupliziert. Grenzen sind 4 MiB, 2000 Rohereignisse nach dem Aussortieren alter Einzeltermine (bis 0.26.0: 1 MiB und 500), 250 ausgewählte Vorkommen und höchstens 100 sichtbare Agenda-Einträge. Sehr dichte Sekundenregeln und ungewöhnlich große endliche Wiederholungen werden abgelehnt. Der Auswertungsbeginn liegt bis zu sieben Tage zurück, um laufende Termine aufzunehmen. Jahrelang laufende Termine und proprietäre ICS-Varianten brauchen weitere Tests. NexShell liest nur und hat keinen Kontozugriff. Statt der Datei geht seit 0.27.0 eine iCal-Adresse, die alle 15 Minuten gelesen wird und bei fehlender Verbindung den letzten Stand behält. [RFC 5545](https://www.rfc-editor.org/rfc/rfc5545) · [Ical.Net](https://www.nuget.org/packages/Ical.Net/5.2.4)

**Lokal.** Schema 7 ergänzt `settings.json` um Auswahl, Reihenfolge, Dauer und Aktivierungsstatus. Der gespeicherte ICS-Pfad verweist auf das Original. Die Agenda bleibt im Arbeitsspeicher. `focus.json` enthält Timerphase und Restzeit im Schema 1. `weather-cache.json` enthält höchstens einen Ort mit Vorhersage im Schema 1. Beide verwenden den vorhandenen atomaren Dateispeicher im lokalen Profil. Profile für Farben und Design exportieren diese Daten nicht. Gewöhnliche Logs enthalten keine Termine oder Suchanfragen. Mit **Quelle entfernen** löscht die App nur den Verweis. **Standort entfernen** räumt die Auswahl und den Cache auf. Der Cache kann auch separat im Settings Center gelöscht werden. Die normale Einstellungssicherung kann die unmittelbar vorherige Auswahl enthalten. Das Beenden des Timers verwirft den Countdown. [Datenschutz](SECURITY.md)

## Prioritäten und Lebenszyklus

- Wetterabrufe laufen nur mit gewähltem Ort, seit 0.27.0 auch ohne geöffnete Ansicht. Gültiger Cache verhindert für 30 Minuten einen erneuten Abruf, trägt ab 45 Minuten das Label **Veraltet** und wird nach 48 Stunden verworfen. Fehler erhöhen die Wartezeit auf 10, 20, 40 und höchstens 80 Minuten. Schließen oder Abschalten bricht betroffene Arbeit ab. Der HTTP-Client setzt acht Sekunden Frist, akzeptiert bis zu 192 KiB pro Antwort und leitet Anfragen nicht um.
- Weltuhren und Agenda teilen eine UI-Aktualisierung. Die Weltzeit wird bei Minutenwechsel und Systemzeitänderung neu berechnet. Ein laufender Timer braucht einen gemeinsamen Dispatcher-Impuls. Statische Widgets öffnen die Island durch Aktualisierung nicht selbst. Ohne sichtbare Widget-Ansicht, laufende Phase und gewählte Quelle ist der Widget-Timer aus, mit gewählter Quelle prüft er alle 30 Sekunden.
- Die monotone Windows-Zeit steuert den Timer bei laufender App. `GetTickCount64` zählt unter Windows Standby und Ruhezustand mit. Die Phase schließt beim ersten verfügbaren Tick nach Wiederaufnahme ab. Die persistierte UTC-Deadline setzt den Timer nach Prozessneustart fort und begrenzt die verbleibende Zeit bei einer zurückgestellten Systemuhr auf den gespeicherten Wert. Wenn NexShell beim Ablauf beendet ist, kann es erst beim nächsten Start reagieren. Der automatische Wechsel berücksichtigt höchstens die gerade beendete Phase. Ein nachfolgender Abschnitt startet in diesem Fall erst bei Wiederaufnahme oder Start. Deaktivieren pausiert und behält die Restzeit. [Windows-Zeit](https://learn.microsoft.com/en-us/windows/win32/sysinfo/windows-time) · [.NET 10/11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/environment-tickcount-windows-behavior)
- Aktive Bedienelemente bleiben im gemeinsamen Host. Timerabschluss erscheint rund acht Sekunden in der Statuszeile, unterhalb fälliger Aufgaben und kritischer Hinweise. Gewöhnliche Lautstärkehinweise verdrängen in erweiterten Ansichten keine Module. Während eines Datei-Drops sind Hinweise verborgen und können vor dem Ende der Interaktion ablaufen. Vollbild unterdrückt visuelle Hinweise, die Phase läuft im Prozess weiter. Die App verändert Fokus-Assist nicht und verwendet keinen Windows-Toast. Seit 0.27.0 spielt sie am Timer-Ende den Windows-Hinweiston.

## Technische Entscheidungen vom 2. Dezember 2026

| Status | Entscheidung | Gründe, Alternativen und Neubewertung |
| --- | --- | --- |
| Lokal umgesetzt | Island First und Dock Second | Ansichten teilen Anker, Material, Fokusregeln, Navigation und Windows-Lebenszyklus. Sichtbare Modulfenster wären eine zweite Oberfläche. Notwendige native Dialoge und das Settings Center bleiben die erlaubten Ausnahmen. [Produktspezifikation](PRODUCT_SPEC.md) |
| Lokal umgesetzt | Direkter öffentlicher Open-Meteo-Betrieb | Die kostenlose nichtkommerzielle Variante benötigt keinen Schlüssel, dokumentiert Forecast- und Ortsdaten und benötigt keinen Proxy. Andere Free-Tier-Angebote mit Schlüsseln erhöhen den Schlüssel- und Verteilungsaufwand. Tarif, Attribution und internationale Datenqualität vor breiter oder kommerzieller Freigabe prüfen. [Recherche](TECHNICAL_RESEARCH.md) |
| Lokal umgesetzt | Lokale ICS-Datei mit Ical.Net | Eine vorhandene Parserbibliothek deckt Ausnahmen und Zeitzonen ab. Die ungepackte WPF-App erfordert so keine Kalender-Capability und keine Kontoanmeldung. OAuth oder Abonnements bei separatem Auftrag und Schutzkonzept neu bewerten. |
| Lokal umgesetzt | Systemzeitregeln, monotone Deadline und atomisches JSON | Zeitzonen bleiben ohne Netz nutzbar. Eine UTC-Deadline ermöglicht Neustarts. Das bestehende Speicherverfahren reicht für kleine Dateien. Datenbank, globale Systemintegration und Hintergrundalarm wären für diesen Umfang zusätzliche Komponenten. Die explizite Win32-Zeitbasis hält das Verhalten über Runtime-Wechsel hinweg stabil. |

[Windows-Desktop- und Modelltests](TESTING.md#phase-6--integrated-widgets) · [Architektur](ARCHITECTURE.md) · [Obsidian-Start](START.md)
