---
aliases:
  - NexShell 0.5.1
---

# Visual & UX Redesign

**Stand 2026-12-02 · lokale Vorschau zur visuellen Abnahme.**

| Bereich | Version 0.5.0 | Version 0.5.1 |
| --- | --- | --- |
| Dynamic Island | Passive Notch mit separatem Produktivitätsfenster | Medien, Quellenliste, Systemregler und die vier Produktivitätsmodule teilen eine randlose Hülle und dasselbe HWND. |
| Zeigersteuerung | Verzögertes Hover-Öffnen war optional | Eintritt und Austritt setzen das Animationsziel unmittelbar. Ein erneuter Eintritt kehrt die laufende Animation am sichtbaren Zwischenwert um. Klick, Tastenkürzel, Drag und Modulansicht schützen die beabsichtigte Interaktion. |
| Gestaltung | Jade und ein getönter WPF-Verlauf waren verbreitet | Neutrale Graphit- und Silbertöne. Optischer Rand mit verzerrter Hintergrundbildprobe, weicher Lichtkante und zeigerabhängiger Reflexion. |
| Smart Dock | Kacheln mit Hover pro Symbol und festen Nachbarfaktoren | Zusammenhängende Oberfläche mit nativen Icons, dezenten Aktivitätsmarkierungen, Entfernungskurve und seitlichem Packen ihrer Zwischenräume. |
| Einstellungen | Neun sichtbare Rubriken und zahlreiche sofort sichtbare Regler | Sieben Rubriken in der Standardansicht. Bildschirmdetails und Profile über **Erweitert** oder die Suche. Notch-, Dock- und Materialoptionen teilweise eingeklappt. Presets direkt unter **Darstellung**. Datenschutz und Löschen stehen unter **Produktivität**. |

## Bedienung

Die kompakte Island beginnt beim ersten Zeigerkontakt zu wachsen. Ein Verlassen der sichtbaren Hülle startet die Verkürzung. Klick oder globaler Shortcut fixiert die Medienansicht vorübergehend. Schaltflächen öffnen ein passendes Modul in derselben Hülle. **Zurück zur Island** und Esc führen zum Medien- oder Uhrzustand. Beim aktiven Modul ist die Hülle bewusst fixiert. Eingabe und Dateidrag haben Vorrang. Ein normaler Hover oder ein Hinweis übernimmt den Vordergrundfokus nicht. Das ausgewählte Modul ermöglicht Tastaturfokus. Beim Zurückgehen erhält das vorherige Fenster den Fokus zurück, soweit Windows es erlaubt. Bestätigungen für Löschen und Verwerfen erscheinen in der Island. Ein notwendiger Windows-Dateidialog bleibt ein Systemdialog.

Das Dock vergrößert Symbole kontinuierlich nach Zeigerabstand. Benachbarte Symbole rücken seitlich auseinander. Die unteren Kanten bleiben ausgerichtet. Außerhalb der Reichweite bleibt Skalierung 1. Bewegung wird nach dem Erreichen der Zielgeometrie abgemeldet. Reduzierte Bewegung deaktiviert die Magnifikation. Uhr und Datum bleiben im Island-Leerlauf und können zusätzlich im Dock eingeblendet werden. Uhreinstellung, App-Suche, Systemmenü, Pins, Overflow und Vorschauen sind weiterhin erreichbar.

## Konfiguration und Grenzen

Schema 6 übernimmt gespeicherte Nutzdaten, Pins, globale Kürzel, Ziele und Profile. Vorgaben, die früher wie das unveränderte Standardmaterial aussahen, wechseln zu Glas. Der alte Standardakzent Jade wechselt auf Neutral. Ein gespeicherter persönlicher Profilwert bleibt verfügbar. Die alten Wartezeiten werden auf 0 gesetzt. Auto-Collapse und Hover können bewusst abgewählt werden. Bestehende Dock-Uhrwerte bleiben wirksam. Die neuen Glyphen basieren auf WPF-Vektoren und Windows-Schriften.

Die Vorschau verwendet ein verzerrtes lokales Hintergrundbild als Lichtquelle. Bewegte Desktop-Fenster erscheinen durch normale Alpha-Komposition. Korrekte optische Verformung fremder Fenster in Echtzeit bleibt offen. Die Island nutzt weiterhin den bestehenden Vollbildschutz. Die Taskleiste und die Windows-Arbeitsbereiche werden nicht umkonfiguriert. [Rendering-Untersuchung](RENDERING_RESEARCH.md) · [Testprotokoll](TESTING.md)

Die endgültige visuelle Abnahme erfolgt lokal. Phase 6 Widgets wartet auf einen separaten Auftrag.

## Weiterentwicklung

Die lokale Phase 6 verwendet das 0.5.1-Redesign für alle Widget-Ansichten. Island First und Dock Second sind für neue Funktionen verbindlich. [Integrated Widgets](WIDGETS.md) · [Designsystem](DESIGN_SYSTEM.md)
