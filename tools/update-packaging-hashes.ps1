#Requires -Version 5.1
# Compatibility entry point. The manifests and hash updater now live under Setup/Windows.
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
& (Join-Path $repo "Setup\Windows\update-packaging-hashes.ps1")
exit $LASTEXITCODE
