# Dynamic Notch · Entwicklungsbericht Phase 3

**Seit 0.30.0** hat die geöffnete Island feste Tabs, eine Breite und flache Listen. Ältere Angaben zu Schnellaktionen, Modulverzeichnis und Symbolleiste gelten nicht mehr. [Aufbau der Island](ISLAND_REWORK.md)

**Überarbeitung vom 25. Dezember 2026, unveröffentlicht.** Die Island hat ein eigenes Materialrezept ([IslandMaterial](../src/NexShell.Desktop/IslandMaterial.cs)), Dock und andere Flächen behalten das gemeinsame Glas. Kompakt zeigt sie Cover und Balken, einen Ring für den Fokus-Timer oder das Symbol des laufenden Modus. Die Balken laufen nur bei bestätigter Wiedergabe. Sie sind eine ruhige Welle und messen keinen Ton.

Uhr und Cover wandern beim Öffnen (400 ms) und Schließen (280 ms) zwischen beiden Formen mit ([IslandMotion](../src/NexShell.Desktop/IslandMotion.cs)). Das Live-Glas liegt in einem eigenen nativen Fenster und folgt einer bewegten Form einige Bilder später. Deshalb schließt sich der Glaskörper für die Dauer der Bewegung und wird danach in 220 ms wieder klar. Beobachtet auf Windows-Build 26300 bei 60 Hz. Neu bewerten, wenn Form und Glas in einem gemeinsamen Compositor-Baum liegen. Andere Bildraten sind offen.

Seit 25. Dezember 2026 zeigt die Startansicht Datum, große Uhr, Modus-Kacheln und den nächsten Eintrag. Kompakt stehen dort Uhr und Datum oder das Symbol des laufenden Modus. [Modi](MODES.md)

0.15.0 erhält eine vorhandene pausierte Mediensitzung in der kompakten und erweiterten Standardansicht. Die Uhr und der reale Titel teilen die kompakte Ansicht. Ein laufender Arbeitsmodus behält seinen Vorrang und Medien bleiben über die Navigation erreichbar. [Abnahme](PRODUCT_ACCEPTANCE_0.15.0.md#medien)

0.14.0 zeigt eine tabellarische Uhr links in der kompakten Ansicht. Die Navigation hält die Island auch bei einem außerhalb der verkleinerten Form ruhenden Zeiger offen. Der Schutz behandelt Layout, Fokus und Zeigerposition separat. [Abnahme](PRODUCT_ACCEPTANCE_0.14.0.md)

Seit 0.13.0 folgt die erweiterte Island der aktuellen Aktivität. Standard, Fokus, Gaming und der Player teilen sich eine Hülle. Schnellaktionen und das Modulverzeichnis haben getrennte Rollen. Bewusste Rücknavigation hält die Island über den Größenübergang offen. [Aktuelle Bedienung und Abnahme](PRODUCT_ACCEPTANCE_0.13.0.md)

0.10.8 verwendet wahlweise Glas oder deckendes Schwarz unabhängig vom Dock. Cover und Mediensteuerung gehören in beiden Fällen zur erweiterten Island. Die Medienquellen stehen in flachen Einträgen innerhalb derselben Ansicht. [Material](LIQUID_GLASS_RENDERER.md)

0.10.7 zeichnet das von GSMTC gelieferte Medienbild im Thumbnail und als weich auslaufenden Hintergrund. Das alte Cover wird beim Wechsel kurz überblendet. Fortschritt und Restzeit bleiben an die tatsächliche Timeline gebunden. Zeiger-Seek hält den aktuellen Titel fest und löst den Sprung bei Freigabe aus. [Oberflächen-Audit](VISUAL_QUALITY_AUDIT.md)

0.10.5 trennt Schnellaktionen, laufende Aktivitäten und Detailmodule. Im Hover-Zustand sind die konfigurierten Umschalter direkt erreichbar. Die Modulübersicht übernimmt die übrigen Ziele. [Interaktion](INTERACTION_STABILITY.md)

Phase 5 ergänzt die erweiterte Notch um Produktivitätsaktionen und den Notch-Zustand um die Datei-Drop-Zone und Aufgabenerinnerungen. [Productivity](PRODUCTIVITY.md)

**Stand 2026-12-01 · Windows 11 x64**

0.5.1 stellt Medienquellen und Produktivitätsmodule in derselben Island dar. Hover beginnt beide Richtungswechsel sofort. [Redesign](VISUAL_REDESIGN.md)

## Bedienung

Seit 0.27.0 zeigt die Island in Ruhe Termin, Aufgaben oder Wetter und geöffnet den Tag mit Eingabezeile. Pausierte Medien verlassen die Ruheansicht nach drei Minuten. [Island im Alltag](ISLAND_DAY.md)

Ein Klick öffnet die Notch. Falls Windows eine Mediensitzung meldet, zeigt die kompakte Ansicht deren Wiedergabestatus und je nach Einstellung Titel und Cover. Die erweiterte Ansicht bietet Titel, Interpret, Album, Quelle, Dauer, Fortschritt, die von der Quelle freigegebenen Befehle und bei mehreren Sitzungen die Auswahl **Quellen**. Ohne Mediensitzung zeigt die Notch Uhr und Datum. In den Einstellungen unter **Dynamic Notch** sind alternative tastaturbedienbare Medienbefehle verfügbar.

Die erweiterte Ansicht enthält die Systemlautstärke des Standard-Ausgabegeräts, sobald dieses verfügbar ist. Änderungen unter Windows erzeugen in der kompakten Notch einen zeitlich begrenzten Hinweis. Unter **Dynamic Island** gibt es seit 0.28.0 je einen Schalter für Medien, für Lautstärke, Helligkeit, Akku und Bluetooth gemeinsam und für Downloads, dazu Öffnen beim Überfahren und Ausblenden bei Vollbild. Die Bildschirme wählt **Bildschirme**.

**Hinweise, seit 0.28.1.** Ein Hinweis ist so breit wie sein Inhalt, höchstens so breit wie die geöffnete Island. Titel, Pegel und Wert haben eigene Spalten, lange Texte enden mit Punkten. Der Kopf steht sofort in seiner Endbreite, nur die Form wächst darum. Grund: „Systemlautstärke“ lag über dem Pegel, weil beide dieselbe Spalte und die Island eine feste Breite hatte. Beim Schrumpfen folgt das Glas früher als beim Wachsen, sonst steht es als zweiter Rand daneben. `--desktop-layout [Ordner]` prüft 808 Zustände in Deutsch und Englisch, mit und ohne Menüleiste, in Ruhe und in Bewegung, auf überlappende und abgeschnittene Texte. Dieselbe Prüfung läuft in allen Aufnahmen mit.

Seit 0.10.1 führt die Symbolleiste innerhalb der erweiterten Island direkt zu Dateiablage, Zwischenablage, Notizen, Aufgaben, Widget-Details und Medien. Die Drop-Zone hat Vorrang. Aktive Phone-Connect-Kopplung hält die Navigation gesperrt. [UX-Polish-Bericht](UX_POLISH.md)

## Zustände und Prioritäten

`NotchState` ist vom Betriebssystem und von WPF unabhängig. Der Zustand hält die verfügbaren Mediensitzungen, eine optionale manuelle Auswahl, den geöffneten Zustand und die Vollbildsichtbarkeit. Die Quellenauswahl ist gültige manuelle Wahl, dann Windows-Standardsitzung, dann erste spielende Sitzung, dann erste verfügbare Sitzung. Eine beendete manuell gewählte Sitzung gibt die automatische Auswahl wieder frei.

| Priorität | Ereignis | Darstellung |
| --- | --- | --- |
| 1 | Kritischer Akku bis 10 % während Entladung | Temporärer Hinweis. Die Bedienelemente der erweiterten Notch bleiben verfügbar. |
| 2 | Niedriger Akku bis 20 % während Entladung | Temporärer Hinweis in der kompakten Notch. |
| 3 | Lautstärke oder Mute am aktuellen Ausgang | Temporärer Hinweis mit dem von Windows gelieferten Wert. |
| 4 | Wechsel zwischen Akku- und Netzbetrieb | Temporärer Hinweis in der kompakten Notch. |
| 5 | Bluetooth-Verbindung oder Trennung | Temporärer Hinweis bei eingeschalteter Bluetooth-Integration. |
| Basis | Aktuelle Medien bzw. Uhrzeit | Die erweiterte Ansicht zeigt den neuesten Zustand. |

Hinweise derselben Art ersetzen sich, und ältere Werte können einen bereits neueren Hinweis nicht verdrängen. Ablaufzeiten basieren auf einer monotonen Uhr. Beim Ablauf wird aus den dann gültigen Hinweisen und Mediensitzungen neu entschieden. Die erweiterte Bedienung unterdrückt gewöhnliche Hinweise. Vollbild auf dem Zielbildschirm pausiert die Darstellung und verwirft sichtbare Hinweise. Beim Verlassen erscheinen der aktuelle Inhalt und die Einstellungen für die kompakte Notch.

## Technische Entscheidungen vom 1. Dezember 2026

| Baustein | Umsetzung und Grund |
| --- | --- |
| Windows-Mediensitzungen | GSMTC liefert Sitzungen sowie Ereignisse für Standardquelle, Metadaten, Wiedergabe und Timeline. Der Adapter bestätigt Fähigkeiten erneut vor einem Befehl und begrenzt Seeking auf das von der Sitzung gemeldete Intervall. Browser und native Player verwenden denselben Adapter. |
| Cover | Maximal acht Einträge zu je 2 MiB im Arbeitsspeicher, Dekodierung außerhalb des UI-Threads mit höchstens 160 Pixel Kantenlänge. Neue Metadaten stornieren ausstehende Requests. Bei fehlendem oder ungültigem Bild erscheint ein Mediensymbol. |
| Audio | MMDevice bindet den Standardendpunkt für Multimedia. EndpointVolume-Ereignisse aktualisieren Lautstärke und Mute. Bei Geräteereignissen bindet der Adapter neu. Slider-Writes werden kurz gebündelt und bleiben an den gewählten Endpunkt gebunden. |
| Energie | `GetSystemPowerStatus` liefert den aktuellen Zustand. Windows-Power-Broadcasts und registrierte Benachrichtigungen zu Quelle und Ladestand lösen neue Abfragen aus. Ohne erkannten Akku ist die Anzeige verborgen. |
| Helligkeit | Hintergrundabfrage für `WmiMonitorBrightness` und `WmiMonitorBrightnessMethods`. Nur wenn beide die aktive ID des ausgewählten Displays melden, erscheint der Regler. Der Schreibpfad nutzt gemeldete Stufen. DDC/CI für externe Displays bleibt eine Hardwareprüfung und wird nicht aufgerufen. |
| Bluetooth | Optionale WinRT-Gerätewatcher beobachten verbundene Bluetooth-Classic- und LE-Endpunkte. Verfügbare Container-IDs dienen zur Zusammenführung. Namen und Transport bleiben lokal. Geräteklassen und Akkustände sind geräteabhängig und fehlen in dieser Version. |
| WPF und Vollbild | Die Notch bleibt ein passives WPF-Overlay mit gemeinsam genutzter Bildschirmpositionierung. Dock und Notch nutzen dieselbe Vollbilderkennung. Bei alleiniger Notch erfasst der Tracker nur die relevanten Vordergrundsignale. |
| Einstellungen und Lebensdauer | Schema 3 übernimmt bestehende Pins und alle Dock-/Viewport-Werte. Der Koordinator besitzt Module, Timer und Listener. Die Progress-Anzeige tickt nur bei sichtbar erweiterten laufenden Medien. Abschalten meldet Quellen ab und storniert noch laufende Leseoperationen. |

[GSMTC-Sitzung](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssession) · [GSMTC-Timeline](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessiontimelineproperties) · [Core Audio Endpoint Volume](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolumecallback) · [Windows-Energieereignisse](https://learn.microsoft.com/en-us/windows/win32/power/power-setting-guids) · [WMI-Helligkeit](https://learn.microsoft.com/en-us/windows/win32/wmicoreprov/wmimonitorbrightnessmethods) · [Einschränkungen externer Monitore](https://learn.microsoft.com/en-us/windows/win32/api/highlevelmonitorconfigurationapi/nf-highlevelmonitorconfigurationapi-setmonitorbrightness) · [Bluetooth-Geräteinformationen](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/device-information-properties)

## Geprüfte und offene Konfigurationen

- Praktisch geprüft wurden lokale Medien in Chrome und Edge, ein separater Windows-`MediaPlayer` mit einem echten Cover, zwei HDMI-Audioendpunkte, zwei Zielmonitore mit jeweils 96 DPI, die fehlende Akku-/Helligkeitsanzeige auf dem Desktop und Bluetooth ohne gerade verbundenes Gerät.
- Offen bleiben Spotify-Wiedergabe, ein Notebook mit echtem Akku und WMI-Helligkeit, Bluetooth-Anschluss und -Trennung eines physischen Geräts, Standby mit Wiederaufnahme, physischer Misch-DPI-Wechsel und exklusives Spielvollbild. Die Browser und der native Testplayer wurden mit lokalen QA-Mediendaten betrieben. Geräteabhängige Grenzen und das vollständige Testprotokoll stehen im Vault. [Tests](TESTING.md)

[Architektur](ARCHITECTURE.md) · [Projektstatus](PROJECT_STATUS.md) · [Designsystem](DESIGN_SYSTEM.md)

## Widgets und Fokus-Hinweis ab 0.6.0

Die Widget-Ansichten verwenden den normalen Island-Host. Der kompakte Header kann eine Timerrestzeit neben dem Medieninhalt zeigen. Nach der Fokusphase wird der Abschluss im vorhandenen Hinweiszustand projiziert. Aktives Drag-and-drop unterdrückt Hinweise. Eine offene Notiz bleibt während des Fokus-Hinweises editierbar. [Ereignisprioritäten](WIDGETS.md#prioritäten-und-lebenszyklus)
