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
        public string DeviceIcon { get; set; } = "🔌";
        public string DeviceName { get; set; } = "";
        public string Manufacturer { get; set; } = "";
        public string DriverVersion { get; set; } = "";
        public string DriverDate { get; set; } = "";
        public string HardwareId { get; set; } = "";
        public string StatusLabel { get; set; } = "OK";
        public bool NeedsAttention { get; set; }
        public bool HasWhqlUpdate { get; set; }
        public string? SuggestedWingetId { get; set; }
        public string VendorDownloadUrl { get; set; } = "";
        public string VendorDownloadLabel { get; set; } = "";
        public string CatalogSearchUrl
        {
            get
            {
                if (HardwareId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) ||
                    HardwareId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                    HardwareId.StartsWith("HDAUDIO\\", StringComparison.OrdinalIgnoreCase))
                {
                    return $"https://www.catalog.update.microsoft.com/Search.aspx?q={Uri.EscapeDataString(HardwareId)}";
                }
                string query = !string.IsNullOrWhiteSpace(DeviceName) ? DeviceName : HardwareId;
                return string.IsNullOrWhiteSpace(query)
                    ? "https://www.catalog.update.microsoft.com/"
                    : $"https://www.catalog.update.microsoft.com/Search.aspx?q={Uri.EscapeDataString(query)}";
            }
        }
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

                        bool isVirtualWindowsFallback =
                            hwId.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("Microsoft Basic Display Driver", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("Microsoft Basic Render Driver", StringComparison.OrdinalIgnoreCase);

                        bool isBasicDisplayAdapter = !isVirtualWindowsFallback &&
                            (name.Contains("Basic Display Adapter", StringComparison.OrdinalIgnoreCase)
                             || name.Contains("Базовый видеоадаптер", StringComparison.OrdinalIgnoreCase)
                             || (cat == "Видеокарта" && name.Contains("Basic", StringComparison.OrdinalIgnoreCase)));

                        string? winget = DetectVendorPackage(hwId, name, mfg);
                        var (vendorUrl, vendorLabel) = ResolveVendorDownloadUrl(hwId, name, mfg, cat);
                        string icon = ResolveDeviceIcon(cls, cat, name, hwId);
                        bool needsAttention = isBasicDisplayAdapter ||
                            (!isVirtualWindowsFallback && cat == "Видеокарта" && mfg.Contains("Microsoft", StringComparison.OrdinalIgnoreCase));

                        string status = isBasicDisplayAdapter
                            ? "КРИТИЧНО: Базовый видеоадаптер Microsoft (нужен драйвер NVIDIA/AMD/Intel!)"
                            : isVirtualWindowsFallback
                                ? "Системный компонент Windows (норма)"
                                : needsAttention ? "Рекомендуется фирменный драйвер" : "Установлен";

                        list.Add(new DetectedDeviceInfo
                        {
                            Category = cat,
                            DeviceIcon = icon,
                            DeviceName = name,
                            Manufacturer = mfg,
                            DriverVersion = ver,
                            DriverDate = formattedDate,
                            HardwareId = hwId,
                            StatusLabel = status,
                            NeedsAttention = needsAttention,
                            SuggestedWingetId = winget,
                            VendorDownloadUrl = vendorUrl,
                            VendorDownloadLabel = vendorLabel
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
                        string mfg = obj["Manufacturer"]?.ToString() ?? "Unknown";
                        string pnpCls = obj["PNPClass"]?.ToString() ?? "";
                        string errCat = MapCategory(pnpCls) is string c && !string.IsNullOrEmpty(c) ? c : "Без драйвера";
                        var (vendorUrl, vendorLabel) = ResolveVendorDownloadUrl(hwId, name, mfg, errCat);

                        list.Insert(0, new DetectedDeviceInfo
                        {
                            Category = errCat,
                            DeviceIcon = ResolveDeviceIcon(pnpCls, errCat, name, hwId),
                            DeviceName = name,
                            Manufacturer = mfg,
                            DriverVersion = "Нет",
                            DriverDate = "—",
                            HardwareId = hwId,
                            StatusLabel = $"Ошибка Windows Code {errCode} (требуется драйвер!)",
                            NeedsAttention = true,
                            SuggestedWingetId = DetectVendorPackage(hwId, name, mfg),
                            VendorDownloadUrl = vendorUrl,
                            VendorDownloadLabel = vendorLabel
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

        public static string ResolveDeviceIcon(string deviceClass, string category, string name, string hwId = "")
        {
            string cls = (deviceClass ?? "").ToUpperInvariant();
            string combined = $"{name} {hwId}".ToUpperInvariant();

            if (cls == "KEYBOARD" || combined.Contains("KEYBOARD") || combined.Contains("КЛАВИАТУР") || combined.Contains("KEYCHRON") || combined.Contains("BLACKWIDOW") || combined.Contains("HUNTSMAN"))
                return "⌨";
            if (cls == "MOUSE" || combined.Contains("MOUSE") || combined.Contains("МЫШЬ") || combined.Contains("DEATHADDER") || combined.Contains("SUPERLIGHT") || combined.Contains("VIPER"))
                return "🖱";
            if (cls == "MONITOR" || category == "Монитор" || combined.Contains("MONITOR") || combined.Contains("МОНИТОР"))
                return "🖥";
            if (cls == "DISPLAY" || category == "Видеокарта" || combined.Contains("NVIDIA") || combined.Contains("RADEON") || combined.Contains("GEFORCE") || combined.Contains("HD GRAPHICS") || combined.Contains("UHD GRAPHICS"))
                return "🎮";
            if (combined.Contains("MICROPHONE") || combined.Contains("МИКРОФОН") || combined.Contains("MIC "))
                return "🎙";
            if (cls is "MEDIA" or "AUDIOENDPOINT" or "SOUND" || category == "Звук" || combined.Contains("AUDIO") || combined.Contains("HEADSET") || combined.Contains("HEADPHONE") || combined.Contains("SPEAKER") || combined.Contains("REALTEK"))
                return "🎧";
            if (combined.Contains("BLUETOOTH") || cls == "BLUETOOTH")
                return "📡";
            if (combined.Contains("WI-FI") || combined.Contains("WIFI") || combined.Contains("WIRELESS") || combined.Contains("WLAN") || combined.Contains("802.11"))
                return "📶";
            if (cls == "NET" || category == "Сеть / Wi-Fi" || combined.Contains("ETHERNET") || combined.Contains("LAN") || combined.Contains("GIGABIT"))
                return "🌐";
            if (category == "Мышь / Клавиатура" || cls == "HIDCLASS")
                return "🖱";
            if (category == "Без драйвера")
                return "⚠";
            return "🔌";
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

        private static (string Url, string Label) ResolveVendorDownloadUrl(string hwId, string name, string mfg, string category)
        {
            string combined = $"{hwId} {name} {mfg}".ToUpperInvariant();
            if (combined.Contains("VEN_10DE") || combined.Contains("NVIDIA"))
                return ("https://www.nvidia.com/Download/index.aspx", "Официальный сайт NVIDIA (Драйверы GeForce)");
            if (combined.Contains("VEN_1002") || combined.Contains("AMD") || combined.Contains("RADEON"))
                return ("https://www.amd.com/en/support/download/drivers.html", "Официальный сайт AMD (Adrenalin / Чипсет)");
            if (combined.Contains("VEN_8086") || combined.Contains("INTEL"))
                return ("https://www.intel.com/content/www/us/en/download-center/home.html", "Центр загрузок Intel (Графика / Wi-Fi / LAN)");
            if (combined.Contains("REALTEK"))
                return ("https://www.realtek.com/Download/Index?cate_id=193", "Официальный сайт Realtek (Звук / Сеть)");
            if (combined.Contains("VID_046D") || combined.Contains("LOGITECH"))
                return ("https://www.logitechg.com/en-us/innovation/g-hub.html", "Официальный сайт Logitech G HUB");
            if (combined.Contains("VID_1532") || combined.Contains("RAZER"))
                return ("https://www.razer.com/synapse-4", "Официальный сайт Razer Synapse");
            if (combined.Contains("VID_1038") || combined.Contains("STEELSERIES"))
                return ("https://steelseries.com/gg", "Официальный сайт SteelSeries GG");
            if (combined.Contains("VID_1B1C") || combined.Contains("CORSAIR"))
                return ("https://www.corsair.com/icue", "Официальный сайт Corsair iCUE");
            if (combined.Contains("HYPERX") || combined.Contains("VID_03F0") || combined.Contains("VID_0951"))
                return ("https://hyperx.com/pages/ngenuity", "Официальный сайт HyperX NGENUITY");
            if (combined.Contains("ASUS"))
                return ("https://www.asus.com/support/download-center/", "Центр загрузок ASUS");

            if (combined.Contains("BASIC DISPLAY DRIVER") || combined.Contains("BASIC RENDER DRIVER") || hwId.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase))
            {
                return ("https://www.google.com/search?q=" + Uri.EscapeDataString(mfg + " " + name + " driver download"), $"Поиск драйвера для {name}");
            }

            bool isPhysicalBusId = hwId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)
                                || hwId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)
                                || hwId.StartsWith("HDAUDIO\\", StringComparison.OrdinalIgnoreCase);

            string fallback = isPhysicalBusId
                ? $"https://www.catalog.update.microsoft.com/Search.aspx?q={Uri.EscapeDataString(hwId)}"
                : $"https://www.google.com/search?q={Uri.EscapeDataString(name + " " + mfg + " driver download")}";
            string fallbackLabel = isPhysicalBusId
                ? $"Microsoft Update Catalog ({hwId})"
                : $"Поиск драйвера для {name}";
            return (fallback, fallbackLabel);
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
                    if (_cachedUpdates == null) return true;
                    int updateCount = 0;
                    try { updateCount = (int)_cachedUpdates.Count; } catch { }
                    if (updateCount == 0) return true;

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