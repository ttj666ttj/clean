# 构建脚本：用 Windows 自带的 .NET Framework 编译器直接出 exe，无需安装 Visual Studio 或 .NET SDK。
# 用法：  powershell -ExecutionPolicy Bypass -File .\build.ps1

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'src'
$dist = Join-Path $root 'dist'
$temp = Join-Path $root 'obj'

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) { throw '找不到 csc.exe，请确认已安装 .NET Framework 4.x' }

New-Item -ItemType Directory -Force -Path $dist, $temp | Out-Null

$sources = Get-ChildItem -Path $src -Filter *.cs | ForEach-Object { $_.FullName }

$compileArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    '/warn:4',
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    ('/win32icon:' + (Join-Path $root 'assets\app.ico')),
    ('/win32manifest:' + (Join-Path $src 'app.manifest')),
    ('/resource:' + (Join-Path $root 'assets\icon.png') + ',DouShen.icon.png'),
    ('/out:' + (Join-Path $dist '豆神暴力清.exe'))
) + $sources

Write-Host '正在编译...' -ForegroundColor Cyan
& $csc @compileArgs
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

# 附带一份说明和许可证到 dist
Copy-Item (Join-Path $root 'README.md') $dist -Force
Copy-Item (Join-Path $root 'LICENSE')   $dist -Force

$exe = Get-Item (Join-Path $dist '豆神暴力清.exe')
Write-Host ('编译完成: ' + $exe.FullName + '  (' + [math]::Round($exe.Length/1KB) + ' KB)') -ForegroundColor Green