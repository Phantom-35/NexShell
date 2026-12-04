#Requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)] [string] $InnoCompiler)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$compilerPath = (Resolve-Path -LiteralPath $InnoCompiler).Path
if ([IO.Path]::GetFileName($compilerPath) -ne 'ISCC.exe') { throw 'Expected the Inno Setup ISCC.exe compiler.' }

$desktop = Join-Path $root 'src/NexShell.Desktop/NexShell.Desktop.csproj'
$version = ([xml](Get-Content -LiteralPath $desktop -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected an explicit three-part project version.' }
$runId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$build = Join-Path $root "artifacts/beta/$version-$runId"
$payload = Join-Path $build 'app'
$deliverables = Join-Path $build 'release'
New-Item -ItemType Directory -Path $payload,$deliverables | Out-Null

Push-Location $root
try {
    dotnet build NexShell.slnx -c Release --disable-build-servers -m:1 -warnaserror -p:NuGetAudit=true -p:NuGetAuditMode=all
    if ($LASTEXITCODE) { throw 'Release build failed.' }
    dotnet run --project tests/NexShell.Tests -c Release --no-build
    if ($LASTEXITCODE) { throw 'Regression tests failed.' }
    dotnet run --project tests/NexShell.Desktop.Tests -c Release --no-build
    if ($LASTEXITCODE) { throw 'Desktop template checks failed.' }
    dotnet publish $desktop -c Release -r win-x64 --self-contained true -o $payload --disable-build-servers -m:1 -warnaserror -p:PublishTrimmed=false -p:PublishSingleFile=false -p:PublishReadyToRun=false -p:NuGetAudit=true -p:NuGetAuditMode=all
    if ($LASTEXITCODE) { throw 'Self-contained publish failed.' }

    $runtimeFile = Join-Path $payload 'NexShell.runtimeconfig.json'
    $runtime = (Get-Content -LiteralPath $runtimeFile -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks
    if (-not $runtime) { throw 'Expected included .NET runtime packs.' }
    $licenses = Join-Path $payload 'licenses'
    New-Item -ItemType Directory -Path $licenses | Out-Null
    Copy-Item -Path (Join-Path $root 'docs/licenses/*') -Destination $licenses
    Copy-Item -LiteralPath (Join-Path $root 'docs/THIRD_PARTY_LICENSES.md'), (Join-Path $root 'docs/USER_GUIDE.md') -Destination $payload

    $assetsPath = Join-Path (Split-Path $desktop) 'obj/project.assets.json'
    $packageRoots = (Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json).packageFolders.PSObject.Properties.Name
    foreach ($framework in $runtime) {
        $package = "$($framework.name).runtime.win-x64".ToLowerInvariant()
        $pack = $packageRoots | ForEach-Object { Join-Path $_ "$package/$($framework.version)" } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (!$pack) { throw "Runtime package for $($framework.name) was not found." }
        $notices = @(Get-ChildItem -LiteralPath $pack -File | Where-Object Name -Match '^(license|third-party-notices)(\.txt)?$')
        if (-not ($notices.Name -match '^license')) { throw "Missing license for $($framework.name)." }
        foreach ($notice in $notices) {
            Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenses "$($framework.name)-$($notice.Name)")
        }
    }

    & $compilerPath "/DReleaseVersion=$version" "/DPublishDir=$payload" "/O$deliverables" (Join-Path $root 'installer/NexShell.iss')
    if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
    $setup = Join-Path $deliverables "NexShell-Setup-$version-x64.exe"
    if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Installer artifact missing.' }
    $hash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($setup))" | Set-Content -LiteralPath (Join-Path $deliverables 'SHA256SUMS.txt') -Encoding ascii
    [pscustomobject]@{
        Version = $version
        SourceRevision = (git rev-parse HEAD)
        Runtime = $runtime
        Installer = [IO.Path]::GetFileName($setup)
        Signature = (Get-AuthenticodeSignature -FilePath $setup).Status.ToString()
        Sha256 = $hash
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $deliverables 'build.json') -Encoding utf8
    Get-Item -LiteralPath $setup
}
finally { Pop-Location }
