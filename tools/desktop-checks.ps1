# Runs the desktop checks without asking, and prints the results. Used by CI.
param([Parameter(Mandatory)][string]$Report, [switch]$Programs, [switch]$Endurance)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'Skeyrrel.Smoke/bin/Release/net10.0-windows/Skeyrrel.Smoke.exe'
$run = Start-Process $exe -ArgumentList (@($Report, '--auto') + $(if ($Programs) { '--programs' }) + $(if ($Endurance) { '--endurance' })) -Wait -PassThru
if (Test-Path $Report) {
    foreach ($r in (Get-Content $Report -Raw -Encoding utf8 | ConvertFrom-Json).results) {
        if ($r.skipped) { "SKIP  $($r.name)" }
        elseif ($r.passed) { "PASS  $($r.name)" + $(if ($r.messages) { "  ($($r.messages -join ' | '))" }) }
        else { "FAIL  $($r.name)  text=[$(("$($r.text)" -replace '\s*\n\s*', ' / ') )] messages=[$($r.messages -join ' | ')]" }
    }
}
if ($run.ExitCode -ne 0) { throw "Desktop checks failed: $($run.ExitCode)" }
