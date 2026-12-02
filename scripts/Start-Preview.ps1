$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$exe = Join-Path $root 'src/NexShell.Desktop/bin/Release/net10.0-windows10.0.26100.0/win-x64/NexShell.exe'

if (Get-Process NexShell -ErrorAction SilentlyContinue) {
    throw 'Bitte NexShell im Infobereich beenden, bevor du die Vorschau startest.'
}
if (!(Test-Path -LiteralPath $exe)) {
    throw 'Release-Build fehlt. Im Projektordner dotnet build NexShell.slnx -c Release ausführen.'
}

$previous = $env:NEXSHELL_PROFILE_DIRECTORY
try {
    $env:NEXSHELL_PROFILE_DIRECTORY = Join-Path $env:LOCALAPPDATA 'NexShell-Preview-0.9.0'
    Start-Process -FilePath $exe
}
finally {
    $env:NEXSHELL_PROFILE_DIRECTORY = $previous
}
