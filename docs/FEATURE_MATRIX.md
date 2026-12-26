# Feature-Matrix

0.15.0 ergänzt zwei unabhängige Pin-Listen, monitorbezogene Dock-Ansichten, einen virtualisierten Start-Scrollbereich und den pausierten Medienzustand. Die Arbeitsflächenwahl gehört zum experimentellen Taskleisten-Test. [Abnahme](PRODUCT_ACCEPTANCE_0.15.0.md)

0.14.0 liefert die neue Settings-Übersicht, bilingualen Zugriff auf konkrete Einstellungen, das eigene Windows-Icon sowie Navigation und Uhr für die Island. [Abnahme](PRODUCT_ACCEPTANCE_0.14.0.md)

0.13.0 ergänzt konfigurierbare Fokus- und Gaming-Profile, adaptive Aktivitäten, geschützte Rücknavigation und die eigenständige Vorbereitung eines reversiblen Taskleisten-Tests. Spotify-Wiedergabe setzt eine geeignete lokale Mediensitzung voraus. [Abnahme und offene Nachweise](PRODUCT_ACCEPTANCE_0.13.0.md)

0.12.2 integriert den begrenzten Taskleisten-Test mit AppBar und Rückbau für einen geeigneten Dock-Monitor. Der fokussierende Mausklick erzeugt in gemeinsamen Templates keine Tastaturkontur. [Prüfstatus](PRODUCT_ACCEPTANCE_0.12.2.md)

0.12.1 ergänzt verankerte Menü-Flyouts, Fenster-beobachtete App-Startanimation, eindeutige Fokus-Anzeige und Windows-Akzent im Control Center. Live-Glass-Host beim ersten Layout geprüft. AppBar und Sichtbarkeitswiederherstellung bleiben getrennte Laborfunktionen. [Abnahme](PRODUCT_ACCEPTANCE_0.12.1.md)

0.12.0 liefert getesteten Windows-Live-Blur, adaptive Hüllendichten und native DWM-Vorschaubilder. Geometrisches Displacement ist für eine kontrollierte Testtextur nachgewiesen. Vollständiger Taskleisten-Ersatz und Live-Brechung im Produkt sind offen. [Desktop-Nachweise](PRODUCT_ACCEPTANCE_0.12.0.md) · [Taskleisten-Labor](TASKBAR_RECOVERY_LAB.md)

0.11.0 ergänzt Start-Pins, Kontozugang, lokale Energieaktionen und eine opt-in Koordination mit Windows-Auto-Hide. Systemtray fremder Apps und weitere Shell-Funktionen bleiben bei Windows. [Taskleistenmatrix](PRODUCT_ACCEPTANCE_0.11.0.md#taskleistenintegration-und-rückweg)

0.10.8 ergänzt optisch stärkeres Wallpaper-Glas und deckendes Schwarz. Das Control Center integriert verfügbare lokale Funk-, Audio-, Helligkeits- und Barrierefreiheitsfunktionen. Der Entwicklungsbericht führt dokumentierte APIs, fehlende Hardware und Windows-Übergaben auf. [Rendergrenzen](LIQUID_GLASS_RENDERER.md) · [System-Capabilities](NATIVE_CONTROL_CENTER.md)

0.10.7 Beta 1 enthält einen größeren Dock-Launcher mit A–Z, toleranter App-Suche, lokalem Lernmodell nach Opt-in und virtueller Liste. Medienansichten nutzen tatsächliche Cover, sofern Windows sie liefert. [Launcher](INTELLIGENT_LAUNCHER.md) · [Oberflächen-Audit](VISUAL_QUALITY_AUDIT.md)

0.10.5 bietet Dock-Panels mit stabiler Geometrie, Island-Schnellaktionen und verifizierte Downloads. Die vertrauensbasierte automatische Installation bleibt offen. [Umfang und Ergebnisse](INTERACTION_STABILITY.md)

Die Phase gibt den geplanten Lieferzeitpunkt an. **Dokumentiert** bedeutet, dass es eine öffentliche Schnittstelle oder einen etablierten lokalen Ansatz gibt. **Bedingt** markiert ein offenes Geräte-, Rechte-, Datenquellen- oder Plattformproblem. **Offen** erfordert einen Machbarkeitsnachweis vor einer Zusage. Für den geprüften lokalen Umfang siehe [Technische Recherche](TECHNICAL_RESEARCH.md).

## UX Polish 0.10.1

0.10.4 ergänzt die Settings-Bühne, direkte Größenstufen und einen standardmäßig deaktivierten Kopierhinweis. Dock-Fenstertitel bleiben die integrierte Vorschau. [Aktueller Designstand](DESIGN_OVERHAUL.md)

| Bereich | Aktueller Umfang |
| --- | --- |
| Modulnavigation | Dieselbe Symbolleiste für Medien, Produktivität und einzelne Widgets. Bearbeitung und Kopplung nutzen die vorhandenen Schutzmechanismen. |
| App- und Fensterbedienung | Suche, Überlauf, Fenstergruppen und Fensteraktionen im bestehenden Dock. Optionale Fenstertitel ersetzen das separate DWM-Live-Bild. |
| Schnellsteuerung | Standardausgabe und Mute, lokale Verbindungszustände, Dock-Monitor und verfügbare Helligkeit. Akkustand erscheint auf unterstützter Hardware. Windows bleibt für Netzwerk- und Geräteverwaltung zuständig. |

## Beta 0.10.0

| Funktion | Stand |
| --- | --- |
| Windows-Desktop | Native Overlays, lesendes Windows-Material, kein Test-Wallpaper im App-Code. |
| Installer und Update | Benutzer-Setup mit Runtime und Uninstaller, manuelle offizielle Release-Suche. |
| Ersteinrichtung und Diagnose | Optionale Willkommen-Karte, lokaler Export technischer Felder. |
| Abnahme | [Praktische Windows- und Hardware-Matrix](MANUAL_ACCEPTANCE.md). |

## Phase 9 · Privacy und Streaming

| Funktion | Stand |
| --- | --- |
| Standardmikrofon, Mute und Kürzel | Windows-Endpunkt und Benachrichtigungen integriert. Mute-Wechsel braucht ein verfügbares Aufnahmegerät. |
| Datenschutz und Kamera | Eigene Video-Vorschau sowie bestätigte OBS-Ausgaben. Globale Echtzeitaussagen über fremde Aufnahmen bleiben unbekannt. |
| OBS | Loopback v5, DPAPI, Bestätigung, Aufnahme, Stream, Replay, Szenen und Audio. Reale OBS-Abnahme offen. |
| Twitch und YouTube | Autorisierte lesende Adapter mit eingegebenem Token. Live-Abnahme mit eigener autorisierter API-Konfiguration offen. |
| RTSS | Optionaler Read-only-Provider für aktuelle PID-Messdaten. Live-Abnahme in einem unterstützten Spiel offen. |

[Datenschutz](PRIVACY.md) · [Streaming](STREAMING.md) · [FPS](HARDWARE_MONITORING.md)

## Phase 8 · Gaming und Performance

| Funktion | Stand und Grenzen |
| --- | --- |
| CPU, RAM, GPU und VRAM | Native Windows-/PDH-/DXGI-Messung, Mehr-GPU-Auswahl, getrennte Kapazität und Nutzung. |
| Temperatur und GPU-Zusatzsensoren | Optionale NVIDIA-Systemquelle. Nicht unterstützte Herstellerdaten werden als fehlend behandelt. |
| FPS und Frametime | Optionaler, versionsgeprüfter PresentMon-Adapter. Live-Zugriff hängt von bestehenden ETW-Rechten ab. |
| Gaming | Manuell, bevorzugter Vordergrund oder Vollbildheuristik. Dieselbe Island, drei kompakte Werte, Kompatibilitätsgrenzen bei exklusivem Vollbild. |
| Verlauf und Sitzung | Begrenzter RAM-Verlauf und lokale Zusammenfassung. Optionale Hinweise für anhaltenden RAM-/VRAM-Druck. |

## Phase 7 · Phone Connect

| Funktion | Stand und Grenzen |
| --- | --- |
| Verbindung und Kopplung | Expliziter Start. Im eigenen WLAN versiegelt mit dem Schlüssel aus dem QR-Code, von unterwegs über Tailscale, wahlweise eigenes Zertifikat. Einmaltoken und PC-Freigabe. Ein aktives Gerät. |
| Dateien und Shelf | Upload nach Bestätigung des Geräts, Dateiangebot und Attachment-Download, lokale Staging-Grenzen. |
| Medien | Ausgewählte GSMTC-Sitzung mit bestehenden Aktionen und PNG-/JPEG-Cover. |
| Eingabe | Trackpad und ausgewählte PowerPoint-Bildschirmpräsentation, jeweils getrennte Freigabe und Windows-Grenzen. |
| Smartphone-Browser | Appfreie, responsive lokale Seite. Geräteprüfung mit Safari und Chrome steht aus. |

[Phone Connect](PHONE_CONNECT.md) · [Threat Model](PHONE_CONNECT_SECURITY.md)

## Phase 6 · Integrated Widgets

| Funktion | Stand und Grenzen |
| --- | --- |
| Widget-Navigation | Übersicht und vier Details im vorhandenen Island-Host. Modulreihenfolge und Aktivierung im Settings Center. |
| Wetter | Opt-in für Suche und Forecast über Open-Meteo, eine gespeicherte Stadt, sechs Stunden und fünf Tage, alter Cache gekennzeichnet. Öffentlicher API-Tarif mit Einschränkung auf nichtkommerzielle Nutzung. |
| Kalender | Eine lokale UTF-8-ICS-Datei. Zwei Wochen, heutige und laufende Termine, Ganztag, TZID und begrenzte Wiederholungen. Lokale Aufgaben in derselben Liste mit eigener Kennzeichnung. |
| Weltuhr | Bis zu acht sortierbare Zonen, Windows-Zeitzonenregeln, 12-/24-Stunden- und Systemformat, Datum bei Tagesabweichung. |
| Fokus | Fokus, kurze und lange Pause, Start, Pause, Fortsetzen, Neustart, Stopp, Fortschritt, optionale Phasenwechsel und lokaler Neustartzustand. |
| Globale Kürzel | Vier optionale Aktionen über das bestehende Register und dessen Konflikterkennung. |

[Widget-Bericht und Nachweise](WIDGETS.md)

## Zwischenphase 0.5.1

| Funktion | Stand |
| --- | --- |
| Integrierte Island | Gleiches HWND für Medien, Quellenwahl und vier Produktivitätsmodule. |
| Optisches Material | Hintergrundbild-Abtastung mit Kantenverzerrung, Reflex und Fallback. |
| Dock-Vergrößerung | Die Reihe dehnt sich um den Zeiger, beide Enden stehen still. |
| Settings | Progressive Offenlegung und direkter Einstieg zu Presets. |

## Dynamic Notch

| Funktion | Phase | Machbarkeit und Abhängigkeit |
| --- | --- | --- |
| Oben zentriert, schwebend, kompakt/erweitert | 1–3 | Umgesetzt. Klick, optionaler Hover und automatisches Einklappen. Das Settings Center bietet ein alternatives Bedienelement. |
| Dynamische Größe und flüssige Übergänge | 1 | Umgesetzt. Übergänge und einstellbare Größe, inklusive reduzierter Bewegung. |
| Ereignispriorität und Rückkehr | 3 | Umgesetzt mit zentraler Zustandsprojektion, monotoner Ablaufzeit und Schutz für die erweiterte Bedienung. |
| Bündige Darstellung am Arbeitsbereich | 4 | Umgesetzt über konfigurierbaren Randabstand. |
| Aktuelle Sitzung, Titel, Interpret, Play/Pause, Vor und Zurück | 3 | Umgesetzt über GSMTC und die Fähigkeiten der Mediensitzung. Chrome, Edge und nativer Windows-Player lokal geprüft. Spotify-Wiedergabe bleibt offen. |
| Album, Cover, Auswahl unter Sitzungen, Fortschritt, Seeking | 3 | Umgesetzt. Die Anzeige folgt den tatsächlich gemeldeten Metadaten und Befehlsgrenzen. |
| Synchronisierte Songtexte | Option | Offen. Lizenz, Zuordnung und Nutzereinwilligung für externe Abfragen klären. |
| Lautstärke, Mute und eigenes animiertes HUD | 3 | Umgesetzt. Externe Windows-Lautstärkeänderung und Wechsel zwischen zwei echten HDMI-Endpunkten geprüft. |
| Helligkeit | 3 / Prüfoption | Optionaler WMI-Pfad bei gemeldeter Geräteunterstützung. Am Desktop korrekt ausgeblendet. Notebook-Schreibtest und DDC/CI bleiben offen. |
| Akku- und Ladestatus | 3 | Umgesetzt über dokumentierte Energieereignisse. Fehlender Akku und Schwellen geprüft. Physische Notebook-Abnahme offen. |
| Verbundene Bluetooth-Geräte | 3 / Später | Umgesetzt für verbundene Bluetooth-Classic/LE-Endpunkte mit Status und Name. Physische Übergänge und Geräteakkus stehen aus. |
| Redundante Windows-HUDs unterdrücken | Prüfoption | Offen. Geeigneter öffentlicher und zuverlässiger Mechanismus fehlt als Nachweis. |
| File Shelf, Dateidrop in beide Richtungen und Bildvorschau | 5 | Umgesetzt für lokale Referenzen und unterstützte Explorer-/App-Drops. Kleine Bildvorschauen für PNG/JPEG, generische Symbole für weitere Typen. |
| Zwischenablage für Text und Bilder, Suche und Favoriten | 5 | Standardmäßig aus. Opt-in, Windows-Ausschlusskennzeichen, Pause, Grenzen, lokale DPAPI-Persistenz und Löschen. Begrenztes DIB-Format bei Bildern. |
| Notizen, Aufgaben und Erinnerungen | 5 | Lokale Notizen mit Autosave und Export, Aufgaben mit Fälligkeit, Filtern und Erinnerung in der laufenden Notch. Phase 6 zeigt fällige Aufgaben zusätzlich in der ICS-Agenda. Wiederkehrende Aufgaben bleiben eine spätere Option. |
| Weltuhr, Wetter und Fokus-Timer | 6 | Integrierte Widget-Ansichten mit lokalen Zeitzonenregeln, Wetter-Opt-in und nicht blockierender Fokussteuerung. |
| Phone Connect, QR, Browser-Transfer, Fortschritt, Status und Trennung | Später | Bedingt. Gerätezustimmung, Transportvertrauen, lokale Erreichbarkeit und sichere Dateipfade zuerst nachweisen. |
| Phone Connect Mediencontroller und Clicker | Später | Bedingt. Fest definierte Aktionen, bestätigtes Ziel und getrennte Laufzeitfreigabe. |
| Phone Connect Trackpad | Option | Offen. Eingabegrenzen und sichere Bedienung im Zielprogramm prüfen. |
| Mikrofon-Mute und tatsächlicher Status | Später | Bedingt. Hotkey-Konflikt und gewähltes Core-Audio-Aufnahmegerät behandeln. |
| Datenschutzindikatoren für Kamera, Mikrofon und Aufnahme | Prüfoption | Offen. Öffentliche APIs für verlässlich erkennbare Teilfälle suchen. Keine Entwarnung bei unbekanntem Zustand. |
| Webcam-Vorschau | Später | Bedingt. Ausdrücklicher Start, Windows-Berechtigung, sichtbarer Stopp und Freigabe der Kamera. |
| Kompakter Gaming-Modus, Vollbild und randlose Fenster | 2–3 / Später | Monitorbezogene Vollbildregel für beide Overlays umgesetzt. Gaming-Ansicht ist in Phase 8 integriert. Exklusives Spielvollbild bleibt eine Kompatibilitätsgrenze. |
| CPU-, GPU- und RAM-Daten, Temperaturen und FPS | Später | Bedingt. CPU/RAM und verfügbare GPU-Zähler zuerst. Temperatur und FPS bleiben nach Geräte- und Berechtigungsprobe optional. |
| OBS, Twitch- und YouTube-Chat | Später / Option | Bedingt. Authentifiziertes OBS-Modul nach Freigabe. Chats optional mit autorisierter API, Limits und Opt-in. |

## Smart Dock

| Funktion | Phase | Machbarkeit und Abhängigkeit |
| --- | --- | --- |
| Schwebend, abgerundet, Icons, Hover, Startaktionen | 1 | Umgesetzt. Explorer und lokale EXE-Dateien. Einstellungen als feste Aktion. |
| App-Pins und Bildschirmwahl | 1–4 | Umgesetzt. Bis zu 32 Pins mit Überlauf und persistenter Reihenfolge. Jedes Overlay kann ein eigenes Display nutzen. |
| Drag-and-drop-Sortierung | 2 | Umgesetzt, einschließlich persistenter Reihenfolge und Sortierung per Schaltflächen im Settings Center. |
| Individuelle Größe, Position, Transparenz und Material | 4 | Umgesetzt mit horizontaler unterer Ausrichtung links, mittig oder rechts, frei wählbarem Randabstand und getöntem oder einfarbigem Material. Native Backdrops und vertikale Ausrichtung bleiben Prüfoptionen. |
| Laufende Programme, Fenstererkennung, Gruppierung und Aktivitätsindikatoren | 2 | Umgesetzt. WinEvents, Window-Filter, AppUserModelID sowie lokaler Pfad als Rückfall. |
| Kontextmenüs, Fensterwechsel, Minimieren, Wiederherstellen | 2 | Umgesetzt. Windows-Fokus- und Rechtebegrenzungen können eine Aktion ablehnen. Schließen fremder Fenster bleibt eine spätere Option. |
| Fenstertitel beim Zeigen | 2 · 0.10.1 | Optionale Kurzvorschau mit Fenstertitel in derselben Dock-Hülle. |
| App-Katalog und Suche | 2 | Umgesetzt für Windows-Shell-Einträge klassischer und paketierter Apps, mit Cache für Icons. |
| Uhrzeit, Datum und Windows-Schnellzugriffe | 2 | Umgesetzt für Audio, Netzwerk, Bluetooth, Anzeige und Zeit. Hardware-Status und direkte Lautstärkesteuerung bleiben spätere Funktionen. |
| Auto-Hide und Vollbild-Erkennung | 2–4 | Umgesetzt je Zielmonitor. Verzögerungen und Hover am Griff sind anpassbar. Parallele Instanzen auf mehreren Displays bleiben eine spätere Option. |
| Koexistenz mit der Taskleiste | 1 | Umgesetzt. Beide Oberflächen bleiben im Windows-Arbeitsbereich. |
| Bildschirmfläche reservieren | 1 | Umgesetzt beim Taskleisten-Ersatz, je Dock eine AppBar. [Taskleiste](TASKBAR.md) |
| Windows-Taskleiste ersetzen | 1 | Umgesetzt als dauerhafte Einstellung mit unabhängigem Rückweg. [Taskleiste](TASKBAR.md) |

## Gemeinsame Funktionen

| Funktion | Phase | Machbarkeit und Abhängigkeit |
| --- | --- | --- |
| Settings mit Suche, Live-Vorschau und Diagnose | 4 | Umgesetzt für acht Kategorien mit Live-Änderungen an den tatsächlichen Desktop-Overlays. |
| Globale Kürzel und optionaler Autostart | 4 | Umgesetzt mit Konfliktmeldungen, Freigabe bei Stopp und separater Aktivierung für das aktuelle Windows-Konto. |
| Phone Connect und Updates | Später | Bedingt. Nur in Betrieb nehmen, wenn Kopplung bzw. Paket- und Update-Vertrauen überprüft wurden. |
| Themes, Profile, reduzierte Bewegung und Design Tokens | 1–4 | Umgesetzt mit fünf Akzentfarben, Custom- und Windows-Akzent, fünf Presets und validiertem Austauschformat. Narrator und Windows-Kontrastdesigns sind als vollständiger Durchlauf offen. |
| Instanzschutz, Tray, Ressourcenfreigabe und Logging | 1 | Umgesetzt. Sichtbarkeit stoppt den Uhrtimer. Beenden gibt Fenster, Tray, Systemsignale und Instanzschutz frei. |
| Deutsch, Englisch und Ressourcenmodell | 4 | Umgesetzt mit sofortigem Sprachwechsel und Datum/Zeit nach Windows-Kultur oder manueller Auswahl. |
| Installer, Signierung, Updates und optional Arm64/Windows 10 | Später / Option | Bedingt. Saubere Testsysteme, unterstützte Windows-Builds, Paket- und Update-Pfade nachweisen. |

[Produktspezifikation](PRODUCT_SPEC.md) · [Roadmap](ROADMAP.md)
