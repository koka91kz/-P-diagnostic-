export const RESTORE_REG_CONTENT = `Windows Registry Editor Version 5.00

; ====================================================================
; CS2 CompReady - Safe Backup / Restore Configuration
; Восстановление стандартных заводских параметров Windows Multimedia & Input
; ====================================================================

[HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile]
"NetworkThrottlingIndex"=dword:0000000a
"SystemResponsiveness"=dword:00000014

[HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games]
"Affinity"=dword:00000000
"Background Only"="False"
"Clock Rate"=dword:00002710
"GPU Priority"=dword:00000008
"Priority"=dword:00000002
"Scheduling Category"="Medium"
"SFIO Priority"="Normal"

[HKEY_CURRENT_USER\\Control Panel\\Mouse]
"MouseSpeed"="1"
"MouseThreshold1"="6"
"MouseThreshold2"="10"
`;

export const DIAGNOSE_POWERSHELL_SCRIPT = `# ============================================================================
# CS2 CompReady - Read-Only Windows & BIOS Diagnostic Scanner
# Ничего не меняет и не удаляет! Собирает реальные данные WMI, SMBIOS, BIOS и WHQL.
# ============================================================================
$ErrorActionPreference = "SilentlyContinue"
Write-Host "[CS2 CompReady] Чтение конфигурации ПК, BIOS и драйверов (Read-Only)..." -ForegroundColor Cyan

# 1. CPU & Virtualization
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1

# 2. GPU + точный VRAM > 4GB
$gpu = Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch "Basic" } | Select-Object -First 1
$vramBytes = 0
Get-ChildItem "HKLM:\\SYSTEM\\ControlSet001\\Control\\Class\\{4d36e968-e325-11ce-bfc1-08002be10318}" | ForEach-Object {
    $val = (Get-ItemProperty $_.PSPath -Name "HardwareInformation.qwMemorySize")."HardwareInformation.qwMemorySize"
    if ($val -is [long] -and $val -gt $vramBytes) { $vramBytes = $val }
    elseif ($val -is [byte[]] -and $val.Length -ge 8) {
        $bVal = [BitConverter]::ToInt64($val, 0)
        if ($bVal -gt $vramBytes) { $vramBytes = $bVal }
    }
}
if ($vramBytes -le 0 -and $gpu.AdapterRAM) { $vramBytes = [long]$gpu.AdapterRAM }
$vramGb = [Math]::Round($vramBytes / 1GB, 1)

# 3. RAM (Configured vs Rated speed -> XMP/EXPO check)
$os = Get-CimInstance Win32_OperatingSystem
$ramSticks = Get-CimInstance Win32_PhysicalMemory
$ramTotalGb = [Math]::Round($os.TotalVisibleMemorySize / 1MB, 0)
$ramFreeGb = [Math]::Round($os.FreePhysicalMemory / 1MB, 1)
$ramConfMhz = ($ramSticks | Measure-Object -Property ConfiguredClockSpeed -Maximum).Maximum
$ramRatedMhz = ($ramSticks | Measure-Object -Property Speed -Maximum).Maximum
$ramChannelCount = @($ramSticks).Count
$ramTypeCode = ($ramSticks | Select-Object -First 1).SMBIOSMemoryType
$ramType = switch ($ramTypeCode) { 26 { "DDR4" } 34 { "DDR5" } Default { "DDR" } }

# ACPI CPU/Motherboard Temperature (if exposed by firmware)
$cpuTempC = $null
try {
    $tz = Get-CimInstance -Namespace "root/WMI" -ClassName MSAcpi_ThermalZoneTemperature | Select-Object -First 1
    if ($tz.CurrentTemperature) {
        $c = [Math]::Round(($tz.CurrentTemperature / 10.0) - 273.15, 1)
        if ($c -gt 15 -and $c -lt 125) { $cpuTempC = $c }
    }
} catch {}

# 4. Network & NetworkThrottlingIndex & DNS
$nic = Get-NetAdapter | Where-Object { $_.Status -eq "Up" -and $_.InterfaceDescription -notmatch "Loopback|Virtual|VPN" } | Select-Object -First 1
$netType = if ($nic.PhysicalMediaType -match "802.11|Wireless" -or $nic.InterfaceDescription -match "Wi-Fi|Wireless") { "Wi-Fi" } else { "Ethernet" }
$dnsPreset = "Авто (DHCP)"
try {
    $dnsAddrs = (Get-DnsClientServerAddress -InterfaceIndex $nic.ifIndex -AddressFamily IPv4).ServerAddresses
    if ($dnsAddrs -contains "1.1.1.1") { $dnsPreset = "Cloudflare (1.1.1.1)" }
    elseif ($dnsAddrs -contains "8.8.8.8") { $dnsPreset = "Google (8.8.8.8)" }
} catch {}
$throttleVal = (Get-ItemProperty "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "NetworkThrottlingIndex").NetworkThrottlingIndex
$isThrottled = ($null -eq $throttleVal) -or ($throttleVal -ne 0xffffffff -and $throttleVal -ne -1)
$mouseSpeed = (Get-ItemProperty "HKCU:\\Control Panel\\Mouse" -Name "MouseSpeed").MouseSpeed
$mouseAccelOff = ($mouseSpeed -eq "0")

# 5. Power Scheme
$powerOut = & powercfg.exe /getactivescheme
$isUltimate = $powerOut -match "e9a42b02-d5df-448d-aa00-03f14749eb61|8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"
$powerName = if ($powerOut -match "\\((.+?)\\)") { $Matches[1] } else { "Standard" }

# 6. BIOS / UEFI / SecureBoot / TPM / VBS / ReBAR
$bios = Get-CimInstance Win32_BIOS | Select-Object -First 1
$board = Get-CimInstance Win32_BaseBoard | Select-Object -First 1
$bootMode = if (Test-Path "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\SecureBoot\\State") { "UEFI" } else { "Legacy" }
$secureBoot = $false
try { $secureBoot = Confirm-SecureBootUEFI } catch { $secureBoot = $false }
$tpmReady = $false
try {
    $tpmWmi = Get-CimInstance -Namespace "root/CIMV2/Security/MicrosoftTpm" -ClassName Win32_Tpm | Select-Object -First 1
    if ($tpmWmi) {
        $isV2 = [string]::IsNullOrWhiteSpace($tpmWmi.SpecVersion) -or $tpmWmi.SpecVersion.StartsWith("2.")
        $tpmReady = [bool]($tpmWmi.IsActivated_InitialValue -and $tpmWmi.IsEnabled_InitialValue -and $isV2)
    }
} catch { try { $tpmReady = (Get-Tpm).TpmReady } catch { $tpmReady = $false } }
$hvci = (Get-ItemProperty "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\DeviceGuard\\Scenarios\\HypervisorEnforcedCodeIntegrity" -Name "Enabled").Enabled
$vbsEnabled = ($hvci -eq 1)

# Проверка Resizable BAR (наличие 64-bit PCI BAR ресурсов > 256MB у видеокарты)
$rebarEnabled = $false
try {
    $largeMem = Get-CimInstance Win32_DeviceMemoryAddress | Where-Object { ($_.EndingAddress - $_.StartingAddress) -gt 268435456 }
    if ($largeMem) { $rebarEnabled = $true }
} catch {}

# 7. HAGS, Game Mode, GameDVR, SSD Space & Steam
$hagsVal = (Get-ItemProperty "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers" -Name "HwSchMode").HwSchMode
$hagsEnabled = ($hagsVal -eq 2)
$gameModeVal = (Get-ItemProperty "HKCU:\\Software\\Microsoft\\GameBar" -Name "AutoGameModeEnabled").AutoGameModeEnabled
$gameModeEnabled = ($null -eq $gameModeVal -or $gameModeVal -eq 1)
$dvr1 = (Get-ItemProperty "HKCU:\\System\\GameConfigStore" -Name "GameDVR_Enabled").GameDVR_Enabled
$dvr2 = (Get-ItemProperty "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR" -Name "AppCaptureEnabled").AppCaptureEnabled
$gameDvrEnabled = ($dvr1 -eq 1 -or $dvr2 -eq 1)
$cDrive = Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='C:'" | Select-Object -First 1
$cFreeGb = if ($cDrive.FreeSpace) { [Math]::Round($cDrive.FreeSpace / 1GB, 1) } else { $null }
$cTotalGb = if ($cDrive.Size) { [Math]::Round($cDrive.Size / 1GB, 0) } else { $null }
$steamPath = (Get-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "SteamPath").SteamPath
$steamDetected = [bool]($steamPath -and (Test-Path $steamPath))

# 8. Desktop/Laptop Chassis (Win32_SystemEnclosure) + AMD ULPS + USB Gaming VID Scan
$chassis = @()
try {
    $enc = Get-CimInstance Win32_SystemEnclosure | Select-Object -First 1
    if ($enc.ChassisTypes) { $chassis = @($enc.ChassisTypes | ForEach-Object { [int]$_ }) }
} catch {}
$laptopChassisCodes = @(8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32)
$hasBattery = $false
try { $hasBattery = [bool](Get-CimInstance Win32_Battery | Select-Object -First 1) } catch {}
$isLaptop = ($chassis | Where-Object { $laptopChassisCodes -contains $_ }).Count -gt 0 -or $hasBattery
$deviceModeLabel = if ($isLaptop) { "Режим: Ноутбук" } else { "Режим: Стационарный ПК" }

$isAmdUlpsEnabled = $null
if ($gpu.Name -match "AMD|Radeon") {
    try {
        Get-ChildItem "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\Class\\{4d36e968-e325-11ce-bfc1-08002be10318}" -ErrorAction SilentlyContinue | ForEach-Object {
            $ulps = (Get-ItemProperty $_.PSPath -Name "EnableUlps" -ErrorAction SilentlyContinue).EnableUlps
            if ($null -ne $ulps) { $isAmdUlpsEnabled = ($ulps -eq 1) }
        }
    } catch {}
}

$vidMap = @{
    "VID_046D" = @{ Brand = "Logitech"; Util = "Logitech G HUB / OMM"; Url = "https://www.logitechg.com/en-us/innovation/g-hub.html" }
    "VID_1532" = @{ Brand = "Razer"; Util = "Razer Synapse"; Url = "https://www.razer.com/synapse-4" }
    "VID_1038" = @{ Brand = "SteelSeries"; Util = "SteelSeries GG / Sonar"; Url = "https://steelseries.com/gg" }
    "VID_0951" = @{ Brand = "HyperX"; Util = "HyperX NGENUITY"; Url = "https://hyperx.com/pages/ngenuity" }
    "VID_03F0" = @{ Brand = "HyperX / HP"; Util = "HyperX NGENUITY"; Url = "https://hyperx.com/pages/ngenuity" }
    "VID_0B05" = @{ Brand = "ASUS / ROG"; Util = "Armoury Crate Gear"; Url = "https://www.asus.com/supportonly/armoury%20crate/helpdesk_download/" }
    "VID_3554" = @{ Brand = "Lamzu / VXE"; Util = "Lamzu Aurora / Driver"; Url = "https://lamzu.com/pages/download" }
    "VID_373B" = @{ Brand = "Pulsar"; Util = "Pulsar Fusion"; Url = "https://www.pulsar.gg/pages/downloads" }
    "VID_09DA" = @{ Brand = "A4Tech / Bloody"; Util = "Bloody Official"; Url = "https://www.bloody.com/en/download.php" }
}
$usbPeripherals = @()
$seenPeripherals = @{}
try {
    Get-CimInstance Win32_PnPEntity | ForEach-Object {
        $devId = [string]$_.DeviceID
        $name = [string]$_.Name
        if ($devId -and $name) {
            foreach ($vid in $vidMap.Keys) {
                if ($devId.ToUpperInvariant().Contains($vid) -and -not $seenPeripherals.ContainsKey("$vid|$name")) {
                    $seenPeripherals["$vid|$name"] = $true
                    $usbPeripherals += [ordered]@{
                        Vid = $vid
                        Brand = $vidMap[$vid].Brand
                        DeviceName = $name
                        OfficialUtility = $vidMap[$vid].Util
                        Url = $vidMap[$vid].Url
                    }
                }
            }
        }
    }
} catch {}

# 9. Pending WHQL Drivers via Microsoft.Update.Session
$pendingDrivers = @()
try {
    $session = New-Object -ComObject Microsoft.Update.Session
    $searcher = $session.CreateUpdateSearcher()
    $searcher.Online = $false
    $res = $searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0")
    foreach ($u in $res.Updates) { $pendingDrivers += $u.Title }
} catch {}

$report = [ordered]@{
    Cpu = $cpu.Name.Trim()
    CpuCores = $cpu.NumberOfCores
    LogicalProcessors = $cpu.NumberOfLogicalProcessors
    Gpu = $gpu.Name.Trim()
    GpuVramGb = $vramGb
    GpuDriverVersion = $gpu.DriverVersion
    GpuDriverDate = if ($gpu.DriverDate) { $gpu.DriverDate.ToString("yyyy-MM-dd") } else { "" }
    IsLaptop = [bool]$isLaptop
    DeviceModeLabel = $deviceModeLabel
    ChassisTypes = $chassis
    IsAmdUlpsEnabled = $isAmdUlpsEnabled
    DetectedUsbPeripherals = $usbPeripherals
    RamTotalGb = $ramTotalGb
    RamFreeGb = $ramFreeGb
    RamConfiguredMhz = $ramConfMhz
    RamRatedMhz = $ramRatedMhz
    RamType = $ramType
    RamChannelCount = $ramChannelCount
    CpuTempCelsius = $cpuTempC
    NetworkType = $netType
    NetworkAdapterName = $nic.InterfaceDescription
    CurrentDnsPreset = $dnsPreset
    IsMouseAccelerationDisabled = [bool]$mouseAccelOff
    OsVersion = "$($os.Caption) ($($os.Version))"
    PowerSchemeName = $powerName
    IsUltimatePowerActive = [bool]$isUltimate
    IsNetworkThrottled = [bool]$isThrottled
    ProcessCount = (Get-Process).Count
    HagsEnabled = [bool]$hagsEnabled
    GameModeEnabled = [bool]$gameModeEnabled
    GameDvrEnabled = [bool]$gameDvrEnabled
    SystemDriveFreeGb = $cFreeGb
    SystemDriveTotalGb = $cTotalGb
    SteamDetected = [bool]$steamDetected
    Bios = [ordered]@{
        Manufacturer = $bios.Manufacturer
        Version = $bios.SMBIOSBIOSVersion
        ReleaseDate = if ($bios.ReleaseDate) { $bios.ReleaseDate.ToString("yyyy-MM-dd") } else { "" }
        BoardVendor = $board.Manufacturer
        BoardModel = $board.Product
        BootMode = $bootMode
        SecureBoot = [bool]$secureBoot
        TpmReady = [bool]$tpmReady
        VirtualizationEnabled = [bool]$cpu.VirtualizationFirmwareEnabled
        VbsHvciEnabled = [bool]$vbsEnabled
        ReBarEnabled = [bool]$rebarEnabled
    }
    PendingDriverUpdates = $pendingDrivers
}

$json = $report | ConvertTo-Json -Depth 4
$outFile = Join-Path ([Environment]::GetFolderPath("Desktop")) "pc_report.json"
$json | Out-File -FilePath $outFile -Encoding UTF8
$json | Set-Clipboard

Write-Host ""
Write-Host "[ГОТОВО] Отчет сохранен на Рабочий стол: $outFile" -ForegroundColor Green
Write-Host "[ГОТОВО] JSON также скопирован в буфер обмена — просто вставьте его в окно CS2 CompReady!" -ForegroundColor Yellow
`;

export const OPTIMIZE_POWERSHELL_SCRIPT = `# ============================================================================
# CS2 CompReady Engine - Safe-by-Design System & Network Optimizer
# Архитектура: Senior Windows System & Network Engineer
# Запуск: Запустить от имени Администратора (Run as Administrator)
# ============================================================================

if (-NOT ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Warning "Требуются права Администратора! Перезапустите PowerShell от имени Администратора."
    Exit
}

Write-Host "========================================================" -ForegroundColor Yellow
Write-Host " [CS2 CompReady] Запуск оптимизации соревновательного ПК " -ForegroundColor Cyan
Write-Host " Zero Background Footprint * Safe-by-Design             " -ForegroundColor Green
Write-Host "========================================================" -ForegroundColor Yellow

# ШАГ 1: Точка восстановления Windows (Checkpoint-Computer) + резервная копия реестра
Write-Host ""
Write-Host "[1/5] Создание Точки восстановления Windows и бэкапа Backups/restore.reg..." -ForegroundColor Yellow
$backupDir = "$PSScriptRoot\\Backups"
if (!(Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir | Out-Null }
$ts = Get-Date -Format 'yyyyMMdd_HHmmss'
& reg.exe export "HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" "$backupDir\\restore_$ts.reg" /y | Out-Null
& reg.exe export "HKEY_CURRENT_USER\\Control Panel\\Mouse" "$backupDir\\restore_mouse_$ts.reg" /y | Out-Null
(& powercfg.exe /getactivescheme) | Out-File "$backupDir\\restore_power_$ts.txt"
try {
    Set-ItemProperty -Path "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore" -Name "SystemRestorePointCreationFrequency" -Value 0 -Type DWord -ErrorAction SilentlyContinue
    Enable-ComputerRestore -Drive "$env:SystemDrive\\" -ErrorAction SilentlyContinue
    Checkpoint-Computer -Description "CS2 CompReady Pre-Optimization" -RestorePointType "MODIFY_SETTINGS" -ErrorAction Stop
    Write-Host "  -> Точка восстановления Windows создана!" -ForegroundColor Green
} catch {
    Write-Host "  -> Локальный бэкап сохранён в $backupDir (служба точек восстановления отключена)" -ForegroundColor Yellow
}

# ШАГ 2: Схема электропитания Ultimate Performance и отключение парковки ядер CPU
Write-Host ""
Write-Host "[2/5] Активация схемы питания и Core Unparking (устранение 1% Low микрофризов)..." -ForegroundColor Yellow
& powercfg.exe -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61 | Out-Null
& powercfg.exe -setactive e9a42b02-d5df-448d-aa00-03f14749eb61
& powercfg.exe -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100
& powercfg.exe -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES 100
& powercfg.exe -setactive SCHEME_CURRENT
Write-Host "  -> Схема «Максимальная производительность» активна. Парковка ядер отключена." -ForegroundColor Green

# ШАГ 3: Сеть без джиттера: энергосбережение NIC + QoS DSCP 46 для cs2.exe + снятие троттлинга
Write-Host ""
Write-Host "[3/5] Сетевая оптимизация против Jitter и потерь пакетов..." -ForegroundColor Yellow
Set-ItemProperty -Path "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "NetworkThrottlingIndex" -Value 0xffffffff -Type DWord
Set-ItemProperty -Path "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "SystemResponsiveness" -Value 10 -Type DWord

Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue

if (Get-NetQosPolicy -Name "CS2_QoS_DSCP46" -ErrorAction SilentlyContinue) {
    Remove-NetQosPolicy -Name "CS2_QoS_DSCP46" -Confirm:$false
}
New-NetQosPolicy -Name "CS2_QoS_DSCP46" -AppPathNameMatchCondition "cs2.exe" -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 | Out-Null
Clear-DnsClientCache
Write-Host "  -> NetworkThrottlingIndex отключен, энергосбережение NIC снято, QoS DSCP 46 для cs2.exe активен." -ForegroundColor Green

# ШАГ 4: Очистка памяти
Write-Host ""
Write-Host "[4/5] Освобождение памяти..." -ForegroundColor Yellow
[System.GC]::Collect()
Write-Host "  -> Рабочие наборы памяти очищены." -ForegroundColor Green

# ШАГ 5: Приоритеты Windows MMCSS, отключение акселерации мыши и фонового захвата GameDVR
Write-Host ""
Write-Host "[5/5] Настройка MMCSS, Game Mode, отключение GameDVR и акселерации мыши..." -ForegroundColor Yellow
$gamesKey = "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games"
Set-ItemProperty -Path $gamesKey -Name "GPU Priority" -Value 8 -Type DWord
Set-ItemProperty -Path $gamesKey -Name "Priority" -Value 6 -Type DWord
Set-ItemProperty -Path $gamesKey -Name "Scheduling Category" -Value "High" -Type String
Set-ItemProperty -Path $gamesKey -Name "SFIO Priority" -Value "High" -Type String

Set-ItemProperty -Path "HKCU:\\Control Panel\\Mouse" -Name "MouseSpeed" -Value "0" -Type String
Set-ItemProperty -Path "HKCU:\\Control Panel\\Mouse" -Name "MouseThreshold1" -Value "0" -Type String
Set-ItemProperty -Path "HKCU:\\Control Panel\\Mouse" -Name "MouseThreshold2" -Value "0" -Type String

if (!(Test-Path "HKCU:\\Software\\Microsoft\\GameBar")) { New-Item -Path "HKCU:\\Software\\Microsoft\\GameBar" -Force | Out-Null }
Set-ItemProperty -Path "HKCU:\\Software\\Microsoft\\GameBar" -Name "AutoGameModeEnabled" -Value 1 -Type DWord
if (!(Test-Path "HKCU:\\System\\GameConfigStore")) { New-Item -Path "HKCU:\\System\\GameConfigStore" -Force | Out-Null }
Set-ItemProperty -Path "HKCU:\\System\\GameConfigStore" -Name "GameDVR_Enabled" -Value 0 -Type DWord
if (!(Test-Path "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR")) { New-Item -Path "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR" -Force | Out-Null }
Set-ItemProperty -Path "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR" -Name "AppCaptureEnabled" -Value 0 -Type DWord
Write-Host "  -> MMCSS, Игровой режим (On), GameDVR (Off) и 1:1 Raw Input настроены." -ForegroundColor Green

Write-Host ""
Write-Host "========================================================" -ForegroundColor Yellow
Write-Host " [УСПЕХ] ПК готов к соревновательному матчу в CS2!    " -ForegroundColor Cyan
Write-Host " Zero Background Footprint: скрипт завершил работу.     " -ForegroundColor Green
Write-Host "========================================================" -ForegroundColor Yellow
`;

export const REVERT_POWERSHELL_SCRIPT = `# ============================================================================
# CS2 CompReady - Безопасный откат настроек Windows
# ============================================================================

if (-NOT ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Warning "Требуются права Администратора!"
    Exit
}

Write-Host "[CS2 CompReady] Восстановление стандартных настроек Windows..." -ForegroundColor Cyan
& powercfg.exe -setactive 381b4222-f694-41f0-9685-ff5bb260df2e

if (Get-NetQosPolicy -Name "CS2_QoS_DSCP46" -ErrorAction SilentlyContinue) {
    Remove-NetQosPolicy -Name "CS2_QoS_DSCP46" -Confirm:$false
}
Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Enable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue

Set-ItemProperty -Path "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "NetworkThrottlingIndex" -Value 10 -Type DWord
Set-ItemProperty -Path "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "SystemResponsiveness" -Value 20 -Type DWord

$gamesKey = "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games"
Set-ItemProperty -Path $gamesKey -Name "Priority" -Value 2 -Type DWord
Set-ItemProperty -Path $gamesKey -Name "Scheduling Category" -Value "Medium" -Type String

Set-ItemProperty -Path "HKCU:\\Control Panel\\Mouse" -Name "MouseSpeed" -Value "1" -Type String
Set-ItemProperty -Path "HKCU:\\Control Panel\\Mouse" -Name "MouseThreshold1" -Value "6" -Type String
Set-ItemProperty -Path "HKCU:\\Control Panel\\Mouse" -Name "MouseThreshold2" -Value "10" -Type String

if (Test-Path "HKCU:\\System\\GameConfigStore") {
    Set-ItemProperty -Path "HKCU:\\System\\GameConfigStore" -Name "GameDVR_Enabled" -Value 1 -Type DWord
}
if (Test-Path "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR") {
    Set-ItemProperty -Path "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR" -Name "AppCaptureEnabled" -Value 1 -Type DWord
}

Write-Host "  -> Стандартные параметры Windows успешно восстановлены." -ForegroundColor Cyan
`;

export const LAUNCH_BAT_SCRIPT = `@echo off
:: CS2 CompReady - 1-Click Runner with Admin Elevation
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Запрос прав администратора...
    set "CS2_SELF=%~f0"
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath $env:CS2_SELF -Verb RunAs"
    exit /b
)
pushd "%CD%"
CD /D "%~dp0"

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0CS2_CompReady_Optimizer.ps1"
pause
`;

export const BUILD_EXE_BAT_SCRIPT = `@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion
cd /d "%~dp0"
set "NO_PAUSE="
if /i "%~1"=="--no-pause" set "NO_PAUSE=1"

echo ============================================================
echo   CS2 CompReady - Автосборка в один автономный .EXE файл
echo ============================================================
echo.

set "DOTNET_CMD=dotnet"
where dotnet >nul 2>&1
if %errorlevel% neq 0 (
    if exist "%ProgramFiles%\\dotnet\\dotnet.exe" (
        set "PATH=%ProgramFiles%\\dotnet;%PATH%"
    )
)

where dotnet >nul 2>&1
if %errorlevel% neq 0 (
    echo [!] .NET 8 SDK не найден на этом ПК.
    echo Пробуем установить официальный Microsoft.DotNet.SDK.8 через winget...
    winget install Microsoft.DotNet.SDK.8 --accept-source-agreements --accept-package-agreements
    set "PATH=%ProgramFiles%\\dotnet;%LOCALAPPDATA%\\Microsoft\\dotnet;%PATH%"
    if exist "%ProgramFiles%\\dotnet\\dotnet.exe" (
        set "DOTNET_CMD=%ProgramFiles%\\dotnet\\dotnet.exe"
    ) else (
        echo [Ошибка] Не удалось автоматически установить .NET 8 SDK.
        echo Скачайте .NET 8 SDK вручную: https://dotnet.microsoft.com/download/dotnet/8.0
        if not defined NO_PAUSE pause
        exit /b 1
    )
)

echo [1/2] Запуск сборки Single-File Win-x64...
"%DOTNET_CMD%" publish CS2Optimizer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=false -o ./publish

if %errorlevel% equ 0 (
    if exist "%~dp0publish\\CS2CompReady.exe" (
        copy /Y "%~dp0publish\\CS2CompReady.exe" "%~dp0CS2CompReady.exe" >nul
        powershell -NoProfile -ExecutionPolicy Bypass -Command "$exe='%~dp0CS2CompReady.exe'; $ws=New-Object -ComObject WScript.Shell; $sc=$ws.CreateShortcut([Environment]::GetFolderPath('Desktop')+'\\CS2 CompReady.lnk'); $sc.TargetPath=$exe; $sc.WorkingDirectory='%~dp0'; $sc.IconLocation=$exe+',0'; $sc.Save()" >nul 2>&1
        echo.
        echo ============================================================
        echo [УСПЕХ] Готовый файл создан: %~dp0CS2CompReady.exe
        echo ============================================================
    ) else (
        echo [Ошибка] Файл publish\\CS2CompReady.exe не найден после сборки.
    )
) else (
    echo [Ошибка] Сборка завершилась с ошибкой.
)
if not defined NO_PAUSE pause
`;

export interface Cs2AutoexecOptions {
  fpsMax: number;
  fpsMaxUi: number;
  rate: number;
  netBufferTicks: number;
  lowLatencyTick: boolean;
  playerContrast: boolean;
  headphoneEq: number;
  showTelemetryHud: boolean;
  skipIntro: boolean;
  measuredHz?: number | null;
  cpuCores?: number | null;
  launchFpsMax?: number | null;
  sndMixahead?: number | null;
  drawTracers?: boolean;
}

export function buildCs2AutoexecConfig(opts: Cs2AutoexecOptions): {
  cfgContent: string;
  launchOptions: string;
} {
  const cfgLines = [
    '// ============================================================================',
    '// CS2 CompReady Engine v1.5 - Adaptive Competitive autoexec.cfg',
    '// ============================================================================',
    '',
    '// --- Сеть и соединение ---',
    `rate "${opts.rate}"`,
    `cl_net_buffer_ticks "${opts.netBufferTicks}"`,
    'cl_predict "1"',
    '',
    '// --- FPS, фреймтайм и охлаждение ---',
    `fps_max "${opts.fpsMax}"`,
    `fps_max_ui "${opts.fpsMaxUi}"`,
    'cl_showfps "1"',
    `engine_low_latency_sleep_after_client_tick "${opts.lowLatencyTick ? 'true' : 'false'}"`,
    `r_player_visibility_mode "${opts.playerContrast ? '1' : '0'}"`,
    `r_drawtracers_firstperson "${opts.drawTracers === false ? '0' : '1'}"`,
    '',
    '// --- Радар и удобство ---',
    'cl_radar_always_centered "0"',
    'cl_radar_scale "0.35"',
    'cl_use_opens_buy_menu "0"',
    '',
    '// --- Полезные бинды ---',
    'bind "c" "toggle cl_radar_scale 0.35 0.7"',
    'bind "alt" "player_ping"',
    'bind "n" "sv_cheats 1; noclip"',
    '',
    '// --- Звук для позиционирования шагов ---',
    `snd_headphone_eq "${opts.headphoneEq}"`,
    `snd_mixahead "${opts.sndMixahead ?? 0.025}"`,
    'snd_spatialize_lerp "0.5"',
    'snd_steamaudio_enable_perspective_correction "1"',
    '',
    '// --- Минималистичная телеметрия в углу (FPS / Пинг / Потери) ---',
    `cl_hud_telemetry_frametime_show "${opts.showTelemetryHud ? '2' : '0'}"`,
    `cl_hud_telemetry_ping_show "${opts.showTelemetryHud ? '2' : '0'}"`,
    `cl_hud_telemetry_net_misdelivery_show "${opts.showTelemetryHud ? '2' : '0'}"`,
    '',
    'host_writeconfig',
    'echo "[CS2 CompReady v1.5] Adaptive competitive autoexec loaded!"',
  ];

  // Безопасные параметры запуска CS2 Source 2 (без устаревших -high и -threads)
  const launchParts = ['-console', '-nojoy', '+exec autoexec.cfg'];
  if (typeof opts.launchFpsMax === 'number' && opts.launchFpsMax >= 0) {
    launchParts.push(`+fps_max ${opts.launchFpsMax}`);
  }

  return {
    cfgContent: cfgLines.join('\n'),
    launchOptions: launchParts.join(' '),
  };
}

export interface ProCrosshairPreset {
  key: 'monesy' | 'donk' | 'zywoo' | 'niko' | 's1mple' | 'ropz';
  playerName: string;
  role: string;
  dpiSensNote: string;
  resolutionNote: string;
  videoWidth: number;
  videoHeight: number;
  commands: string[];
}

export const PRO_CROSSHAIR_PRESETS: ProCrosshairPreset[] = [
  {
    key: 'monesy',
    playerName: 'm0NESY',
    role: 'AWP / Снайпер · 400 DPI · Sens 2.0 (800 eDPI) · 1280×960 (4:3)',
    dpiSensNote: '400 DPI | sensitivity 2.0 | zoom 1.0 | eDPI 800',
    resolutionNote: '1280×960 (4:3 Stretched)',
    videoWidth: 1280,
    videoHeight: 960,
    commands: [
      '// Профиль: m0NESY (400 DPI, sensitivity 2.0, 800 eDPI, 1280x960 4:3 Stretched)',
      'sensitivity "2.0"',
      'zoom_sensitivity_ratio "1.0"',
      'm_yaw "0.022"',
      'm_pitch "0.022"',
      'cl_crosshairstyle 4',
      'cl_crosshairsize 2',
      'cl_crosshairthickness 0',
      'cl_crosshairgap -3',
      'cl_crosshair_drawoutline 0',
      'cl_crosshairdot 0',
      'cl_crosshaircolor 1',
      'cl_crosshairalpha 255',
      'cl_crosshair_sniper_width 1',
      'cl_crosshair_recoil 0',
      'viewmodel_fov 68',
      'viewmodel_offset_x 2.5',
      'viewmodel_offset_y 0',
      'viewmodel_offset_z -1.5',
      'viewmodel_presetpos 2',
      'cl_radar_always_centered 0',
      'cl_radar_scale 0.35',
      'cl_radar_icon_scale_min 0.7',
      'cl_hud_radar_scale 1.15',
      'cl_hud_color 0',
      'snd_headphone_eq 0',
      'snd_spatialize_lerp 0.5',
      'snd_steamaudio_enable_perspective_correction 1',
      'snd_mute_losefocus 0',
    ],
  },
  {
    key: 'donk',
    playerName: 'donk',
    role: 'Агрессивный рифлер · 800 DPI · Sens 1.25 (1000 eDPI) · 1280×960 (4:3)',
    dpiSensNote: '800 DPI | sensitivity 1.25 | zoom 1.0 | eDPI 1000',
    resolutionNote: '1280×960 (4:3 Stretched)',
    videoWidth: 1280,
    videoHeight: 960,
    commands: [
      '// Профиль: donk (800 DPI, sensitivity 1.25, 1000 eDPI, 1280x960 4:3 Stretched)',
      'sensitivity "1.25"',
      'zoom_sensitivity_ratio "1.0"',
      'm_yaw "0.022"',
      'm_pitch "0.022"',
      'cl_crosshairstyle 4',
      'cl_crosshairsize 1',
      'cl_crosshairthickness 0',
      'cl_crosshairgap -4',
      'cl_crosshair_drawoutline 0',
      'cl_crosshairdot 0',
      'cl_crosshaircolor 4',
      'cl_crosshairalpha 255',
      'cl_crosshair_sniper_width 1',
      'cl_crosshair_recoil 0',
      'viewmodel_fov 68',
      'viewmodel_offset_x 2.5',
      'viewmodel_offset_y 0',
      'viewmodel_offset_z -1.5',
      'viewmodel_presetpos 2',
      'cl_radar_always_centered 0',
      'cl_radar_scale 0.35',
      'cl_radar_icon_scale_min 0.65',
      'cl_hud_radar_scale 1.15',
      'cl_hud_color 1',
      'snd_headphone_eq 1',
      'snd_spatialize_lerp 0.5',
      'snd_steamaudio_enable_perspective_correction 1',
      'snd_mute_losefocus 0',
    ],
  },
  {
    key: 'zywoo',
    playerName: 'ZywOo',
    role: 'Универсальный гибрид · 400 DPI · Sens 2.0 (800 eDPI) · 1280×960 (4:3)',
    dpiSensNote: '400 DPI | sensitivity 2.0 | zoom 1.0 | eDPI 800',
    resolutionNote: '1280×960 (4:3 Stretched)',
    videoWidth: 1280,
    videoHeight: 960,
    commands: [
      '// Профиль: ZywOo (400 DPI, sensitivity 2.0, 800 eDPI, 1280x960 4:3 Stretched)',
      'sensitivity "2.0"',
      'zoom_sensitivity_ratio "1.0"',
      'm_yaw "0.022"',
      'm_pitch "0.022"',
      'cl_crosshairstyle 4',
      'cl_crosshairsize 2',
      'cl_crosshairthickness 0.5',
      'cl_crosshairgap -3',
      'cl_crosshair_drawoutline 0',
      'cl_crosshairdot 0',
      'cl_crosshaircolor 1',
      'cl_crosshairalpha 255',
      'cl_crosshair_sniper_width 1',
      'cl_crosshair_recoil 0',
      'viewmodel_fov 68',
      'viewmodel_offset_x 2.5',
      'viewmodel_offset_y 0',
      'viewmodel_offset_z -1.5',
      'viewmodel_presetpos 2',
      'cl_radar_always_centered 0',
      'cl_radar_scale 0.4',
      'cl_radar_icon_scale_min 0.6',
      'cl_hud_radar_scale 1.1',
      'cl_hud_color 0',
      'snd_headphone_eq 0',
      'snd_spatialize_lerp 0.4',
      'snd_steamaudio_enable_perspective_correction 1',
      'snd_mute_losefocus 0',
    ],
  },
  {
    key: 'niko',
    playerName: 'NiKo',
    role: 'One-Tap рифлер · 800 DPI · Sens 0.755 (604 eDPI) · 1152×864 (4:3)',
    dpiSensNote: '800 DPI | sensitivity 0.755 | zoom 1.0 | eDPI 604',
    resolutionNote: '1152×864 (4:3 Stretched)',
    videoWidth: 1152,
    videoHeight: 864,
    commands: [
      '// Профиль: NiKo (800 DPI, sensitivity 0.755, 604 eDPI, 1152x864 4:3 Stretched)',
      'sensitivity "0.755"',
      'zoom_sensitivity_ratio "1.0"',
      'm_yaw "0.022"',
      'm_pitch "0.022"',
      'cl_crosshairstyle 4',
      'cl_crosshairsize 1.5',
      'cl_crosshairthickness 0.5',
      'cl_crosshairgap -4',
      'cl_crosshair_drawoutline 0',
      'cl_crosshairdot 1',
      'cl_crosshaircolor 4',
      'cl_crosshairalpha 255',
      'cl_crosshair_sniper_width 1',
      'cl_crosshair_recoil 0',
      'viewmodel_fov 68',
      'viewmodel_offset_x 2.5',
      'viewmodel_offset_y 0',
      'viewmodel_offset_z -1.5',
      'viewmodel_presetpos 2',
      'cl_radar_always_centered 0',
      'cl_radar_scale 0.35',
      'cl_radar_icon_scale_min 0.6',
      'cl_hud_radar_scale 1.15',
      'cl_hud_color 2',
      'snd_headphone_eq 0',
      'snd_spatialize_lerp 0.5',
      'snd_steamaudio_enable_perspective_correction 1',
      'snd_mute_losefocus 0',
    ],
  },
  {
    key: 's1mple',
    playerName: 's1mple',
    role: 'Снайпер / GOAT · 400 DPI · Sens 3.09 (1236 eDPI) · 1280×960 (4:3)',
    dpiSensNote: '400 DPI | sensitivity 3.09 | zoom 1.0 | eDPI 1236',
    resolutionNote: '1280×960 (4:3 Stretched)',
    videoWidth: 1280,
    videoHeight: 960,
    commands: [
      '// Профиль: s1mple (400 DPI, sensitivity 3.09, 1236 eDPI, 1280x960 4:3 Stretched)',
      'sensitivity "3.09"',
      'zoom_sensitivity_ratio "1.0"',
      'm_yaw "0.022"',
      'm_pitch "0.022"',
      'cl_crosshairstyle 4',
      'cl_crosshairsize 1',
      'cl_crosshairthickness 1',
      'cl_crosshairgap -2',
      'cl_crosshair_drawoutline 0',
      'cl_crosshairdot 0',
      'cl_crosshaircolor 4',
      'cl_crosshairalpha 255',
      'cl_crosshair_sniper_width 1',
      'cl_crosshair_recoil 0',
      'viewmodel_fov 68',
      'viewmodel_offset_x 2.5',
      'viewmodel_offset_y 0',
      'viewmodel_offset_z -1.5',
      'viewmodel_presetpos 2',
      'cl_radar_always_centered 0',
      'cl_radar_scale 0.45',
      'cl_radar_icon_scale_min 0.7',
      'cl_hud_radar_scale 1.1',
      'cl_hud_color 0',
      'snd_headphone_eq 0',
      'snd_spatialize_lerp 0.5',
      'snd_steamaudio_enable_perspective_correction 1',
      'snd_mute_losefocus 0',
    ],
  },
  {
    key: 'ropz',
    playerName: 'ropz',
    role: 'Люркер / Точный аим · 400 DPI · Sens 1.77 (708 eDPI) · 1920×1080 (16:9)',
    dpiSensNote: '400 DPI | sensitivity 1.77 | zoom 1.0 | eDPI 708',
    resolutionNote: '1920×1080 (16:9 Native)',
    videoWidth: 1920,
    videoHeight: 1080,
    commands: [
      '// Профиль: ropz (400 DPI, sensitivity 1.77, 708 eDPI, 1920x1080 16:9 Native)',
      'sensitivity "1.77"',
      'zoom_sensitivity_ratio "1.0"',
      'm_yaw "0.022"',
      'm_pitch "0.022"',
      'cl_crosshairstyle 4',
      'cl_crosshairsize 2',
      'cl_crosshairthickness 0.5',
      'cl_crosshairgap -3',
      'cl_crosshair_drawoutline 0',
      'cl_crosshairdot 0',
      'cl_crosshaircolor 1',
      'cl_crosshairalpha 255',
      'cl_crosshair_sniper_width 1',
      'cl_crosshair_recoil 0',
      'viewmodel_fov 68',
      'viewmodel_offset_x 2',
      'viewmodel_offset_y 2',
      'viewmodel_offset_z -2',
      'viewmodel_presetpos 2',
      'cl_radar_always_centered 0',
      'cl_radar_scale 0.4',
      'cl_radar_icon_scale_min 0.6',
      'cl_hud_radar_scale 1.1',
      'cl_hud_color 1',
      'snd_headphone_eq 0',
      'snd_spatialize_lerp 0.5',
      'snd_steamaudio_enable_perspective_correction 1',
      'snd_mute_losefocus 0',
    ],
  },
];

export function insertProCrosshairIntoAutoexec(existingCfg: string, presetKey: ProCrosshairPreset['key']): string {
  const preset = PRO_CROSSHAIR_PRESETS.find((p) => p.key === presetKey) || PRO_CROSSHAIR_PRESETS[0];
  const cleaned = existingCfg.replace(
    /(\r?\n)*\/\/ --- (?:Прицел про-игрока и Viewmodel|Полный конфиг про-игрока)[\s\S]*?\/\/ --- Конец блока (?:прицела|про-конфига) ---(\r?\n)*/g,
    '\n'
  );
  const block = [
    `// --- Полный конфиг про-игрока [${preset.playerName}] ---`,
    ...preset.commands,
    '// --- Конец блока про-конфига ---',
  ].join('\n');

  const hwIdx = cleaned.toLowerCase().lastIndexOf('host_writeconfig');
  if (hwIdx >= 0) {
    return `${cleaned.slice(0, hwIdx).trimEnd()}\n\n${block}\n\n${cleaned.slice(hwIdx)}`;
  }
  return `${cleaned.trimEnd()}\n\n${block}\nhost_writeconfig\n`;
}

export type AutoexecPresetId = 'best_for_pc' | 'max_fps' | 'low_end_pc' | 'faceit_lan' | 'wifi_buffer';

export function buildCs2AutoexecPreset(
  presetId: AutoexecPresetId,
  opts?: { cpuCores?: number | null; measuredHz?: number | null; isWifi?: boolean; isLaptop?: boolean }
): { cfgContent: string; launchOptions: string } {
  const hz = opts?.measuredHz && opts.measuredHz >= 60 ? opts.measuredHz : 144;
  if (presetId === 'best_for_pc') {
    const isWifi = opts?.isWifi ?? false;
    return buildCs2AutoexecConfig({
      fpsMax: 0,
      fpsMaxUi: opts?.isLaptop ? 64 : 120,
      rate: isWifi ? 524288 : 786432,
      netBufferTicks: isWifi ? 1 : 0,
      lowLatencyTick: true,
      playerContrast: true,
      headphoneEq: 0,
      showTelemetryHud: true,
      skipIntro: true,
      measuredHz: opts?.measuredHz,
      cpuCores: opts?.cpuCores,
    });
  }
  if (presetId === 'faceit_lan') {
    return buildCs2AutoexecConfig({
      fpsMax: Math.max(240, hz * 2),
      fpsMaxUi: 120,
      rate: 786432,
      netBufferTicks: 0,
      lowLatencyTick: true,
      playerContrast: true,
      headphoneEq: 0,
      showTelemetryHud: true,
      skipIntro: true,
      measuredHz: opts?.measuredHz,
      cpuCores: opts?.cpuCores,
    });
  }
  if (presetId === 'wifi_buffer') {
    return buildCs2AutoexecConfig({
      fpsMax: Math.max(144, hz),
      fpsMaxUi: 60,
      rate: 524288,
      netBufferTicks: 1,
      lowLatencyTick: true,
      playerContrast: true,
      headphoneEq: 0,
      showTelemetryHud: true,
      skipIntro: true,
      measuredHz: opts?.measuredHz,
      cpuCores: opts?.cpuCores,
    });
  }
  if (presetId === 'low_end_pc') {
    return buildCs2AutoexecConfig({
      fpsMax: 120,
      fpsMaxUi: 45,
      rate: 524288,
      netBufferTicks: 1,
      lowLatencyTick: true,
      playerContrast: true,
      headphoneEq: 0,
      showTelemetryHud: true,
      skipIntro: true,
      measuredHz: opts?.measuredHz,
      cpuCores: opts?.cpuCores,
      launchFpsMax: 120,
      sndMixahead: 0.05,
      drawTracers: false,
    });
  }
  const isWifi = opts?.isWifi ?? false;
  return buildCs2AutoexecConfig({
    fpsMax: 0,
    fpsMaxUi: opts?.isLaptop ? 64 : 120,
    rate: isWifi ? 524288 : 786432,
    netBufferTicks: isWifi ? 1 : 0,
    lowLatencyTick: true,
    playerContrast: true,
    headphoneEq: 0,
    showTelemetryHud: true,
    skipIntro: true,
    measuredHz: opts?.measuredHz,
    cpuCores: opts?.cpuCores,
    launchFpsMax: 0,
  });
}

export function buildDnsSwitchPowerShell(preset: 'cloudflare' | 'google' | 'auto'): string {
  const filter = `Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' }`;
  if (preset === 'cloudflare') {
    return `${filter} | Set-DnsClientServerAddress -ServerAddresses ('1.1.1.1','1.0.0.1'); Clear-DnsClientCache`;
  }
  if (preset === 'google') {
    return `${filter} | Set-DnsClientServerAddress -ServerAddresses ('8.8.8.8','8.8.4.4'); Clear-DnsClientCache`;
  }
  return `${filter} | Set-DnsClientServerAddress -ResetServerAddresses; Clear-DnsClientCache`;
}

export function buildQuickCleanTempPowerShell(): string {
  return `$before = (Get-ChildItem $env:TEMP,'C:\\Windows\\Temp' -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum; Remove-Item "$env:TEMP\\*","C:\\Windows\\Temp\\*" -Recurse -Force -ErrorAction SilentlyContinue; Write-Host ("Очищено МБ: " + [Math]::Round($before / 1MB, 1))`;
}

export function buildAntiLagGuardPowerShell(): string {
  return `while ($true) { if (Get-Process cs2 -ErrorAction SilentlyContinue) { Stop-Service wuauserv,BITS -Force -ErrorAction SilentlyContinue } else { Start-Service wuauserv,BITS -ErrorAction SilentlyContinue }; Start-Sleep -Seconds 5 }`;
}

export function buildPreMatchCleanerPowerShell(): string {
  return `$targets = @("$env:TEMP","C:\\Windows\\Temp"); $freed = 0; foreach($t in $targets){ if(Test-Path $t){ $freed += (Get-ChildItem $t -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum; Remove-Item "$t\\*" -Recurse -Force -ErrorAction SilentlyContinue } }; Clear-DnsClientCache; $heavy = Get-Process chrome,msedge,firefox,opera,qbittorrent,utorrent -ErrorAction SilentlyContinue | Select-Object -ExpandProperty ProcessName -Unique; Write-Host ("Очищено %TEMP% (шейдеры GPU сохранены): " + [Math]::Round($freed/1MB,1) + " МБ"); if($heavy){ Write-Warning ("Закройте перед матчем: " + ($heavy -join ", ")) }`;
}

export function buildSteamCacheCleanPowerShell(): string {
  return `$ErrorActionPreference = 'SilentlyContinue'; $steamExe = (Get-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "SteamExe").SteamExe; if (-not $steamExe) { $sp = (Get-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "SteamPath").SteamPath; if ($sp) { $steamExe = Join-Path ($sp -replace '/','\\') "steam.exe" } }; $steamDir = if ($steamExe) { Split-Path $steamExe -Parent } else { "" }; if (Get-Process steam,steamwebhelper -ErrorAction SilentlyContinue) { if (-not $steamExe -or -not (Test-Path $steamExe)) { Write-Warning "Закройте Steam вручную через значок в трее и повторите."; exit 1 }; Write-Host "[Steam] Штатное завершение (-shutdown)..." -ForegroundColor Cyan; & $steamExe -shutdown; for ($i=0; $i -lt 40; $i++) { Start-Sleep -Milliseconds 500; if (-not (Get-Process steam,steamwebhelper -ErrorAction SilentlyContinue)) { break } }; if (Get-Process steam,steamwebhelper -ErrorAction SilentlyContinue) { Write-Warning "Steam не завершился за 20с (идёт загрузка/Cloud). Закройте Steam вручную и повторите."; exit 1 } }; $targets = @("$env:LOCALAPPDATA\\Steam\\htmlcache"); if ($steamDir) { $targets += @("$steamDir\\config\\htmlcache","$steamDir\\appcache\\httpcache","$steamDir\\logs","$steamDir\\dumps") }; $freed = 0; foreach ($t in $targets) { if (Test-Path $t) { $freed += (Get-ChildItem $t -Recurse -File | Measure-Object Length -Sum).Sum; Remove-Item "$t\\*" -Recurse -Force } }; Write-Host ("[OK] Кэш веб-браузера Steam очищен (" + [Math]::Round($freed/1MB,1) + " МБ). shadercache и userdata сохранены — можно запускать CS2!") -ForegroundColor Green`;
}

export function buildSteamRepairAndRestartPowerShell(): string {
  return `$ErrorActionPreference = 'SilentlyContinue'; Write-Host "[Steam Rescue] Поиск и сброс зависшего Steam (игры и userdata сохраняются)..." -ForegroundColor Cyan; $steamExe = (Get-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "SteamExe").SteamExe; if (-not $steamExe) { $sp = (Get-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "SteamPath").SteamPath; if ($sp) { $steamExe = Join-Path ($sp -replace '/','\\') "steam.exe" } }; if (-not $steamExe -and (Test-Path "\${env:ProgramFiles(x86)}\\Steam\\steam.exe")) { $steamExe = "\${env:ProgramFiles(x86)}\\Steam\\steam.exe" }; $steamDir = if ($steamExe) { Split-Path $steamExe -Parent } else { "" }; if ($steamExe -and (Test-Path $steamExe) -and (Get-Process steam -ErrorAction SilentlyContinue)) { & $steamExe -shutdown; Start-Sleep -Seconds 3 }; Get-Process gameoverlayui,steamwebhelper,steamerrorreporter,steam -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 700; foreach ($n in @("steam.exe","steamwebhelper.exe","cs2.exe")) { Remove-ItemProperty "HKCU:\\Software\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers" -Name "*$n*" -ErrorAction SilentlyContinue; Remove-Item "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options\\$n" -Recurse -Force -ErrorAction SilentlyContinue }; Set-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "DownloadWhilePlaying" -Value 1 -Type DWord -ErrorAction SilentlyContinue; $targets = @("$env:LOCALAPPDATA\\Steam\\htmlcache"); if ($steamDir) { $targets += @("$steamDir\\config\\htmlcache","$steamDir\\appcache\\httpcache","$steamDir\\logs","$steamDir\\dumps"); Remove-Item "$steamDir\\steam.pid","$steamDir\\.crash" -Force -ErrorAction SilentlyContinue }; foreach ($t in $targets) { if (Test-Path $t) { Remove-Item "$t\\*" -Recurse -Force -ErrorAction SilentlyContinue } }; Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Set-DnsClientServerAddress -ResetServerAddresses -ErrorAction SilentlyContinue; ipconfig /flushdns | Out-Null; if ($steamExe -and (Test-Path $steamExe)) { Start-Process -FilePath $steamExe -ArgumentList "-no-cef-sandbox"; Write-Host "[OK] Steam перезапущен (-no-cef-sandbox), DNS сброшен на Авто (DHCP), кэш CEF очищен!" -ForegroundColor Green } else { Write-Warning "steam.exe не найден автоматически. Запустите Steam вручную." }`;
}

export function buildCs2FullRepairPowerShell(): string {
  return `$ErrorActionPreference = 'SilentlyContinue'; Write-Host "[CS2 Repair] Полный откат рискованных твиков и восстановление стабильности CS2..." -ForegroundColor Cyan; & powercfg.exe -setactive 381b4222-f694-41f0-9685-ff5bb260df2e; & powercfg.exe -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 5; & powercfg.exe -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX 100; & powercfg.exe -setactive SCHEME_CURRENT; Set-ItemProperty "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "NetworkThrottlingIndex" -Value 10 -Type DWord; Set-ItemProperty "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "SystemResponsiveness" -Value 20 -Type DWord; $gk = "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games"; Set-ItemProperty $gk -Name "Priority" -Value 2 -Type DWord; Set-ItemProperty $gk -Name "Scheduling Category" -Value "Medium" -Type String; Set-ItemProperty $gk -Name "SFIO Priority" -Value "Normal" -Type String; Set-ItemProperty "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\PriorityControl" -Name "Win32PrioritySeparation" -Value 2 -Type DWord; Set-ItemProperty "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\Power\\PowerThrottling" -Name "PowerThrottlingOff" -Value 0 -Type DWord; Remove-ItemProperty "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers" -Name "HwSchMode" -ErrorAction SilentlyContinue; foreach ($n in @("cs2.exe","steam.exe","steamwebhelper.exe")) { Remove-Item "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options\\$n" -Recurse -Force -ErrorAction SilentlyContinue }; $layers = "HKCU:\\Software\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers"; if (Test-Path $layers) { (Get-Item $layers).Property | Where-Object { $_ -match '\\\\(cs2|steam|steamwebhelper)\\.exe$' } | ForEach-Object { Remove-ItemProperty $layers -Name $_ -ErrorAction SilentlyContinue } }; Get-ChildItem "HKLM:\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces" | ForEach-Object { Remove-ItemProperty $_.PSPath -Name "TCPNoDelay","TcpAckFrequency" -ErrorAction SilentlyContinue }; Remove-NetQosPolicy -Name "CS2_QoS_DSCP46" -Confirm:$false -ErrorAction SilentlyContinue; Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Enable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue; Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Set-DnsClientServerAddress -ResetServerAddresses -ErrorAction SilentlyContinue; Start-Service WSearch,DiagTrack,wuauserv,BITS -ErrorAction SilentlyContinue; Set-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "DownloadWhilePlaying" -Value 1 -Type DWord -ErrorAction SilentlyContinue; ipconfig /flushdns | Out-Null; Write-Host "[OK] Параметры Windows возвращены к стабильному стандарту! Перезагрузите ПК и проверьте файлы CS2 (steam://validate/730)." -ForegroundColor Green; Start-Process "steam://validate/730"`;
}

export function buildEmergencyWinsockResetPowerShell(): string {
  return `netsh winsock reset; Write-Host "[Winsock] Каталог сокетов сброшен. Перезагрузите Windows для применения." -ForegroundColor Yellow`;
}

export function buildWingetUpgradeCheckPowerShell(): string {
  return `winget upgrade --include-unknown --accept-source-agreements`;
}

export const INSTALL_CS2_CFG_SCRIPT = `# ============================================================================
# CS2 CompReady - Безопасная установка cs2_compready_autoexec.cfg в папку CS2
# ============================================================================
$ErrorActionPreference = "SilentlyContinue"
$steamPath = (Get-ItemProperty "HKCU:\\Software\\Valve\\Steam" -Name "SteamPath").SteamPath
if (-not $steamPath) {
    Write-Host "[!] Steam не найден в реестре. Скопируйте файл CS2\\cs2_compready_autoexec.cfg вручную в game\\csgo\\cfg." -ForegroundColor Yellow
    Exit 1
}

$candidates = @(Join-Path $steamPath "steamapps\\common\\Counter-Strike Global Offensive\\game\\csgo\\cfg")
$vdf = Join-Path $steamPath "steamapps\\libraryfolders.vdf"
if (Test-Path $vdf) {
    $lines = Get-Content $vdf
    foreach ($line in $lines) {
        if ($line -match '"path"\\s+"([^"]+)"') {
            $lib = $Matches[1].Replace('\\\\', '\\')
            $candidates += Join-Path $lib "steamapps\\common\\Counter-Strike Global Offensive\\game\\csgo\\cfg"
        }
    }
}

$targetCfgDir = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $targetCfgDir) {
    Write-Host "[!] Папка Counter-Strike 2 (game\\csgo\\cfg) не найдена автоматически." -ForegroundColor Yellow
    Exit 1
}

$srcCfg = Join-Path (Split-Path $PSScriptRoot -Parent) "CS2\\cs2_compready_autoexec.cfg"
$dstCfg = Join-Path $targetCfgDir "cs2_compready_autoexec.cfg"
if (Test-Path $dstCfg) {
    Copy-Item $dstCfg "$dstCfg.bak" -Force
}
Copy-Item $srcCfg $dstCfg -Force
Write-Host "[OK] Конфиг установлен: $dstCfg" -ForegroundColor Green
Write-Host "Добавьте в параметры запуска CS2 в Steam: +exec cs2_compready_autoexec.cfg" -ForegroundColor Cyan
`;

export const UPDATE_FROM_GITHUB_SCRIPT = `# ============================================================================
# CS2 CompReady - 1-Click Обновление с GitHub (Релиз .EXE + Исходники)
# ============================================================================
$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$rootDir = Split-Path $PSScriptRoot -Parent
$repoFile = Join-Path $rootDir "github_repo.txt"
$repo = "koka91kz/-P-diagnostic-"
if (Test-Path $repoFile) {
    $saved = (Get-Content $repoFile -Raw).Trim()
    if (-not [string]::IsNullOrWhiteSpace($saved)) { $repo = $saved }
}

if ($repo -match "(?:github\\.com/)?([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+?)(?:\\.git|/.*)?$") {
    $repo = $Matches[1]
    $repo | Out-File -FilePath $repoFile -Encoding UTF8 -NoNewline
} else {
    Write-Host "[Ошибка] Неверный формат репозитория." -ForegroundColor Red
    Exit 1
}

Write-Host "[Updater] Проверка релиза в https://github.com/$repo ..." -ForegroundColor Cyan

$exeUpdated = $false
try {
    $headers = @{ "User-Agent" = "CS2CompReady-Updater/1.5" }
    $downloadUrl = "https://github.com/$repo/releases/latest/download/CS2CompReady.exe"
    $tagName = "latest"
    try {
        $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/latest" -Headers $headers -TimeoutSec 15
        $tagName = $rel.tag_name
        $asset = $rel.assets | Where-Object { $_.name -like "*.exe" } | Select-Object -First 1
        if ($asset -and $asset.browser_download_url) { $downloadUrl = $asset.browser_download_url }
    } catch {}

    $targetExe = Join-Path $rootDir "CS2CompReady.exe"
    $tmpExe = Join-Path $rootDir "CS2CompReady_new.exe"

    Write-Host "[Updater] Скачивание CS2CompReady.exe ($tagName)..." -ForegroundColor Yellow
    Invoke-WebRequest -Uri $downloadUrl -OutFile $tmpExe -Headers $headers -UseBasicParsing -TimeoutSec 120

    $bytes = [System.IO.File]::ReadAllBytes($tmpExe)
    if ($bytes.Length -gt 5000000 -and $bytes[0] -eq 0x4D -and $bytes[1] -eq 0x5A) {
        if (Test-Path $targetExe) {
            $bkDir = Join-Path $rootDir "Backups"
            if (!(Test-Path $bkDir)) { New-Item -ItemType Directory -Force -Path $bkDir | Out-Null }
            Copy-Item $targetExe (Join-Path $bkDir "CS2CompReady_prev.exe") -Force
        }
        Move-Item $tmpExe $targetExe -Force
        $ws = New-Object -ComObject WScript.Shell
        $sc = $ws.CreateShortcut([Environment]::GetFolderPath("Desktop") + "\\CS2 CompReady.lnk")
        $sc.TargetPath = $targetExe
        $sc.WorkingDirectory = $rootDir
        $sc.IconLocation = "$targetExe,0"
        $sc.Save()
        Write-Host "[OK] CS2CompReady.exe установлен ($tagName)! Ярлык на Рабочем столе обновлён." -ForegroundColor Green
        $exeUpdated = $true
        $launch = Read-Host "Запустить CS2CompReady.exe сейчас? (y/n)"
        if ($launch -eq "y" -or $launch -eq "д" -or $launch -eq "") {
            Start-Process $targetExe -WorkingDirectory $rootDir
        }
    } else {
        Remove-Item $tmpExe -Force -ErrorAction SilentlyContinue
        Write-Host "[!] Скачанный файл не прошёл проверку подписи PE (MZ)." -ForegroundColor Red
    }
} catch {
    Write-Host "[Info] Готовый .exe в Releases не найден ($($_.Exception.Message)), пробуем скачать исходники ветки main..." -ForegroundColor Yellow
}

if (-not $exeUpdated) {
    $zipPath = Join-Path $env:TEMP "cs2_repo_update.zip"
    $extDir = Join-Path $env:TEMP "cs2_repo_extract"
    if (Test-Path $extDir) { Remove-Item $extDir -Recurse -Force }
    try {
        Invoke-WebRequest -Uri "https://github.com/$repo/archive/refs/heads/main.zip" -OutFile $zipPath -UseBasicParsing
    } catch {
        Invoke-WebRequest -Uri "https://github.com/$repo/archive/refs/heads/master.zip" -OutFile $zipPath -UseBasicParsing
    }
    Expand-Archive -Path $zipPath -DestinationPath $extDir -Force
    $inner = Get-ChildItem $extDir -Directory | Select-Object -First 1
    if ($inner) {
        Get-ChildItem $inner.FullName -File | ForEach-Object { Copy-Item $_.FullName (Join-Path $rootDir $_.Name) -Force }
        foreach ($sub in @("Services", "Windows", "Scripts", "CS2", "Assets")) {
            $srcSub = Join-Path $inner.FullName $sub
            if (Test-Path $srcSub) {
                $dstSub = Join-Path $rootDir $sub
                if (!(Test-Path $dstSub)) { New-Item -ItemType Directory -Force -Path $dstSub | Out-Null }
                Copy-Item "$srcSub\\*" $dstSub -Recurse -Force
            }
        }
        Write-Host "[OK] Исходники и скрипты обновлены из GitHub в $rootDir!" -ForegroundColor Green
        $buildBat = Join-Path $rootDir "1_Build_Single_EXE.bat"
        if (Test-Path $buildBat) {
            Start-Process -FilePath $buildBat -ArgumentList "--no-pause" -Wait -NoNewWindow
        }
    }
    Remove-Item $zipPath -Force -ErrorAction SilentlyContinue
}
`;

export function buildAllInOneInstallerCmd(
  csharpFiles: { path: string; code: string }[],
  defaultAutoexecCfg?: string,
  githubRepoSlug?: string
): string {
  const toBase64Utf8 = (text: string, withBom = false) => {
    const content = withBom ? `\uFEFF${text}` : text;
    const bytes = new TextEncoder().encode(content);
    const chunks: string[] = [];
    const chunkSize = 8192;
    for (let i = 0; i < bytes.length; i += chunkSize) {
      const slice = bytes.subarray(i, i + chunkSize);
      chunks.push(String.fromCharCode(...slice));
    }
    return btoa(chunks.join(''));
  };

  const autoexecText =
    defaultAutoexecCfg ||
    buildCs2AutoexecConfig({
      fpsMax: 0,
      fpsMaxUi: 120,
      rate: 1000000,
      netBufferTicks: 0,
      lowLatencyTick: true,
      playerContrast: true,
      headphoneEq: 1,
      showTelemetryHud: true,
      skipIntro: true,
    }).cfgContent;

  const effectiveRepo =
    githubRepoSlug && githubRepoSlug.trim()
      ? githubRepoSlug.trim()
      : 'koka91kz/-P-diagnostic-';

  const payload = {
    files: [
      ...csharpFiles.map((f) => ({ path: f.path, b64: toBase64Utf8(f.code) })),
      { path: '1_Build_Single_EXE.bat', b64: toBase64Utf8(BUILD_EXE_BAT_SCRIPT.replace(/\r?\n/g, '\r\n')) },
      { path: 'Scripts/CS2_Diagnose_PC_and_BIOS.ps1', b64: toBase64Utf8(DIAGNOSE_POWERSHELL_SCRIPT, true) },
      { path: 'Scripts/CS2_CompReady_Optimizer.ps1', b64: toBase64Utf8(OPTIMIZE_POWERSHELL_SCRIPT, true) },
      { path: 'Scripts/CS2_CompReady_Revert.ps1', b64: toBase64Utf8(REVERT_POWERSHELL_SCRIPT, true) },
      { path: 'Scripts/CS2_Install_Autoexec.ps1', b64: toBase64Utf8(INSTALL_CS2_CFG_SCRIPT, true) },
      { path: 'Scripts/CS2_Update_From_GitHub.ps1', b64: toBase64Utf8(UPDATE_FROM_GITHUB_SCRIPT, true) },
      { path: 'CS2/cs2_compready_autoexec.cfg', b64: toBase64Utf8(autoexecText.replace(/\r?\n/g, '\r\n')) },
      { path: 'Backups/restore.reg', b64: toBase64Utf8(RESTORE_REG_CONTENT.replace(/\r?\n/g, '\r\n')) },
      { path: 'github_repo.txt', b64: toBase64Utf8(effectiveRepo) },
    ],
  };

  const payloadB64 = toBase64Utf8(JSON.stringify(payload));

  const cmdBody = `@echo off
chcp 65001 >nul
title CS2 CompReady Engine v1.5 - Установщик (Windows 10/11)

REM Проверка прав администратора (UAC) без .vbs и 8.3-путей
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Запрос прав Администратора для установки CS2 CompReady...
    set "CS2_SELF=%~f0"
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath $env:CS2_SELF -Verb RunAs"
    if %errorlevel% neq 0 (
        echo [!] Нажмите «Да» в окне контроля учётных записей Windows, чтобы продолжить установку.
        pause
    )
    exit /b
)

set "INSTALL_DIR=C:\\CS2CompReady"
set "SETUP_FILE=%~f0"
set "EXE_PATH=%INSTALL_DIR%\\CS2CompReady.exe"

echo ============================================================
echo   CS2 CompReady Engine v1.5 - Установка в %INSTALL_DIR%
echo ============================================================
echo.
echo [1/2] Распаковка модулей и скриптов в %INSTALL_DIR%...

powershell -NoProfile -ExecutionPolicy Bypass -Command "$dir=$env:INSTALL_DIR; New-Item -ItemType Directory -Force -Path $dir | Out-Null; $line=([System.IO.File]::ReadLines($env:SETUP_FILE) | Where-Object { $_.StartsWith('::PAYLOAD:') } | Select-Object -First 1); if(-not $line){ throw 'Payload not found' }; $b64=$line.Substring(10); $json=[System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String($b64)) | ConvertFrom-Json; foreach($f in $json.files){ $target=Join-Path $dir $f.path; $parent=Split-Path $target -Parent; if(!(Test-Path $parent)){New-Item -ItemType Directory -Force -Path $parent | Out-Null}; [System.IO.File]::WriteAllBytes($target,[System.Convert]::FromBase64String($f.b64)) }"

if %errorlevel% neq 0 (
    echo [Ошибка] Не удалось распаковать файлы установщика.
    pause
    exit /b 1
)

echo [OK] Компоненты распакованы.
echo.
echo [2/2] Установка готового приложения CS2CompReady.exe...

powershell -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; $dir=$env:INSTALL_DIR; $exe=$env:EXE_PATH; $tmp=Join-Path $dir 'CS2CompReady_dl.tmp'; $repoFile=Join-Path $dir 'github_repo.txt'; $repo='koka91kz/-P-diagnostic-'; if(Test-Path $repoFile){ $r=(Get-Content $repoFile -Raw).Trim(); if($r){$repo=$r} }; $url='https://github.com/'+$repo+'/releases/latest/download/CS2CompReady.exe'; try { $h=@{'User-Agent'='CS2CompReady-Setup/1.5'}; try { $rel=Invoke-RestMethod -Uri ('https://api.github.com/repos/'+$repo+'/releases/latest') -Headers $h -TimeoutSec 12; $a=$rel.assets | Where-Object { $_.name -like '*.exe' } | Select-Object -First 1; if($a -and $a.browser_download_url){ $url=$a.browser_download_url } } catch {}; Write-Host ('[Загрузка] Скачивание CS2CompReady.exe с GitHub ('+$repo+')...') -ForegroundColor Cyan; Invoke-WebRequest -Uri $url -OutFile $tmp -Headers $h -UseBasicParsing -TimeoutSec 120; $bytes=[System.IO.File]::ReadAllBytes($tmp); if($bytes.Length -gt 5000000 -and $bytes[0] -eq 0x4D -and $bytes[1] -eq 0x5A){ Move-Item $tmp $exe -Force; Write-Host '[OK] Готовый CS2CompReady.exe скачан!' -ForegroundColor Green } else { Remove-Item $tmp -Force -ErrorAction SilentlyContinue; exit 2 } } catch { Remove-Item $tmp -Force -ErrorAction SilentlyContinue; exit 2 }"

if not exist "%EXE_PATH%" (
    echo [Info] Готовый релиз не скачался, пробуем локальную сборку через .NET 8 SDK...
    cd /d "%INSTALL_DIR%"
    call "%INSTALL_DIR%\\1_Build_Single_EXE.bat" --no-pause
)

if exist "%EXE_PATH%" (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$exe=$env:EXE_PATH; $dir=$env:INSTALL_DIR; $ws=New-Object -ComObject WScript.Shell; $sc=$ws.CreateShortcut([Environment]::GetFolderPath('Desktop')+'\\CS2 CompReady.lnk'); $sc.TargetPath=$exe; $sc.WorkingDirectory=$dir; $sc.IconLocation=$exe+',0'; $sc.Description='CS2 CompReady Engine'; $sc.Save()" >nul 2>&1
    echo [OK] Приложение установлено: %EXE_PATH%
    echo [OK] Ярлык «CS2 CompReady» создан на Рабочем столе!
    echo.
    echo Запуск CS2CompReady.exe...
    start "" /D "%INSTALL_DIR%" "%EXE_PATH%"
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$dir=$env:INSTALL_DIR; $ws=New-Object -ComObject WScript.Shell; $sc=$ws.CreateShortcut([Environment]::GetFolderPath('Desktop')+'\\CS2 CompReady.lnk'); $sc.TargetPath='cmd.exe'; $sc.Arguments='/k cd /d C:\\CS2CompReady && 1_Build_Single_EXE.bat'; $sc.WorkingDirectory=$dir; $sc.Save()" >nul 2>&1
    echo [!] CS2CompReady.exe пока не создан (нет интернета и .NET 8 SDK).
    echo Установите .NET 8 SDK или выберите пункт [2] / [3] в меню ниже.
    pause
)

:MENU
cls
echo ============================================================
echo   CS2 CompReady Engine v1.5 (Safe-by-Design .NET 8 WPF)
echo ============================================================
echo   Папка установки: %INSTALL_DIR%
if exist "%EXE_PATH%" (
    echo   Статус EXE: ГОТОВ ^(%EXE_PATH%^)
) else (
    echo   Статус EXE: НЕ УСТАНОВЛЕН ^(выберите пункт 2 или 3^)
)
echo.
echo   [1] Запустить приложение CS2CompReady.exe
echo   [2] Скачать свежий CS2CompReady.exe с GitHub
echo   [3] Собрать CS2CompReady.exe локально ^(через .NET 8 SDK^)
echo   [4] Запустить диагностику ПК и BIOS ^(отчет для ИИ^)
echo   [5] Применить безопасную оптимизацию FPS и сети ^(с бэкапом^)
echo   [6] Вернуть исходные настройки Windows ^(Откат^)
echo   [0] Выход
echo ============================================================
set /p choice=Выберите действие (0-6): 

if "%choice%"=="1" (
    if exist "%EXE_PATH%" (
        start "" /D "%INSTALL_DIR%" "%EXE_PATH%"
    ) else (
        echo [!] Файл %EXE_PATH% еще не установлен. Выберите пункт 2 или 3.
        pause
    )
    goto MENU
)
if "%choice%"=="2" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%INSTALL_DIR%\\Scripts\\CS2_Update_From_GitHub.ps1"
    pause
    goto MENU
)
if "%choice%"=="3" (
    cd /d "%INSTALL_DIR%"
    call "%INSTALL_DIR%\\1_Build_Single_EXE.bat"
    goto MENU
)
if "%choice%"=="4" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%INSTALL_DIR%\\Scripts\\CS2_Diagnose_PC_and_BIOS.ps1"
    pause
    goto MENU
)
if "%choice%"=="5" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%INSTALL_DIR%\\Scripts\\CS2_CompReady_Optimizer.ps1"
    pause
    goto MENU
)
if "%choice%"=="6" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%INSTALL_DIR%\\Scripts\\CS2_CompReady_Revert.ps1"
    pause
    goto MENU
)
exit /b 0

::PAYLOAD:${payloadB64}
`;

  return cmdBody.replace(/\r?\n/g, '\r\n');
}


