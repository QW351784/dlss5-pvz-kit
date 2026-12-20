param(
    [string]$ExeName = 'PlantsVsZombiesRH.exe',
    [switch]$Off
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SmoothMotion-Common.ps1')

Assert-Admin
Say '=== DLSS5 PvZ Kit - Smooth Motion 调试彩条 ===' Cyan

$before = Get-SmoothMotionState -ExeName $ExeName
if (-not $before.Found) {
    Say '[FAIL] 没找到该游戏的 NVIDIA 配置，请先运行“开启插帧-NVIDIA-SmoothMotion.bat”。' Red
    exit 2
}

$values = @{}
$values[$script:SmSettingBars] = [uint32]1
if ($Off) { $values[$script:SmSettingBars] = [uint32]0 }

$r = Set-SmoothMotion -ExeName $ExeName -Values $values
if ($r.Success) {
    if ($Off) {
        Say ('[OK] 已关闭调试彩条：' + $r.ProfileName) Green
    } else {
        Say ('[OK] 已开启调试彩条：' + $r.ProfileName) Green
        Say '重新启动游戏后，AI 生成的帧上会出现彩色条（只在插帧生效时出现）。' Gray
        Say '看完后用“插帧调试条-关闭.bat”关掉即可，不影响插帧本身。' Gray
    }
    exit 0
}

Say '[FAIL] 写入调试彩条失败，请确认游戏已关闭、驱动版本够新；也可以直接用 NVIDIA Profile Inspector 手动设置。' Red
exit 4