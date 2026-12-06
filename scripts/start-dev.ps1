# start-dev.ps1 — Stop a stale PoTraffic host, then launch the API (real Azure Table Storage via az login).
# Run from repo root: ./scripts/start-dev.ps1
#
# Sibling projects on this machine use the same default ports (5000/5001 for a dev host).
# This script only ever stops PoTraffic's own processes; when 5001 belongs to another app
# it moves PoTraffic to the next free port pair instead of fighting for it.

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = Join-Path $PSScriptRoot '..'

Write-Host "`n=== PoTraffic Dev Startup ===" -ForegroundColor Cyan

function Get-ListenerProcess([int]$Port) {
    Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess -Unique |
        ForEach-Object { Get-Process -Id $_ -ErrorAction SilentlyContinue }
}

function Test-IsPoTrafficHost($Proc) {
    if ($Proc.Name -eq 'PoTraffic.Api') { return $true }
    if ($Proc.Name -notlike '*dotnet*') { return $false }
    $cmd = (Get-CimInstance Win32_Process -Filter "ProcessId=$($Proc.Id)").CommandLine
    return $cmd -like '*PoTraffic.Api*'
}

# 1. Stop a stale PoTraffic host on any port it may have used; leave other apps alone.
foreach ($port in @(5000, 5001, 5010, 5011, 5020, 5021)) {
    foreach ($proc in @(Get-ListenerProcess $port)) {
        if (Test-IsPoTrafficHost $proc) {
            Write-Host "  Stopping stale PoTraffic host PID $($proc.Id) on port $port" -ForegroundColor Yellow
            Stop-Process -Id $proc.Id -Force
        }
    }
}

# 2. Pick the first HTTPS/HTTP port pair no other app holds.
$https = $null; $http = $null
foreach ($pair in @(@(5001, 5000), @(5011, 5010), @(5021, 5020))) {
    if (-not (Get-ListenerProcess $pair[0]) -and -not (Get-ListenerProcess $pair[1])) {
        $https = $pair[0]; $http = $pair[1]; break
    }
    $owner = @(Get-ListenerProcess $pair[0]) + @(Get-ListenerProcess $pair[1]) | Select-Object -First 1
    Write-Host "  Port $($pair[0])/$($pair[1]) is held by $($owner.Name) (PID $($owner.Id)); trying the next pair." -ForegroundColor Yellow
}
if (-not $https) { Write-Error "No free port pair among 5001/5000, 5011/5010, 5021/5020." }

# 3. Launch API (Development, HTTPS; connects to real Azure Table Storage potrafficstorage2 via DefaultAzureCredential).
Write-Host "`nLaunching PoTraffic API on https://localhost:$https ..." -ForegroundColor Green
Set-Location (Join-Path $RepoRoot 'src' 'PoTraffic.Api')
dotnet run --launch-profile https -- --urls "https://localhost:$https;http://localhost:$http"
