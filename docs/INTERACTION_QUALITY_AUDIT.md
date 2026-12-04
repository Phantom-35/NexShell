# Interaktionsqualität 0.10.8

Stand 4. Dezember 2026. **Island First und Dock Second** bleiben die Regel. Die Windows-inspirierten Systemkacheln sind eine funktionsbezogene Ausnahme. Gemeinsame Oberflächen und freie Symbole prägen Island, übrige Dock-Ansichten und Settings.

| Auditbefund | Korrektur |
| --- | --- |
| Das CheckBox-Template im Settings Center zeichnete bei Fokus den Rahmen um `SwitchRow`. Ein Klick konnte denselben breiten Fokusrahmen wie Tastaturbedienung auslösen. | WPF-Tastaturfokus gehört zu einer kleinen Markierung am eigentlichen Schalter. Hover und Pressed betreffen den Track. Der vorhandene bewegliche Thumb bleibt geschützt und reagiert sofort. |
| Die Settings-Navigation und ComboBox-Zeilen erbten kräftige gefüllte Auswahl- und Hoverflächen. | Dezente Zeilenfarben mit kleinerem Radius. Auswahl bleibt sichtbar und Tastaturfokus bleibt getrennt. |
| Größenwahl in der Island-Vorschau verwendete einen Rundcontainer und darin nochmals Kapseln. | Die typografische Auswahl steht auf einer gemeinsamen freien Zeile. Schriftgewicht, Akzent und UI-Automation kennzeichnen den aktiven Wert. |
| Die Widget-Übersicht erbte die gefüllte Button-Kapsel für jedes Ziel. | Dieselbe flache Textaktionsrolle wie in den anderen Modulen. |
| Die Medienquellenauswahl verwendete dieselbe gefüllte Kapsel für jede Quelle und den Rückweg. | Freie, links ausgerichtete Einträge mit a11y-Namen und dem gemeinsamen Tastaturfokus. |
| In Island-Modulen und bei geschlossenen Dock-Fenstergruppen lagen noch wirkungslose lokale Hintergründe auf frei stehenden Controls. | Modulstatus wird über Symbolfarbe und die bestehende Statussemantik gesetzt. Für Dock-App-Aktivität ist der Unterstrich beziehungsweise Punkt maßgeblich. |
| Die erste 0.10.8-Glasprobe überdeckte den Untergrund weiterhin zu stark und war hinter dem Control Center unruhig. | Hintergrundfarbe beeinflusst die Glasbelichtung stärker. Das Control Center trennt seine ruhigere dichte Lesefläche von der eigentlichen Dock-Glashülle. |

Seitenwechsel übernehmen die vorhandene kurze Kurve. Control-Center-Inhalt bewegt sich dabei fünf DIP, Hitbox und Panelgröße bleiben stabil. Die Materialüberblendung lebt innerhalb der vorhandenen Geometrieanimation. Toggle-Aktionen verzichten auf eine zusätzliche Zeilenanimation. Windows-Kontrastdesigns und reduzierte Bewegung haben Vorrang. [Apple-Zeigerzustände](https://developer.apple.com/design/human-interface-guidelines/pointing-devices) · [Apple-Motion](https://developer.apple.com/design/human-interface-guidelines/motion) · [Apple-Buttons](https://developer.apple.com/design/human-interface-guidelines/buttons)

Die Sichtprüfung arbeitet mit lokal abgelegten neutralen Artefakten. Screenshots bestätigen sichtbare Zustände. Hardware- und Gerätevarianten sowie langfristige Frameanalyse haben einen eigenen offenen Prüfstatus. [Laborprotokoll](TESTING.md)
