param(
    [Parameter(Position=0)][string]$GameDir = "",
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
function Say($msg, $color='Gray') { Write-Host $msg -ForegroundColor $color }

if (-not $GameDir) { $GameDir = $PSScriptRoot }
if (-not (Test-Path -LiteralPath $GameDir)) { Say "[FAIL] Path not found: $GameDir" Red; exit 1 }
if (Test-Path -LiteralPath $GameDir -PathType Leaf) { $GameDir = Split-Path -Parent (Resolve-Path -LiteralPath $GameDir).Path }
else { $GameDir = (Resolve-Path -LiteralPath $GameDir).Path }

$files = Join-Path $PSScriptRoot 'files'
$preset = Join-Path $GameDir 'ReShadePreset.ini'
$shaderDir = Join-Path $GameDir 'reshade-shaders\Shaders'
$shaderDst = Join-Path $shaderDir 'DLSS5_Feed.fx'
$pluginDst = Join-Path $GameDir 'BepInEx\plugins\DLSS5EngineBridge.dll'
$addonDst  = Join-Path $GameDir 'engine-bridge.addon64'

if ($Uninstall) {
    Remove-Item -LiteralPath $pluginDst -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $addonDst -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $preset) {
        $txt = [IO.File]::ReadAllText($preset)
        $txt = [regex]::Replace($txt, 'DLSS5_MV_PROVIDER\s*=\s*\d+', 'DLSS5_MV_PROVIDER=5')
        [IO.File]::WriteAllText($preset, $txt, (New-Object System.Text.UTF8Encoding($false)))
    }
    Say '[OK] Engine bridge disabled; DLSS5_MV_PROVIDER=5 (built-in optical flow). Restart the game.' Green
    exit 0
}

if (-not (Test-Path -LiteralPath (Join-Path $GameDir 'GameAssembly.dll'))) {
    Say '[WARN] GameAssembly.dll not found. This bridge is built for PvZ Fusion 4.2 (Unity 2022.3 IL2CPP 64-bit).' Yellow
}

# 1) BepInEx 6 IL2CPP (be.794) without overwriting existing configs/plugins
$bepCore = Join-Path $GameDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'
$needBep = -not (Test-Path -LiteralPath $bepCore)
if ($needBep) {
    $tmp = Join-Path $env:TEMP ('qw-bepinex-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $tmp | Out-Null
    Expand-Archive -LiteralPath (Join-Path $files 'BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794.zip') -DestinationPath $tmp -Force
    foreach ($item in @('winhttp.dll','doorstop_config.ini','dotnet','BepInEx')) {
        $src = Join-Path $tmp $item
        if (-not (Test-Path -LiteralPath $src)) { continue }
        $dst = Join-Path $GameDir $item
        if ($item -eq 'BepInEx') {
            # copy subfolders but keep existing config/plugins
            New-Item -ItemType Directory -Path (Join-Path $dst 'core') -Force | Out-Null
            Copy-Item -Path (Join-Path $src 'core\*') -Destination (Join-Path $dst 'core') -Recurse -Force
            Copy-Item -Path (Join-Path $src 'patchers') -Destination $dst -Recurse -Force
        } elseif (Test-Path -LiteralPath $dst) {
            Copy-Item -Path (Join-Path $src '*') -Destination $dst -Recurse -Force
        } else {
            Copy-Item -LiteralPath $src -Destination $dst -Recurse -Force
        }
    }
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Say '[OK] BepInEx 6 IL2CPP installed (be.794).' Green
} else {
    Say '[OK] BepInEx 6 IL2CPP already present; kept existing files.' Gray
}

# 2) Unity base libraries zip for offline interop generation
$unityLibDir = Join-Path $GameDir 'BepInEx\unity-libs'
New-Item -ItemType Directory -Path $unityLibDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $files 'unity-libs-2022.3.62.zip') -Destination (Join-Path $unityLibDir '2022.3.62.zip') -Force
Say '[OK] Unity 2022.3.62 base libraries placed (offline).' Green

# 3) Plugin + ReShade addon + patched shader
New-Item -ItemType Directory -Path (Split-Path -Parent $pluginDst) -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $files 'DLSS5EngineBridge.dll') -Destination $pluginDst -Force
Copy-Item -LiteralPath (Join-Path $files 'engine-bridge.addon64') -Destination $addonDst -Force
New-Item -ItemType Directory -Path $shaderDir -Force | Out-Null
if (Test-Path -LiteralPath $shaderDst) {
    $old = Get-Content -LiteralPath $shaderDst -Raw -ErrorAction SilentlyContinue
    if ($old -and ($old -notmatch 'DLSS5_MV_ENGINE')) {
        Copy-Item -LiteralPath $shaderDst -Destination ($shaderDst + '.before-enginebridge') -Force
    }
}
Copy-Item -LiteralPath (Join-Path $files 'DLSS5_Feed.fx') -Destination $shaderDst -Force
Say '[OK] BepInEx plugin, engine-bridge.addon64 and patched DLSS5_Feed.fx installed.' Green

# 4) Preset: provider=6, keep Feed + Restore order
if (Test-Path -LiteralPath $preset) {
    $lines = [IO.File]::ReadAllLines($preset)
    $section = ''
    $foundPre = $false
    $feed = 'DLSS5_Feed@DLSS5_Feed.fx'
    $restore = 'DLSS5_Feed_Restore@DLSS5_Feed.fx'
    for ($i = 0; $i -lt $lines.Length; $i++) {
        $line = $lines[$i]
        if ($line -match '^\[(.+)\]$') { $section = $Matches[1]; continue }
        if ($section -eq '' -and $line -match '^(Techniques|TechniqueSorting)=(.*)$') {
            $key = $Matches[1]; $raw = $Matches[2]
            $items = @($raw -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -ine $restore })
            $out = New-Object System.Collections.ArrayList
            $inserted = $false
            foreach ($it in $items) {
                $null = $out.Add($it)
                if ($it -ieq $feed) { $null = $out.Add($restore); $inserted = $true }
            }
            if (-not $inserted) { $null = $out.Add($feed); $null = $out.Add($restore) }
            $lines[$i] = "$key=" + ($out -join ',')
        }
        if ($section -ieq 'DLSS5_Feed.fx' -and $line -match '^PreprocessorDefinitions=(.*)$') {
            $raw = $Matches[1]
            $parts = @($raw -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -notmatch '^DLSS5_MV_PROVIDER\s*=' -and $_ -notmatch '^RESHADE_DEPTH_INPUT_IS_REVERSED\s*=' })
            $parts += 'DLSS5_MV_PROVIDER=6'
            $parts += 'RESHADE_DEPTH_INPUT_IS_REVERSED=1'
            $lines[$i] = 'PreprocessorDefinitions=' + ($parts -join ',')
            $foundPre = $true
        }
    }
    [IO.File]::WriteAllLines($preset, $lines, (New-Object System.Text.UTF8Encoding($false)))
    if ($foundPre) { Say '[OK] ReShadePreset.ini: DLSS5_MV_PROVIDER=6 (engine bridge).' Green }
    else { Say '[WARN] ReShadePreset.ini has no [DLSS5_Feed.fx] PreprocessorDefinitions; open ReShade and set DLSS5_MV_PROVIDER=6 manually.' Yellow }
} else {
    Say '[WARN] ReShadePreset.ini not found. Run the DLSS5 one-click installer first, then run this script again.' Yellow
}

Say '' 
Say 'Done. Start the game once: BepInEx will generate interop assemblies (10-30s).' Green
Say 'Check logs: BepInEx\LogOutput.log (Engine guide mapping ready) and engine-bridge.log (guide texture created).' Gray
Say 'Toggle back to optical flow with the off .bat or set DLSS5_MV_PROVIDER=5.' Gray
Say 'AI frame generation 2x (optional, RTX 40/50 + driver 581.08+): "开启插帧-NVIDIA-SmoothMotion.bat".' Cyan
Say 'AI MULTI-frame 3x/4x (recommended, real DLSSFG via Magpie Experimental): run "多帧生成-Magpie\安装多帧生成-DLSS5-MFG.bat".' Cyan
Say 'Experimental DLSSFG 6x (Magpie 4x->6x local patched build, offline): run "多帧生成-Magpie-6x\安装DLSSFG-6x补丁.bat".' Cyan
Say 'Do NOT enable Smooth Motion and DLSSFG together; disable Smooth Motion first, then import the preset in Magpie.' Gray
Say 'Frame-gen status / debug bars: "检查插帧状态.bat", "插帧调试条-显示.bat", "插帧调试条-关闭.bat".' Gray
