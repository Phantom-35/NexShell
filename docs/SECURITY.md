# Sicherheit und Datenschutz

**Zweite Ausnahme vom Aufnahmeverbot, 28. Dezember 2026, für 0.35.0, von Ben freigegeben („Ja mach das auf jeden Fall“).** Der Schalter „Glas zeigt, was wirklich darunter liegt“ nimmt laufend die Fenster unter sichtbaren Glasflächen auf. Seit 0.36.0 ist er auf Bens Entscheidung standardmäßig an („Jaja das soll immer ein sein“), das Update stellt ihn einmal um. README, Changelog und Versionshinweise nennen das Mitlesen und den Weg zum Ausschalten.

- Die Bilder bleiben auf der Grafikkarte und im Arbeitsspeicher, bis das nächste kommt. Sie werden nie gespeichert, protokolliert oder gesendet. Ausgewertet wird nur die Helligkeit und die mittlere Farbe von 72 dünnen Zeilen in 24 Gruppen.
- Fenster mit Aufnahmeschutz sind ausgenommen. Der gelbe Aufnahmerahmen von Windows ist abgeschaltet, deshalb steht die Aufnahme ausdrücklich am Schalter.
- [Technik und Messung](LIQUID_GLASS_RENDERER.md#mitlesen-seit-0350)

**Ausnahme vom Aufnahmeverbot, 27. Dezember 2026, für 0.33.12, von Ben freigegeben („Ja das veröffentlichen“, „eigentlich alle“).** Beim Zurückholen eines Fensters aus dem Dock liest NexShell einmal den Bildschirmbereich dieses Fensters und zeigt ihn, bis das Programm sich neu gezeichnet hat.

- Nur nach einem Klick, der ein Fenster zurückholt, und nur dessen Fläche. Was gerade darüber liegt, zum Beispiel die Island, ist mit im Bild.
- Das Bild bleibt etwa 0,2 Sekunden im Arbeitsspeicher und wird dann freigegeben. Es wird nie gespeichert, protokolliert, ausgewertet oder gesendet.
- Fenster mit Aufnahmeschutz (`GetWindowDisplayAffinity`) sind ausgenommen.
- Alternativen: Vorschaubild einfrieren (Windows lehnt ab), fremde Fenster vorher unsichtbar oder außerhalb des Bildschirms zurückholen (nach einem Absturz bliebe das Fenster verschwunden).
- Neu bewerten, wenn Virenscanner darauf reagieren oder Windows das letzte Bild eines Fensters selbst länger hält.

Ein Modus mit Playlist liest nach dem Start Titel und Knopfbeschriftungen des Spotify-Fensters über Windows UI Automation und drückt dort den Wiedergabeknopf. Kein Login, kein Schlüssel, keine Bildschirmaufnahme. Der automatische Start vergleicht lokal den Programmpfad des Vordergrundfensters und ist standardmäßig aus. [Modi](MODES.md)

Arbeitsprofile akzeptieren begrenzt echte Katalogschlüssel und bereits gespeicherte lokale EXE-Pins. Die konfigurierbare Spotify-Aktion validiert Playlist-IDs beziehungsweise wählt ausschließlich eine bekannte lokale Spotify-Sitzung. Profile verlassen lokale Einstellungen nicht. Automatische Vollbilderkennung führt keine Start- oder Medienaktionen aus. Auto-Hide-Änderungen sind ausdrücklich ausgelöste Versuche mit Recovery-Journal. [Details](PRODUCT_ACCEPTANCE_0.13.0.md)

Der dauerhafte Taskleisten-Ersatz ist ab Werk aus und ändert nur Windows-Auto-Hide, die Sichtbarkeit der Taskleistenfenster und eigene AppBars. Das Journal steht vor der ersten Änderung auf der Platte. Tastenkürzel an Windows sendet NexShell nur nach einem Klick im Dock. Auswerfen folgt nur auf einen Klick, Windows darf ablehnen. [Dock als Windows-Taskleiste](TASKBAR.md)

0.12.2 schreibt Taskleisten-Recovery nur vor einem ausdrücklich gestarteten, standardmäßig inaktiven Test. Der Guard prüft Explorer-Identität, Sitzung, Monitor und Arbeitsfläche. Eingabemethoden für Fokusrahmen werden ausschließlich innerhalb von WPF ausgewertet. [Grenzen und Rückwege](PRODUCT_ACCEPTANCE_0.12.2.md)

0.12.1 leitet einen ausdrücklichen Klick auf eine Energieaktion über die bestehende, von Windows geprüfte Schnittstelle weiter. Der separat kompilierte Taskleistenversuch führt sein temporäres Journal innerhalb des lokalen Testprofils und überprüft Explorer-HWND, Prozess-ID und Prozessstartzeit vor einer Rückkehr. [Taskleisten-Labor](TASKBAR_RECOVERY_LAB.md)

0.12.0 nutzt einen vom System verwalteten HostBackdrop ohne App-seitigen Zugriff auf fremde Fensterpuffer. Der produktive Taskleistenpfad verändert nur die Position des NexShell-Docks. Der AppBar- und Sichtbarkeitsversuch ist separat kompilierter Laborcode. [Rendering-Grenzen](PRODUCT_ACCEPTANCE_0.12.0.md) · [Taskleisten-Recovery](TASKBAR_RECOVERY_LAB.md)

0.11.0 entfernt den Wallpaper-Pfad aus dem Produkt und verwendet Live-Alpha-Komposition ohne Capture. Energieaktionen sind lokal, erfordern Bestätigung und nutzen reguläre Windows-Schutzabläufe. Die Taskleistenkoordination ändert keine Windows-Präferenz. [Sicherheitsgrenzen](PRODUCT_ACCEPTANCE_0.11.0.md)

0.10.9 zeichnet Island-Glas ohne Desktop-Capture. Im Opt-in für Dock-Vorschauen komponiert Windows die zugelassenen Fenster direkt über DWM. Die App speichert keine Vorschaupuffer. Fensterschließaktionen validieren HWND und Prozess-ID erneut und verwenden die normale Windows-Schließanfrage unter den vorhandenen Integritätsgrenzen. [Design-Audit](VISUAL_QUALITY_AUDIT_0.10.9.md#dock-vorschau)

NexShell läuft als Standardbenutzer und bleibt innerhalb dokumentierter Windows-Schnittstellen. Das Sicherheitsmodell umfasst lokale Dateiquellen, fremde Windows-Anwendungen, Geräte im lokalen Netz und optionale externe Dienste. Jede Integration erhält nur die für ihre sichtbare Funktion notwendigen Daten und Rechte.

## Lokale Anwendung

0.10.8 bricht ausschließlich lokal gelesene Wallpaper-Pixel. Live-Transparenz ist Windows-Komposition. Das Control Center fragt WLAN-Listen explizit ab und nutzt vorhandene Windows-Profile. Es speichert keine Netzwerknamen, Gerätezustände, Zugangsdaten oder Captures. Hardware- und Systemänderungen brauchen eine konkrete Nutzeraktion in der geöffneten Oberfläche. [Glas](LIQUID_GLASS_RENDERER.md) · [Control Center](NATIVE_CONTROL_CENTER.md)

NexShell Start erfasst für Vorschläge nach Opt-in bestätigte App-Wechsel. App-Schlüssel und Zeitpunkte liegen begrenzt und mit Benutzer-DPAPI geschützt im lokalen Launcher-Speicher. Suchtexte, Titel und Inhalte sind aus Lernspeicher, Logs und Profilen ausgeschlossen. Die Suche startet nur zulässige katalogisierte Apps oder bestehende Pins. [Datenmodell und Löschung](APP_RECOMMENDATIONS.md)

Der Update-Download in 0.10.5 verlangt die erwartete Paketadresse, Länge und SHA-256 und speichert das Ergebnis mit Internet-Herkunftsmarkierung. Die Installation aus der App benötigt zusätzlich eine gültige abgetrennte RSA-PSS-Signatur für Tag und Paket. Der öffentliche Vertrauensanker ist in der App eingebettet. [Updates](UPDATE_SYSTEM.md)

Die Settings-Illustration in 0.10.4 besteht aus lokalen WPF-Vektoren. Der neue Kopierhinweis benötigt sowohl den bestehenden Clipboard-Opt-in als auch eine eigene Zustimmung. Er zeigt nur den Typ eines erfolgreich erfassten Eintrags. [Design Overhaul](DESIGN_OVERHAUL.md)

Der Glaseffekt der Vorschau 0.5.1 verwendet das lokale Hintergrundbild. Er liest keine Fenster- oder Bildschirminhalte von anderen Apps. QA-Screenshots stammen von einem eigens erzeugten lokal sichtbaren Testhintergrund. [Rendering](RENDERING_RESEARCH.md)

| Bereich | Vorgabe |
| --- | --- |
| Windows-Shell | Systemdateien und `explorer.exe` bleiben unverändert. Die Taskleiste blendet NexShell nur bei eingeschaltetem Ersatz aus. [Rückwege](TASKBAR.md) Kein Code-Injection-Pfad und keine Umgehung von Windows-Sicherheitsgrenzen. |
| App-Start und Fensteraktionen | Manuelle EXE-Ziele werden auf Format, lokales Laufwerk und Vorhandensein geprüft. Registrierte Apps starten nur über eine dem aktuellen Windows-Katalog bekannte Identität. Keine freie Argumentübergabe. Fensteraktionen erfolgen auf ausdrückliche Nutzerinteraktion. HWND, Prozess-ID und Sichtbarkeit werden vor der Aktion geprüft. |
| Fensterinhalte | Optionale Fenstertitel erscheinen ausschließlich lokal im Dock. Fenstertitel werden weder auf Datenträger geschrieben noch protokolliert. Die Dock-Schnellsteuerung sendet keine Netzwerkdaten und zeigt Bluetooth-Geräte als Anzahl. |
| Notch-Daten | Medienmetadaten, Cover und Bluetooth-Gerätedaten stehen nur im Arbeitsspeicher. NexShell verändert ausschließlich ausdrücklich vom Nutzer gewählte Mediensitzungen oder Systemsteuerungen und verwendet dokumentierte Windows-Schnittstellen. Bluetooth-Watcher beobachten vorhandene Verbindungen. |
| Speicherung | Einstellungen unter `%LOCALAPPDATA%/NexShell/`. Lokale Inhalte verbleiben standardmäßig dort. Historie, Dateien und Logs können getrennte Aufbewahrung haben. Automatische Telemetrie erfordert ausdrückliche Einwilligung und gehört nicht zum MVP. |
| Austauschbare Profile | Begrenztes, versioniertes JSON mit typisierten Gestaltungswerten. Nur bekannte Felder werden akzeptiert. Import speichert ein Profil, dessen Anwendung eine eigene Aktion ist. Pins, Installationspfade, Display-IDs, Kürzel und Startkonfiguration sind nicht Teil des Austauschformats. |
| Tastenkürzel und Autostart | Registrierte Windows-Kombinationen gehören dem laufenden Prozess und werden beim Beenden freigegeben. Nur der ausdrückliche Autostart-Schalter ändert den NexShell-Wert im aktuellen Benutzerkonto. Der Befehl besteht aus dem gequoteten EXE-Pfad und `--background`. Seit 0.33.0 gehört dazu eine Aufgabe in der Aufgabenplanung für dieses Konto mit normalen Rechten, die mit dem Schalter kommt und geht. [Autostart](INTERACTION_STABILITY.md#autostart) |
| Logs und Zugangsdaten | Foundation protokolliert Aktion, Zeit, Fehlertyp und Fehlercode. Pin-Pfade bleiben in der Einstellungsdatei. Medieninhalte, Clipboard-Inhalte, Zugangsdaten und Kopplungsgeheimnisse sind aus Logs ausgeschlossen. Spätere Zugangsdaten in der vorgesehenen Windows-Anmeldeinformationsablage speichern. |
| Kamera und Mikrofon | Webcam-Vorschau nur nach ausdrücklichem Start und mit sichtbarem Stopp. Mikrofonsteuerung verändert den gewählten Endpunkt, nimmt kein Audio auf und meldet verifizierten Status. Unbekannte fremde Aufnahmestände als unbekannt behandeln. |
| Zwischenablage | Standardmäßig aus. Der Listener berücksichtigt die Windows-Ausschlussformate und erfasst begrenzten Unicode-Text oder DIB-Bitmaps. Apps ohne Ausschlusskennzeichen können sensible Inhalte bereitstellen. Pause und Abschalten entfernen den Listener. Optionaler Verlauf auf Datenträger nutzt DPAPI für das aktuelle Konto. Log, Profile und Exporte der Einstellungen enthalten keine Zwischenablagedaten. |
| File Shelf | Hier bleiben nur geprüfte lokale Referenzen. Größe, Dateityp und Dekodierung werden begrenzt. Netzwerk- und Gerätepfade sowie Reparse Points sind vom Vorschaupfad ausgeschlossen. Ausgehende Drops bieten Kopieren an. Entfernen und Leeren berühren keine Originaldateien. |
| Notizen und Aufgaben | Lokale Dateien im Benutzerprofil, getrennt von Einstellungen, Logs und Profil-Export. Notizen werden nur auf ausdrückliche Aktion als Text exportiert. Notch-Erinnerungen zeigen eine Anzahl. Löschaktionen sind ausdrücklich und auf die jeweiligen Moduldateien begrenzt. |

## Integrierte Widgets

- Wetter ist ab Werk eingeschaltet, ruft aber ohne ausdrücklich gewählte Stadt nichts ab. Die Suche sendet den Suchtext und die Sprachkennung. Eine Vorhersage sendet Koordinaten mit vier Nachkommastellen an Open-Meteo. Beim Anbieter sind die üblichen Verbindungsdaten wie die IP-Adresse sichtbar. Laut Anbieter können Serverlogs Koordinaten enthalten und werden nach 90 Tagen gelöscht. Die Datenschutzhinweise stehen vor der Aktivierung im Settings Center. [Open-Meteo](https://open-meteo.com/en/terms) Es gibt keine automatische Standortbestimmung, Cookies, App-Gerätekennungen oder Telemetrie.
- Beide Wetterendpunkte sind fest auf HTTPS gesetzt. Weiterleitungen sind gesperrt. Abbruch, acht Sekunden Frist, strukturierte Validierung und maximal 192 KiB Antwortgröße gelten je Abruf. Deaktivieren storniert laufende Anforderungen und gibt den Client frei.
- Der Kalender liest auf ausdrückliche Auswahl eine einzelne UTF-8-ICS-Datei von einem lokalen Laufwerk. UNC, Gerätepfade und Reparse Points werden abgelehnt. Anhänge, Links in Terminen, Konten und Einladungsaktionen werden nicht verarbeitet. Dateigröße, Anzahl, Vorschaufenster und Wiederholungen sind begrenzt.
- Seit 0.27.0 kann der Kalender stattdessen eine vom Nutzer eingefügte iCal-Adresse lesen. Nur HTTPS mit Domainnamen ist erlaubt, `webcal://` wird zu HTTPS, Zugangsdaten in der Adresse werden abgelehnt. Weiterleitungen bleiben bei HTTPS, Frist 20 Sekunden, höchstens 4 MiB, keine Cookies. Die Adresse ist geheim: Sie liegt mit DPAPI verschlüsselt in `calendar-address.dat`, nie in Einstellungen, Logs oder Fehlermeldungen. **Quelle entfernen** löscht sie. Der Anbieter des Kalenders sieht IP-Adresse und Abrufzeiten. [Island im Alltag](ISLAND_DAY.md)
- Mit gewähltem Ort oder Kalender ruft NexShell beide Quellen auch ohne geöffnete Ansicht ab, Wetter etwa alle 30 und Kalender alle 15 Minuten. Ohne gewählte Quelle entsteht kein Abruf.
- Die Meldung über fertige Downloads beobachtet nur Umbenennungen im Ordner Downloads. Sie öffnet keine Datei, speichert keinen Namen und zeigt ihn während Stream oder Aufnahme nicht im Hinweis.
- Ortsname, Koordinaten und ICS-Pfad gehören zu lokalen Einstellungen. Das Wettercache- und Timer-JSON liegen im lokalen Benutzerprofil. Kalendertermine bleiben im Arbeitsspeicher. Gewöhnliche Logs, Diagnosedarstellung und Designprofile enthalten weder Kalenderdaten noch Wetterabfragen oder Widget-Quellen. Der Cache kann im Settings Center gelöscht, Standort und ICS-Quelle können im jeweiligen Widget entfernt werden. Die Einstellungs-Sicherungsdatei kann die unmittelbar vorherige Konfiguration enthalten. [Daten und Grenzen](WIDGETS.md)

## Gaming und Performance

Passive lokale Windows-Abfragen für CPU, GPU und RAM. Die optionale Messung liest Present-Ereignisse über eine geprüfte Intel-Konsolenfassung. NexShell prüft die EXE mit SHA-256 und startet die Kopie aus einem eigenen temporären Verzeichnis ohne benachbarte Nutzerdateien. Beim Beenden entfernt es nur die eigene Kopie und das leere Verzeichnis. NexShell verändert keine Spieldateien, Treiber, Energieeinstellungen, Anti-Cheat-Schutzmechanismen oder Berechtigungen. Die Daten bleiben im Arbeitsspeicher. Designprofile, gewöhnliche Logs und Netzwerkübertragungen enthalten keine Zielprozesse oder Messverläufe. Bevorzugte ausführbare Namen und der gewählte PresentMon-Pfad liegen in lokalen Einstellungen. [Hardware-Monitoring](HARDWARE_MONITORING.md)

## Privacy und Streaming

Kamera startet ausschließlich lokal und ausdrücklich. Vorschau, Verlassen, Gerätewechsel, Sperre und Stopp folgen einem abbrechbaren Lifecycle. Keine Aufzeichnung und keine Schnittstelle zur Weitergabe von Frames. Kamera- und Screensharing-Aktivität fremder Apps bleibt unbekannt. OBS ist numerisches Loopback mit verpflichtendem Passwort und DPAPI für das aktuelle Konto. Öffentlicher Streamstart und Aufnahmestopp brauchen getrennte Bestätigung. Chatdaten werden als Plaintext gerendert. Autorisierte Tokens leben im Arbeitsspeicher, Requests nutzen fest zugelassene offizielle HTTPS- und WSS-Endpunkte und es gibt keinen Schreibpfad. [Datenschutz](PRIVACY.md) · [OBS](OBS_INTEGRATION.md) · [Chat](CHAT_INTEGRATIONS.md)

## Phone Connect und externe Dienste

Phase 7 konkretisiert die bisherige Netzwerkplanung. Die Anwendung verlangt eine verschlüsselte Verbindung, seit 0.29.0 im eigenen WLAN mit einem einmaligen Schlüssel aus dem QR-Code, und hält Daten, Pairing und Rechte lokal. Die Bedrohungen und verbleibenden Browsergrenzen sind im [Phone-Connect-Sicherheitsmodell](PHONE_CONNECT_SECURITY.md) dokumentiert.

- Ohne ausdrücklichen Start lauscht nichts im Netzwerk. Die Firewall-Regel entsteht nur über **Zugriff erlauben** und die Bestätigung durch Windows. Eine Phone-Connect-Sitzung wird ausdrücklich gestartet, ist auf die beabsichtigte lokale Schnittstelle begrenzt und zeigt Verbindungsstatus und Abbruch an. Die Abnahme mit echten Browsern auf Android und iOS bleibt Bedingung für eine stabile Freigabe.
- Die Kopplung verwendet ein kurzlebiges, einmaliges Geheimnis, separate Bestätigung am PC und anschließend widerrufbare Gerätesitzungen. Kopplungsversuche sind begrenzt. Sitzung beenden, Modul abschalten oder Prozess beenden widerruft Zugriffe und beendet den Listener.
- Dateioperationen bleiben auf ausdrücklich ausgewählte Freigaben und ein definiertes Ziel begrenzt. Server und UI prüfen Berechtigung je Aktion, Dateigrößen, Mengen, Zielpfade und Kollisionen. Abgebrochene Übertragungen geben temporäre Dateien und Ressourcen frei.
- Gerätesteuerung erlaubt nur fest definierte Medien- und Präsentationsaktionen für ein freigegebenes Ziel. Remote-Shell und beliebige Befehlsausführung sind ausgeschlossen. OBS, Wetter, Songtexte oder Chats erhalten eine eigene Aktivierung und geprüfte Datenquellen.

## Beta-Verteilung

Der Installer enthält ausschließlich den Release-Publish und Lizenzhinweise. Die Deinstallation löscht Benutzerdaten nur auf ausdrückliche Anforderung und anhand bekannter Ziele. Die Update-Suche ist manuell und öffnet eine fest begrenzte offizielle Release-Adresse. [Sicherheits-Audit](SECURITY_AUDIT.md) · [Updates](UPDATE_SYSTEM.md)

## Freigabekriterien

- Phase 1 braucht keine erhöhten Rechte, öffnet keine Netzwerk-Listener und kann auch nach Modulfehlern über den Infobereich beendet werden.
- Vor jeder Netzwerkfreigabe sind Zustimmung, Ablauf, Widerruf, Zugriffsschutz, Dateigrenzen und Beendigung auch bei Fehlern auf realen Geräten nachzuweisen. Das Produkt bleibt lokal benutzbar.
- Eine optionale Änderung an der Arbeitsfläche braucht einen getesteten Rückweg nach regulärem Stopp, abruptem Prozessende und Shell-Neustart. Ein möglicher Taskleisten-Ersatz setzt eine dokumentierte, sichere und reversible Strategie sowie ausdrückliche Freigabe voraus.
- Veröffentlichungsartefakte werden aus einem nachvollziehbaren Build erzeugt und signiert. Updates müssen Herkunft und Integrität vor dem Anwenden überprüfen.

[Architektur](ARCHITECTURE.md) · [Testplan](TESTING.md)
