# capture.ps1 - 截取游戏窗口（优先 PrintWindow，可截被遮挡的窗口）
# 用法: ./tools/capture.ps1 [-Path docs/shots/a.png] [-FullScreen]
param(
  [string]$Path = "",
  [switch]$FullScreen
)
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public class W32Cap {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
}
"@
[W32Cap]::SetProcessDPIAware() | Out-Null

$h = [IntPtr]::Zero; $w = 0; $ht = 0; $x = 0; $y = 0
if (-not $FullScreen) {
  $proc = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
  if ($proc) {
    $h = $proc.MainWindowHandle
    $r = New-Object W32Cap+RECT
    if ([W32Cap]::GetWindowRect($h, [ref]$r)) {
      $x = $r.Left; $y = $r.Top; $w = $r.Right - $r.Left; $ht = $r.Bottom - $r.Top
    }
  }
}
if ($w -le 0 -or $ht -le 0) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $x = $b.X; $y = $b.Y; $w = $b.Width; $ht = $b.Height; $h = [IntPtr]::Zero
}

if ($Path -eq "") {
  $dir = Join-Path (Split-Path $PSScriptRoot -Parent) "docs/shots"
  New-Item -ItemType Directory -Force $dir | Out-Null
  $Path = Join-Path $dir ("auto-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".png")
} else {
  $d = Split-Path $Path -Parent
  if ($d) { New-Item -ItemType Directory -Force $d | Out-Null }
}

$bmp = New-Object System.Drawing.Bitmap($w, $ht)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$ok = $false
if ($h -ne [IntPtr]::Zero) {
  $hdc = $g.GetHdc()
  $ok = [W32Cap]::PrintWindow($h, $hdc, 2)
  $g.ReleaseHdc($hdc)
}
if (-not $ok -or $FullScreen) {
  [W32Cap]::SetForegroundWindow($h) | Out-Null
  Start-Sleep -Milliseconds 400
  $g.CopyFromScreen($x, $y, 0, 0, (New-Object System.Drawing.Size($w, $ht)))
}
$bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Write-Output ($Path + " (" + $w + "x" + $ht + ", printwindow=" + $ok + ")")