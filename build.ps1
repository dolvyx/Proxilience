#Requires -Version 5.1
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $Root

Write-Host "==> Proxilience build (self-contained + engine)" -ForegroundColor Cyan

$appProj = Join-Path $Root "src\Proxilience\Proxilience.csproj"
$setupProj = Join-Path $Root "src\Proxilience.Setup\Proxilience.Setup.csproj"
$stage = Join-Path $Root ".build"
$payload = Join-Path $stage "payload"
$engine = Join-Path $payload "engine"
$setupRes = Join-Path $Root "src\Proxilience.Setup\Resources"
$payloadZip = Join-Path $setupRes "payload.zip"

Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $payload, $engine, $setupRes | Out-Null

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
    $headers = @{ "User-Agent" = "Proxilience-Build/1.3" }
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

Write-Host "==> Pack payload.zip for installer"
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
Compress-Archive -Path (Join-Path $payload "*") -DestinationPath $payloadZip -CompressionLevel Optimal

Write-Host "==> Publish setup (self-contained, embeds payload)"
dotnet publish $setupProj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o (Join-Path $stage "setup")

Copy-Item (Join-Path $stage "setup\Proxilience.Setup.exe") (Join-Path $Root "Proxilience.Setup.exe") -Force
# Portable folder for power users / side-by-side with setup during testing
$portable = Join-Path $Root "Proxilience"
if (Test-Path $portable) { Remove-Item $portable -Recurse -Force }
Copy-Item $payload $portable -Recurse
Copy-Item (Join-Path $portable "Proxilience.exe") (Join-Path $Root "Proxilience.exe") -Force

$cert = $env:PROXILIENCE_CERT
if ($cert -and (Test-Path $cert)) {
  Write-Host "==> Signing Setup (PROXILIENCE_CERT)"
  $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
  if (-not $signtool) {
    Write-Host "    signtool.exe not found — skip signing" -ForegroundColor Yellow
  }
  else {
    $setupExe = Join-Path $Root "Proxilience.Setup.exe"
    $pwdArg = @()
    if ($env:PROXILIENCE_CERT_PASSWORD) {
      $pwdArg = @("/p", $env:PROXILIENCE_CERT_PASSWORD)
    }
    & signtool.exe sign /fd SHA256 /f $cert @pwdArg /tr http://timestamp.digicert.com /td SHA256 $setupExe
    & signtool.exe sign /fd SHA256 /f $cert @pwdArg /tr http://timestamp.digicert.com /td SHA256 (Join-Path $Root "Proxilience.exe")
  }
}

Remove-Item (Join-Path $Root "dist") -Recurse -Force -ErrorAction SilentlyContinue

$setupSize = [math]::Round((Get-Item (Join-Path $Root "Proxilience.Setup.exe")).Length / 1MB, 1)
$appSize = [math]::Round((Get-Item (Join-Path $Root "Proxilience.exe")).Length / 1MB, 1)

Write-Host ""
Write-Host "Готово (для обычных пользователей достаточно Setup):" -ForegroundColor Green
Write-Host "  Proxilience.Setup.exe  ($setupSize MB)  <- мастер со всеми зависимостями"
Write-Host "  Proxilience.exe        ($appSize MB)   <- portable (рядом должна быть папка engine)"
Write-Host "  Proxilience\           <- полный portable каталог"
