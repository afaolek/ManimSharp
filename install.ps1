# Builds ManimSharp and installs (or updates) the manimsharp command for the current user.
# Run from the solution folder:  powershell -ExecutionPolicy Bypass -File install.ps1
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# A new version number each time, so that .NET never reuses an old cached package.
$version = "0.2.0-local." + (Get-Date -Format "yyyyMMddHHmmss")

if (Test-Path nupkg) { Remove-Item nupkg -Recurse -Force }
dotnet pack src/ManimSharp.Cli -c Release -o nupkg -p:Version=$version
if ($LASTEXITCODE -ne 0) { throw "Packing failed." }

dotnet tool update --global ManimSharp.Cli --add-source ./nupkg --version $version
if ($LASTEXITCODE -ne 0) { throw "Installation failed." }

Write-Host "Installed. Open a new terminal and type: manimsharp --help"
