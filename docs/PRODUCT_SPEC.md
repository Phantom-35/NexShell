# Produktspezifikation

NexShell ist eine Windows-Desktop-Anwendung mit Dynamic Notch, Smart Dock und Settings Center. Notch und Dock lassen sich unabhängig ein- und ausschalten. Windows 11 x64 ist das erste Ziel. Die genaue unterstützte Build-Matrix wird vor der MVP-Abnahme bestätigt. Windows 10 und Arm64 sind optionale spätere Prüfungen.

## Dynamic Notch

Die Notch sitzt zentriert am oberen Rand des gewählten Monitors. Sie kann schweben oder bündig am Arbeitsbereich liegen. Die kompakte Oberfläche zeigt den aktuellen Kontext. Hover oder Klick kann Details aufklappen. Das File Shelf nimmt lokale Dateien und Ordner per Drag-and-drop entgegen. Nach einem vorübergehenden Ereignis wird der weiterhin gültige Inhalt sichtbar. Nutzereinstellungen können in späteren Phasen die Ereignispriorität verändern.

- **Medien** umfassen Titel, Interpret, Album, Cover, Wiedergabestatus, Play/Pause, Vor und Zurück, Fortschritt, unterstütztes Seeking und die Auswahl unter mehreren Sitzungen. Spotify und Browser hängen von der jeweiligen Windows-Mediensitzung ab. Songtexte sind optional und an eine zulässige Datenquelle gebunden.
- **System-HUD** umfasst Lautstärke und Stummschaltung, ggf. Helligkeit sowie Ladezustand, Akkustand und unterstützte Bluetooth-Geräte. Eigene Anzeigen ergänzen Windows. Eine Unterdrückung redundanter Systemanzeigen setzt eine dokumentierte und zuverlässige Möglichkeit voraus.
- **Produktivität** umfasst seit Phase 5 File Shelf mit Vorschau und Dateiübertrag per Drag-and-drop, einen optionalen löschbaren Zwischenablageverlauf für Text und kompatible Bilder mit Suche und Favoriten, Notizen, Aufgaben und Erinnerungen. Kalender, Weltuhr, Wetter und Fokus-Timer sind spätere Optionen. [Productivity](PRODUCTIVITY.md)
- **Phone Connect** soll temporären Browserzugriff im lokalen Netz ermöglichen. Der Benutzer startet die Funktion, koppelt per QR-Code und bestätigt das Gerät am PC. Geplant sind Datei-Upload und -Download mit Fortschritt, Mediensteuerung und Präsentations-Clicker. Trackpad bleibt optional. Status und Trennung bleiben jederzeit erreichbar.
- **Meetings** umfassen einen konfigurierbaren Mikrofon-Mute-Shortcut, den Status des ausgewählten Aufnahmegeräts und eine ausdrücklich gestartete Webcam-Vorschau. Datenschutzindikatoren für fremde Kamera-, Mikrofon- oder Bildschirmaufnahmeaktivität hängen von verlässlichen öffentlichen Schnittstellen ab.
- **Gaming und Streaming** umfassen einen kompakten Modus, Vollbild- und Randlos-Erkennung, CPU/GPU/RAM-Daten sowie gegebenenfalls Temperaturen und FPS. OBS und autorisierte Twitch-/YouTube-Chat-Schnittstellen sind optionale Module.

## Smart Dock

Das Dock ist schwebend, abgerundet und in Größe sowie Position einstellbar. Nutzer können Apps anheften, per Drag-and-drop sortieren und starten. Laufende Apps erhalten Aktivitätsindikatoren. Fenster sollen gruppiert und je nach Verfügbarkeit aktiviert, minimiert, wiederhergestellt, geschlossen und in einer Vorschau gezeigt werden können. Eine durchsuchbare App-Library, Kontextmenüs, Uhrzeit und Datum sowie Windows-Schnellzugriffe auf Lautstärke, WLAN, Bluetooth und Akku ergänzen das Dock.

Das Dock koexistiert mit der Windows-Taskleiste. Mehrere Monitore, automatisches Ausblenden und Vollbild-Erkennung sind geplant. Bildschirmflächenreservierung und ein möglicher Taskleisten-Ersatz bleiben von einem sicheren, reproduzierbaren Rückweg abhängig. Die verfügbare Fläche und die tatsächlich unterstützten Fensteraktionen bestimmen den Umfang.

## Settings Center

Die vollständige Navigation umfasst Allgemein, Dynamic Notch, Smart Dock, Appearance, Module, Displays, Shortcuts, Phone Connect, Privacy, Performance, Updates und About. Änderungen werden sofort angewendet, soweit die Funktion das erlaubt. Beim Abschalten eines Moduls enden dessen Abonnements und Hintergrundarbeit. Fehler erscheinen am betroffenen Schalter oder Modul, mit einer handlungsrelevanten Meldung. Einstellungen und verfügbare Kernaktionen bleiben per Tastatur und Screenreader erreichbar.

## Phase 3 · Dynamic Notch

Die Notch zeigt Uhr oder aktuelle Windows-Medien, öffnet eine erweiterte Medien- und Systemansicht und baut kurze Hinweise in denselben Bereich ein. Medien, Lautstärke und Akkudaten sind einzeln abschaltbar. Bluetooth-Status sowie Helligkeit für kompatible interne Bildschirme sind optional. Anzeige bei Vollbild, Mausverhalten und Hinweisdauer sind konfigurierbar. [Dynamic Notch](DYNAMIC_NOTCH.md)

## Phase 2 · Smart Dock

Das Dock nutzt den Windows-App-Katalog für klassische und paketierte Anwendungen. Der Nutzer kann suchen, starten, bis zu zwölf Apps anheften und die Reihenfolge per Drag-and-drop oder im Settings Center ändern. Laufende Fenster werden gruppiert und können gewechselt, minimiert und wiederhergestellt werden. Uhrzeit, Datum, Windows-Seiten für Audio, Netzwerk, Bluetooth und Anzeige, Auto-Hide sowie eine optionale Live-Vorschau sind verfügbar. Die Vollbildregel betrifft nur den ausgewählten Dock-Monitor. Die grundlegende Positionierung im Windows-Arbeitsbereich gilt weiterhin. [Bedienung und Entwicklungsbericht](SMART_DOCK.md)

## Phase 1 · Foundation

| Bereich | Gelieferter Funktionsumfang |
| --- | --- |
| Notch | Kompakte Uhr und erweiterte Ansicht mit lokalem Datum und Einstellungen. Klick wechselt den Zustand und animiert die Breite und Höhe. Das Settings Center bietet denselben Schalter als Tastaturalternative. |
| Dock | Schwebende Leiste mit animiertem Hover, Datei-Explorer und Einstellungen. Bis zu acht lokale EXE-Programme können im Settings Center hinzugefügt, gestartet, umsortiert und entfernt werden. Die Windows-Taskleiste behält ihren Arbeitsbereich. |
| Displays | Beide Overlays verwenden gemeinsam den ausgewählten oder den primären Bildschirm. Bei fehlendem Ziel wird der verfügbare Primärmonitor verwendet. Die gespeicherte Präferenz bleibt für das Wiederanschließen erhalten. |
| Bedienung und Einstellungen | Einzelne Schalter für Notch und Dock, Größe je Oberfläche (80 bis 140 %), Hell/Dunkel/System, fünf Akzentfarben und reduzierte Bewegung. Änderungen wirken sofort und werden lokal gespeichert. Tray-Menü und Settings bieten Beenden. |
| Distribution | Ungepackter interner x64-Build ab Windows 11 Build 26100, .NET 10 Desktop Runtime und Standardbenutzer. |

Mediensteuerung, Ereignispriorisierung, Drag-and-drop für Pins, Fensterverwaltung und Autohide gehören zu den folgenden Ausbauschritten. Phase 1 läuft lokal. [Feature-Matrix](FEATURE_MATRIX.md) · [Teststand](TESTING.md)

Weiterführend sind die [Roadmap](ROADMAP.md), [Bedien- und Designregeln](DESIGN_SYSTEM.md) und die [Sicherheitsanforderungen](SECURITY.md).
