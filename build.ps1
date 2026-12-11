param(
    [switch]$Dev,
    [switch]$Release
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

. (Join-Path $root "tools\msvc-env.ps1")

$desktop = Join-Path $root "apps\desktop"
Push-Location $desktop
try {
    if (-not (Test-Path "node_modules")) {
        npm ci
    }
    if ($Dev) {
        npm run tauri -- dev -- --no-elevate
    } else {
        $profile = if ($Release) { "release" } else { "debug" }
        npm run tauri -- build -- --profile $profile
    }
} finally {
    Pop-Location
}