# 截设置页与个人中心页：启动 demo → 移动窗口到原点 → 模拟点击侧边栏 → 客户区截图
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$asset = Join-Path $root 'assets'
$demoExe = Join-Path $env:TEMP 'doushen_demo.exe'

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W2 {
    [DllImport("user32.dll")] public static extern void SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int h2, bool repaint);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    public const uint LDOWN = 0x0002, LUP = 0x0004;
    public struct RECT { public int Left, Top, Right, Bottom; }
    public struct POINT { public int X; public int Y; }
}
"@
[W2]::SetProcessDPIAware() | Out-Null

Get-Process -Name 'doushen_demo' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
Start-Process -FilePath $demoExe -ArgumentList '--demo' | Out-Null

$deadline = (Get-Date).AddSeconds(60)
$proc = $null
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    $proc = Get-Process -Name 'doushen_demo' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if ($proc) { break }
}
if (-not $proc) { throw '没找到主窗口' }
$hwnd = [IntPtr]$proc.MainWindowHandle
Start-Sleep -Seconds 2
[W2]::MoveWindow($hwnd, 0, 0, 1120, 820, $true) | Out-Null
Start-Sleep -Milliseconds 600
[W2]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Milliseconds 500

# 客户区在屏幕上的真实原点（含标题栏偏移），点击坐标要基于它换算
$clientOrigin = New-Object W2+POINT
[W2]::ClientToScreen($hwnd, [ref]$clientOrigin) | Out-Null
"client origin: $($clientOrigin.X), $($clientOrigin.Y)"

function Click-At([int]$x, [int]$y) {
    [W2]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 200
    [W2]::mouse_event([W2]::LDOWN, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 120
    [W2]::mouse_event([W2]::LUP, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 700
}

function Shoot([string]$path) {
    $rect = New-Object W2+RECT
    [W2]::GetClientRect($hwnd, [ref]$rect) | Out-Null
    $origin = New-Object W2+POINT
    [W2]::ClientToScreen($hwnd, [ref]$origin) | Out-Null
    $w = $rect.Right - $rect.Left
    $h = $rect.Bottom - $rect.Top
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($origin.X, $origin.Y, 0, 0, (New-Object System.Drawing.Size $w, $h))
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host ("saved " + $path + "  ($w x $h)")
}

# 导航项中心客户区 y = 132 + index*48；设置 index4=324，个人中心 index6=420
Click-At ($clientOrigin.X + 110) ($clientOrigin.Y + 324)
Shoot (Join-Path $asset 'screenshot-settings.png')

Click-At ($clientOrigin.X + 110) ($clientOrigin.Y + 420)
Shoot (Join-Path $asset 'screenshot-about.png')

Get-Process -Name 'doushen_demo' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
'done'
