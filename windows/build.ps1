# Builds a self-contained Windows x64 app and the "OS Practice Setup.exe" installer.
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File windows/build.ps1 [-Version 1.0.0]
# Output: dist/windows/publish (portable app), dist/windows/OS Practice Setup.exe, dist/windows/OS-Practice-Windows-x64.zip
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

$dist = Join-Path $root 'dist/windows'
$publish = Join-Path $dist 'publish'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

dotnet publish windows/OSPractice.App -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:Version=$Version -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
Get-ChildItem $publish -Filter *.pdb | Remove-Item

Compress-Archive -Path (Join-Path $publish '*') -DestinationPath (Join-Path $dist 'OS-Practice-Windows-x64.zip')

$iscc = @(
    (Get-Command iscc -ErrorAction SilentlyContinue).Source,
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) was not found. Install it with: winget install JRSoftware.InnoSetup' }
& $iscc "/DAppVersion=$Version" "/DPublishDir=$publish" "/DOutputDir=$dist" (Join-Path $PSScriptRoot 'installer/OSPractice.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
Get-Item (Join-Path $dist 'OS Practice Setup.exe'), (Join-Path $dist 'OS-Practice-Windows-x64.zip') | Select-Object Name, Length
