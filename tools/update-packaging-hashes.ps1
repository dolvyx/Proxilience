#Requires -Version 5.1
# Fill winget/scoop SHA256 from release\checksums.txt after build.ps1 -Portable.
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$checksums = Join-Path $Root "release\checksums.txt"
if (-not (Test-Path $checksums)) { throw "Missing $checksums — run .\build.ps1 -Portable first" }

$map = @{}
Get-Content $checksums | ForEach-Object {
  if ($_ -match '^\s*([A-Fa-f0-9]{64})\s+(.+)$') {
    $map[$Matches[2].Trim()] = $Matches[1].ToLowerInvariant()
  }
}

$setupHash = $map["Proxilience.Setup.exe"]
$zipEntry = $map.Keys | Where-Object { $_ -like "Proxilience-*-win-x64.zip" } | Select-Object -First 1
$zipHash = if ($zipEntry) { $map[$zipEntry] } else { $null }
$version = if ($zipEntry -match 'Proxilience-([0-9.]+)-win-x64\.zip') { $Matches[1] } else { $null }

if (-not $setupHash) { throw "Proxilience.Setup.exe hash missing in checksums.txt" }
if (-not $zipHash -or -not $version) { throw "portable zip hash/version missing — rebuild with -Portable" }

$scoop = Join-Path $Root "packaging\scoop\proxilience.json"
$scoopJson = Get-Content $scoop -Raw | ConvertFrom-Json
$scoopJson.version = $version
$scoopJson.architecture.'64bit'.url = "https://github.com/dolvyx/Proxilience/releases/download/v$version/Proxilience-$version-win-x64.zip"
$scoopJson.architecture.'64bit'.hash = $zipHash
$scoopJson | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 $scoop

$installer = Join-Path $Root "packaging\winget\dolvyx.Proxilience.installer.yaml"
$locale = Join-Path $Root "packaging\winget\dolvyx.Proxilience.locale.en-US.yaml"
$versionFile = Join-Path $Root "packaging\winget\dolvyx.Proxilience.yaml"

(Get-Content $installer -Raw) `
  -replace 'PackageVersion:\s*.+', "PackageVersion: $version" `
  -replace 'InstallerUrl:\s*.+', "InstallerUrl: https://github.com/dolvyx/Proxilience/releases/download/v$version/Proxilience.Setup.exe" `
  -replace 'InstallerSha256:\s*.+', ("InstallerSha256: " + $setupHash.ToUpperInvariant()) |
  Set-Content -Encoding utf8 $installer -NoNewline

(Get-Content $locale -Raw) `
  -replace 'PackageVersion:\s*.+', "PackageVersion: $version" `
  -replace 'ReleaseNotesUrl:\s*.+', "ReleaseNotesUrl: https://github.com/dolvyx/Proxilience/releases/tag/v$version" |
  Set-Content -Encoding utf8 $locale -NoNewline

(Get-Content $versionFile -Raw) `
  -replace 'PackageVersion:\s*.+', "PackageVersion: $version" |
  Set-Content -Encoding utf8 $versionFile -NoNewline

Write-Host "Updated packaging for v$version" -ForegroundColor Green
Write-Host "  Setup SHA256: $setupHash"
Write-Host "  Zip SHA256:   $zipHash"
