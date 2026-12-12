#Requires -Version 5.1
# Copy already-built Windows installers into Setup/Windows/artifacts. Does not create packages.
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = Split-Path -Parent (Split-Path -Parent $here)
$dest = Join-Path $here "artifacts"
New-Item -ItemType Directory -Force $dest | Out-Null

$files = New-Object System.Collections.Generic.List[string]

$legacyRelease = Join-Path $repo "legacy\windows-wpf\release"
if (Test-Path $legacyRelease) {
  Get-ChildItem $legacyRelease -File | Where-Object {
    $_.Name -eq "Proxilience.Setup.exe" -or
    $_.Name -eq "checksums.txt" -or
    $_.Name -like "Proxilience-*-win-x64.zip"
  } | ForEach-Object { $files.Add($_.FullName) }
}

$bundle = Join-Path $repo "target\release\bundle"
if (Test-Path $bundle) {
  Get-ChildItem $bundle -Recurse -File | Where-Object {
    $_.Extension -in @(".msi", ".exe")
  } | ForEach-Object { $files.Add($_.FullName) }
}

$hostExe = Join-Path $repo "target\release\proxilience-desktop.exe"
if (Test-Path $hostExe) { $files.Add($hostExe) }

if ($files.Count -eq 0) {
  throw "No Windows installer artifacts found. Build the legacy setup or the Tauri bundle first."
}

foreach ($file in $files) {
  Copy-Item $file (Join-Path $dest (Split-Path $file -Leaf)) -Force
}
Write-Host "Staged $($files.Count) file(s) in $dest"
