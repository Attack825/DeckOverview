# dev.ps1 — 构建 → 部署 → 启动 → 抓日志，一条命令
# 用法:
#   ./tools/dev.ps1                 # 关游戏(若有) → Debug 构建 → 部署 → 启动
#   ./tools/dev.ps1 -Tail 60        # 上面全部 + 启动后抓 60 秒 godot.log 里跟本 mod 有关的行
#   ./tools/dev.ps1 -KeepGame       # 游戏开着也别关（会因 dll 被占用而部署失败，仅用于只想编译时）
#   ./tools/dev.ps1 -NoLaunch       # 只构建部署
param(
  [ValidateSet("Debug","Release")][string]$Configuration = "Debug",
  [switch]$NoLaunch,
  [switch]$KeepGame,
  [switch]$ForceSteamOff,
  [int]$Tail = 0
)
$ErrorActionPreference = "Stop"

$game = "D:/steam/steamapps/common/Slay the Spire 2"
$exe  = Join-Path $game "SlayTheSpire2.exe"
$log  = Join-Path $env:APPDATA "SlayTheSpire2/logs/godot.log"

# 游戏加载 mod dll 后会一直持有文件句柄 → 不关掉就部署不了（MSB3027）
$proc = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue
if ($proc -and -not $KeepGame) {
  Write-Host "[stop] SlayTheSpire2 is running (pid $($proc.Id)); closing so the dll can be replaced"
  $proc | ForEach-Object { try { $_.CloseMainWindow() | Out-Null } catch { } }
  $deadline = (Get-Date).AddSeconds(8)
  while ((Get-Date) -lt $deadline -and (Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue)) {
    Start-Sleep -Milliseconds 300
  }
  $still = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue
  if ($still) { $still | Stop-Process -Force; Start-Sleep -Seconds 2 }
  Write-Host "[stop] done"
}

& (Join-Path $PSScriptRoot "build.ps1") -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw "build/deploy failed" }
if ($NoLaunch) { Write-Host "[done] deployed only"; exit 0 }

$appid = Join-Path $game "steam_appid.txt"
$gameArgs = @()
if ($ForceSteamOff) {
  $gameArgs += "--force-steam=off"
} elseif (-not (Test-Path $appid)) {
  "2868840" | Set-Content $appid -Encoding ascii
  Write-Host "[setup] created steam_appid.txt = 2868840"
}

Write-Host "[launch] $exe"
Start-Process -FilePath $exe -WorkingDirectory $game -ArgumentList $gameArgs

if ($Tail -gt 0) {
  Write-Host "[tail] $Tail s, filter = DeckOverview|Exception|Failed to load"
  $deadline = (Get-Date).AddSeconds($Tail)
  $seen = 0
  while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 700
    if (-not (Test-Path $log)) { continue }
    $lines = Select-String -Path $log -Pattern "DeckOverview|Exception|Failed to load" -ErrorAction SilentlyContinue
    if ($lines -and $lines.Count -gt $seen) {
      $lines[$seen..($lines.Count - 1)] | ForEach-Object { $_.Line }
      $seen = $lines.Count
    }
  }
  Write-Host "[tail] done ($seen line(s))"
}
