# Update-Hinweis

0.10.6 verwendet denselben öffentlichen NexShell-Schlüssel wie 0.10.5. Für Releases mit Beta-Tag muss bei der Suche **Vorabversionen einbeziehen** aktiviert werden. Release-Paket, SHA-256 und abgetrennte Signatur werden zusammen veröffentlicht.

## 0.10.5 · Integrierter Download

Das Settings Center zeigt installierte und verfügbare Version, Kanal, Datum, Größe und Release-Text. **Herunterladen und installieren** steht für neuere Releases mit Signatur in der regulär installierten App bereit. Fortschritt und Abbruch gehören zur Ansicht. Andere Pakete bleiben als manuelle Downloads verfügbar. Wenn die Vorabversionsliste keinen Treffer enthält, fragt die App zusätzlich die stabile Route ab.

Der Paketname muss zur Versionsnummer und x64 passen. Das Paket muss im offiziellen Release liegen und erwartete Größe und SHA-256 im API-Metadatensatz haben. Der Download ist auf 256 MiB und bekannte HTTPS-Hosts begrenzt. Weiterleitungen werden einzeln geprüft. Die Datei wird mit Internet-Herkunftsmarkierung erst nach vollständiger Prüfung als EXE gespeichert. Vorhandene Dateien werden nicht überschrieben. Abbruch und Fehler räumen die selbst erzeugte Teildatei auf.

Die abgetrennte RSA-PSS-Signatur bindet Repository, Release-Tag, Installername, Länge und SHA-256. Der öffentliche Schlüssel ist ab 0.10.5 eingebettet. Der private CNG-Schlüssel ist nicht exportierbar und liegt im Windows-Kontospeicher des Release-Erstellers. `scripts/Sign-Update.ps1` signiert geprüfte Artefakte vor der Veröffentlichung. Geht der Schlüssel verloren, braucht der Wechsel einen neuen einmalig manuell installierten Vertrauensanker.

Nach Signaturprüfung und Download prüft NexShell die gesperrte Datei noch einmal und startet Inno Setup. Das Setup wartet auf die reguläre Freigabe des NexShell-Mutex, verweigert Downgrades und startet NexShell anschließend neu. Windows-Schutzmechanismen bleiben aktiv. Authenticode am Setup und die NexShell-Signatur der Update-Daten sind getrennte Verfahren. Der erste Wechsel von 0.10.4 auf 0.10.5 verwendet den bisherigen Installationsablauf, da 0.10.4 diesen Updatepfad noch nicht besitzt. [Installieren](INSTALLER.md)

## 0.10.2 bis 0.10.4 · Bisheriger Ablauf

Stand 2. Dezember 2026. **Settings Center → Allgemein → Updates** fragt GitHub auf ausdrückliche Aktion über HTTPS ab. Ohne Klick gibt es keinen Update-Netzwerkzugriff. Die stabile Suche fragt `/releases/latest` ab; die Option für Vorabversionen verwendet `/releases?per_page=20`. Das ist nötig, weil der öffentliche Releases-Listen-Endpunkt für das frisch veröffentlichte Release 0.10.1 trotz einer erreichbaren Einzel- und Latest-Route leer zurückkam. Die App begrenzt Zeit und Datenmenge und rendert Notizen als Text. Entwürfe bleiben unsichtbar. Vorabversionen werden nur für den gewählten Suchlauf einbezogen. Das Ziel des Browsers entsteht aus einem validierten Tag und der fest vorgegebenen Release-Adresse.

**Offizielle Release-Seite öffnen** startet nur den Standardbrowser für die gewählte Seite. Download und Setup erfordern eine eigene Nutzerauswahl. Der Client führt keine heruntergeladenen Dateien aus. Die Integritätsprüfung per SHA-256 wird getrennt von Herkunft und Authenticode betrachtet. Vor automatisierter Installation wären ein vertrauenswürdig signierter Updatepfad, Ablehnung von Downgrades, validierte Artefaktgrenzen und überprüfter Rückbau erforderlich. [GitHub Releases API](https://docs.github.com/rest/releases/releases) · [Installer](INSTALLER.md)
