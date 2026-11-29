# ============================================================
# Sinan desktop self-contained publish script.
#
# Why self-contained: end users' PCs often have no .NET Desktop
# Runtime installed - launching the plain build output shows
# "You must install or update .NET to run this application".
# Self-contained bundles the runtime into the output folder, so
# the recipient just unzips and double-clicks Sinan.exe.
#
# Usage (from anywhere):
#   powershell -ExecutionPolicy Bypass -File publish.ps1
# Output:
#   dist/Sinan/                     unpacked, runnable folder
#   dist/Sinan-desktop-win-x64.zip  what you actually share
# ============================================================

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$OutDir = "dist"
$Folder = Join-Path $OutDir "Sinan"
$Zip = Join-Path $OutDir "Sinan-desktop-win-x64.zip"

Write-Host "[1/3] dotnet publish (self-contained win-x64, Release)..."
dotnet publish src/Sinan.App/Sinan.App.csproj `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -o $Folder
if ($LASTEXITCODE -ne 0) { throw "publish failed with exit code $LASTEXITCODE" }

Write-Host "[2/3] packing zip..."
if (Test-Path $Zip) { Remove-Item $Zip -Force }
Compress-Archive -Path (Join-Path $Folder "*") -DestinationPath $Zip

$size = [math]::Round((Get-ChildItem $Folder -Recurse | Measure-Object Length -Sum).Sum / 1MB, 1)
$zipSize = [math]::Round((Get-Item $Zip).Length / 1MB, 1)
Write-Host "[3/3] done."
Write-Host "  folder : $Folder ($size MB)"
Write-Host "  zip    : $Zip ($zipSize MB)"
Write-Host "Share the zip - recipient unzips anywhere and runs Sinan.exe. No .NET install needed."
