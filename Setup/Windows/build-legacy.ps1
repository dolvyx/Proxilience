#Requires -Version 5.1
# Build the legacy WPF installer, then stage its outputs under Setup/Windows/artifacts.
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = Split-Path -Parent (Split-Path -Parent $here)
& (Join-Path $repo "legacy\windows-wpf\build.ps1") @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& (Join-Path $here "stage.ps1")
