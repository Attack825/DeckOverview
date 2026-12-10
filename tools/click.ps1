# click.ps1 - 给游戏窗口发鼠标点击/按键（屏幕坐标，DPI 感知，强制切前台）
# 用法: ./tools/click.ps1 -X 960 -Y 540 [-Button left|right]
#       ./tools/click.ps1 -Key Enter
param(
  [int]$X = -1,
  [int]$Y = -1,
  [ValidateSet("left","right")][string]$Button = "left",
  [string]$Key = ""
)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W32In {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
  [DllImport("user32.dll")] public static extern IntPtr SetFocus(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr SetActiveWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
  public const uint LD = 0x0002, LU = 0x0004, RD = 0x0008, RU = 0x0010, KU = 0x0002;
}
"@
[W32In]::SetProcessDPIAware() | Out-Null

$proc = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { throw "game window not found" }
$h = $proc.MainWindowHandle

# 强制切前台：Alt 解锁 -> ShowWindow -> AttachThreadInput -> SetForegroundWindow
[W32In]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
[W32In]::ShowWindow($h, 9) | Out-Null
$pidFg = 0
$tidFg = [W32In]::GetWindowThreadProcessId([W32In]::GetForegroundWindow(), [ref]$pidFg)
$tidMe = [W32In]::GetCurrentThreadId()
if ($tidFg -ne 0 -and $tidFg -ne $tidMe) { [W32In]::AttachThreadInput($tidMe, $tidFg, $true) | Out-Null }
[W32In]::BringWindowToTop($h) | Out-Null
[W32In]::SetForegroundWindow($h) | Out-Null
[W32In]::SwitchToThisWindow($h, $true)
[W32In]::SetActiveWindow($h) | Out-Null
[W32In]::SetFocus($h) | Out-Null
[W32In]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x0001 -bor 0x0002) | Out-Null
[W32In]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x0001 -bor 0x0002) | Out-Null
if ($tidFg -ne 0 -and $tidFg -ne $tidMe) { [W32In]::AttachThreadInput($tidMe, $tidFg, $false) | Out-Null }
[W32In]::keybd_event(0x12, 0, [W32In]::KU, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 300
$fg = [W32In]::GetForegroundWindow()
Write-Output ("foreground=" + ($fg -eq $h) + " (hwnd=" + $h + ")")

if ($Key -ne "") {
  Add-Type -AssemblyName System.Windows.Forms
  $vk = [System.Windows.Forms.Keys]::$Key
  [W32In]::keybd_event([byte]$vk, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 70
  [W32In]::keybd_event([byte]$vk, 0, [W32In]::KU, [UIntPtr]::Zero)
  Write-Output ("key " + $Key)
  exit 0
}

if ($X -lt 0 -or $Y -lt 0) { throw "need -X/-Y or -Key" }
[W32In]::SetCursorPos($X, $Y) | Out-Null
Start-Sleep -Milliseconds 200
if ($Button -eq "left") {
  [W32In]::mouse_event([W32In]::LD, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 80
  [W32In]::mouse_event([W32In]::LU, 0, 0, 0, [UIntPtr]::Zero)
} else {
  [W32In]::mouse_event([W32In]::RD, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 80
  [W32In]::mouse_event([W32In]::RU, 0, 0, 0, [UIntPtr]::Zero)
}
Write-Output ("click " + $Button + " " + $X + "," + $Y)