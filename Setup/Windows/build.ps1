#Requires -Version 5.1
# Build the Desktop 2.0 MSI and NSIS installers, then stage them.
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = Split-Path -Parent (Split-Path -Parent $here)
. (Join-Path $repo "scripts\msvc-env.ps1")
Push-Location (Join-Path $repo "Desktop")
try {
  npm ci
  if ($LASTEXITCODE -ne 0) { npm install }
  if ($LASTEXITCODE -ne 0) { throw "npm install failed" }
  npx tauri build
  if ($LASTEXITCODE -ne 0) { throw "tauri build failed" }
}
finally {
  Pop-Location
}
& (Join-Path $here "stage.ps1")
