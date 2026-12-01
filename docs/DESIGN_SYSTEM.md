# Designsystem

Notch und Dock teilen eine ruhige, kompakte Formensprache. Die Notch hebt einen Inhalt hervor, das Dock stellt viele gleichrangige Ziele bereit. Das Settings Center nutzt lesbare Beschriftungen, konsistente Abstände und Statusmeldungen direkt an der jeweiligen Einstellung.

## Design Tokens

WPF-Ressourcen teilen die Rollen zwischen Settings Center, Dynamic Notch und Smart Dock. Die Tabelle zeigt die Basiswerte der hellen und dunklen Palette.

| Token | Dunkel | Hell |
| --- | --- | --- |
| Fensterfläche | `#111616` | `#F2F5F3` |
| Karte | `#1A2322` | `#FFFFFF` |
| Overlay | `#172120` | `#F9FDFB` |
| Text | `#EFF5F2` | `#17241F` |
| Sekundärtext | `#B0C2BC` | `#4D6259` |
| Rahmen | `#364542` | `#BCCBC3` |
| Akzent Jade | `#80EDC6` | `#13604C` |

- Segoe UI Variable mit Segoe UI als Fallback. Seitentitel nutzen standardmäßig 29 DIP, Abschnittstitel 16 DIP, Basistext 14 DIP und Sekundärtext 13 DIP. Die Einstellung zur Textgröße skaliert die Typografie des Settings Centers.
- Symbolgröße, Innen- und Außenabstände bestimmen die Dock-Tastengröße und verfügbare Plätze. Einstellungen skalieren Notch und Dock getrennt zwischen 80 und 140 %. Bei engen Arbeitsbereichen skaliert WPF den Inhalt auf den verfügbaren Platz.
- Windows, Hell, Dunkel und benutzerdefinierte Farben verwenden gemeinsame Farbrollen. Der Akzent folgt der Palette, der Windows-Akzentfarbe oder einem eigenen Hex-Wert. Pro Overlay sind Rahmen, Radius, Deckkraft und Schatten einstellbar. In Kontrastdesigns werden die Farbrollen aus Windows-Systemfarben abgeleitet und die Flächen sind deckend.

## Interaktion

- Die kompakte Notch nutzt eine runde Karte für Uhr, Medien oder einen aktuellen Systemhinweis. Die erweiterte Karte ordnet Cover, Metadaten, Zeitleiste und Medienaktionen vor den verfügbaren Systemreglern. Die obere Kante bleibt beim Wechsel an derselben Stelle.
- Dock-Icons zeigen App-Name, Fensterzahl und Aktivstatus im Tooltip und über UI Automation. Laufende Programme haben wahlweise einen Strich oder Punkt. Aktive Gruppen werden deutlicher markiert. Pins lassen sich im Dock ziehen oder im Settings Center über Schaltflächen umsortieren.
- Die Overlays nehmen beim Zeigerklick keinen Vordergrundfokus an. Einstellungen und Tastaturalternativen laufen im aktivierbaren Fenster.
- Die Notch beginnt einen neuen Größenübergang am sichtbaren Zwischenwert. Dock-Hover vergrößert das Symbol und seine unmittelbaren Nachbarn. Auto-Hide blendet den Wechsel zwischen Griff und Dock ein. Windows-Clientanimationen, Kontrastdesign, reduzierte Bewegung und die NexShell-Bewegungsoption bestimmen, ob Übergänge laufen. Die Geschwindigkeit skaliert die Dauer. Menüs und Vorschauen öffnen unmittelbar.
- Bei deaktivierten oder nicht verfügbaren Aktionen erscheinen Ursache und gegebenenfalls ein verständlicher nächster Schritt. Fehler werden durch Text oder Symbol und Text erkennbar.

## Produktivitätsfenster

- Die erweiterte Notch führt aktive Module in einer schmalen Aktionsreihe. Beim Dateidrag übernimmt die Drop-Zone temporär den Innenbereich. Der kompakte Kopf zeigt eine kleine Ablagezahl nur bei abgelegten Dateien und ohne konkurrierenden Hinweis.
- Das aktivierbare Fenster verwendet dieselben Rollen für Oberfläche, Akzent, Fokus, Typografie und Textgröße. Liste und Detailansicht teilen den Platz. Eine Textsuche filtert die Liste. Tastaturnutzer können Einträge auswählen, Aktionen auslösen und mit Esc schließen. Der Notizeditor erhält bei einer bewusst neu erstellten Notiz den Fokus.
- Systemhinweise bleiben in der Notch. Aufgabenhinweise zeigen eine Zahl. Die Titel stehen im Produktivitätsfenster. Beim Datei-Drop aus Explorer ändert NexShell den Vordergrundfokus nicht.

[Produktspezifikation](PRODUCT_SPEC.md) · [Phase 4](CUSTOMIZATION.md) · [Phase 5](PRODUCTIVITY.md) · [Abnahmetests](TESTING.md)
