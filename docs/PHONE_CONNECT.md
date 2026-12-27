---
aliases:
  - Phone Connect
  - Phase 7
---

# Phone Connect · Phase 7

**Stand 2026-12-26.** 0.7.0 ergänzt die Dynamic Island um einen lokalen Dienst mit kurzlebiger Kopplung, Dateiablage und getrennten Sitzungserlaubnissen. Die Smartphone-Oberfläche besteht aus eingebettetem HTML, CSS und JavaScript. Safe Areas, Systemdesign, reduzierte Bewegung, Touch-Ziele, Deutsch und Englisch sind vorgesehen.

## Im eigenen WLAN (Standard seit 0.29.0)

1. In der Island **Phone Connect → QR-Code erzeugen**. Beim ersten Mal steht dort stattdessen **Zugriff erlauben**. Der Knopf öffnet die Windows-Abfrage und erzeugt danach den QR-Code von selbst.
2. Mit der Handykamera scannen, den sechsstelligen Code vergleichen und am PC **Gerät bestätigen**.

PC und Handy müssen im selben Netz sein, der PC darf am Kabel hängen. Es braucht kein Konto, keine App und keine Einstellung am Handy. Der Browser zeigt „Nicht sicher“ in der Adresszeile, weil die Seite selbst ohne Zertifikat lädt. Die Daten sind trotzdem verschlüsselt, siehe [Sicherheitsmodell](PHONE_CONNECT_SECURITY.md#im-eigenen-wlan-seit-0290). Rechte, Dateien und Sitzungsende verhalten sich wie bei Tailscale. Ein Gast-WLAN trennt Geräte oft voneinander, dort kommt keine Verbindung zustande.

**Firewall.** Windows lässt ohne Regel kein Gerät zu einem Programm durch. NexShell liest die vorhandenen Regeln und öffnet erst einen Port, wenn eine passende da ist. **Zugriff erlauben** startet `netsh` mit der Windows-Bestätigung, entfernt alte eingehende Regeln genau dieser `NexShell.exe` und legt eine neue an: eingehendes TCP, nur dieses Programm, nur Geräte im selben Subnetz. Das Netzwerkprofil bleibt unverändert. Die Regel „NexShell Phone Connect“ bleibt nach einer Deinstallation stehen, weil der Deinstaller ohne Administratorrechte läuft. Sie lässt sich in der Windows-Firewall löschen. [netsh advfirewall](https://learn.microsoft.com/en-us/troubleshoot/windows-server/networking/netsh-advfirewall-firewall-control-firewall-behavior)

**Netz.** NexShell nimmt das Kabel- oder WLAN-Netz mit Router und lässt den Port von Windows wählen. Ob Windows das Netz „Privat“ oder „Öffentlich“ nennt, spielt keine Rolle: Windows 11 führt neue Heimnetze zuerst als öffentlich. Die Island weist darauf hin, das nur im eigenen Netz zu nutzen. Ein Netzwechsel beendet die Sitzung.

## Von unterwegs über Tailscale

1. Tailscale auf PC und Handy installieren und mit demselben Konto anmelden. Einmalig in der Tailscale-Verwaltung unter **DNS** auf **Enable HTTPS** klicken. NexShell nennt den fehlenden Schritt und öffnet die passende Seite.
2. In der Island **Phone Connect → Von unterwegs mit Tailscale**. Der Knopf erscheint, wenn Tailscale installiert ist. Mit dem Handy scannen, den sechsstelligen Code vergleichen und **Gerät bestätigen**.

Mit der Bestätigung erhält das Handy die in den Einstellungen eingeschalteten Rechte. Die Island zählt sie direkt über dem Knopf auf. PowerPoint-Folien bleiben ein eigener Schritt, weil dafür eine laufende Präsentation nötig ist. Im eigenen WLAN kommt das Trackpad erst mit **Trackpad freigeben** am PC dazu, über Tailscale sofort. Dateien vom bestätigten Handy landen ohne weitere Rückfrage im Empfangsordner. Jedes Recht lässt sich in der Sitzung abschalten.

NexShell wählt den lokalen Port selbst und lauscht nur auf `127.0.0.1`. `tailscale serve` läuft als Kindprozess im Vordergrundmodus und nimmt 443, 8443 oder 10443, je nachdem, was frei ist. Bestehende Freigaben bleiben unberührt. Die Freigabe endet mit der Sitzung, auch bei einem Absturz von NexShell. [Tailscale Serve](https://tailscale.com/kb/1312/serve)

Beim ersten HTTPS-Aufruf stellt Tailscale ein öffentliches Zertifikat aus. Der Rechnername samt Tailnet-Name steht danach im öffentlichen Zertifikatsverzeichnis. Inhalte und Zugriff sind davon nicht betroffen. [HTTPS bei Tailscale](https://tailscale.com/kb/1153/enabling-https)

## Eigenes Zertifikat

1. Unter **Einstellungen → Module → Phone Connect → Eigenes Zertifikat verwenden** eine private IPv4-Adresse, den passenden HTTPS-Namen und den Fingerabdruck des Zertifikats hinterlegen. Das Zertifikat samt privatem Schlüssel liegt in `CurrentUser\My`, und das Telefon vertraut der Kette regulär. Browserwarnungen beenden den Verbindungsversuch.
2. Koppeln wie oben, dieser Weg hat dann Vorrang. Empfangene Dateien warten auf diesem Weg auf **Annehmen und speichern**.

Der Standardport ist hier TCP 56831. Auf diesem Weg verändert NexShell die Firewall nicht. Auf allen Wegen startet der Dienst erst mit dem QR-Code und endet bei Sitzungsablauf, Widerruf, Sperren, Standby, Deaktivierung und Beenden. Im WLAN und mit eigenem Zertifikat beendet ihn auch ein Netzwechsel. **Phone-Verbindungsdaten löschen** setzt die lokale Konfiguration zurück. Gespeicherte Dateien bleiben erhalten. [Sicherheitsaudit](SECURITY_AUDIT.md)

## Dateien und File Shelf

Mobil werden ausdrücklich ausgewählte Browserdateien, Bilder und Videos sequenziell an NexShell gesendet. Der Browser zeigt den Upload-Fortschritt und kann die aktive Datei abbrechen. Die Island zeigt wartende, laufende, fehlgeschlagene, abgebrochene und abgeschlossene Übertragungen. Empfangene Daten warten in der isolierten Ablage. Im WLAN und über Tailscale speichert NexShell sie nach der Bestätigung des Geräts selbst. Mit eigenem Zertifikat erstellt erst **Annehmen und speichern** eine Datei im gewählten lokalen Ordner. **Ablehnen** verwirft die Staging-Datei. Der Standard ist Windows **Dokumente**, sofern der bekannte Ordner lokal und regulär ist. Dateien werden mit Windows-Zonenmarkierung gespeichert und mit freiem Namen veröffentlicht. Bei aktiviertem File Shelf fügt NexShell die gespeicherte Referenz hinzu.

Für die umgekehrte Richtung aus dem File Shelf gezielt eine oder mehrere Dateien in der Phone-Connect-Ansicht anbieten. Die Auswahl wird einzeln bestätigt, und nur die laufende Sitzung erhält ein Angebot. Im Telefonbrowser wird der Download vorbereitet und anschließend mit **Datei speichern** ausgelöst. Die Browser-App übergibt die Datei als Attachment an den Browser. Verzeichnisse, Netzwerkpfade und Reparse Points sind ausgeschlossen. Die Serveranzeige bezieht sich bei Downloads auf gesendete Bytes. Die endgültige Speicherung durch Safari oder Chrome kann der Server nicht feststellen. Unterbrochene Transfers werden neu begonnen.

Die Vorgabe für einzelne Dateien liegt bei 128 MiB und ist zwischen 8 und 256 MiB einstellbar. Höchstens zwei Netzwerktransfers laufen gleichzeitig. Bis zu zwölf aktive Angebote und wartende Dateien teilen sich je Richtung den doppelten Einzeldateibetrag. Ein einzelner Transfer hat drei Minuten Zeit. Wartende Einträge laufen nach fünf Minuten ab. Freigegebene Ausgangsdateien bleiben bis Abruf oder Abbruch mit einem lesenden Handle geöffnet, damit der Inhalt zwischen Auswahl und Abruf stabil bleibt.

## Fernsteuerung und Windows-Grenzen

| Funktion | Implementierter Pfad |
| --- | --- |
| Medien | Bestehende ausgewählte GSMTC-Sitzung. Titel, Interpret, Album, Quelle, Play/Pause, Vor/Zurück und unterstütztes Seeking. JPEG- und PNG-Cover im Arbeitsspeicher. |
| Trackpad | Gesten wie am MacBook: ein Finger bewegt, Tippen klickt, mit zwei Fingern tippen ist der Rechtsklick, zwei Finger scrollen in beide Richtungen mit Nachlauf, zweimal tippen und halten zieht. Drei Finger nach oben öffnen die Aufgabenansicht, quer wechseln sie den virtuellen Desktop. Langsame Bewegung ist fein, schnelle weit, das Tempo ist am Handy einstellbar. |
| Präsentation | Eine lokal ausgewählte, bereits laufende Microsoft-PowerPoint-Bildschirmpräsentation im Vordergrund. Vor, zurück und beenden. Im Folieneditor startet der Nutzer die Präsentation am PC. Für diese Auswahl bei Bedarf die automatische Island-Ausblendung bei Vollbild im Settings Center vorübergehend ausschalten. |

Der Windows-Eingabeadapter benötigt die entsperrte lokale Konsolensitzung, den Standard-Eingabedesktop und passende Windows-Integrität. PowerPoint-Befehle prüfen jedes Mal Prozess, Fensterklasse, Vordergrund sowie Modifikatortasten. Die Freigabe für Maus oder Folien hält einen kompakten Verbindungsindikator auch während der normalen Vollbilderkennung sichtbar. Datei-Drops, Notizeditor und bestehende Systemhinweise behalten ihre Priorität. Im exklusiven oder geschützten Desktop gelten die Grenzen von Windows. [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) · [PowerPoint-Tastenkürzel](https://support.microsoft.com/en-us/accessibility/powerpoint/use-keyboard-shortcuts-to-deliver-powerpoint-presentations)

## Trackpad · Entscheidung vom 26. Dezember 2026

Ben: „Phone Connect, das mit dem Trackpad funktioniert auch nicht so gut.“

**Ursachen im Stand 0.29.0.** Die Seite schickte höchstens eine Anfrage, wartete dafür 34 ms und dann die Antwort ab. Was sich währenddessen bewegte, blieb bis zur nächsten Berührung liegen oder ging verloren, weil jedes Paket bei 120 Pixeln abgeschnitten wurde. Der PC rundete jedes Paket auf ganze Pixel, Windows legte seine eigene Beschleunigung darüber, und jede Bewegung wartete auf den Oberflächen-Thread. Tippen klickte nicht.

**Jetzt.** Das Trackpad hält einen WebSocket (`/pad`) offen und schickt einmal je Bild, was sich angesammelt hat, mit fortlaufender Nummer. Sind acht Nachrichten unbestätigt, wird weiter zusammengefasst statt angestellt. Der PC sammelt Bruchteile von Pixeln und Scrollschritten auf, setzt den Zeiger pixelgenau ohne die Windows-Beschleunigung und arbeitet am Oberflächen-Thread vorbei. Eine gehaltene Maustaste lässt er los, wenn 1,5 s nichts kommt, die Verbindung endet, ein anderes Gerätefenster sie ablöst oder das Recht wegfällt. Kommt kein WebSocket zustande, sendet die Seite wie bisher einzelne Anfragen, nacheinander und zusammengefasst.

**Messung** (headless Edge mit echten Touch-Ereignissen, Windows 11, ein Proxy verzögert jede Richtung, Empfänger statt Maus; Median vom Fingerschritt bis zum PC, inklusive Bildtakt des Browsers; Wisch mit 60 Schritten in 1 s; Paketverlust ist nicht nachgebildet):

| Verzögerung je Richtung | 3 ms | 15 ms | 50 ms |
| --- | --- | --- | --- |
| 0.29.0: Median · Aktualisierungen · Verlust beim schnellen Wisch | 53 ms · 16 · 43 % | 57 ms · 12 · 43 % | 118 ms · 7 · 83 % |
| Einzelne Anfragen, zusammengefasst | 44 ms · 50 · 0 % | 61 ms · 47 · 0 % | 129 ms · 16 · 0 % |
| WebSocket (gewählt) | 31 ms · 59 · 0 % | 42 ms · 59 · 0 % | 78 ms · 59 · 0 % |

**Verworfen:** nur einzelne Anfragen verbessern (im langsamen WLAN bleiben 16 Schritte je Sekunde), zwei Anfragen gleichzeitig (Reihenfolge über zwei Verbindungen offen, weiterhin an die Antwortzeit gebunden), eine lange Anfrage mit Streaming (Safari kann das nicht), WebRTC (zweiter Netzweg samt eigener Regeln). Neu bewerten, wenn ein echtes iPhone oder Android-Handy anders misst. Diese Abnahme ist offen. `getCoalescedEvents` wird genutzt, ist im WLAN-Modus ohne HTTPS aber nicht vorhanden. Probe: `--desktop-phone-home`.

## Architekturentscheidung vom 2. Dezember 2026

Kestrel bedient eine lokale, kurzlebige TLS-Sitzung mit HTTP-Anfragen und begrenztem Polling. Browser-Uploads streamen über XMLHttpRequest. Ein Attachment streamt direkt zum Browser. WebSocket oder SignalR wären für diese Phase zusätzliche Verbindungszustände und Origin-Prüfpfade. QRCoder rendert lokal in denselben WPF-Host. Schema 8 ergänzt Phone-Optionen. Ein bestehender Ausführungsstand kann über den selbstenthaltenden Windows-x64-Publish ausgeliefert werden, der die Laufzeiten mitliefert. Für lokalen Framework-abhängigen Betrieb werden .NET 10 Desktop und ASP.NET Core benötigt. [Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel?view=aspnetcore-10.0) · [QRCoder](https://www.nuget.org/packages/QRCoder/1.9.0) · [.NET-Publish](https://learn.microsoft.com/en-us/dotnet/core/deploying/)

Der QR-Code stellt keine Vertrauensbeziehung für TLS her. Eine standardmäßig vertrauenswürdige Lösung für beliebige private IPs ohne vorhandene lokale Infrastruktur liegt nicht vor. Ein verwaltetes Zertifikat oder ein regulär vertrauenswürdiger DNS-Name mit lokaler Namensauflösung ist Voraussetzung. 

**Ergänzung vom 25. Dezember 2026.** Der eigene Zertifikatsweg war für den Alltag zu aufwendig. Tailscale liefert Namen, vertrauenswürdiges TLS und die Identität des Geräts, ohne neuen Dienst von NexShell. Verworfen: selbst signiertes Zertifikat (Browserwarnung), reines HTTP im Tailnet (kein sicherer Kontext, Sitzungscookie nicht nutzbar) und ein eigener Vermittlungsserver (Kosten, Daten Dritter). Neu bewerten, wenn Tailscale Serve seine Bedingungen ändert oder ein kostenloser Weg ohne Zusatzprogramm entsteht.

**Entscheidung vom 26. Dezember 2026.** Ben: „Phone Connect muss auch ohne Tailscale gehen“. Standard ist jetzt eine HTTP-Seite im eigenen Netz, deren Nachrichten mit dem Schlüssel aus dem QR-Code versiegelt sind. Damit ist der Einwand vom Vortag gegen reines HTTP gelöst: Die Sitzung steckt in den versiegelten Nachrichten statt in einem Cookie, und die Verschlüsselung braucht keinen sicheren Browserkontext.

Verworfen:
- **Selbst signiertes Zertifikat:** Browserwarnung bei jedem neuen Handy. Sie gewöhnt an das Wegklicken und schützt nicht besser, weil ein Angreifer im Netz dieselbe Warnung zeigen könnte.
- **Eigene Zertifizierungsstelle auf dem Handy:** aufwendig und riskant für alle anderen Seiten.
- **Öffentliche Namensdienste mit gemeinsamem Zertifikat:** deren privater Schlüssel ist öffentlich.
- **Seite bei einem Hoster mit WebRTC oder WebTransport:** zusätzliche Veröffentlichung und lückenhafte Browserunterstützung.
- **Netz auf „Privat“ umstellen:** öffnet Freigaben anderer Programme, die NexShell nichts angehen.

Neu bewerten, wenn Browser HTTP im Heimnetz sperren oder einen einfachen Weg für lokales TLS bekommen.

Hersteller- und Browserabnahme stehen getrennt im Testbericht. [Apple-Zertifikatsvertrauen](https://support.apple.com/en-ie/102390) · [Threat Model](PHONE_CONNECT_SECURITY.md) · [Tests und Messungen](TESTING.md)
