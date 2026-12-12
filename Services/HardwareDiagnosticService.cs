using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class HardwareSpecsResult
    {
        public string Cpu { get; set; } = "Не определен";
        public int CpuCores { get; set; }
        public int LogicalProcessors { get; set; }
        public string Gpu { get; set; } = "Не определен";
        public string SecondaryGpuWarning { get; set; } = "";
        public List<string> AllGpus { get; set; } = new();
        public bool HasBasicMicrosoftAdapter { get; set; }
        public string Vram { get; set; } = "Не определено";
        public string GpuDriverVersion { get; set; } = "N/A";
        public int RamTotalGb { get; set; }
        public double RamFreeGb { get; set; }
        public int RamSpeedMhz { get; set; }
        public string NetworkType { get; set; } = "Ethernet";
        public string NetworkAdapterName { get; set; } = "Не определен";
        public string ActivePowerSchemeGuid { get; set; } = "";
        public string ActivePowerSchemeName { get; set; } = "Сбалансированная";
        public bool IsUltimatePowerActive { get; set; }
        public bool IsNetworkThrottled { get; set; } = true;
        public int BackgroundProcessCount { get; set; }
        public string Motherboard { get; set; } = "Не определена";
        public string BiosVersion { get; set; } = "N/A";
        public bool GameDvrEnabled { get; set; }
        public bool GameModeEnabled { get; set; }
        public bool HagsEnabled { get; set; }
        public bool VbsHvciEnabled { get; set; }
        public bool IsWin32PriorityBoosted { get; set; }
        public bool IsMmcssOptimized { get; set; }
        public bool IsTcpNoDelayActive { get; set; }
        public bool IsTurboBoostActive =>
            IsUltimatePowerActive && !IsNetworkThrottled && !GameDvrEnabled &&
            GameModeEnabled && HagsEnabled && IsWin32PriorityBoosted && IsMmcssOptimized;
        public int SystemDriveFreeGb { get; set; }
        public bool HasBattery { get; set; }
        public bool IsPluggedIn { get; set; } = true;
        public int BatteryPercent { get; set; } = 100;
        public int[] ChassisTypesRaw { get; set; } = Array.Empty<int>();
        public bool IsLaptop { get; set; }
        public string DeviceModeLabel => IsLaptop ? "Режим: Ноутбук" : "Режим: Стационарный ПК";
        public bool IsAmdGpu { get; set; }
        public bool IsNvidiaGpu { get; set; }
        public bool IsAmdUlpsEnabled { get; set; }
        public bool XmpNeedsAttentionDesktop =>
            !IsLaptop && RamSpeedMhz > 0 && (RamSpeedMhz == 2133 || RamSpeedMhz == 2400 || RamSpeedMhz == 2666 || RamSpeedMhz == 4800);
        public int VramGb { get; set; }
        public int RamChannelCount { get; set; }
        public string RamChannelMode => RamChannelCount >= 2
            ? $"Dual-Channel ({RamChannelCount} планки)"
            : RamChannelCount == 1
                ? "Single-Channel (1 планка)"
                : "Не определено";
        public double? CpuTempCelsius { get; set; }
        public int ProcessorMaxThrottlePercent { get; set; } = 100;
        public string CurrentDnsPreset { get; set; } = "Авто (DHCP)";
        public bool IsMouseAccelerationDisabled { get; set; }
        public bool IsCs2HighPerfGpuSet { get; set; }
        public bool IsCs2FsoDisabled { get; set; }
        public bool? SecureBootEnabled { get; set; }
        public bool? TpmEnabled { get; set; }
        public int ScreenRefreshRateHz { get; set; } = 60;
        public string CurrentResolution { get; set; } = "1920x1080";
    }

    public class HardwareDiagnosticService
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private struct DEVMODE
        {
            private const int CCHDEVICENAME = 32;
            private const int CCHFORMNAME = 32;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHDEVICENAME)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHFORMNAME)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        private static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        public Task<HardwareSpecsResult> GetHardwareSpecsAsync()
        {
            return Task.Run(() =>
            {
                var result = new HardwareSpecsResult();

                // 1. CPU
                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
                    using var results = searcher.Get();
                    foreach (ManagementBaseObject obj in results)
                    using (obj)
                    {
                        result.Cpu = obj["Name"]?.ToString()?.Trim() ?? "Unknown CPU";
                        result.CpuCores = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                        result.LogicalProcessors = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                        break;
                    }
                }
                catch { }

                // 2. GPU: сканируем ВСЕ видеоадаптеры (важно для ноутбуков Optimus Intel + NVIDIA/AMD)
                var discreteCandidates = new List<(string Name, string Driver, long VramBytes)>();
                var integratedCandidates = new List<(string Name, string Driver, long VramBytes)>();
                string? basicName = null;
                string basicDriver = "N/A";

                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController");
                    using var results = searcher.Get();
                    foreach (ManagementBaseObject obj in results)
                    using (obj)
                    {
                        var name = obj["Name"]?.ToString()?.Trim();
                        if (string.IsNullOrEmpty(name)) continue;

                        string drv = obj["DriverVersion"]?.ToString() ?? "N/A";
                        long adapterRam = 0;
                        try { if (obj["AdapterRAM"] != null) adapterRam = Convert.ToInt64(obj["AdapterRAM"]); } catch { }

                        bool isBasicMicrosoft = name.Contains("Basic Display Adapter", StringComparison.OrdinalIgnoreCase)
                                             || name.Contains("Базовый видеоадаптер", StringComparison.OrdinalIgnoreCase);

                        if (isBasicMicrosoft)
                        {
                            result.HasBasicMicrosoftAdapter = true;
                            basicName ??= name;
                            basicDriver = drv;
                            result.AllGpus.Add($"{name} (нужен драйвер!)");
                            continue;
                        }

                        result.AllGpus.Add(name);
                        bool isDiscrete = name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
                                       || name.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
                                       || name.Contains("RTX", StringComparison.OrdinalIgnoreCase)
                                       || name.Contains("GTX", StringComparison.OrdinalIgnoreCase)
                                       || (name.Contains("Radeon", StringComparison.OrdinalIgnoreCase) && !name.Contains("Vega", StringComparison.OrdinalIgnoreCase) && !name.Contains("Graphics", StringComparison.OrdinalIgnoreCase))
                                       || name.Contains("Radeon RX", StringComparison.OrdinalIgnoreCase);

                        if (isDiscrete)
                            discreteCandidates.Add((name, drv, adapterRam));
                        else
                            integratedCandidates.Add((name, drv, adapterRam));
                    }
                }
                catch { }

                long regVram = GetExactGpuVramBytes();
                if (discreteCandidates.Count > 0)
                {
                    var main = discreteCandidates[0];
                    long vram = regVram > 0 ? regVram : main.VramBytes;
                    result.Gpu = integratedCandidates.Count > 0
                        ? $"{main.Name} (+ {integratedCandidates[0].Name})"
                        : main.Name;
                    result.GpuDriverVersion = main.Driver;
                    if (vram > 0)
                    {
                        result.VramGb = Math.Max(1, (int)Math.Round(vram / (1024.0 * 1024.0 * 1024.0)));
                        result.Vram = $"{result.VramGb} GB";
                    }
                }
                else if (integratedCandidates.Count > 0)
                {
                    var main = integratedCandidates[0];
                    long vram = main.VramBytes > 0 ? main.VramBytes : regVram;
                    result.Gpu = main.Name;
                    result.GpuDriverVersion = main.Driver;
                    if (vram > 0)
                    {
                        result.VramGb = Math.Max(1, (int)Math.Round(vram / (1024.0 * 1024.0 * 1024.0)));
                        result.Vram = $"{result.VramGb} GB";
                    }

                    if (result.HasBasicMicrosoftAdapter && !string.IsNullOrEmpty(basicName))
                    {
                        result.SecondaryGpuWarning = $"⚠ Обнаружен «{basicName}» (скорее всего дискретная NVIDIA/AMD без драйвера)! CS2 сейчас работает на встроенной графике.";
                    }
                }
                else if (!string.IsNullOrEmpty(basicName))
                {
                    result.Gpu = basicName + " (нужен драйвер GPU!)";
                    result.GpuDriverVersion = basicDriver;
                }

                // 3. RAM
                var memStatus = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(memStatus))
                {
                    result.RamTotalGb = (int)Math.Round(memStatus.ullTotalPhys / (1024.0 * 1024.0 * 1024.0));
                    result.RamFreeGb = memStatus.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                }
                try
                {
                    using var searcherRam = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory");
                    using var ramResults = searcherRam.Get();
                    int sticks = 0;
                    foreach (ManagementBaseObject obj in ramResults)
                    using (obj)
                    {
                        sticks++;
                        int speed = Convert.ToInt32(obj["ConfiguredClockSpeed"] ?? obj["Speed"] ?? 0);
                        if (speed > result.RamSpeedMhz) result.RamSpeedMhz = speed;
                    }
                    result.RamChannelCount = sticks;
                }
                catch { }

                // 4. Плата и BIOS
                try
                {
                    using var boardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
                    using var boardResults = boardSearcher.Get();
                    foreach (ManagementBaseObject obj in boardResults)
                    using (obj)
                    {
                        result.Motherboard = $"{obj["Manufacturer"]} {obj["Product"]}".Trim();
                        break;
                    }
                    using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
                    using var biosResults = biosSearcher.Get();
                    foreach (ManagementBaseObject obj in biosResults)
                    using (obj)
                    {
                        result.BiosVersion = obj["SMBIOSBIOSVersion"]?.ToString() ?? "N/A";
                        break;
                    }
                }
                catch { }

                // 5. GameDVR / GameMode / HAGS / VBS / C: Free Space / Батарея ноутбука
                try
                {
                    using var dvrKey = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore");
                    result.GameDvrEnabled = Convert.ToInt32(dvrKey?.GetValue("GameDVR_Enabled") ?? 1) != 0;

                    using var gmKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar");
                    result.GameModeEnabled = Convert.ToInt32(gmKey?.GetValue("AutoGameModeEnabled") ?? 1) == 1;

                    using var hagsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
                    result.HagsEnabled = Convert.ToInt32(hagsKey?.GetValue("HwSchMode") ?? 0) == 2;

                    using var hvciKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity");
                    result.VbsHvciEnabled = Convert.ToInt32(hvciKey?.GetValue("Enabled") ?? 0) == 1;

                    var sysDrive = new DriveInfo("C");
                    if (sysDrive.IsReady)
                        result.SystemDriveFreeGb = (int)(sysDrive.AvailableFreeSpace / (1024L * 1024L * 1024L));

                    if (GetSystemPowerStatus(out var pwr))
                    {
                        result.HasBattery = pwr.BatteryFlag != 128 && pwr.BatteryFlag != 255;
                        result.IsPluggedIn = pwr.ACLineStatus == 1 || !result.HasBattery;
                        result.BatteryPercent = pwr.BatteryLifePercent <= 100 ? pwr.BatteryLifePercent : 100;
                    }

                    // Авто-определение ПК / Ноутбук через WMI Win32_SystemEnclosure -> ChassisTypes
                    var (chassisRaw, chassisIsLaptop) = DetectChassisMode();
                    result.ChassisTypesRaw = chassisRaw;
                    result.IsLaptop = chassisRaw.Length > 0 ? chassisIsLaptop : result.HasBattery;

                    string gpuUpper = (result.Gpu ?? "").ToUpperInvariant();
                    result.IsNvidiaGpu = gpuUpper.Contains("NVIDIA") || gpuUpper.Contains("GEFORCE") || gpuUpper.Contains("RTX") || gpuUpper.Contains("GTX");
                    result.IsAmdGpu = gpuUpper.Contains("AMD") || gpuUpper.Contains("RADEON");
                    result.IsAmdUlpsEnabled = CheckAmdUlpsEnabled();

                    using var sbKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
                    var sbVal = sbKey?.GetValue("UEFISecureBootEnabled");
                    if (sbVal != null) result.SecureBootEnabled = Convert.ToInt32(sbVal) == 1;

                    // Дополнительная прямая проверка через Confirm-SecureBootUEFI
                    try
                    {
                        using var sbPs = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"try { Confirm-SecureBootUEFI } catch { '' }\"")
                        {
                            RedirectStandardOutput = true,
                            CreateNoWindow = true,
                            UseShellExecute = false
                        });
                        string sbOut = sbPs?.StandardOutput.ReadToEnd()?.Trim() ?? "";
                        sbPs?.WaitForExit(1500);
                        if (sbOut.Equals("True", StringComparison.OrdinalIgnoreCase)) result.SecureBootEnabled = true;
                        else if (sbOut.Equals("False", StringComparison.OrdinalIgnoreCase)) result.SecureBootEnabled = false;
                    }
                    catch { }

                    var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
                    if (EnumDisplaySettings(null, -1, ref dm))
                    {
                        if (dm.dmDisplayFrequency >= 30 && dm.dmDisplayFrequency <= 1000)
                            result.ScreenRefreshRateHz = dm.dmDisplayFrequency;
                        if (dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
                            result.CurrentResolution = $"{dm.dmPelsWidth}x{dm.dmPelsHeight}";
                    }
                }
                catch { }

                try
                {
                    using var tpmSearcher = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftTpm", "SELECT IsActivated_InitialValue, IsEnabled_InitialValue, SpecVersion FROM Win32_Tpm");
                    using var tpmResults = tpmSearcher.Get();
                    foreach (ManagementBaseObject obj in tpmResults)
                    using (obj)
                    {
                        bool act = Convert.ToBoolean(obj["IsActivated_InitialValue"] ?? false);
                        bool ena = Convert.ToBoolean(obj["IsEnabled_InitialValue"] ?? false);
                        string spec = obj["SpecVersion"]?.ToString() ?? "";
                        bool isV2 = string.IsNullOrWhiteSpace(spec) || spec.StartsWith("2.", StringComparison.OrdinalIgnoreCase);
                        result.TpmEnabled = act && ena && isV2;
                        break;
                    }
                }
                catch { }

                // Температура CPU/платы (ACPI ThermalZone, если поддерживается прошивкой)
                try
                {
                    using var thermSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                    using var thermResults = thermSearcher.Get();
                    double maxC = 0;
                    foreach (ManagementBaseObject obj in thermResults)
                    using (obj)
                    {
                        double raw = Convert.ToDouble(obj["CurrentTemperature"] ?? 0);
                        double c = (raw / 10.0) - 273.15;
                        if (c > 15 && c < 125 && c > maxC) maxC = c;
                    }
                    if (maxC > 0) result.CpuTempCelsius = Math.Round(maxC, 1);
                }
                catch { }

                // 6. Сеть и активный DNS
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        result.NetworkAdapterName = ni.Description;
                        result.NetworkType = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet";
                        try
                        {
                            var dnsList = ni.GetIPProperties().DnsAddresses.Select(d => d.ToString()).ToList();
                            if (dnsList.Any(d => d == "1.1.1.1" || d == "1.0.0.1"))
                                result.CurrentDnsPreset = "Cloudflare (1.1.1.1)";
                            else if (dnsList.Any(d => d == "8.8.8.8" || d == "8.8.4.4"))
                                result.CurrentDnsPreset = "Google (8.8.8.8)";
                            else
                                result.CurrentDnsPreset = "Авто (DHCP)";
                        }
                        catch { }
                        break;
                    }
                }

                // 7. Схема питания (UTF-8), NetworkThrottlingIndex, Win32PrioritySeparation, MMCSS и TCPNoDelay
                ReadActivePowerScheme(result);
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile"))
                {
                    var val = key?.GetValue("NetworkThrottlingIndex");
                    result.IsNetworkThrottled = val == null || unchecked((uint)Convert.ToInt32(val)) != 0xffffffff;
                    int sysResp = Convert.ToInt32(key?.GetValue("SystemResponsiveness") ?? 20);

                    using var gamesKey = key?.OpenSubKey(@"Tasks\Games");
                    int gpuPrio = Convert.ToInt32(gamesKey?.GetValue("GPU Priority") ?? 0);
                    int prio = Convert.ToInt32(gamesKey?.GetValue("Priority") ?? 0);
                    result.IsMmcssOptimized = sysResp == 0 && gpuPrio >= 8 && prio >= 6;
                }

                try
                {
                    using var prioKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\PriorityControl");
                    int prioSep = Convert.ToInt32(prioKey?.GetValue("Win32PrioritySeparation") ?? 2);
                    result.IsWin32PriorityBoosted = prioSep == 38 || prioSep == 40 || prioSep == 42;
                }
                catch { }

                try
                {
                    using var ifacesKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces");
                    if (ifacesKey != null)
                    {
                        foreach (var subName in ifacesKey.GetSubKeyNames())
                        {
                            using var sub = ifacesKey.OpenSubKey(subName);
                            if (sub == null) continue;
                            int noDelay = Convert.ToInt32(sub.GetValue("TCPNoDelay") ?? 0);
                            int ackFreq = Convert.ToInt32(sub.GetValue("TcpAckFrequency") ?? 0);
                            if (noDelay == 1 && ackFreq == 1)
                            {
                                result.IsTcpNoDelayActive = true;
                                break;
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    using var mouseKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse");
                    string ms = mouseKey?.GetValue("MouseSpeed")?.ToString() ?? "1";
                    result.IsMouseAccelerationDisabled = ms == "0";
                }
                catch { }

                try
                {
                    string? cs2Exe = new Cs2ConfigService().DetectCs2ExePath();
                    if (!string.IsNullOrWhiteSpace(cs2Exe))
                    {
                        using var gpuPrefKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                        string? gVal = gpuPrefKey?.GetValue(cs2Exe)?.ToString();
                        result.IsCs2HighPerfGpuSet = gVal != null && gVal.Contains("GpuPreference=2", StringComparison.OrdinalIgnoreCase);

                        using var fsoKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
                        string? fVal = fsoKey?.GetValue(cs2Exe)?.ToString();
                        result.IsCs2FsoDisabled = fVal != null && fVal.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase);
                    }
                }
                catch { }

                result.ProcessorMaxThrottlePercent = ReadProcessorMaxThrottlePercent();
                result.BackgroundProcessCount = Process.GetProcesses().Length;
                return result;
            });
        }

        private static int ReadProcessorMaxThrottlePercent()
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("powercfg.exe", "/query SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                string outTxt = p?.StandardOutput.ReadToEnd() ?? "";
                p?.WaitForExit(1500);
                var matches = System.Text.RegularExpressions.Regex.Matches(outTxt, @"0x([0-9a-fA-F]{8})");
                if (matches.Count > 0)
                {
                    return Convert.ToInt32(matches[^1].Groups[1].Value, 16);
                }
            }
            catch { }
            return 100;
        }

        public int CalculateReadinessScore(HardwareSpecsResult specs, NetworkJitterResult? net)
        {
            int score = 100;
            // Программно исправляемые параметры (повышаются кнопкой «🚀 БУСТ ПК»):
            if (!specs.IsUltimatePowerActive) score -= 12;
            if (specs.IsNetworkThrottled) score -= 10;
            if (specs.GameDvrEnabled) score -= 6;
            if (!specs.GameModeEnabled) score -= 4;
            if (!specs.HagsEnabled) score -= 4;
            if (!specs.IsWin32PriorityBoosted) score -= 5;
            if (!specs.IsMmcssOptimized) score -= 5;
            if (!specs.IsTcpNoDelayActive) score -= 4;
            if (specs.RamFreeGb > 0 && specs.RamFreeGb < 4.0) score -= 6;

            // Физические / аппаратные факторы (честно отображаются без накрутки):
            if (specs.NetworkType == "Wi-Fi") score -= 8;
            if (specs.VbsHvciEnabled) score -= 5;
            if (specs.SystemDriveFreeGb > 0 && specs.SystemDriveFreeGb < 25) score -= 4;
            if (specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase) || specs.HasBasicMicrosoftAdapter) score -= 18;
            if (specs.HasBattery && !specs.IsPluggedIn) score -= 12;
            if (net != null)
            {
                if (net.Jitter > 2.5) score -= 6;
                if (net.PacketLossPercent > 0) score -= 10;
            }
            return Math.Clamp(score, 15, 100);
        }

        public int CalculatePredictedBoostScore(HardwareSpecsResult specs, NetworkJitterResult? net)
        {
            var simulatedBoosted = new HardwareSpecsResult
            {
                Cpu = specs.Cpu,
                Gpu = specs.Gpu,
                HasBasicMicrosoftAdapter = specs.HasBasicMicrosoftAdapter,
                NetworkType = specs.NetworkType,
                HasBattery = specs.HasBattery,
                IsPluggedIn = specs.IsPluggedIn,
                VbsHvciEnabled = specs.VbsHvciEnabled,
                SystemDriveFreeGb = specs.SystemDriveFreeGb,
                VramGb = specs.VramGb,
                SecureBootEnabled = specs.SecureBootEnabled,
                TpmEnabled = specs.TpmEnabled,
                ScreenRefreshRateHz = specs.ScreenRefreshRateHz,
                RamFreeGb = Math.Max(specs.RamFreeGb, 4.5),
                IsUltimatePowerActive = true,
                IsNetworkThrottled = false,
                GameDvrEnabled = false,
                GameModeEnabled = true,
                HagsEnabled = true,
                IsWin32PriorityBoosted = true,
                IsMmcssOptimized = true,
                IsTcpNoDelayActive = true
            };
            return CalculateReadinessScore(simulatedBoosted, net);
        }

        public List<string> GetReadinessBottlenecks(HardwareSpecsResult specs, NetworkJitterResult? net)
        {
            var issues = new List<string>();
            if (specs.HasBasicMicrosoftAdapter || specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase))
                issues.Add("[Железо] Дискретная GPU без драйвера / Базовый видеоадаптер (-18%) — установите драйвер NVIDIA/AMD");
            bool hasIntegrated = specs.AllGpus.Any(g => g.Contains("Intel", StringComparison.OrdinalIgnoreCase) || g.Contains("Vega", StringComparison.OrdinalIgnoreCase) || g.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase));
            bool hasDiscrete = specs.AllGpus.Any(g => g.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || g.Contains("GeForce", StringComparison.OrdinalIgnoreCase) || g.Contains("RTX", StringComparison.OrdinalIgnoreCase) || g.Contains("GTX", StringComparison.OrdinalIgnoreCase) || g.Contains("Radeon RX", StringComparison.OrdinalIgnoreCase));
            if (hasIntegrated && hasDiscrete && specs.Gpu.Contains("Intel", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add("[Графика] Система использует встроенную графику (iGPU) в качестве основной при наличии дискретной видеокарты — убедитесь, что монитор подключен в дискретную GPU");
            }
            if (specs.XmpNeedsAttentionDesktop)
                issues.Add($"[BIOS XMP/EXPO] Частота ОЗУ на ПК: {specs.RamSpeedMhz} MHz (базовый профиль JEDEC) — включите XMP/EXPO в BIOS");
            if (specs.IsAmdGpu && specs.IsAmdUlpsEnabled)
                issues.Add("[GPU AMD] Активен энергосберегающий режим ULPS (EnableUlps=1) — отключается кнопкой «Забустить CS2»");
            if (specs.HasBattery && !specs.IsPluggedIn)
                issues.Add($"[Питание] Ноутбук работает от батареи {specs.BatteryPercent}% (-12%) — подключите зарядку");
            if (!specs.IsUltimatePowerActive)
                issues.Add("[Буст ПК] Схема питания не на максимуме (-12%) — исправляется оптимизацией ПК");
            if (specs.IsNetworkThrottled)
                issues.Add("[Буст ПК] Включён NetworkThrottling Windows (-10%) — отключается оптимизацией ПК");
            if (specs.GameDvrEnabled)
                issues.Add("[Буст ПК] Включена фоновая запись GameDVR (-6%) — отключается оптимизацией ПК");
            if (!specs.IsWin32PriorityBoosted)
                issues.Add("[Буст ПК] Приоритет Win32PrioritySeparation не оптимизирован (-5%) — выставляется 0x26");
            if (!specs.IsMmcssOptimized)
                issues.Add("[Буст ПК] Планировщик MMCSS Games не настроен (-5%) — выставляется GPU 8 / Priority 6");
            if (!specs.IsTcpNoDelayActive)
                issues.Add("[Буст ПК] TCPNoDelay / TcpAckFrequency не активны (-4%) — включается в разделе сети");
            if (!specs.GameModeEnabled)
                issues.Add("[Буст ПК] Выключен Игровой режим Windows (-4%)");
            if (!specs.HagsEnabled)
                issues.Add("[Буст ПК] Выключено аппаратное планирование GPU HAGS (-4%)");
            if (specs.RamFreeGb > 0 && specs.RamFreeGb < 4.0)
                issues.Add($"[Буст ПК] Мало свободной ОЗУ ({specs.RamFreeGb:F1} GB) (-6%) — запустите «Чистый старт перед матчем»");
            if (net != null && net.PacketLossPercent > 0)
                issues.Add($"[Сеть/Канал] Потери пакетов в сети {net.PacketLossPercent:F1}% (-10%) — проверьте роутер или подключите кабель");
            if (specs.NetworkType == "Wi-Fi")
                issues.Add("[Сеть/Канал] Подключение по Wi-Fi (-8%) — кабель Ethernet снизит джиттер и потери");
            if (net != null && net.Jitter > 2.5)
                issues.Add($"[Сеть/Канал] Высокий джиттер сети ±{net.Jitter:F1} ms (-6%)");
            if (specs.VbsHvciEnabled)
                issues.Add("[Система] Активна изоляция памяти VBS/HVCI (-5%) — снижает FPS на 3–8%");
            if (specs.SystemDriveFreeGb > 0 && specs.SystemDriveFreeGb < 25)
                issues.Add($"[Диск] Мало места на диске C: ({specs.SystemDriveFreeGb} GB) (-4%)");
            return issues;
        }

        public static (int[] RawTypes, bool IsLaptop) DetectChassisMode()
        {
            var raw = new List<int>();
            bool isLaptop = false;
            int[] laptopChassisCodes = { 8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32 };
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure");
                foreach (var obj in searcher.Get())
                {
                    if (obj["ChassisTypes"] is ushort[] codes)
                    {
                        foreach (var code in codes)
                        {
                            raw.Add(code);
                            if (laptopChassisCodes.Contains(code))
                                isLaptop = true;
                        }
                    }
                    else if (obj["ChassisTypes"] is Array arr)
                    {
                        foreach (var item in arr)
                        {
                            int code = Convert.ToInt32(item);
                            raw.Add(code);
                            if (laptopChassisCodes.Contains(code))
                                isLaptop = true;
                        }
                    }
                }
            }
            catch { }
            return (raw.ToArray(), isLaptop);
        }

        private static bool CheckAmdUlpsEnabled()
        {
            try
            {
                using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (baseKey == null) return false;
                foreach (var sub in baseKey.GetSubKeyNames())
                {
                    if (!sub.StartsWith("0")) continue;
                    using var subKey = baseKey.OpenSubKey(sub);
                    var val = subKey?.GetValue("EnableUlps");
                    if (val != null && Convert.ToInt32(val) == 1)
                        return true;
                }
            }
            catch { }
            return false;
        }

        public static double? ReadCpuTempQuick()
        {
            try
            {
                using var thermSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                using var results = thermSearcher.Get();
                double maxC = 0;
                foreach (ManagementBaseObject obj in results)
                using (obj)
                {
                    double raw = Convert.ToDouble(obj["CurrentTemperature"] ?? 0);
                    double c = (raw / 10.0) - 273.15;
                    if (c > 15 && c < 125 && c > maxC) maxC = c;
                }
                if (maxC > 0) return Math.Round(maxC, 1);
            }
            catch { }
            return null;
        }

        private static long GetExactGpuVramBytes()
        {
            try
            {
                using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (baseKey == null) return 0;
                long maxVram = 0;
                foreach (var sub in baseKey.GetSubKeyNames())
                {
                    if (!sub.StartsWith("0")) continue;
                    using var subKey = baseKey.OpenSubKey(sub);
                    var val = subKey?.GetValue("HardwareInformation.qwMemorySize");
                    long current = 0;
                    if (val is long l && l > 0) current = l;
                    else if (val is byte[] bytes && bytes.Length >= 8) current = BitConverter.ToInt64(bytes, 0);
                    if (current > maxVram) maxVram = current;
                }
                return maxVram;
            }
            catch { }
            return 0;
        }

        private static void ReadActivePowerScheme(HardwareSpecsResult res)
        {
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", "/c chcp 65001 >nul && powercfg.exe /getactivescheme")
                {
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                string output = p?.StandardOutput.ReadToEnd() ?? "";
                p?.WaitForExit(1500);
                res.IsUltimatePowerActive = output.Contains("e9a42b02-d5df-448d-aa00-03f14749eb61", StringComparison.OrdinalIgnoreCase)
                                         || output.Contains("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", StringComparison.OrdinalIgnoreCase);
                int parenStart = output.IndexOf('(');
                int parenEnd = output.IndexOf(')');
                if (parenStart >= 0 && parenEnd > parenStart)
                {
                    res.ActivePowerSchemeName = output.Substring(parenStart + 1, parenEnd - parenStart - 1).Trim();
                }
                var parts = output.Split(' ');
                foreach (var part in parts)
                {
                    if (Guid.TryParse(part, out _)) { res.ActivePowerSchemeGuid = part; break; }
                }
            }
            catch { }
        }
    }
}