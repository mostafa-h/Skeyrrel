# Installs, updates and removes Skeyrrel, and starts the portable versions. It changes the
# current user's Skeyrrel installation, so it only runs on a build machine.
param([Parameter(Mandatory)][string]$Artifacts)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Only for build machines: this removes an installed Skeyrrel.' }
$failures = 0
function Check([string]$Name, [bool]$Passed, [string]$Detail) {
    if ($Passed) { "PASS  setup: $Name" } else { $script:failures++; "FAIL  setup: $Name  [$Detail]" }
}
function Setup([string]$Folder) {
    (Start-Process $installer -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/DIR=`"$Folder`"" -Wait -PassThru).ExitCode
}
function Remove-App([string]$Folder) {
    $run = Start-Process (Join-Path $Folder 'unins000.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
    # The uninstaller continues from a copy of itself.
    for ($i = 0; $i -lt 60 -and (Test-Path $Folder); $i++) { Start-Sleep -Milliseconds 500 }
    $run.ExitCode
}
function Start-App([string]$Path) {
    $app = Start-Process $Path -PassThru
    Start-Sleep -Seconds 5
    $app.Refresh()
    if ($app.HasExited) { throw "$Path stopped: $($app.ExitCode)" }
    $app
}
$artifactFolder = (Resolve-Path $Artifacts).Path
$installer = (Get-Item "$artifactFolder/Skeyrrel-Setup-*.exe").FullName
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{25722ADC-6B8E-491B-B265-53F1FC35685E}_is1'
$shortcut = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Skeyrrel.lnk'
$settings = Join-Path $env:APPDATA 'Skeyrrel\settings.json'
$folder = Join-Path $env:RUNNER_TEMP ('Skeyrrel t' + [char]0xE9 + 'st ' + [char]0x0641 + [char]0x0627 + [char]0x0631 + [char]0x0633 + [char]0x06CC)
$exe = Join-Path $folder 'Skeyrrel.exe'

$sums = Get-Content "$artifactFolder/SHA256SUMS.txt"
$wrong = $sums | Where-Object { $hash, $name = $_ -split '  ', 2; (Get-FileHash (Join-Path $artifactFolder $name)).Hash -ne $hash }
Check 'published checksums match' ($sums.Count -eq 3 -and -not $wrong) "$wrong"

$code = Setup $folder
Check 'installs into a folder with spaces and Persian letters' ($code -eq 0 -and (Test-Path $exe)) "exit $code"
Check 'installs for this user only' (Test-Path $uninstallKey) 'no per-user entry'
Check 'adds a Start menu shortcut' (Test-Path -LiteralPath $shortcut) $shortcut

$app = Start-App $exe
$own = @($app.Modules.FileName | Where-Object { $_ -like '*\dotnet\shared\*' })
Check 'the installed app starts and brings its own .NET' ($own.Count -eq 0) "$own"
$code = Setup $folder
$app.Refresh()
Check 'setup will not replace a running copy' ($code -ne 0 -and -not $app.HasExited) "exit $code"
$app.Kill(); $app.WaitForExit()

New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
'{ "Theme": 2 }' | Set-Content $settings
$code = Setup $folder
Check 'installs over an existing version and keeps settings' ($code -eq 0 -and (Get-Content $settings -Raw) -match 'Theme') "exit $code"

New-Item -Force $runKey -ErrorAction SilentlyContinue | Out-Null
Set-ItemProperty $runKey Skeyrrel "`"$exe`""
$code = Remove-App $folder
Check 'uninstalling removes the program' ($code -eq 0 -and -not (Test-Path $folder)) "exit $code, left: $(Get-ChildItem $folder -ErrorAction SilentlyContinue)"
Check 'uninstalling removes the shortcut and entry' (-not (Test-Path $uninstallKey) -and -not (Test-Path -LiteralPath $shortcut)) 'still there'
Check 'uninstalling removes its own startup entry' ($null -eq (Get-ItemProperty $runKey).Skeyrrel) 'still there'
Check 'uninstalling keeps settings' (Test-Path $settings) 'gone'

Set-ItemProperty $runKey Skeyrrel '"C:\Elsewhere\Skeyrrel.exe"'
$null = Setup $folder; $null = Remove-App $folder
Check 'uninstalling leaves the startup entry of another copy' ((Get-ItemProperty $runKey).Skeyrrel -eq '"C:\Elsewhere\Skeyrrel.exe"') 'gone'
Remove-ItemProperty $runKey Skeyrrel

foreach ($zip in Get-ChildItem "$artifactFolder/*.zip") {
    $small = $zip.Name -like '*needs-dotnet10*'
    $portable = Join-Path $env:RUNNER_TEMP $zip.BaseName
    Expand-Archive $zip.FullName $portable
    $app = Start-App (Join-Path $portable 'Skeyrrel.exe')
    $shared = @($app.Modules.FileName | Where-Object { $_ -like '*\dotnet\shared\*' }).Count -gt 0
    $app.Kill(); $app.WaitForExit()
    Check "$($zip.Name) starts, using $(if ($small) { 'the installed' } else { 'its own' }) .NET" ($shared -eq $small) "shared: $shared"
}
Get-ChildItem $artifactFolder -File | Format-Table Name, Length | Out-String | Write-Host
if ($failures) { throw "$failures setup checks failed." }
