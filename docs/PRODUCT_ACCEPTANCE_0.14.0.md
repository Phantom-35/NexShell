# NexShell 0.14.0 · Settings Center, App-Symbol und Island

Stand 5. Dezember 2026. **Island First und Dock Second** bleiben die Produktregeln. Das Settings Center bleibt ein reguläres Windows-Fenster.

## Informationsarchitektur

| Bereich | Häufige Aktionen | Vertiefende Einstellungen |
| --- | --- | --- |
| Übersicht | Island- und Dock-Vorschau, Erscheinungsbild, laufendes Arbeitsprofil, Monitore, Updates | Sichtbarkeitsschalter stehen auf den jeweiligen Produktseiten. Die Anzeige des Zielmonitors steht unter System. |
| Dynamic Island | Sichtbarkeit, Größe, Material, Hover und direkter Vorschau-Umschalter | Geometrie, Schnellaktionen, Medien und Systemhinweise behalten ihre Optionen. |
| Smart Dock | Sichtbarkeit, Größe, Monitor, App-Pins und Taskleisten-Rückbau | Launcher-Lernen, Layout und Fensterverhalten bleiben konfigurierbar. App-Pins nutzen den Icon-Cache des Docks. |
| Design | Farbschema und visuelle Presets | Akzent, Bewegung und individuelle Werte bleiben erhalten. Gestaltung speichern, importieren und exportieren steht unter Profile. |
| Modi & Profile | Gaming, Fokus, eigene Arbeitsprofile und Übersicht der ausgewählten Apps | Bearbeitung und Performance-Quellen öffnet der Nutzer gezielt. Apps nutzen dieselben Windows-Icons wie die Pins. |
| Module | Produktivität, Aktivitäten sowie Verbindung und Datenschutz | Widgets, Phone Connect, Datenschutz, Streaming, Dateiablage, Clipboard, Notizen und Aufgaben behalten Einstellungen und Freigabewege. |
| System | Sprache, Start, Softwareupdate, Über NexShell | Bildschirme, Tastenkürzel, Diagnose und Reset bleiben erreichbar. |

Die Suche über `Strg+F` liefert benannte Ziele aus tatsächlichen Controls. Deutsche und englische Bezeichnungen sowie Synonyme wie „Recovery“, „Framerate“ und „Update“ führen zur jeweiligen Stelle. Ein Treffer öffnet seine Vorfahren und scrollt zum Ziel. Das bisherige globale **Erweitert** ist entfallen. Kein Einstellungswert musste umbenannt oder migriert werden. Schema 13 und die vorhandene Speicherung bleiben erhalten.

## Gestaltung und Markenidentität

Ein gridbasiertes Kontrollzentrum, eine durchgehende Formularansicht und eine Einstiegseite mit Seitennavigation wurden anhand von Hierarchie und Bedienwegen verglichen. Die Einstiegseite wurde gewählt. Die Vorschauflächen spiegeln Uhr, Maßstab und Material der echten Oberflächen wider. Die abstrakte Lichtform bleibt auf die Übersicht beschränkt. Die native Titelleiste erhält die üblichen Windows-Fensteraktionen. [Windows Design](https://learn.microsoft.com/en-us/windows/apps/design/) · [Apple Layout](https://developer.apple.com/design/human-interface-guidelines/layout)

Für das Markenzeichen standen ein offenes Winkelzeichen, ein geschlossenes N und ein N mit separatem Island-Balken zur Auswahl. Die dritte Form ist auch bei 16 Pixeln eindeutig und verweist auf die Dynamic Island. Das Graphit-Silber-Zeichen hat eine [Vektor-Masterdatei](../src/NexShell.Desktop/Assets/NexShell.svg), ein Wortmarken-Layout im Settings Center und neun ICO-Größen. 16, 20 und 24 Pixel nutzen stärkere Striche und mehr Trennung. Generierung mit `python scripts/Build-BrandIcon.py` und Pillow. Zur Laufzeit werden die fertigen Ressourcen verwendet.

`ApplicationIcon` integriert das ICO in die EXE. Settings-Fenster und Tray beziehen das Symbol aus derselben Ressource. Setup und Uninstaller tragen die Marke. Verknüpfungen und die Installierte-Apps-Anzeige verweisen auf die Produkt-EXE. AppId, Dateiname und Verknüpfungspfad behalten ihre Identität. Explorer verwaltet seinen eigenen Icon-Cache.

## Navigation und kompakte Island

Die kompakte Island priorisiert die tabellarische Uhr links. Das bisherige Namensschild und das Uhrsymbol entfallen in diesem Zustand. Rechts erscheinen echte Mediengrafik, Gaming-Messwerte und vorhandene Aktivitätsindikatoren. Systemmeldungen behalten ihre eigene Darstellung.

Die bisherige Navigationssperre konnte vom kombinierten Außenklick-/Fokuskanal gelöscht werden. Beim Schließen eines Moduls wurde zudem zuerst der Editorfokus abgegeben. Jetzt beginnt der Schutz vor dem Abbau des Inhalts. Ein Fokuswechsel während des Schutzes beendet die Ansicht nicht. Der Schutz berücksichtigt Animationsdauer und einen DPI-skalierten Bewegungsspielraum. Der Zeiger kann unbewegt außerhalb der kleiner gewordenen Form bleiben. Eine neue Zeigerbewegung reaktiviert das gewöhnliche Hover-Verhalten. Außenklick, Escape und ausdrückliches Einklappen bleiben getrennte Auslöser.

## Nachweise und Grenzen

- Visuelle Windows-Prüfung mit getrenntem Profil. Ausgangsübersicht 0.13.0 und neue Übersicht, kompakte Uhr, Windows-Fenstersymbol und eingeklappte Modulansicht im laufenden Build betrachtet.
- Der interaktive WPF-Desktop-Test prüfte echte Mausklicks bei Rücknavigation aus Notiz- und Aufgabeneditor sowie Kalender. Der Zeiger blieb außerhalb der Zielgeometrie unverändert und bewegte sich anschließend um einen Pixel. Wiederbetreten, anschließendes Verlassen und Außenklick bestanden. Kalender lief mit reduzierter Bewegung.
- Die WPF-Prüfungen öffnen die sieben Hauptseiten, suchen einen englischen Begriff im deutschen Fenster, navigieren zur FPS-Option und finden den Recovery-Befehl. Sie prüfen alle neun ICO-Frames sowie Tray- und Fenster-Ressource.
- Unterschiedliche System-Skalierungen, Start/Suche nach Icon-Cache-Aktualisierung, sämtliche Live-Integrationen und die Crash-Recovery-Matrix benötigen zusätzliche manuelle Abnahme. Das Taskleistenverhalten bleibt experimentell. [Taskleisten-Prüfbericht](PRODUCT_ACCEPTANCE_0.13.0.md)

## Veröffentlichung und Installation

- Release-Build und Windows-CI aus `16a881a` mit 0 Fehlern, 0 Warnungen, 88 Kernprüfungen und drei WPF-Prüfgruppen bestanden. Der zusätzliche Windows-Test bestätigte tatsächlichen Live-Blur, iPhone Black und die Fokus-Timer-Anzeige. [Windows-CI](https://github.com/Phantom-35/NexShell/actions/runs/47537125022)
- Das isolierte Upgrade von 0.13.0 wartete auf die Programmfreigabe und startete 0.14.0 anschließend selbst. Einstellungen inklusive benutzerdefiniertem Arbeitsprofil blieben bytegenau erhalten. Windows konnte aus installierter EXE, Setup und Uninstaller Icons extrahieren. Die Startmenü-Verknüpfung verwies auf das Icon der installierten EXE. Windows-Suche und Tray-Darstellung bei abweichender DPI wurden dabei nicht praktisch geprüft.
- Die regulär installierte 0.13.0 zeigt den direkten Installer-Button für die Beta. Deren Update-Code verifizierte die veröffentlichte RSA-PSS-Signatur und den vollständigen Download mit SHA-256. Der stabile Kanal bleibt bei 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.14.0-beta.1)
