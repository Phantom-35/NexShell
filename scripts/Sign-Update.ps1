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
    $builtKey = [NexShell.Core.UpdateAuthenticity].GetField('PublicKey', 'Static, NonPublic').GetRawConstantValue()
    if ([Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()) -cne $builtKey) { throw 'Public key mismatch.' }
    $sha256 = [Security.Cryptography.HashAlgorithmName]::SHA256
    $pss = [Security.Cryptography.RSASignaturePadding]::Pss
    $payload = [NexShell.Core.UpdateAuthenticity]::Payload($Tag, $package)
    $sig = $rsa.SignData($payload, $sha256, $pss)
    $wrongTag = [NexShell.Core.UpdateAuthenticity]::Payload('0.0.0', $package)
    if (!$rsa.VerifyData($payload, $sig, $sha256, $pss) -or $rsa.VerifyData($wrongTag, $sig, $sha256, $pss)) {
        throw 'Signature check failed.'
    }
    $sigPath = Join-Path $directory "$name.sig"
    [IO.File]::WriteAllBytes($sigPath, $sig)
    Get-Item -LiteralPath $sigPath
}
finally { $rsa.Dispose(); $key.Dispose() }
