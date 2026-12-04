# NexShell 0.12.0 Beta 1

Stand 4. Dezember 2026. **Island First und Dock Second** bleiben verbindlich. Der native Hintergrund sitzt hinter dem vorhandenen WPF-Inhalt. Island und Dock behalten ihre Navigation und Eingabeflächen.

## Live-Glas und technische Entscheidung

0.11.0 kombinierte Alpha-Transparenz mit analytischen Lichtkanten. Schrift und feine Linien anderer Fenster blieben durch dieses Material scharf. Das deckende rechteckige Ergebnis aus dem älteren Acrylic-Versuch am Layered-HWND war ebenfalls ungeeignet. Das Wallpaper-Sampling ist bereits seit 0.11.0 aus dem Produkt entfernt.

**Entscheidung vom 4. Dezember 2026 · übernommen.** WPF behält Darstellung, Eingaben, Animationen und Barrierefreiheit. Windows Composition liefert daneben den Live-Hintergrund. Pro sichtbarer Hülle hängt ein passiver, taskleistenfreier HWND unter dem jeweiligen WPF-HWND. Er verwendet `DWMWA_USE_HOSTBACKDROPBRUSH` und einen `HostBackdropBrush` hinter einem abgerundeten Composition-Clip. Das WPF-Layout gibt die physische Position, Größe und den gerundeten Radius vor. Aktualisierungen werden an der Render-Priorität des Dispatchers zusammengefasst. Dasselbe HWND akzeptiert weder Fokus noch Eingaben. NexShell erhält keine Hintergrundtextur und liest keine fremden Fensterpixel. [Microsoft zum DWM-Attribut](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute) · [Microsoft zu Composition-Brushes](https://learn.microsoft.com/en-us/windows/apps/develop/composition/composition-brushes)

Das Material sitzt auf kompakter und erweiterter Island einschließlich Modulen, Status und Bestätigungen, Smart Dock, Start mit App-Suche, Control Center, Detailseiten und integrierten Kontextaktionen. Fenstervorschauen behalten DWM-Livebilder und nutzen dieselbe Glashülle. Dock-Hinweise und WPF-Tooltips innerhalb der Overlays nutzen die Hinweisvariante. Das Settings Center bleibt eine eigene, konventionelle Windows-Oberfläche mit eigenem Hintergrundmotiv. Windows-Transparenz aus, Kontrastdesigns und fehlgeschlagene native Komposition führen zur jeweiligen bisherigen Ersatzdarstellung. iPhone Black bleibt deckend. Ein echtes Albumcover bleibt eine eigene Vordergrundebene.

**Geometrische Brechung · offen für das Produkt.** Ein separater HLSL-Shader auf WPF Shader Model 3 verschiebt die Kanten eines selbst erzeugten Schwarz-Weiß-Testbildes messbar, während die Mitte gleich bleibt. Der Layered-HWND kann aber nur seinen eigenen Visual-Inhalt als Shader-Eingabe bereitstellen. DirectComposition und Direct2D können Visuals bzw. bereitgestellte Texturen bearbeiten. Der dokumentierte HostBackdrop-Pfad stellt NexShell hierfür keine zugängliche Textur der fremden Hintergrundfenster bereit. Desktop Acrylic und Windows App SDK erlauben native Materialien. Ein Wechsel zu ihnen würde den fehlenden Zugang zu einer frei abtastbaren Hintergrundtextur nicht belegen. Die sichtbaren Kantenreflexe im Produkt entstehen analytisch. Eine Neubewertung erfordert eine dokumentierte Composer-Funktion für Displacement am HostBackdrop selbst. [Microsoft HostBackdrop](https://learn.microsoft.com/en-us/uwp/api/windows.ui.composition.compositor.createhostbackdropbrush) · [DirectComposition-Effekte](https://learn.microsoft.com/en-us/windows/win32/directcomp/effects) · [System-Backdrops](https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops)

## Desktop-Nachweis

Windows 11 Home Build 26300, RTX 4060. Die Windows-Tests verwenden ausschließlich eigens gestartete neutrale Farbfenster und ihr feines Schwarz-Weiß-Raster. Nach einem Farbwechsel dahinter ändern sich die tatsächlichen Ausgabepixel der Glashüllen. Ein temporäres Ausblenden der nativen Ebene liefert am selben Punkt den Alpha-Vergleich. Die Messgröße ist der maximale Abstand im Grünkanal innerhalb von zwölf Bildpunkten. Ein kleines Ergebnis mit nativer Ebene bedeutet, dass die feinen Linien wirksam verschwimmen.

| Oberfläche | Desktop-Nachweis |
| --- | --- |
| Dock, Start, Control Center, Bluetooth, kompakte und erweiterte Island | Ausgabepixel reagieren auf Blau, Weiß und Cyan. Streifenkontrast Alpha → Live-Blur: Dock 112 → 1, Start 104 → 0, Control Center 112 → 1, Bluetooth 112 → 0, kompakte Island 112 → 3, erweiterte Island 102 → 0. |
| Fenstervorschau | Echter Zeiger auf Dock-App, Glasebene vorhanden, zwei DWM-Vorschaubilder eines getrennten neutralen Testprozesses farblich geprüft. Übergang zum Bild, Aktivierung und Schließen, erneutes Hover und Deaktivierung funktionieren. |
| iPhone Black | Material nach Live-Wechsel deckend schwarz. |
| Shader-Prototyp | Schwarzer Bereich verschiebt sich am Rand, die entsprechende weiße Stelle in der Mitte behält ihren Wert. |

Die Wallpaper-Grenze und das Speicherziel ändern diese Abnahmekriterien nicht. Längere Framezeiten-, GPU-/DWM- sowie Mixed-DPI-, Multi-Monitor- und Remote-Desktop-Tests bleiben offen. [Messverfahren](PERFORMANCE_AUDIT.md) · [Taskleisten-Labor](TASKBAR_RECOVERY_LAB.md)

Die Surface-Prüfungen laufen mit `--desktop-glass`, `--desktop-preview` und `--desktop-displacement` auf dem Testprogramm `NexShell.Desktop.Tests.exe`. Eine zweite laufende NexShell-Instanz kann die Zeigerprüfung am selben Desktop überlagern. Zur persönlichen Abnahme ein helles Fenster mit feiner Schrift hinter Dock oder Island bewegen. Anschließend NexShell Start, das Control Center und die Fenstervorschau öffnen. **Allgemein → Updates** führt auf dem Beta-Kanal zur signierten Vorschau.

## Nachprüfung nach Beta 1

Am 4. Dezember 2026 reproduzierte `--desktop-glass-placement` eine stehen gebliebene Glasebene beim Verschieben eines Fensters ohne Größenänderung. Der Renderer beobachtet jetzt Positions- und DPI-Ereignisse des WPF-Fensters zusätzlich zum Layout. Der Desktop-Test prüft die tatsächlichen Fensterrechtecke über Windows-Handles und kontrolliert den vorgesehenen Ein-Pixel-Rand. Verschieben bei unveränderter Größe, Monitorwechsel in beide Richtungen, Verbergen, Wiedereinblenden und Schließen bestanden auf zwei aktiven Monitoren mit jeweils 96 DPI. Gemischte DPI und Remote Desktop sind offene Prüffälle.

Das Dock blendet den nativen Layer eines geschlossenen Panels aus und verwendet ihn beim nächsten Öffnen wieder. Beim Deaktivieren oder Schließen des Docks wird die Ressource freigegeben. Das betrifft die gemeinsame Dock-Fläche für Launcher, Control Center und Kontextaktionen. [Leistungsmessung](PERFORMANCE_AUDIT.md)

## Paket und Update

GitHub Actions und lokaler Release-Build für Commit `0300944` waren erfolgreich. Der Updater aus 0.11.0 wählte die Beta aus den öffentlichen GitHub-Metadaten, akzeptierte die NexShell-Signatur und lud den vollständigen Installer mit passendem SHA-256. Das Settings Center der installierten 0.11.0 zeigte die Aktion „Herunterladen und installieren“. Der Upgrade-Test mit separater Produkt-ID bestätigte Guard, automatischen Neustart, unveränderte Einstellungen und echte native Material-HWNDs aus dem installierten Build. Die öffentliche Beta verwendet die bestehende separate NexShell-Update-Signatur. Stable bleibt auf 0.10.5. [Beta-Release](https://github.com/Phantom-35/NexShell/releases/tag/0.12.0-beta.1) · [GitHub Actions](https://github.com/Phantom-35/NexShell/actions/runs/47356972354)
