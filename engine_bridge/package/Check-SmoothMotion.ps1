param(
    [string]$ExeName = 'PlantsVsZombiesRH.exe'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SmoothMotion-Common.ps1')

Assert-Admin
Say '=== DLSS5 PvZ Kit - Smooth Motion 插帧状态 ===' Cyan
Say ''

$gpus = @(Get-NvidiaGpus)
if ($gpus.Count -eq 0) {
    Say '显卡：未检测到 NVIDIA 显卡（Smooth Motion 仅支持 RTX 40 / 50 系）。' Yellow
} else {
    foreach ($g in $gpus) {
        $flag = '不支持 / 驱动过旧'
        if ($g.Supported) { $flag = '支持 Smooth Motion' }
        $line = '显卡：' + $g.Name + '  驱动：' + $g.DriverText + '  [' + $flag + ']'
        $color = 'Yellow'
        if ($g.Supported) { $color = 'Green' }
        Say $line $color
        if ($g.Series -and $g.MinDriver -and -not $g.Supported) {
            Say ('      需要驱动 >= ' + $g.MinDriver.Major + '.' + $g.MinDriver.Minor.ToString('00')) Yellow
        }
    }
}
Say ''

$st = Get-SmoothMotionState -ExeName $ExeName
if (-not $st.Found) {
    Say ('配置文件：没找到包含 ' + $ExeName + ' 的自定义 NVIDIA 配置。') Yellow
    Say '插帧状态：未开启（或由 NVIDIA App 以默认值管理）' Yellow
    Say '开启方法：关闭游戏，双击“开启插帧-NVIDIA-SmoothMotion.bat”。' Gray
    exit 0
}

Say ('配置文件：' + $st.ProfileName) Gray
if ($st.Enable -eq 1) {
    Say 'Smooth Motion 插帧：已开启 (Enable=1)' Green
} else {
    Say 'Smooth Motion 插帧：未开启 (Enable=0)' Yellow
}
Say ('允许 API：' + (Format-SmoothMotionApis $st.Apis)) Gray
if ($st.Bars -eq 1) {
    Say '调试彩条：开（生成的 AI 帧上会显示彩色条）' Green
} else {
    Say '调试彩条：关' Gray
}
Say ''
Say '提示：开关后都要重启游戏才生效。验证是否生效：打开调试彩条进游戏看彩条，' Gray
Say '或对比开关前后的画面流畅度（Smooth Motion 是 2x AI 插帧，只支持 1 帧 -> 2 帧）。' Gray