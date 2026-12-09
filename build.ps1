#Requires -Version 5.1
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $Root

Write-Host "==> Proxilience build" -ForegroundColor Cyan

$appProj = Join-Path $Root "src\Proxilience\Proxilience.csproj"
$setupProj = Join-Path $Root "src\Proxilience.Setup\Proxilience.Setup.csproj"
$stage = Join-Path $Root ".build"
$payload = Join-Path $stage "payload"

Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $payload | Out-Null

Write-Host "==> Publish app"
dotnet publish $appProj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o $payload

Copy-Item (Join-Path $payload "Proxilience.exe") (Join-Path $Root "Proxilience.exe") -Force
Copy-Item (Join-Path $Root "assets\logo.ico") (Join-Path $payload "logo.ico") -Force

Write-Host "==> Publish setup"
dotnet publish $setupProj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o (Join-Path $stage "setup")

# Ship installer next to payload copy so FindPayload works from BaseDirectory
Copy-Item (Join-Path $payload "Proxilience.exe") (Join-Path $stage "setup\Proxilience.exe") -Force
Copy-Item (Join-Path $Root "assets\logo.ico") (Join-Path $stage "setup\logo.ico") -Force
Copy-Item (Join-Path $stage "setup\Proxilience.Setup.exe") (Join-Path $Root "Proxilience.Setup.exe") -Force

# Keep root clean: only ship artifacts + sources
Remove-Item (Join-Path $Root "dist") -Recurse -Force -ErrorAction SilentlyContinue

Write-Host ""
Write-Host "Готово:" -ForegroundColor Green
Write-Host "  $Root\Proxilience.exe"
Write-Host "  $Root\Proxilience.Setup.exe"
Write-Host ""
Write-Host "Мастер: Proxilience.Setup.exe  |  Запуск: Proxilience.exe"
