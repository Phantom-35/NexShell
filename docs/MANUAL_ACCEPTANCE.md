# Manuelle Abnahme für Beta 0.10.0 und UX-Vorschau 0.10.1

Nur neutrale Daten und autorisierte Geräte verwenden. Windows-Designeinstellungen, Audio-Pegel und Taskleiste unverändert lassen. Ergebnisse als praktisch, simuliert, automatisiert, offen oder fehlerhaft eintragen.

| Bereich | Prüfschritt und Erfolgskriterium | Status |
| --- | --- | --- |
| Installation und Entfernung | Nutzer-Setup, Startmenü, optional Desktop-Link, Version, Update bei bestehendem Profil, normaler Stopp, Apps-Liste, Deinstallation und Beibehaltung der Daten. | Isoliertes Setup einschließlich Upgrade, Downgrade-Schutz und Entfernen mit Datenerhalt praktisch bestanden. Interaktive Datenlöschung und Anmeldung offen. [Tests](TESTING.md) |
| Erststart und Explorer | Willkommen schließen und Start wiederholen. Island und Dock liegen über dem realen Desktop. Explorer-Taskleiste, Icons und Hintergrund bleiben erhalten. | Vergleichslauf und QA; Explorer-Neustart separat offen. |
| Smart Dock und Dynamic Island | Hover in beide Richtungen, App-Start, Fenstergruppen, minimieren und wiederherstellen, Pins, Overflow, Auto-Hide, integrierte Fenstertitel, gleichzeitige Medien und Fokus-Timer. | Modell- und bisherige Desktop-Nachweise vorhanden. Persönliche Sichtabnahme von 0.10.1 bleibt offen. |
| Anzeige | Monitore bei 100–200 %, negative Position, gemischte DPI, Hotplug, Hauptmonitorwechsel, anderes Wallpaper, Diashow oder Spotlight. | Geometrie automatisiert, reales Misch-DPI, Hotplug und Spotlight offen. |
| Vollbild | Randloses Vollbild, exklusiver Modus, Alt-Tab, Gaming und bestehende Taskleiste. | Randlos in Phase 8 praktisch. Exklusiv und vollständige Alt-Tab-Matrix offen. |
| Windows-Lifecycle | Autostart bei Anmeldung, Standby, Sperre, Wiederaufnahme und Explorer-Neustart. | Geordneter Prozessstopp und Einzelinstanz prüfbar. Echte Sitzungsläufe offen. |
| Barrierefreiheit | Deutsch und Englisch, Tastatur, reduzierte Bewegung, Narrator, Kontrastdesigns und Textskalierung. | Textkatalog und UI Automation geprüft. Narrator und Kontrastdesigns offen. |
| Medien und Geräte | Spotify, Notebook-Akku, interne Helligkeit, Bluetooth-Akkustand, Mikrofon-Mute und Webcam-Stopp. | Passendes Gerät bzw. autorisierte Sitzung erforderlich. |
| Phone Connect | iPhone/Safari und Android/Chrome im WLAN und über Tailscale, Firewall-Schritt, Pairing, Transfer in beide Richtungen, Widerruf, PowerPoint. | Loopback und Desktop-Edge automatisiert. Smartphone, Firewall-Schritt und PowerPoint offen. |
| Gaming | PresentMon live, RTSS-Spiel, Frame Generation und CPU/GPU-Last im Spiel. | Referenz-Replay und Provider-Modelle geprüft. Reale ETW-/RTSS-Sitzung offen. |
| Streaming | Neutrale OBS-Aufnahme, Szenen und Audio. Twitch und YouTube mit eigenen erlaubten lesenden Tokens. | OBS-Loopback simuliert. Echte OBS-Installation und autorisierte Konten offen. |

[Build und Tests](TESTING.md) · [Endnutzer-Anleitung](USER_GUIDE.md)

## 0.10.1 · Visuelle Prüfung

- Settings Center in Hell und Dunkel auf echtem Windows-Hintergrund prüfen. Suche, **Erweitert**, Toggle-Animation, Tastaturfokus, hohe Textgröße und reduzierte Bewegung nachstellen.
- Direkt zwischen Medien, Dateiablage, Zwischenablage, Notizeditor, Kalender und Weltuhr wechseln. Einen neutralen Clipboard-Eintrag im isolierten Profil kopieren. Bestätigungen, Dateidrops, Kopplung und Fokusverlust prüfen.
- Zwei neutrale Fenster derselben App öffnen. Einzelklick, Minimieren, Wiederherstellen, Gruppenliste, App-Suche, Pin-Überlauf und Hover auf zusätzliche HWNDs, Taskleisten- und Alt-Tab-Einträge prüfen.
- Schnellsteuerung auf Audio-, Verbindungs- und Anzeigeseite prüfen. Audio-Schreibtest und Notebook-Helligkeit mit passender isolierter Hardware und Wiederherstellung verifizieren.
- Neutrale Screenshots auf dem echten Desktop aufnehmen. Vor Weitergabe Fensterinhalte und identifizierende Details prüfen. [UX-Polish-Bericht](UX_POLISH.md)
