$ErrorActionPreference = 'Stop'
$AppRoot = Join-Path $env:LOCALAPPDATA 'DLSS5PvZKit'
$InstallDir = Join-Path $AppRoot 'MagpieExperimental6x'
function Say { param([string]$Text,[string]$Color='Gray') Write-Host $Text -ForegroundColor $Color }

try {
    Say 'DLSSFG 6x 实验模块卸载' Cyan
    Say '----------------------------------------' DarkGray
    $proc = Get-Process -Name Magpie -ErrorAction SilentlyContinue
    if ($proc) { throw '检测到 Magpie 正在运行，请先在托盘右键退出 Magpie，再运行卸载。' }
    if (Test-Path -LiteralPath $InstallDir) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
        Say ('[OK] 已删除：' + $InstallDir) Green
    } else {
        Say ('[INFO] 未发现安装目录：' + $InstallDir) Yellow
    }
    Say '只删除了 6x 专用目录，没有动游戏目录、驱动、v2.6 官方 MagpieExperimental 目录或用户设置。' DarkGray
} catch {
    Say ''
    Say ('[FAIL] 卸载失败：' + $_.Exception.Message) Red
    exit 1
}
