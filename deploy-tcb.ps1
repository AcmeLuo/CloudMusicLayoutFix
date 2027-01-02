param(
    [switch]$CheckOnly
)
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "server-tcb")

$envId = "party-master-d2ga8povf8e7566d9"
Write-Host "Target Tencent CloudBase (TCB) EnvId: $envId" -ForegroundColor Cyan

# Validate cloudbaserc.json
$cfg = Get-Content ".\cloudbaserc.json" -Raw | ConvertFrom-Json
if ($cfg.envId -ne $envId) {
    throw "cloudbaserc.json envId mismatch: $($cfg.envId)"
}
Write-Host "cloudbaserc.json validated (function: $($cfg.functions[0].name), runtime: $($cfg.functions[0].runtime))" -ForegroundColor Green

# Sync latest payload hashes into blocks.json before deploying
node ".\admin-cli.js" sync

# Check tcb CLI availability
$tcbCmd = Get-Command tcb -ErrorAction SilentlyContinue
if (-not $tcbCmd) {
    Write-Host "Note: @cloudbase/cli ('tcb') is not installed globally." -ForegroundColor Yellow
    Write-Host "Run via npx or install with: npm install -g @cloudbase/cli" -ForegroundColor Yellow
    if ($CheckOnly) {
        Write-Host "CheckOnly finished (CLI not yet installed/logged in)." -ForegroundColor Yellow
        exit 0
    }
    Write-Host "Launching via npx @cloudbase/cli..." -ForegroundColor Cyan
    npx --yes @cloudbase/cli login
    npx --yes @cloudbase/cli fn deploy ncm-ppi-sync -e $envId --force
    npx --yes @cloudbase/cli service create -e $envId -p /ncm-ppi-sync -f ncm-ppi-sync
    exit $LASTEXITCODE
}

if ($CheckOnly) {
    tcb env list 2>&1 | Write-Host
    Write-Host "CheckOnly finished." -ForegroundColor Green
    exit 0
}

Write-Host "Deploying cloud function 'ncm-ppi-sync'..." -ForegroundColor Cyan
tcb fn deploy ncm-ppi-sync -e $envId --force
Write-Host "Binding HTTP access service path '/ncm-ppi-sync'..." -ForegroundColor Cyan
tcb service create -e $envId -p /ncm-ppi-sync -f ncm-ppi-sync
Write-Host "Done! Endpoint URL: https://party-master-d2ga8povf8e7566d9-1460455995.ap-shanghai.app.tcloudbase.com/ncm-ppi-sync" -ForegroundColor Green
