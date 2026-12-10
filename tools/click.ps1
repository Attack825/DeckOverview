# click.ps1 - 给游戏窗口发鼠标点击/按键（基于屏幕坐标，坐标可从截图量出来）
# 用法: ./tools/click.ps1 -X 960 -Y 540           # 左键单击
#       ./tools/click.ps1 -Key "Enter"            # 按键
param(
  [int]$X = -1,
  [int]$Y = -1,
  [ValidateSet("left","right")][string]$Button = "left",
  [string]$Key = ""
)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W32Input {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flag, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  public const uint LEFTDOWN = 0x0002, LEFTUP = 0x0004, RIGHTDOWN = 0x0008, RIGHTUP = 0x0010;
  public const uint KEYUP = 0x0002;
}
"@

[W32Input]::SetProcessDPIAware() | Out-Null

$proc = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { throw "game window not found" }

Add-Type -AssemblyName System.Windows.Forms
$w32 = @"
using System;
using System.Runtime.InteropServices;
public class W32Fg { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }
"@
Add-Type $w32
[W32Fg]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
Start-Sleep -Milliseconds 250

if ($Key -ne "") {
  $vk = [System.Windows.Forms.Keys]::$Key
  [W32Input]::keybd_event([byte]$vk, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 60
  [W32Input]::keybd_event([byte]$vk, 0, [W32Input]::KEYUP, [UIntPtr]::Zero)
  Write-Output ("key " + $Key)
  exit 0
}

if ($X -lt 0 -or $Y -lt 0) { throw "need -X/-Y or -Key" }
[W32Input]::SetCursorPos($X, $Y) | Out-Null
Start-Sleep -Milliseconds 120
if ($Button -eq "left") {
  [W32Input]::mouse_event([W32Input]::LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 60
  [W32Input]::mouse_event([W32Input]::LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
} else {
  [W32Input]::mouse_event([W32Input]::RIGHTDOWN, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 60
  [W32Input]::mouse_event([W32Input]::RIGHTUP, 0, 0, 0, [UIntPtr]::Zero)
}
Write-Output ("click " + $Button + " " + $X + "," + $Y)