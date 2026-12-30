# Update-Hinweis

## 30.12.2026 · Versionshinweise ab 0.36.15

Beschlossen und umgesetzt. Der bisherige Schnitt nach 880 Zeichen trennte auch Links und Unicode-Zeichen. Die Grenze von 512 KiB für die gesamte Antwort und die Zeichenfilter bleiben. Die Oberfläche zeigt alle Hinweise der ausgewählten Version auf derselben Seite. Die ersten 128 Zeilen erhalten einfache Formatierung, danach folgt der restliche Text am Stück, um die Zahl der WPF-Elemente zu begrenzen. Verweise ins Projekt zeigen den Titel und im Tooltip das Ziel. Nur der bestehende Button öffnet die feste Release-Seite. Prüfung, Signatur und Installation bleiben unverändert.

## 0.36.14 · 30. Dezember 2026

[GitHub Latest](https://github.com/Phantom-35/NexShell/releases/tag/0.36.14) aus ad1fe71 nach PR #86. Windows 11 x64. Direkt nach der Freigabe sah 0.36.13 zunächst kein Update und 0.36.12 zeitweise noch 0.36.13. Bei Wiederholung fanden beide Paketversionen und die installierte 0.36.13 das neue Update mit und ohne Vorabversionen. Alle drei prüften die RSA-PSS-Signatur und luden 69.260.142 Bytes mit SHA-256 `1bf312c8800b81ab8099b29cbdf70b8ea65568a2c14baf5acabd2a9365f2b08b`. 0.36.14 meldete kein weiteres Update. Kein Setup ausgeführt.

## 0.36.13 · 30. Dezember 2026

[GitHub Latest](https://github.com/Phantom-35/NexShell/releases/tag/0.36.13) aus 31fa4db nach PR #85. Windows 11 x64. Der Update-Code aus dem Paket 0.36.12 und der lokalen Installation 0.36.12 fand den Download mit und ohne Vorabversionen. Beide prüften die RSA-PSS-Signatur und luden 69.266.431 Bytes mit SHA-256 `664d4064634bf6a8855355fd3f158d60bdb34ce511daebe7c5f23cb7f31c5fc9`. 0.36.13 bot sich kein Update an. Kein Setup ausgeführt.

## 0.36.12 · 29. Dezember 2026

[GitHub Latest](https://github.com/Phantom-35/NexShell/releases/tag/0.36.12) aus 6cac504 nach PR #84. Windows 11 x64. Der Update-Code aus 0.36.11 und der installierten 0.36.8 fand den öffentlichen Download mit und ohne Vorabversionen. Beide prüften die RSA-PSS-Signatur und luden 69.266.283 Bytes mit SHA-256 `f9fab58bca8c77f9c9169cf4069993d6aa7bc395bbf65ccfed9c3b3195269072`. 0.36.12 bot sich selbst kein Update an. Keine Installation ausgeführt.

## 0.36.11 · 29. Dezember 2026

[GitHub Latest](https://github.com/Phantom-35/NexShell/releases/tag/0.36.11) aus 6452d9c nach PR #83. Auf Windows 11 x64 wählten die Updater aus dem Paket 0.36.10 und aus der lokalen Installation 0.36.8 auf beiden Kanälen die neue Version. Beide prüften die öffentliche RSA-PSS-Signatur und luden jeweils 69.265.184 Bytes mit SHA-256 `bca8e2a05bd8dd2d2e79f1d57ffef7c9ebb1020e0d5fbb43a67e7997d1b37261`. 0.36.11 erkannte sich als aktuell. Kein Setup ausgeführt.

## 0.36.10 · 29. Dezember 2026

[GitHub Latest](https://github.com/Phantom-35/NexShell/releases/tag/0.36.10) aus 8dda20d nach PR #82. Windows 11 x64, öffentlicher Test mit dem Update-Code aus 0.36.9. Beide Kanäle wählten 0.36.10. Download und RSA-PSS-Prüfung bestanden. Das Setup hatte 69.252.929 Bytes und SHA-256 `6a7479d1d8c1c1c532ae05e571d5acb03a6c5c8955f5f062397c5410b86d9ec0`. 0.36.10 meldete kein weiteres Update. Das Setup wurde nicht ausgeführt.

**29. Dezember 2026 · [0.36.9](https://github.com/Phantom-35/NexShell/releases/tag/0.36.9).** PR #81 und main bestanden die GitHub-Prüfung. Das aus d5177ac gebaute x64-Setup steht zusammen mit der Update-Signatur und SHA256SUMS.txt als normale GitHub-Version bereit. Bei mehreren lokalen Builds das Verzeichnis nach Commit in `build.json` auswählen. Veröffentlicht wurde `artifacts/beta/0.36.9-68e978ce/release`.

Windows 11 x64, öffentlicher Test mit `ReadReleases` und `SaveSigned` aus 0.36.8. Beide Kanäle wählten 0.36.9. Die Prüfung der Update-Signatur gelang. Der erneute Download hatte 69.249.650 Bytes und SHA-256 `e638c09347d9477440b9f5448e3d1edc767d4cfd345e1607c2a7066e79ce4ab1`. 0.36.9 fand auf beiden Kanälen kein Update. Das Setup wurde bei diesem Test nicht ausgeführt.

**27. Dezember 2026 · Fehler in 0.33.8, behoben in 0.33.9.** 0.33.8 bot sich selbst als Update an, die Installation lehnte es ab. Ursache: Eine Beta sollte auf die fertige Fassung derselben Nummer wechseln können, und jede Version unter 1.0 galt als Beta. Seit 0.33.8 erscheinen normale Veröffentlichungen, dadurch traf die Regel auf die eigene Version zu. Jetzt zählt nur noch eine höhere Nummer. Bei jeder Veröffentlichung wird zusätzlich geprüft, dass die neue Version sich nicht selbst findet.

**27. Dezember 2026 · Entscheidung von Ben, ab 0.33.8.** Die neueste Version erscheint als normale Veröffentlichung mit dem Tag `X.Y.Z`, damit GitHub sie als „Latest“ zeigt. Vorher stand dort 0.10.5, weil alle späteren Versionen Vorabversionen waren. **Folge:** Auch Installationen ohne **Vorabversionen einbeziehen** erhalten sie. **Alternative:** eine Vorabversion nachträglich umstellen. Verworfen, weil die App Tags mit `-beta` nur als Vorabversion annimmt und das Update dann nicht mehr fände. NexShell bleibt in Arbeit, der Hinweis dazu steht in README, Setup, Einstellungen und Release-Texten. **Neu bewerten,** wenn es einen getrennten stabilen Kanal geben soll.

**26. Dezember 2026 · für 0.24.0.** Solange die installierte Version unter 1.0 liegt, ist **Vorabversionen einbeziehen** vorausgewählt. Bis dahin gibt es nur Betas, die Suche fand sonst keinen Nachfolger. Ab 1.0 ist die Auswahl wieder aus.

0.17.0 Beta 1 ist über die Update-Suche von 0.16.0 mit **Vorabversionen einbeziehen** verfügbar. Öffentliche Signatur, vollständiger Download und getrenntes Upgrade mit Datenerhalt wurden geprüft. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.17.0-beta.1)

Ab 0.16.0 führt die feste Schaltfläche **Updates** direkt zu **System → Updates → Nach Updates suchen**. Der explizite Klick auf die Suche löst den Abruf aus. 0.15.0 findet 0.16.0 Beta 1, verifiziert die öffentliche RSA-PSS-Signatur und prüft den vollständigen Download. Der stabile Kanal bleibt bei 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.16.0-beta.1) · [Paketabnahme](SETTINGS_REDESIGN.md#veröffentlichung)

0.15.0 Beta 1 nutzt das vorhandene signierte Kanal- und Installerverfahren. Zur Prüfung lässt sich die echte Release-Abfrage von 0.14.0 ohne das Settings-Fenster starten und der öffentliche Download kryptografisch vergleichen. [Paketabnahme](PRODUCT_ACCEPTANCE_0.15.0.md#beta-und-upgrade)

0.14.0 Beta 1 erscheint in 0.13.0 unter **Allgemein → Updates** nach Auswahl der Vorabversionen. Ab 0.14.0 liegt Softwareupdate unter **System**. Die öffentliche Signatur, der vollständige Download und das isolierte Upgrade mit Profil- und Datenerhalt wurden geprüft. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.14.0-beta.1) · [Paketabnahme](PRODUCT_ACCEPTANCE_0.14.0.md#veröffentlichung-und-installation)

0.13.0 Beta 1 ist über die Update-Suche der installierten 0.12.2 verfügbar. Öffentliche Signatur, vollständiger Download und getrenntes Upgrade mit Neustart und unveränderten Einstellungen wurden geprüft. Stable bleibt 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.13.0-beta.1) · [Paketabnahme](PRODUCT_ACCEPTANCE_0.13.0.md#veröffentlichung)

0.12.2 Beta 1 ist über die Update-Suche der installierten 0.12.1 verfügbar. Öffentliche RSA-PSS-Signatur und SHA-256 wurden mit dem bisherigen Update-Code bestätigt. Das getrennte Upgrade startete 0.12.2 mit unveränderten Einstellungen. Das Setup prüft zusätzlich den Mutex des Taskleisten-Guards. Stable bleibt 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.12.2-beta.1) · [Abnahme](PRODUCT_ACCEPTANCE_0.12.2.md#installierte-anwendung-und-veröffentlichung)

0.12.1 Beta 1 ist über die Update-Suche der installierten 0.12.0 verfügbar. Der Updater akzeptierte die abgetrennte RSA-PSS-Signatur und lud das veröffentlichte Paket vollständig. Eine getrennte Testinstallation bestätigte das Upgrade mit Neustart und bytegenau erhaltenen Einstellungen. Stable bleibt 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.12.1-beta.1) · [Abnahme](PRODUCT_ACCEPTANCE_0.12.1.md#installierte-anwendung-und-veröffentlichung)

0.11.0 Beta 1 verwendet den bisherigen RSA-PSS-Updateschlüssel. Die reguläre 0.10.10 bot die direkte Installation an. Öffentlicher Download und Signaturprüfung aus 0.10.10 sowie ein isoliertes Upgrade mit Neustart und Datenerhalt bestanden. Stable bleibt 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.11.0-beta.1) · [Tests](TESTING.md)

Der Beta-Tag für Liquid Glass und Control Center lautet `0.10.8-beta.1`. Der bestehende eingebettete RSA-PSS-Schlüssel gilt weiterhin. Stable bleibt 0.10.5. [Aktuelle GitHub-Releases](https://github.com/Phantom-35/NexShell/releases)

Für den Wechsel von 0.10.6 Beta 1 wurde die Dateiversion auf 0.10.7 erhöht. Ältere Clients vergleichen die dreiteilige Dateiversion und würden ein Paket mit erneutem 0.10.6 nur wegen eines höheren Beta-Suffixes nicht als neuer behandeln. Die regulär installierte 0.10.6 hat das neue Release in der Oberfläche erkannt und die direkte Installation angeboten. Öffentlicher Download, RSA-PSS und getrenntes QA-Upgrade bestanden. Stable bleibt 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.7-beta.1) · [Prüfprotokoll](TESTING.md)

0.10.6 Beta 1 verwendet denselben öffentlichen NexShell-Schlüssel wie 0.10.5. Unter **Allgemein → Updates** zuerst **Vorabversionen einbeziehen** aktivieren und suchen. Ab der regulär installierten Version 0.10.5 führt **Herunterladen und installieren** durch Download und Setup. Release-Paket, SHA-256 und abgetrennte Signatur liegen zusammen auf GitHub. Der öffentliche Download mit dem 0.10.5-Client und die getrennte QA-Upgrade-Übergabe wurden geprüft. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.6-beta.1) · [Prüfprotokoll](TESTING.md)

## 0.10.5 · Integrierter Download

Das Settings Center zeigt installierte und verfügbare Version, Kanal, Datum, Größe und Release-Text. **Herunterladen und installieren** steht für neuere Releases mit Signatur in der regulär installierten App bereit. Fortschritt und Abbruch gehören zur Ansicht. Bis 0.33.5 blieben andere Pakete als manuelle Downloads verfügbar. Seit 0.33.6 gibt es ohne gültige Signatur keinen Download, nur die Release-Seite. Kopien ohne Installation speichern das Setup nach derselben Signaturprüfung. Wenn die Vorabversionsliste keinen Treffer enthält, fragt die App zusätzlich die stabile Route ab.

Der Paketname muss zur Versionsnummer und x64 passen. Das Paket muss im offiziellen Release liegen und erwartete Größe und SHA-256 im API-Metadatensatz haben. Der Download ist auf 256 MiB und bekannte HTTPS-Hosts begrenzt. Weiterleitungen werden einzeln geprüft. Die Datei wird mit Internet-Herkunftsmarkierung erst nach vollständiger Prüfung als EXE gespeichert. Vorhandene Dateien werden nicht überschrieben. Abbruch und Fehler räumen die selbst erzeugte Teildatei auf.

Die abgetrennte RSA-PSS-Signatur bindet Repository, Release-Tag, Installername, Länge und SHA-256. Der öffentliche Schlüssel ist ab 0.10.5 eingebettet. Der private CNG-Schlüssel ist nicht exportierbar und liegt im Windows-Kontospeicher des Release-Erstellers. `scripts/Sign-Update.ps1` signiert geprüfte Artefakte vor der Veröffentlichung. Geht der Schlüssel verloren, braucht der Wechsel einen neuen einmalig manuell installierten Vertrauensanker.

Nach Signaturprüfung und Download prüft NexShell die gesperrte Datei noch einmal und startet Inno Setup. Das Setup wartet auf die reguläre Freigabe des NexShell-Mutex, verweigert Downgrades und startet NexShell anschließend neu. Windows-Schutzmechanismen bleiben aktiv. Authenticode am Setup und die NexShell-Signatur der Update-Daten sind getrennte Verfahren. Der erste Wechsel von 0.10.4 auf 0.10.5 verwendet den bisherigen Installationsablauf, da 0.10.4 diesen Updatepfad noch nicht besitzt. [Installieren](INSTALLER.md)

## 0.10.2 bis 0.10.4 · Bisheriger Ablauf

Stand 2. Dezember 2026. **Settings Center → Allgemein → Updates** fragt GitHub auf ausdrückliche Aktion über HTTPS ab. Ohne Klick gibt es keinen Update-Netzwerkzugriff. Die stabile Suche fragt `/releases/latest` ab; die Option für Vorabversionen verwendet `/releases?per_page=20`. Das ist nötig, weil der öffentliche Releases-Listen-Endpunkt für das frisch veröffentlichte Release 0.10.1 trotz einer erreichbaren Einzel- und Latest-Route leer zurückkam. Die App begrenzt Zeit und Datenmenge und rendert Notizen als Text. Entwürfe bleiben unsichtbar. Vorabversionen werden nur für den gewählten Suchlauf einbezogen. Das Ziel des Browsers entsteht aus einem validierten Tag und der fest vorgegebenen Release-Adresse.

**Offizielle Release-Seite öffnen** startet nur den Standardbrowser für die gewählte Seite. Download und Setup erfordern eine eigene Nutzerauswahl. Der Client führt keine heruntergeladenen Dateien aus. Die Integritätsprüfung per SHA-256 wird getrennt von Herkunft und Authenticode betrachtet. Vor automatisierter Installation wären ein vertrauenswürdig signierter Updatepfad, Ablehnung von Downgrades, validierte Artefaktgrenzen und überprüfter Rückbau erforderlich. [GitHub Releases API](https://docs.github.com/rest/releases/releases) · [Installer](INSTALLER.md)
