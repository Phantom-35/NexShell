# Beta bauen

Windows x64, PowerShell 7.4 oder neuer, .NET SDK laut global.json und der offizielle Inno Setup Compiler 6.7.4. Der getestete Compiler wurde portabel unter einem isolierten Ordner eingerichtet. Verifiziere den Hersteller und die Signatur vor der Nutzung. [Inno Setup](https://jrsoftware.org/inno-setup/downloads)

    pwsh -NoProfile -File scripts/Build-Beta.ps1 -InnoCompiler "C:/Tools/Inno Setup/ISCC.exe"

Das Skript baut Release mit NuGet-Audit und Warnungen als Fehler, führt die Regressionen aus, erstellt einen selbstenthaltenden win-x64-Publish und sammelt Lizenzen und Notices. Es erstellt Inno Setup, SHA256SUMS.txt und build.json in einem eindeutigen Unterordner von artifacts/beta. Die Laufzeitdateien bleiben als reguläre Dateien erhalten. Trimming, ReadyToRun und Single-File sind derzeit abgeschaltet. Das schützt WPF, Reflection, Web-Ressourcen, COM und native Bibliotheken. Der Ablauf ist wiederholbar. Zeitstempel und Compiler-Metadaten können die exakte Bytefolge ändern.

Framework-dependent ist für Entwickler kleiner, verlangt aber sowohl Desktop- als auch ASP.NET-Core-Runtime. MSIX würde zusätzliche Packaging- und Vertrauensvoraussetzungen für die Beta schaffen. Das klassische Inno-Setup unterstützt den vorhandenen Win32-Start, einen optionalen Run-Wert und die bestehende Datenablage. Windows 10, ARM64 und Mehrbenutzer-Installationen sind nicht Bestandteil der primären Beta-Supportmatrix.

Die Windows-CI prüft Quelländerungen mit Schreibzugriff auf keine GitHub-Inhalte. Sie baut und testet automatisch.

Der Installer bleibt ein lokales Artefakt bis zu separater Veröffentlichungsfreigabe. Diese Dokumentation enthält keine Signing-Zugangsdaten. [Installationsverhalten](INSTALLER.md) · [Lizenzübersicht](THIRD_PARTY_LICENSES.md)
