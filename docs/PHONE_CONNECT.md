---
aliases:
  - Phone Connect
  - Phase 7
---

# Phone Connect · Phase 7

**Stand 2026-12-02.** 0.7.0 ergänzt die Dynamic Island um einen lokalen HTTPS-Dienst mit kurzlebiger Kopplung, Dateiablage und getrennten Sitzungserlaubnissen. Die Smartphone-Oberfläche besteht aus eingebettetem HTML, CSS und JavaScript. Safe Areas, Systemdesign, reduzierte Bewegung, Touch-Ziele, Deutsch und Englisch sind vorgesehen.

## Beta-Hinweis

Der Netzwerk-Scanner gibt Betriebssystemfehler im Settings Center aus. Zum Löschen gespeicherter Verbindungsdaten ist eine separate Bestätigung nötig. Ein HTTPS-Name und das dazu passende, auf dem Mobilgerät bereits vertrauenswürdige Zertifikat bleiben erforderlich. Lokale Namensauflösung allein kann das Browservertrauen nicht herstellen. [Sicherheitsaudit](SECURITY_AUDIT.md)

## Einrichtung und Bedienung

1. Im **Settings Center → Produktivität → Phone Connect** das Modul aktivieren. Optional den Empfangsordner und die angebotenen Fernsteuerungsfunktionen einstellen.
2. Unter **HTTPS und Netzwerk** eine von Windows als privat erkannte Ethernet- oder WLAN-IPv4-Adresse wählen. Einen dazu passenden HTTPS-Namen oder die IP im Subject Alternative Name (SAN) und den Fingerabdruck des Serverzertifikats hinterlegen. Das Zertifikat samt privatem Schlüssel muss bereits in `CurrentUser\My` vorhanden sein. Das Telefon muss der Zertifikatskette regulär vertrauen. Bei einem DNS-Namen muss die lokale Namensauflösung auf PC und Telefon auf die gewählte IPv4-Adresse zeigen. Browserwarnungen beenden den Verbindungsversuch.
3. In der Island **Telefon → QR-Code erzeugen** wählen. Das Telefon scannt den Code und sendet eine Anfrage. Beide Geräte zeigen einen sechsstelligen Vergleichscode. Mit **Gerät bestätigen** wird die Sitzung freigegeben. Sie startet ohne Funktionsrechte.
4. Rechte für Empfangen, Senden, Medien, Trackpad und PowerPoint-Folien einzeln einschalten. **Verbindung trennen** beendet alle Rechte und Freigaben. Die Einstellung **Phone-Verbindungsdaten löschen** setzt auch die lokale Konfiguration zurück. Bereits ausdrücklich angenommene Dateien bleiben als Nutzerdaten erhalten.

Der Standardport ist TCP 56831. Windows kann eine eingehende Freigabe erfordern. In einer verwalteten Umgebung kann eine vorhandene Regel auf NexShell.exe, diesen Port, das private Profil und das lokale Subnetz eingeschränkt sein. NexShell verändert Firewall, Netzwerkprofile oder Router nicht. Der Listener ist beim App-Start und beim bloßen Aktivieren aus. Er startet erst mit dem lokalen QR-Aufruf und endet bei Sitzungsablauf, Widerruf, Netzwechsel, Sperren, Standby, Deaktivierung und Beenden. Ein erneuter QR-Aufruf nach Verbindungsende ist eine neue Sitzung.

## Dateien und File Shelf

Mobil werden ausdrücklich ausgewählte Browserdateien, Bilder und Videos sequenziell an NexShell gesendet. Der Browser zeigt den Upload-Fortschritt und kann die aktive Datei abbrechen. Die Island zeigt wartende, laufende, fehlgeschlagene, abgebrochene und abgeschlossene Übertragungen. Empfangene Daten warten in der isolierten Ablage. Erst **Annehmen und speichern** erstellt eine Datei im gewählten lokalen Ordner. **Ablehnen** verwirft die Staging-Datei. Der Standard ist Windows **Dokumente**, sofern der bekannte Ordner lokal und regulär ist. Dateien werden mit Windows-Zonenmarkierung gespeichert und mit freiem Namen veröffentlicht. Bei aktiviertem File Shelf fügt NexShell die gespeicherte Referenz hinzu.

Für die umgekehrte Richtung aus dem File Shelf gezielt eine oder mehrere Dateien in der Phone-Connect-Ansicht anbieten. Die Auswahl wird einzeln bestätigt, und nur die laufende Sitzung erhält ein Angebot. Im Telefonbrowser wird der Download vorbereitet und anschließend mit **Datei speichern** ausgelöst. Die Browser-App übergibt die Datei als Attachment an den Browser. Verzeichnisse, Netzwerkpfade und Reparse Points sind ausgeschlossen. Die Serveranzeige bezieht sich bei Downloads auf gesendete Bytes. Die endgültige Speicherung durch Safari oder Chrome kann der Server nicht feststellen. Unterbrochene Transfers werden neu begonnen.

Die Vorgabe für einzelne Dateien liegt bei 128 MiB und ist zwischen 8 und 256 MiB einstellbar. Höchstens zwei Netzwerktransfers laufen gleichzeitig. Bis zu zwölf aktive Angebote und wartende Dateien teilen sich je Richtung den doppelten Einzeldateibetrag. Ein einzelner Transfer hat drei Minuten Zeit. Wartende Einträge laufen nach fünf Minuten ab. Freigegebene Ausgangsdateien bleiben bis Abruf oder Abbruch mit einem lesenden Handle geöffnet, damit der Inhalt zwischen Auswahl und Abruf stabil bleibt.

## Fernsteuerung und Windows-Grenzen

| Funktion | Implementierter Pfad |
| --- | --- |
| Medien | Bestehende ausgewählte GSMTC-Sitzung. Titel, Interpret, Album, Quelle, Play/Pause, Vor/Zurück und unterstütztes Seeking. JPEG- und PNG-Cover im Arbeitsspeicher. |
| Trackpad | Relative Bewegung, Links/Rechts/Doppelklick und Scrollen. Touch-Bewegungen werden gebündelt. Die Empfindlichkeit ist mobil einstellbar. |
| Präsentation | Eine lokal ausgewählte, bereits laufende Microsoft-PowerPoint-Bildschirmpräsentation im Vordergrund. Vor, zurück und beenden. Im Folieneditor startet der Nutzer die Präsentation am PC. Für diese Auswahl bei Bedarf die automatische Island-Ausblendung bei Vollbild im Settings Center vorübergehend ausschalten. |

Der Windows-Eingabeadapter benötigt die entsperrte lokale Konsolensitzung, den Standard-Eingabedesktop und passende Windows-Integrität. PowerPoint-Befehle prüfen jedes Mal Prozess, Fensterklasse, Vordergrund sowie Modifikatortasten. Die Freigabe für Maus oder Folien hält einen kompakten Verbindungsindikator auch während der normalen Vollbilderkennung sichtbar. Datei-Drops, Notizeditor und bestehende Systemhinweise behalten ihre Priorität. Im exklusiven oder geschützten Desktop gelten die Grenzen von Windows. [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) · [PowerPoint-Tastenkürzel](https://support.microsoft.com/en-us/accessibility/powerpoint/use-keyboard-shortcuts-to-deliver-powerpoint-presentations)

## Architekturentscheidung vom 2. Dezember 2026

Kestrel bedient eine lokale, kurzlebige TLS-Sitzung mit HTTP-Anfragen und begrenztem Polling. Browser-Uploads streamen über XMLHttpRequest. Ein Attachment streamt direkt zum Browser. WebSocket oder SignalR wären für diese Phase zusätzliche Verbindungszustände und Origin-Prüfpfade. QRCoder rendert lokal in denselben WPF-Host. Schema 8 ergänzt Phone-Optionen. Ein bestehender Ausführungsstand kann über den selbstenthaltenden Windows-x64-Publish ausgeliefert werden, der die Laufzeiten mitliefert. Für lokalen Framework-abhängigen Betrieb werden .NET 10 Desktop und ASP.NET Core benötigt. [Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel?view=aspnetcore-10.0) · [QRCoder](https://www.nuget.org/packages/QRCoder/1.9.0) · [.NET-Publish](https://learn.microsoft.com/en-us/dotnet/core/deploying/)

Der QR-Code stellt keine Vertrauensbeziehung für TLS her. Eine standardmäßig vertrauenswürdige Lösung für beliebige private IPs ohne vorhandene lokale Infrastruktur liegt nicht vor. Ein verwaltetes Zertifikat oder ein regulär vertrauenswürdiger DNS-Name mit lokaler Namensauflösung ist Voraussetzung. Hersteller- und Browserabnahme stehen getrennt im Testbericht. [Apple-Zertifikatsvertrauen](https://support.apple.com/en-ie/102390) · [Threat Model](PHONE_CONNECT_SECURITY.md) · [Tests und Messungen](TESTING.md)
