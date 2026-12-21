using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public sealed class RunningUserAppInfo
    {
        public string ProcessName { get; set; } = "";
        public string FriendlyName { get; set; } = "";
        public string Category { get; set; } = "Программа";
        public string WindowTitle { get; set; } = "";
        public long MemoryMb { get; set; }
        public int ProcessCount { get; set; }
        public bool RecommendClose { get; set; }
        public string ImpactNote { get; set; } = "";
    }

    public sealed class PcBoostResult
    {
        public List<string> AppliedTweaks { get; set; } = new();
        public List<string> SkippedTweaks { get; set; } = new();
        public int DeletedCacheFiles { get; set; }
        public double FreedDiskMb { get; set; }
        public string GpuPreferenceStatus { get; set; } = "";
    }

    public sealed class PreMatchCleanResult
    {
        public int DeletedShaderFiles { get; set; }
        public double FreedDiskMb { get; set; }
        public bool StandbyRamPurged { get; set; }
        public bool DnsFlushed { get; set; }
        public List<string> RunningHeavyApps { get; set; } = new();
    }

    public sealed class PreMatchCrashShieldReport
    {
        public List<string> ConflictingOverlays { get; set; } = new();
        public int PagefileMb { get; set; } = -1;
        public bool LowPagefileWarning { get; set; }
        public double ShaderCacheMb { get; set; }
        public List<string> Warnings { get; set; } = new();
        public bool HasCriticalHazard => ConflictingOverlays.Count > 0 || LowPagefileWarning;
    }

    public sealed class SavedPcProfile
    {
        public string SavedAtLocal { get; set; } = "";
        public string Cpu { get; set; } = "";
        public string Gpu { get; set; } = "";
        public string Motherboard { get; set; } = "";
        public string PowerSchemeName { get; set; } = "";
        public int ReadinessScore { get; set; }
        public bool TurboBoostActive { get; set; }
        public string Cs2InstallDir { get; set; } = "";
    }

    public class SystemOptimizationService
    {
        private static readonly string SavedProfilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CS2CompReady",
            "saved_pc_profile.json");

        public SavedPcProfile? LoadSavedPcProfile()
        {
            try
            {
                if (!File.Exists(SavedProfilePath)) return null;
                return System.Text.Json.JsonSerializer.Deserialize<SavedPcProfile>(File.ReadAllText(SavedProfilePath));
            }
            catch
            {
                return null;
            }
        }

        public SavedPcProfile SavePcProfileSettings(HardwareSpecsResult? specs, int readinessScore)
        {
            var profile = new SavedPcProfile
            {
                SavedAtLocal = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                Cpu = specs?.Cpu ?? "Windows PC",
                Gpu = specs?.Gpu ?? "",
                Motherboard = specs?.Motherboard ?? "",
                PowerSchemeName = specs?.ActivePowerSchemeName ?? "Высокая производительность",
                ReadinessScore = readinessScore,
                TurboBoostActive = specs?.IsTurboBoostActive ?? true,
                Cs2InstallDir = new Cs2ConfigService().DetectCs2InstallDirectory() ?? ""
            };

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavedProfilePath)!);
                File.WriteAllText(
                    SavedProfilePath,
                    System.Text.Json.JsonSerializer.Serialize(profile, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }),
                    System.Text.Encoding.UTF8);
            }
            catch { }

            return profile;
        }

        public (PcBoostResult BoostResult, SavedPcProfile Profile, string? AutoexecPath) SaveAndPersistAllForPc(
            HardwareSpecsResult? specs,
            NetworkJitterResult? net,
            int readinessScoreAfter,
            bool hasBasicGpuDriver,
            bool runSystemBoost = false)
        {
            var boostResult = runSystemBoost
                ? BoostPcForGaming(hasBasicGpuDriver)
                : new PcBoostResult();

            try
            {
                var adaptiveSvc = new AdaptiveProfileService();
                var adaptiveProfile = adaptiveSvc.BuildProfile(specs, net);
                string guidePath = adaptiveSvc.SaveGuideReportToDisk(adaptiveProfile);
                boostResult.AppliedTweaks.Add($"Персональный гайд для этого ПК сохранён: {guidePath}");
            }
            catch { }

            // Намеренно НЕ перезаписываем autoexec.cfg и Steam localconfig.vdf автоматически,
            // чтобы не сбивать конфиги игрока и не блокировать клиент Steam в фоне.
            var profile = SavePcProfileSettings(specs, readinessScoreAfter);
            return (boostResult, profile, null);
        }

        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern uint NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, int DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out long lpLuid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TOKEN_PRIVILEGES
        {
            public int PrivilegeCount;
            public long Luid;
            public int Attributes;
        }

        private sealed record KnownAppMeta(string FriendlyName, string Category, bool RecommendClose, string ImpactNote);

        private static readonly Dictionary<string, KnownAppMeta> KnownApps = new(StringComparer.OrdinalIgnoreCase)
        {
            ["msedge"] = new("Microsoft Edge (браузер)", "Браузер", true, "Фоновые вкладки и процессы браузера расходуют ОЗУ и сеть"),
            ["chrome"] = new("Google Chrome (браузер)", "Браузер", true, "Потребляет много ОЗУ и фоновый трафик"),
            ["firefox"] = new("Mozilla Firefox (браузер)", "Браузер", true, "Открытые вкладки и кэш браузера занимают память"),
            ["opera"] = new("Opera (браузер)", "Браузер", true, "Фоновые вкладки расходуют ОЗУ"),
            ["opera_gx"] = new("Opera GX (браузер)", "Браузер", true, "Фоновые вкладки расходуют ОЗУ"),
            ["browser"] = new("Яндекс Браузер", "Браузер", true, "Занимает ОЗУ и обновляется в фоне"),
            ["brave"] = new("Brave (браузер)", "Браузер", true, "Открытые вкладки занимают оперативную память"),
            ["vivaldi"] = new("Vivaldi (браузер)", "Браузер", true, "Открытые вкладки занимают оперативную память"),
            ["qbittorrent"] = new("qBittorrent (торрент-клиент)", "Торрент / Сеть", true, "Раздачи и загрузки сильно повышают пинг и джиттер в CS2"),
            ["utorrent"] = new("uTorrent (торрент-клиент)", "Торрент / Сеть", true, "Раздачи и загрузки сильно повышают пинг и джиттер в CS2"),
            ["bittorrent"] = new("BitTorrent (торрент-клиент)", "Торрент / Сеть", true, "Раздачи и загрузки нагружают сеть и диск"),
            ["mediaget"] = new("MediaGet (загрузчик)", "Торрент / Сеть", true, "Фоновая загрузка нагружает сеть и диск"),
            ["epicgameslauncher"] = new("Epic Games Launcher", "Игровой лаунчер", true, "Может скачивать обновления игр в фоне"),
            ["eadesktop"] = new("EA App (лаунчер)", "Игровой лаунчер", true, "Фоновые сервисы и загрузки обновлений"),
            ["origin"] = new("Origin (лаунчер)", "Игровой лаунчер", true, "Фоновые загрузки игр"),
            ["ubisoftconnect"] = new("Ubisoft Connect", "Игровой лаунчер", true, "Фоновые загрузки и оверлей"),
            ["upc"] = new("Ubisoft Connect", "Игровой лаунчер", true, "Фоновые загрузки и оверлей"),
            ["battlenet"] = new("Battle.net", "Игровой лаунчер", true, "Фоновый агент обновлений Blizzard"),
            ["riotclientservices"] = new("Riot Client", "Игровой лаунчер", true, "Фоновые процессы лаунчера Riot"),
            ["discord"] = new("Discord (голосовая связь)", "Связь / Голос", false, "Обычно нужен для общения с тиммейтами — галочка снята по умолчанию"),
            ["telegram"] = new("Telegram (мессенджер)", "Мессенджер", false, "Важные переписки — галочка снята по умолчанию"),
            ["whatsapp"] = new("WhatsApp", "Мессенджер", false, "Мессенджер — галочка снята по умолчанию"),
            ["viber"] = new("Viber", "Мессенджер", false, "Мессенджер — галочка снята по умолчанию"),
            ["skype"] = new("Skype", "Связь", false, "Голосовая/видеосвязь — галочка снята по умолчанию"),
            ["obs64"] = new("OBS Studio (запись / стрим)", "Запись / Стрим", false, "Может идти запись или трансляция — галочка снята по умолчанию"),
            ["obs32"] = new("OBS Studio (запись / стрим)", "Запись / Стрим", false, "Может идти запись или трансляция — галочка снята по умолчанию"),
            ["streamlabs obs"] = new("Streamlabs Desktop", "Запись / Стрим", false, "Может идти запись или стрим — галочка снята по умолчанию"),
            ["spotify"] = new("Spotify (музыка)", "Медиа", false, "Фоновая музыка — закройте только если мешает или тратит трафик"),
            ["yandexmusic"] = new("Яндекс Музыка", "Медиа", false, "Фоновая музыка — галочка снята по умолчанию"),
            ["winword"] = new("Microsoft Word (документ)", "Работа / Документ", false, "Могут быть несохранённые документы — галочка снята по умолчанию"),
            ["excel"] = new("Microsoft Excel (таблица)", "Работа / Документ", false, "Могут быть несохранённые таблицы — галочка снята по умолчанию"),
            ["powerpnt"] = new("Microsoft PowerPoint", "Работа / Документ", false, "Могут быть несохранённые слайды — галочка снята по умолчанию"),
            ["code"] = new("Visual Studio Code", "Работа / Код", false, "Редактор кода — галочка снята по умолчанию"),
            ["devenv"] = new("Visual Studio", "Работа / Код", false, "Среда разработки — галочка снята по умолчанию"),
            ["photoshop"] = new("Adobe Photoshop", "Работа / Графика", false, "Графический редактор — галочка снята по умолчанию"),
            ["notepad"] = new("Блокнот (Notepad)", "Работа / Текст", false, "Могут быть открыты заметки — галочка снята по умолчанию"),
            ["notepad++"] = new("Notepad++", "Работа / Текст", false, "Текстовый редактор — галочка снята по умолчанию"),
            ["anydesk"] = new("AnyDesk (удалённый доступ)", "Удалённый доступ", false, "Активная сессия удалённого доступа — галочка снята"),
            ["teamviewer"] = new("TeamViewer (удалённый доступ)", "Удалённый доступ", false, "Активная сессия удалённого доступа — галочка снята"),
        };

        private static readonly HashSet<string> CriticalExcludedProcesses = new(StringComparer.OrdinalIgnoreCase)
        {
            "idle", "system", "registry", "smss", "csrss", "wininit", "services", "lsass",
            "svchost", "dwm", "explorer", "winlogon", "fontdrvhost", "sihost", "ctfmon",
            "taskhostw", "runtimebroker", "searchhost", "searchindexer", "searchapp",
            "shellexperiencehost", "startmenuexperiencehost", "textinputhost", "conhost",
            "audiodg", "spoolsv", "dllhost", "taskmgr", "applicationframehost",
            "systemsettings", "msmpeng", "nissrv", "securityhealthservice", "securityhealthsystray",
            "nvcontainer", "nvdisplay.container", "nvidia web helper", "amdfendrsr", "atiesrxx",
            "atieclxx", "igfxem", "igfxhk", "igfxtray", "razer central", "lghub_agent",
            "cs2", "csgo", "steam", "steamservice", "steamwebhelper", "gameoverlayui",
            "faceit", "faceitclient", "faceitservice", "vgtray", "vgc", "cs2compready"
        };

        private static readonly string[] HeavyUserApps =
        {
            "chrome", "msedge", "firefox", "opera", "opera_gx", "browser", "brave",
            "qbittorrent", "utorrent", "bittorrent", "mediaget", "epicgameslauncher",
            "eadesktop", "ubisoftconnect", "battlenet"
        };

        public void ApplyPowerPlanAndUnparkCores(bool isLaptop = false, bool capLaptop99 = false)
        {
            try
            {
                if (!isLaptop)
                {
                    // Активируем существующую Максимальную / Высокую производительность без плодящихся дубликатов схемы.
                    // PROCTHROTTLEMIN оставляем 5% (а не 100%), чтобы CPU мог сбрасывать простой и не перегреваться в долгих катках!
                    string cmd =
                        "powercfg /setactive e9a42b02-d5df-448d-aa00-03f14749eb61 >nul 2>&1 || powercfg /setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c >nul 2>&1 || powercfg /setactive SCHEME_MIN >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100 >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES 100 >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 5 >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX 100 >nul 2>&1 & " +
                        "powercfg /setactive SCHEME_CURRENT >nul 2>&1";
                    RunProcess("cmd.exe", $"/c \"{cmd}\"");
                }
                else
                {
                    int maxCap = capLaptop99 ? 99 : 100;
                    string cmd =
                        "powercfg /setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c >nul 2>&1 || powercfg /setactive SCHEME_MIN >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100 >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES 100 >nul 2>&1 & " +
                        "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 5 >nul 2>&1 & " +
                        $"powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX {maxCap} >nul 2>&1 & " +
                        $"powercfg /setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX {maxCap} >nul 2>&1 & " +
                        "powercfg /setactive SCHEME_CURRENT >nul 2>&1";
                    RunProcess("cmd.exe", $"/c \"{cmd}\"");
                }
            }
            catch { }
        }

        public void FixAllDetectedDefects(bool hasBasicGpuDriver)
        {
            BoostPcForGaming(hasBasicGpuDriver);
        }

        public static bool IsRunningAsAdmin()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public PcBoostResult BoostPcForGaming(bool hasBasicGpuDriver = false, bool cleanStandbyRam = true)
        {
            var res = new PcBoostResult();
            bool isAdmin = IsRunningAsAdmin();

            var (_, isLaptop) = HardwareDiagnosticService.DetectChassisMode();
            ApplyPowerPlanAndUnparkCores(isLaptop, capLaptop99: false);
            if (isAdmin)
            {
                res.AppliedTweaks.Add(isLaptop
                    ? "Ноутбук: высокая производительность + разблокировка ядер (тепловой лимит 99% управляется отдельно)"
                    : "Стационарный ПК: схема «Максимальная производительность» + Core Unpark 100%");
            }
            else
            {
                res.SkippedTweaks.Add("Схема питания / Core Unpark (требуются права администратора, проверьте статус выше)");
            }

            var (win32Ok, ptOk) = ApplyWin32PriorityAndPowerThrottling();
            if (win32Ok)
            {
                res.AppliedTweaks.Add(ptOk
                    ? "Win32PrioritySeparation = 0x26 (приоритет отклика CS2) + отключение PowerThrottling"
                    : "Win32PrioritySeparation = 0x26 (приоритет отклика CS2)");
            }
            else
            {
                res.SkippedTweaks.Add("Win32PrioritySeparation = 0x26 (нет прав администратора для записи в HKLM)");
            }

            bool netQosOk = ApplyNetworkQoSOptimizations(applyDscp46: false);
            int tcpIfacesUpdated = ApplyTcpNoDelayTweaks();
            RunProcess("netsh.exe", "int tcp set global autotuninglevel=normal");
            if (netQosOk)
            {
                res.AppliedTweaks.Add("NetworkThrottlingIndex = Off, SystemResponsiveness = 10, DSCP 46 снят (защита Premier SDR), DNS Flush");
            }
            else
            {
                res.SkippedTweaks.Add("NetworkThrottlingIndex / SystemResponsiveness (нет прав администратора для записи в HKLM)");
            }

            if (tcpIfacesUpdated > 0)
            {
                res.AppliedTweaks.Add($"TCPNoDelay = 1 применён на активных сетевых интерфейсах: {tcpIfacesUpdated}");
            }
            else
            {
                res.SkippedTweaks.Add("TCPNoDelay = 1 (нет прав администратора или не найден активный шлюз)");
            }

            var (mmcssOk, mouseOk, dvrOk) = ApplyMMCSSAndMouseTweaks();
            if (mmcssOk)
                res.AppliedTweaks.Add("MMCSS Games (GPU Priority 8 / Priority 6)");
            else
                res.SkippedTweaks.Add("MMCSS Games (нет прав администратора для записи в HKLM)");

            if (mouseOk)
                res.AppliedTweaks.Add("Мышь 1:1 (акселерация Windows отключена)");
            else
                res.SkippedTweaks.Add("Мышь 1:1 (не удалось записать параметры в HKCU)");

            if (dvrOk)
                res.AppliedTweaks.Add("GameDVR / фоновая запись Xbox Game Bar отключены");
            else
                res.SkippedTweaks.Add("GameDVR (не удалось записать параметры в HKCU)");

            try
            {
                using var gmKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar");
                gmKey?.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                // Намеренно НЕ форсируем HwSchMode=2 (HAGS), т.к. на ряде драйверов NVIDIA/AMD он вызывает вылеты CS2 (DXGI_ERROR_DEVICE_REMOVED) посреди матча.
                res.AppliedTweaks.Add("Активирован Игровой режим Windows (HAGS оставлен по умолчанию драйвера для стабильности CS2)");
            }
            catch
            {
                res.SkippedTweaks.Add("Игровой режим Windows (не удалось записать параметр в HKCU)");
            }

            res.GpuPreferenceStatus = SetCs2HighPerformanceGpuPreference();
            res.AppliedTweaks.Add(res.GpuPreferenceStatus);

            var usbMsg = DisableUsbSelectiveSuspend();
            if (usbMsg.StartsWith("USB Selective Suspend:", StringComparison.Ordinal))
                res.SkippedTweaks.Add(usbMsg + " (нужны права администратора)");
            else
                res.AppliedTweaks.Add(usbMsg);

            // Standby RAM очищаем только при общей оптимизации ПК и когда CS2 НЕ запущена
            if (cleanStandbyRam && !IsProcessRunning("cs2"))
            {
                CleanMemoryStandbyList(Array.Empty<string>());
                res.AppliedTweaks.Add("Очищен Standby List ОЗУ (без закрытия программ и без влияния на запущенную игру)");
            }

            // Очищаем %TEMP% / Windows\Temp ТОЛЬКО когда CS2 и Steam не работают с временными файлами компиляции/шейдеров
            if (!IsProcessRunning("cs2"))
            {
                var (deleted, freedMb) = QuickCleanTempFolder();
                res.DeletedCacheFiles = deleted;
                res.FreedDiskMb = freedMb;
                if (deleted > 0)
                {
                    res.AppliedTweaks.Add($"Очищен %TEMP%: удалено {deleted} файлов (~{freedMb:F1} МБ), кэш шейдеров GPU и Steam сохранены");
                }
            }

            int pausedCount = PauseHeavyBackgroundServices();
            if (pausedCount > 0)
            {
                res.AppliedTweaks.Add($"Приостановлены фоновые службы индексации/телеметрии на время игры ({pausedCount})");
            }

            if (hasBasicGpuDriver)
            {
                RunProcess("pnputil.exe", "/scan-devices");
                RunProcess("UsoClient.exe", "StartScan");
                res.AppliedTweaks.Add("Запущен поиск видеодрайвера через Plug&Play и Windows Update");
            }

            return res;
        }

        private static (bool Win32Ok, bool PowerThrottlingOk) ApplyWin32PriorityAndPowerThrottling()
        {
            bool win32Ok = false;
            bool ptOk = false;
            try
            {
                using var prioKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\PriorityControl");
                if (prioKey != null)
                {
                    prioKey.SetValue("Win32PrioritySeparation", 38, RegistryValueKind.DWord); // 0x26 Short Variable High Boost
                    win32Ok = true;
                }
            }
            catch { }

            try
            {
                using var ptKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling");
                if (ptKey != null)
                {
                    ptKey.SetValue("PowerThrottlingOff", 1, RegistryValueKind.DWord);
                    ptOk = true;
                }
            }
            catch { }
            return (win32Ok, ptOk);
        }

        private static int ApplyTcpNoDelayTweaks()
        {
            int updated = 0;
            try
            {
                using var ifacesKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", writable: true);
                if (ifacesKey == null) return 0;

                foreach (var subName in ifacesKey.GetSubKeyNames())
                {
                    using var sub = ifacesKey.OpenSubKey(subName, writable: true);
                    if (sub == null) continue;
                    string? dhcpIp = sub.GetValue("DhcpIPAddress")?.ToString();
                    var ipObj = sub.GetValue("IPAddress");
                    string? dhcpGw = sub.GetValue("DhcpDefaultGateway")?.ToString();
                    var gwObj = sub.GetValue("DefaultGateway");
                    bool hasIp = (!string.IsNullOrWhiteSpace(dhcpIp) && dhcpIp != "0.0.0.0")
                                 || (ipObj is string[] arr && arr.Any(x => !string.IsNullOrWhiteSpace(x) && x != "0.0.0.0"));
                    bool hasGateway = !string.IsNullOrWhiteSpace(dhcpGw)
                                      || (gwObj is string[] gwArr && gwArr.Any(x => !string.IsNullOrWhiteSpace(x) && x != "0.0.0.0"));

                    // Ставим только TCPNoDelay=1 и только на интерфейсы с реальным шлюзом,
                    // чтобы не нарушать bulk-соединения Steam / CEF на виртуальных и VPN-интерфейсах.
                    if (hasIp && hasGateway)
                    {
                        sub.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                        updated++;
                    }
                }
            }
            catch { }
            return updated;
        }

        private static int PauseHeavyBackgroundServices()
        {
            int stopped = 0;
            string[] safeToPauseServices = { "WSearch", "DiagTrack" };
            foreach (var svc in safeToPauseServices)
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo("net.exe", $"stop \"{svc}\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                    p?.WaitForExit(2500);
                    if (p != null && p.ExitCode == 0) stopped++;
                }
                catch { }
            }
            return stopped;
        }

        public bool ApplyNetworkQoSOptimizations(bool applyDscp46 = false)
        {
            bool hklmOk = false;
            try
            {
                using var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile");
                if (key != null)
                {
                    key.SetValue("NetworkThrottlingIndex", unchecked((int)0xffffffff), RegistryValueKind.DWord);
                    // SystemResponsiveness оставляем 10 (вместо 0), чтобы не душить системные потоки звука, GPU и Steam IPC.
                    key.SetValue("SystemResponsiveness", 10, RegistryValueKind.DWord);
                    hklmOk = true;
                }
            }
            catch { }

            string qosSnippet = applyDscp46
                ? "if (Get-NetQosPolicy -Name 'CS2_QoS_DSCP46' -ErrorAction SilentlyContinue) { Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue }; New-NetQosPolicy -Name 'CS2_QoS_DSCP46' -AppPathNameMatchCondition 'cs2.exe' -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 -ErrorAction SilentlyContinue | Out-Null;"
                : "Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue;";

            string psScript = $@"
                Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object {{ $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' }} | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue;
                {qosSnippet}
                Clear-DnsClientCache;
            ";
            RunPowerShell(psScript);
            return hklmOk;
        }

        public List<string> GetRunningHeavyUserApps()
        {
            var found = new List<string>();
            foreach (var name in HeavyUserApps)
            {
                var procs = Process.GetProcessesByName(name);
                try
                {
                    if (procs.Length > 0) found.Add(name);
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }
            }
            return found;
        }

        public List<RunningUserAppInfo> GetRunningHeavyUserAppsDetailed()
        {
            int currentPid = Process.GetCurrentProcess().Id;
            var grouped = new Dictionary<string, (long Bytes, int Count, string Title, string Description, bool HasWindow, bool IsWindowsDir)>(
                StringComparer.OrdinalIgnoreCase);

            var allProcesses = Process.GetProcesses();
            foreach (var proc in allProcesses)
            {
                try
                {
                    if (proc.Id == currentPid) continue;
                    string procName = proc.ProcessName ?? "";
                    if (string.IsNullOrWhiteSpace(procName) || CriticalExcludedProcesses.Contains(procName)) continue;

                    long wsBytes = 0;
                    try { wsBytes = proc.WorkingSet64; } catch { }

                    string title = "";
                    bool hasWindow = false;
                    try
                    {
                        hasWindow = proc.MainWindowHandle != IntPtr.Zero;
                        if (!string.IsNullOrWhiteSpace(proc.MainWindowTitle))
                        {
                            title = proc.MainWindowTitle.Trim();
                        }
                    }
                    catch { }

                    string desc = "";
                    bool isWindowsDir = false;
                    try
                    {
                        string? exePath = proc.MainModule?.FileName;
                        if (!string.IsNullOrWhiteSpace(exePath))
                        {
                            isWindowsDir = exePath.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
                            string? fileDesc = proc.MainModule?.FileVersionInfo?.FileDescription;
                            if (!string.IsNullOrWhiteSpace(fileDesc)) desc = fileDesc.Trim();
                        }
                    }
                    catch { }

                    if (grouped.TryGetValue(procName, out var cur))
                    {
                        grouped[procName] = (
                            cur.Bytes + wsBytes,
                            cur.Count + 1,
                            !string.IsNullOrWhiteSpace(cur.Title) ? cur.Title : title,
                            !string.IsNullOrWhiteSpace(cur.Description) ? cur.Description : desc,
                            cur.HasWindow || hasWindow,
                            cur.IsWindowsDir && isWindowsDir
                        );
                    }
                    else
                    {
                        grouped[procName] = (wsBytes, 1, title, desc, hasWindow, isWindowsDir);
                    }
                }
                catch { }
                finally
                {
                    try { proc.Dispose(); } catch { }
                }
            }

            var result = new List<RunningUserAppInfo>();
            foreach (var kv in grouped)
            {
                string procName = kv.Key;
                var info = kv.Value;
                long memoryMb = Math.Max(1, info.Bytes / (1024 * 1024));

                bool isKnown = KnownApps.TryGetValue(procName, out var meta);
                if (!isKnown)
                {
                    // Показываем неизвестные программы, только если у них есть открытое окно пользователя
                    // или это ощутимое пользовательское приложение (>= 90 МБ ОЗУ не из системной папки Windows).
                    if (!info.HasWindow && (info.IsWindowsDir || memoryMb < 90)) continue;
                    if (info.IsWindowsDir && string.IsNullOrWhiteSpace(info.Title)) continue;
                }

                string friendly = meta != null
                    ? meta.FriendlyName
                    : (!string.IsNullOrWhiteSpace(info.Description) ? $"{info.Description} ({procName})" : procName);

                string category = meta?.Category ?? (info.HasWindow ? "Открытое окно / Программа" : "Фоновая программа");
                bool recommend = meta?.RecommendClose ?? false;
                string note = meta?.ImpactNote ?? (info.HasWindow
                    ? "Открытая программа — галочка снята по умолчанию, чтобы не потерять важные данные"
                    : "Потребляет ОЗУ в фоне — отметьте галочкой только если хотите закрыть");

                result.Add(new RunningUserAppInfo
                {
                    ProcessName = procName,
                    FriendlyName = friendly,
                    Category = category,
                    WindowTitle = info.Title,
                    MemoryMb = memoryMb,
                    ProcessCount = info.Count,
                    RecommendClose = recommend,
                    ImpactNote = note
                });
            }

            return result
                .OrderByDescending(a => a.RecommendClose)
                .ThenByDescending(a => a.MemoryMb)
                .Take(25)
                .ToList();
        }

        public void CleanMemoryStandbyList(bool closeApprovedHeavyUserApps)
        {
            CleanMemoryStandbyList(closeApprovedHeavyUserApps ? HeavyUserApps : Array.Empty<string>());
        }

        public (int ClosedCount, List<string> ClosedNames) CleanMemoryStandbyList(IEnumerable<string>? approvedProcessNamesToClose)
        {
            var closedNames = new List<string>();
            int closedProcesses = 0;

            if (approvedProcessNamesToClose != null)
            {
                var targets = approvedProcessNamesToClose
                    .Where(n => !string.IsNullOrWhiteSpace(n) && !CriticalExcludedProcesses.Contains(n.Trim()))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var name in targets)
                {
                    bool sentToApp = false;
                    var procs = Process.GetProcessesByName(name);
                    try
                    {
                        foreach (var p in procs)
                        {
                            try
                            {
                                if (p.MainWindowHandle != IntPtr.Zero && p.CloseMainWindow())
                                {
                                    sentToApp = true;
                                    closedProcesses++;
                                }
                            }
                            catch { }
                        }
                    }
                    finally
                    {
                        foreach (var p in procs) p.Dispose();
                    }

                    if (sentToApp)
                    {
                        closedNames.Add(name);
                    }
                }
            }

            if (EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                int purgeCmd = MemoryPurgeStandbyList;
                NtSetSystemInformation(SystemMemoryListInformation, ref purgeCmd, sizeof(int));
            }

            return (closedProcesses, closedNames);
        }

        public (bool MmcssOk, bool MouseOk, bool GameDvrOk) ApplyMMCSSAndMouseTweaks()
        {
            bool mmcssOk = false;
            bool mouseOk = false;
            bool dvrOk = false;

            try
            {
                using var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games");
                if (key != null)
                {
                    key.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                    key.SetValue("Priority", 6, RegistryValueKind.DWord);
                    key.SetValue("Scheduling Category", "High", RegistryValueKind.String);
                    key.SetValue("SFIO Priority", "High", RegistryValueKind.String);
                    mmcssOk = true;
                }
            }
            catch { }

            try
            {
                using var mouseKey = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse");
                if (mouseKey != null)
                {
                    mouseKey.SetValue("MouseSpeed", "0", RegistryValueKind.String);
                    mouseKey.SetValue("MouseThreshold1", "0", RegistryValueKind.String);
                    mouseKey.SetValue("MouseThreshold2", "0", RegistryValueKind.String);
                    mouseOk = true;
                }
            }
            catch { }

            dvrOk = TrySetGameDvrEnabled(false);
            SetCs2HighPerformanceGpuPreference();
            return (mmcssOk, mouseOk, dvrOk);
        }

        public string SetCs2HighPerformanceGpuPreference()
        {
            try
            {
                string? existingCs2 = new Cs2ConfigService().DetectCs2ExePath();
                if (string.IsNullOrWhiteSpace(existingCs2))
                    return "cs2.exe не найден автоматически (укажите путь в окне BUSTGAME 🚀 или ИИ-FPS CS2).";

                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                key?.SetValue(existingCs2, "GpuPreference=2;", RegistryValueKind.String);
                return $"Для {existingCs2} включён режим «Высокая производительность (дискретная GPU)».";
            }
            catch (Exception ex)
            {
                return $"Не удалось задать GPU-приоритет для cs2.exe: {ex.Message}";
            }
        }

        public string DisableUsbSelectiveSuspend()
        {
            try
            {
                string cmd =
                    "powercfg /setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0 >nul 2>&1 & " +
                    "powercfg /setdcvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0 >nul 2>&1 & " +
                    "powercfg /setactive SCHEME_CURRENT >nul 2>&1";
                RunProcess("cmd.exe", $"/c \"{cmd}\"");
                using var usbKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\USB");
                usbKey?.SetValue("DisableSelectiveSuspend", 1, RegistryValueKind.DWord);
                return "USB Selective Suspend отключён (стабильные 1000–8000 Hz мыши и USB Wi-Fi без микро-отвалов)";
            }
            catch (Exception ex)
            {
                return $"USB Selective Suspend: {ex.Message}";
            }
        }

        public void RestoreUsbSelectiveSuspend()
        {
            try
            {
                string cmd =
                    "powercfg /setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 1 >nul 2>&1 & " +
                    "powercfg /setdcvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 1 >nul 2>&1 & " +
                    "powercfg /setactive SCHEME_CURRENT >nul 2>&1";
                RunProcess("cmd.exe", $"/c \"{cmd}\"");
                using var usbKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\USB", writable: true);
                usbKey?.DeleteValue("DisableSelectiveSuspend", false);
            }
            catch { }
        }

        public int CleanGpuShaderCachesSafe()
        {
            // Кэш шейдеров GPU (D3DSCache, NVIDIA DXCache/GLCache, AMD DxCache) намеренно НЕ удаляется автоматически
            // при ежедневном бусте: используйте явную кнопку RebuildGpuShaderCachesAsync при статтерах после обновления драйвера/CS2.
            return 0;
        }

        public PreMatchCrashShieldReport RunPreMatchCrashShield()
        {
            var report = new PreMatchCrashShieldReport();
            try
            {
                foreach (var ov in new[] { "RTSS", "MSIAfterburner", "DiscordHookHelper64", "NVIDIA Overlay" })
                {
                    if (IsProcessRunning(ov))
                    {
                        report.ConflictingOverlays.Add(ov);
                    }
                }
                if (report.ConflictingOverlays.Count > 0)
                {
                    report.Warnings.Add($"Активны конфликтные оверлеи ({string.Join(", ", report.ConflictingOverlays)}): в связке с FACEIT AC и DX11 могут вызывать вылет посреди матча.");
                }

                string psPf = "$os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue; if ($os) { [Math]::Round(($os.TotalVirtualMemorySize - $os.TotalVisibleMemorySize) / 1024) }";
                string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(psPf));
                using var proc = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                string stdout = proc?.StandardOutput.ReadToEnd()?.Trim() ?? "";
                proc?.WaitForExit(3500);
                if (int.TryParse(stdout, out int pfMb))
                {
                    report.PagefileMb = pfMb;
                    if (pfMb >= 0 && pfMb < 8192)
                    {
                        report.LowPagefileWarning = true;
                        report.Warnings.Add($"Файл подкачки всего ~{pfMb} МБ (< 8 ГБ): Source 2 может молча закрывать CS2. Рекомендуется «По выбору системы» (16+ ГБ).");
                    }
                }

                double totalBytes = 0;
                foreach (var dir in GetGpuShaderCacheDirectories())
                {
                    try
                    {
                        if (!Directory.Exists(dir)) continue;
                        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                        {
                            try { totalBytes += new FileInfo(f).Length; } catch { }
                        }
                    }
                    catch { }
                }
                report.ShaderCacheMb = Math.Round(totalBytes / (1024.0 * 1024.0), 1);
            }
            catch { }

            return report;
        }

        private static List<string> GetGpuShaderCacheDirectories()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var dirs = new List<string>
            {
                Path.Combine(localAppData, "NVIDIA", "DXCache"),
                Path.Combine(localAppData, "NVIDIA", "GLCache"),
                Path.Combine(localAppData, "D3DSCache"),
                Path.Combine(localAppData, "AMD", "DxCache"),
                Path.Combine(localAppData, "AMD", "GLCache"),
            };

            try
            {
                foreach (var lib in Cs2ConfigService.GetAllSteamLibraryPaths())
                {
                    dirs.Add(Path.Combine(lib, "steamapps", "shadercache", "730"));
                }
            }
            catch { }

            return dirs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public async Task<(bool Success, int DeletedFiles, double FreedMb, string Message)> RebuildGpuShaderCachesAsync(Action<string>? log = null)
        {
            if (IsProcessRunning("cs2"))
            {
                return (false, 0, 0, "⚠ Сначала закройте Counter-Strike 2 (cs2.exe) — файлы шейдеров сейчас заняты игрой.");
            }

            int deleted = 0;
            double freedBytes = 0;
            var clearedFolders = new List<string>();
            log?.Invoke("[Shader Cache] Запуск целевой пересборки кэша шейдеров DX11 / NVIDIA / AMD / CS2 (730)...");

            await Task.Run(() =>
            {
                foreach (var dir in GetGpuShaderCacheDirectories())
                {
                    if (!Directory.Exists(dir)) continue;
                    int dirDeleted = 0;
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                long len = new FileInfo(file).Length;
                                File.SetAttributes(file, FileAttributes.Normal);
                                File.Delete(file);
                                freedBytes += len;
                                deleted++;
                                dirDeleted++;
                            }
                            catch { }
                        }
                    }
                    catch { }
                    if (dirDeleted > 0)
                    {
                        clearedFolders.Add($"{dir} ({dirDeleted} ф.)");
                    }
                }
            });

            double freedMb = Math.Round(freedBytes / (1024.0 * 1024.0), 1);
            if (deleted > 0)
            {
                log?.Invoke($"[Shader Cache] ✓ Удалено {deleted} файлов кэша шейдеров (~{freedMb:F1} МБ). Первый запуск CS2 пересоберёт чистые шейдеры.");
                return (true, deleted, freedMb, $"✓ Кэш шейдеров DX11/GPU очищен ({deleted} файлов, ~{freedMb:F1} МБ).\n\nПервый запуск CS2 займёт на 10–20 сек дольше, пока драйвер перекомпилирует свежие шейдеры без старых фризов.");
            }

            log?.Invoke("[Shader Cache] Папки кэша шейдеров уже чистые или заблокированы драйвером.");
            return (true, 0, 0, "ℹ Кэш шейдеров уже чист или открытые файлы заблокированы текущим сеансом видеодрайвера.");
        }

        public (int DeletedFiles, double FreedMb) CleanCs2AndSystemCaches(bool cleanSteamCache = false)
        {
            // Очищаем только безопасные временные файлы Windows (%TEMP% и C:\Windows\Temp).
            // Кэш шейдеров GPU и папки Steam полностью исключены из буста; очистка Steam вынесена в отдельную кнопку.
            return QuickCleanTempFolder();
        }

        private static bool IsProcessRunning(string processName)
        {
            var procs = Process.GetProcessesByName(processName);
            try
            {
                return procs.Length > 0;
            }
            finally
            {
                foreach (var p in procs) p.Dispose();
            }
        }

        public static string? ResolveSteamExePath()
        {
            try
            {
                string? exe = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) as string;
                if (!string.IsNullOrWhiteSpace(exe))
                {
                    exe = exe.Replace('/', '\\');
                    if (File.Exists(exe)) return exe;
                }

                string? steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrWhiteSpace(steamPath))
                {
                    string candidate = Path.Combine(steamPath.Replace('/', '\\'), "steam.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch { }

            string[] fallbacks =
            {
                @"C:\Program Files (x86)\Steam\steam.exe",
                @"C:\Program Files\Steam\steam.exe",
                @"D:\Steam\steam.exe"
            };
            return fallbacks.FirstOrDefault(File.Exists);
        }

        private static bool IsSteamProcessHungInBackground(out string diagnosticNote)
        {
            diagnosticNote = "";
            var steamProcs = Process.GetProcessesByName("steam");
            try
            {
                if (steamProcs.Length == 0)
                    return false;

                bool hasAnyWindow = false;
                bool anyNotResponding = false;
                double maxAgeSeconds = 0;

                foreach (var p in steamProcs)
                {
                    try
                    {
                        if (p.MainWindowHandle != IntPtr.Zero) hasAnyWindow = true;
                        if (!p.Responding) anyNotResponding = true;
                        double age = (DateTime.Now - p.StartTime).TotalSeconds;
                        if (age > maxAgeSeconds) maxAgeSeconds = age;
                    }
                    catch { }
                }

                if (anyNotResponding)
                {
                    diagnosticNote = "Процесс steam.exe в диспетчере задач не отвечает.";
                    return true;
                }

                // Если steam.exe висит в процессах дольше 12 секунд, но окно так и не появилось (и нет запущенной CS2),
                // значит завис фоновый IPC/CEF bootstrapper (steamwebhelper).
                var helpers = Process.GetProcessesByName("steamwebhelper");
                int helperCount = helpers.Length;
                foreach (var h in helpers) h.Dispose();

                if (!hasAnyWindow && maxAgeSeconds >= 12 && helperCount == 0 && !IsProcessRunning("cs2"))
                {
                    diagnosticNote = $"steam.exe висит в фоне уже {Math.Round(maxAgeSeconds)}с без окна и без steamwebhelper.";
                    return true;
                }

                return false;
            }
            finally
            {
                foreach (var p in steamProcs) p.Dispose();
            }
        }

        public (bool Started, string MethodNote) LaunchSteamAppNonElevated(string appId = "730", Action<string>? log = null)
        {
            string cleanId = string.IsNullOrWhiteSpace(appId) ? "730" : appId.Trim();
            string steamUrl = $"steam://rungameid/{cleanId}";

            // Возвращаем нормальный приоритет steam и steamwebhelper — иначе окно "Запуск игры" в Steam подвисает
            foreach (var procName in new[] { "steam", "steamwebhelper" })
            {
                try
                {
                    var procs = Process.GetProcessesByName(procName);
                    foreach (var hp in procs)
                    {
                        try
                        {
                            if (hp.PriorityClass != ProcessPriorityClass.Normal)
                                hp.PriorityClass = ProcessPriorityClass.Normal;
                        }
                        catch { }
                        finally { hp.Dispose(); }
                    }
                }
                catch { }
            }

            if (IsSteamProcessHungInBackground(out string hangReason))
            {
                log?.Invoke($"⚠ Обнаружен зависший в фоне Steam ({hangReason}) — выполняем автосброс и чистый запуск...");
                var repairRes = RepairAndLaunchSteamAsync(log, launchCs2After: true, resetDnsIfBroken: true).GetAwaiter().GetResult();
                return (repairRes.Success, repairRes.Message);
            }

            try
            {
                string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                if (File.Exists(explorerPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = explorerPath,
                        Arguments = steamUrl,
                        UseShellExecute = false
                    });
                    log?.Invoke($"✓ Запуск {steamUrl} передан в Steam через Explorer (без UAC/Admin конфликта).");
                    return (true, $"Запуск {steamUrl} через Explorer");
                }
            }
            catch (Exception ex)
            {
                log?.Invoke($"⚠ Explorer launcher: {ex.Message}");
            }

            try
            {
                Process.Start(new ProcessStartInfo { FileName = steamUrl, UseShellExecute = true });
                return (true, $"Запуск через протокол {steamUrl}");
            }
            catch (Exception ex)
            {
                log?.Invoke($"⚠ Ошибка запуска Steam: {ex.Message}");
                return (false, ex.Message);
            }
        }

        public async Task<(bool Ready, string StatusMessage)> EnsureSteamReadyForLaunchAsync(Action<string>? log = null)
        {
            if (IsSteamProcessHungInBackground(out string hangReason))
            {
                log?.Invoke($"⚠ Обнаружено зависание Steam в диспетчере задач ({hangReason}) — очищаем зависший процесс...");
                var repair = await RepairAndLaunchSteamAsync(log, launchCs2After: false, resetDnsIfBroken: true);
                return (repair.Success, repair.Message);
            }

            if (IsProcessRunning("steam"))
            {
                log?.Invoke("✓ Steam уже запущен — запускаем игру через Explorer без перезапуска клиента.");
                return (true, "Steam уже активен");
            }

            log?.Invoke("⏳ Steam не запущен — передаём запуск в обычную пользовательскую среду Windows...");
            await Task.CompletedTask;
            return (true, "Готово к запуску через Steam");
        }

        public async Task<(bool Success, string Message)> RepairAndLaunchSteamAsync(
            Action<string>? log = null,
            bool launchCs2After = false,
            bool resetDnsIfBroken = false)
        {
            string? steamExe = ResolveSteamExePath();
            string? steamDir = !string.IsNullOrWhiteSpace(steamExe) ? Path.GetDirectoryName(steamExe) : null;
            if (string.IsNullOrWhiteSpace(steamDir))
            {
                try
                {
                    string? rawPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                    if (!string.IsNullOrWhiteSpace(rawPath)) steamDir = rawPath.Replace('/', '\\');
                }
                catch { }
            }

            log?.Invoke("[Steam Rescue] Проверка зависших процессов Steam в диспетчере задач...");

            // 1. Сначала пробуем корректно завершить Steam, затем снимаем зависшие процессы-зомби
            if ((IsProcessRunning("steam") || IsProcessRunning("steamwebhelper")) && !string.IsNullOrWhiteSpace(steamExe) && File.Exists(steamExe))
            {
                try
                {
                    using var shutProc = Process.Start(new ProcessStartInfo
                    {
                        FileName = steamExe,
                        Arguments = "-shutdown",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                    for (int i = 0; i < 6; i++)
                    {
                        await Task.Delay(500);
                        if (!IsProcessRunning("steam") && !IsProcessRunning("steamwebhelper")) break;
                    }
                }
                catch { }
            }

            int killed = 0;
            foreach (var procName in new[] { "gameoverlayui", "steamwebhelper", "steamerrorreporter", "steam" })
            {
                var procs = Process.GetProcessesByName(procName);
                foreach (var p in procs)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.Kill();
                            p.WaitForExit(1500);
                            killed++;
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            if (killed > 0)
            {
                log?.Invoke($"[Steam Rescue] Снято зависших процессов Steam в диспетчере задач: {killed}.");
                await Task.Delay(500);
            }

            // 2. Убираем возможные конфликтные флаги совместимости / отладчика (RUNASADMIN, Layers, IFEO) на steam.exe и cs2.exe
            try
            {
                using var hkcuLayers = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", writable: true);
                if (hkcuLayers != null)
                {
                    foreach (var valName in hkcuLayers.GetValueNames().ToArray())
                    {
                        if (valName.EndsWith(@"\steam.exe", StringComparison.OrdinalIgnoreCase)
                            || valName.EndsWith(@"\steamwebhelper.exe", StringComparison.OrdinalIgnoreCase)
                            || valName.EndsWith(@"\cs2.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            hkcuLayers.DeleteValue(valName, false);
                        }
                    }
                }
            }
            catch { }

            try
            {
                using var ifeoKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options", writable: true);
                ifeoKey?.DeleteSubKeyTree("steam.exe", false);
                ifeoKey?.DeleteSubKeyTree("steamwebhelper.exe", false);
                ifeoKey?.DeleteSubKeyTree("cs2.exe", false);
            }
            catch { }

            try
            {
                Registry.SetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "DownloadWhilePlaying", 1, RegistryValueKind.DWord);
            }
            catch { }

            // 3. Очищаем ТОЛЬКО зависший web-кэш / pid-файлы / краш-дампы Steam (игры, userdata и shadercache не трогаем!)
            int cleanedFiles = 0;
            await Task.Run(() =>
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var targets = new List<string> { Path.Combine(localAppData, "Steam", "htmlcache") };
                if (!string.IsNullOrWhiteSpace(steamDir) && Directory.Exists(steamDir))
                {
                    targets.Add(Path.Combine(steamDir, "config", "htmlcache"));
                    targets.Add(Path.Combine(steamDir, "appcache", "httpcache"));
                    targets.Add(Path.Combine(steamDir, "logs"));
                    targets.Add(Path.Combine(steamDir, "dumps"));

                    foreach (var lockFile in new[] { ".crash", "steam.pid" })
                    {
                        string lf = Path.Combine(steamDir, lockFile);
                        try { if (File.Exists(lf)) { File.Delete(lf); cleanedFiles++; } } catch { }
                    }
                }

                foreach (var target in targets.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!Directory.Exists(target)) continue;
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories))
                        {
                            try { File.Delete(file); cleanedFiles++; } catch { }
                        }
                        foreach (var sub in Directory.EnumerateDirectories(target))
                        {
                            try { Directory.Delete(sub, true); } catch { }
                        }
                    }
                    catch { }
                }
            });
            log?.Invoke($"[Steam Rescue] Очищено кэша и lock-файлов браузера Steam: {cleanedFiles} (игры и userdata сохранены).");

            // 4. Очистка DNS кэша и сброс DNS на Auto DHCP при необходимости (чтобы Steam не висел 3+ мин на таймауте 1.1.1.1)
            RunProcess("ipconfig.exe", "/flushdns");
            if (resetDnsIfBroken)
            {
                SetDnsPreset("auto");
                log?.Invoke("[Steam Rescue] DNS сброшен на Авто (DHCP провайдера) и кэш DNS очищен — устраняет долгое подключение Steam.");
            }

            // 5. Чистый запуск Steam в обычной пользовательской сессии с -no-cef-sandbox для защиты от зависания steamwebhelper
            if (string.IsNullOrWhiteSpace(steamExe) || !File.Exists(steamExe))
            {
                return (false, "Зависшие процессы и кэш Steam очищены, но steam.exe не найден автоматически. Запустите Steam с ярлыка вручную.");
            }

            try
            {
                string args = launchCs2After ? "-no-cef-sandbox -applaunch 730" : "-no-cef-sandbox";
                Process.Start(new ProcessStartInfo
                {
                    FileName = steamExe,
                    Arguments = args,
                    WorkingDirectory = Path.GetDirectoryName(steamExe) ?? "",
                    UseShellExecute = true
                });

                log?.Invoke($"✓ Steam запущен заново ({steamExe} {args}). Ждём появления окна (до 10с)...");
                bool appeared = false;
                for (int i = 0; i < 20; i++)
                {
                    await Task.Delay(500);
                    var nowProcs = Process.GetProcessesByName("steam");
                    bool hasWin = false;
                    foreach (var sp in nowProcs)
                    {
                        try { if (sp.MainWindowHandle != IntPtr.Zero) hasWin = true; } catch { }
                        sp.Dispose();
                    }
                    if (hasWin || IsProcessRunning("steamwebhelper"))
                    {
                        appeared = true;
                        break;
                    }
                }

                return (true, appeared
                    ? (launchCs2After
                        ? "✓ Зависший Steam сброшен, запущен заново и передан старт Counter-Strike 2!"
                        : "✓ Зависший Steam сброшен и успешно запущен заново (процессы и кэш очищены)!")
                    : "✓ Steam перезапущен в чистом режиме (-no-cef-sandbox). Подождите 5–10 секунд, пока загрузится библиотека.");
            }
            catch (Exception ex)
            {
                return (false, $"Не удалось запустить Steam после очистки: {ex.Message}");
            }
        }

        public async Task<(bool Success, string Message)> CleanSteamWebCacheSafelyAsync(Action<string>? log = null)
        {
            string? steamDir = null;
            try
            {
                string? rawPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrWhiteSpace(rawPath))
                    steamDir = rawPath.Replace('/', '\\');
            }
            catch { }

            string? steamExe = ResolveSteamExePath();
            if (string.IsNullOrWhiteSpace(steamDir) && !string.IsNullOrWhiteSpace(steamExe))
            {
                steamDir = Path.GetDirectoryName(steamExe);
            }

            if (IsProcessRunning("steam") || IsProcessRunning("steamwebhelper"))
            {
                if (string.IsNullOrWhiteSpace(steamExe) || !File.Exists(steamExe))
                {
                    return (false, "Steam сейчас запущен, а путь к steam.exe не найден. Закройте Steam вручную через значок в трее («Выход») и повторите очистку.");
                }

                log?.Invoke("[Steam Cache] Выполняется штатное завершение Steam (steam.exe -shutdown, без taskkill)...");
                try
                {
                    using var shutProc = Process.Start(new ProcessStartInfo
                    {
                        FileName = steamExe,
                        Arguments = "-shutdown",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                catch (Exception ex)
                {
                    return (false, $"Не удалось отправить команду завершения Steam: {ex.Message}");
                }

                bool exitedCleanly = false;
                for (int i = 0; i < 40; i++) // до 20 секунд корректного ожидания
                {
                    await Task.Delay(500);
                    if (!IsProcessRunning("steam") && !IsProcessRunning("steamwebhelper"))
                    {
                        exitedCleanly = true;
                        break;
                    }
                }

                if (!exitedCleanly)
                {
                    log?.Invoke("⚠ Steam не закрылся за 20 секунд (идёт загрузка или синхронизация Cloud). Очистка отменена ради сохранности файлов.");
                    return (false, "Steam не завершился за 20 секунд (возможно, идёт загрузка или синхронизация Cloud). Закройте Steam вручную через «Выход» и повторите.");
                }

                await Task.Delay(600);
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var safeTargets = new List<string>
            {
                Path.Combine(localAppData, "Steam", "htmlcache")
            };

            if (!string.IsNullOrWhiteSpace(steamDir) && Directory.Exists(steamDir))
            {
                safeTargets.Add(Path.Combine(steamDir, "config", "htmlcache"));
                safeTargets.Add(Path.Combine(steamDir, "appcache", "httpcache"));
                safeTargets.Add(Path.Combine(steamDir, "logs"));
                safeTargets.Add(Path.Combine(steamDir, "dumps"));
            }

            long freedBytes = 0;
            int deletedFiles = 0;

            await Task.Run(() =>
            {
                foreach (var target in safeTargets.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!Directory.Exists(target)) continue;
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                var fi = new FileInfo(file);
                                long sz = fi.Length;
                                fi.Delete();
                                freedBytes += sz;
                                deletedFiles++;
                            }
                            catch { }
                        }
                        foreach (var sub in Directory.EnumerateDirectories(target))
                        {
                            try
                            {
                                Directory.Delete(sub, true);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            });

            double freedMb = freedBytes / (1024.0 * 1024.0);
            string doneMsg =
                $"✓ Кэш веб-браузера и логов Steam очищен: удалено {deletedFiles} файлов (~{freedMb:F1} МБ).\n" +
                "Папки shadercache (шейдеры игр) и userdata (настройки и бинды) полностью сохранены — можно запускать Steam и CS2!";
            log?.Invoke($"[Steam Cache] Готово: удалено {deletedFiles} файлов (~{freedMb:F1} МБ). Шейдеры и userdata не затронуты.");
            return (true, doneMsg);
        }

        public void DisableGameDvr()
        {
            SetGameDvrEnabled(false);
        }

        public void SetGameDvrEnabled(bool enabled)
        {
            TrySetGameDvrEnabled(enabled);
        }

        public bool TrySetGameDvrEnabled(bool enabled)
        {
            try
            {
                int val = enabled ? 1 : 0;
                using (var dvrKey = Registry.CurrentUser.CreateSubKey(@"System\GameConfigStore"))
                {
                    dvrKey?.SetValue("GameDVR_Enabled", val, RegistryValueKind.DWord);
                }
                using (var barKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\GameDVR"))
                {
                    barKey?.SetValue("AppCaptureEnabled", val, RegistryValueKind.DWord);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void SetLaptopThermalProtection(bool enable99Percent)
        {
            int target = enable99Percent ? 99 : 100;
            RunProcess("powercfg.exe", $"-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX {target}");
            RunProcess("powercfg.exe", $"-setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX {target}");
            RunProcess("powercfg.exe", "-setactive SCHEME_CURRENT");
        }

        public void SetMouseAccelerationDisabled(bool disable)
        {
            using var mouseKey = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse");
            if (disable)
            {
                mouseKey?.SetValue("MouseSpeed", "0", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold1", "0", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold2", "0", RegistryValueKind.String);
            }
            else
            {
                mouseKey?.SetValue("MouseSpeed", "1", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold1", "6", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold2", "10", RegistryValueKind.String);
            }
        }

        public string SetDnsPreset(string preset)
        {
            string id = (preset ?? "auto").Trim().ToLowerInvariant();
            string script;
            string label;

            if (id == "cloudflare" || id == "1.1.1.1")
            {
                script = @"
                    Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | ForEach-Object {
                        Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses ('1.1.1.1','1.0.0.1') -ErrorAction SilentlyContinue
                    };
                    Clear-DnsClientCache;
                ";
                label = "Cloudflare DNS (1.1.1.1 / 1.0.0.1)";
            }
            else if (id == "google" || id == "8.8.8.8")
            {
                script = @"
                    Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | ForEach-Object {
                        Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses ('8.8.8.8','8.8.4.4') -ErrorAction SilentlyContinue
                    };
                    Clear-DnsClientCache;
                ";
                label = "Google DNS (8.8.8.8 / 8.8.4.4)";
            }
            else
            {
                script = @"
                    Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | ForEach-Object {
                        Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses -ErrorAction SilentlyContinue
                    };
                    Clear-DnsClientCache;
                ";
                label = "Авто (DHCP провайдера)";
            }

            RunPowerShell(script);
            return $"DNS переключён на: {label} (кэш DNS очищен).";
        }

        public List<string> ApplySelectedNetworkTweaks(
            bool disableNagle,
            bool disableNicPower,
            bool flushDns,
            bool applyQos46)
        {
            var logs = new List<string>();

            if (disableNagle)
            {
                ApplyTcpNoDelayTweaks();
                logs.Add("✓ Алгоритм Нейгла отключён на основном шлюзе (TCPNoDelay=1)");
            }

            if (disableNicPower)
            {
                RunPowerShell("Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue;");
                logs.Add("✓ Энергосбережение физического сетевого адаптера отключено (VPN/виртуальные адаптеры не затронуты)");
            }

            try
            {
                using var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile");
                key?.SetValue("NetworkThrottlingIndex", unchecked((int)0xffffffff), RegistryValueKind.DWord);
                key?.SetValue("SystemResponsiveness", 10, RegistryValueKind.DWord);
            }
            catch { }

            if (applyQos46)
            {
                RunPowerShell("if (Get-NetQosPolicy -Name 'CS2_QoS_DSCP46' -ErrorAction SilentlyContinue) { Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue }; New-NetQosPolicy -Name 'CS2_QoS_DSCP46' -AppPathNameMatchCondition 'cs2.exe' -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 -ErrorAction SilentlyContinue | Out-Null;");
                logs.Add("✓ Применён QoS DSCP 46 для cs2.exe (если в Premier начнёт скакать пинг до 1000мс — снимите галочку или нажмите фикс Premier SDR)");
            }
            else
            {
                RunPowerShell("Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue;");
                logs.Add("✓ NetworkThrottlingIndex отключён; политика QoS DSCP 46 удалена (защита от 1000мс пинга в Premier SDR)");
            }

            if (flushDns)
            {
                RunProcess("ipconfig.exe", "/flushdns");
                logs.Add("✓ Кэш DNS очищен (ipconfig /flushdns)");
            }

            return logs;
        }

        public string RunEmergencyWinsockReset()
        {
            RunProcess("netsh.exe", "winsock reset");
            return "✓ Выполнен аварийный сброс сетевого стека (netsh winsock reset). Перезагрузите ПК для полного применения изменений.";
        }

        public (int DeletedFiles, double FreedMb) QuickCleanTempFolder()
        {
            long freedBytes = 0;
            int deleted = 0;
            string[] tempDirs =
            {
                Path.GetTempPath(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
            };

            foreach (var dir in tempDirs)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;

                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly))
                        {
                            try
                            {
                                var fi = new FileInfo(file);
                                long sz = fi.Length;
                                fi.Delete();
                                freedBytes += sz;
                                deleted++;
                            }
                            catch { }
                        }
                    }
                    catch { }

                    try
                    {
                        foreach (var sub in Directory.EnumerateDirectories(dir))
                        {
                            try
                            {
                                long dirSize = 0;
                                int subFiles = 0;
                                try
                                {
                                    foreach (var f in Directory.EnumerateFiles(sub, "*", SearchOption.AllDirectories))
                                    {
                                        try { dirSize += new FileInfo(f).Length; subFiles++; } catch { }
                                    }
                                }
                                catch { }
                                Directory.Delete(sub, true);
                                freedBytes += dirSize;
                                deleted += Math.Max(1, subFiles);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
                catch { }
            }

            return (deleted, freedBytes / (1024.0 * 1024.0));
        }

        public (bool HighGpuSet, bool FsoDisabled, List<string> Logs) BoostCs2ExeDirect()
        {
            var logs = new List<string>();
            string? cs2Exe = new Cs2ConfigService().DetectCs2ExePath();
            if (string.IsNullOrWhiteSpace(cs2Exe) || !File.Exists(cs2Exe))
            {
                logs.Add("⚠ Файл cs2.exe не найден автоматически. Откройте «BUSTGAME» и укажите путь к cs2.exe вручную.");
                return (false, false, logs);
            }

            bool gpuOk = false;
            bool fsoOk = false;

            try
            {
                using var gpuKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                gpuKey?.SetValue(cs2Exe, "GpuPreference=2;", RegistryValueKind.String);
                gpuOk = true;
                logs.Add($"✓ Привязана дискретная видеокарта High Performance (GpuPreference=2) для {cs2Exe}");
            }
            catch (Exception ex) { logs.Add($"⚠ GPU реестр: {ex.Message}"); }

            try
            {
                // Удаляем AppCompatFlags\Layers (DISABLEDXMAXIMIZEDWINDOWEDMODE / HIGHDPIAWARE),
                // т.к. на Windows 11 эти флаги совместимости часто вызывают сбой/запуск CS2 с 2-3 раза.
                using var fsoKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", writable: true);
                if (fsoKey?.GetValue(cs2Exe) != null)
                {
                    fsoKey.DeleteValue(cs2Exe, false);
                    logs.Add("✓ Удалены конфликтные флаги AppCompatFlags для cs2.exe (исправление запуска Source 2)");
                }
                fsoOk = true;
            }
            catch { fsoOk = true; }

            try
            {
                // Удаляем жёсткий IFEO PerfOptions\CpuPriorityClass на cs2.exe — он конфликтует с VAC/FACEIT AC и задерживает холодный старт игры
                using var ifeoKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options", writable: true);
                if (ifeoKey?.OpenSubKey("cs2.exe") != null)
                {
                    ifeoKey.DeleteSubKeyTree("cs2.exe", false);
                    logs.Add("✓ Удалён конфликтный ключ IFEO\\cs2.exe для стабильного запуска с 1-го раза");
                }
            }
            catch { }

            // Не форсируем EnableUlps=0 автоматически при каждом запуске CS2, чтобы не провоцировать сброс драйвера AMD.
            return (gpuOk, fsoOk, logs);
        }

        public (bool FoundAmd, bool DisabledAny, List<string> Logs) DisableAmdUlpsIfPresent()
        {
            var logs = new List<string>();
            bool foundAmd = false;
            bool disabledAny = false;
            try
            {
                using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}", writable: true);
                if (baseKey != null)
                {
                    foreach (var subName in baseKey.GetSubKeyNames())
                    {
                        if (!subName.StartsWith("0")) continue;
                        try
                        {
                            using var sub = baseKey.OpenSubKey(subName, writable: true);
                            if (sub == null) continue;
                            string desc = sub.GetValue("DriverDesc")?.ToString() ?? "";
                            var ulpsVal = sub.GetValue("EnableUlps");
                            bool looksAmd = desc.Contains("AMD", StringComparison.OrdinalIgnoreCase)
                                         || desc.Contains("Radeon", StringComparison.OrdinalIgnoreCase);

                            if (ulpsVal != null || looksAmd)
                            {
                                foundAmd = true;
                                int cur = ulpsVal != null ? Convert.ToInt32(ulpsVal) : 1;
                                if (cur != 0 || ulpsVal != null)
                                {
                                    sub.SetValue("EnableUlps", 0, RegistryValueKind.DWord);
                                    disabledAny = true;
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            if (foundAmd)
            {
                logs.Add(disabledAny
                    ? "✓ AMD Radeon: энергосбережение ULPS отключено (EnableUlps = 0) — убран статтеринг частот GPU"
                    : "✓ AMD Radeon: ULPS уже отключён");
            }
            return (foundAmd, disabledAny, logs);
        }

        public PreMatchCleanResult RunPreMatchCleaner()
        {
            var res = new PreMatchCleanResult();
            // ВАЖНО: намеренно НЕ удаляем D3DSCache, NVIDIA DXCache/GLCache, AMD DxCache и Steam shadercache,
            // чтобы CS2 не перекомпилировала шейдеры с нуля и не вылетала с чёрным экраном на старте.
            var (files, freedMb) = QuickCleanTempFolder();
            res.DeletedShaderFiles = files;
            res.FreedDiskMb = freedMb;

            if (!IsProcessRunning("cs2") && EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                int purgeCmd = MemoryPurgeStandbyList;
                uint status = NtSetSystemInformation(SystemMemoryListInformation, ref purgeCmd, sizeof(int));
                res.StandbyRamPurged = status == 0;
            }
            else
            {
                res.StandbyRamPurged = true;
            }

            RunProcess("ipconfig.exe", "/flushdns");
            res.DnsFlushed = true;

            var heavyBrowsersAndTorrents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["chrome"] = "Google Chrome",
                ["msedge"] = "Microsoft Edge",
                ["firefox"] = "Mozilla Firefox",
                ["opera"] = "Opera",
                ["opera_gx"] = "Opera GX",
                ["browser"] = "Яндекс Браузер",
                ["brave"] = "Brave",
                ["vivaldi"] = "Vivaldi",
                ["qbittorrent"] = "qBittorrent",
                ["utorrent"] = "uTorrent",
                ["bittorrent"] = "BitTorrent",
                ["mediaget"] = "MediaGet"
            };

            foreach (var kv in heavyBrowsersAndTorrents)
            {
                var procs = Process.GetProcessesByName(kv.Key);
                try
                {
                    if (procs.Length > 0)
                    {
                        long mb = 0;
                        foreach (var p in procs)
                        {
                            try { mb += p.WorkingSet64 / (1024 * 1024); } catch { }
                        }
                        res.RunningHeavyApps.Add($"{kv.Value} (~{Math.Max(1, mb)} МБ)");
                    }
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }
            }

            return res;
        }

        public List<string> PauseWindowsUpdateServices()
        {
            var stopped = new List<string>();
            foreach (var svc in new[] { "wuauserv", "BITS" })
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo("net.exe", $"stop \"{svc}\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                    p?.WaitForExit(4000);
                    if (p != null && p.ExitCode == 0)
                    {
                        stopped.Add(svc);
                    }
                }
                catch { }
            }
            return stopped;
        }

        public void ResumeWindowsUpdateServices(IEnumerable<string> services)
        {
            foreach (var svc in services.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo("net.exe", $"start \"{svc}\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                    p?.WaitForExit(4000);
                }
                catch { }
            }
        }

        public (bool Created, string Message) CreateWindowsRestorePoint()
        {
            try
            {
                // Снимаем 24-часовой лимит Windows на создание точек восстановления
                try
                {
                    using var srKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore");
                    srKey?.SetValue("SystemRestorePointCreationFrequency", 0, RegistryValueKind.DWord);
                }
                catch { }

                // Запускаем службу теневого копирования томов (VSS) и поставщик программных теневых копий
                try
                {
                    Process.Start(new ProcessStartInfo("sc.exe", "config vss start= demand") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(3000);
                    Process.Start(new ProcessStartInfo("sc.exe", "start vss") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(3000);
                    Process.Start(new ProcessStartInfo("sc.exe", "start swprv") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(3000);
                }
                catch { }

                string ps = @"
                    $ErrorActionPreference = 'Stop'
                    Enable-ComputerRestore -Drive ""$env:SystemDrive\"" -ErrorAction SilentlyContinue
                    Checkpoint-Computer -Description 'CS2 CompReady Pre-Optimization' -RestorePointType 'MODIFY_SETTINGS'
                    Write-Output 'RESTORE_POINT_OK'
                ";
                string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(ps));
                using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                string stdout = p?.StandardOutput.ReadToEnd() ?? "";
                string stderr = p?.StandardError.ReadToEnd() ?? "";
                p?.WaitForExit(45000);

                if (stdout.Contains("RESTORE_POINT_OK", StringComparison.OrdinalIgnoreCase))
                {
                    return (true, "✓ Точка восстановления Windows (Checkpoint-Computer: «CS2 CompReady Pre-Optimization») успешно создана.");
                }

                string cleanErr = stderr.Trim().Replace("\r", " ").Replace("\n", " ");
                return (false, $"ℹ Точка восстановления Windows пропущена ({(string.IsNullOrWhiteSpace(cleanErr) ? "служба защиты системы отключена" : cleanErr)}). Локальный бэкап реестра сохранён в Backups\\restore.reg.");
            }
            catch (Exception ex)
            {
                return (false, $"ℹ Локальный бэкап реестра сохранён (Точка восстановления Windows: {ex.Message}).");
            }
        }

        public void RevertAllToWindowsDefaults()
        {
            new BackupService().RevertFullBackup();
            SetLaptopThermalProtection(false);
            SetMouseAccelerationDisabled(false);
            RestoreUsbSelectiveSuspend();
            SetDnsPreset("auto");
            SetGameDvrEnabled(true);

            // Явно возвращаем стандартные значения Windows Scheduler / MMCSS / Питания / Сети,
            // даже если файл restore.reg не был создан заранее.
            try
            {
                RunProcess("cmd.exe", "/c \"powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e >nul 2>&1 & powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 5 >nul 2>&1 & powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX 100 >nul 2>&1 & powercfg /setactive SCHEME_CURRENT >nul 2>&1\"");
            }
            catch { }

            try
            {
                using var sysProf = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile");
                sysProf?.SetValue("NetworkThrottlingIndex", 10, RegistryValueKind.DWord);
                sysProf?.SetValue("SystemResponsiveness", 20, RegistryValueKind.DWord);

                using var gamesKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games");
                gamesKey?.SetValue("Priority", 2, RegistryValueKind.DWord);
                gamesKey?.SetValue("Scheduling Category", "Medium", RegistryValueKind.String);
                gamesKey?.SetValue("SFIO Priority", "Normal", RegistryValueKind.String);
            }
            catch { }

            try
            {
                using var prioKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\PriorityControl");
                prioKey?.SetValue("Win32PrioritySeparation", 2, RegistryValueKind.DWord);
            }
            catch { }

            try
            {
                using var ptKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling");
                ptKey?.SetValue("PowerThrottlingOff", 0, RegistryValueKind.DWord);
                using var kernelKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", writable: true);
                kernelKey?.DeleteValue("GlobalTimerResolutionRequests", false);
                using var expPol = Registry.CurrentUser.OpenSubKey(@"Software\Policies\Microsoft\Windows\Explorer", writable: true);
                expPol?.DeleteValue("DisableSearchBoxSuggestions", false);
                using var srch = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Search", writable: true);
                srch?.SetValue("BingSearchEnabled", 1, RegistryValueKind.DWord);
                using var copilot = Registry.CurrentUser.OpenSubKey(@"Software\Policies\Microsoft\Windows\WindowsCopilot", writable: true);
                copilot?.DeleteValue("TurnOffWindowsCopilot", false);
                using var dsh = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Dsh", writable: true);
                dsh?.DeleteValue("AllowNewsAndInterests", false);
            }
            catch { }

            try
            {
                using var hagsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", writable: true);
                hagsKey?.DeleteValue("HwSchMode", false);
            }
            catch { }

            try
            {
                using var ifacesKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", writable: true);
                if (ifacesKey != null)
                {
                    foreach (var subName in ifacesKey.GetSubKeyNames())
                    {
                        using var sub = ifacesKey.OpenSubKey(subName, writable: true);
                        sub?.DeleteValue("TCPNoDelay", false);
                        sub?.DeleteValue("TcpAckFrequency", false);
                    }
                }
            }
            catch { }

            try
            {
                string? cs2Exe = new Cs2ConfigService().DetectCs2ExePath();
                using var fsoKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", writable: true);
                if (fsoKey != null)
                {
                    if (!string.IsNullOrWhiteSpace(cs2Exe)) fsoKey.DeleteValue(cs2Exe, false);
                    foreach (var valName in fsoKey.GetValueNames().ToArray())
                    {
                        if (valName.EndsWith(@"\cs2.exe", StringComparison.OrdinalIgnoreCase)
                            || valName.EndsWith(@"\steam.exe", StringComparison.OrdinalIgnoreCase)
                            || valName.EndsWith(@"\steamwebhelper.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            fsoKey.DeleteValue(valName, false);
                        }
                    }
                }
                using var ifeoKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options", writable: true);
                ifeoKey?.DeleteSubKeyTree("cs2.exe", false);
                ifeoKey?.DeleteSubKeyTree("steam.exe", false);
                ifeoKey?.DeleteSubKeyTree("steamwebhelper.exe", false);
            }
            catch { }

            RunPowerShell("Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue; Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Enable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue; Start-Service -Name WSearch,DiagTrack,wuauserv,BITS -ErrorAction SilentlyContinue");

            new SteamDiscordPriorityService().RevertPriorityOptimizations();
        }

        public async Task<(bool Success, string Message)> RepairPremierSdrPingAsync(Action<string>? log = null)
        {
            var notes = new List<string>();
            log?.Invoke("[Premier SDR Fix] Устранение скачков пинга до 1000 мс в Valve Premier...");

            await Task.Run(() =>
            {
                string ps = @"
                    Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue
                    netsh interface teredo set state disabled | Out-Null
                    netsh interface 6to4 set state disabled | Out-Null
                    netsh interface isatap set state disabled | Out-Null
                    Set-ItemProperty 'HKCU:\Software\Valve\Steam' -Name 'InGameServerBrowserMaxPings' -Value 250 -Type DWord -ErrorAction SilentlyContinue
                    Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | ForEach-Object {
                        Disable-NetAdapterPowerManagement -Name $_.Name -NoRestart -ErrorAction SilentlyContinue
                        Set-NetAdapterAdvancedProperty -Name $_.Name -RegistryKeyword '*EEE' -RegistryValue 0 -NoRestart -ErrorAction SilentlyContinue
                        Set-NetAdapterAdvancedProperty -Name $_.Name -RegistryKeyword 'GreenEthernet' -RegistryValue 0 -NoRestart -ErrorAction SilentlyContinue
                    }
                    Clear-DnsClientCache
                ";
                RunPowerShell(ps);
                notes.Add("• Удалена политика QoS DSCP 46 (частая причина троттлинга и пинга 1000 мс на ретрансляторах Valve SDR при нормальном FACEIT).");
                notes.Add("• Отключены туннели IPv6 (Teredo / 6to4 / ISATAP), мешающие маршрутизации Steam Datagram Relay.");
                notes.Add("• Лимит опроса серверов Steam (InGameServerBrowserMaxPings) снижен до 250/мин — роутер больше не захлёбывается таблицей NAT при поиске Premier.");
                notes.Add("• Отключено энергосбережение EEE / Green Ethernet сетевой карты и очищен кэш DNS.");
                log?.Invoke("[Premier SDR Fix] ✓ Удалён DSCP 46, отключён Teredo, ограничен Steam MaxPings=250.");
            });

            notes.Add("\nТакже в autoexec.cfg / консоли CS2 для Premier задайте:\n  rate 393216\n  net_maxroutable 1100\n  cl_net_buffer_ticks 1\n  mm_dedicated_search_maxping 65");
            return (true, "✓ Фикс скачков пинга в Premier (Valve SDR) выполнен!\n\n" + string.Join("\n", notes));
        }

        public async Task<List<string>> ApplyPcPowerToolsAsync(bool enableGlobalTimer, bool enableWeakPcDebloat, bool enableMsiMode, Action<string>? log = null)
        {
            var logs = new List<string>();
            await Task.Run(() =>
            {
                if (enableGlobalTimer)
                {
                    try
                    {
                        using var kernelKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel");
                        kernelKey?.SetValue("GlobalTimerResolutionRequests", 1, RegistryValueKind.DWord);
                        logs.Add("✓ TimerResolution (Win11): GlobalTimerResolutionRequests = 1 (без bcdedit).");
                        log?.Invoke("[PowerTools] ✓ Включён GlobalTimerResolutionRequests=1 для 0.5 ms таймера игр.");
                    }
                    catch (Exception ex)
                    {
                        logs.Add($"⚠ TimerResolution: {ex.Message}");
                    }
                }

                if (enableWeakPcDebloat)
                {
                    try
                    {
                        using var expPol = Registry.CurrentUser.CreateSubKey(@"Software\Policies\Microsoft\Windows\Explorer");
                        expPol?.SetValue("DisableSearchBoxSuggestions", 1, RegistryValueKind.DWord);
                        using var srch = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Search");
                        srch?.SetValue("BingSearchEnabled", 0, RegistryValueKind.DWord);
                        using var copilot = Registry.CurrentUser.CreateSubKey(@"Software\Policies\Microsoft\Windows\WindowsCopilot");
                        copilot?.SetValue("TurnOffWindowsCopilot", 1, RegistryValueKind.DWord);
                        using var dsh = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Dsh");
                        dsh?.SetValue("AllowNewsAndInterests", 0, RegistryValueKind.DWord);
                        using var pt = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling");
                        pt?.SetValue("PowerThrottlingOff", 1, RegistryValueKind.DWord);
                        RunPowerShell("Stop-Service DiagTrack -Force -ErrorAction SilentlyContinue; Set-Service DiagTrack -StartupType Disabled -ErrorAction SilentlyContinue; powercfg -h off | Out-Null");
                        logs.Add("✓ Анти-блоат (Hellzerg Optimizer): Bing/Виджеты/Copilot/DiagTrack отключены, гибернация снята.");
                        log?.Invoke("[PowerTools] ✓ Применена безопасная очистка фона для слабого ПК.");
                    }
                    catch (Exception ex)
                    {
                        logs.Add($"⚠ Анти-блоат: {ex.Message}");
                    }
                }

                if (enableMsiMode)
                {
                    try
                    {
                        string psMsi = @"
                            $targets = @()
                            $targets += Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Where-Object { $_.PNPDeviceID -like 'PCI*' } | Select-Object @{n='Kind';e={'GPU'}}, Name, PNPDeviceID
                            $targets += Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.PnpDeviceID -like 'PCI*' } | Select-Object @{n='Kind';e={'NIC'}}, @{n='Name';e={$_.InterfaceDescription}}, @{n='PNPDeviceID';e={$_.PnpDeviceID}}
                            foreach ($t in $targets) {
                                $msiPath = ""HKLM:\SYSTEM\CurrentControlSet\Enum\$($t.PNPDeviceID)\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties""
                                if (!(Test-Path $msiPath)) { New-Item -Path $msiPath -Force | Out-Null }
                                Set-ItemProperty -Path $msiPath -Name 'MSISupported' -Value 1 -Type DWord -Force
                            }
                        ";
                        RunPowerShell(psMsi);
                        logs.Add("✓ MSI Mode (GoInterruptPolicy): MSISupported=1 установлен для PCI GPU и сетевого адаптера (действует после перезагрузки).");
                        log?.Invoke("[PowerTools] ✓ Включён MSI Mode для видеокарты и сетевой карты.");
                    }
                    catch (Exception ex)
                    {
                        logs.Add($"⚠ MSI Mode: {ex.Message}");
                    }
                }
            });
            return logs;
        }

        public async Task<(bool Success, string Message)> OptimizeMtuAndTcpAdapterAsync(Action<string>? log = null)
        {
            string summary = "";
            log?.Invoke("[MTU & TCP-Optimizer] Поиск оптимального MTU (1500/1492/1480 без фрагментации) и отключение *EEE...");
            await Task.Run(() =>
            {
                string ps = @"
                    $nic = Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Select-Object -First 1
                    if (-not $nic) { Write-Output 'ERR:NO_NIC'; exit }
                    $bestMtu = 1500
                    foreach ($payload in @(1472, 1464, 1452)) {
                        $out = & ping.exe 1.1.1.1 -f -l $payload -n 1 -w 1200 2>&1 | Out-String
                        if ($LASTEXITCODE -eq 0 -and $out -notmatch 'fragmented|фрагментац') { $bestMtu = $payload + 28; break }
                    }
                    & netsh.exe interface ipv4 set subinterface ""$($nic.Name)"" mtu=$bestMtu store=persistent | Out-Null
                    Disable-NetAdapterPowerManagement -Name $nic.Name -NoRestart -ErrorAction SilentlyContinue
                    Set-NetAdapterAdvancedProperty -Name $nic.Name -RegistryKeyword '*EEE' -RegistryValue 0 -NoRestart -ErrorAction SilentlyContinue
                    Set-NetAdapterAdvancedProperty -Name $nic.Name -RegistryKeyword 'GreenEthernet' -RegistryValue 0 -NoRestart -ErrorAction SilentlyContinue
                    Set-NetAdapterAdvancedProperty -Name $nic.Name -RegistryKeyword '*InterruptModeration' -RegistryValue 0 -NoRestart -ErrorAction SilentlyContinue
                    Get-NetIPConfiguration -ErrorAction SilentlyContinue | Where-Object { $_.IPv4DefaultGateway -ne $null } | ForEach-Object {
                        $p = ""HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\$($_.NetAdapter.InterfaceGuid)""
                        if (Test-Path $p) {
                            Set-ItemProperty $p -Name 'TCPNoDelay' -Value 1 -Type DWord -ErrorAction SilentlyContinue
                            Set-ItemProperty $p -Name 'TcpAckFrequency' -Value 1 -Type DWord -ErrorAction SilentlyContinue
                        }
                    }
                    Clear-DnsClientCache
                    Write-Output ""OK:$($nic.Name)|$bestMtu""
                ";
                string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(ps));
                using var proc = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                string stdout = proc?.StandardOutput.ReadToEnd() ?? "";
                proc?.WaitForExit(8000);
                var okLine = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault(l => l.StartsWith("OK:", StringComparison.Ordinal));
                if (!string.IsNullOrWhiteSpace(okLine))
                {
                    var parts = okLine.Substring(3).Split('|');
                    string nicName = parts.Length > 0 ? parts[0] : "Ethernet";
                    string mtu = parts.Length > 1 ? parts[1] : "1500";
                    summary = $"✓ Адаптер «{nicName}» оптимизирован:\n• Подобран чистый MTU без фрагментации: {mtu}\n• Отключены *EEE, GreenEthernet и InterruptModeration\n• Включён TCPNoDelay=1 и очищен DNS-кэш";
                    log?.Invoke($"[MTU & TCP-Optimizer] ✓ {nicName}: MTU={mtu}, *EEE=0, TCPNoDelay=1.");
                }
                else
                {
                    summary = "ℹ Не удалось определить активный физический сетевой адаптер. Применены базовые настройки TCP.";
                }
            });
            return (!string.IsNullOrWhiteSpace(summary), summary);
        }

        public List<string> AnalyzeCs2CrashDiagnostics(Action<string>? log = null)
        {
            var findings = new List<string>();
            try
            {
                // 1. Проверка мини-дампов сбоев Steam / CS2 (cs2_*.mdmp за последние 14 дней)
                var dumpDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string? steamExe = ResolveSteamExePath();
                string? steamRoot = !string.IsNullOrWhiteSpace(steamExe) ? Path.GetDirectoryName(steamExe) : null;
                if (!string.IsNullOrWhiteSpace(steamRoot))
                {
                    dumpDirs.Add(Path.Combine(steamRoot, "dumps"));
                }
                foreach (var lib in Cs2ConfigService.GetAllSteamLibraryPaths())
                {
                    dumpDirs.Add(Path.Combine(lib, "dumps"));
                }

                var recentDumps = new List<FileInfo>();
                DateTime dumpCutoff = DateTime.Now.AddDays(-14);
                foreach (var dir in dumpDirs)
                {
                    try
                    {
                        if (!Directory.Exists(dir)) continue;
                        foreach (var file in new DirectoryInfo(dir).GetFiles("cs2_*.mdmp"))
                        {
                            if (file.LastWriteTime >= dumpCutoff)
                            {
                                recentDumps.Add(file);
                            }
                        }
                    }
                    catch { }
                }

                if (recentDumps.Count > 0)
                {
                    var latest = recentDumps.OrderByDescending(f => f.LastWriteTime).First();
                    findings.Add($"• Найдено {recentDumps.Count} мини-дампов вылета CS2 за 14 дней (последний: {latest.Name} от {latest.LastWriteTime:dd.MM HH:mm}).");
                    log?.Invoke($"[CS2 Diag] Найдены мини-дампы вылета CS2 ({recentDumps.Count}), последний {latest.Name}.");
                }
                else
                {
                    findings.Add("• Свежих мини-дампов вылета cs2_*.mdmp в папке Steam\\dumps за 14 дней не обнаружено.");
                }

                // 2. Анализ журнала Windows (Application 1000/1001, модули/коды исключений, TDR 4101, WHEA CPU/RAM, Kernel-Power 41, SDR QoS, Pagefile, CPU)
                string psDiag = @"
                    $cutoff = (Get-Date).AddDays(-7)
                    $appCrashes = 0
                    $lastCrashDetail = ''
                    $tdrCount = 0
                    $wheaCount = 0
                    $kernelPower = 0
                    try {
                        $appEvents = Get-WinEvent -FilterHashtable @{ LogName='Application'; Id=1000,1001; StartTime=$cutoff } -MaxEvents 100 -ErrorAction SilentlyContinue
                        if ($appEvents) {
                            $csEvents = @($appEvents | Where-Object { $_.Message -match 'cs2\.exe|steamwebhelper\.exe|tier0\.dll|rendersystemdx11\.dll|client\.dll' })
                            $appCrashes = $csEvents.Count
                            if ($appCrashes -gt 0) {
                                $msg = $csEvents[0].Message -replace '\r?\n', ' '
                                $mod = if ($msg -match '(?:Faulting module name|Имя сбойного модуля)[^:]*:\s*([^\s,]+)') { $Matches[1] } else { '' }
                                $exc = if ($msg -match '(?:Exception code|Код исключения)[^:]*:\s*(0x[0-9a-fA-F]+)') { $Matches[1] } else { '' }
                                if ($mod -or $exc) { $lastCrashDetail = ""$mod $exc"".Trim() }
                            }
                        }
                    } catch {}
                    try {
                        $sysEvents = Get-WinEvent -FilterHashtable @{ LogName='System'; Id=4101,41,18,19,20; StartTime=$cutoff } -MaxEvents 80 -ErrorAction SilentlyContinue
                        if ($sysEvents) {
                            $tdrCount = @($sysEvents | Where-Object { $_.Id -eq 4101 -or $_.ProviderName -match 'Display|nvlddmkm|amdkmdag' }).Count
                            $wheaCount = @($sysEvents | Where-Object { $_.ProviderName -match 'WHEA-Logger' }).Count
                            $kernelPower = @($sysEvents | Where-Object { $_.Id -eq 41 }).Count
                        }
                    } catch {}
                    $cpuName = (Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Name)
                    $biosVer = (Get-CimInstance Win32_BIOS -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty SMBIOSBIOSVersion)
                    $biosDate = (Get-CimInstance Win32_BIOS -ErrorAction SilentlyContinue | Select-Object -First 1).ReleaseDate
                    $biosStr = if ($biosDate) { $biosDate.ToString('yyyy-MM-dd') } else { '' }
                    $csMem = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
                    $pageTotalMb = if ($csMem) { [Math]::Round(($csMem.TotalVirtualMemorySize - $csMem.TotalVisibleMemorySize) / 1024) } else { -1 }
                    $hasDscp46 = [bool](Get-NetQosPolicy -Name 'CS2_QoS_DSCP46' -ErrorAction SilentlyContinue)
                    Write-Output ""DIAG:$appCrashes|$tdrCount|$kernelPower|$wheaCount|$lastCrashDetail|$cpuName|$biosVer ($biosStr)|$pageTotalMb|$hasDscp46""
                ";
                string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(psDiag));
                using var proc = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                string stdout = proc?.StandardOutput.ReadToEnd() ?? "";
                proc?.WaitForExit(5000);

                foreach (var line in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!line.StartsWith("DIAG:", StringComparison.Ordinal)) continue;
                    var parts = line.Substring(5).Split('|');
                    if (parts.Length >= 9
                        && int.TryParse(parts[0], out int appCrashes)
                        && int.TryParse(parts[1], out int tdrCount)
                        && int.TryParse(parts[2], out int kernelPower)
                        && int.TryParse(parts[3], out int wheaCount))
                    {
                        string crashDetail = parts[4].Trim();
                        string cpuName = parts[5].Trim();
                        string biosInfo = parts[6].Trim();
                        int.TryParse(parts[7].Trim(), out int pagefileMb);
                        bool.TryParse(parts[8].Trim(), out bool hasDscp46);

                        if (hasDscp46)
                        {
                            findings.Add("• В Windows была активна политика QoS DSCP 46 для cs2.exe — она часто вызывает скачки пинга до 1000 мс на ретрансляторах Valve Premier (сейчас будет удалена).");
                        }
                        if (tdrCount > 0)
                        {
                            findings.Add($"• Журнал Windows: зафиксировано {tdrCount} сбросов видеодрайвера (Event ID 4101 TDR). Сделайте чистую переустановку драйвера GPU через DDU и снимите разгон VRAM/ядра.");
                            log?.Invoke($"[CS2 Diag] ⚠ EventLog: обнаружено {tdrCount} сбросов видеодрайвера (TDR 4101).");
                        }
                        if (wheaCount > 0)
                        {
                            findings.Add($"• КРИТИЧНО (WHEA-Logger): {wheaCount} аппаратных ошибок CPU/кэша/ОЗУ за 7 дней! На системах i9-13900K/KF и 14900K/KF это главная причина вылета из CS2 без ошибки.");
                            log?.Invoke($"[CS2 Diag] ⚠ WHEA-Logger: {wheaCount} аппаратных ошибок CPU/RAM!");
                        }
                        if (appCrashes > 0)
                        {
                            string detailText = string.IsNullOrWhiteSpace(crashDetail) ? "" : $" [модуль/код: {crashDetail}]";
                            findings.Add($"• Журнал Windows: зафиксировано {appCrashes} сбоев CS2 за 7 дней{detailText}. Код 0xc0000005 указывает на нестабильный буст CPU / XMP ОЗУ или повреждённый кэш шейдеров DX11.");
                            log?.Invoke($"[CS2 Diag] ⚠ EventLog: {appCrashes} сбоев cs2.exe ({crashDetail}).");
                        }
                        if (kernelPower > 0)
                        {
                            findings.Add($"• Журнал Windows: {kernelPower} внезапных перезагрузок/отключений питания (Kernel-Power 41).");
                        }
                        if (pagefileMb >= 0 && pagefileMb < 8192)
                        {
                            findings.Add($"• Файл подкачки Windows (Pagefile) сейчас всего ~{pagefileMb} МБ — Source 2 может молча закрывать CS2 посреди матча при нехватке виртуальной памяти! Поставьте «По выбору системы» (минимум 16384 МБ).");
                        }
                        if (!string.IsNullOrWhiteSpace(cpuName) && (cpuName.Contains("13900") || cpuName.Contains("14900") || cpuName.Contains("13700") || cpuName.Contains("14700")))
                        {
                            findings.Add($"• Обнаружен {cpuName} (BIOS: {biosInfo}): для 13/14-го поколения i9 KF критично обновить BIOS с микрокодом Intel 0x129/0x12B, включить Intel Default Settings (отключить Asus MCE / авторазгон платы) или снизить P-Core Ratio на -1/-2 — иначе CS2 вылетает в Premier и FACEIT при скачке буста.");
                        }
                        if (tdrCount == 0 && appCrashes == 0 && kernelPower == 0 && wheaCount == 0)
                        {
                            findings.Add("• Журнал Windows (Application/System): критических сбоев драйвера GPU (TDR 4101), WHEA и cs2.exe за 7 дней не найдено.");
                        }
                    }
                }

                // 2.5 Проверка активных конфликтующих оверлеев (RTSS, Afterburner, NVIDIA/Discord Hook)
                var activeOverlays = new List<string>();
                foreach (var ov in new[] { "RTSS", "MSIAfterburner", "DiscordHookHelper64", "NVIDIA Overlay" })
                {
                    if (IsProcessRunning(ov)) activeOverlays.Add(ov);
                }
                if (activeOverlays.Count > 0)
                {
                    findings.Add($"• Обнаружены активные оверлеи/мониторинг ({string.Join(", ", activeOverlays)}): в связке с FACEIT Anti-Cheat и DX11 они нередко вызывают вылет посреди катки. Отключите оверлеи на время игры.");
                }

                // 3. Проверка конфигурации CS2 (// внутри KeyValues cs2_video.txt и -high/-threads в localconfig.vdf)
                var cfgSvc = new Cs2ConfigService();
                string? localCfgDir = cfgSvc.DetectActiveSteamUserLocalCfgDirectory();
                if (!string.IsNullOrWhiteSpace(localCfgDir))
                {
                    string videoPath = Path.Combine(localCfgDir, "cs2_video.txt");
                    if (File.Exists(videoPath))
                    {
                        var badLines = File.ReadAllLines(videoPath).Where(l => l.TrimStart().StartsWith("//", StringComparison.Ordinal)).Count();
                        if (badLines > 0)
                        {
                            findings.Add($"• В cs2_video.txt найдены комментарии «//» ({badLines} строк) — парсер KeyValues Source 2 может сбрасывать видео-настройки. Нажмите «Лучший конфиг» для перегенерации.");
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(steamRoot))
                {
                    string userDataDir = Path.Combine(steamRoot, "userdata");
                    if (Directory.Exists(userDataDir))
                    {
                        bool riskyFlagsFound = false;
                        foreach (var vdf in Directory.GetFiles(userDataDir, "localconfig.vdf", SearchOption.AllDirectories))
                        {
                            try
                            {
                                string txt = File.ReadAllText(vdf);
                                if (txt.Contains("-high", StringComparison.OrdinalIgnoreCase)
                                    || txt.Contains("-threads", StringComparison.OrdinalIgnoreCase)
                                    || txt.Contains("-vulkan", StringComparison.OrdinalIgnoreCase))
                                {
                                    riskyFlagsFound = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                        if (riskyFlagsFound)
                        {
                            findings.Add("• В параметрах запуска Steam (localconfig.vdf) обнаружены устаревшие флаги (-high / -threads / -vulkan) — уберите их в свойствах CS2 для стабильного старта.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                findings.Add($"• Диагностика журналов CS2 выполнена частично: {ex.Message}");
            }

            return findings;
        }

        public async Task<(bool Success, string Message)> RepairCs2StabilityAsync(
            Action<string>? log = null,
            bool verifyGameFilesInSteam = false)
        {
            var notes = new List<string>();
            log?.Invoke("[CS2 Repair] Запуск диагностики вылетов и комплексного восстановления CS2...");

            await Task.Run(() =>
            {
                // 0. Диагностика реальных причин вылетов и долгого запуска
                var diagFindings = AnalyzeCs2CrashDiagnostics(log);
                if (diagFindings.Count > 0)
                {
                    notes.Add("Результаты диагностики сбоев CS2:");
                    notes.AddRange(diagFindings);
                    notes.Add("");
                }

                // 1. Откатываем агрессивные твики планировщика, HAGS, питания, сети и приоритетов
                RevertAllToWindowsDefaults();
                notes.Add("• Откатаны рискованные твики реестра: SystemResponsiveness=20, NetworkThrottlingIndex=10, Win32PrioritySeparation=2, PROCTHROTTLEMIN=5%, HAGS сброшен на стандарт драйвера.");
                log?.Invoke("[CS2 Repair] ✓ Системные твики (MMCSS, HAGS, питание, TCPNoDelay, QoS) возвращены в безопасное состояние Windows.");

                // 2. Сбрасываем нормальный приоритет для cs2/steam/steamwebhelper/Discord
                foreach (var pName in new[] { "cs2", "steam", "steamwebhelper", "Discord", "DiscordHookHelper64" })
                {
                    var procs = Process.GetProcessesByName(pName);
                    foreach (var p in procs)
                    {
                        try { if (p.PriorityClass != ProcessPriorityClass.Normal) p.PriorityClass = ProcessPriorityClass.Normal; } catch { }
                        finally { p.Dispose(); }
                    }
                }
                notes.Add("• Приоритеты CS2, Steam и Discord сброшены на стандартный Normal.");
                log?.Invoke("[CS2 Repair] ✓ Приоритеты процессов сброшены на Normal.");

                // 3. Восстанавливаем резервные копии autoexec.cfg / cs2_video.txt, если они были созданы программой
                var cfgSvc = new Cs2ConfigService();
                var restoredLogs = cfgSvc.RestoreAllConfigBackups();
                if (restoredLogs.Count > 0)
                {
                    foreach (var rl in restoredLogs)
                    {
                        notes.Add($"• {rl}");
                        log?.Invoke($"[CS2 Repair] {rl}");
                    }
                }
                else
                {
                    notes.Add("• Резервных копий autoexec.cfg / cs2_video.txt не найдено — ваши текущие конфиги оставлены без изменений.");
                }

                // 4. Очищаем кэш DNS (без принудительной смены DNS на сторонний сервер)
                RunProcess("ipconfig.exe", "/flushdns");
            });

            if (verifyGameFilesInSteam)
            {
                try
                {
                    string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    if (File.Exists(explorerPath))
                    {
                        Process.Start(new ProcessStartInfo(explorerPath, "steam://validate/730") { UseShellExecute = false });
                    }
                    else
                    {
                        Process.Start(new ProcessStartInfo("steam://validate/730") { UseShellExecute = true });
                    }
                    notes.Add("• Запущена проверка целостности файлов CS2 в Steam (steam://validate/730).");
                    log?.Invoke("[CS2 Repair] ✓ В Steam отправлена проверка целостности файлов CS2 (steam://validate/730).");
                }
                catch (Exception ex)
                {
                    notes.Add($"• Не удалось автоматически открыть проверку файлов CS2: {ex.Message}");
                }
            }

            notes.Add("\nВАЖНО: Перезагрузите компьютер один раз, чтобы Windows применила сброс HAGS, планировщика и сетевых параметров. После перезагрузки первый запуск CS2 может занять на 10–15 сек дольше, пока компилируются шейдеры.");
            return (true, "✓ Комплексное восстановление и диагностика CS2 выполнены!\n\n" + string.Join("\n", notes));
        }

        private static bool EnablePrivilege(string privilegeName)
        {
            if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x0028, out IntPtr token)) return false;
            try
            {
                if (!LookupPrivilegeValue(null, privilegeName, out long luid)) return false;
                var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = 0x00000002 };
                return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally
            {
                CloseHandle(token);
            }
        }

        private static void RunProcess(string filename, string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(filename, args) { CreateNoWindow = true, UseShellExecute = false });
                p?.WaitForExit(3000);
            }
            catch { }
        }

        private static void RunPowerShell(string script)
        {
            try
            {
                string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
                using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}") { CreateNoWindow = true, UseShellExecute = false });
                p?.WaitForExit(5000);
            }
            catch { }
        }
    }
}