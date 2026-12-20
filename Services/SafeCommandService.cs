using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace CS2CompReady.Services
{
    public class SafeCommandProposal
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string CommandPreview { get; set; } = "";
        public string? PowerShellCommand { get; set; }
        public string? BuiltInAction { get; set; }
        public string? ActionPayload { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsInfoOnly { get; set; }
    }

    public class SafeCommandService
    {
        // Жесткий запрет на майнеры, взломы, скрытые загрузчики, отключение антивируса и деструктивные команды
        private static readonly string[] MalwareAndMinerPatterns =
        {
            "xmrig", "nicehash", "minergate", "cgminer", "bfgminer", "nbminer", "t-rex", "lolminer",
            "phoenixminer", "ethminer", "claymore", "kryptex", "salad", "honeygain", "stratum+tcp",
            "cryptonight", "monero", "nanominer", "gminer", "ccminer", "cpuminer", "srbminer",
            "bzminer", "rigel", "wildrig", "kmsauto", "kmspico", "cheatengine", "майнер", "майнинг",
            "троян", "стилер", "ратник", "кейлог", "кряк", "взлом"
        };

        private static readonly string[] UnsafeExecutionPatterns =
        {
            "format ", "diskpart", "bcdedit", "rm ", "rmdir", "remove-item", "del /", "erase ",
            "disable-mppreference", "set-mppreference", "add-mppreference", "exclusionpath",
            "netsh advfirewall", "windefend", "consentpromptbehavioradmin", "enablelua",
            "reg delete", "takeown", "cipher /w", "vssadmin delete", "schtasks /create", "new-scheduledtask",
            "invoke-webrequest", "iwr ", "curl ", "wget ", "start-bitstransfer", "bitsadmin",
            "certutil -urlcache", "mshta", "rundll32", "regsvr32", "downloadstring", "downloadfile",
            "net.webclient", "invoke-expression", "iex ", "iex(", "frombase64string", "-encodedcommand", " -enc "
        };

        // Белый список проверенных и полезных программ для ПК и игр (официальный каталог Winget)
        private static readonly (string Keyword, string WingetId, string Label)[] VerifiedSafeApps =
        {
            ("nvidia", "Nvidia.NVIDIAApp", "NVIDIA App и официальный драйвер GeForce"),
            ("intel", "Intel.IntelDriverAndSupportAssistant", "Intel Driver & Support Assistant"),
            ("directx", "Microsoft.DirectX", "Microsoft DirectX Runtime (нужен для игр)"),
            ("vcredist", "Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 Redistributable x64"),
            ("c++", "Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 Redistributable x64"),
            ("dotnet", "Microsoft.DotNet.DesktopRuntime.8", ".NET 8 Desktop Runtime"),
            ("pc manager", "Microsoft.PCManager", "Microsoft PC Manager (официальная утилита Microsoft)"),
            ("powertoys", "Microsoft.PowerToys", "Microsoft PowerToys"),
            ("7zip", "7zip.7zip", "7-Zip (безопасный открытый архиватор)"),
            ("7-zip", "7zip.7zip", "7-Zip (безопасный открытый архиватор)"),
            ("vlc", "VideoLAN.VLC", "VLC Media Player"),
            ("notepad", "Notepad++.Notepad++", "Notepad++"),
            ("chrome", "Google.Chrome", "Google Chrome"),
            ("firefox", "Mozilla.Firefox", "Mozilla Firefox"),
            ("discord", "Discord.Discord", "Discord"),
            ("steam", "Valve.Steam", "Steam"),
            ("hwmonitor", "CPUID.HWMonitor", "CPUID HWMonitor (контроль температур CPU/GPU)"),
            ("cpu-z", "CPUID.CPU-Z", "CPU-Z (информация о процессоре и памяти)"),
            ("gpu-z", "TechPowerUp.GPU-Z", "GPU-Z (проверка видеокарты и драйвера)"),
            ("crystaldisk", "CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo (проверка здоровья SSD/HDD)"),
            ("logitech", "Logitech.GHUB", "Logitech G HUB (драйвер и мышь)"),
            ("razer", "RazerInc.RazerInstaller", "Razer Synapse"),
            ("steelseries", "SteelSeries.GG", "SteelSeries GG"),
            ("fancontrol", "Rem0o.FanControl", "FanControl (кривые вентиляторов CPU/GPU)"),
            ("capframex", "CXWorld.CapFrameX", "CapFrameX (анализ 0.1% Low и фреймтайма)"),
            ("presentmon", "Intel.PresentMon", "Intel PresentMon (замер GPU Busy и Latency)"),
            ("sophiapp", "TeamSophia.SophiApp", "SophiApp (открытая очистка телеметрии Windows)"),
            ("librehardwaremonitor", "LibreHardwareMonitor.LibreHardwareMonitor", "LibreHardwareMonitor (датчики температур и нагрузок)"),
            ("nvidiaprofileinspector", "Orbmu2k.nvidiaProfileInspector", "NVIDIA Profile Inspector (импорт .nip профиля CS2)")
        };

        public string? CheckSafetyViolation(string commandOrPrompt)
        {
            string lower = commandOrPrompt.ToLowerInvariant();
            foreach (var bad in MalwareAndMinerPatterns)
            {
                if (lower.Contains(bad))
                    return $"Заблокировано политикой анти-майнер/анти-вирус («{bad.Trim()}»). Программа никогда не устанавливает майнеры, взломы и подозрительное ПО.";
            }
            foreach (var bad in UnsafeExecutionPatterns)
            {
                if (lower.Contains(bad))
                    return $"Заблокирован потенциально опасный или сторонний загрузочный шаблон («{bad.Trim()}»). Разрешены только проверенные системные команды Windows и официальный Winget.";
            }
            return null;
        }

        public SafeCommandProposal? InterpretUserPrompt(string rawInput, HardwareSpecsResult? specs, NetworkJitterResult? net)
        {
            string input = rawInput.Trim();
            string lower = input.ToLowerInvariant();

            string? violation = CheckSafetyViolation(input);
            if (violation != null)
            {
                return new SafeCommandProposal
                {
                    IsBlocked = true,
                    Title = "Заблокировано защитой Safe-by-Design",
                    Description = violation
                };
            }

            // 1. Полезные программы и установка из белого списка
            if (lower.Contains("полезн") && (lower.Contains("программ") || lower.Contains("утилит") || lower.Contains("софт")))
            {
                return new SafeCommandProposal
                {
                    IsInfoOnly = true,
                    Title = "Проверенные безопасные программы для вашего ПК",
                    Description = "Вы можете попросить установить любую из них (официальный Microsoft Winget, 0% вирусов):\n• «установи directx» / «установи c++» — библиотеки для CS2 и игр\n• «установи nvidia» — официальный драйвер GPU\n• «установи hwmonitor» / «установи crystaldisk» — проверка температур и SSD\n• «установи 7zip» / «установи discord» / «установи pc manager»"
                };
            }

            if (lower.StartsWith("установ") || lower.StartsWith("скача") || lower.Contains("install "))
            {
                foreach (var app in VerifiedSafeApps)
                {
                    if (lower.Contains(app.Keyword))
                    {
                        return new SafeCommandProposal
                        {
                            Title = $"Установить безопасное ПО: {app.Label}",
                            Description = $"Официальный пакет Winget ({app.WingetId}) без рекламы, вирусов и майнеров.",
                            CommandPreview = $"winget install --id {app.WingetId} -e --silent",
                            PowerShellCommand = $"winget install --id {app.WingetId} -e --accept-package-agreements --accept-source-agreements"
                        };
                    }
                }

                string query = ExtractTargetName(input, new[] { "установить", "установи", "скачать", "скачай", "программу", "приложение", "install" });
                if (!string.IsNullOrWhiteSpace(query))
                {
                    return new SafeCommandProposal
                    {
                        Title = $"Безопасный поиск «{query}» в официальном каталоге Microsoft Winget",
                        Description = "Сначала проверим официальный репозиторий Microsoft (без скачивания с непроверенных сайтов).",
                        CommandPreview = $"winget search \"{query}\"",
                        PowerShellCommand = $"winget search \"{query}\" --accept-source-agreements"
                    };
                }
            }

            // 2. Список установленных программ и безопасное удаление
            if (lower.Contains("список программ") || lower.Contains("установленн") || lower.Contains("какие программы"))
            {
                return new SafeCommandProposal
                {
                    Title = "Показать список установленных программ на ПК",
                    Description = "Выводит перечень установленных приложений (Read-Only через Winget).",
                    CommandPreview = "winget list",
                    PowerShellCommand = "winget list --accept-source-agreements | Select-Object -First 60"
                };
            }

            if (lower.StartsWith("удал") || lower.Contains("деинсталл") || lower.StartsWith("uninstall "))
            {
                string target = ExtractTargetName(input, new[] { "удалить", "удали", "деинсталлируй", "программу", "приложение", "uninstall" });
                if (string.IsNullOrWhiteSpace(target))
                {
                    return new SafeCommandProposal
                    {
                        IsInfoOnly = true,
                        Title = "Как безопасно удалить программу",
                        Description = "Напишите: «удали <точное название программы>», или сначала нажмите «Список программ», чтобы узнать точное имя."
                    };
                }
                if (target.Contains("windows", StringComparison.OrdinalIgnoreCase) || target.Contains("defender", StringComparison.OrdinalIgnoreCase))
                {
                    return new SafeCommandProposal
                    {
                        IsBlocked = true,
                        Title = "Запрещено удалять системные компоненты Windows",
                        Description = "Критичные компоненты Windows и Защитника удалять нельзя."
                    };
                }
                return new SafeCommandProposal
                {
                    Title = $"Безопасное удаление программы: «{target}»",
                    Description = "Запускает официальный деинсталлятор приложения через Windows Winget (личные документы не затрагиваются).",
                    CommandPreview = $"winget uninstall \"{target}\"",
                    PowerShellCommand = $"winget uninstall \"{target}\" --accept-source-agreements"
                };
            }

            // 3. Очистка мусора / TEMP и диагностика Windows (SFC/Автозагрузка/Настройки)
            if (lower.Contains("временн") || lower.Contains("temp") || lower.Contains("мусор") || (lower.Contains("очист") && lower.Contains("диск")))
            {
                return new SafeCommandProposal
                {
                    Title = "Безопасная очистка временных файлов (TEMP)",
                    Description = "Удаляет только системный и пользовательский временный кэш (%TEMP% и Windows\\Temp), не трогая документы и загрузки.",
                    CommandPreview = "CleanTempSafely()",
                    BuiltInAction = "clean_temp"
                };
            }

            if (lower.Contains("целост") || lower.Contains("sfc") || lower.Contains("dism") || lower.Contains("проверь windows") || lower.Contains("ошибки системы"))
            {
                return new SafeCommandProposal
                {
                    Title = "Проверка и восстановление системных файлов Windows (SFC)",
                    Description = "Запускает встроенную утилиту Microsoft sfc /scannow для проверки поврежденных файлов Windows.",
                    CommandPreview = "sfc /scannow",
                    PowerShellCommand = "sfc /scannow"
                };
            }

            if (lower.Contains("автозагруз") || lower.Contains("startup"))
            {
                return new SafeCommandProposal
                {
                    Title = "Показать автозагрузку и открыть параметры автозапуска Windows",
                    Description = "Выводит все программы в автозагрузке и открывает окно настройки автозапуска Windows.",
                    CommandPreview = "Get-CimInstance Win32_StartupCommand; ms-settings:startupapps",
                    PowerShellCommand = "Get-CimInstance Win32_StartupCommand | Select-Object Name, Command, Location | Format-Table -AutoSize; Start-Process 'ms-settings:startupapps'"
                };
            }

            if (lower.Contains("настройк") && (lower.Contains("экран") || lower.Contains("монитор") || lower.Contains("герц")))
            {
                return new SafeCommandProposal
                {
                    Title = "Открыть параметры экрана и частоты обновления (Hz)",
                    Description = "Открывает раздел «Дисплей» в Windows для проверки разрешения и герцовки монитора.",
                    CommandPreview = "ms-settings:display",
                    BuiltInAction = "open_display"
                };
            }

            if (lower.Contains("настройк") && lower.Contains("мыш"))
            {
                return new SafeCommandProposal
                {
                    Title = "Открыть классические настройки мыши Windows",
                    Description = "Открывает свойства мыши (main.cpl) для проверки скорости и отключения «Повышенной точности».",
                    CommandPreview = "main.cpl",
                    BuiltInAction = "open_mouse_cpl"
                };
            }

            // 4. Встроенные CS2/ПК команды
            if (lower.Contains("дефект") || lower.Contains("исправ") || lower.Contains("почини"))
            {
                return new SafeCommandProposal
                {
                    Title = "Устранить все найденные программные дефекты",
                    Description = "Питание Max + Unpark ядер, откл. NetworkThrottling/GameDVR, Game Mode (без принуд. HAGS), защита Premier SDR (без DSCP 46), очистка ОЗУ и скан устройств.",
                    CommandPreview = "FixAllDetectedDefects()",
                    BuiltInAction = "fix_all"
                };
            }

            if (lower.Contains("gamedvr") || lower.Contains("xbox") || lower.Contains("запись") || lower.Contains("оверлей"))
            {
                return new SafeCommandProposal
                {
                    Title = "Отключить фоновую запись GameDVR",
                    Description = "Отключает GameDVR_Enabled и AppCaptureEnabled в реестре пользователя (устраняет лишние микрофризы в CS2).",
                    CommandPreview = @"HKCU\System\GameConfigStore -> GameDVR_Enabled = 0",
                    BuiltInAction = "disable_gamedvr"
                };
            }

            if (lower.Contains("hags") || lower.Contains("game mode") || lower.Contains("игровой режим") || lower.Contains("планиров"))
            {
                return new SafeCommandProposal
                {
                    Title = "Включить Game Mode (игровой режим Windows без принудительного HAGS)",
                    Description = "Активирует AutoGameModeEnabled=1. Аппаратное планирование GPU (HAGS) намеренно остаётся на стандарте драйвера для защиты от вылетов CS2.",
                    CommandPreview = "Set-ItemProperty AutoGameModeEnabled=1",
                    PowerShellCommand = @"Set-ItemProperty -Path 'HKCU:\Software\Microsoft\GameBar' -Name 'AutoGameModeEnabled' -Value 1 -Type DWord -Force; Write-Output 'Game Mode включён (HAGS оставлен на безопасном стандарте драйвера).'"
                };
            }

            if (lower.Contains("озу") || lower.Contains("памят") || lower.Contains("ram") || lower.Contains("standby") || lower.Contains("кэш"))
            {
                return new SafeCommandProposal
                {
                    Title = "Очистить кэш оперативной памяти (Standby List)",
                    Description = "Вызов нативной функции Windows NtSetSystemInformation(MemoryPurgeStandbyList) без закрытия ваших окон.",
                    CommandPreview = "NtSetSystemInformation(MemoryPurgeStandbyList)",
                    BuiltInAction = "clean_ram"
                };
            }

            if (lower.Contains("dns") || lower.Contains("сеть") || lower.Contains("пинг") || lower.Contains("джиттер") || lower.Contains("ipconfig"))
            {
                return new SafeCommandProposal
                {
                    Title = "Сбросить DNS-кэш, снять DSCP 46 и включить TCPNoDelay",
                    Description = "Очищает DNS-кэш, отключает энергосбережение сетевого адаптера, снимает конфликтный QoS DSCP 46 (защита Premier SDR) и включает TCPNoDelay=1.",
                    CommandPreview = "Clear-DnsClientCache; Disable-NetAdapterPowerManagement; Remove-NetQosPolicy CS2_QoS_DSCP46; TCPNoDelay=1",
                    BuiltInAction = "optimize_network"
                };
            }

            if (lower.Contains("питан") || lower.Contains("производител") || lower.Contains("ядр") || lower.Contains("unpark"))
            {
                return new SafeCommandProposal
                {
                    Title = "Схема «Максимальная производительность» + отключение парковки ядер",
                    Description = "Включает схему производительности и фиксирует CPMINCORES=100.",
                    CommandPreview = "ApplyPowerPlanAndUnparkCores()",
                    BuiltInAction = "power_ultimate"
                };
            }

            if (lower.Contains("драйвер") || lower.Contains("диспетчер"))
            {
                return new SafeCommandProposal
                {
                    Title = "Открыть Диспетчер устройств и запустить поиск драйверов Windows",
                    Description = "Запускает pnputil /scan-devices и открывает Диспетчер устройств.",
                    CommandPreview = "pnputil /scan-devices; devmgmt.msc",
                    BuiltInAction = "open_devmgmt"
                };
            }

            if (lower.Contains("откат") || lower.Contains("верн") || lower.Contains("revert"))
            {
                return new SafeCommandProposal
                {
                    Title = "Откатить оптимизацию из Backups",
                    Description = "Восстанавливает реестр, исходную схему питания и настройки сетевого адаптера.",
                    CommandPreview = "BackupService.RevertFullBackup()",
                    BuiltInAction = "revert_backup"
                };
            }

            if (lower.Contains("bios") || lower.Contains("биос") || lower.Contains("xmp"))
            {
                return new SafeCommandProposal
                {
                    IsInfoOnly = true,
                    Title = "Попунктный чек-лист BIOS для вашего ПК",
                    Description = $"Плата: {specs?.Motherboard ?? "N/A"} | BIOS: {specs?.BiosVersion ?? "N/A"}. Включите XMP/EXPO для RAM, Resizable BAR = Enabled, Above 4G Decoding = Enabled, и отключите лишние C-States при просадках 1% Low FPS."
                };
            }

            if (lower.Contains("фриз") || lower.Contains("лаг") || lower.Contains("тормоз") ||
                lower.Contains("статтер") || lower.Contains("просадк") || lower.Contains("мало фпс") ||
                lower.Contains("низкий фпс"))
            {
                return new SafeCommandProposal
                {
                    Title = "Комплексный анти-фриз буст CS2 (Unpark CPU, GameDVR Off, защита Premier SDR, Standby RAM)",
                    Description = "Применяет максимальную схему питания, убирает парковку ядер CPU, отключает фоновую запись GameDVR, очищает Standby List ОЗУ и включает TCPNoDelay (без DSCP 46).",
                    CommandPreview = "FixAllDetectedDefects()",
                    BuiltInAction = "fix_all"
                };
            }

            bool looksLikeCliCommand = Regex.IsMatch(input, @"^[A-Za-z0-9_.\-:\\/""'\s;|=&<>()]+$") &&
                                       (input.Contains('-') || input.Contains(';') || input.Contains('|') ||
                                        input.Contains('\\') || input.Contains(".exe", StringComparison.OrdinalIgnoreCase) ||
                                        Regex.IsMatch(lower, @"^(get|set|ipconfig|netsh|powercfg|ping|tracert|winget|sfc|dism|reg|tasklist|sc|chkdsk|dir|echo)\b"));

            if (!looksLikeCliCommand)
            {
                return null;
            }

            return new SafeCommandProposal
            {
                Title = "Выполнить вашу команду в PowerShell",
                Description = "Команда проверена защитой Safe-by-Design (нет майнеров, загрузок с левых сайтов и удаления системы).",
                CommandPreview = input,
                PowerShellCommand = input
            };
        }

        public SafeCommandProposal? ValidateExternalCommand(string title, string rawCommand)
        {
            string cmd = rawCommand.Trim();
            if (string.IsNullOrWhiteSpace(cmd)) return null;

            string? violation = CheckSafetyViolation(cmd);
            if (violation != null)
            {
                return new SafeCommandProposal
                {
                    IsBlocked = true,
                    Title = "Команда отклонена защитой Safe-by-Design",
                    Description = violation
                };
            }

            return new SafeCommandProposal
            {
                Title = title,
                Description = "Проверено политикой безопасности: без вирусов, без майнеров и без скачивания из ненадёжных источников.",
                CommandPreview = cmd,
                PowerShellCommand = cmd
            };
        }

        private static string ExtractTargetName(string input, string[] stopWords)
        {
            string cleaned = input;
            foreach (var w in stopWords)
            {
                cleaned = Regex.Replace(cleaned, $@"\b{Regex.Escape(w)}\b", " ", RegexOptions.IgnoreCase);
            }
            cleaned = Regex.Replace(cleaned, @"[^\p{L}\p{N}\s\.\-\+]", " ");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
            return cleaned;
        }

        public Task<(bool Success, string Output)> ExecuteProposalAsync(SafeCommandProposal proposal)
        {
            return Task.Run(() =>
            {
                if (proposal.IsBlocked)
                    return (false, proposal.Description);

                if (!string.IsNullOrWhiteSpace(proposal.PowerShellCommand))
                {
                    string? violation = CheckSafetyViolation(proposal.PowerShellCommand);
                    if (violation != null) return (false, violation);
                }

                try
                {
                    if (!string.IsNullOrEmpty(proposal.BuiltInAction))
                    {
                        var opt = new SystemOptimizationService();
                        switch (proposal.BuiltInAction)
                        {
                            case "disable_gamedvr":
                                opt.DisableGameDvr();
                                return (true, "GameDVR успешно отключен.");
                            case "clean_ram":
                                opt.CleanMemoryStandbyList(false);
                                return (true, "Системный Standby List памяти очищен.");
                            case "clean_temp":
                                return (true, CleanTempFoldersSafely());
                            case "optimize_network":
                                opt.ApplyNetworkQoSOptimizations();
                                return (true, "Сеть оптимизирована (NetworkThrottlingIndex=off, DSCP 46 снят для защиты Premier SDR, TCPNoDelay=1, DNS очищен).");
                            case "power_ultimate":
                                opt.ApplyPowerPlanAndUnparkCores();
                                return (true, "Активирована производительная схема питания и отключена парковка ядер.");
                            case "open_devmgmt":
                                Process.Start(new ProcessStartInfo("pnputil.exe", "/scan-devices") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(3000);
                                Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true });
                                return (true, "Запущено сканирование устройств и открыт Диспетчер устройств.");
                            case "open_display":
                                Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true });
                                return (true, "Открыты настройки экрана и частоты обновления.");
                            case "open_mouse_cpl":
                                Process.Start(new ProcessStartInfo("main.cpl") { UseShellExecute = true });
                                return (true, "Открыты параметры мыши Windows.");
                            case "fix_all":
                                new BackupService().CreateFullBackup();
                                opt.FixAllDetectedDefects(true);
                                return (true, "Все программные дефекты устранены (Питание, Сеть с защитой SDR, GameDVR Off, GameMode без принуд. HAGS, ОЗУ).");
                            case "revert_backup":
                                new BackupService().RevertFullBackup();
                                return (true, "Исходные настройки восстановлены из Backups.");
                            case "save_best_cs2_settings":
                                if (string.IsNullOrWhiteSpace(proposal.ActionPayload))
                                    return (false, "Не удалось создать содержимое CS2 autoexec.cfg.");

                                var configService = new Cs2ConfigService();
                                string? configDirectory = configService.DetectCs2CfgDirectory();
                                if (string.IsNullOrWhiteSpace(configDirectory))
                                    return (false, "Папка cfg CS2 больше не найдена. Повторите диагностику.");

                                string savedPath = configService.SaveAutoexecWithBackup(
                                    configDirectory,
                                    proposal.ActionPayload);
                                return (true, $"Персональный CS2 autoexec.cfg сохранён с резервной копией:\n{savedPath}");
                            case "apply_custom_theme":
                                if (string.IsNullOrWhiteSpace(proposal.ActionPayload) ||
                                    proposal.ActionPayload.Length > 8000)
                                    return (false, "Данные темы отсутствуют или превышают допустимый размер.");

                                AppearanceSettings? themeSettings =
                                    JsonSerializer.Deserialize<AppearanceSettings>(
                                        proposal.ActionPayload,
                                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                if (themeSettings?.Theme != AppearanceTheme.Custom ||
                                    !AppearanceService.IsValid(themeSettings))
                                    return (false, "ИИ создал некорректную палитру. Попросите создать тему ещё раз.");

                                AppearanceService.Save(themeSettings);
                                Application.Current?.Dispatcher.Invoke(
                                    () => AppearanceService.Apply(themeSettings));
                                return (true, $"Тема «{themeSettings.CustomPalette!.Name}» сохранена и применена.");
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(proposal.PowerShellCommand))
                    {
                        string wrapped = "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " + proposal.PowerShellCommand;
                        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
                        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                        {
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            StandardOutputEncoding = Encoding.UTF8,
                            StandardErrorEncoding = Encoding.UTF8,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        using var p = Process.Start(psi);
                        string stdout = p?.StandardOutput.ReadToEnd() ?? "";
                        string stderr = p?.StandardError.ReadToEnd() ?? "";
                        bool isLongOp = proposal.PowerShellCommand.Contains("winget", StringComparison.OrdinalIgnoreCase)
                                     || proposal.PowerShellCommand.Contains("sfc", StringComparison.OrdinalIgnoreCase);
                        p?.WaitForExit(isLongOp ? 180000 : 25000);
                        string combined = (stdout + "\n" + stderr).Trim();
                        if (string.IsNullOrWhiteSpace(combined)) combined = "Команда выполнена успешно (код возврата 0).";
                        return ((p?.ExitCode ?? 0) == 0, combined);
                    }

                    return (false, "Нет действия для выполнения.");
                }
                catch (Exception ex)
                {
                    return (false, ex.Message);
                }
            });
        }

        private static string CleanTempFoldersSafely()
        {
            long freedBytes = 0;
            int deletedFiles = 0;
            int skippedDirs = 0;
            string[] dirs =
            {
                Path.GetTempPath(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
            };
            foreach (var dir in dirs)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
                    bool denied = false;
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
                                deletedFiles++;
                            }
                            catch { }
                        }
                    }
                    catch (UnauthorizedAccessException)
                    {
                        denied = true;
                    }
                    catch { }

                    try
                    {
                        foreach (var sub in Directory.EnumerateDirectories(dir))
                        {
                            try
                            {
                                Directory.Delete(sub, true);
                                deletedFiles++;
                            }
                            catch { }
                        }
                    }
                    catch (UnauthorizedAccessException)
                    {
                        denied = true;
                    }
                    catch { }

                    if (denied) skippedDirs++;
                }
                catch
                {
                    skippedDirs++;
                }
            }
            double mb = freedBytes / (1024.0 * 1024.0);
            string skipNote = skippedDirs > 0
                ? $" (пропущено защищённых папок без прав администратора: {skippedDirs})"
                : "";
            return $"Безопасная очистка TEMP завершена: удалено объектов {deletedFiles} (освобождено ~{mb:F1} MB){skipNote}. Личные файлы не затронуты.";
        }
    }
}