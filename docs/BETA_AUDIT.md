# Beta-Audit 0.10.0

Stand 2. Dezember 2026. Ausgangspunkt war der saubere Commit a57c894. Der Audit priorisiert den echten Desktop, Installierbarkeit, Fehlergrenzen, Abhängigkeiten und reproduzierbare Regressionen. Normale Module bleiben in der Island oder im Dock. Für das Setup, das Settings Center und native Systemdialoge gelten die dokumentierten Ausnahmen.

| Bereich | Entscheidung und Korrektur |
| --- | --- |
| Desktop und Glas | Die künstliche Szene gehörte zu externen Screenshot-Testtreibern, die ein Vollbild-Testfenster aufbauten. Das Vorschau-Skript setzte lediglich ein getrenntes Profil. Die Anwendung akzeptierte zusätzlich eine Wallpaper-Testvariable. Dieser Einstieg ist entfernt. Nur ein expliziter Entwicklerparameter wählt noch ein getrenntes Profil. Die Beta erzeugt ausschließlich Island, Dock und auf Nutzeraktion vorhandene App-Oberflächen. |
| Rendering | Pro Monitor fragt die App über IDesktopWallpaper nur den live gesetzten Pfad und Layoutmodus ab. Kleinere, begrenzte Quellbilder dienen der Textur innerhalb der Overlay-Hülle. Farb- und Kontrastwechsel laden Bilder nicht pauschal neu. Solide, nicht lesbare oder nichtlokale Hintergründe verwenden das vorhandene Material ohne Bild. |
| Lebenszyklus | Die App behält WPF-Dispatcher, Core-Projektionen, Windows-Adapter und Kestrel-Trennung. Lokaler Update-Abruf ist abbrechbar und wird beim Schließen des Settings Center beendet. Transparente Module, Kürzel und Aufgaben bleiben in ihrer bestehenden Verwaltung. |
| Startup und Einstellungen | Vorschaustart bearbeitet keinen Run-Eintrag. Der Produktivstart verwendet direkt das lokale Benutzerprofil. Schema 11 ergänzt nur den Willkommensstatus. Versionen vor 11 behalten ihre Optionen und werden ohne erneutes Onboarding geöffnet. |
| Installation | Inno Setup pro Benutzer, selbstenthaltender x64-Payload, feste installierte Pfade und sichere Uninstall-Grenze. Das Paket wartet darauf, dass der Benutzer eine laufende Beta über das Tray beendet. |
| Sicherheit | PresentMon validiert diejenige Kopie, die der Launcher öffnet. Änderungen am Phone-Netzwerkdialog fangen Betriebssystemfehler ab und verlangen eine ausdrückliche Bestätigung beim Löschen. Keine neue lokale Freigabe und keine zusätzlichen Systemrechte. |

Die bestehende WPF-Hülle mit eigener Glasoptik bleibt sinnvoll. DWM-Systembackdrops und Windows Composition liefern optische Systemmaterialien, aber keine Grundlage zur sicheren beliebigen Bildverzerrung fremder Fenster in diesem Overlay. Eine Neuentwicklung oder ein Screen-Capture-Pfad würde den Umfang und Datenschutz verschlechtern. [IDesktopWallpaper](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-idesktopwallpaper) · [Rendering](RENDERING_RESEARCH.md)

Erneut bewerten, sobald es eine geeignete dokumentierte Kompositionsschnittstelle, reproduzierbare DWM-Stichproben oder einen konkreten Ressourcenbefund gibt. [Sicherheitsaudit](SECURITY_AUDIT.md) · [Leistung](PERFORMANCE_AUDIT.md) · [Abnahme](MANUAL_ACCEPTANCE.md)
