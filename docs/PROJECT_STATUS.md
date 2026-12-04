# Projektstatus

**4. Dezember 2026 · 0.12.0 Beta 1.** Paket aus Commit `0300944` veröffentlicht. Natives Live-Glas über realen Fenstern, Dock-Vorschau mit zwei echten DWM-Livebildern und GPU-Displacement einer Testtextur geprüft. Release-Build ohne Warnungen, 83 Core-Prüfungen, beide WPF-Prüfgruppen und drei interaktive Desktop-Nachweise bestanden. Die installierte 0.11.0 findet das neue Paket und prüfte die Update-Signatur. Eine getrennte Testinstallation startete nach dem Upgrade mit bytegenau erhaltenen Einstellungen. Stable bleibt 0.10.5. Live-Brechung fremder Fenster und die isolierte VM-Abnahme des Taskleisten- und Rückbauversuchs bleiben offen. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.12.0-beta.1) · [Produktabnahme](PRODUCT_ACCEPTANCE_0.12.0.md) · [Taskleisten-Labor](TASKBAR_RECOVERY_LAB.md)

**4. Dezember 2026 · 0.11.0 Beta 1.** Paket aus Commit `9c97aed` veröffentlicht. 82 Core-Prüfungen, WPF-Prüfungen, echte Dock-Zeigerbewegung und der Desktop-Materialvergleich bestanden. Die isoliert installierte Beta startete mit bytegenau erhaltenem Profil. Die regulär installierte 0.10.10 bot die direkte Installation an. Öffentliche Signatur und Paketdownload wurden mit dem 0.10.10-Updater geprüft. Der vollständige experimentelle Taskleisten-Ersatz bleibt gesperrt. Stable bleibt 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.11.0-beta.1) · [Produktabnahme](PRODUCT_ACCEPTANCE_0.11.0.md)

**4. Dezember 2026 · 0.10.10 Beta 1.** Setup aus Commit `165d64c` veröffentlicht. Korrigiert den Absturz der WPF-Schaltervorlage in 0.10.9 Beta 1. Alle Control-Center-Seiten mit der Produktkomponente geöffnet. 82 Regressionstests und der WPF-Template-Test bestanden lokal und in GitHub Actions. Die produktiv installierte 0.10.8 bot die direkte Installation an. Öffentlicher Download und Signatur sowie der isolierte Neustart nach Upgrade von 0.10.9 wurden geprüft. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.10-beta.1) · [Desktop-Prüfung](TESTING.md)

**4. Dezember 2026 · 0.10.9 Beta 1.** Setup aus Commit `d06834e` veröffentlicht. Die installierte 0.10.8 bot die direkte Installation an. Öffentlicher Download und Update-Signatur wurden mit der 0.10.8-Implementierung geprüft. Ein isoliertes Upgrade startete 0.10.9 mit bytegenau erhaltenen Einstellungen. Release und CI bestanden mit 82 automatisierten Prüfungen. Der stabile Kanal bleibt bei 0.10.5. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.9-beta.1) · [Design-Audit](VISUAL_QUALITY_AUDIT_0.10.9.md)

**4. Dezember 2026 · 0.10.8 Beta 1.** Setup aus Commit `02827f4` auf GitHub veröffentlicht. Die installierte 0.10.7 bot den direkten Updatepfad an. Öffentlicher Download, Signatur und isoliertes Upgrade mit Neustart wurden geprüft. 80 automatisierte Prüfungen bestanden. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.8-beta.1) · [Glas](LIQUID_GLASS_RENDERER.md) · [Control Center](NATIVE_CONTROL_CENTER.md) · [Interaktionsaudit](INTERACTION_QUALITY_AUDIT.md)

**3. Dezember 2026 · 0.10.7 Beta 1.** Aus Commit `5b5227a` auf GitHub veröffentlicht. Die installierte 0.10.6 fand die Beta und bot die direkte Installation an. Download und Paketsignatur waren gültig. Das Upgrade auf 0.10.7 gelang mit Datenerhalt in einer getrennten Windows-Installation. Release-Build und GitHub Actions bestanden mit 78 automatisierten Prüfungen. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.7-beta.1) · [Launcher](INTELLIGENT_LAUNCHER.md) · [Audit](VISUAL_QUALITY_AUDIT.md)

**3. Dezember 2026 · 0.10.6 Beta 1.** Aus Commit `628208c` auf GitHub veröffentlicht. Die Beta enthält Außenklick für gewöhnliche Overlay-Ansichten, kompakte Schnellsteuerungen, Fokusphase mit optional ausgeblendetem Dock und Albumtönung. Release-Build mit 0 Warnungen und 0 Fehlern, 75 von 75 Prüfungen sowie öffentlicher Download und getrenntes Windows-Upgrade geprüft. [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.6-beta.1) · [Entwicklungsbericht](UX_REFINEMENT_0.10.6.md) · [Prüfprotokoll](TESTING.md)

**3. Dezember 2026 · 0.10.5.** Als stabiles [GitHub-Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.5) veröffentlicht. Das Interaktionspaket enthält stabile Dock-Klickflächen, fest bemessene App-Suche, Island-Schnellaktionen und die eingebaute Installation für nachfolgende signierte Updates. Setup aus Commit `2903c8f`. Öffentlicher Release-Endpunkt und Paketsignatur sind geprüft. [Entwicklungsbericht](INTERACTION_STABILITY.md) · [Vertrauensmodell](UPDATE_SYSTEM.md)

**3. Dezember 2026.** 0.10.4 ist als stabiles GitHub-Release zur visuellen Nutzerabnahme veröffentlicht. Der öffentliche Update-Endpunkt meldet das Windows-x64-Setup und dessen SHA-256-Prüfsumme. Auf 0.10.3 folgen eine eigene Settings-Bühne, Live-Größenvorschauen, übergreifende Controls und ein optionaler Kopierhinweis ohne Inhalte. [Design Overhaul](DESIGN_OVERHAUL.md) · [Release](https://github.com/Phantom-35/NexShell/releases/tag/0.10.4)

**Stand 2026-12-02.** 0.10.2 korrigiert die stabile Update-Suche. 0.10.1 wurde als stabiles GitHub-Release mit Windows-x64-Setup und SHA-256-Datei veröffentlicht. Die UX-Änderungen für Settings, Island und Dock sind enthalten. [UX-Polish-Bericht](UX_POLISH.md) · [Update-Hinweis](UPDATE_SYSTEM.md) Der Ausgangsstand 0.9.0 ist als a57c894 nachvollziehbar. [Beta-Audit](BETA_AUDIT.md) · [Installer](INSTALLER.md) · [Offene Abnahme](MANUAL_ACCEPTANCE.md)

## Erledigt

- 0.10.3 behebt den Startabsturz im Settings Center. WPF-Schalter erhalten bei Bedarf eine veränderbare Kopie ihres eingefrorenen Template-Transforms. [Tests](TESTING.md)

- Windows-Setup pro Konto, selbstenthaltender x64-Publish, reproduzierbarer Build, Startmenü, Ersteinrichtung, Update-Hinweis und Diagnoseexport. Praktische QA-Installation, Upgrade, Downgrade-Schutz und Deinstallation mit Datenerhalt. [Installer](INSTALLER.md) · [Tests](TESTING.md)

- Ausführbare WPF-Anwendung für Windows 11 x64 mit Dynamic Notch, schwebendem Smart Dock und zentralen Einstellungen. Das Buildziel ist .NET 10 Desktop ab Windows-Build 26100.
- Instanzschutz mit Wiederöffnen des vorhandenen Settings Centers, Tray, geordnetem Beenden, lokalem Logging und wiederherstellbaren Einstellungen.
- Designsystem mit Windows, Hell, Dunkel und benutzerdefiniertem Modus, fünf Presets, eigenen Profilen und unabhängigen Overlay-Einstellungen. Live-Vorschau, Einstellungssuche, Textskalierung, Deutsch und Englisch. [Customization](CUSTOMIZATION.md)
- Unabhängige Monitorwahl, Positionierung im Arbeitsbereich, Dock-Ausrichtung unten links, mittig oder rechts und bis zu 32 Pins mit Überlauf. Die Windows-Taskleiste bleibt im Koexistenzmodus. [Smart Dock](SMART_DOCK.md)
- Konfigurierbare systemweite Kürzel mit Konfliktmeldung, expliziter Autostart für den aktuellen Benutzer und Layout-/Gesamtreset. [Customization](CUSTOMIZATION.md)
- Dateiablage per Windows-Drag-and-drop, optionaler verschlüsselbarer Zwischenablageverlauf, Notizen mit Autosave und Aufgaben mit Notch-Erinnerungen. In 0.5.1 sind die Produktivitätsansichten über die Island, Einstellungen und optionale globale Kürzel erreichbar. [Productivity](PRODUCTIVITY.md)
- Release-Build mit 0 Warnungen und 0 Fehlern sowie 74 bestandenen Prüfungen, einschließlich der echten Loopback-TLS-Verbindung und beider Transferrichtungen. [Tests und Messungen](TESTING.md)
- Gaming-Island, lokale Hardware- und Messsitzungen sowie optionale PresentMon-Quelle. [Messquellen](HARDWARE_MONITORING.md)
- Datenschutzansicht mit Standardmikrofon-Steuerung, lokaler Kameravorschau, OBS-v5-Client und autorisierten Chat-Adaptern. [Datenschutz](PRIVACY.md) · [Streaming](STREAMING.md)
- Phone Connect mit lokaler WPF-Ansicht, privatem HTTPS, sitzungsgebundenen Transfers und lokal begrenzter Fernsteuerung. [Sicherheitsmodell](PHONE_CONNECT_SECURITY.md)
- Vier einzeln schaltbare Widgets, Kalenderterminliste mit lokalen Aufgaben, Wetter-Opt-in und Fokus-Timer neben Medien. Island First und Dock Second gelten projektweit. [Widget-Bericht](WIDGETS.md)
- Obsidian-Notizen an Scope, Entscheidungen und Ergebnisse angepasst. [Vault-Start](START.md)
- Windows-App-Katalog, Drag-and-drop, laufende Fenster mit Gruppen und aktivem Indikator, Fensterwechsel, Minimieren und Wiederherstellen, Uhr, Auto-Hide und integrierte Fenstertitel. App-Suche, Fenstergruppen und System-Schnellsteuerung befinden sich im Dock selbst. [Smart Dock](SMART_DOCK.md)
- Ereignisbasierte Dynamic Notch mit echter Mediensteuerung, Core Audio, Energiehinweisen, optionalem Bluetooth-Status und einer Capability-Prüfung für interne Helligkeit. Die priorisierten Hinweise und umschaltbaren Notch-Module bleiben in Einstellungsschema 5 erhalten. [Dynamic Notch](DYNAMIC_NOTCH.md)

## Offene Entscheidungen und Nachweise

| Thema | Benötigter Nachweis oder Entscheidung |
| --- | --- |
| Fenstertechnik | Reale Misch-DPI- und Hotplug-Prüfung, Explorer-Neustart sowie Abnahme auf Windows-Build 26100. |
| Bedienbarkeit | Komplettdurchlauf mit Narrator und Windows-Kontrastdesigns. |
| Medien und Hardware | Spotify, Notebook-Akku und Helligkeit, physisches Bluetooth-Pair und Standby/Wiederaufnahme auf geeigneter Hardware abnehmen. |
| Windows-Shell | AppBar und Taskleisten-Ersatz sind Untersuchungen. Für eine optionale Änderung fehlen der live geprüfte Rückbau und eine geeignete Testumgebung. |
| Performance | Phase 6 ergänzt den direkten Vergleich mit 0.5.1, einen Lauf mit 24 Widget-Wechseln, Managed-Heap-Zeitreihe sowie GPU-Engine-Stichproben. Phase 7 ergänzt Windows-Stichproben ohne Listener und einen separaten TLS-Integrationslauf. Phase 8 ergänzt einen zweiminütigen Desktop-Lauf mit 12 Modul- und Sitzungswechseln. 200,0 MiB Working Set bei deaktiviertem Monitoring und 273,5 MiB nach Interaktion und erneuter Deaktivierung. Phase 9 ergänzt eine rund vierminütige Serie und 24 Modulwechsel. Phase 9 misst 200,4 MiB Working Set zu Beginn und 273,8 MiB nach Interaktion und Ruhe. Private Bytes sinken in der Ruhephase um 64,4 MiB. 150 MiB Working Set ist ein historischer Richtwert. Mehrstündige Reihen und native Allokationen bleiben offen. [Beta-Performance](PERFORMANCE_AUDIT.md) [Messwerte](TESTING.md) |
| Integrationen mit erhöhtem Aufwand | Windows-HUD-Unterdrückung, Taskleisten-Ersatz, systemweite Datenschutzindikatoren gesondert bewerten. Phone Connect benötigt reale Smartphone-Browser- und Fernsteuerungsabnahme. |

Das Release 0.10.1 ist veröffentlicht; die Update-Suche für stabile Versionen verwendet ab 0.10.2 GitHubs `/releases/latest`. Die allgemeine Releases-Liste lieferte in der öffentlichen API zunächst keine Einträge, obwohl Einzel- und Latest-Endpunkt das Release enthielten. Die optionale Vorschau-Suche verwendet weiterhin die Liste. Visuelle Nutzerabnahme und offene Hardware-/Integrationsprüfungen stehen aus. Phase 11 benötigt einen separaten Entwicklungsauftrag. [Roadmap](ROADMAP.md) · [Technische Recherche](TECHNICAL_RESEARCH.md)
