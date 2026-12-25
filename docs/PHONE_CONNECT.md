---
aliases:
  - Phone Connect
  - Phase 7
---

# Phone Connect · Phase 7

**Stand 2026-12-25.** 0.7.0 ergänzt die Dynamic Island um einen lokalen HTTPS-Dienst mit kurzlebiger Kopplung, Dateiablage und getrennten Sitzungserlaubnissen. Die Smartphone-Oberfläche besteht aus eingebettetem HTML, CSS und JavaScript. Safe Areas, Systemdesign, reduzierte Bewegung, Touch-Ziele, Deutsch und Englisch sind vorgesehen.

## Einrichtung über Tailscale (Standard seit 0.19.0)

1. Tailscale auf PC und Handy installieren und mit demselben Konto anmelden. Einmalig in der Tailscale-Verwaltung unter **DNS** auf **Enable HTTPS** klicken. NexShell nennt den fehlenden Schritt und öffnet die passende Seite.
2. In der Island **Phone Connect → QR-Code erzeugen**, mit dem Handy scannen, den sechsstelligen Code vergleichen und **Gerät bestätigen**.

Mit der Bestätigung erhält das Handy die in den Einstellungen eingeschalteten Rechte. Die Island zählt sie direkt über dem Knopf auf. PowerPoint-Folien bleiben ein eigener Schritt, weil dafür eine laufende Präsentation nötig ist. Dateien vom bestätigten Handy landen ohne weitere Rückfrage im Empfangsordner. Jedes Recht lässt sich in der Sitzung abschalten.

NexShell wählt den lokalen Port selbst und lauscht nur auf `127.0.0.1`. `tailscale serve` läuft als Kindprozess im Vordergrundmodus und nimmt 443, 8443 oder 10443, je nachdem, was frei ist. Bestehende Freigaben bleiben unberührt. Die Freigabe endet mit der Sitzung, auch bei einem Absturz von NexShell. [Tailscale Serve](https://tailscale.com/kb/1312/serve)

Beim ersten HTTPS-Aufruf stellt Tailscale ein öffentliches Zertifikat aus. Der Rechnername samt Tailnet-Name steht danach im öffentlichen Zertifikatsverzeichnis. Inhalte und Zugriff sind davon nicht betroffen. [HTTPS bei Tailscale](https://tailscale.com/kb/1153/enabling-https)

## Eigenes Zertifikat ohne Tailscale

1. Unter **Einstellungen → Module → Phone Connect → Ohne Tailscale: eigenes Zertifikat** eine private IPv4-Adresse, den passenden HTTPS-Namen und den Fingerabdruck des Zertifikats hinterlegen. Das Zertifikat samt privatem Schlüssel liegt in `CurrentUser\My`, und das Telefon vertraut der Kette regulär. Browserwarnungen beenden den Verbindungsversuch.
2. Koppeln wie oben. Empfangene Dateien warten auf diesem Weg auf **Annehmen und speichern**.

Der Standardport ist hier TCP 56831. NexShell verändert Firewall, Netzwerkprofile oder Router nicht. Auf beiden Wegen startet der Dienst erst mit dem QR-Code und endet bei Sitzungsablauf, Widerruf, Sperren, Standby, Deaktivierung und Beenden. Mit eigenem Zertifikat beendet ihn auch ein Netzwechsel. **Phone-Verbindungsdaten löschen** setzt die lokale Konfiguration zurück. Gespeicherte Dateien bleiben erhalten. [Sicherheitsaudit](SECURITY_AUDIT.md)

## Dateien und File Shelf

Mobil werden ausdrücklich ausgewählte Browserdateien, Bilder und Videos sequenziell an NexShell gesendet. Der Browser zeigt den Upload-Fortschritt und kann die aktive Datei abbrechen. Die Island zeigt wartende, laufende, fehlgeschlagene, abgebrochene und abgeschlossene Übertragungen. Empfangene Daten warten in der isolierten Ablage. Über Tailscale speichert NexShell sie nach der Bestätigung des Geräts selbst. Mit eigenem Zertifikat erstellt erst **Annehmen und speichern** eine Datei im gewählten lokalen Ordner. **Ablehnen** verwirft die Staging-Datei. Der Standard ist Windows **Dokumente**, sofern der bekannte Ordner lokal und regulär ist. Dateien werden mit Windows-Zonenmarkierung gespeichert und mit freiem Namen veröffentlicht. Bei aktiviertem File Shelf fügt NexShell die gespeicherte Referenz hinzu.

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

Der QR-Code stellt keine Vertrauensbeziehung für TLS her. Eine standardmäßig vertrauenswürdige Lösung für beliebige private IPs ohne vorhandene lokale Infrastruktur liegt nicht vor. Ein verwaltetes Zertifikat oder ein regulär vertrauenswürdiger DNS-Name mit lokaler Namensauflösung ist Voraussetzung. 

**Ergänzung vom 25. Dezember 2026.** Der eigene Zertifikatsweg war für den Alltag zu aufwendig. Tailscale liefert Namen, vertrauenswürdiges TLS und die Identität des Geräts, ohne neuen Dienst von NexShell. Verworfen: selbst signiertes Zertifikat (Browserwarnung), reines HTTP im Tailnet (kein sicherer Kontext, Sitzungscookie nicht nutzbar) und ein eigener Vermittlungsserver (Kosten, Daten Dritter). Neu bewerten, wenn Tailscale Serve seine Bedingungen ändert oder ein kostenloser Weg ohne Zusatzprogramm entsteht.

Hersteller- und Browserabnahme stehen getrennt im Testbericht. [Apple-Zertifikatsvertrauen](https://support.apple.com/en-ie/102390) · [Threat Model](PHONE_CONNECT_SECURITY.md) · [Tests und Messungen](TESTING.md)
