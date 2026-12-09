param(
    [string]$Out = "",
    [switch]$NoLaunch
)

# 用 asInvoker 演示副本启动界面（避免 UAC 打断），跑 --demo 填示例数据，按客户区截图
$ErrorActionPreference = 'Stop'
$root  = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$exe   = Join-Path $root 'dist\豆神暴力清.exe'
$asset = Join-Path $root 'assets'
New-Item -ItemType Directory -Force -Path $asset | Out-Null
if ([string]::IsNullOrEmpty($Out)) { $Out = Join-Path $asset 'screenshot.png' }

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W {
    [DllImport("user32.dll")] public static extern void SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")] public static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    public struct RECT { public int Left, Top, Right, Bottom; }
    public struct POINT { public int X, Y; }
}
"@
[W]::SetProcessDPIAware() | Out-Null

# 演示副本：用 asInvoker 清单重新编译一份到 TEMP，避免 UAC 打断截图
$demoExe = Join-Path $env:TEMP 'doushen_demo.exe'
Get-Process -Name 'doushen_demo' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$compileArgs = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    ('/win32icon:' + (Join-Path $root 'assets\app.ico')),
    ('/win32manifest:' + (Join-Path $root 'tools\demo.manifest')),
    ('/resource:' + (Join-Path $root 'assets\icon.png') + ',DouShen.icon.png'),
    ('/out:' + $demoExe)
) + $sources
& $csc @compileArgs | Out-Null
if (-not (Test-Path $demoExe)) { throw '演示版编译失败' }

function Find-MainWindow {
    $p = Get-Process -Name 'doushen_demo' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if ($p) { return [IntPtr]$p.MainWindowHandle }
    return [IntPtr]::Zero
}

if (-not $NoLaunch) {
    Start-Process -FilePath $demoExe -ArgumentList '--demo' | Out-Null
    $deadline = (Get-Date).AddSeconds(60)
    $hwnd = [IntPtr]::Zero
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        $hwnd = Find-MainWindow
        if ($hwnd -ne [IntPtr]::Zero) { break }
    }
    if ($hwnd -eq [IntPtr]::Zero) { throw '没找到主窗口' }
    Start-Sleep -Seconds 2
    [W]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Milliseconds 900
}

$hwnd = Find-MainWindow
if ($hwnd -eq [IntPtr]::Zero) { throw '没找到主窗口' }

$rect = New-Object W+RECT
[W]::GetClientRect($hwnd, [ref]$rect) | Out-Null
$origin = New-Object W+POINT
[W]::ClientToScreen($hwnd, [ref]$origin) | Out-Null
$w = $rect.Right - $rect.Left
$h = $rect.Bottom - $rect.Top
if ($w -le 0 -or $h -le 0) { throw '窗体尺寸异常' }

$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($origin.X, $origin.Y, 0, 0, (New-Object System.Drawing.Size $w, $h))
$g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

Write-Host ("截图已保存: " + $Out + "  (" + $w + " x " + $h + ")") -ForegroundColor Green

try { Get-Process 'doushen_demo' -ErrorAction SilentlyContinue | Stop-Process -Force } catch { }