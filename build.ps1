param(
    [switch]$SkipSyncPayload
)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not $SkipSyncPayload) {
    Write-Host "[1/3] Syncing payload @ppi-block SHA-256 hashes & server blocks.json..." -ForegroundColor Cyan
    node ".\server-tcb\admin-cli.js" sync
    if ($LASTEXITCODE -ne 0) { throw "admin-cli sync failed" }
}

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

Write-Host "[2/3] Ensuring UTF-8 BOM on C# source files for C# 5 compiler..." -ForegroundColor Cyan
$csFiles = Get-ChildItem ".\client\*.cs" | Sort-Object Name
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
foreach ($f in $csFiles) {
    $content = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
    [System.IO.File]::WriteAllText($f.FullName, $content, $utf8Bom)
}

Write-Host "[3/3] Compiling single-file AcmeNCMui.exe..." -ForegroundColor Cyan
$outExe = Join-Path $PSScriptRoot "AcmeNCMui.exe"
$oldExe1 = Join-Path $PSScriptRoot "CloudMusicLayoutFix.exe"
$oldExe2 = Join-Path $PSScriptRoot "更好的网易云UI.exe"
$payloadPath = Join-Path $PSScriptRoot "payload\payload.bundle.js"

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/codepage:65001",
    "/out:$outExe",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Management.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Net.Http.dll",
    "/reference:System.Web.Extensions.dll",
    "/reference:Microsoft.CSharp.dll",
    "/resource:$payloadPath,AcmeNCMui.payload.bundle.js"
) + ($csFiles | ForEach-Object { $_.FullName })

& $csc $argsList
if ($LASTEXITCODE -ne 0) { throw "csc compilation failed with exit code $LASTEXITCODE" }
if (Test-Path $oldExe1) { Remove-Item $oldExe1 -Force }
if (Test-Path $oldExe2) { Remove-Item $oldExe2 -Force }

$item = Get-Item $outExe
Write-Host ("BUILD OK -> {0} ({1:N1} KB)" -f $item.FullName, ($item.Length / 1KB)) -ForegroundColor Green
