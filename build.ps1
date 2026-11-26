$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'HardwarePulse.csproj'
$out = Join-Path $PSScriptRoot 'publish'

Write-Host 'Restoring Hardware Pulse...' -ForegroundColor Cyan
dotnet restore $project -r win-x64
if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed.' }

Write-Host 'Publishing self-contained Windows x64 application...' -ForegroundColor Cyan
dotnet publish $project -c Release -r win-x64 --self-contained true -o $out `
  -p:WindowsAppSDKSelfContained=true `
  -p:WindowsPackageType=None `
  -p:PublishSingleFile=false
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

Write-Host "Build complete: $out" -ForegroundColor Green
Write-Host 'Run HardwarePulse.exe from the publish folder.'
