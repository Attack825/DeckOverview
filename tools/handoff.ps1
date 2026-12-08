# handoff.ps1 — 等你关掉游戏，然后自动「部署 + 重启 + 抓日志」
# 用途：游戏正在跑（dll 被占用）时，不强行杀进程，改成等它自然退出。
# 用法: ./tools/handoff.ps1 [-TimeoutMinutes 15] [-Tail 90]
param(
  [int]$TimeoutMinutes = 15,
  [int]$Tail = 90
)
$ErrorActionPreference = "Stop"

$deadline = (Get-Date).AddMinutes($TimeoutMinutes)
$proc = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue
if (-not $proc) {
  Write-Host "[handoff] game not running; building + launching now"
} else {
  Write-Host "[handoff] waiting for SlayTheSpire2 (pid $($proc.Id)) to exit, up to $TimeoutMinutes min..."
  while ((Get-Date) -lt $deadline -and (Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue)) {
    Start-Sleep -Seconds 2
  }
  if (Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue) {
    Write-Host "[handoff] still running after $TimeoutMinutes min; giving up (nothing was changed)"
    exit 1
  }
  Write-Host "[handoff] game exited; deploying"
}

& (Join-Path $PSScriptRoot "dev.ps1") -Configuration Debug -Tail $Tail
