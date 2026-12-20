$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$MagpieUrl = 'https://github.com/SAOG0721/Magpie/releases/download/v0.7.1-experimental/Magpie-Experimental-x64.zip'
$MagpieSha256 = 'a043ab5af2629f0f87e7dcf69492789b2af63a4f4881b70f1ea5ad634e6a306c'
$AppRoot = Join-Path $env:LOCALAPPDATA 'DLSS5PvZKit'
$MagpieRoot = Join-Path $AppRoot 'MagpieExperimental'
$DownloadDir = Join-Path $AppRoot 'downloads'
$ZipPath = Join-Path $DownloadDir 'Magpie-Experimental-x64-v0.7.1.zip'
$PresetSrc = Join-Path $PSScriptRoot 'PvZ_DLSS5_MFG_预设合集.json'
$ReadmeSrc = Join-Path $PSScriptRoot 'README_多帧生成_zh.txt'

function Say {
    param([string]$Text, [string]$Color = 'Gray')
    Write-Host $Text -ForegroundColor $Color
}

function Get-Sha256 {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Test-LocalZip {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    try {
        $h = Get-Sha256 $Path
        if ($h -eq $MagpieSha256) { return $true }
        Say ('[WARN] 本地压缩包校验不一致，已跳过: ' + $Path) Yellow
        Say ('       期望 SHA256: ' + $MagpieSha256) DarkGray
        Say ('       实际 SHA256: ' + $h) DarkGray
    } catch {
        Say ('[WARN] 无法读取本地压缩包: ' + $Path) Yellow
    }
    return $false
}

try {
    Say 'DLSS5 PvZ 多帧生成模块（Magpie Experimental v0.7.1 + DLSSFG 2x-4x）' Cyan
    Say '------------------------------------------------------------------' DarkGray

    if (-not (Test-Path -LiteralPath $PresetSrc)) {
        throw ('找不到预设文件：' + $PresetSrc + '。请完整解压整个发布包后再运行。')
    }

    # 1) 显卡提示（不阻止安装，方便集显/AMD 用户也能装好看报错或试 XeSSFG 预设）
    try {
        $gpus = @(Get-CimInstance Win32_VideoController -ErrorAction Stop | Select-Object -ExpandProperty Name)
        $nv = @($gpus | Where-Object { $_ -match 'NVIDIA' })
        if ($nv.Count -eq 0) {
            Say ('[WARN] 未检测到 NVIDIA 显卡（当前: ' + ($gpus -join ', ') + '）。DLSSFG 需要 RTX 40/50；可试 XeSSFG 预设。') Yellow
        } elseif (($nv -join ' ') -notmatch 'RTX\s*(40|50)') {
            Say ('[WARN] 检测到 NVIDIA，但不是 RTX 40/50：' + ($nv -join ', ') + '。DLSSFG 可能无法初始化，可试 XeSSFG。') Yellow
        } else {
            Say ('[OK] 显卡: ' + ($nv -join ', ')) Green
        }
    } catch {
        Say '[WARN] 未能读取显卡列表，继续安装（脚本不会改驱动）。' Yellow
    }

    $magpieExe = Join-Path $MagpieRoot 'Magpie.exe'
    if (Test-Path -LiteralPath $magpieExe) {
        Say ('[OK] Magpie Experimental 已存在：' + $MagpieRoot) Green
    } else {
        # 2) 检查磁盘空间（下载 582MB + 解压约 850MB）
        try {
            $qualifier = Split-Path -Qualifier $AppRoot
            $driveName = $qualifier.TrimEnd(':')
            $freeGB = [math]::Round((Get-PSDrive -Name $driveName -ErrorAction Stop).Free / 1GB, 2)
            Say ('[INFO] 安装盘剩余空间: ' + $freeGB + ' GB') Gray
            if ($freeGB -lt 2.2) {
                throw ('磁盘剩余空间不足（需要至少 2.2 GB，当前 ' + $freeGB + ' GB）：' + $AppRoot)
            }
        } catch {
            if ($_.Exception.Message -like '*磁盘剩余空间不足*') { throw }
            Say '[WARN] 未能检查磁盘空间，继续安装。' Yellow
        }

        New-Item -ItemType Directory -Path $DownloadDir -Force | Out-Null

        # 3) 找可用压缩包：程序目录/包根目录里的离线包优先，其次已下载缓存
        $zipToUse = $null
        $candidates = @(
            (Join-Path $PSScriptRoot 'Magpie-Experimental-x64.zip'),
            (Join-Path (Split-Path $PSScriptRoot -Parent) 'Magpie-Experimental-x64.zip'),
            $ZipPath
        )
        foreach ($c in $candidates) {
            if (Test-LocalZip $c) { $zipToUse = $c; break }
        }

        if (-not $zipToUse) {
            Say '[INFO] 从 Magpie 官方 GitHub Release 下载 v0.7.1-experimental（约 582 MB，请稍等）...' Cyan
            Say ('       ' + $MagpieUrl) DarkGray
            $downloaded = $false
            $curl = Get-Command curl.exe -ErrorAction SilentlyContinue
            if ($curl) {
                # curl 进度条写到 stderr，PS5.1 在 ErrorActionPreference=Stop 时可能把它当终止错误
                $prevEap = $ErrorActionPreference
                $ErrorActionPreference = 'Continue'
                & curl.exe -L --fail --retry 3 --retry-delay 2 --connect-timeout 20 --progress-bar -o $ZipPath $MagpieUrl
                $curlExit = $LASTEXITCODE
                $ErrorActionPreference = $prevEap
                if ($curlExit -eq 0) { $downloaded = $true }
            }
            if (-not $downloaded) {
                try {
                    Invoke-WebRequest -Uri $MagpieUrl -OutFile $ZipPath -UseBasicParsing -ErrorAction Stop
                    $downloaded = $true
                } catch {
                    Say ('[WARN] 自动下载失败：' + $_.Exception.Message) Yellow
                }
            }
            if (-not $downloaded) {
                if (Test-Path -LiteralPath $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force -ErrorAction SilentlyContinue }
                Say '' 
                Say '[FAIL] 没能从 GitHub 下载 Magpie Experimental。' Red
                Say '手动下载这个文件（可复制到浏览器/下载工具）：' Yellow
                Say ('  ' + $MagpieUrl) White
                Say '下载后把 Magpie-Experimental-x64.zip 放到本 bat 所在文件夹（或包根目录），再双击本 bat 重跑。' Yellow
                Say '脚本会自动校验 SHA256，不会运行来路不明的文件。' Gray
                exit 1
            }

            $h = Get-Sha256 $ZipPath
            if ($h -ne $MagpieSha256) {
                Remove-Item -LiteralPath $ZipPath -Force -ErrorAction SilentlyContinue
                throw ('下载的 Magpie 压缩包 SHA256 不匹配。期望 ' + $MagpieSha256 + '，实际 ' + $h + '。请重试或手动下载。')
            }
            Say '[OK] Magpie Experimental 下载完成，SHA256 校验通过。' Green
            $zipToUse = $ZipPath
        } else {
            Say ('[OK] 使用本地压缩包并通过 SHA256 校验：' + $zipToUse) Green
        }

        # 4) 解压到临时目录，再把带 Magpie.exe 的那层目录移动到最终位置
        $tmpRoot = $MagpieRoot + '.extracting'
        if (Test-Path -LiteralPath $tmpRoot) { Remove-Item -LiteralPath $tmpRoot -Recurse -Force }
        Say '[INFO] 正在解压 Magpie Experimental（约 850 MB，需要一点时间）...' Cyan
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipToUse, $tmpRoot)
        $foundExe = Get-ChildItem -LiteralPath $tmpRoot -Filter 'Magpie.exe' -Recurse -File | Select-Object -First 1
        if (-not $foundExe) { throw '解压完成但没找到 Magpie.exe，压缩包结构可能变了。' }
        $srcDir = $foundExe.Directory.FullName
        if (Test-Path -LiteralPath $MagpieRoot) { Remove-Item -LiteralPath $MagpieRoot -Recurse -Force }
        Move-Item -LiteralPath $srcDir -Destination $MagpieRoot
        Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue
        if (-not (Test-Path -LiteralPath (Join-Path $MagpieRoot 'Magpie.exe'))) {
            throw ('解压后未在目标位置找到 Magpie.exe：' + $MagpieRoot)
        }
        Say ('[OK] Magpie Experimental 已安装到：' + $MagpieRoot) Green

        # 只清理自己下载的缓存，保留用户手动放入的离线包
        if ($zipToUse -eq $ZipPath -and (Test-Path -LiteralPath $ZipPath)) {
            Remove-Item -LiteralPath $ZipPath -Force -ErrorAction SilentlyContinue
        }
    }

    # 5) 复制预设与说明到工具目录
    $presetDir = Join-Path $MagpieRoot 'presets'
    New-Item -ItemType Directory -Path $presetDir -Force | Out-Null
    $presetDst = Join-Path $presetDir 'PvZ_DLSS5_MFG_预设合集.json'
    Copy-Item -LiteralPath $PresetSrc -Destination $presetDst -Force
    if (Test-Path -LiteralPath $ReadmeSrc) {
        Copy-Item -LiteralPath $ReadmeSrc -Destination (Join-Path $MagpieRoot 'README_多帧生成_zh.txt') -Force
    }
    Say ('[OK] 多帧预设已复制到：' + $presetDst) Green

    Say ''
    Say '================ 多帧生成安装完成，按下面 5 步用 ================' Green
    Say '1) 若以前开过 Smooth Motion：先关游戏，运行包里的“关闭插帧-NVIDIA-SmoothMotion.bat”。' White
    Say '   不要同时开 Smooth Motion / Lossless Scaling 等其它插帧，避免叠加。' Gray
    Say '2) 在 Magpie 左侧进“效果组”页 -> 顶部点“导入” -> 选这个文件：' White
    Say ('   ' + $presetDst) Cyan
    Say '3) 回到“主页”：捕获窗口选 PlantsVsZombiesRH.exe（游戏用无边框窗口或窗口化，别用独占全屏）。' White
    Say '4) 效果组按屏幕刷新率选，例如：144Hz 选 “PvZ DLSSFG 3x - 144Hz (基础48)” 或 4x 版；' White
    Say '   165Hz 选 3x 基础55 / 4x 基础41；240Hz 选 4x 基础60；120Hz 选 3x 基础40。' Gray
    Say '   4060 8GB 建议先试 3x；觉得还有显存余量再试 4x。' Gray
    Say '5) “帧率与刷新”里同步模式选“VSync（锁定刷新率）”；然后点开始缩放/按缩放快捷键。' White
    Say '   正常时输出帧率约等于：基础帧率 × 倍数（例如 60 x 4 = 240），画面明显比 2x 顺。' Gray
    Say ''
    Say '停止：再按一次缩放快捷键，或托盘右键退出 Magpie；游戏和引擎桥接文件都没有被改动。' Gray
    Say '卸载：运行同一目录的“卸载多帧生成-Magpie.bat”。' DarkGray

    # 打开预设所在目录，方便导入
    try { Start-Process explorer.exe -ArgumentList ('"' + $presetDir + '"') } catch { }

    $ans = Read-Host '现在启动 Magpie？(Y/n，直接回车=是)'
    if ($ans -eq '' -or $ans -match '^[Yy]') {
        Start-Process -FilePath (Join-Path $MagpieRoot 'Magpie.exe') -WorkingDirectory $MagpieRoot
        Say '[OK] 已启动 Magpie。' Green
    } else {
        Say '稍后双击“启动Magpie多帧生成.bat”即可启动。' Gray
    }
} catch {
    Say ''
    Say ('[FAIL] 安装失败：' + $_.Exception.Message) Red
    Say '把上面的报错截图发给豆包。游戏目录未被修改。' Yellow
    exit 1
}