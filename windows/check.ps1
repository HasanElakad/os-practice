# Windows checks: engine checks against shared/ and the scripted UI smoke flows.
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File windows/check.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

dotnet run --project windows/OSPractice.Checks -c Release
if ($LASTEXITCODE -ne 0) { throw 'Engine checks failed.' }

dotnet build windows/OSPractice.App -c Release
if ($LASTEXITCODE -ne 0) { throw 'App build failed.' }

$shots = Join-Path $root '.build/windows-smoke'
if (Test-Path $shots) { Remove-Item $shots -Recurse -Force }
$exe = Join-Path $root 'windows/OSPractice.App/bin/Release/net10.0-windows/OSPractice.exe'
$process = Start-Process -FilePath $exe -ArgumentList '--screenshots', "`"$shots`"" -PassThru
if (-not $process.WaitForExit(120000)) { $process.Kill(); throw 'UI smoke test timed out.' }
Get-Content (Join-Path $shots 'smoke.txt')
if ($process.ExitCode -ne 0) { throw 'UI smoke flows failed.' }
Write-Output "Screenshots: $shots"
