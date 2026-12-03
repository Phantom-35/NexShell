# NexShell 0.10.4 · Design Overhaul

Stand 3. Dezember 2026. **Status: zur Nutzerabnahme veröffentlicht.** Das stabile GitHub-Release 0.10.4 enthält das Windows-x64-Setup aus Commit `8bc5f45`. Es erhält den Upgrade-Pfad und die Korrektur für eingefrorene WPF-Transforms. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.4)

## Recherche und Entwurf

- Apple setzt Glas als eigene Ebene für Navigation und Bedienelemente ein. Inhalt braucht genügend Kontrast zur darüberliegenden Ebene. Die WWDC-Demonstrationen zeigen, wie abgerundete Elemente bei Größenwechseln ihre Hierarchie behalten. NexShell verwendet diese Prinzipien für die Navigation, den Fokus und kurze Übergänge ab dem sichtbaren Zustand. [Meet Liquid Glass](https://developer.apple.com/videos/play/wwdc2025/219/) · [Get to know the new design system](https://developer.apple.com/videos/play/wwdc2025/356/) · [Sidebars](https://developer.apple.com/design/human-interface-guidelines/sidebars) · [Adopting Liquid Glass](https://developer.apple.com/documentation/TechnologyOverviews/adopting-liquid-glass)
- Die offizielle RSI-Hilfe zeigt einen eigenständigen Produktauftritt im Hauptfenster und klar davon abgesetzte Einstellungen. Die Download-Seite lieferte in der Recherche keinen auswertbaren Launcher-Inhalt. Die Beurteilung beruht auf den offiziellen Produktdarstellungen und Hilfeseiten. Die Animationen eines laufenden Launchers wurden nicht geprüft. NexShell zeichnet das eigene Motiv aus Graphit, kühlem Licht und gestaffelten Glasbändern. [RSI Launcher](https://support.robertsspaceindustries.com/hc/en-us/articles/115013373508-Install-the-RSI-Star-Citizen-Launcher)
- Die beigefügte Referenz gibt die räumliche Komposition vor: freistehende Sidebar links, großer Titel und Vorschau rechts, kompakte Interaktionszeilen und diagonale Formen im Hintergrund. 0.10.1 hatte zwar flache Zeilen, aber weiterhin einen flächig abgetrennten Navigationsstreifen und keine vergleichbare visuelle Bühne.

## Präsentation und Interaktion

| Ebene | Umsetzung |
| --- | --- |
| Settings | Eigenes statisches WPF-Vektormotiv, Farbrollen für Bühne, Navigation und Vorschau, große Seitentitel und echte Größenaktionen. Die Vorschau zeigt eine schematische Hülle mit aktueller Palette und Größe. Die echten Overlays behalten ihre Live-Anbindung. |
| Controls | Gemeinsame Ressourcen für Eingaben, Kapselaktionen, Auswahl, Slider und Scrollbars. Settings-Schalter liegen rechts und behalten native Checkbox-Semantik. Ausklappbereiche nutzen einen eigenen Chevron. Native Fensterleiste für Windows-Snap, Systemmenü und DPI. |
| Motion | Gemeinsame interpolierte Kurve für Settings-Schalter, Seitenwechsel und Island-Übergänge. Keine Warteschlange beim Zustandswechsel. Bewegungsreduktion und Kontrastdesigns unterdrücken zusätzliche Animationen. |
| Island | Gemeinsame Steuerkapsel mit farblich erkennbarem Ziel, weniger Trennlinien, weicheres Cover und geteilte Eingaben für Produktivität, Widgets, Privacy, Phone und Gaming. Die Modulstruktur und Bestätigungszustände bleiben in der vorhandenen Hülle. |
| Dock | Gefasste Titellabels, eigener segmentierter Schnellzugriff und gemeinsame Slider. Audio, Netzwerk, Bluetooth und Display verwenden vorhandene Datenquellen. App-Icons und Magnification bleiben erhalten. |
| Clipboard | Separates Opt-in zu bereits aktiviertem Verlauf. Der kurze Hinweis meldet ausschließlich Bild oder Text, enthält keinen Inhalt und weicht anderen Hinweisen. Bearbeitung, Drop und Aufnahmeausschlüsse behalten Vorrang. |

## Technische Entscheidung

WPF bleibt die Präsentationstechnik. Zeichnung, Dynamik und Controls passen in die vorhandene native Fensterstruktur. WebView2 würde ein weiteres Laufzeit- und Fokusmodell sowie eine Brücke für Einstellungen einführen. Ein zusätzlicher GPU-Pfad wäre erst dann sinnvoll, wenn eine eigene Messung einen Qualitätsvorteil für die bestehenden passiven HWNDs zeigt. Die Settings-Zeichnung rendert nur innerhalb des Fensters. Island und Dock nutzen weiterhin das vorhandene begrenzte Wallpaper-Sampling und die Lichtkante. Fenster anderer Programme werden nicht erfasst oder gebrochen. Im hohen Kontrast wird das Motiv ausgeblendet.

## Abnahmegrenzen

Die drei Oberflächen teilen neue Ressourcen. Eigene Layouts für sämtliche einzelnen Widgets und Stream-Ansichten, Live-Bilder für Dock-Fenster und die komplette Umgestaltung des nativen Tray-Menüs sind nicht Bestandteil des gelieferten Stands. Das Dock zeigt tatsächliche Fenstertitel im bestehenden Host. Kompatibilitäts- und Integrationsprüfungen früherer Phasen bleiben in der [Abnahmematrix](MANUAL_ACCEPTANCE.md). Desktop-Ergebnisse und Messpunkte stehen unter [Tests](TESTING.md).
