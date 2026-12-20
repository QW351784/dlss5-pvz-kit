param(
    [string]$ExeName = 'PlantsVsZombiesRH.exe'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SmoothMotion-Common.ps1')

Assert-Admin
Say '=== DLSS5 PvZ Kit - 关闭 NVIDIA Smooth Motion AI 插帧 ===' Cyan

$before = Get-SmoothMotionState -ExeName $ExeName
if (-not $before.Found) {
    Say '[OK] 没找到该游戏的 NVIDIA 自定义配置，说明本来就没开过 Smooth Motion。' Green
    exit 0
}

Say ('[..] 当前配置：' + $before.ProfileName + '，正在关闭 Smooth Motion...') Gray
$values = @{}
$values[$script:SmSettingEnable] = [uint32]0
$values[$script:SmSettingBars]   = [uint32]0
$r = Set-SmoothMotion -ExeName $ExeName -Values $values
if ($r.Success) {
    Say ('[OK] 已关闭 Smooth Motion：' + $r.ProfileName) Green
    Say '关闭并重新启动游戏后生效。' Gray
    exit 0
}

Say '[FAIL] 自动关闭后校验没通过。请用 NVIDIA App -> 图形 -> 程序设置 -> Smooth Motion 手动关闭，' Red
Say '或在 NVIDIA Profile Inspector 里把 Smooth Motion - Enable 改为 Off 后 Apply changes。' Yellow
exit 4