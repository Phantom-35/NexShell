# Sicherheits-Audit der Beta

Stand 2. Dezember 2026. Der Audit umfasst Quellstand und vorhandene kontrollierte Regressionen. Schweregrade beschreiben Folgen im vorgesehenen Standardbenutzer-Betrieb. Es ist kein allgemeiner Nachweis der Abwesenheit von Schwachstellen.

| Bereich | Schweregrad und Ergebnis |
| --- | --- |
| Externer PresentMon-Prozess | **Mittel, behoben.** Die bisher geprüfte Quelldatei wurde anschließend erneut über ihren Namen kopiert. Die Beta prüft SHA-256 und Größe der tatsächlich verwendeten Staging-Kopie und hält sie beim Launch offen. Windows-Zoneninformationen bleiben über den Dateikopierpfad erhalten. |
| Autostart und Deinstallation | **Niedrig, behoben.** Das Abschalten prüft den vollständigen zugehörigen Run-Befehl. Der Deinstaller entfernt nur einen Run-Wert, der auf seine eigene installierte EXE verweist. Eine explizite Profillöschung verwendet eine Dateiliste und überspringt Reparse-Verzeichnisse. |
| Phone Connect | **Mitigiert.** Ganzheitliche TLS-, Host-, Origin-, Sitzungs-, Berechtigungs- und Transfer-Prüfungen im Routenpfad und bei gesteuerten Aktionen. Vorhandenes TLS-Vertrauen bleibt erforderlich. Staging, Quoten und Veröffentlichung sind begrenzt. Dateien erhalten Windows-Zonenmarkierung. Klarere Fehler- und Bestätigungszustände im Settings Center. Reale Geräteabnahme bleibt offen. |
| Profil- und Clipboard-Daten | **Mitigiert.** Atomare Dateien, Schema- und Größengrenzen. Designprofile bleiben visuell typisiert. Die optionale Clipboard-Historie und OBS-Zugangsdaten verwenden DPAPI. Der Export enthält ausschließlich ausgewählte technische Felder. |
| Webcam, Mikrofon und OBS | **Mitigiert.** Kamera startet ausdrücklich lokal. Mikrofon ändert den Endpunkt-Mute. OBS akzeptiert ausschließlich Loopback mit Authentifizierung und einem begrenzten Satz Requests. Lokaler OBS-Schutz beruht weiter auf einem vertrauenswürdigen Windows-Konto. |
| Chat, Wetter und RTSS | **Mitigiert.** Externe Ziele sind fest begrenzt. Chat-Inhalte bleiben Text. Tokens werden nicht auf Datenträger gespeichert. RTSS verwendet Leserecht und begrenzte, PID-geprüfte Daten. Wetter startet nur auf Opt-in. |
| Updates und Verteilung | **Offene Freigabebedingung.** Beta-Hinweis erzeugt ausschließlich offizielle GitHub-Release-Links. Die Artefakte dieser Beta sind unsigniert. Signierte Setup- und Programmdateien mit Vertrauenskette und Zeitstempel sind vor öffentlicher stabiler Verteilung zu prüfen. |

Der Audit umfasste außerdem Zertifikatwahl, QR-Pairing, Subnetzwechsel, Dateiangebote, Out-of-Process-Fernsteuerung, Geheimnisgrenzen und Übertragungseinschränkungen. Bei der statischen Prüfung und den kontrollierten Tests wurde kein kritischer Befund bestätigt. NuGet meldete zum Prüfzeitpunkt keine bekannten Advisories für aufgelöste direkte oder transitive Pakete. [Threat Model](PHONE_CONNECT_SECURITY.md) · [Lizenzen](THIRD_PARTY_LICENSES.md) · [Tests](TESTING.md)
