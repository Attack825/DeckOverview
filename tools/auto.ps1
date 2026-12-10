# auto.ps1 - 全自动：构建 -> 部署 -> 启动 -> 等窗口 -> 按计划点击 -> 定时截图
# 用法:
#   ./tools/auto.ps1                      # 启动后每 5 秒截一张，共 6 张
#   ./tools/auto.ps1 -Plan docs/plans/menu.json   # 按点击计划走（截图 + 点击交替）
#   ./tools/auto.ps1 -NoBuild -Keep       # 游戏已开着：只截图
param(
  [string]$Plan = "",
  [int]$Shots = 6,
  [int]$Interval = 5,
  [switch]$NoBuild,
  [switch]$Keep
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$shots = Join-Path $root "docs/shots"
New-Item -ItemType Directory -Force $shots | Out-Null

if (-not $Keep -and -not $NoBuild) {
  $p = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue
  if ($p) {
    Write-Host "[auto] closing running game"
    $p | ForEach-Object { try { $_.CloseMainWindow() | Out-Null } catch { } }
    $dl = (Get-Date).AddSeconds(8)
    while ((Get-Date) -lt $dl -and (Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 300 }
    Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
  }
  & (Join-Path $PSScriptRoot "dev.ps1") -Configuration Debug -NoLaunch
}

if (-not (Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue)) {
  $game = "D:/steam/steamapps/common/Slay the Spire 2"
  $appid = Join-Path $game "steam_appid.txt"
  if (-not (Test-Path $appid)) { "2868840" | Set-Content $appid -Encoding ascii }
  Start-Process -FilePath (Join-Path $game "SlayTheSpire2.exe") -WorkingDirectory $game
}

Write-Host "[auto] waiting for game window..."
$dl2 = (Get-Date).AddSeconds(90)
while ((Get-Date) -lt $dl2) {
  $p = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
  if ($p) { break }
  Start-Sleep -Seconds 2
}
if (-not $p) { throw "game window not found" }

function Shot([string]$tag) {
  $f = Join-Path $shots ("auto-" + $tag + "-" + (Get-Date -Format "HHmmss") + ".png")
  & (Join-Path $PSScriptRoot "capture.ps1") -Path $f | Out-Null
  Write-Host ("[shot] " + $f)
}

if ($Plan -ne "") {
  $steps = Get-Content $Plan -Raw | ConvertFrom-Json
  $i = 0
  foreach ($s in $steps) {
    Start-Sleep -Milliseconds ([int]$s.delayMs)
    Shot ("step" + $i)
    if ($s.x -ne $null -and $s.y -ne $null) {
      & (Join-Path $PSScriptRoot "click.ps1") -X ([int]$s.x) -Y ([int]$s.y) | Out-Null
      Write-Host ("[click] " + $s.x + "," + $s.y)
    }
    $i++
  }
  Shot "final"
} else {
  for ($k = 0; $k -lt $Shots; $k++) {
    Start-Sleep -Seconds $Interval
    Shot ([string]$k)
  }
}
Write-Host "[auto] done"