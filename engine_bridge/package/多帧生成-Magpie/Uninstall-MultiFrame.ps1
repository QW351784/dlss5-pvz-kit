$ErrorActionPreference = 'Stop'
$AppRoot = Join-Path $env:LOCALAPPDATA 'DLSS5PvZKit'
$MagpieRoot = Join-Path $AppRoot 'MagpieExperimental'
$DownloadDir = Join-Path $AppRoot 'downloads'

Write-Host '卸载 DLSS5 PvZ 多帧生成模块（只删除下载的 Magpie Experimental，不动游戏和预设源文件）' Cyan
if (-not (Test-Path -LiteralPath $MagpieRoot) -and -not (Test-Path -LiteralPath $DownloadDir)) {
    Write-Host '[OK] 没找到已安装的 Magpie Experimental，无需卸载。' Green
    exit 0
}

$ans = Read-Host '确认删除？先退出 Magpie 和游戏 (Y/N)'
if ($ans -notmatch '^[Yy]') {
    Write-Host '已取消。' Yellow
    exit 0
}

Get-Process -Name 'Magpie' -ErrorAction SilentlyContinue | ForEach-Object {
    try { Stop-Process -Id $_.Id -Force -ErrorAction Stop } catch { }
}
Start-Sleep -Milliseconds 500

if (Test-Path -LiteralPath $MagpieRoot) {
    Remove-Item -LiteralPath $MagpieRoot -Recurse -Force
    Write-Host ('[OK] 已删除：' + $MagpieRoot) Green
}
if (Test-Path -LiteralPath $DownloadDir) {
    Remove-Item -LiteralPath $DownloadDir -Recurse -Force -ErrorAction SilentlyContinue
}
# 如果 AppRoot 已空就一起删掉，否则保留里面其它工具（比如 npi）
if (Test-Path -LiteralPath $AppRoot) {
    $left = @(Get-ChildItem -LiteralPath $AppRoot -Force -ErrorAction SilentlyContinue)
    if ($left.Count -eq 0) { Remove-Item -LiteralPath $AppRoot -Force -ErrorAction SilentlyContinue }
}
Write-Host '[OK] 卸载完成。Smooth Motion 配置和游戏目录未改动。' Green