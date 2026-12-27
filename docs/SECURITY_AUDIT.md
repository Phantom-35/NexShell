# Sicherheits-Audit der Beta

## 27. Dezember 2026 · Durchsicht für 0.33.6

Quelltext gelesen: Phone Connect, Netzwerk, Updates, Programmstarts, Installer, gespeicherte Daten, Repository-Verlauf. Kein kritischer Fund. Kein Angriff wurde an einem fremden Gerät nachgestellt.

| Fund | Einstufung | Lösung |
| --- | --- | --- |
| `explorer.exe` und `taskmgr.exe` ohne Pfad gestartet. Windows sucht dann auch im aktuellen Ordner, den Dateidialoge verstellen können | mittel | Voller Pfad aus dem Windows-Ordner |
| Fehlte bei einem Update die Signatur, blieb ein Download mit bloßer Prüfsumme aus derselben Quelle | niedrig | Ohne gültige Signatur nur noch die Release-Seite |
| Termin mit minütlicher Wiederholung seit 1970: gemessen 5,7 Sekunden Rechenzeit je Termin, bis zu 2000 Termine je Kalender | niedrig | Obergrenze für die Schritte des ganzen Kalenders |
| `.url` und ähnliche Dateien nennen ihr Symbol selbst, auch auf fremden Servern. Ob Windows es dort abholt, ist nicht geprüft | niedrig | Kein eigenes Symbol, Ordner mit festem Symbol |
| Ein Gerät im WLAN konnte alle 16 Verbindungen von Phone Connect belegen | niedrig | 12 je Gerät, 32 insgesamt. Fremde Netze werden vor dem Lesen abgewiesen |
| Scrollen vom Handy wirkte auf Dock und Menüleiste | niedrig | Gesperrt wie Klicks |

**Bleibt:** Wer das eigene WLAN aktiv umleitet, kann beim Scannen des QR-Codes die Kopplung übernehmen und hat dann die freigegebenen Rechte, seit 0.33.7 ohne Trackpad, das einen eigenen Klick am PC braucht. [Grenze](PHONE_CONNECT_SECURITY.md)

## Audit der Beta

Stand 2. Dezember 2026. Der Audit umfasst Quellstand und vorhandene kontrollierte Regressionen. Schweregrade beschreiben Folgen im vorgesehenen Standardbenutzer-Betrieb. Es ist kein allgemeiner Nachweis der Abwesenheit von Schwachstellen.

| Bereich | Schweregrad und Ergebnis |
| --- | --- |
| Externer PresentMon-Prozess | **Mittel, behoben.** Die bisher geprüfte Quelldatei wurde anschließend erneut über ihren Namen kopiert. Die Beta prüft SHA-256 und Größe der tatsächlich verwendeten Staging-Kopie und hält sie beim Launch offen. Windows-Zoneninformationen bleiben über den Dateikopierpfad erhalten. |
| Autostart und Deinstallation | **Niedrig, behoben.** Das Abschalten prüft den vollständigen zugehörigen Run-Befehl. Der Deinstaller entfernt nur einen Run-Wert, der auf seine eigene installierte EXE verweist. Eine explizite Profillöschung verwendet eine Dateiliste und überspringt Reparse-Verzeichnisse. |
| Phone Connect | **Mitigiert.** Ganzheitliche TLS-, Host-, Origin-, Sitzungs-, Berechtigungs- und Transfer-Prüfungen im Routenpfad und bei gesteuerten Aktionen. Vorhandenes TLS-Vertrauen war zum Prüfzeitpunkt erforderlich. Der WLAN-Weg seit 0.29.0 ist nicht Teil dieses Audits, siehe [Sicherheitsmodell](PHONE_CONNECT_SECURITY.md). Staging, Quoten und Veröffentlichung sind begrenzt. Dateien erhalten Windows-Zonenmarkierung. Klarere Fehler- und Bestätigungszustände im Settings Center. Reale Geräteabnahme bleibt offen. |
| Profil- und Clipboard-Daten | **Mitigiert.** Atomare Dateien, Schema- und Größengrenzen. Designprofile bleiben visuell typisiert. Die optionale Clipboard-Historie und OBS-Zugangsdaten verwenden DPAPI. Der Export enthält ausschließlich ausgewählte technische Felder. |
| Webcam, Mikrofon und OBS | **Mitigiert.** Kamera startet ausdrücklich lokal. Mikrofon ändert den Endpunkt-Mute. OBS akzeptiert ausschließlich Loopback mit Authentifizierung und einem begrenzten Satz Requests. Lokaler OBS-Schutz beruht weiter auf einem vertrauenswürdigen Windows-Konto. |
| Chat, Wetter und RTSS | **Mitigiert.** Externe Ziele sind fest begrenzt. Chat-Inhalte bleiben Text. Tokens werden nicht auf Datenträger gespeichert. RTSS verwendet Leserecht und begrenzte, PID-geprüfte Daten. Wetter startet nur auf Opt-in. |
| Updates und Verteilung | **Offene Freigabebedingung.** Beta-Hinweis erzeugt ausschließlich offizielle GitHub-Release-Links. Die Artefakte dieser Beta sind unsigniert. Signierte Setup- und Programmdateien mit Vertrauenskette und Zeitstempel sind vor öffentlicher stabiler Verteilung zu prüfen. |

Der Audit umfasste außerdem Zertifikatwahl, QR-Pairing, Subnetzwechsel, Dateiangebote, Out-of-Process-Fernsteuerung, Geheimnisgrenzen und Übertragungseinschränkungen. Bei der statischen Prüfung und den kontrollierten Tests wurde kein kritischer Befund bestätigt. NuGet meldete zum Prüfzeitpunkt keine bekannten Advisories für aufgelöste direkte oder transitive Pakete. [Threat Model](PHONE_CONNECT_SECURITY.md) · [Lizenzen](THIRD_PARTY_LICENSES.md) · [Tests](TESTING.md)
