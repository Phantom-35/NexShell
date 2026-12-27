# Phone Connect · Sicherheitsmodell

Stand 2026-12-26. Das private Netzwerk ist Transportumgebung. Die Autorisierung erfolgt mit einer verschlüsselten Verbindung, PC-bestätigter Kopplung und einem pro Funktion durchgesetzten Sitzungsrecht. Das Modell schützt gegen unberechtigte Netzwerkgeräte, fremde Websites und manipulierte Eingaben. Wer das Windows-Benutzerkonto, den Smartphone-Browser oder dessen Zertifikatsvertrauen bereits kontrolliert, liegt außerhalb der Vertrauensgrenze dieser lokalen Funktion.

## Im eigenen WLAN (seit 0.29.0)

Der QR-Code enthält 32 zufällige Bytes als Schlüssel und einen davon unabhängigen Kopplungscode. Beides steht hinter dem `#` der Adresse, das ein Browser nie überträgt. Offen abrufbar sind nur die leere Seite, ihr Stil und ihre Skripte. Alles andere läuft über `/sealed` und für das Trackpad über `/pad`.

- **Verfahren:** ChaCha20-Poly1305 nach [RFC 8439](https://www.rfc-editor.org/rfc/rfc8439), am PC aus .NET, auf dem Handy in `Web/seal.js`, weil Browser ihre eigene Kryptografie ohne HTTPS nicht anbieten. Jede Nachricht hat einen zufälligen 8-Byte-Namen, ihre Blöcke sind nummeriert. Name und Nummer bilden die Nonce.
- **Gebunden:** Richtung, Blocklänge, letzter Block und bei Antworten die zugehörige Anfrage. Kürzen, Vertauschen, Verändern oder Unterschieben fällt auf.
- **Wiederholung:** Jeder Name gilt einmal je Schlüssel. Ein mitgeschnittener Befehl wirkt kein zweites Mal.
- **Danach:** Eine geöffnete Nachricht durchläuft dieselben Prüfungen wie eine über HTTPS: Kopplung, Bestätigung am PC, Sitzung, Recht je Funktion, Grenzen für Menge und Größe. Der Schlüssel allein öffnet keine Sitzung.
- **Lebensdauer:** Neuer Schlüssel mit jedem QR-Code, nur im Arbeitsspeicher des PCs. Das Handy hält ihn in dem einen Tab, damit ein Neuladen die Sitzung nicht beendet, und vergisst ihn beim Trennen.
- **Erreichbarkeit:** Nur nach Klick auf **QR-Code erzeugen**, nur aus demselben Subnetz, zusätzlich begrenzt durch die Firewall-Regel.

**Grenze:** Die Seite selbst lädt ohne Zertifikat. Wer das eigene Netz bereits aktiv umleitet, könnte im Moment des Scannens eine veränderte Seite ausliefern und so an den Schlüssel kommen. Der Vergleichscode verhindert das nicht. Der Angreifer hätte dann die mit der Bestätigung erteilten Rechte. Das Trackpad gehört im eigenen WLAN seit 0.33.7 nicht dazu, es braucht einen eigenen Klick am PC (Entscheidung von Ben, 27. Dezember 2026). Wer danach freigibt, gäbe einem solchen Angreifer die Maus. Die Freigabe begrenzt den Schaden, verhindert die Umleitung aber nicht. Reines Mitlesen reicht dafür nicht. Deshalb steht am QR-Code, ihn nur im eigenen Netz zu nutzen. Wer diesen Schutz auch in fremden Netzen braucht, nimmt Tailscale.

## Trackpad-Kanal `/pad` (26. Dezember 2026)

Ein WebSocket für Zeigerbefehle, weil eine Anfrage je Schritt zu träge war. [Messung und Alternativen](PHONE_CONNECT.md#trackpad--entscheidung-vom-27-dezember-2026)

- **Zugang:** dieselben Prüfungen für Adresse, Subnetz, Host und Mengen wie jede Anfrage, dazu eine genaue `Origin`. Mit TLS zusätzlich das Sitzungscookie samt Trackpad-Recht.
- **Im WLAN:** Der PC beginnt jede Verbindung mit 8 Zufallsbytes. Jede Nachricht in beide Richtungen ist mit dem Schlüssel aus dem QR-Code versiegelt und an diesen Wert und die Richtung gebunden. Die erste trägt die Sitzung. Eine Aufzeichnung öffnet sich weder auf einer anderen Verbindung noch als `/sealed`-Anfrage.
- **Reihenfolge:** Die Nummer muss steigen. Wiederholung, Vertauschung, Veränderung, unbekannte Befehle und zu große oder zu viele Nachrichten (512 Byte, 240 je Sekunde) schließen die Verbindung.
- **Recht:** Sitzung und Trackpad-Recht werden bei jeder Nachricht geprüft. Entzug, Trennen und Sitzungsende schließen den Kanal.
- **Plätze:** Eine angemeldete Verbindung, eine neue löst sie erst nach ihrer ersten gültigen Nachricht ab. Höchstens vier dürfen unangemeldet warten, jede höchstens 5 s.
- **Maustaste:** Der PC lässt sie bei 1,5 s Stille, Verbindungsende, Rechteentzug und Sitzungsende los. Gelingt das nicht, versucht er es erneut, solange der Dienst läuft. Offen und ungeprüft: Sperrt Windows mitten im Ziehen, endet der Dienst sofort, und die Taste kann bis zum nächsten echten Klick als gedrückt gelten.
- **CSP:** `connect-src` nennt zusätzlich die eigene `ws://`- beziehungsweise `wss://`-Adresse.

## Zugang über Tailscale (seit 0.19.0)

Der Dienst lauscht nur auf `127.0.0.1`. Tailscale beendet TLS davor, entfernt mitgeschickte Identitätsangaben und setzt eigene. NexShell nimmt eine Anfrage nur an, wenn alle Punkte stimmen:

- Verbindung kommt vom eigenen PC, ursprüngliches Schema ist HTTPS.
- Das Tailscale-Konto des Geräts ist das Konto dieses PCs. Geteilte Geräte anderer Konten bleiben draußen.
- Die Geräteadresse liegt im Tailscale-Bereich. Öffentliche Funnel-Anfragen werden abgelehnt.
- Host, Origin, Sitzungscookie und Kopplungscode gelten unverändert.

Das Konto allein öffnet keine Sitzung, die Bestätigung am PC bleibt Pflicht. Sie erteilt die in den Einstellungen gewählten Rechte, die Island zeigt sie vorher an. Grenze: Ein Programm unter demselben Windows-Konto könnte die Kopfzeilen lokal nachbilden. Es bräuchte weiterhin den QR-Code und die Bestätigung und liegt außerhalb der Vertrauensgrenze. Geprüft am 25. Dezember 2026 auf Windows-Build 26300 mit Tailscale 1.104.7: Gefälschte Kopfzeilen wurden ersetzt, und die Freigabe verschwand mit dem Kindprozess. Dieser Lauf nutzte HTTP, der HTTPS-Weg mit echtem Smartphone ist offen.

Die folgende Tabelle beschreibt den Weg mit eigenem Zertifikat. Kopplung, Sitzung, Dateien und Fernsteuerung gelten für alle drei.

## Datenfluss und Bedrohungen

| Risiko | Schutz und Grenze |
| --- | --- |
| Mitlesen und Man-in-the-Middle | Ausschließlich direktes HTTPS mit TLS 1.2/1.3, einem zeitlich gültigen Serverzertifikat mit privatem Schlüssel und SAN-Abgleich, ohne Common-Name- oder Wildcard-Fallback. Vertrauen prüft der Smartphone-Browser. NexShell installiert keine Zertifizierungsstelle. Für Geräte ohne vertrauenswürdige Kette ergibt sich kein nutzbarer Verbindungsweg. |
| Unberechtigte oder gestohlene Kopplung | 256 Bit Zufall im Fragment des QR-Links. Die Seite entfernt das Fragment aus der Adresszeile und sendet es per HTTPS im Body. Zwei Minuten QR-Gültigkeit, Einmalverwendung und sechs Fehlversuche je QR. Die Anfrage wird am PC mit einem Vergleichscode bestätigt. Das Polling verwendet ein weiteres zufälliges Einmalticket für maximal eine Minute. In der UI gezeigte Namen und Browser sind Hinweise. |
| Session-Hijacking, Replay und Widerruf | Separate zufällige 256-Bit-Sitzung, Secure-/HttpOnly-/SameSite-Strict-Hostcookie. Genau eine Sitzung je Start, fünf Minuten ohne API-Aktivität und absolute begrenzte Lebensdauer. Keine automatisch wiedererkannten Geräte. Jedes geschützte API prüft die Sitzung und sein Recht erneut. Das Schließen löscht Freigaben und ablaufende Tokens im Arbeitsspeicher. |
| Cross-Site-Requests und DNS-Rebinding | Exakte Host-/Portprüfung, Netzwerk-/Subnetzprüfung, exakte Origin bei Schreibaktionen, eigener Header für API-Aufrufe, Ablehnung fremder Fetch-Kontexte und kein CORS. Eine Downloadnavigation benötigt eine separate einmalige, sitzungsgebundene Freigabe. Der Browser darf die Oberfläche nicht einbetten. Hostcookies sind nicht portgebunden. Ein eigener vertrauenswürdiger Hostname vermeidet die gemeinsame Cookiedomäne mit anderen Diensten. |
| WebSocket-Hijacking | Einziger WebSocket ist `/pad` mit genauer `Origin`, Sitzung und Recht, siehe oben. Kein SignalR. |
| Unautorisierter Dateizugriff und Traversal | Keine API akzeptiert einen PC-Pfad. Upload-Namen und Windows-Gerätenamen werden geprüft. Staging-Dateien haben serverseitige IDs. Der PC öffnet nur eine ausdrücklich bereitgestellte File-Shelf-Referenz und beantwortet Downloadtickets nur in derselben Sitzung. |
| Manipulierte Dateien | Nutzereinwilligung vor Publikation (im WLAN und über Tailscale mit der Gerätebestätigung), Windows-Zonenmarkierung, atomare Umbenennung ohne Überschreiben und kontrollierte Dateinamen. NexShell öffnet oder entpackt eingehende Dateien nicht. Fehlende NTFS-/ADS-Unterstützung führt zu einem Speicherfehler. [Windows Attachment Manager](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-attachmentmanager) |
| Ressourcenerschöpfung | Maximal 16 Verbindungen, begrenzte Header, Fristen, Verbindungs- und Aktionsbudgets je Quelladresse und global, bis zu zwei Streams, begrenzte Dateigrößen, RAM-Puffer und Freigabedauer. Ein lokaler Teilnehmer kann durch Fehlversuche einen QR-Code unbrauchbar machen. Der PC kann einen neuen erzeugen. |
| Unsichere Netzwechsel | Eine explizit gewählte private RFC1918-IPv4-Schnittstelle, gleiches IPv4-Subnetz als zweite Schranke. Windows Network List Manager liefert die Kategorie. Adress- und Sitzungssignale sperren Anfragen, und eine periodische Prüfung erkennt Profiländerungen zusätzlich. VPN- und virtuelle Adapter sind nicht vorgesehen. Die Namensfilter können unbekannte Treiber nicht vollständig einordnen. |
| Fernsteuerungsmissbrauch | Separat aktivierbare Rechte, die nur für die am PC bestätigte Sitzung gelten. Mengen und Parameter begrenzt. Keine freie Tastaturfernsteuerung (die Drei-Finger-Gesten lösen nur Aufgabenansicht und Desktopwechsel als feste Tastenfolgen aus), Shell, App-Ausführung, Aufnahmegeräte oder Bildschirmdaten. Maus und Folien respektieren Konsolensitzung, Desktop, Vordergrund und Windows-UIPI. Ein Transferrecht verleiht keine Eingaberechte. Trackpad-Klicks und Scrollen sind über eigenen NexShell-Fenstern gesperrt. Im NexShell-Vordergrund werden auch Bewegungen verworfen. Ein Betriebssystem, das eine bereits freigegebene Maus umfassend nutzen lässt, bleibt eine breite Eingabefreigabe. |

## Speicher und Betrieb

Konfiguration in `settings.json`, Schema 8. Das Speichern verwendet die reguläre Atommethode mit Sicherung. Diese kann kurzzeitig die unmittelbar vorherige Konfiguration enthalten. Der gespeicherte Zertifikatfingerabdruck benennt ein Zertifikat im aktuellen Windows-Konto, ohne exportierbaren privaten Schlüssel in den Einstellungen. Kopplungsinformationen, Vergleichscode, Berechtigungen und Sitzungsschlüssel liegen nur im Prozess. Keine Request-Logs, Telemetrie, Hintergrundrelay- oder Cloud-Konten. Inhaltsdaten und Transferreferenzen gehören nicht in Designprofile oder Diagnoseausgaben.

Die App nutzt `phone-staging` im lokalen Profil. Sie löscht eigene `.part`-Dateien beim Abbruch oder beim nächsten expliziten Start, soweit das Dateisystem erreichbar ist. Vor der Bereinigung prüft sie Pfad und Dateinamen. Akzeptierte Dateien gehören dem Benutzer. Temporäre Kopien im Empfangsordner werden bei behandelten Fehlern entfernt. Ein unmittelbarer Prozessabbruch während der lokalen Publikation kann dort eine `.nexshell-*.part`-Datei hinterlassen. Die App räumt fremde Empfangsordner nicht pauschal auf.

Vor einer öffentlichen Freigabe sind echte Smartphone-Browser, lokale Namensauflösung und Zertifikatsketten, Netzwerkprofilwechsel, Sperren, aktive Transfers und die lokale Abschaltung unter realer Eingabelast zu prüfen. [Apple-Zertifikatsvertrauen](https://support.apple.com/en-ie/102390) · [Kestrel-Grenzen](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel?view=aspnetcore-10.0) · [Network List Manager](https://learn.microsoft.com/en-us/windows/win32/nla/about-the-network-list-manager-api) · [Phone Connect](PHONE_CONNECT.md)
