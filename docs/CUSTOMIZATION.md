---
aliases:
  - NexShell Phase 4
---

# Customization und User Experience

Seit 0.16.0 stehen die unabhängigen Bildschirmziele unter **Bildschirme**. Designprofile liegen unter **Design → Designprofile**, laufende Aktivitäten und ihr Start unter **Modi & Profile**. Unter **Smart Dock → Apps & Start** werden beide Pin-Listen separat bearbeitet. [Vollständige Zuordnung](SETTINGS_REDESIGN.md#verzeichnis-der-einstellungen)

Phase 4 erweitert die Windows-Anwendung auf Version 0.4.0. Das gleiche Settings Center steuert beide Desktop-Overlays. Änderungen werden sofort an den sichtbaren Overlays angezeigt, einschließlich Monitorwechsel, Größe, Abständen, Farbe und Deckkraft.

## Bedienung

| Bereich | Einstellungen und Verhalten |
| --- | --- |
| Darstellung | Windows, Dunkel, Hell und Benutzerdefiniert. Akzent aus der NexShell-Palette, von Windows oder als eigene Hex-Farbe. Eigener Hintergrund im benutzerdefinierten Modus. Einstellungen für Textgröße, reduzierte Bewegung und Animationsgeschwindigkeit. |
| Dynamic Notch | Kompakte Breite und Höhe, erweiterte Breite, Skalierung, Rahmen, Schatten und Randabstand. Bei 0 DIP liegt die Fensterhülle direkt am Arbeitsbereich. Mit Schatten bleibt Platz für dessen Auslauf. Hover und Einklappen haben getrennte Wartezeiten. Im Ruhezustand kann die Notch verschwinden. Globale Taste oder Layout-Vorschau öffnen sie bei aktiviertem Modul. |
| Smart Dock | DIP-Größen für Symbole, Lücken und Innenabstand. Unten links, mittig oder rechts mit konfigurierbarem Abstand. Aktivitätsanzeige als Punkt oder Balken. Uhr, Systemgruppe und zusätzliche laufende Apps separat einstellbar. In Auto-Hide bleiben ein anklickbarer Griff und optionales Hover verfügbar. Maximierte Fenster nutzen weiter den regulären Windows-Arbeitsbereich. |
| Pins | Bis zu 32 persistente Pins. Bei wenig Platz zeigt das Dock entsprechend weniger Einträge. **Weitere Apps** öffnet die App-Suche vorgefiltert mit allen Pins in ihrer Reihenfolge. Die laufenden Gruppen lassen sich über **Nur laufende Apps** weiter filtern. |
| Bildschirme | Gemeinsames Ziel für bestehende Konfigurationen, pro Overlay umstellbar auf den primären oder einen ausgewählten Monitor. Getrennte Ziele fallen auf den primären verfügbaren Monitor zurück und kehren bei Wiedererkennung zum gespeicherten Gerät zurück. |
| Profile | Standard, Midnight, Glass, Hell und Compact. Eigene Profile lassen sich benennen, anwenden, importieren, exportieren und entfernen. Ein Import legt ein Profil ab. Anschließend kann es ausdrücklich angewendet werden. |
| Allgemein | Windows-Sprache, Deutsch oder Englisch. Version, Build, Runtime, Bildschirmzahl und Log-Ordner. Optionaler Hintergrundstart und separater Autostart. Vollständiges Zurücksetzen erfordert Bestätigung. |

Die Suche links filtert Einstellungsseiten anhand der Beschriftungen und gängiger Suchbegriffe. Änderungen an Hex-Farben mit Enter übernehmen. Leere Farben bei Rahmen oder Overlay-Hintergrund übernehmen die Farbrolle des Themes.

## Globale Tastenkürzel

| Kürzel ab Werk | Aktion |
| --- | --- |
| Strg + Alt + Umschalt + N | Dynamic Notch öffnen oder schließen |
| Strg + Alt + Umschalt + D | Smart Dock anzeigen oder ausblenden |
| Strg + Alt + Umschalt + F | App-Suche öffnen |
| Strg + Alt + Umschalt + S | Settings Center öffnen |

Play/Pause, Weiter und Zurück sind belegbar. Im Settings Center das jeweilige Eingabefeld fokussieren und die gewünschte Kombination drücken. Strg oder Alt mit einem Buchstaben, einer Ziffer oder F1 bis F11 ist zulässig. Entf löst die Belegung. Ein belegter Akkord wird angezeigt und lässt sich erneut registrieren. Die Anzeige aktualisiert sich nach Verlassen des Eingabefelds. Die Dock-Sichtbarkeitstaste bleibt bei ausgeblendetem Dock verfügbar.

`RegisterHotKey` meldet nur ausdrücklich gewählte Kombinationen an ein Nachrichtenfenster. Modulbezogene Kürzel für Notch und Medien werden beim Abschalten des betreffenden Moduls freigegeben. **Globale Tastenkürzel aktivieren** schaltet alle Registrierungen gemeinsam aus. [Microsoft · RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)

## Architekturentscheidungen

| Entscheidung | Stand und Datum | Gründe, Alternativen und Neubewertung |
| --- | --- | --- |
| WPF-Farbrollen und Oberflächen pro Overlay | Umgesetzt · 2026-12-01 | `Theme` und `OverlayChrome` verwenden gemeinsame Farbrollen, einzeln überschreibbare Flächen und einen getönten Farbverlauf als Material. Das erhält Form und passive Bedienung der bereits verwendeten transparenten Fenster. Native Backdrops erneut prüfen, wenn ein direkter Prototyp an passiven WPF-Fenstern zuverlässig zeichnet und vergleichbar wenig Ressourcen benötigt. [Microsoft · System Backdrops](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/system-backdrop-controller) |
| Zwei unabhängige Ziel-IDs | Umgesetzt · 2026-12-01 | Die neue Zuweisung löst sich bei Bedarf vom gemeinsamen Schema-3-Ziel. Das native Fensterlayout arbeitet in Pixeln, der Inhalt in DIPs. Vertikale Anordnung und gleichzeitige Kopien pro Bildschirm erfordern eigene Layout-, Menüs- und Eingabeprüfungen. Neu bewerten, wenn diese Anwendungsfälle ausdrücklich priorisiert werden. |
| Auffindbare Pins per Überlauf | Umgesetzt · 2026-12-01 | Verfügbare Breite, DPI, Einstellungen und optionale Systemelemente begrenzen die sichtbaren Symbole. Die App-Suche stellt alle übrigen Pins dar. Eine horizontal scrollende Dock-Liste wurde wegen der Konflikte mit Hover, Auto-Hide und Drag-and-drop zurückgestellt. |
| Version 4 und typisierte Profildatei | Umgesetzt · 2026-12-01 | Ältere Dateien behalten gemeinsame Zielwahl, Pins und Modulzustände. Die Profildatei exportiert nur erlaubte Darstellungs- und Verhaltenswerte, maximal 16 KiB. Unbekannte Felder, doppelte Schlüssel, ungültige Werte und fremde Versionen werden zurückgewiesen. Pins, Bildschirm-IDs, Sprache, globale Hotkeys und Startkonfiguration bleiben lokale Einstellungen. Vollständige Sicherungsprofile bei konkretem Bedarf gesondert bewerten. |
| Windows-Autostart für aktuellen Benutzer | Umgesetzt · 2026-12-01 | Expliziter Opt-in schreibt das quotierte Anwendungskommando mit `--background` in den Run-Schlüssel des aktuellen Windows-Kontos. Ausschalten entfernt den NexShell-Wert. Bei einem künftigen paketierten Build die unterstützten Startup-Tasks prüfen. [Microsoft · Run und RunOnce](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys) |
| Live-Vorschau und Übersetzungen | Umgesetzt · 2026-12-01 | Die echten Overlays vermeiden eine abweichende Nachbildung. `Texts.json` speist WPF-Ressourcen, zugängliche Namen und formatierte Statustexte aus einem Katalog. Sprache und Formatierung können separat vom Windows-Standard gewählt werden. Eigene Namen, Medienmetadaten und Windows-Texte bleiben bei der Quelle. |

## Grenzen und Nachweise

Die Notch bleibt horizontal oben, das Dock horizontal unten. Je Overlay erscheint eine Instanz. Das Material **Getönt** verwendet einen WPF-Verlauf. Der Windows-Kontrastmodus nutzt Systemfarben und deaktiviert Oberflächentransparenz, Schatten und zusätzliche Bewegung. Windows-Taskleiste und AppBar-Konfiguration bleiben unverändert.

Windows-Kennungen für Monitore können sich bei Verbindung über einen anderen Adapter oder Anschluss ändern. Die Laufzeit fällt dann auf das Hauptdisplay zurück. Reale Misch-DPI-Wechsel, Hochformat, Hotplug, Standby, Narrator und kontrastbezogene Desktop-Abnahme bleiben zu prüfen. Dokumentierte simulierte und praktische Tests sowie die Speichermessungen stehen im Testprotokoll. [Tests und Messungen](TESTING.md)

[Architektur](ARCHITECTURE.md) · [Designsystem](DESIGN_SYSTEM.md) · [Projektstatus](PROJECT_STATUS.md)

## Widget-Aktionen ab 0.6.0

Optionale globale Kürzel öffnen Widget-Übersicht, Kalender oder Fokus-Timer und starten beziehungsweise pausieren die aktive Fokusphase. Sie verwenden die vorhandene Registrierung und Konfliktanzeige. Es werden keine neuen Standardkürzel registriert. Widget-Standort und Quellen bleiben außerhalb visueller Profile. [Integrated Widgets](WIDGETS.md)
