# Builds the Windows installer for Yoinks for Windows.
#
#   1. publishes the self-contained app        -> dist\Yoinks-win-x64
#   2. copies native backdrop + license files  -> dist\Yoinks-win-x64\licenses
#   3. compiles installer\Yoinks.iss with Inno Setup
#      -> dist\Yoinks-Setup-<version>-x64.exe
#
# Requires: .NET 10 SDK and Inno Setup 6 (ISCC.exe). Pass -InnoSetup <dir or ISCC.exe> if it is
# not installed in one of the default locations. ASCII only (PowerShell 5.1 compatible).
param(
    [string]$Version = '1.0.2',
    [string]$InnoSetup = '',
    [switch]$SkipPublish
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Find-Iscc {
    param([string]$Hint)
    $candidates = @()
    if ($Hint) {
        if (Test-Path $Hint -PathType Leaf) { return $Hint }
        $candidates += (Join-Path $Hint 'ISCC.exe')
    }
    $candidates += @(
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe',
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path $root 'tools\release\innosetup\ISCC.exe')
    )
    foreach ($c in $candidates) { if ($c -and (Test-Path $c)) { return $c } }
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

$iscc = Find-Iscc -Hint $InnoSetup
if (-not $iscc) { throw 'ISCC.exe (Inno Setup 6) not found. Install Inno Setup or pass -InnoSetup <path>.' }
Write-Output ("Inno Setup compiler: {0}" -f $iscc)

if (-not $SkipPublish) {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    $dist = Join-Path $root 'dist\Yoinks-win-x64'
    if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
    & dotnet publish (Join-Path $root 'Yoinks\Yoinks.csproj') -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $dist | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
    & (Join-Path $root 'tools\build-native.ps1') -CopyOnly | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'native backdrop copy failed' }
    if (-not (Test-Path (Join-Path $dist 'Yoinks.exe'))) { throw 'Yoinks.exe was not produced' }
}

# Licence / notice files go next to the app inside the installer. Inno also copies the two repo
# markdown files; these are the third-party texts referenced by THIRD_PARTY_NOTICES.md.
$dist = Join-Path $root 'dist\Yoinks-win-x64'
$licDir = Join-Path $dist 'licenses'
New-Item -ItemType Directory -Force -Path $licDir | Out-Null
Copy-Item (Join-Path $root 'installer\licenses\*') $licDir -Force
Copy-Item (Join-Path $root 'THIRD_PARTY_NOTICES.md') $licDir -Force
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $licDir 'Yoinks-LICENSE.txt') -Force
Copy-Item (Join-Path $root 'README.md') $licDir -Force
Write-Output ("license bundle: {0} files" -f (Get-ChildItem $licDir -File).Count)

$out = Join-Path $root 'dist'
& $iscc ("/DAppVersion=" + $Version) (Join-Path $root 'installer\Yoinks.iss') | Out-Host
if ($LASTEXITCODE -ne 0) { throw ("ISCC failed with exit code {0}" -f $LASTEXITCODE) }

$setup = Join-Path $out ("Yoinks-Setup-{0}-x64.exe" -f $Version)
if (-not (Test-Path $setup)) { throw ("installer not found: " + $setup) }
$item = Get-Item $setup
Write-Output ("INSTALLER: {0} ({1:N1} MB)" -f $item.FullName, ($item.Length / 1MB))


