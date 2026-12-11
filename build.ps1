#Requires -Version 5.1
# Proxilience 2.0 — thin dispatcher. Legacy WPF lives under legacy/windows-wpf.
param(
  [switch]$Legacy,
  [switch]$Core,
  [switch]$Desktop
)
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $Root

if ($Legacy) {
  & (Join-Path $Root "legacy\windows-wpf\build.ps1") @args
  exit $LASTEXITCODE
}

. (Join-Path $Root "scripts\msvc-env.ps1")

if ($Core -or (-not $Desktop)) {
  Write-Host "==> cargo build/test core+engine" -ForegroundColor Cyan
  cargo build -p proxilience-core -p proxilience-engine
  cargo test -p proxilience-core -p proxilience-engine
}

if ($Desktop) {
  Write-Host "==> desktop frontend + host" -ForegroundColor Cyan
  Push-Location (Join-Path $Root "apps\desktop")
  npm install
  npm run build
  Pop-Location
  cargo build -p proxilience-desktop
}

Write-Host "Done. For legacy 1.6 installer: .\build.ps1 -Legacy" -ForegroundColor Green
