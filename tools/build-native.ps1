# Builds the native Rust backdrop renderer and copies it next to the app binaries.
# Uses the installed GNU Rust toolchain because this machine has no Windows SDK import libs for
# the MSVC linker; the resulting DLL is a normal Win64 PE and is loaded via P/Invoke.
# ASCII only (PS 5.1).
param([switch]$CopyOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$crate = Join-Path $root 'native\yoinks-backdrop'
$dll = Join-Path $crate 'target\release\yoinks_backdrop.dll'
if (-not $CopyOnly) {
    $env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
    Push-Location $crate
    try {
        # cargo prints progress on stderr; route it to a file so PowerShell 5.1 does not treat
        # those lines as terminating native-command errors. The exit code is authoritative.
        $log = Join-Path $env:TEMP 'yoinks-cargo-build.log'
        & cmd /c "cargo +stable-x86_64-pc-windows-gnu build --release 2> `"$log`"" | Out-Null
        $code = $LASTEXITCODE
        if (Test-Path $log) { Get-Content $log -Tail 3 | ForEach-Object { Write-Output $_ } }
        if ($code -ne 0) { throw 'cargo build failed' }
    } finally { Pop-Location }
}
if (-not (Test-Path $dll)) { throw "native dll not found: $dll" }
foreach ($dest in @(
    (Join-Path $root 'Yoinks\bin\x64\Release\net10.0-windows10.0.19041.0\win-x64'),
    (Join-Path $root 'Yoinks\bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64'),
    (Join-Path $root 'dist\Yoinks-win-x64'))) {
    if (Test-Path $dest) { Copy-Item $dll (Join-Path $dest 'yoinks_backdrop.dll') -Force }
}
Write-Output ("native backdrop: {0} ({1:N0} bytes)" -f $dll, (Get-Item $dll).Length)
