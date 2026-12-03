# NexShell 0.10.6 · Bedienung und Fokus

Stand 3. Dezember 2026. **Status: veröffentlichte Beta zur Nutzerabnahme.** Windows-x64-Setup aus Commit `628208c`. [GitHub-Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.6-beta.1)

## Änderungen im Desktop

| Bereich | Befund und Korrektur |
| --- | --- |
| Schließen | Passive Overlays erhalten bei einem Klick auf das bereits aktive Fenster keinen Deactivated-Event. Ein gemeinsamer Dismiss-Pfad prüft das Vordergrundfenster und während einer offenen Interaktion die physischen Pointer-Tasten. Das Intervall endet beim Ausblenden oder Schließen. Der Pfad zeichnet keine Eingabe auf und installiert keinen globalen Hook. |
| Interaktionsschutz | Telefonkopplung, OBS-Bestätigung, Dateidrop, eine aktive Texteingabe und ungespeicherte Aufgaben werden beim Außenklick geschützt. Escape nutzt in Editoren den vorhandenen Rückweg. Bewusst fixierte Ruheansichten bleiben bis zur expliziten Schließaktion erhalten. |
| Dock-Suche | Integrierte Suchzeile ohne umlaufende Box, ein Klick auf eine Trefferzeile oder Enter zum Öffnen, Pin und Aktualisieren über Icons. Filter und feste Panelmaße bleiben erhalten. |
| Dock-Schnellsteuerung | Freie Audio-, Netzwerk- und Display-Symbole, Lautsprecher-Mute am Lautstärkeregler, Namen verbundener Bluetooth-Geräte, aktiver Adapterstatus und optional der aktuelle WLAN-Name über Windows. Systemlinks sind sekundäre Aktionen. |
| Island-Navigation | Schnellaktionen bleiben Umschalter. Ein eigenes Raster mit Icons und Namen macht die Detailziele lesbar. Zustandsfarbe und Schriftgewicht ersetzen dauerhafte Hintergrundpillen. |
| Fokus | Die Fokusphase blendet unwichtige NexShell-Hinweise aus. Der Nutzer kann das Dock zusätzlich vorübergehend ausblenden. Bei Pause, Phasenwechsel oder Ende wird nur der temporäre Zustand zurückgenommen. Die gespeicherten Einstellungen und Windows-Systemzustände bleiben davon unabhängig. Countdown und ruhige Tönung sind Teil der Island. |
| Player | Freistehende Medienaktionen und eine aus dem dekodierten Albumcover berechnete Tönung. Die Arbeit erfolgt beim Coverwechsel und ist an die existierende Dekodierungsgrenze gebunden. Ohne Cover erscheint eine neutrale Tönung. Windows liefert Wiedergabezustand und Seek-Fähigkeit. |
| Produktivität | Plus-Icons, kompakte Notizwerkzeuge und schwach gerahmte Texteingabe. Widgets messen ihre natürliche Höhe bis zur Obergrenze. Lange Inhalte behalten einen Scrollbereich. |
| Kontrast | Das Settings Center bleibt atmosphärisch. Die Medien- und Fokus-Tönung wird bei erhöhtem Windows-Kontrast deaktiviert. |

Die aktuelle Windows-Version kann WLAN-Namen abhängig von Standortrechten und Adapter nicht liefern. Die Namensabfrage beginnt erst auf Klick. Treiber- oder Netzwerkeinstellungen werden dabei nicht verändert. WLAN-Wechsel und Bluetooth-Kopplung bleiben sichere Windows-Aktionen. Der Fokus blendet ausgewählte NexShell-Hinweise aus. Windows-Benachrichtigungen verwaltet Windows. [Wi-Fi-Zugriff unter Windows](https://learn.microsoft.com/windows/win32/nativewifi/wi-fi-access-location-changes) · [Schaltflächen](https://developer.apple.com/design/human-interface-guidelines/buttons) · [Material](https://developer.apple.com/design/human-interface-guidelines/materials)

## Audit

Geprüft im Code und nach wiederkehrenden Mustern: Settings, Ersteinrichtung, Player, Island-Module, Systemstatus, Dock, Suche, Fenstergruppen, Tooltips, Datenschutz, Phone, OBS, Chat und Updates. Bestätigungen behalten eindeutige Textaktionen. Längere Fenster-, Chat- und App-Listen behalten bewusst Scrollflächen. Die gestalterische Abnahme von Medien mit unterschiedlichen echten Covern, Hardwarefällen, gemischten DPI und schnellen Animationen steht aus. [Prüfprotokoll](TESTING.md)

In den lokalen Vorher-Nachher-Aufnahmen sieht man den Weg vom separaten Öffnen eines Suchtreffers zum Klick auf die Trefferzeile, die kompakteren Notizaktionen und den neuen Fokuszustand. Die Aufnahmen liegen in den lokalen, von Git ignorierten QA-Artefakten. Veröffentlicht sind Setup, SHA-256 und die abgetrennte Signatur. [Update-Verfahren](UPDATE_SYSTEM.md)
