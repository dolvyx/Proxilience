#Requires -Version 5.1
# Load MSVC / Windows SDK into the current PowerShell session for cargo/tauri.
$ErrorActionPreference = "Stop"

function Find-Vcvars {
  $vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
  if (Test-Path $vswhere) {
    $install = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if ($install) {
      $bat = Join-Path $install "VC\Auxiliary\Build\vcvars64.bat"
      if (Test-Path $bat) { return $bat }
    }
  }
  @(
    "C:\Program Files\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat",
    "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat",
    "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
  ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}

$vcvars = Find-Vcvars
if (-not $vcvars) {
  Write-Error "vcvars64.bat not found. Install VS Build Tools with C++ workload."
}

$tmp = [IO.Path]::GetTempFileName() + ".cmd"
@"
@echo off
call "$vcvars" >nul
set
"@ | Set-Content -Encoding ascii $tmp
cmd /c $tmp | ForEach-Object {
  if ($_ -match '^([^=]+)=(.*)$') {
    Set-Item -Path "Env:$($Matches[1])" -Value $Matches[2]
  }
}
Remove-Item $tmp -Force -ErrorAction SilentlyContinue
$env:Path = "$env:USERPROFILE\.cargo\bin;$env:Path"
Write-Host "MSVC env ready ($vcvars)" -ForegroundColor Green
