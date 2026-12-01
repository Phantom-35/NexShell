# Designsystem

Notch und Dock teilen eine ruhige, kompakte Formensprache. Die Notch hebt einen Inhalt hervor, das Dock stellt viele gleichrangige Ziele bereit. Das Settings Center nutzt lesbare Beschriftungen, konsistente Abstände und Statusmeldungen direkt an der jeweiligen Einstellung.

## Design Tokens

Die Werte stammen aus der Foundation. WPF-Ressourcen teilen die Rollen zwischen Settings Center, Dynamic Notch und Smart Dock.

| Token | Dunkel | Hell |
| --- | --- | --- |
| Fensterfläche | `#111616` | `#F2F5F3` |
| Karte | `#1A2322` | `#FFFFFF` |
| Overlay | `#172120` | `#F9FDFB` |
| Text | `#EFF5F2` | `#17241F` |
| Sekundärtext | `#B0C2BC` | `#4D6259` |
| Rahmen | `#364542` | `#BCCBC3` |
| Akzent Jade | `#80EDC6` | `#13604C` |

- Segoe UI Variable mit Segoe UI als Fallback. Seitentitel und große Uhr verwenden 29 DIPs, Basistext 14 DIPs und Sekundärtext 13 DIPs.
- Dock-Tasten sind bei 100 % Größe 42 × 46 DIPs. Einstellungen skalieren Notch und Dock getrennt zwischen 80 und 140 %. Bei engen Arbeitsbereichen skaliert WPF den Inhalt auf den verfügbaren Platz.
- Hell, Dunkel und Windows-Systemmodus verwenden deckende Farbrollen in den Overlay-Karten. Jade, Blau, Flieder, Koralle und Bernstein sind wählbar. In Kontrastdesigns werden die Farbrollen aus Windows-Systemfarben abgeleitet.

## Interaktion

- Die kompakte Notch nutzt eine runde Karte für Uhr, Medien oder einen aktuellen Systemhinweis. Die erweiterte Karte ordnet Cover, Metadaten, Zeitleiste und Medienaktionen vor den verfügbaren Systemreglern. Die obere Kante bleibt beim Wechsel an derselben Stelle.
- Dock-Icons zeigen App-Name, Fensterzahl und Aktivstatus im Tooltip und über UI Automation. Laufende Programme haben einen kurzen Strich, aktive Gruppen einen längeren. Pins lassen sich im Dock ziehen oder im Settings Center über Schaltflächen umsortieren.
- Die Overlays nehmen beim Zeigerklick keinen Vordergrundfokus an. Einstellungen und Tastaturalternativen laufen im aktivierbaren Fenster.
- Die Notch animiert Größe und Details über 195 ms. Neue Übergänge beginnen am sichtbaren Zwischenwert. Die Einstellung für reduzierte Bewegung schaltet die Übergänge ab. Dock-Hover vergrößert den Button mit 125 ms Übergang.
- Bei deaktivierten oder nicht verfügbaren Aktionen erscheinen Ursache und gegebenenfalls ein verständlicher nächster Schritt. Fehler werden durch Text oder Symbol und Text erkennbar.

[Produktspezifikation](PRODUCT_SPEC.md) · [Abnahmetests](TESTING.md)
