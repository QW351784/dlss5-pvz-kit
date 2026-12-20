$script:DefaultExeName = 'PlantsVsZombiesRH.exe'
$script:SmSettingEnable = [uint32]2966652096   # 0xB0D384C0 Smooth Motion - Enable
$script:SmSettingApis   = [uint32]2966161525   # 0xB0CC0875 Smooth Motion - Enabled APIs
$script:SmSettingBars   = [uint32]2954595074   # 0xB01B8B02 Smooth Motion - Debug Bars

function Say {
    param([string]$Message, [string]$Color = 'Gray')
    Write-Host $Message -ForegroundColor $Color
}

function Assert-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $p = New-Object Security.Principal.WindowsPrincipal($id)
    if (-not $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        Say '[FAIL] 需要管理员权限：请直接双击配套的 .bat（会自动弹 UAC），不要直接运行 .ps1。' Red
        exit 1
    }
}

function Get-NpiDir {
    $src = Join-Path $PSScriptRoot 'files\npi'
    if (-not (Test-Path -LiteralPath (Join-Path $src 'nvidiaProfileInspector.exe'))) {
        throw ('找不到内置 NVIDIA Profile Inspector：' + $src)
    }
    $dst = Join-Path $env:LOCALAPPDATA 'DLSS5PvZKit\npi'
    $dstExe = Join-Path $dst 'nvidiaProfileInspector.exe'
    if (-not (Test-Path -LiteralPath $dstExe)) {
        New-Item -ItemType Directory -Path $dst -Force | Out-Null
        Copy-Item -Path (Join-Path $src '*') -Destination $dst -Recurse -Force
    }
    return $dst
}

function Get-NpiProfileExport {
    param([string]$NpiDir)
    $exe = Join-Path $NpiDir 'nvidiaProfileInspector.exe'
    Get-ChildItem -LiteralPath $NpiDir -Filter 'CustomProfiles_*.nip' -ErrorAction SilentlyContinue |
        Remove-Item -Force -ErrorAction SilentlyContinue
    Start-Process -FilePath $exe -ArgumentList '-exportCustomized' -PassThru -Wait -WindowStyle Hidden | Out-Null
    $file = $null
    for ($i = 0; $i -lt 20; $i++) {
        $file = Get-ChildItem -LiteralPath $NpiDir -Filter 'CustomProfiles_*.nip' -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($file) { break }
        Start-Sleep -Milliseconds 300
    }
    if (-not $file) { return $null }
    try {
        [xml]$xml = Get-Content -LiteralPath $file.FullName -Raw -Encoding Unicode -ErrorAction Stop
        return [pscustomobject]@{ Path = $file.FullName; Xml = $xml }
    } catch {
        Say ('[WARN] 解析 Profile Inspector 导出失败：' + $_.Exception.Message) Yellow
        return $null
    }
}

function Find-ExportedProfile {
    param($Export, [string]$ExeName)
    if (-not $Export -or -not $Export.Xml) { return $null }
    $want = $ExeName.ToLowerInvariant()
    foreach ($p in @($Export.Xml.DocumentElement.SelectNodes('Profile'))) {
        $exes = @($p.SelectNodes('Executeables/string') | ForEach-Object { $_.InnerText.Trim() })
        foreach ($x in $exes) {
            if ([IO.Path]::GetFileName($x).ToLowerInvariant() -eq $want) { return $p }
        }
    }
    return $null
}

function Get-ExportSettingValue {
    param($ProfileNode, [uint32]$SettingId)
    if (-not $ProfileNode) { return $null }
    $node = $ProfileNode.SelectSingleNode("Settings/ProfileSetting[SettingID='$SettingId']")
    if (-not $node) { return $null }
    try { return [uint32]$node.SettingValue } catch { return $null }
}

function New-SmoothMotionNip {
    param(
        [string]$Path,
        [string]$ProfileName,
        [string]$ExeName,
        [hashtable]$Values
    )
    $names = @{}
    $names[$script:SmSettingEnable] = 'Smooth Motion - Enable'
    $names[$script:SmSettingApis]   = 'Smooth Motion - Enabled APIs'
    $names[$script:SmSettingBars]   = 'Smooth Motion - Debug Bars'
    $order = @($script:SmSettingEnable, $script:SmSettingApis, $script:SmSettingBars)

    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('<?xml version="1.0" encoding="utf-16"?>')
    [void]$sb.AppendLine('<ArrayOfProfile>')
    [void]$sb.AppendLine('  <Profile>')
    [void]$sb.AppendLine('    <ProfileName>' + [Security.SecurityElement]::Escape($ProfileName) + '</ProfileName>')
    [void]$sb.AppendLine('    <Executeables>')
    [void]$sb.AppendLine('      <string>' + [Security.SecurityElement]::Escape($ExeName) + '</string>')
    [void]$sb.AppendLine('    </Executeables>')
    [void]$sb.AppendLine('    <Settings>')
    foreach ($id in $order) {
        if ($Values.ContainsKey([uint32]$id)) {
            $v = [uint32]$Values[[uint32]$id]
            [void]$sb.AppendLine('      <ProfileSetting>')
            [void]$sb.AppendLine('        <SettingNameInfo>' + [Security.SecurityElement]::Escape($names[[uint32]$id]) + '</SettingNameInfo>')
            [void]$sb.AppendLine('        <SettingID>' + [string]$id + '</SettingID>')
            [void]$sb.AppendLine('        <SettingValue>' + [string]$v + '</SettingValue>')
            [void]$sb.AppendLine('        <ValueType>Dword</ValueType>')
            [void]$sb.AppendLine('      </ProfileSetting>')
        }
    }
    [void]$sb.AppendLine('    </Settings>')
    [void]$sb.AppendLine('    <ExecutableFindFiles />')
    [void]$sb.AppendLine('  </Profile>')
    [void]$sb.AppendLine('</ArrayOfProfile>')
    [IO.File]::WriteAllText($Path, $sb.ToString(), [Text.Encoding]::Unicode)
}

function Set-SmoothMotion {
    param(
        [string]$ExeName = $script:DefaultExeName,
        [hashtable]$Values
    )
    Assert-Admin
    $running = @(Get-Process -Name 'nvidiaProfileInspector' -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) {
        Say '[..] 检测到 Profile Inspector 正在运行，先关闭它以免导入被占用...' Gray
        $running | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 500
    }
    $npiDir = Get-NpiDir
    $exp = Get-NpiProfileExport -NpiDir $npiDir
    $existing = Find-ExportedProfile -Export $exp -ExeName $ExeName
    if ($existing) {
        $profileName = [string]$existing.ProfileName
        Say ('[OK] 找到现有 NVIDIA 配置文件：' + $profileName) Gray
    } else {
        $profileName = [IO.Path]::GetFileNameWithoutExtension($ExeName)
        Say ('[..] 未找到现有配置，将新建 NVIDIA 配置文件：' + $profileName) Gray
    }

    $tmp = Join-Path $env:TEMP ('dlss5-sm-' + [Guid]::NewGuid().ToString('N') + '.nip')
    try {
        New-SmoothMotionNip -Path $tmp -ProfileName $profileName -ExeName $ExeName -Values $Values
        $npiExe = Join-Path $npiDir 'nvidiaProfileInspector.exe'
        $argLine = '-silentImport -mergeImport "' + $tmp + '"'
        Start-Process -FilePath $npiExe -ArgumentList $argLine -Wait -WindowStyle Hidden | Out-Null
    } finally {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
    }

    Start-Sleep -Milliseconds 800
    $exp2 = Get-NpiProfileExport -NpiDir $npiDir
    $after = Find-ExportedProfile -Export $exp2 -ExeName $ExeName
    $state = [ordered]@{}
    $ok = $true
    foreach ($k in $Values.Keys) {
        $actual = $null
        if ($after) { $actual = Get-ExportSettingValue -ProfileNode $after -SettingId ([uint32]$k) }
        $state[[string]$k] = $actual
        if ($null -eq $actual) {
            $ok = $false
        } elseif ([uint32]$actual -ne [uint32]$Values[$k]) {
            $ok = $false
        }
    }
    $exportPath = $null
    if ($exp2) { $exportPath = $exp2.Path }
    return [pscustomobject]@{
        Success = $ok
        ProfileName = $profileName
        ProfileFound = [bool]$after
        State = $state
        ExportPath = $exportPath
    }
}

function Get-SmoothMotionState {
    param([string]$ExeName = $script:DefaultExeName)
    $npiDir = Get-NpiDir
    $exp = Get-NpiProfileExport -NpiDir $npiDir
    $p = Find-ExportedProfile -Export $exp -ExeName $ExeName
    if (-not $p) {
        return [pscustomobject]@{
            Found = $false
            ProfileName = $null
            Enable = $null
            Apis = $null
            Bars = $null
        }
    }
    return [pscustomobject]@{
        Found = $true
        ProfileName = [string]$p.ProfileName
        Enable = Get-ExportSettingValue -ProfileNode $p -SettingId $script:SmSettingEnable
        Apis = Get-ExportSettingValue -ProfileNode $p -SettingId $script:SmSettingApis
        Bars = Get-ExportSettingValue -ProfileNode $p -SettingId $script:SmSettingBars
    }
}

function Convert-NvidiaDriverVersion {
    param([string]$Raw)
    if (-not $Raw) { return $null }
    $parts = $Raw.Split('.')
    if ($parts.Length -lt 4) { return $null }
    $digits = $parts[$parts.Length - 2] + $parts[$parts.Length - 1]
    if ($digits.Length -lt 5) { return $null }
    $tail = $digits.Substring($digits.Length - 5)
    try {
        return [version]($tail.Substring(0, 3) + '.' + $tail.Substring(3))
    } catch {
        return $null
    }
}

function Get-NvidiaGpus {
    $out = @()
    $cards = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue)
    foreach ($g in $cards) {
        $name = [string]$g.Name
        if ($name -notmatch 'NVIDIA') { continue }
        $drv = Convert-NvidiaDriverVersion -Raw ([string]$g.DriverVersion)
        $series = ''
        if ($name -match 'RTX\s*50\d{2}') { $series = '50' }
        elseif ($name -match 'RTX\s*40\d{2}') { $series = '40' }
        $min = $null
        $supported = $false
        if ($series -eq '50') {
            $min = [version]'571.86'
            if ($drv -and $drv -ge $min) { $supported = $true }
        } elseif ($series -eq '40') {
            $min = [version]'581.08'
            if ($drv -and $drv -ge $min) { $supported = $true }
        }
        $drvText = '未知'
        if ($drv) { $drvText = $drv.Major.ToString() + '.' + $drv.Minor.ToString('00') }
        $out += [pscustomobject]@{
            Name = $name
            Driver = $drv
            DriverText = $drvText
            Series = $series
            MinDriver = $min
            Supported = $supported
        }
    }
    return $out
}

function Format-SmoothMotionApis {
    param($Value)
    if ($null -eq $Value) { return '未设置(默认允许全部)' }
    switch ([uint32]$Value) {
        0 { return '无(全禁用)' }
        1 { return 'DX12' }
        2 { return 'DX11' }
        3 { return 'DX11+DX12' }
        4 { return 'Vulkan' }
        5 { return 'DX12+Vulkan' }
        6 { return 'DX11+Vulkan' }
        7 { return '全部(DX11+DX12+Vulkan)' }
        default { return '未知(' + [string]$Value + ')' }
    }
}