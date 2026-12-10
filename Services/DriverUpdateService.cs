using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class DetectedDeviceInfo
    {
        public string Category { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public string Manufacturer { get; set; } = "";
        public string DriverVersion { get; set; } = "";
        public string DriverDate { get; set; } = "";
        public string HardwareId { get; set; } = "";
        public string StatusLabel { get; set; } = "OK";
        public bool NeedsAttention { get; set; }
        public string? SuggestedWingetId { get; set; }
        public string CatalogSearchUrl => string.IsNullOrWhiteSpace(HardwareId)
            ? "https://www.catalog.update.microsoft.com/"
            : $"https://www.catalog.update.microsoft.com/Search.aspx?q={Uri.EscapeDataString(HardwareId)}";
    }

    public class DriverStatusResult
    {
        public bool HasUpdates { get; set; }
        public List<string> DeviceNames { get; set; } = new();
        public dynamic? Updates { get; set; }
    }

    public class DriverUpdateService
    {
        private dynamic? _cachedUpdates;

        public Task<List<DetectedDeviceInfo>> ScanAllDevicesAsync()
        {
            return Task.Run(() =>
            {
                var list = new List<DetectedDeviceInfo>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                try
                {
                    using var searcher = new ManagementObjectSearcher(
                        "SELECT DeviceName, DeviceClass, Manufacturer, DriverVersion, DriverDate, HardWareID, DeviceID, InfName FROM Win32_PnPSignedDriver");

                    foreach (var obj in searcher.Get())
                    {
                        string cls = obj["DeviceClass"]?.ToString() ?? "";
                        string name = obj["DeviceName"]?.ToString()?.Trim() ?? "";
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        string cat = MapCategory(cls);
                        if (string.IsNullOrEmpty(cat)) continue;

                        string hwId = ExtractShortHardwareId(obj["HardWareID"] as string[] ?? Array.Empty<string>(), obj["DeviceID"]?.ToString() ?? "");
                        string key = $"{cat}|{name}|{hwId}";
                        if (!seen.Add(key)) continue;

                        string mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "Generic";
                        string ver = obj["DriverVersion"]?.ToString()?.Trim() ?? "N/A";
                        string rawDate = obj["DriverDate"]?.ToString() ?? "";
                        string formattedDate = rawDate.Length >= 8 ? $"{rawDate.Substring(0, 4)}-{rawDate.Substring(4, 2)}-{rawDate.Substring(6, 2)}" : "—";

                        bool isBasicDisplay = name.Contains("Basic", StringComparison.OrdinalIgnoreCase)
                                           || name.Contains("Базовый видеоадаптер", StringComparison.OrdinalIgnoreCase);

                        string? winget = DetectVendorPackage(hwId, name, mfg);
                        bool needsAttention = isBasicDisplay || (cat == "Видеокарта" && mfg.Contains("Microsoft", StringComparison.OrdinalIgnoreCase));

                        string status = isBasicDisplay
                            ? "КРИТИЧНО: Базовый драйвер Microsoft (нужен драйвер GPU!)"
                            : needsAttention ? "Рекомендуется фирменный драйвер" : "Установлен";

                        list.Add(new DetectedDeviceInfo
                        {
                            Category = cat,
                            DeviceName = name,
                            Manufacturer = mfg,
                            DriverVersion = ver,
                            DriverDate = formattedDate,
                            HardwareId = hwId,
                            StatusLabel = status,
                            NeedsAttention = needsAttention,
                            SuggestedWingetId = winget
                        });
                    }

                    // Дополнительно проверяем PnP-устройства с ошибками или без драйвера (ConfigManagerErrorCode != 0)
                    using var errSearcher = new ManagementObjectSearcher(
                        "SELECT Name, PNPClass, DeviceID, Manufacturer, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode != 0");
                    foreach (var obj in errSearcher.Get())
                    {
                        string name = obj["Name"]?.ToString()?.Trim() ?? "Неизвестное устройство";
                        string devId = obj["DeviceID"]?.ToString() ?? "";
                        int errCode = Convert.ToInt32(obj["ConfigManagerErrorCode"] ?? 0);
                        string hwId = ExtractShortHardwareId(Array.Empty<string>(), devId);
                        list.Insert(0, new DetectedDeviceInfo
                        {
                            Category = MapCategory(obj["PNPClass"]?.ToString() ?? "") is string c && !string.IsNullOrEmpty(c) ? c : "Без драйвера",
                            DeviceName = name,
                            Manufacturer = obj["Manufacturer"]?.ToString() ?? "Unknown",
                            DriverVersion = "Нет",
                            DriverDate = "—",
                            HardwareId = hwId,
                            StatusLabel = $"Ошибка Windows Code {errCode} (требуется драйвер!)",
                            NeedsAttention = true,
                            SuggestedWingetId = DetectVendorPackage(hwId, name, "")
                        });
                    }
                }
                catch { }

                return list
                    .OrderByDescending(d => d.NeedsAttention)
                    .ThenBy(d => CategoryOrder(d.Category))
                    .ThenBy(d => d.DeviceName)
                    .ToList();
            });
        }

        private static int CategoryOrder(string cat) => cat switch
        {
            "Без драйвера" => 0,
            "Видеокарта" => 1,
            "Монитор" => 2,
            "Мышь / Клавиатура" => 3,
            "Сеть / Wi-Fi" => 4,
            "Звук" => 5,
            _ => 6
        };

        private static string MapCategory(string cls)
        {
            return cls.ToUpperInvariant() switch
            {
                "DISPLAY" => "Видеокарта",
                "MONITOR" => "Монитор",
                "MOUSE" or "KEYBOARD" or "HIDCLASS" => "Мышь / Клавиатура",
                "NET" => "Сеть / Wi-Fi",
                "MEDIA" or "AUDIOENDPOINT" or "SOUND" => "Звук",
                "USB" or "SYSTEM" or "BLUETOOTH" => "Чипсет / USB",
                _ => ""
            };
        }

        private static string ExtractShortHardwareId(string[] ids, string devId)
        {
            string raw = ids.FirstOrDefault() ?? devId;
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var parts = raw.Split('\\');
            return parts.Length >= 2 ? $"{parts[0]}\\{parts[1]}" : raw;
        }

        private static string? DetectVendorPackage(string hwId, string name, string mfg)
        {
            string combined = $"{hwId} {name} {mfg}".ToUpperInvariant();
            if (combined.Contains("VEN_10DE") || combined.Contains("NVIDIA")) return "Nvidia.NVIDIAApp";
            if (combined.Contains("VEN_8086") && (combined.Contains("GRAPHICS") || combined.Contains("DISPLAY") || combined.Contains("WIRELESS")))
                return "Intel.IntelDriverAndSupportAssistant";
            if (combined.Contains("VID_046D") || combined.Contains("LOGITECH")) return "Logitech.GHUB";
            if (combined.Contains("VID_1532") || combined.Contains("RAZER")) return "RazerInc.RazerInstaller";
            if (combined.Contains("VID_1038") || combined.Contains("STEELSERIES")) return "SteelSeries.GG";
            if (combined.Contains("VID_1B1C") || combined.Contains("CORSAIR")) return "Corsair.iCUE.5";
            return null;
        }

        public Task<DriverStatusResult> CheckDriversAsync()
        {
            return Task.Run(() =>
            {
                var res = new DriverStatusResult();
                try
                {
                    using (var p = Process.Start(new ProcessStartInfo("pnputil.exe", "/scan-devices")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    }))
                    {
                        p?.WaitForExit(4000);
                    }

                    Type? updateSessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (updateSessionType == null) return res;

                    dynamic session = Activator.CreateInstance(updateSessionType)!;
                    dynamic searcher = session.CreateUpdateSearcher();
                    searcher.Online = true;
                    searcher.ServerSelection = 2; // Windows Update Online

                    dynamic searchResult = searcher.Search("IsInstalled=0 and Type='Driver'");
                    _cachedUpdates = searchResult.Updates;

                    for (int i = 0; i < searchResult.Updates.Count; i++)
                    {
                        res.DeviceNames.Add((string)searchResult.Updates[i].Title);
                    }

                    res.HasUpdates = res.DeviceNames.Count > 0;
                    res.Updates = searchResult.Updates;
                }
                catch
                {
                    res.HasUpdates = false;
                }
                return res;
            });
        }

        public Task<bool> DownloadAndInstallPendingDriversAsync(Action<int> onProgress)
        {
            return Task.Run(() =>
            {
                try
                {
                    if (_cachedUpdates == null || _cachedUpdates.Count == 0) return true;

                    Type? sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (sessionType == null) return false;

                    dynamic session = Activator.CreateInstance(sessionType)!;
                    onProgress(15);

                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = _cachedUpdates;
                    dynamic downloadResult = downloader.Download();
                    onProgress(60);

                    if ((int)downloadResult.ResultCode != 2 && (int)downloadResult.ResultCode != 3)
                        return false;

                    dynamic installer = session.CreateUpdateInstaller();
                    installer.Updates = _cachedUpdates;
                    dynamic installResult = installer.Install();
                    onProgress(100);

                    return (int)installResult.ResultCode == 2 || (int)installResult.ResultCode == 3;
                }
                catch
                {
                    return false;
                }
            });
        }

        public Task<(bool Success, string Log)> InstallPackageViaWingetAsync(string wingetId)
        {
            return Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("winget.exe", $"install --id {wingetId} -e --accept-package-agreements --accept-source-agreements --silent")
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    string outText = p?.StandardOutput.ReadToEnd() ?? "";
                    string errText = p?.StandardError.ReadToEnd() ?? "";
                    p?.WaitForExit(180000);
                    bool ok = (p?.ExitCode ?? -1) == 0 || outText.Contains("already installed", StringComparison.OrdinalIgnoreCase) || outText.Contains("уже установлен", StringComparison.OrdinalIgnoreCase);
                    return (ok, (outText + "\n" + errText).Trim());
                }
                catch (Exception ex)
                {
                    return (false, $"Не удалось запустить winget ({wingetId}): {ex.Message}");
                }
            });
        }
    }
}