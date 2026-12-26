# NexShell

<img src="src/NexShell.Desktop/Assets/NexShell.png" width="56" alt="NexShell App-Symbol">

NexShell von PhanDev Studios. 0.29.0 verbindet das Handy im eigenen WLAN, ohne Tailscale. 0.28.1 behebt überlappende Hinweise in der Island. 0.28.0 macht Einsaugen, Menüs und Start flüssig, zeichnet die Statussymbole scharf und räumt die Einstellungen auf. 0.27.0 macht die Island zum Tagesüberblick mit Terminen, Aufgaben, Wetter und Schnelleingabe. 0.26.0 bringt die farbigen Fensterknöpfe in mehr Programme und beruhigt die Hover-Effekte. 0.25.0 stellt alle Programme auf einheitliche Kacheln und hellt das Glas auf. 0.24.0 überarbeitet Menüs, Start, Dock und Island in vielen Einzelheiten. 0.23.0 bringt die Schrift Inter, blaue Menüzeilen und farbige Symbole in den Einstellungen. 0.22.0 bringt klareres Glas, eine neue Schnellsteuerung, Start als App-Raster und auf Wunsch eine Menüleiste oben. 0.21.0 saugt Fenster beim Minimieren ins Dock und macht das Dock schlanker. 0.20.0 bringt auf Wunsch drei farbige Fensterknöpfe mit echtem Vollbild und glattere Schrift. 0.19.0 macht Dock und Island bei jeder Größe scharf und koppelt Handys ohne Port und Zertifikat. Mit 0.18.0 ersetzt das Dock auf Wunsch dauerhaft die Windows-Taskleiste und die Island ist neu gestaltet. 0.17.0 brachte Liquid Glass in alle Oberflächen, eine neu aufgebaute Dynamic Island, Modi, die Apps und Spotify-Playlist starten, und eine neue Schrift. [Gestaltung](docs/LIQUID_GLASS_DESIGN.md) · [Modi](docs/MODES.md)

0.15.0 verbessert NexShell Start und unterstützt mehrere Docks. [Produktabnahme](docs/PRODUCT_ACCEPTANCE_0.15.0.md)

0.13.0 bringt eine adaptive Island, Arbeitsprofile für Fokus und Gaming sowie eine stabilere experimentelle Taskleisten-Übernahme. Das vorhandene Windows-Desktop- und Glasmaterial bleibt die gemeinsame Oberfläche. [Produktabnahme](docs/PRODUCT_ACCEPTANCE_0.13.0.md)

0.12.1 verbessert die Lesbarkeit im Control Center und bereitet Live-Glas für Dock-Panels vor. Das Startmenü erhält kompakte Flyouts, der Dock-App-Start eine fenstergebundene Animation und der Fokus-Timer eine eindeutige Anzeige. [Produktabnahme](docs/PRODUCT_ACCEPTANCE_0.12.1.md)

0.12.0 Beta 1 zeichnet sichtbare Fenster hinter Island, Dock, NexShell Start und Control Center mit Windows Composition live weich. Live-Fenstervorschau, iPhone Black und Windows-Auto-Hide-Abstimmung sind weiterhin verfügbar. Der experimentelle vollständige Taskleisten-Ersatz befindet sich im Labor. [Produktabnahme](docs/PRODUCT_ACCEPTANCE_0.12.0.md)

NexShell erweitert den Windows-11-Desktop um zwei unabhängig nutzbare Oberflächen. Die **Dynamic Notch** zeigt Medien und Systemhinweise und öffnet Dateiablage, Notizen, Aufgaben sowie den optionalen Zwischenablageverlauf. Die erweiterte Island integriert auch Wetter, Kalender, Weltuhren und einen Fokus-Timer. Das **Smart Dock** sucht und startet Windows-Apps und verwaltet Fenster. Im **Settings Center** lassen sich Darstellung, Bildschirmwahl, Tastenkürzel und Module einstellen.

Produktivstart verwendet den vorhandenen Windows-Desktop. Zielsystem ist Windows 11 x64 ab Build 26100. [GitHub-Releases](https://github.com/Phantom-35/NexShell/releases)

## Beta installieren

Öffne **System → Updates**. In älteren Versionen liegen Updates unter **Allgemein**. Aktiviere **Vorabversionen einbeziehen**, klicke **Nach Updates suchen** und wähle **Herunterladen und installieren**. NexShell prüft das Paket, übergibt die Installation an Windows und startet anschließend wieder.

Für eine Erstinstallation enthält das Setup die .NET-Laufzeiten. Starte NexShell danach über das Startmenü. [Anleitung](docs/USER_GUIDE.md) · [Beta bauen](docs/DEPLOYMENT.md) · [Abnahme](docs/MANUAL_ACCEPTANCE.md)

## Vorschau mit getrenntem Profil

Beende zuerst eine laufende NexShell-Instanz über das Tray. Der unten beschriebene Release-Build lässt sich anschließend mit `pwsh -File scripts/Start-Preview.ps1` starten. Die Vorschau speichert Einstellungen und Testdaten in einem separaten Profil unter `%LOCALAPPDATA%/NexShell-Preview-0.10.1/`.

## Lokal bauen und starten

Voraussetzungen sind ein x64 .NET-SDK der in `global.json` festgelegten Reihe 11.0.100 oder neuer innerhalb 11.0 sowie die **.NET 10 Desktop Runtime (x64)** und **ASP.NET Core Runtime 10 (x64)**. Führe die Befehle in PowerShell im Projektordner aus.

```powershell
dotnet build NexShell.slnx -c Release
dotnet run --project src/NexShell.Desktop/NexShell.Desktop.csproj -c Release --no-build
```

Alternativ lässt sich nach dem Build die `NexShell.exe` unter `src/NexShell.Desktop/bin/Release/net10.0-windows10.0.26100.0/win-x64/` direkt öffnen. Beim Standardstart erscheint das Settings Center. `--background` startet mit geschlossenem Settings Center. Nach dem Schließen bleibt NexShell im Infobereich erreichbar, gegebenenfalls unter den ausgeblendeten Symbolen. **NexShell beenden** ist im Settings Center und im Tray-Menü verfügbar.

```powershell
dotnet run --project tests/NexShell.Tests/NexShell.Tests.csproj -c Release
```

Die Tests geben eine Ergebnisliste und einen entsprechenden Exitcode aus. Einstellungen und größenbegrenzte Logs liegen unter `%LOCALAPPDATA%/NexShell/`. Produktivitätsdaten nutzen den separaten Unterordner `productivity/`. Der Zwischenablageverlauf ist standardmäßig aus. [Teststand](docs/TESTING.md)

## Widgets öffnen

Fahre mit dem Zeiger über die Island und wähle **Widgets**. Wetter und Kalender richtest du direkt in der geöffneten Island ein: eine Stadt suchen, die iCal-Adresse deines Kalenders einfügen oder eine ICS-Datei wählen. Datenschutzhinweis, Timer-Vorgaben und Reihenfolge stehen im Settings Center unter **Produktivität → Widgets**. Normale Bedienung findet innerhalb der Island oder des Docks statt. [Widgets](docs/WIDGETS.md)

## Phone Connect öffnen

PC und Handy müssen im selben WLAN sein. Öffne in der Island **Phone Connect**, scanne den QR-Code und bestätige am PC den Vergleichscode. Beim ersten Mal fragt Windows einmal um Erlaubnis. Für unterwegs geht auch Tailscale. [Phone Connect](docs/PHONE_CONNECT.md)

Ein selbstenthaltender lokaler Build bündelt beide .NET-Laufzeiten.

```powershell
dotnet publish src/NexShell.Desktop/NexShell.Desktop.csproj -c Release -r win-x64 --self-contained true
```

## Gaming und Performance öffnen

Aktiviere die Funktion unter **Produktivität → Gaming und Performance**. Öffne anschließend **Performance** in der erweiterten Island. Die Hardwaremessung benötigt keine separate Installation. Für Spiel-FPS kannst du die offizielle PresentMon-Konsolenfassung 2.6.0 auswählen oder aktuelle Daten einer bereits laufenden, passenden RTSS-Installation lesen. [Gaming](docs/GAMING.md) · [Messquellen](docs/HARDWARE_MONITORING.md)

## Datenschutz und Streaming

Aktiviere die gewünschten Funktionen unter **Produktivität → Datenschutz und Streaming**. **Privat** öffnet die Ansicht in der Island. **Ctrl + Alt + M** schaltet den Windows-Standardaufnahme-Endpunkt stumm. Kamera und OBS-Verbindung starten auf ausdrückliche Aktion im Panel. Chat-Verbindungen brauchen eine eigene autorisierte API-Konfiguration. [Datenschutz](docs/PRIVACY.md) · [Streaming](docs/STREAMING.md) · [OBS](docs/OBS_INTEGRATION.md) · [Livechat](docs/CHAT_INTEGRATIONS.md)

## Projektdokumentation

- [Start und Obsidian](docs/START.md)
- [Aktueller Stand und offene Entscheidungen](docs/PROJECT_STATUS.md)
- [Produktumfang und MVP](docs/PRODUCT_SPEC.md)
- [Architektur](docs/ARCHITECTURE.md)
- [Technische Recherche und Risiken](docs/TECHNICAL_RESEARCH.md)
- [Feature-Matrix](docs/FEATURE_MATRIX.md)
- [Roadmap und bisherige Phasen](docs/ROADMAP.md)
- [Smart Dock · Bedienung und Entwicklungsbericht](docs/SMART_DOCK.md)
- [Dynamic Notch · Bedienung und Entwicklungsbericht](docs/DYNAMIC_NOTCH.md)
- [Customization · Presets, Profile, Tastenkürzel und Monitore](docs/CUSTOMIZATION.md)
- [Productivity · Dateiablage, Zwischenablage, Notizen und Aufgaben](docs/PRODUCTIVITY.md)
- [Integrated Widgets · Phase 6](docs/WIDGETS.md)
- [Visual & UX Redesign · Lokale Vorschau](docs/VISUAL_REDESIGN.md)
- [Gaming und Performance · Phase 8](docs/GAMING.md)
- [Hardware-Monitoring](docs/HARDWARE_MONITORING.md)
- [Phone Connect · Phase 7](docs/PHONE_CONNECT.md)
- [Phone Connect · Threat Model](docs/PHONE_CONNECT_SECURITY.md)
- [Changelog](CHANGELOG.md)
- [Anweisungen für die Projektarbeit](AGENTS.md)

In Obsidian den Ordner `docs/` über **Ordner als Vault öffnen** auswählen und die Notiz **START** öffnen. Obsidian und der Projektordner verwenden dieselben Markdown-Dateien. Die internen Links sind auch in GitHub lesbar. [Obsidian-Hilfe zu Vaults und Ordnern](https://obsidian.md/help/manage-vaults)
