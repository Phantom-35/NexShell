# Manuelle Abnahme für Beta 0.10.0

Nur neutrale Daten und autorisierte Geräte verwenden. Windows-Designeinstellungen, Audio-Pegel und Taskleiste unverändert lassen. Ergebnisse als praktisch, simuliert, automatisiert, offen oder fehlerhaft eintragen.

| Bereich | Prüfschritt und Erfolgskriterium | Status |
| --- | --- | --- |
| Installation und Entfernung | Nutzer-Setup, Startmenü, optional Desktop-Link, Version, Update bei bestehendem Profil, normaler Stopp, Apps-Liste, Deinstallation und Beibehaltung der Daten. | Isoliertes Setup einschließlich Upgrade, Downgrade-Schutz und Entfernen mit Datenerhalt praktisch bestanden. Interaktive Datenlöschung und Anmeldung offen. [Tests](TESTING.md) |
| Erststart und Explorer | Willkommen schließen und Start wiederholen. Island und Dock liegen über dem realen Desktop. Explorer-Taskleiste, Icons und Hintergrund bleiben erhalten. | Vergleichslauf und QA; Explorer-Neustart separat offen. |
| Smart Dock und Dynamic Island | Hover in beide Richtungen, App-Start, Fenstergruppen, minimieren und wiederherstellen, Pins, Overflow, Auto-Hide, DWM-Vorschauen, gleichzeitige Medien und Fokus-Timer. | Modell- und bisherige Desktop-Nachweise vorhanden. DWM-Kompatibilitätsmatrix und persönliche Sichtabnahme offen. |
| Anzeige | Monitore bei 100–200 %, negative Position, gemischte DPI, Hotplug, Hauptmonitorwechsel, anderes Wallpaper, Diashow oder Spotlight. | Geometrie automatisiert, reales Misch-DPI, Hotplug und Spotlight offen. |
| Vollbild | Randloses Vollbild, exklusiver Modus, Alt-Tab, Gaming und bestehende Taskleiste. | Randlos in Phase 8 praktisch. Exklusiv und vollständige Alt-Tab-Matrix offen. |
| Windows-Lifecycle | Autostart bei Anmeldung, Standby, Sperre, Wiederaufnahme und Explorer-Neustart. | Geordneter Prozessstopp und Einzelinstanz prüfbar. Echte Sitzungsläufe offen. |
| Barrierefreiheit | Deutsch und Englisch, Tastatur, reduzierte Bewegung, Narrator, Kontrastdesigns und Textskalierung. | Textkatalog und UI Automation geprüft. Narrator und Kontrastdesigns offen. |
| Medien und Geräte | Spotify, Notebook-Akku, interne Helligkeit, Bluetooth-Akkustand, Mikrofon-Mute und Webcam-Stopp. | Passendes Gerät bzw. autorisierte Sitzung erforderlich. |
| Phone Connect | iPhone/Safari und Android/Chrome, TLS, Pairing, Transfer in beide Richtungen, Widerruf, PowerPoint. | Loopback automatisiert. Smartphone und PowerPoint offen. |
| Gaming | PresentMon live, RTSS-Spiel, Frame Generation und CPU/GPU-Last im Spiel. | Referenz-Replay und Provider-Modelle geprüft. Reale ETW-/RTSS-Sitzung offen. |
| Streaming | Neutrale OBS-Aufnahme, Szenen und Audio. Twitch und YouTube mit eigenen erlaubten lesenden Tokens. | OBS-Loopback simuliert. Echte OBS-Installation und autorisierte Konten offen. |

[Build und Tests](TESTING.md) · [Endnutzer-Anleitung](USER_GUIDE.md)
