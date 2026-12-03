# Update-Hinweis

## 0.10.5 · Integrierter Download

Das Settings Center zeigt installierte und verfügbare Version, Kanal, Datum, Größe und Release-Text. **Setup herunterladen** startet die Übertragung nach Auswahl des Zielordners. Fortschritt und Abbruch gehören zur Ansicht. Wenn die Vorabversionsliste keinen Treffer enthält, fragt die App zusätzlich die stabile Route ab.

Der Paketname muss zur Versionsnummer und x64 passen. Das Paket muss im offiziellen Release liegen und erwartete Größe und SHA-256 im API-Metadatensatz haben. Der Download ist auf 256 MiB und bekannte HTTPS-Hosts begrenzt. Weiterleitungen werden einzeln geprüft. Die Datei wird mit Internet-Herkunftsmarkierung erst nach vollständiger Prüfung als EXE gespeichert. Vorhandene Dateien werden nicht überschrieben. Abbruch und Fehler räumen die selbst erzeugte Teildatei auf.

SHA-256 aus derselben Quelle prüft die Integrität. Für den automatischen Installer-Start fehlt ein unabhängiger Authentizitätsnachweis. Ein vertrauenswürdig signierter Installer mit überprüfter Herausgeberbindung oder ein signiertes Manifest mit eingebettetem öffentlichem Schlüssel sind mögliche nächste Schritte. Eine Windows-Signatur allein ohne geprüfte Herausgeberbindung genügt nicht. Das Projekt nutzt weiterhin Inno Setup. Eine spätere automatische Ausführung braucht zusätzlich eine geprüfte Instanzübergabe und Neustartlogik. [Microsoft WinVerifyTrust](https://learn.microsoft.com/en-us/windows/win32/api/wintrust/nf-wintrust-winverifytrust) · [Installieren](INSTALLER.md)

## 0.10.2 bis 0.10.4 · Bisheriger Ablauf

Stand 2. Dezember 2026. **Settings Center → Allgemein → Updates** fragt GitHub auf ausdrückliche Aktion über HTTPS ab. Ohne Klick gibt es keinen Update-Netzwerkzugriff. Die stabile Suche fragt `/releases/latest` ab; die Option für Vorabversionen verwendet `/releases?per_page=20`. Das ist nötig, weil der öffentliche Releases-Listen-Endpunkt für das frisch veröffentlichte Release 0.10.1 trotz einer erreichbaren Einzel- und Latest-Route leer zurückkam. Die App begrenzt Zeit und Datenmenge und rendert Notizen als Text. Entwürfe bleiben unsichtbar. Vorabversionen werden nur für den gewählten Suchlauf einbezogen. Das Ziel des Browsers entsteht aus einem validierten Tag und der fest vorgegebenen Release-Adresse.

**Offizielle Release-Seite öffnen** startet nur den Standardbrowser für die gewählte Seite. Download und Setup erfordern eine eigene Nutzerauswahl. Der Client führt keine heruntergeladenen Dateien aus. Die Integritätsprüfung per SHA-256 wird getrennt von Herkunft und Authenticode betrachtet. Vor automatisierter Installation wären ein vertrauenswürdig signierter Updatepfad, Ablehnung von Downgrades, validierte Artefaktgrenzen und überprüfter Rückbau erforderlich. [GitHub Releases API](https://docs.github.com/rest/releases/releases) · [Installer](INSTALLER.md)
