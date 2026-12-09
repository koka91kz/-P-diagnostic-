using System;
using System.Diagnostics;
using System.IO;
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
        public int SystemDriveFreeGb { get; set; }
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

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        public Task<HardwareSpecsResult> GetHardwareSpecsAsync()
        {
            return Task.Run(() =>
            {
                var result = new HardwareSpecsResult();

                // 1. CPU
                using (var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                {
                    foreach (var obj in searcher.Get())
                    {
                        result.Cpu = obj["Name"]?.ToString()?.Trim() ?? "Unknown CPU";
                        result.CpuCores = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                        result.LogicalProcessors = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                        break;
                    }
                }

                // 2. GPU + Проверка на Базовый видеоадаптер (Майкрософт)
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController"))
                {
                    string? fallbackName = null;
                    string fallbackDriver = "N/A";
                    foreach (var obj in searcher.Get())
                    {
                        var name = obj["Name"]?.ToString();
                        if (string.IsNullOrEmpty(name)) continue;

                        bool isBasicMicrosoft = name.Contains("Basic", StringComparison.OrdinalIgnoreCase)
                                             || name.Contains("Базовый видеоадаптер", StringComparison.OrdinalIgnoreCase);
                        if (isBasicMicrosoft)
                        {
                            fallbackName ??= name;
                            fallbackDriver = obj["DriverVersion"]?.ToString() ?? fallbackDriver;
                            continue;
                        }

                        result.Gpu = name;
                        result.GpuDriverVersion = obj["DriverVersion"]?.ToString() ?? "N/A";
                        long vramBytes = GetExactGpuVramBytes();
                        if (vramBytes <= 0 && obj["AdapterRAM"] != null)
                        {
                            vramBytes = Convert.ToInt64(obj["AdapterRAM"]);
                        }
                        if (vramBytes > 0)
                        {
                            result.Vram = $"{Math.Round(vramBytes / (1024.0 * 1024.0 * 1024.0))} GB";
                        }
                        break;
                    }

                    if (result.Gpu == "Не определен" && !string.IsNullOrEmpty(fallbackName))
                    {
                        result.Gpu = fallbackName + " (нужен драйвер GPU!)";
                        result.GpuDriverVersion = fallbackDriver;
                    }
                }

                // 3. RAM
                var memStatus = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(memStatus))
                {
                    result.RamTotalGb = (int)Math.Round(memStatus.ullTotalPhys / (1024.0 * 1024.0 * 1024.0));
                    result.RamFreeGb = memStatus.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                }
                using (var searcherRam = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory"))
                {
                    foreach (var obj in searcherRam.Get())
                    {
                        int speed = Convert.ToInt32(obj["ConfiguredClockSpeed"] ?? obj["Speed"] ?? 0);
                        if (speed > result.RamSpeedMhz) result.RamSpeedMhz = speed;
                    }
                }

                // 4. Плата и BIOS
                try
                {
                    using var boardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
                    foreach (var obj in boardSearcher.Get())
                    {
                        result.Motherboard = $"{obj["Manufacturer"]} {obj["Product"]}".Trim();
                        break;
                    }
                    using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
                    foreach (var obj in biosSearcher.Get())
                    {
                        result.BiosVersion = obj["SMBIOSBIOSVersion"]?.ToString() ?? "N/A";
                        break;
                    }
                }
                catch { }

                // 5. GameDVR / GameMode / HAGS / VBS / C: Free Space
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
                }
                catch { }

                // 6. Сеть
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        result.NetworkAdapterName = ni.Description;
                        result.NetworkType = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet";
                        break;
                    }
                }

                // 7. Схема питания (UTF-8) и NetworkThrottlingIndex
                ReadActivePowerScheme(result);
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile"))
                {
                    var val = key?.GetValue("NetworkThrottlingIndex");
                    result.IsNetworkThrottled = val == null || unchecked((uint)Convert.ToInt32(val)) != 0xffffffff;
                }

                result.BackgroundProcessCount = Process.GetProcesses().Length;
                return result;
            });
        }

        public int CalculateReadinessScore(HardwareSpecsResult specs, NetworkJitterResult? net)
        {
            int score = 100;
            if (!specs.IsUltimatePowerActive) score -= 14;
            if (specs.IsNetworkThrottled) score -= 12;
            if (specs.NetworkType == "Wi-Fi") score -= 10;
            if (specs.GameDvrEnabled) score -= 8;
            if (specs.VbsHvciEnabled) score -= 6;
            if (specs.RamFreeGb < 4.0) score -= 8;
            if (specs.SystemDriveFreeGb > 0 && specs.SystemDriveFreeGb < 25) score -= 5;
            if (specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase)) score -= 22;
            if (net != null)
            {
                if (net.Jitter > 2.5) score -= 8;
                if (net.PacketLossPercent > 0) score -= 14;
            }
            return Math.Clamp(score, 15, 100);
        }

        private static long GetExactGpuVramBytes()
        {
            try
            {
                using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (baseKey == null) return 0;
                foreach (var sub in baseKey.GetSubKeyNames())
                {
                    if (!sub.StartsWith("0")) continue;
                    using var subKey = baseKey.OpenSubKey(sub);
                    var val = subKey?.GetValue("HardwareInformation.qwMemorySize");
                    if (val is long l && l > 0) return l;
                    if (val is byte[] bytes && bytes.Length >= 8) return BitConverter.ToInt64(bytes, 0);
                }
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