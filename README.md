# NexShell

NexShell erweitert den Windows-11-Desktop um zwei unabhängig nutzbare Oberflächen. Die **Dynamic Notch** zeigt Medien und Systemhinweise und öffnet Dateiablage, Notizen, Aufgaben sowie den optionalen Zwischenablageverlauf. Das **Smart Dock** sucht und startet Windows-Apps und verwaltet Fenster. Im **Settings Center** lassen sich Darstellung, Bildschirmwahl, Tastenkürzel und Module einstellen.

**Stand am 1. Dezember 2026.** Version 0.5.0 enthält Phase 5 Productivity. Zielsystem ist Windows 11 x64 ab Build 26100. [Öffentliches GitHub-Repository](https://github.com/Phantom-35/NexShell)

## Lokal bauen und starten

Voraussetzungen sind ein x64 .NET-SDK der in `global.json` festgelegten Reihe 11.0.100 oder neuer innerhalb 11.0 sowie die **.NET 10 Desktop Runtime (x64)**. Führe die Befehle in PowerShell im Projektordner aus.

```powershell
dotnet build NexShell.slnx -c Release
dotnet run --project src/NexShell.Desktop/NexShell.Desktop.csproj -c Release --no-build
```

Alternativ lässt sich nach dem Build die `NexShell.exe` unter `src/NexShell.Desktop/bin/Release/net10.0-windows10.0.26100.0/win-x64/` direkt öffnen. Beim Standardstart erscheint das Settings Center. `--background` startet mit geschlossenem Settings Center. Nach dem Schließen bleibt NexShell im Infobereich erreichbar, gegebenenfalls unter den ausgeblendeten Symbolen. **NexShell beenden** ist im Settings Center und im Tray-Menü verfügbar.

```powershell
dotnet run --project tests/NexShell.Tests/NexShell.Tests.csproj -c Release
```

Die Tests geben eine Ergebnisliste und einen entsprechenden Exitcode aus. Einstellungen und größenbegrenzte Logs liegen unter `%LOCALAPPDATA%/NexShell/`. Produktivitätsdaten nutzen den separaten Unterordner `productivity/`. Der Zwischenablageverlauf ist standardmäßig aus. [Teststand](docs/TESTING.md)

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
- [Anweisungen für die Projektarbeit](AGENTS.md)

In Obsidian den Ordner `docs/` über **Ordner als Vault öffnen** auswählen und die Notiz **START** öffnen. Obsidian und der Projektordner verwenden dieselben Markdown-Dateien. Die internen Links sind auch in GitHub lesbar. [Obsidian-Hilfe zu Vaults und Ordnern](https://obsidian.md/help/manage-vaults)
