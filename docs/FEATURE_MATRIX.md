# Feature-Matrix

Die Phase gibt den geplanten Lieferzeitpunkt an. **Dokumentiert** bedeutet, dass es eine öffentliche Schnittstelle oder einen etablierten lokalen Ansatz gibt. **Bedingt** markiert ein offenes Geräte-, Rechte-, Datenquellen- oder Plattformproblem. **Offen** erfordert einen Machbarkeitsnachweis vor einer Zusage. Für den geprüften lokalen Umfang siehe [Technische Recherche](TECHNICAL_RESEARCH.md).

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
| Notizen, Aufgaben und Erinnerungen | 5 | Lokale Notizen mit Autosave und Export, Aufgaben mit Fälligkeit, Filtern und Erinnerung in der laufenden Notch. Kalender und Wiederholungen bleiben spätere Optionen. |
| Weltuhr, Wetter und Fokus-Timer | Später | Dokumentiert für Zeitzonen und Timer. Wetter abhängig von Datenquelle und Netzwerk-Opt-in. |
| Phone Connect, QR, Browser-Transfer, Fortschritt, Status und Trennung | Später | Bedingt. Gerätezustimmung, Transportvertrauen, lokale Erreichbarkeit und sichere Dateipfade zuerst nachweisen. |
| Phone Connect Mediencontroller und Clicker | Später | Bedingt. Fest definierte Aktionen, bestätigtes Ziel und getrennte Laufzeitfreigabe. |
| Phone Connect Trackpad | Option | Offen. Eingabegrenzen und sichere Bedienung im Zielprogramm prüfen. |
| Mikrofon-Mute und tatsächlicher Status | Später | Bedingt. Hotkey-Konflikt und gewähltes Core-Audio-Aufnahmegerät behandeln. |
| Datenschutzindikatoren für Kamera, Mikrofon und Aufnahme | Prüfoption | Offen. Öffentliche APIs für verlässlich erkennbare Teilfälle suchen. Keine Entwarnung bei unbekanntem Zustand. |
| Webcam-Vorschau | Später | Bedingt. Ausdrücklicher Start, Windows-Berechtigung, sichtbarer Stopp und Freigabe der Kamera. |
| Kompakter Gaming-Modus, Vollbild und randlose Fenster | 2–3 / Später | Monitorbezogene Vollbildregel für beide Overlays umgesetzt. Gaming-Ansicht und exklusives Spielvollbild bleiben offen. |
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
| Fenstervorschauen | 2 | Umgesetzt. Separate DWM-Live-Vorschau auf Abruf. Standardmäßig aus. |
| App-Katalog und Suche | 2 | Umgesetzt für Windows-Shell-Einträge klassischer und paketierter Apps, mit Cache für Icons. |
| Uhrzeit, Datum und Windows-Schnellzugriffe | 2 | Umgesetzt für Audio, Netzwerk, Bluetooth, Anzeige und Zeit. Hardware-Status und direkte Lautstärkesteuerung bleiben spätere Funktionen. |
| Auto-Hide und Vollbild-Erkennung | 2–4 | Umgesetzt je Zielmonitor. Verzögerungen und Hover am Griff sind anpassbar. Parallele Instanzen auf mehreren Displays bleiben eine spätere Option. |
| Koexistenz mit der Taskleiste | 1 | Umgesetzt. Beide Oberflächen bleiben im Windows-Arbeitsbereich. |
| Bildschirmfläche reservieren | Prüfoption | Taskleistenposition isoliert gelesen. AppBar-Registrierung und Rückbau bei Shell-Neustart und Prozessabbruch bleiben offen. |
| Windows-Taskleiste ersetzen | Prüfoption | Offen. Eine dokumentierte, sichere und reversible Strategie fehlt als Nachweis. |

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
