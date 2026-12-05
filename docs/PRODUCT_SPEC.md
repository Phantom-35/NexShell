# Produktspezifikation

Die adaptive Island priorisiert aktuelle Aktivitäten, Schnellaktionen und eine gruppierte Modulübersicht. Arbeitsprofile führen bewusst konfigurierte lokale Aktionen aus. Island First und Dock Second gelten auch für Profil-Start, Aufgabenbezug und Navigation. [Produktabnahme 0.13.0](PRODUCT_ACCEPTANCE_0.13.0.md)

Liquid Glass liefert live weichgezeichneten sichtbaren Fensterhintergrund. Analytische Reflexe ergänzen die Optik. Für geometrische Brechung und einen vollständigen Taskleisten-Ersatz gelten eigenständige Nachweise. [Produktabnahme 0.12.0](PRODUCT_ACCEPTANCE_0.12.0.md)

NexShell Start, App-Kontextaktionen und Schnellsteuerung bleiben in der Dock-Hülle. Island First und Dock Second gelten. Die Windows-Taskleiste bleibt der unabhängige Rückweg. Der experimentelle Ersatz bleibt bis zur isolierten Recovery-Abnahme gesperrt. [Produktabnahme](PRODUCT_ACCEPTANCE_0.11.0.md)

**NexShell Start** erweitert das Smart Dock um lokale Suche, Vorschläge und eine vollständige A–Z-Übersicht des Windows-App-Katalogs. Personalisierung beginnt mit Zustimmung und lässt sich im Smart-Dock-Bereich des Settings Centers löschen. [Launcher](INTELLIGENT_LAUNCHER.md)

NexShell ist eine Windows-Desktop-Anwendung mit Dynamic Notch, Smart Dock und Settings Center. Notch und Dock lassen sich unabhängig ein- und ausschalten. Windows 11 x64 ist das erste Ziel. Die genaue unterstützte Build-Matrix wird vor der MVP-Abnahme bestätigt. Windows 10 und Arm64 sind optionale spätere Prüfungen.

## Verbindliche Oberflächenregeln

Schnellaktionen führen häufige Umschaltungen direkt aus. Laufende Aktivitäten nutzen den kompakten Kopf. Umfangreichere Aufgaben erhalten eine integrierte Detailansicht mit Rückweg. [Interaktion](INTERACTION_STABILITY.md)

Das Settings Center trennt Navigation, Inhalt und Vorschau visuell. Island und Dock nutzen dieselben Controls und Farbrollen. Hintergrundillustrationen sind lokal gezeichnet und auf das Settings-Fenster begrenzt. [Design Overhaul](DESIGN_OVERHAUL.md)

**Island First.** Die Dynamic Island ist der primäre Ort für neue Funktionen und Module. Sie passt sich dem Inhalt an und nutzt gemeinsame Navigation, Zustandsverwaltung und neutrales Glasmaterial. Die Ruheansicht bleibt kompakt. Hover-Expansion und -Kollaps beginnen sofort, sofern die Interaktion weder aktiv noch bewusst fixiert ist.

**Dock Second.** App-, Fenster- und Dock-Aktionen erscheinen innerhalb derselben Dock-Oberfläche. Neue Module erhalten keine sichtbaren Einzel- oder Pop-up-Fenster und keine eigenen Taskleisten- und Alt-Tab-Einträge. Interne Fenster- oder Composition-Elemente sind bei durchgehendem visuellen Zusammenhang zulässig. Das Settings Center und erforderliche native Windows-Dialoge bilden die Ausnahmen. Jede darüber hinausgehende Abweichung braucht ausdrückliche Zustimmung.

## Beta 0.10.0

NexShell verwendet den bestehenden Windows-Desktop. Island und Dock ergänzen ihn mit bestehender Glasqualität und unmittelbarer Bedienung. Die 150 MiB bleiben ein historischer Richtwert. [Beta-Audit](BETA_AUDIT.md)

## Phase 9 · Privacy und Streaming

Der Windows-Standardaufnahme-Endpunkt bekommt einen konfigurierbaren Mute-Befehl. Die Island zeigt bestätigte lokale Vorschau- und OBS-Aktivität sowie den unbekannten Status fremder Aufnahmen. OBS v5 und autorisierte Chat-Adapter bleiben getrennte Opt-ins. Spielmessungen können aktuell veröffentlichte Daten eines bereits laufenden RTSS lesen. [Datenschutz](PRIVACY.md) · [Streaming](STREAMING.md)

## Phase 8 · Gaming und Performance

Die bestehende Island ist das einzige sichtbare Performance-Overlay. Ein kompakter Gaming-Kopf und die erweiterte Performance-Ansicht teilen Navigation, Glasmaterial, Hover, Fokus- und Vollbildregeln. Lokale Hardwarewerte, begrenzte Messsitzungen und optionale reale Present-Messungen ergänzen die Medienoberfläche. [Gaming](GAMING.md)

## Phase 7 · Phone Connect

Die Island verbindet ein Telefon im ausgewählten privaten Netz mit NexShell. Die Browseroberfläche nutzt vertrauenswürdiges HTTPS. Der PC bestätigt jede neue Sitzung per Vergleichscode und erteilt File-Shelf-Transfers, Medien, Maus und Folien getrennt. Das Telefon zeigt seinen Verbindungsstatus und kann die Sitzung jederzeit beenden. [Phone Connect](PHONE_CONNECT.md) · [Sicherheitsmodell](PHONE_CONNECT_SECURITY.md)

## Phase 6 · Integrierte Widgets

Die erweiterte Island zeigt eine sortierbare Übersicht für Wetter, Kalender, Weltuhr und Fokus-Timer. Detailansichten und Rückwege verwenden dieselbe Hülle. Wetter ist ein ausdrückliches Opt-in. Eine lokale ICS-Agenda kann fällige Aufgaben ergänzen. Weltuhren und Timer sind offline nutzbar. Die laufende Phase bleibt dezent neben Medien erreichbar. [Widget-Bericht](WIDGETS.md)

## Dynamic Notch

Die Notch sitzt zentriert am oberen Rand des gewählten Monitors. Sie kann schweben oder bündig am Arbeitsbereich liegen. Die kompakte Oberfläche zeigt den aktuellen Kontext. Hover ändert das Animationsziel ohne Wartezeit. Ein Klick kann die Ansicht fixieren. Integrierte Module nutzen die Größe und den Fokus derselben Island. [Redesign](VISUAL_REDESIGN.md) Das File Shelf nimmt lokale Dateien und Ordner per Drag-and-drop entgegen. Nach einem vorübergehenden Ereignis wird der weiterhin gültige Inhalt sichtbar. Nutzereinstellungen können in späteren Phasen die Ereignispriorität verändern.

- **Medien** umfassen Titel, Interpret, Album, Cover, Wiedergabestatus, Play/Pause, Vor und Zurück, Fortschritt, unterstütztes Seeking und die Auswahl unter mehreren Sitzungen. Spotify und Browser hängen von der jeweiligen Windows-Mediensitzung ab. Songtexte sind optional und an eine zulässige Datenquelle gebunden.
- **System-HUD** umfasst Lautstärke und Stummschaltung, ggf. Helligkeit sowie Ladezustand, Akkustand und unterstützte Bluetooth-Geräte. Eigene Anzeigen ergänzen Windows. Eine Unterdrückung redundanter Systemanzeigen setzt eine dokumentierte und zuverlässige Möglichkeit voraus.
- **Produktivität** umfasst seit Phase 5 File Shelf mit Vorschau und Dateiübertrag per Drag-and-drop, einen optionalen löschbaren Zwischenablageverlauf für Text und kompatible Bilder mit Suche und Favoriten, Notizen, Aufgaben und Erinnerungen. Kalender, Weltuhr, Wetter und Fokus-Timer gehören zur Phase 6. [Productivity](PRODUCTIVITY.md)
- **Phone Connect** soll temporären Browserzugriff im lokalen Netz ermöglichen. Der Benutzer startet die Funktion, koppelt per QR-Code und bestätigt das Gerät am PC. Geplant sind Datei-Upload und -Download mit Fortschritt, Mediensteuerung und Präsentations-Clicker. Trackpad bleibt optional. Status und Trennung bleiben jederzeit erreichbar.
- **Meetings** umfassen einen konfigurierbaren Mikrofon-Mute-Shortcut, den Status des ausgewählten Aufnahmegeräts und eine ausdrücklich gestartete Webcam-Vorschau. Datenschutzindikatoren für fremde Kamera-, Mikrofon- oder Bildschirmaufnahmeaktivität hängen von verlässlichen öffentlichen Schnittstellen ab.
- **Gaming und Streaming** umfassen einen kompakten Modus, Vollbild- und Randlos-Erkennung, CPU/GPU/RAM-Daten sowie gegebenenfalls Temperaturen und FPS. OBS und autorisierte Twitch-/YouTube-Chat-Schnittstellen sind optionale Module.

## Smart Dock

Das Dock ist schwebend, abgerundet und in Größe sowie Position einstellbar. Nutzer können Apps anheften, per Drag-and-drop sortieren und starten. Laufende Apps erhalten Aktivitätsindikatoren. Fenster sollen gruppiert und je nach Verfügbarkeit aktiviert, minimiert, wiederhergestellt, geschlossen und in einer Vorschau gezeigt werden können. App-Suche, Überlauf, Fenstergruppen und Kontextaktionen liegen in derselben Dock-Oberfläche. Die Schnellsteuerung bündelt Lautstärke, Adapter- und Bluetooth-Status sowie verfügbare Anzeige-, Akku- und Helligkeitsinformationen. [UX Polish](UX_POLISH.md)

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
