# Best-effort MSVC + Windows SDK paths when vcvarsall.bat is missing.
$ErrorActionPreference = "Stop"

function Get-LatestChildDir([string]$Root) {
    if (-not (Test-Path $Root)) { return $null }
    Get-ChildItem $Root -Directory | Sort-Object Name -Descending | Select-Object -First 1
}

$candidates = @(
    "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Tools\MSVC",
    "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Tools\MSVC",
    "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\VC\Tools\MSVC"
)

$msvc = $null
foreach ($base in $candidates) {
    $msvc = Get-LatestChildDir $base
    if ($msvc) { break }
}

if (-not $msvc) {
    Write-Warning "MSVC toolset not found; Rust builds may fail."
    return
}

$vcruntime = Join-Path $msvc.FullName "include\vcruntime.h"
if (-not (Test-Path $vcruntime)) {
    Write-Warning "Missing $vcruntime — repair Visual Studio 'Desktop development with C++' workload."
}

$kitInclude = Get-LatestChildDir "C:\Program Files (x86)\Windows Kits\10\Include"
$kitLib = Get-LatestChildDir "C:\Program Files (x86)\Windows Kits\10\Lib"

$env:INCLUDE = @(
    (Join-Path $msvc.FullName "include"),
    (Join-Path $kitInclude.FullName "ucrt"),
    (Join-Path $kitInclude.FullName "shared"),
    (Join-Path $kitInclude.FullName "um")
) -join ";"

$env:LIB = @(
    (Join-Path $msvc.FullName "lib\x64"),
    (Join-Path $msvc.FullName "lib\onecore\x64"),
    (Join-Path $kitLib.FullName "ucrt\x64"),
    (Join-Path $kitLib.FullName "um\x64")
) -join ";"

$env:Path = (Join-Path $msvc.FullName "bin\HostX64\x64") + ";" + $env:Path

Write-Host "MSVC env: $($msvc.FullName)"