#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory,
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+\.\d+(?:-(?:beta|rc)(?:\.\d+)?)?$')] [string] $Tag
)

$ErrorActionPreference = 'Stop'
$directory = (Resolve-Path -LiteralPath $ReleaseDirectory).Path
$manifest = Get-Content -LiteralPath (Join-Path $directory 'build.json') -Raw | ConvertFrom-Json
$version = $Tag.Split('-')[0]
$name = "NexShell-Setup-$version-x64.exe"
if ($manifest.Version -cne $version -or $manifest.Installer -cne $name) { throw 'Release tag and installer version do not match.' }
$installer = Get-Item -LiteralPath (Join-Path $directory $name)
$hash = (Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne $manifest.Sha256 -or $installer.Length -gt (256MB)) { throw 'Installer differs from the verified release build.' }

$core = Join-Path (Split-Path $directory) 'app/NexShell.Core.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$package = [NexShell.Core.UpdatePackage]::new($name, $installer.Length, $hash,
    [Uri]"https://github.com/Phantom-35/NexShell/releases/download/$Tag/$name")
$keyName = 'NexShell.UpdateSigning.2026'
if (![Security.Cryptography.CngKey]::Exists($keyName)) { throw 'The authorized Windows signing key is not available.' }
$key = [Security.Cryptography.CngKey]::Open($keyName)
$rsa = [Security.Cryptography.RSACng]::new($key)
try {
    $sig = $rsa.SignData([NexShell.Core.UpdateAuthenticity]::Payload($Tag, $package),
        [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pss)
    if (![NexShell.Core.UpdateAuthenticity]::Verify($Tag, $package, $sig)) { throw 'Public key mismatch.' }
    if ([NexShell.Core.UpdateAuthenticity]::Verify('0.0.0', $package, $sig)) { throw 'Signature did not bind the release tag.' }
    $sigPath = Join-Path $directory "$name.sig"
    [IO.File]::WriteAllBytes($sigPath, $sig)
    Get-Item -LiteralPath $sigPath
}
finally { $rsa.Dispose(); $key.Dispose() }
