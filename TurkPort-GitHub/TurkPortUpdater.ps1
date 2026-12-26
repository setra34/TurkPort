param(
    [int]$ProcessId = 0,
    [string]$Package = "",
    [string]$Root = "$env:USERPROFILE\Desktop\TurkPort"
)

$ErrorActionPreference = "Stop"

try {
    if ($ProcessId -gt 0) {
        $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
        if ($p) { try { $p.WaitForExit() } catch {} }
    }

    if (!(Test-Path $Package)) { throw "update.dat bulunamadi." }

    $Temp = Join-Path $env:TEMP ("TP_" + [guid]::NewGuid().ToString("N"))
    New-Item $Temp -ItemType Directory -Force | Out-Null

    Copy-Item $Package "$Temp\package.zip" -Force
    Expand-Archive "$Temp\package.zip" "$Temp\package" -Force

    $Manifest = "$Temp\package\manifest.sha256"
    $Files = "$Temp\package\files"

    if (!(Test-Path $Manifest) -or !(Test-Path $Files)) {
        throw "Paket yapisi gecersiz."
    }

    $Entries = @{}
    foreach ($line in Get-Content $Manifest) {
        if ($line -notmatch '^([A-Fa-f0-9]{64})\|(.+)$') {
            throw "Manifest hatali."
        }
        $rel = $Matches[2].Replace('/','\')
        if ([IO.Path]::IsPathRooted($rel) -or $rel -match '(^|\\)\.\.(\\|$)') {
            throw "Guvenli olmayan yol."
        }
        if ($rel -ne "TurkPort.exe") {
            throw "Bu paket yalnizca TurkPort.exe guncelleyebilir."
        }
        $Entries[$rel] = $Matches[1].ToUpper()
    }

    foreach ($rel in $Entries.Keys) {
        $src = Join-Path $Files $rel
        if (!(Test-Path $src)) { throw "Paket dosyasi eksik." }
        $hash = (Get-FileHash $src -Algorithm SHA256).Hash
        if ($hash -ne $Entries[$rel]) { throw "SHA256 dogrulamasi basarisiz." }
    }

    $Backup = Join-Path $Root ("Backups\" + (Get-Date -Format "yyyyMMdd_HHmmss"))
    New-Item $Backup -ItemType Directory -Force | Out-Null

    $Target = Join-Path $Root "TurkPort.exe"
    if (Test-Path $Target) {
        Copy-Item $Target (Join-Path $Backup "TurkPort.exe") -Force
    }

    try {
        Copy-Item (Join-Path $Files "TurkPort.exe") $Target -Force
    }
    catch {
        if (Test-Path (Join-Path $Backup "TurkPort.exe")) {
            Copy-Item (Join-Path $Backup "TurkPort.exe") $Target -Force
        }
        throw
    }

    Remove-Item $Package -Force
    Remove-Item $Temp -Recurse -Force -ErrorAction SilentlyContinue
    Start-Process $Target
}
catch {
    Add-Type -AssemblyName System.Windows.Forms
    [System.Windows.Forms.MessageBox]::Show($_.Exception.Message,"TurkPort Update Error") | Out-Null
    exit 1
}
