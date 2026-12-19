using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public sealed class DetectedGamingPeripheral
    {
        public string Brand { get; set; } = "";
        public string Category { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public string VendorId { get; set; } = "";
        public string PnpId { get; set; } = "";
    }

    public sealed class GamingUtilityItem
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Brand { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
        public string WingetId { get; set; } = "";
        public string DirectDownloadUrl { get; set; } = "";
        public string OfficialPageUrl { get; set; } = "";
        public string FileName { get; set; } = "";
        public string ActionType { get; set; } = "Winget"; // Winget | Download | Browser
        public bool IsRecommendedForThisPc { get; set; }
        public bool IsSelected { get; set; }
        public bool IsCustom { get; set; }
    }

    public sealed class WingetUpgradeItem
    {
        public string Name { get; set; } = "";
        public string Id { get; set; } = "";
        public string InstalledVersion { get; set; } = "";
        public string AvailableVersion { get; set; } = "";
        public bool IsSelected { get; set; } = true;
    }

    public sealed class CustomUserToolEntry
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string UrlOrWingetId { get; set; } = "";
        public bool IsWinget { get; set; }
        public string Notes { get; set; } = "";
    }

    public class DeviceAndAppUpdateCenterService
    {
        private static readonly HttpClient SharedHttp = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "CS2CompReady-Engine/1.5");
            return c;
        }

        private static readonly (string VidToken, string Brand)[] KnownVendorIds =
        {
            ("VID_046D", "Logitech"),
            ("VID_1532", "Razer"),
            ("VID_1038", "SteelSeries"),
            ("VID_0951", "HyperX"),
            ("VID_03F0", "HyperX / HP"),
            ("VID_0B05", "ASUS / ROG"),
            ("VID_3554", "Lamzu / VXE"),
            ("VID_373B", "Pulsar"),
            ("VID_09DA", "A4Tech / Bloody"),
            ("VID_1B1C", "Corsair"),
            ("VID_2516", "Cooler Master"),
            ("VID_3434", "Keychron")
        };

        public Task<List<DetectedGamingPeripheral>> ScanPeripheralsViaWmiAsync()
        {
            return Task.Run(() =>
            {
                var found = new List<DetectedGamingPeripheral>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                try
                {
                    using var pnp = new ManagementObjectSearcher("SELECT Name, PNPClass, DeviceID, Manufacturer FROM Win32_PnPEntity");
                    foreach (var obj in pnp.Get())
                    {
                        string devId = obj["DeviceID"]?.ToString() ?? "";
                        string name = obj["Name"]?.ToString()?.Trim() ?? "";
                        string cls = obj["PNPClass"]?.ToString() ?? "";
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        string upId = devId.ToUpperInvariant();
                        string matchedVid = "";
                        string matchedBrand = "";

                        foreach (var (vid, brand) in KnownVendorIds)
                        {
                            if (upId.Contains(vid, StringComparison.OrdinalIgnoreCase))
                            {
                                matchedVid = vid;
                                matchedBrand = brand;
                                break;
                            }
                        }

                        if (!string.IsNullOrEmpty(matchedVid))
                        {
                            string cat = cls.Equals("Keyboard", StringComparison.OrdinalIgnoreCase)
                                ? "Клавиатура"
                                : cls.Equals("Mouse", StringComparison.OrdinalIgnoreCase)
                                    ? "Мышь"
                                    : (cls.Equals("AudioEndpoint", StringComparison.OrdinalIgnoreCase) || cls.Equals("MEDIA", StringComparison.OrdinalIgnoreCase))
                                        ? "Аудио / Гарнитура"
                                        : "Периферия (USB/HID)";

                            string key = $"{matchedBrand}|{name}";
                            if (seen.Add(key))
                            {
                                found.Add(new DetectedGamingPeripheral
                                {
                                    Brand = matchedBrand,
                                    Category = cat,
                                    DeviceName = name,
                                    VendorId = matchedVid,
                                    PnpId = devId
                                });
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    using var sound = new ManagementObjectSearcher("SELECT Name, Manufacturer FROM Win32_SoundDevice");
                    foreach (var obj in sound.Get())
                    {
                        string name = obj["Name"]?.ToString()?.Trim() ?? "";
                        string mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (seen.Add("SOUND|" + name))
                        {
                            found.Add(new DetectedGamingPeripheral
                            {
                                Brand = string.IsNullOrWhiteSpace(mfg) ? "Audio" : mfg,
                                Category = "Звук / Наушники",
                                DeviceName = name,
                                VendorId = "SOUND",
                                PnpId = mfg
                            });
                        }
                    }
                }
                catch { }

                try
                {
                    using var mon = new ManagementObjectSearcher(@"root\wmi", "SELECT UserFriendlyName FROM WmiMonitorID");
                    foreach (var obj in mon.Get())
                    {
                        if (obj["UserFriendlyName"] is ushort[] arr)
                        {
                            string monName = new string(arr.Where(c => c > 0).Select(c => (char)c).ToArray()).Trim();
                            if (!string.IsNullOrWhiteSpace(monName) && seen.Add("MON|" + monName))
                            {
                                found.Add(new DetectedGamingPeripheral
                                {
                                    Brand = monName.Split(' ').FirstOrDefault() ?? "Monitor",
                                    Category = "Монитор",
                                    DeviceName = monName,
                                    VendorId = "DISPLAY",
                                    PnpId = "WmiMonitorID"
                                });
                            }
                        }
                    }
                }
                catch { }

                return found
                    .OrderBy(x => x.Category)
                    .ThenBy(x => x.Brand)
                    .ToList();
            });
        }

        public List<GamingUtilityItem> BuildUtilitiesCatalog(HardwareSpecsResult? specs, List<DetectedGamingPeripheral> peripherals)
        {
            string gpuUpper = (specs?.Gpu ?? "").ToUpperInvariant();
            bool hasNvidia = gpuUpper.Contains("NVIDIA") || gpuUpper.Contains("GEFORCE") || gpuUpper.Contains("RTX") || gpuUpper.Contains("GTX");
            bool hasAmd = gpuUpper.Contains("AMD") || gpuUpper.Contains("RADEON");
            string pText = string.Join(" ", peripherals.Select(p => $"{p.Brand} {p.DeviceName} {p.VendorId}")).ToUpperInvariant();

            bool hasLogitech = pText.Contains("VID_046D") || pText.Contains("LOGITECH");
            bool hasRazer = pText.Contains("VID_1532") || pText.Contains("RAZER");
            bool hasSteelSeries = pText.Contains("VID_1038") || pText.Contains("STEELSERIES");
            bool hasHyperX = pText.Contains("VID_0951") || pText.Contains("VID_03F0") || pText.Contains("HYPERX");
            bool hasLamzu = pText.Contains("VID_3554") || pText.Contains("LAMZU");
            bool hasPulsar = pText.Contains("VID_373B") || pText.Contains("PULSAR");
            bool hasZowie = pText.Contains("ZOWIE") || pText.Contains("BENQ");

            var list = new List<GamingUtilityItem>
            {
                new()
                {
                    Id = "nvidia_app",
                    Title = "NVIDIA App / GeForce Драйверы",
                    Brand = "NVIDIA",
                    Category = "GPU Драйвер",
                    Description = "Официальный пакет NVIDIA App (установка через winget) для обновления драйвера видеокарты.",
                    WingetId = "Nvidia.NVIDIAApp",
                    OfficialPageUrl = "https://www.nvidia.com/Download/index.aspx",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = hasNvidia,
                    IsSelected = hasNvidia
                },
                new()
                {
                    Id = "amd_adrenalin",
                    Title = "AMD Software: Adrenalin Edition",
                    Brand = "AMD",
                    Category = "GPU Драйвер",
                    Description = "Официальная страница драйверов AMD Radeon и чипсета (рекомендуется режим Minimal/Driver Only).",
                    OfficialPageUrl = "https://www.amd.com/en/support/download/drivers.html",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = hasAmd,
                    IsSelected = hasAmd
                },
                new()
                {
                    Id = "logitech_ghub",
                    Title = "Logitech G HUB",
                    Brand = "Logitech",
                    Category = "Мышь / Гарнитура",
                    Description = "Фирменный софт Logitech (DPI, Hz, прошивка беспроводного приёмника).",
                    WingetId = "Logitech.GHUB",
                    OfficialPageUrl = "https://www.logitechg.com/en-us/innovation/g-hub.html",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = hasLogitech,
                    IsSelected = hasLogitech
                },
                new()
                {
                    Id = "logitech_omm",
                    Title = "Logitech Onboard Memory Manager (OMM)",
                    Brand = "Logitech",
                    Category = "Киберспорт-утилита",
                    Description = "Лёгкая портативная утилита без фоновой службы для записи DPI/Hz прямо в память мыши.",
                    OfficialPageUrl = "https://support.logi.com/hc/en-us/articles/360059641133",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = hasLogitech,
                    IsSelected = false
                },
                new()
                {
                    Id = "razer_synapse",
                    Title = "Razer Synapse",
                    Brand = "Razer",
                    Category = "Мышь / Клавиатура",
                    Description = "Официальная установка Razer Synapse через winget (настройка DPI, Polling Rate и HyperPolling).",
                    WingetId = "RazerInc.RazerInstaller",
                    OfficialPageUrl = "https://www.razer.com/synapse-4",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = hasRazer,
                    IsSelected = hasRazer
                },
                new()
                {
                    Id = "steelseries_gg",
                    Title = "SteelSeries GG / Sonar",
                    Brand = "SteelSeries",
                    Category = "Периферия / Звук",
                    Description = "Софт для устройств SteelSeries и эквалайзера Sonar (четкие шаги в CS2).",
                    WingetId = "SteelSeries.GG",
                    OfficialPageUrl = "https://steelseries.com/gg",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = hasSteelSeries,
                    IsSelected = hasSteelSeries
                },
                new()
                {
                    Id = "hyperx_ngenuity",
                    Title = "HyperX NGENUITY",
                    Brand = "HyperX",
                    Category = "Мышь / Гарнитура",
                    Description = "Официальная утилита HyperX для настройки периферии и обновления прошивки.",
                    OfficialPageUrl = "https://hyperx.com/pages/ngenuity",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = hasHyperX,
                    IsSelected = hasHyperX
                },
                new()
                {
                    Id = "zowie_xl",
                    Title = "ZOWIE XL Setting to Share",
                    Brand = "ZOWIE",
                    Category = "Монитор / Мыши",
                    Description = "Официальная страница софта ZOWIE (DyAc, цветовые профили CS2 про-игроков).",
                    OfficialPageUrl = "https://zowie.benq.com/en-us/support/download.html",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = hasZowie,
                    IsSelected = hasZowie
                },
                new()
                {
                    Id = "lamzu_hub",
                    Title = "Lamzu Driver / Aurora Web",
                    Brand = "Lamzu",
                    Category = "Мышь (4K/8K Hz)",
                    Description = "Центр загрузок драйверов и прошивок для мышек Lamzu.",
                    OfficialPageUrl = "https://lamzu.com/pages/download",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = hasLamzu,
                    IsSelected = hasLamzu
                },
                new()
                {
                    Id = "pulsar_fusion",
                    Title = "Pulsar Fusion Software",
                    Brand = "Pulsar",
                    Category = "Мышь (4K/8K Hz)",
                    Description = "Официальный софт и прошивки для мышек и клавиатур Pulsar.",
                    OfficialPageUrl = "https://www.pulsar.gg/pages/downloads",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = hasPulsar,
                    IsSelected = hasPulsar
                },
                new()
                {
                    Id = "equalizer_apo",
                    Title = "Equalizer APO (для шагов в CS2)",
                    Brand = "OpenSource",
                    Category = "Звук",
                    Description = "Лёгкий системный параметрический эквалайзер с нулевой задержкой.",
                    WingetId = "jthedering.EqualizerAPO",
                    OfficialPageUrl = "https://sourceforge.net/projects/equalizerapo/",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "cru_monitor",
                    Title = "CRU (Custom Resolution Utility)",
                    Brand = "ToastyX",
                    Category = "Монитор / 4:3 Hz",
                    Description = "Настройка 4:3 (1280x960) и максимальной герцовки монитора.",
                    DirectDownloadUrl = "https://www.monitortests.com/download/cru/cru-1.5.2.zip",
                    OfficialPageUrl = "https://www.monitortests.com/forum/Thread-Custom-Resolution-Utility-CRU",
                    FileName = "cru-1.5.2.zip",
                    ActionType = "Download",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "testufo",
                    Title = "TestUFO Motion & Hz Test",
                    Brand = "BlurBusters",
                    Category = "Тест монитора",
                    Description = "Проверка реальной герцовки экрана, шлейфов (ghosting) и пропуска кадров.",
                    OfficialPageUrl = "https://www.testufo.com/",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "libre_hardware_monitor",
                    Title = "LibreHardwareMonitor (температуры CPU/GPU)",
                    Brand = "OpenSource (GitHub)",
                    Category = "Мониторинг",
                    Description = "Точные датчики температур процессора, видеокарты, NVMe и VRM в реальном времени (установка через winget).",
                    WingetId = "LibreHardwareMonitor.LibreHardwareMonitor",
                    OfficialPageUrl = "https://github.com/LibreHardwareMonitor/LibreHardwareMonitor",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = true,
                    IsSelected = false
                },
                new()
                {
                    Id = "intel_presentmon",
                    Title = "Intel PresentMon (честный замер 1% Low FPS)",
                    Brand = "Intel OpenSource (GitHub)",
                    Category = "Телеметрия FPS",
                    Description = "Профессиональный замер среднего FPS, 1% Low и времени кадра в CS2 (установка через winget).",
                    WingetId = "Intel.PresentMon",
                    OfficialPageUrl = "https://github.com/GameTechDev/PresentMon",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "sophiapp_github",
                    Title = "SophiApp (безопасный GUI-твикер Windows)",
                    Brand = "TeamSophia (GitHub)",
                    Category = "Оптимизация ОС",
                    Description = "Открытый твикер Windows 10/11 на русском языке с откатом каждого параметра (установка через winget).",
                    WingetId = "TeamSophia.SophiApp",
                    OfficialPageUrl = "https://github.com/farag2/SophiApp",
                    ActionType = "Winget",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "cpusetsetter_github",
                    Title = "CPUSetSetter (P-ядра для i9 KF / X3D)",
                    Brand = "OpenSource (GitHub)",
                    Category = "Оптимизация CPU",
                    Description = "VAC-безопасная привязка cs2.exe к быстрым P-ядрам без вмешательства в файлы игры.",
                    OfficialPageUrl = "https://github.com/SimonvBez/CPUSetSetter/releases",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "winutil_github",
                    Title = "Chris Titus Tech WinUtil",
                    Brand = "OpenSource (GitHub)",
                    Category = "Оптимизация ОС",
                    Description = "Открытый инструмент настройки Windows и установки программ (профиль Desktop/Standard).",
                    OfficialPageUrl = "https://github.com/ChrisTitusTech/winutil",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                },
                new()
                {
                    Id = "pcoh_github",
                    Title = "PC Optimization Hub (гайд и MSI Mode)",
                    Brand = "OpenSource (GitHub)",
                    Category = "База знаний",
                    Description = "Проверенные обратимые методы снижения DPC-задержек и статтеров в шутерах.",
                    OfficialPageUrl = "https://github.com/BoringBoredom/PC-Optimization-Hub",
                    ActionType = "Browser",
                    IsRecommendedForThisPc = false,
                    IsSelected = false
                }
            };

            foreach (var custom in LoadCustomTools())
            {
                list.Add(new GamingUtilityItem
                {
                    Id = custom.Id,
                    Title = custom.Title,
                    Brand = "Пользовательский",
                    Category = custom.IsWinget ? "Winget ID" : "Своя ссылка",
                    Description = string.IsNullOrWhiteSpace(custom.Notes) ? custom.UrlOrWingetId : custom.Notes,
                    WingetId = custom.IsWinget ? custom.UrlOrWingetId : "",
                    DirectDownloadUrl = (!custom.IsWinget && LooksLikeDirectBinaryUrl(custom.UrlOrWingetId)) ? custom.UrlOrWingetId : "",
                    OfficialPageUrl = !custom.IsWinget ? custom.UrlOrWingetId : "",
                    FileName = !custom.IsWinget ? GuessFileNameFromUrl(custom.UrlOrWingetId, custom.Title) : "",
                    ActionType = custom.IsWinget
                        ? "Winget"
                        : (LooksLikeDirectBinaryUrl(custom.UrlOrWingetId) ? "Download" : "Browser"),
                    IsCustom = true,
                    IsSelected = false
                });
            }

            return list;
        }

        public List<CustomUserToolEntry> LoadCustomTools()
        {
            try
            {
                AppInstallService.EnsureDirectories();
                if (File.Exists(AppInstallService.CustomToolsJsonPath))
                {
                    var items = JsonSerializer.Deserialize<List<CustomUserToolEntry>>(
                        File.ReadAllText(AppInstallService.CustomToolsJsonPath, Encoding.UTF8));
                    if (items != null) return items;
                }
            }
            catch { }
            return new List<CustomUserToolEntry>();
        }

        public void SaveCustomTools(List<CustomUserToolEntry> tools)
        {
            try
            {
                AppInstallService.EnsureDirectories();
                File.WriteAllText(
                    AppInstallService.CustomToolsJsonPath,
                    JsonSerializer.Serialize(tools, new JsonSerializerOptions { WriteIndented = true }),
                    Encoding.UTF8);
            }
            catch { }
        }

        public CustomUserToolEntry AddCustomTool(string title, string urlOrWingetId, bool isWinget, string notes = "")
        {
            var list = LoadCustomTools();
            var entry = new CustomUserToolEntry
            {
                Id = "custom_" + Guid.NewGuid().ToString("N")[..8],
                Title = title.Trim(),
                UrlOrWingetId = urlOrWingetId.Trim(),
                IsWinget = isWinget,
                Notes = notes.Trim()
            };
            list.Add(entry);
            SaveCustomTools(list);
            return entry;
        }

        public Task<(List<WingetUpgradeItem> Upgrades, string RawStatus)> ScanWingetUpgradesAsync()
        {
            return Task.Run(() =>
            {
                var list = new List<WingetUpgradeItem>();
                try
                {
                    var psi = new ProcessStartInfo("winget.exe", "upgrade --include-unknown --accept-source-agreements")
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    if (p == null) return (list, "winget.exe не найден в системе.");

                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(30000);

                    var lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    int sepIdx = -1;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Contains("---"))
                        {
                            sepIdx = i;
                            break;
                        }
                    }

                    if (sepIdx > 0)
                    {
                        string header = lines[sepIdx - 1];
                        int idCol = IndexOfHeaderToken(header, new[] { "Id", "ИД" });
                        int verCol = IndexOfHeaderToken(header, new[] { "Version", "Версия" });
                        int availCol = IndexOfHeaderToken(header, new[] { "Available", "Доступно", "Доступная" });

                        for (int i = sepIdx + 1; i < lines.Length; i++)
                        {
                            string line = lines[i];
                            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("upgrades", StringComparison.OrdinalIgnoreCase) || line.Contains("обновлен"))
                                continue;

                            if (idCol > 0 && verCol > idCol && availCol > verCol && line.Length > availCol)
                            {
                                string name = line[..idCol].Trim();
                                string id = line[idCol..verCol].Trim();
                                string cur = line[verCol..availCol].Trim();
                                string rest = line[availCol..].Trim();
                                string avail = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? rest;

                                if (!string.IsNullOrWhiteSpace(id) && !id.Contains(' '))
                                {
                                    list.Add(new WingetUpgradeItem
                                    {
                                        Name = string.IsNullOrWhiteSpace(name) ? id : name,
                                        Id = id,
                                        InstalledVersion = cur,
                                        AvailableVersion = avail,
                                        IsSelected = true
                                    });
                                    continue;
                                }
                            }

                            // Запасной разбор через двойные пробелы
                            var cols = Regex.Split(line.Trim(), @"\s{2,}");
                            if (cols.Length >= 4)
                            {
                                string id = cols[1].Trim();
                                if (!string.IsNullOrWhiteSpace(id) && id.Contains('.'))
                                {
                                    list.Add(new WingetUpgradeItem
                                    {
                                        Name = cols[0].Trim(),
                                        Id = id,
                                        InstalledVersion = cols[2].Trim(),
                                        AvailableVersion = cols[3].Trim(),
                                        IsSelected = true
                                    });
                                }
                            }
                        }
                    }

                    string summary = list.Count > 0
                        ? $"Найдено доступных обновлений программ (winget): {list.Count}"
                        : string.IsNullOrWhiteSpace(stderr)
                            ? "Устаревших программ в winget не обнаружено (всё актуально)."
                            : stderr.Trim();

                    return (list, summary);
                }
                catch (Exception ex)
                {
                    return (list, $"winget недоступен в текущей Windows ({ex.Message}).");
                }
            });
        }

        public static bool IsCs2Running()
        {
            try
            {
                var procs = Process.GetProcessesByName("cs2");
                bool running = procs.Length > 0;
                foreach (var p in procs) p.Dispose();
                return running;
            }
            catch
            {
                return false;
            }
        }

        public async Task<List<string>> ExecuteConfirmedBatchAsync(
            IReadOnlyList<WingetUpgradeItem> wingetUpgrades,
            IReadOnlyList<GamingUtilityItem> utilities,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            var logs = new List<string>();
            AppInstallService.EnsureDirectories();

            int total = wingetUpgrades.Count + utilities.Count;
            if (total == 0)
            {
                logs.Add("ℹ Не выбрано ни одного элемента для установки/обновления.");
                return logs;
            }

            int step = 0;

            foreach (var upg in wingetUpgrades)
            {
                ct.ThrowIfCancellationRequested();
                int pct = (int)Math.Round(step * 100.0 / total);
                progress?.Report((pct, $"Обновление через winget: {upg.Name} ({upg.Id})..."));
                var (ok, log) = await RunWingetCommandAsync($"upgrade --id {upg.Id} -e --accept-package-agreements --accept-source-agreements --silent");
                logs.Add(ok
                    ? $"✓ Обновлено через winget: {upg.Name} ({upg.InstalledVersion} -> {upg.AvailableVersion})"
                    : $"⚠ {upg.Name}: {(string.IsNullOrWhiteSpace(log) ? "ошибка winget" : log)}");
                step++;
            }

            foreach (var util in utilities)
            {
                ct.ThrowIfCancellationRequested();
                int pct = (int)Math.Round(step * 100.0 / total);
                progress?.Report((pct, $"Обработка: {util.Title}..."));

                if (util.ActionType == "Winget" && !string.IsNullOrWhiteSpace(util.WingetId))
                {
                    var (ok, log) = await RunWingetCommandAsync($"install --id {util.WingetId} -e --accept-package-agreements --accept-source-agreements --silent");
                    if (ok)
                    {
                        logs.Add($"✓ Установлено (winget): {util.Title}");
                    }
                    else
                    {
                        logs.Add($"⚠ {util.Title} ({util.WingetId}): {(string.IsNullOrWhiteSpace(log) ? "не удалось установить через winget" : log)}");
                        if (!string.IsNullOrWhiteSpace(util.OfficialPageUrl))
                        {
                            OpenUrlSafe(util.OfficialPageUrl);
                            logs.Add($"🌐 Открыта официальная страница для ручной загрузки: {util.OfficialPageUrl}");
                        }
                    }
                }
                else if (util.ActionType == "Download" && !string.IsNullOrWhiteSpace(util.DirectDownloadUrl))
                {
                    string fileName = string.IsNullOrWhiteSpace(util.FileName)
                        ? GuessFileNameFromUrl(util.DirectDownloadUrl, util.Title)
                        : util.FileName;
                    string destPath = Path.Combine(AppInstallService.DownloadsDir, fileName);

                    try
                    {
                        using var resp = await SharedHttp.GetAsync(util.DirectDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
                        resp.EnsureSuccessStatusCode();
                        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
                        await using var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
                        await stream.CopyToAsync(fs, ct);
                        logs.Add($"✓ Скачано в {destPath}");
                    }
                    catch (Exception ex)
                    {
                        logs.Add($"⚠ Ошибка скачивания {util.Title}: {ex.Message}");
                        if (!string.IsNullOrWhiteSpace(util.OfficialPageUrl))
                        {
                            OpenUrlSafe(util.OfficialPageUrl);
                            logs.Add($"🌐 Открыта официальная страница: {util.OfficialPageUrl}");
                        }
                    }
                }
                else if (!string.IsNullOrWhiteSpace(util.OfficialPageUrl))
                {
                    OpenUrlSafe(util.OfficialPageUrl);
                    logs.Add($"🌐 Открыта официальная страница загрузки: {util.Title}");
                }

                step++;
            }

            progress?.Report((100, "Готово! Выбранные обновления и утилиты обработаны."));
            return logs;
        }

        private static Task<(bool Ok, string Output)> RunWingetCommandAsync(string args)
        {
            return Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("winget.exe", args)
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    if (p == null) return (false, "winget.exe недоступен");
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(180000);
                    bool ok = p.ExitCode == 0 ||
                              stdout.Contains("already installed", StringComparison.OrdinalIgnoreCase) ||
                              stdout.Contains("No applicable update", StringComparison.OrdinalIgnoreCase) ||
                              stdout.Contains("уже установлен", StringComparison.OrdinalIgnoreCase);
                    string shortOut = (stdout + " " + stderr).Trim();
                    if (shortOut.Length > 260) shortOut = shortOut[^260..];
                    return (ok, shortOut);
                }
                catch (Exception ex)
                {
                    return (false, ex.Message);
                }
            });
        }

        private static int IndexOfHeaderToken(string header, string[] tokens)
        {
            foreach (var t in tokens)
            {
                int idx = header.IndexOf(t, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) return idx;
            }
            return -1;
        }

        private static bool LooksLikeDirectBinaryUrl(string url)
        {
            string lower = (url ?? "").ToLowerInvariant();
            return lower.EndsWith(".exe") || lower.EndsWith(".msi") || lower.EndsWith(".zip");
        }

        private static string GuessFileNameFromUrl(string url, string fallbackTitle)
        {
            try
            {
                var uri = new Uri(url);
                string seg = Path.GetFileName(uri.AbsolutePath);
                if (!string.IsNullOrWhiteSpace(seg) && seg.Contains('.')) return seg;
            }
            catch { }
            string safe = Regex.Replace(fallbackTitle ?? "utility", "[^A-Za-z0-9_-]", "_");
            return safe + ".exe";
        }

        private static void OpenUrlSafe(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }
    }
}
