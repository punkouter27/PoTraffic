# stop-dev.ps1 — Stop any running local PoTraffic API host processes.
# Run from repo root: ./scripts/stop-dev.ps1

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Write-Host "`n=== PoTraffic Dev Shutdown ===" -ForegroundColor Cyan

$stopped = 0
foreach ($port in @(5000, 5001, 5010, 5011, 5020, 5021, 5150)) {
    $pids = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($pidItem in $pids) {
        $proc = Get-Process -Id $pidItem -ErrorAction SilentlyContinue
        if (-not $proc) { continue }
        $cmd = (Get-CimInstance Win32_Process -Filter "ProcessId=$($proc.Id)" -ErrorAction SilentlyContinue).CommandLine
        if ($proc.Name -eq 'PoTraffic.Api' -or ($proc.Name -like '*dotnet*' -and $cmd -like '*PoTraffic.Api*')) {
            Write-Host "  Stopping PoTraffic host PID $($proc.Id) on port $port" -ForegroundColor Yellow
            Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
            $stopped++
        }
    }
}

Write-Host "Stopped $stopped PoTraffic host process(es)." -ForegroundColor Green
