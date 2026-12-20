$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$AppRoot = Join-Path $env:LOCALAPPDATA 'DLSS5PvZKit'
$InstallDir = Join-Path $AppRoot 'MagpieExperimental6x'
$AppSrc = Join-Path $PSScriptRoot 'app'
$PresetSrc = Join-Path $PSScriptRoot 'PvZ_DLSSFG_6x_预设合集.json'
$ReadmeSrc = Join-Path $PSScriptRoot 'README_DLSSFG_6x_zh.txt'
$Expected = @{
    'Magpie.exe' = '37b1e00ef8d2aae3394d58fb0ab73b5192b92f0026b6a931c5ad079e4ffb32b8'
    'resources.pri' = 'c56c22349e5b5b61211558ea044d7d5183b19075e9452e776bd7a1e3171661c4'
    'effects\DLSSFG\DLSS_FrameGeneration.hlsl' = 'aa7be515a1ad17b0e4ecf3925cb03fec182676d72772157ffa0ddb76ad56d899'
    'runtimes\dlssg_sm86\native.ini' = '8b8a64ad4cb1816fa0921255a9b5649ba43a4cbff86346cb3de892d2744fcb44'
    'runtimes\dlssg_sm86\forward.ini' = '41dc5991244edc9aa4d1a568b9c4144b61ef21e0ddf0b99653f4b7a5f39f1547'
}

function Say { param([string]$Text,[string]$Color='Gray') Write-Host $Text -ForegroundColor $Color }
function Get-Sha256 { param([string]$Path) return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }

try {
    Say 'DLSSFG 6x 实验模块（Magpie Experimental 0.7.1 本地放宽上限构建）' Cyan
    Say '========================================================================' DarkGray

    if (-not (Test-Path -LiteralPath (Join-Path $AppSrc 'Magpie.exe'))) {
        throw ('找不到内置的 app\Magpie.exe。请把整个压缩包完整解压到普通文件夹后再运行：' + $AppSrc)
    }

    $proc = Get-Process -Name Magpie -ErrorAction SilentlyContinue
    if ($proc) {
        throw '检测到 Magpie 正在运行。请先在托盘右键退出 Magpie（以及别开着的 6x 窗口），再运行安装。'
    }

    # 校验内置 6x 构建文件，防止压缩包损坏或被替换
    foreach ($rel in $Expected.Keys) {
        $full = Join-Path $AppSrc $rel
        if (-not (Test-Path -LiteralPath $full)) { throw ('内置 6x 文件缺失：' + $rel) }
        $actual = Get-Sha256 $full
        if ($actual -ne $Expected[$rel]) {
            throw ('内置 6x 文件校验失败：' + $rel + '。请重新解压发布包。')
        }
    }
    $ini = Get-Content -LiteralPath (Join-Path $AppSrc 'runtimes\dlssg_sm86\native.ini') -Raw
    if ($ini -notmatch 'MaxGeneratedFrames=5') { throw 'native.ini 不是 6x 版本（应含 MaxGeneratedFrames=5）。' }
    $ini2 = Get-Content -LiteralPath (Join-Path $AppSrc 'runtimes\dlssg_sm86\forward.ini') -Raw
    if ($ini2 -notmatch 'MaxGeneratedFrames=5') { throw 'forward.ini 不是 6x 版本（应含 MaxGeneratedFrames=5）。' }
    $hlsl = Get-Content -LiteralPath (Join-Path $AppSrc 'effects\DLSSFG\DLSS_FrameGeneration.hlsl') -Raw
    if ($hlsl -notmatch '(?m)^//!MAX 6\s*$') { throw 'DLSSFG 效果描述不是 6x 版本（应含 //!MAX 6）。' }
    Say '[OK] 内置 6x 构建文件校验通过（Magpie.exe / resources.pri / 效果描述 / 两份 INI）。' Green

    # 显卡提示（不阻止安装，不改驱动）
    try {
        $gpus = @(Get-CimInstance Win32_VideoController -ErrorAction Stop | Select-Object -ExpandProperty Name)
        $nv = @($gpus | Where-Object { $_ -match 'NVIDIA' })
        if ($nv.Count -eq 0) {
            Say ('[WARN] 未检测到 NVIDIA 显卡（当前: ' + ($gpus -join ', ') + '）。DLSSFG 6x 需要 NVIDIA RTX 显卡。') Yellow
        } else {
            Say ('[OK] 显卡: ' + ($nv -join ', ')) Green
            if (($nv -join ' ') -notmatch 'RTX\s*(40|50)') {
                Say '[WARN] 不是 RTX 40/50：6x 兼容后端可能只能识别为更低倍率，日志会写实际 active 倍率。' Yellow
            }
        }
    } catch { Say '[WARN] 未能读取显卡列表，继续安装（脚本不会改驱动）。' Yellow }

    if (Test-Path -LiteralPath $InstallDir) {
        Say ('[INFO] 覆盖更新已有 6x 目录：' + $InstallDir) Gray
    } else {
        New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    }

    # 复制内置 6x Magpie（约 60 MB，不走 582 MB 官方包，不联网）
    Say '[INFO] 正在复制 6x Magpie 文件...' Cyan
    Get-ChildItem -LiteralPath $AppSrc -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $InstallDir -Recurse -Force
    }
    if (-not (Test-Path -LiteralPath (Join-Path $InstallDir 'Magpie.exe'))) {
        throw ('复制后未找到 Magpie.exe：' + $InstallDir)
    }
    Say ('[OK] 已安装 6x Magpie 到：' + $InstallDir) Green

    $presetDir = Join-Path $InstallDir 'presets'
    New-Item -ItemType Directory -Path $presetDir -Force | Out-Null
    $presetDst = Join-Path $presetDir 'PvZ_DLSSFG_6x_预设合集.json'
    if (Test-Path -LiteralPath $PresetSrc) { Copy-Item -LiteralPath $PresetSrc -Destination $presetDst -Force }
    if (Test-Path -LiteralPath $ReadmeSrc) { Copy-Item -LiteralPath $ReadmeSrc -Destination (Join-Path $InstallDir 'README_DLSSFG_6x_zh.txt') -Force }

    $marker = @(
        'DLSSFG 6x local build (Magpie Experimental 0.7.1, GPLv3)'
        'Source: https://github.com/QW351784/magpie-dlssfg-6x'
        ('Installed: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
        'InstallDir: MagpieExperimental6x (separate from v2.6 official MagpieExperimental)'
    ) -join "`r`n"
    Set-Content -LiteralPath (Join-Path $InstallDir '6X_PATCH_INFO.txt') -Value $marker -Encoding UTF8

    Say ''
    Say '================ DLSSFG 6x 安装完成，按下面 5 步用 ================' Green
    Say '1) 关掉游戏；若开着 Smooth Motion / Lossless Scaling / 其它 Magpie，先全部退出。' White
    Say '   6x 模块是独立目录，不会覆盖你之前的 v2.6 官方 Magpie；别同时开两个 Magpie。' Gray
    Say '2) 双击“启动Magpie-6x.bat”，在左侧“效果组”页 -> 顶部“导入” -> 选：' White
    Say ('   ' + $presetDst) Cyan
    Say '   预设是 PvZ DLSSFG 6x - 120/144/165/180/240/300/360Hz（基础=刷新率/6）。' Gray
    Say '3) 回主页：捕获窗口选 PlantsVsZombiesRH.exe（游戏用无边框窗口/窗口化，不要独占全屏）。' White
    Say '4) 效果组按屏幕刷新率选 6x 预设；例如 240Hz 选 “PvZ DLSSFG 6x - 240Hz (基础40)”。' Gray
    Say '5) “帧率与刷新”里同步模式选 VSync（锁定刷新率）或 G-Sync 的 VRR，然后开始缩放。' White
    Say '   正常时 Magpie 浮窗输出应接近 基础帧率 × 6（例如 40 × 6 = 240）。' Gray
    Say ''
    Say '排障：Magpie 日志里搜 “DLSSFG capabilities” / “DLSSFG capacity”：' DarkGray
    Say '  看到 requested=6x effective=6x / active=6x 才算成功；若写 active=4x，说明后端只报了 3 张生成帧，' DarkGray
    Say '  请把日志发给豆包继续排。6x 是实验上限，4060 8GB 若掉帧/爆显存，先用 v2.6 的 3x/4x 预设。' DarkGray
    Say '卸载：运行本目录“卸载DLSSFG-6x补丁.bat”（只删 MagpieExperimental6x 目录）。' DarkGray

    try { Start-Process explorer.exe -ArgumentList ('"' + $presetDir + '"') } catch { }
    $ans = Read-Host '现在启动 Magpie-6x？(Y/n，直接回车=是)'
    if ($ans -eq '' -or $ans -match '^[Yy]') {
        Start-Process -FilePath (Join-Path $InstallDir 'Magpie.exe') -WorkingDirectory $InstallDir
        Say '[OK] 已启动 Magpie-6x。' Green
    } else {
        Say '稍后双击“启动Magpie-6x.bat”即可。' Gray
    }
} catch {
    Say ''
    Say ('[FAIL] 安装失败：' + $_.Exception.Message) Red
    Say '把报错截图发给豆包。游戏目录和驱动都没有被修改。' Yellow
    exit 1
}
