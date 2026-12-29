# Records installed layouts, and CPU and memory use of the built app: in the tray, with
# Settings open, and after closing Settings. Measurements only: numbers never fail the build.
param([string]$OutputDirectory = 'baseline', [int]$SettleSeconds = 15, [int]$SampleSeconds = 20)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$output = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
$bin = 'bin/Release/net10.0-windows'
$app = Join-Path $repoRoot "src/Skeyrrel.App/$bin/Skeyrrel.exe"
$tool = Join-Path $repoRoot "tools/Skeyrrel.Smoke/$bin/Skeyrrel.Smoke.exe"

$layouts = Join-Path $output 'layouts.json'
$run = Start-Process $tool -ArgumentList "`"$layouts`"", '--layouts' -Wait -PassThru
if ($run.ExitCode -ne 0) { throw "Layout report failed: $($run.ExitCode)" }
Get-Content $layouts | Write-Host

$process = Start-Process $app -PassThru
function Measure-App([string]$State) {
    Start-Sleep -Seconds $SettleSeconds
    $process.Refresh(); if ($process.HasExited) { throw 'Skeyrrel exited early.' }
    $cpu = $process.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds $SampleSeconds
    $process.Refresh()
    [pscustomobject]@{
        State = $State
        PrivateMemoryMB = [math]::Round($process.PrivateMemorySize64 / 1MB, 1)
        WorkingSetMB = [math]::Round($process.WorkingSet64 / 1MB, 1)
        CpuMsPerSecond = [math]::Round(($process.TotalProcessorTime.TotalMilliseconds - $cpu) / $SampleSeconds, 2)
        Handles = $process.HandleCount
    }
}
try {
    $report = @(Measure-App 'In the tray')
    # Starting it again asks the running copy to show Settings.
    if (-not (Start-Process $app -PassThru).WaitForExit(10000)) { throw 'A second copy kept running.' }
    $report += Measure-App 'Settings open'
    if (-not $process.CloseMainWindow()) { throw 'Settings did not open.' }
    $report += Measure-App 'Settings closed'
} finally { if (-not $process.HasExited) { $process.Kill() } }
$report | ConvertTo-Json | Set-Content (Join-Path $output 'idle.json')
$report | Format-Table -AutoSize | Out-String | Write-Host
