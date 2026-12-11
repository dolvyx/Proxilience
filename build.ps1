#Requires -Version 5.1
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $Root

Write-Host "==> Proxilience build (self-contained + engine)" -ForegroundColor Cyan

$appProj = Join-Path $Root "src\Proxilience\Proxilience.csproj"
$setupProj = Join-Path $Root "src\Proxilience.Setup\Proxilience.Setup.csproj"
$stage = Join-Path $Root ".build"
$out = Join-Path $Root "release"
$payload = Join-Path $stage "payload"
$engine = Join-Path $payload "engine"
$setupRes = Join-Path $Root "src\Proxilience.Setup\Resources"
$payloadZip = Join-Path $setupRes "payload.zip"

# Keep repo root clean — never drop binaries there.
@(
  (Join-Path $Root "Proxilience.exe"),
  (Join-Path $Root "Proxilience.Setup.exe"),
  (Join-Path $Root "Proxilience")
) | ForEach-Object {
  if (Test-Path $_) { Remove-Item $_ -Recurse -Force -ErrorAction SilentlyContinue }
}

Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $payload, $engine, $setupRes, $out | Out-Null

Write-Host "==> Publish app (self-contained, no .NET install needed)"
dotnet publish $appProj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o $payload

Copy-Item (Join-Path $Root "assets\logo.ico") (Join-Path $payload "logo.ico") -Force

function Get-SingBox {
  Write-Host "==> Prepare sing-box + wintun into payload\engine"
  $cached = Join-Path $env:LOCALAPPDATA "Proxilience\engine"
  $dstExe = Join-Path $engine "sing-box.exe"
  $dstDll = Join-Path $engine "wintun.dll"

  if ((Test-Path (Join-Path $cached "sing-box.exe")) -and (Test-Path (Join-Path $cached "wintun.dll"))) {
    Write-Host "    using cached engine from $cached"
    Copy-Item (Join-Path $cached "sing-box.exe") $dstExe -Force
    Copy-Item (Join-Path $cached "wintun.dll") $dstDll -Force
  }
  else {
    $headers = @{ "User-Agent" = "Proxilience-Build/1.6" }
    $prevProgress = $ProgressPreference
    $ProgressPreference = "SilentlyContinue"
    try {
      $release = Invoke-RestMethod -Uri "https://api.github.com/repos/SagerNet/sing-box/releases/latest" -Headers $headers
      $ver = $release.tag_name.TrimStart("v")
      $asset = $release.assets | Where-Object { $_.name -eq "sing-box-$ver-windows-amd64.zip" } | Select-Object -First 1
      if (-not $asset) { throw "sing-box windows-amd64 asset not found" }

      $sbZip = Join-Path $stage "sing-box.zip"
      Write-Host "    downloading $($asset.name)…"
      Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $sbZip -Headers $headers -UseBasicParsing
      $sbExtract = Join-Path $stage "sing-box-extract"
      if (Test-Path $sbExtract) { Remove-Item $sbExtract -Recurse -Force }
      Expand-Archive $sbZip $sbExtract
      $sbExe = Get-ChildItem $sbExtract -Recurse -Filter "sing-box.exe" | Select-Object -First 1
      Copy-Item $sbExe.FullName $dstExe -Force
      $wtBeside = Join-Path $sbExe.DirectoryName "wintun.dll"
      if (Test-Path $wtBeside) { Copy-Item $wtBeside $dstDll -Force }

      if (-not (Test-Path $dstDll)) {
        $wtZip = Join-Path $stage "wintun.zip"
        Write-Host "    downloading wintun…"
        Invoke-WebRequest -Uri "https://www.wintun.net/builds/wintun-0.14.1.zip" -OutFile $wtZip -UseBasicParsing
        $wtExtract = Join-Path $stage "wintun-extract"
        if (Test-Path $wtExtract) { Remove-Item $wtExtract -Recurse -Force }
        Expand-Archive $wtZip $wtExtract
        $dll = Get-ChildItem $wtExtract -Recurse -Filter "wintun.dll" | Where-Object { $_.FullName -match "\\amd64\\" } | Select-Object -First 1
        if (-not $dll) { $dll = Get-ChildItem $wtExtract -Recurse -Filter "wintun.dll" | Select-Object -First 1 }
        Copy-Item $dll.FullName $dstDll -Force
      }
    }
    finally {
      $ProgressPreference = $prevProgress
    }
  }

  if (-not (Test-Path $dstExe)) { throw "sing-box.exe missing" }
  if (-not (Test-Path $dstDll)) { throw "wintun.dll missing" }
  Write-Host "    engine OK"
}

Get-SingBox

$version = "1.6.3"
$payloadExe = Join-Path $payload "Proxilience.exe"
$payloadSb = Join-Path $engine "sing-box.exe"
$payloadWt = Join-Path $engine "wintun.dll"

function Invoke-ProxilienceSign([string]$path) {
  $cert = $env:PROXILIENCE_CERT
  if (-not $cert -or -not (Test-Path $cert)) { return $false }
  $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
  if (-not $signtool) {
    Write-Host "    signtool.exe not found — skip $([IO.Path]::GetFileName($path))" -ForegroundColor Yellow
    return $false
  }
  $pwdArg = @()
  if ($env:PROXILIENCE_CERT_PASSWORD) {
    $pwdArg = @("/p", $env:PROXILIENCE_CERT_PASSWORD)
  }
  & signtool.exe sign /fd SHA256 /f $cert @pwdArg /tr http://timestamp.digicert.com /td SHA256 $path
  if ($LASTEXITCODE -ne 0) { throw "signtool failed for $path" }
  & signtool.exe verify /pa $path | Out-Null
  return $true
}

# Sign app before packing into Setup so the installed binary is signed too.
if ($env:PROXILIENCE_CERT -and (Test-Path $env:PROXILIENCE_CERT)) {
  Write-Host "==> Signing payload Proxilience.exe"
  [void](Invoke-ProxilienceSign $payloadExe)
}
else {
  Write-Host "==> Signing skipped (set PROXILIENCE_CERT to enable)" -ForegroundColor DarkYellow
}

Write-Host "==> Pack payload.zip for installer"
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
Compress-Archive -Path (Join-Path $payload "*") -DestinationPath $payloadZip -CompressionLevel Optimal

Write-Host "==> Publish setup (self-contained, embeds payload)"
dotnet publish $setupProj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o (Join-Path $stage "setup")

$setupExe = Join-Path $out "Proxilience.Setup.exe"
Copy-Item (Join-Path $stage "setup\Proxilience.Setup.exe") $setupExe -Force

if ($env:PROXILIENCE_CERT -and (Test-Path $env:PROXILIENCE_CERT)) {
  Write-Host "==> Signing Proxilience.Setup.exe"
  [void](Invoke-ProxilienceSign $setupExe)
}

Write-Host "==> Smoke checks"
if (-not (Test-Path $setupExe)) { throw "Setup exe missing" }
if (-not (Test-Path $payloadExe)) { throw "payload Proxilience.exe missing" }
if (-not (Test-Path $payloadSb)) { throw "payload sing-box.exe missing" }
if (-not (Test-Path $payloadWt)) { throw "payload wintun.dll missing" }
$setupLen = (Get-Item $setupExe).Length
$exeLen = (Get-Item $payloadExe).Length
if ($setupLen -lt 1MB) { throw "Setup exe suspiciously small ($setupLen bytes)" }
if ($exeLen -lt 1MB) { throw "Proxilience.exe suspiciously small ($exeLen bytes)" }
$fs = [IO.File]::OpenRead($payloadExe)
try {
  $b0 = $fs.ReadByte(); $b1 = $fs.ReadByte()
  if ($b0 -ne 0x4D -or $b1 -ne 0x5A) { throw "Proxilience.exe is not a PE binary" }
}
finally { $fs.Dispose() }
$sbOut = & $payloadSb version 2>&1 | Out-String
if ($sbOut -notmatch "(?i)sing-box|version") {
  throw "sing-box version check failed: $sbOut"
}
Write-Host "    smoke OK (setup=$([math]::Round($setupLen/1MB,1))MB pe+engine)"

# Portable only on demand — users get a single Setup.exe.
if ($args -contains "-Portable") {
  $portable = Join-Path $out "portable"
  if (Test-Path $portable) { Remove-Item $portable -Recurse -Force }
  Copy-Item $payload $portable -Recurse
  $zip = Join-Path $out "Proxilience-$version-win-x64.zip"
  if (Test-Path $zip) { Remove-Item $zip -Force }
  Compress-Archive -Path (Join-Path $portable "*") -DestinationPath $zip -CompressionLevel Optimal
  Write-Host "    also wrote release\portable\ and $([IO.Path]::GetFileName($zip))"
}

$hashes = @()
$hashes += "$((Get-FileHash $setupExe -Algorithm SHA256).Hash)  Proxilience.Setup.exe"
if (Test-Path (Join-Path $out "Proxilience-$version-win-x64.zip")) {
  $zipName = "Proxilience-$version-win-x64.zip"
  $hashes += "$((Get-FileHash (Join-Path $out $zipName) -Algorithm SHA256).Hash)  $zipName"
}
$hashes -join "`n" | Set-Content -Encoding ascii (Join-Path $out "checksums.txt")
Write-Host "    wrote release\checksums.txt"

$setupSize = [math]::Round((Get-Item $setupExe).Length / 1MB, 1)

Write-Host ""
Write-Host "Done — give users ONLY this one file:" -ForegroundColor Green
Write-Host "  release\Proxilience.Setup.exe  ($setupSize MB)"
Write-Host "  .build\  = intermediate (gitignored)"
Write-Host "  portable = .\build.ps1 -Portable"
