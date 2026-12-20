param(
    [string]$ExeName = 'PlantsVsZombiesRH.exe',
    [switch]$DebugBars
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SmoothMotion-Common.ps1')

Assert-Admin
Say '=== DLSS5 PvZ Kit - NVIDIA Smooth Motion AI 插帧（2x）===' Cyan
Say '驱动级 AI 插帧：不改游戏文件，和引擎桥接 / Feeder 叠加使用。' Gray
Say ''

$gpus = @(Get-NvidiaGpus)
if ($gpus.Count -eq 0) {
    Say '[WARN] 没检测到 NVIDIA 显卡。Smooth Motion 只支持 NVIDIA RTX 40 / 50 系。' Yellow
    Say '       如果你是核显模式，请切到独显直连后重试；其它显卡可用 Lossless Scaling LSFG 3。' Yellow
    exit 2
}

$okGpu = $false
foreach ($g in $gpus) {
    $color = 'Yellow'
    $flag = '不支持 / 驱动过旧'
    if ($g.Supported) { $color = 'Green'; $flag = '支持'; $okGpu = $true }
    Say ('显卡：' + $g.Name + '  驱动：' + $g.DriverText + '  [' + $flag + ']') $color
    if ($g.Series -and $g.MinDriver -and -not $g.Supported) {
        Say ('      需要驱动 >= ' + $g.MinDriver.Major + '.' + $g.MinDriver.Minor.ToString('00') + '（RTX 40 系需 581.08+，RTX 50 系需 571.86+）。') Yellow
        Say '      请先用 NVIDIA App 更新到最新 Game Ready 驱动，再重新运行本脚本。' Yellow
    }
}
if (-not $okGpu) {
    Say '[FAIL] 当前显卡 / 驱动不满足 Smooth Motion 条件，没有修改任何配置。' Red
    exit 3
}

Say '[..] 正在写入 NVIDIA 配置（请先关闭游戏）...' Gray
$values = @{}
$values[$script:SmSettingEnable] = [uint32]1
$values[$script:SmSettingApis]   = [uint32]2
if ($DebugBars) { $values[$script:SmSettingBars] = [uint32]1 }

$r = Set-SmoothMotion -ExeName $ExeName -Values $values
if ($r.Success) {
    Say ('[OK] 已开启 Smooth Motion：' + $r.ProfileName + '（Enable=1，API=DX11）') Green
    if ($DebugBars) { Say '[OK] 调试彩条已开启：AI 生成的帧上会显示彩色条。' Green }
    Say '现在启动游戏。屏幕刷新率调到最高；120Hz 屏幕可在游戏里锁 60 帧，稳定 60 -> 120 AI 插帧。' Gray
    Say '验证：双击“插帧调试条-显示.bat”，进游戏看到彩条即生效；看完运行“插帧调试条-关闭.bat”。' Gray
    exit 0
}

Say '[FAIL] 自动写入后校验没通过（可能 PlantsVsZombiesRH.exe 已被另一个名字的 NVIDIA 配置占用，或驱动还没生效）。' Red
Say '手动兜底（30 秒）：' Yellow
Say '  1) 打开 NVIDIA App -> 图形 -> 程序设置 -> 添加 PlantsVsZombiesRH.exe；' Yellow
Say '  2) 在“驱动程序设置”里找到“平滑运动 / Smooth Motion”，切换为开；' Yellow
Say '  3) 关闭并重新启动游戏。' Yellow
Say '也可打开本包 files\npi\nvidiaProfileInspector.exe（管理员），给该游戏配置把 Smooth Motion - Enable 设为 On，再点 Apply changes。' Yellow
exit 4