param(
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version = '0.2.0',
    [string]$OutputDirectory,
    [string]$IsccPath
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $repoRoot 'artifacts' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
if (-not $IsccPath) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { $IsccPath = $command.Source }
    else {
        $candidates = @(
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
        )
        $IsccPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
}
if (-not $IsccPath -or -not (Test-Path -LiteralPath $IsccPath)) { throw 'Install Inno Setup 6 or pass -IsccPath.' }

$stage = Join-Path $repoRoot ('artifacts\staging-' + [guid]::NewGuid().ToString('N'))
$publish = Join-Path $stage 'publish'
$portable = Join-Path $stage 'portable'
$small = Join-Path $stage 'small'
New-Item -ItemType Directory -Force -Path $portable, $small | Out-Null
Push-Location -LiteralPath $repoRoot
try {
    & dotnet test -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    & dotnet publish src/Skeyrrel.App -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:NuGetLockFilePath=packages.publish.lock.json `
        -p:DebugType=None -p:DebugSymbols=false "-p:Version=$Version" -o $publish --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    Copy-Item -LiteralPath (Join-Path $publish 'Skeyrrel.exe') -Destination $portable
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $portable
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'QUICKSTART.txt') -Destination $portable
    $zip = Join-Path $OutputDirectory "Skeyrrel-v$Version-portable-win-x64.zip"
    Compress-Archive -Path (Join-Path $portable '*') -DestinationPath $zip -Force

    # The same app without the .NET runtime, for PCs that already have it. Uses
    # -p:SelfContained, because single-file mode overrides "--self-contained false".
    & dotnet publish src/Skeyrrel.App -c Release -r win-x64 -p:SelfContained=false `
        -p:PublishSingleFile=true -p:NuGetLockFilePath=packages.publish.lock.json `
        -p:DebugType=None -p:DebugSymbols=false "-p:Version=$Version" `
        --artifacts-path (Join-Path $stage 'small-build') -o $small --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Small publish failed.' }
    if ((Get-Item (Join-Path $small 'Skeyrrel.exe')).Length -gt 5MB) { throw 'The small version contains the .NET runtime.' }
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $small
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'QUICKSTART.txt') -Destination $small
    $smallZip = Join-Path $OutputDirectory "Skeyrrel-v$Version-portable-win-x64-needs-dotnet10.zip"
    Compress-Archive -Path (Join-Path $small '*') -DestinationPath $smallZip -Force

    & $IsccPath "/DAppVersion=$Version" "/DPublishDir=$publish" "/DArtifactDir=$OutputDirectory" (Join-Path $PSScriptRoot 'Skeyrrel.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
    $installer = Join-Path $OutputDirectory "Skeyrrel-Setup-v$Version.exe"
    $sums = foreach ($file in @($zip, $smallZip, $installer)) {
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $([IO.Path]::GetFileName($file))"
    }
    [IO.File]::WriteAllLines((Join-Path $OutputDirectory 'SHA256SUMS.txt'), $sums, [Text.UTF8Encoding]::new($false))
    Write-Host "Release artifacts: $OutputDirectory"
} finally { Pop-Location }
