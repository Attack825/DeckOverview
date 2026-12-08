# build.ps1 — 本仓库唯一允许的构建入口（绕开机器的 MSBuildExtensionsPath 陷阱）
# 用法: ./tools/build.ps1 [-Configuration Debug|Release] [-NoDeploy]
param(
  [ValidateSet("Debug","Release")][string]$Configuration = "Release",
  [switch]$NoDeploy
)
$ErrorActionPreference = "Stop"

# ⚠️ 本机的 MSBuildExtensionsPath 指向 VS2022 BuildTools，会让 dotnet restore 在【任何】项目上报
#    "Invalid restore input. Missing required property OutputPath for project type PackageReference"。
#    清掉它（只影响本进程的子进程）再构建。
if ($env:MSBuildExtensionsPath) {
  Write-Host "[env] unset MSBuildExtensionsPath ($($env:MSBuildExtensionsPath))"
  Remove-Item env:MSBuildExtensionsPath
}

$repo = Split-Path $PSScriptRoot -Parent
$csproj = Join-Path $repo "mod/DeckOverview.csproj"
if (-not (Test-Path $csproj)) { throw "missing project: $csproj" }

dotnet build $csproj -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }

$game = "D:/steam/steamapps/common/Slay the Spire 2"
$modDir = Join-Path $game "mods/DeckOverview"
$dll = if ($Configuration -eq "Release") { "mod/.godot/mono/temp/bin/Release/DeckOverview.dll" } else { "mod/.godot/mono/temp/bin/Debug/DeckOverview.dll" }
$dllPath = Join-Path $repo $dll
$manifest = Join-Path $repo "mod/DeckOverview.json"

if ($NoDeploy) { Write-Host "[skip] deploy"; exit 0 }
if (-not (Test-Path $dllPath)) { throw "built dll not found: $dllPath (Godot.NET.Sdk 输出在 .godot/mono/temp/bin/<Config>)" }

New-Item -ItemType Directory -Force $modDir | Out-Null
Copy-Item $dllPath $modDir -Force
if (Test-Path $manifest) { Copy-Item $manifest $modDir -Force }
Get-ChildItem $modDir | Select-Object Name,Length,LastWriteTime | Format-Table -AutoSize
