using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CS2CompReady.Services
{
    public enum AdaptiveGpuVendor
    {
        Nvidia,
        Amd,
        Intel,
        Basic,
        Unknown
    }

    public enum AdaptiveGpuTier
    {
        Entry, // GTX 1050/1650/RX 560/Vega/Intel HD/<=4GB VRAM
        Mid,   // GTX 1660/RTX 2060/3050/3060/4050/RX 6600/7600 (6-8GB)
        High   // RTX 3070+/4070+/5070+/RX 6800+/7700+ (>=8-12GB)
    }

    public sealed class AdaptivePcOptimizationProfile
    {
        public string PcSummaryLine { get; init; } = "";
        public string DeviceKindLabel { get; init; } = "";
        public string BoardVendor { get; init; } = "GENERIC";
        public string CleanBoardModel { get; init; } = "";
        public string BiosEnterKey { get; init; } = "Del / F2";
        public AdaptiveGpuVendor GpuVendor { get; init; }
        public AdaptiveGpuTier GpuTier { get; init; }
        public bool IsLegacyNvidiaPreRtx { get; init; }
        public int OptimalThreads { get; init; } = 5;
        public int RecommendedFpsMax { get; init; } = 144;
        public int RecommendedFpsMaxUi { get; init; } = 60;
        public int RecommendedRate { get; init; } = 786432;
        public int RecommendedNetBufferTicks { get; init; }
        public string SteamLaunchOptions { get; init; } = "";
        public string Stage1BiosFaceitText { get; init; } = "";
        public string Stage2DriverWindowsCoolingText { get; init; } = "";
        public string Stage3GpuPanelAndVideoText { get; init; } = "";
        public string Stage4LaunchAndVideoSummary { get; init; } = "";
        public string Stage5AutoexecContent { get; init; } = "";
        public string Full5StageGuideText { get; init; } = "";
    }

    public class AdaptiveProfileService
    {
        public AdaptivePcOptimizationProfile BuildProfile(HardwareSpecsResult? specs, NetworkJitterResult? net)
        {
            specs ??= new HardwareSpecsResult();

            int physCores = specs.CpuCores > 0 ? specs.CpuCores : 4;
            int recFpsMax = Cs2ConfigService.GetRecommendedFpsMax(specs);
            int recFpsUi = Cs2ConfigService.GetRecommendedFpsMaxUi(specs);
            string launchOpts = Cs2ConfigService.BuildSafeSteamLaunchOptions(true, true, true, recFpsMax > 0 ? recFpsMax : 0);

            bool isLaptop = specs.IsLaptop || specs.HasBattery;
            string deviceLabel = isLaptop ? "Ноутбук (с батареей / компактное охлаждение)" : "Стационарный ПК (Desktop)";

            var (vendor, cleanModel, biosKey) = DetectBoardVendor(specs.Motherboard);
            var (gpuVendor, gpuTier, isLegacyPreRtx) = ClassifyGpu(specs);

            bool unstableNet = (net?.Jitter ?? 0) > 3.5 || (net?.PacketLossPercent ?? 0) > 0 || specs.NetworkType == "Wi-Fi";
            int recRate = unstableNet ? 524288 : 786432;
            int recBuffer = unstableNet ? 1 : 0;

            string pcLine = $"{specs.Cpu} ({physCores} яд./{Math.Max(physCores, specs.LogicalProcessors)} пот.) | {specs.Gpu} ({specs.Vram}) | {specs.RamTotalGb} GB DDR ({specs.RamSpeedMhz} MHz) | {specs.ScreenRefreshRateHz} Hz";

            string stage1 = BuildStage1BiosFaceit(specs, vendor, cleanModel, biosKey, isLaptop);
            string stage2 = BuildStage2DriverCoolingNetwork(specs, net, gpuVendor, gpuTier, isLegacyPreRtx, isLaptop);
            string stage3 = BuildStage3GpuControlPanelAndVideo(specs, gpuVendor, gpuTier, isLaptop);
            string stage4 = BuildStage4SteamLaunchAndVideo(specs, launchOpts, gpuVendor, gpuTier);

            var cs2Cfg = new Cs2ConfigService();
            string autoexec = cs2Cfg.BuildAutoexec(specs, net, recFpsMax, unstableNet ? 75 : 60);

            var full = new StringBuilder();
            full.AppendLine("================================================================================");
            full.AppendLine($"ПЕРСОНАЛЬНЫЙ 5-ЭТАПНЫЙ ГАЙД CS2 & FACEIT ДЛЯ ВАШЕГО ПК ({cleanModel})");
            full.AppendLine("================================================================================");
            full.AppendLine($"ПК: {deviceLabel}");
            full.AppendLine($"CPU: {specs.Cpu} ({physCores} яд. / {specs.LogicalProcessors} лог.)");
            full.AppendLine($"GPU: {specs.Gpu} ({specs.Vram}) | Драйвер: {specs.GpuDriverVersion}");
            full.AppendLine($"RAM: {specs.RamTotalGb} GB @ {specs.RamSpeedMhz} MHz | Экран: {specs.CurrentResolution} @ {specs.ScreenRefreshRateHz} Hz");
            full.AppendLine($"Плата: {specs.Motherboard} | BIOS: {specs.BiosVersion}");
            full.AppendLine($"Сеть: {specs.NetworkType} ({specs.NetworkAdapterName})");
            full.AppendLine();
            full.AppendLine(stage1);
            full.AppendLine();
            full.AppendLine(stage2);
            full.AppendLine();
            full.AppendLine(stage3);
            full.AppendLine();
            full.AppendLine(stage4);
            full.AppendLine();
            full.AppendLine("--------------------------------------------------------------------------------");
            full.AppendLine("ЭТАП 5. АВТОГЕНЕРИРУЕМЫЙ AUTOEXEC.CFG И КОМАНДЫ ПОД ВАШ ПК");
            full.AppendLine("--------------------------------------------------------------------------------");
            full.AppendLine(autoexec);

            return new AdaptivePcOptimizationProfile
            {
                PcSummaryLine = pcLine,
                DeviceKindLabel = deviceLabel,
                BoardVendor = vendor,
                CleanBoardModel = cleanModel,
                BiosEnterKey = biosKey,
                GpuVendor = gpuVendor,
                GpuTier = gpuTier,
                IsLegacyNvidiaPreRtx = isLegacyPreRtx,
                OptimalThreads = physCores,
                RecommendedFpsMax = recFpsMax,
                RecommendedFpsMaxUi = recFpsUi,
                RecommendedRate = recRate,
                RecommendedNetBufferTicks = recBuffer,
                SteamLaunchOptions = launchOpts,
                Stage1BiosFaceitText = stage1,
                Stage2DriverWindowsCoolingText = stage2,
                Stage3GpuPanelAndVideoText = stage3,
                Stage4LaunchAndVideoSummary = stage4,
                Stage5AutoexecContent = autoexec,
                Full5StageGuideText = full.ToString()
            };
        }

        public (int UpdatedProfiles, List<string> Logs) ApplyCs2LaunchOptionsToSteam(string launchOptions)
        {
            var logs = new List<string>();
            int updated = 0;

            try
            {
                var steamRoots = Cs2ConfigService.GetAllSteamLibraryPaths()
                    .Where(p => Directory.Exists(Path.Combine(p, "userdata")))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (steamRoots.Count == 0)
                {
                    logs.Add("ℹ Папка Steam\\userdata не найдена — скопируйте параметры вручную в Свойства CS2.");
                    return (0, logs);
                }

                string backupDir = AppInstallService.BackupsDir;
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);

                foreach (var root in steamRoots)
                {
                    string userdata = Path.Combine(root, "userdata");
                    foreach (var userDir in Directory.EnumerateDirectories(userdata))
                    {
                        string vdfPath = Path.Combine(userDir, "config", "localconfig.vdf");
                        if (!File.Exists(vdfPath)) continue;

                        try
                        {
                            string original = File.ReadAllText(vdfPath, Encoding.UTF8);
                            if (TryPatchSteam730LaunchOptions(original, launchOptions, out string updatedVdf))
                            {
                                string uid = Path.GetFileName(userDir);
                                File.Copy(vdfPath, Path.Combine(backupDir, $"localconfig_{uid}_prev.vdf"), true);
                                File.WriteAllText(vdfPath, updatedVdf, new UTF8Encoding(false));
                                updated++;
                                logs.Add($"✓ Параметры запуска CS2 записаны в Steam (аккаунт {uid}): {launchOptions}");
                            }
                        }
                        catch (Exception ex)
                        {
                            logs.Add($"⚠ Не удалось обновить {vdfPath}: {ex.Message}");
                        }
                    }
                }

                if (updated > 0)
                {
                    logs.Add("ℹ Если Steam сейчас открыт, перезапустите клиент Steam один раз, чтобы он подхватил новые параметры запуска.");
                }
                else
                {
                    logs.Add("ℹ Секция AppID 730 (CS2) не найдена в localconfig.vdf — параметры скопированы в буфер обмена (Ctrl+V в Steam).");
                }
            }
            catch (Exception ex)
            {
                logs.Add($"⚠ Steam localconfig: {ex.Message}");
            }

            return (updated, logs);
        }

        public string SaveGuideReportToDisk(AdaptivePcOptimizationProfile profile)
        {
            string backupDir = AppInstallService.BackupsDir;
            if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
            string filePath = Path.Combine(backupDir, "PC_FACEIT_CS2_Adaptive_Guide.txt");
            File.WriteAllText(filePath, profile.Full5StageGuideText, new UTF8Encoding(false));
            return filePath;
        }

        private static bool TryPatchSteam730LaunchOptions(string vdfText, string launchOptions, out string result)
        {
            result = vdfText;
            // Ищем блок "apps" -> "730" -> { ... } с корректным подсчётом фигурных скобок
            var m = Regex.Match(vdfText, "\"730\"\\s*\\{");
            if (!m.Success) return false;

            int braceStart = vdfText.IndexOf('{', m.Index);
            if (braceStart < 0) return false;

            int depth = 0;
            bool inQuotes = false;
            int braceEnd = -1;
            for (int i = braceStart; i < vdfText.Length; i++)
            {
                char ch = vdfText[i];
                if (ch == '"' && (i == 0 || vdfText[i - 1] != '\\'))
                    inQuotes = !inQuotes;
                if (inQuotes) continue;

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        braceEnd = i;
                        break;
                    }
                }
            }

            if (braceEnd <= braceStart) return false;

            string escapedLaunch = launchOptions.Replace("\\", "\\\\").Replace("\"", "\\\"");
            string blockBody = vdfText.Substring(braceStart + 1, braceEnd - braceStart - 1);
            var existingLaunch = Regex.Match(blockBody, "([ \\t]*)\"LaunchOptions\"\\s+\"([^\"]*)\"");

            string newBlockBody;
            if (existingLaunch.Success)
            {
                string indent = existingLaunch.Groups[1].Value;
                newBlockBody = blockBody.Substring(0, existingLaunch.Index)
                             + $"{indent}\"LaunchOptions\"\t\t\"{escapedLaunch}\""
                             + blockBody.Substring(existingLaunch.Index + existingLaunch.Length);
            }
            else
            {
                // Определяем отступ внутри блока 730
                var indentMatch = Regex.Match(blockBody, "\\r?\\n([ \\t]+)\"");
                string indent = indentMatch.Success ? indentMatch.Groups[1].Value : "\t\t\t\t\t\t";
                newBlockBody = $"{Environment.NewLine}{indent}\"LaunchOptions\"\t\t\"{escapedLaunch}\"" + blockBody;
            }

            result = vdfText.Substring(0, braceStart + 1) + newBlockBody + vdfText.Substring(braceEnd);
            return true;
        }

        private static string BuildStage1BiosFaceit(
            HardwareSpecsResult s,
            string vendor,
            string cleanModel,
            string biosKey,
            bool isLaptop)
        {
            var sb = new StringBuilder();
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine($"ЭТАП 1. НАСТРОЙКА BIOS И ТРЕБОВАНИЯ FACEIT ANTI-CHEAT ({cleanModel})");
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine($"Вход в BIOS для {vendor}: при перезагрузке нажимайте {biosKey}.");
            sb.AppendLine();

            string sbStatus = s.SecureBootEnabled switch
            {
                true => "✓ УЖЕ ВКЛЮЧЁН (OK для FACEIT AC)",
                false => "⚠ ВЫКЛЮЧЕН — ОБЯЗАТЕЛЬНО включите Secure Boot: Enabled для FACEIT AC!",
                null => "Проверьте: Secure Boot Control = Enabled (требуется FACEIT AC на Win 11)"
            };
            sb.AppendLine($"1. Secure Boot (Security / Boot): {sbStatus}");

            string tpmStatus = s.TpmEnabled switch
            {
                true => "✓ TPM 2.0 АКТИВЕН И ГОТОВ (OK для FACEIT AC)",
                false => "⚠ ОТКЛЮЧЁН / НЕ ГОТОВ — включите Security Device / TPM 2.0 / fTPM / Intel PTT!",
                null => "Проверьте: Trusted Computing / fTPM / Intel PTT = Enabled (обязательно для FACEIT AC)"
            };
            sb.AppendLine($"2. TPM 2.0 (Advanced -> Trusted Computing): {tpmStatus}");

            bool isAmdCpu = s.Cpu.Contains("AMD", StringComparison.OrdinalIgnoreCase) || s.Cpu.Contains("Ryzen", StringComparison.OrdinalIgnoreCase);
            string virtName = isAmdCpu ? "SVM Mode (AMD-V)" : "Intel Virtualization Technology (VT-x)";
            string vbsNote = s.VbsHvciEnabled
                ? "Сейчас VBS/Изоляция ядра ВКЛ — оставьте виртуализацию Enabled, если FACEIT AC её требует."
                : "Сейчас VBS ВЫКЛ — минимальный инпут-лаг! Включайте виртуализацию только если FACEIT AC запросит Core Isolation.";
            sb.AppendLine($"3. Виртуализация ({virtName}) и VBS: {vbsNote}");
            sb.AppendLine($"4. {(isAmdCpu ? "SME / Hardware AES" : "Intel AES-NI")}: Enabled (аппаратное ускорение шифрования античита и сети).");

            if (s.RamSpeedMhz > 0 && s.RamSpeedMhz < 2666 && !isLaptop)
            {
                sb.AppendLine($"5. Память XMP / EXPO [⚠ {s.RamSpeedMhz} MHz]: На вашей настольной плате память работает на базовой частоте! Включите XMP / D.O.C.P / EXPO в BIOS для +10–25% 1% Low FPS.");
            }
            else if (isLaptop && s.RamSpeedMhz > 0 && s.RamSpeedMhz <= 2666)
            {
                sb.AppendLine($"5. Память ({s.RamSpeedMhz} MHz, {s.RamTotalGb} GB): Ноутбучный контроллер (JEDEC {s.RamSpeedMhz} MHz); убедитесь, что работают 2 планки в Dual-Channel (дополнительно XMP на большинстве ноутбуков заблокирован).");
            }
            else
            {
                sb.AppendLine($"5. Память XMP / EXPO [✓ {s.RamSpeedMhz} MHz]: Высокая частота памяти уже активна.");
            }

            sb.AppendLine("6. Загрузка и задержка: Network Stack = Disabled, Fast Boot = Enabled, Above 4G Decoding & Resizable BAR = Enabled (при наличии в PCI Subsystem).");
            sb.AppendLine("7. Стабильность частоты CPU: C-States = Auto/Disabled (если ловите микрофризы в перестрелках — отключите энергосбережение ядер).");
            if (isLaptop)
            {
                sb.AppendLine("8. Тачпад (Internal Pointing Device — по желанию): Disabled, чтобы не задевать ладонью при фликах на внешней мышке.");
            }
            sb.AppendLine("Сохранение BIOS: F10 -> Save Changes and Exit.");
            return sb.ToString().TrimEnd();
        }

        private static string BuildStage2DriverCoolingNetwork(
            HardwareSpecsResult s,
            NetworkJitterResult? net,
            AdaptiveGpuVendor gpuVendor,
            AdaptiveGpuTier gpuTier,
            bool isLegacyPreRtx,
            bool isLaptop)
        {
            var sb = new StringBuilder();
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine("ЭТАП 2. ВИДЕОДРАЙВЕР, СЕТЬ, ОХЛАЖДЕНИЕ И WINDOWS");
            sb.AppendLine("--------------------------------------------------------------------------------");

            if (gpuVendor == AdaptiveGpuVendor.Basic || s.HasBasicMicrosoftAdapter)
            {
                sb.AppendLine("1. Драйвер GPU [⚠ КРИТИЧНО]: Обнаружен Базовый видеоадаптер без драйвера! Скачайте официальный драйвер NVIDIA/AMD — сейчас игра идёт без 3D-ускорения.");
            }
            else if (gpuVendor == AdaptiveGpuVendor.Nvidia && isLegacyPreRtx)
            {
                sb.AppendLine($"1. Драйвер NVIDIA ({s.Gpu} — серия GTX 900/10xx): НЕ устанавливайте тяжёлый NVIDIA App / GeForce Experience (даёт лишнюю нагрузку и оверлей). Ставьте ТОЛЬКО «Графический драйвер NVIDIA» через Выборочную установку + галочку «Выполнить чистую установку» (текущий драйвер: {s.GpuDriverVersion}).");
            }
            else if (gpuVendor == AdaptiveGpuVendor.Nvidia)
            {
                sb.AppendLine($"1. Драйвер NVIDIA ({s.Gpu}): Рекомендуется чистый Game Ready Driver (Выборочная установка -> Графический драйвер + PhysX, без лишнего оверлея, драйвер {s.GpuDriverVersion}).");
            }
            else if (gpuVendor == AdaptiveGpuVendor.Amd)
            {
                sb.AppendLine($"1. Драйвер AMD ({s.Gpu}): При установке Adrenalin выберите режим «Driver Only» или «Minimal Install» (включите только Anti-Lag).");
            }
            else
            {
                sb.AppendLine($"1. Драйвер графики ({s.Gpu}): Обновите драйвер графики и чипсета с сайта производителя (кнопка «🌐 Скачать драйверы» выше).");
            }

            if (s.NetworkType == "Wi-Fi")
            {
                string jText = net != null ? $" (замер джиттера ±{net.Jitter:F2} ms, потери {net.PacketLossPercent:F1}%)" : "";
                sb.AppendLine($"2. Сеть [⚠ Wi-Fi: {s.NetworkAdapterName}]{jText}: Wi-Fi на FACEIT создаёт скачки джиттера и потери тиков. По возможности подключите кабель Ethernet (LAN). Пока играете по Wi-Fi — в autoexec автоматически поставлен защитный буфер cl_net_buffer_ticks 1.");
            }
            else
            {
                sb.AppendLine($"2. Сеть [✓ Ethernet LAN: {s.NetworkAdapterName}]: Кабельное подключение активно! Автоматически выбран минимальный буфер cl_net_buffer_ticks 0 и rate 786432.");
            }

            int physCores = s.CpuCores > 0 ? s.CpuCores : 4;
            string cpuPressureNote = physCores <= 4
                ? $"т.к. {s.Cpu} имеет {physCores} физ. ядер и FACEIT AC забирает ~5–10% CPU"
                : "чтобы освободить L3-кэш и фоновую полосу ОЗУ";
            sb.AppendLine($"3. Windows, мышь и Discord: Кнопка «🚀 БУСТ ПК» уже отключает GameDVR, акселерацию мыши (1:1), NetworkThrottling и переводит Discord в пониженный приоритет CPU (+ отключение аппаратного ускорения). Перед FACEIT закрывайте браузеры/торренты, {cpuPressureNote}.");

            if (isLaptop)
            {
                sb.AppendLine($"4. Ноутбук — питание и охлаждение: {(s.IsPluggedIn ? "Зарядка подключена ✓" : "⚠ ПОДКЛЮЧИТЕ ЗАРЯДКУ!")} Всегда играйте от сети и контролируйте температуру CPU (при >= 90°C включайте тепловую защиту 99%).");
            }
            else
            {
                sb.AppendLine("4. Стационарный ПК — питание и видеокабель: схема «Максимальная производительность» (100% без ограничений); проверьте, что кабель монитора воткнут напрямую в дискретную видеокарту, а не в материнскую плату.");
            }
            return sb.ToString().TrimEnd();
        }

        private static string BuildStage3GpuControlPanelAndVideo(
            HardwareSpecsResult s,
            AdaptiveGpuVendor gpuVendor,
            AdaptiveGpuTier gpuTier,
            bool isLaptop)
        {
            var sb = new StringBuilder();
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine($"ЭТАП 3. НАСТРОЙКИ 3D-ПАНЕЛИ И ГРАФИКИ В CS2 ПОД {s.Gpu}");
            sb.AppendLine("--------------------------------------------------------------------------------");

            if (gpuVendor == AdaptiveGpuVendor.Nvidia)
            {
                string lowLatencyVal = gpuTier == AdaptiveGpuTier.Entry ? "Вкл (On)" : "Вкл / Ультра (если без Reflex)";
                sb.AppendLine("Панель управления NVIDIA -> Управление параметрами 3D -> Программные настройки -> cs2.exe:");
                sb.AppendLine("  • Режим управления электропитанием: Предпочтителен режим максимальной производительности");
                sb.AppendLine($"  • Режим низкой задержки (Low Latency Mode): {lowLatencyVal}");
                sb.AppendLine("  • Фильтрация текстур — качество: Высокая производительность");
                sb.AppendLine("  • Вертикальный синхроимпульс (V-Sync): Выкл");
                sb.AppendLine("  • Потоковая оптимизация: Вкл");
            }
            else if (gpuVendor == AdaptiveGpuVendor.Amd)
            {
                sb.AppendLine("AMD Software: Adrenalin Edition -> Игры -> Counter-Strike 2:");
                sb.AppendLine("  • Radeon Anti-Lag: Включено (Anti-Lag 2 в игре при поддержке)");
                sb.AppendLine("  • Качество фильтрации текстур: Производительность");
                sb.AppendLine("  • Ждать вертикального обновления: Всегда выключено");
                sb.AppendLine("  • Оптимизация формата поверхности: Включено");
            }
            else
            {
                sb.AppendLine("Настройки 3D-графики: выберите «Высокая производительность» для cs2.exe и отключите V-Sync.");
            }

            sb.AppendLine();
            sb.AppendLine($"Рекомендованный пресет графики ВНУТРИ CS2 (класс: {TierLabel(gpuTier)}, экран {s.ScreenRefreshRateHz} Hz):");
            sb.AppendLine("  • Режим отображения: На весь экран (Fullscreen — обязательно для минимального Input Lag!)");

            if (gpuTier == AdaptiveGpuTier.Entry)
            {
                sb.AppendLine("  • Разрешение: 1280x960 (4:3, растянутое) или 1600x900 (максимальный стабильный FPS и заметные модели)");
                sb.AppendLine($"  • {(gpuVendor == AdaptiveGpuVendor.Nvidia ? "NVIDIA Reflex" : "Режим низкой задержки")}: {(gpuVendor == AdaptiveGpuVendor.Nvidia ? "Включено + Ускорение" : "Включено")}");
                sb.AppendLine("  • Сглаживание (MSAA): Нет (или CMAA2 только при запасе FPS)");
                sb.AppendLine("  • Общее качество теней: Среднее или Низкое (видно тени игроков без просадки 1% Low)");
                sb.AppendLine("  • Детализация моделей/текстур, частиц, шейдеров: Низкое | Ambient Occlusion: Выкл | HDR: Производительность");
            }
            else if (gpuTier == AdaptiveGpuTier.Mid)
            {
                sb.AppendLine("  • Разрешение: 1280x960 (4:3, растянутое) или 1920x1080 (под ваш вкус)");
                sb.AppendLine($"  • {(gpuVendor == AdaptiveGpuVendor.Nvidia ? "NVIDIA Reflex" : "Режим низкой задержки")}: {(gpuVendor == AdaptiveGpuVendor.Nvidia ? "Включено + Ускорение" : "Включено")}");
                sb.AppendLine("  • Сглаживание (MSAA): 2x MSAA или CMAA2 (чёткие края без мыла)");
                sb.AppendLine("  • Общее качество теней: Высокое (макс. преимущество по теням соперников)");
                sb.AppendLine("  • Текстуры/Модели: Среднее | Частицы/Шейдеры: Низкое | Ambient Occlusion: Среднее (по желанию) | HDR: Производительность");
            }
            else
            {
                sb.AppendLine("  • Разрешение: 1280x960 / 1440x1080 (4:3) или 1920x1080 Нативное");
                sb.AppendLine($"  • {(gpuVendor == AdaptiveGpuVendor.Nvidia ? "NVIDIA Reflex" : "Режим низкой задержки")}: Включено + Ускорение");
                sb.AppendLine("  • Сглаживание (MSAA): 4x MSAA");
                sb.AppendLine("  • Общее качество теней: Высокое | Динамические тени: Все");
                sb.AppendLine("  • Детализация моделей/текстур: Высокое или Среднее | Частицы/Шейдеры: Низкое (меньше дыма/бликов) | HDR: Качество/Производительность");
            }

            if (isLaptop && gpuTier == AdaptiveGpuTier.Entry)
            {
                sb.AppendLine("  • Совет для ноутбука: в autoexec поставлен fps_max_ui 60, чтобы меню CS2 не грело видеокарту вхолостую.");
            }
            return sb.ToString().TrimEnd();
        }

        private static string BuildStage4SteamLaunchAndVideo(
            HardwareSpecsResult s,
            string launchOptions,
            AdaptiveGpuVendor gpuVendor,
            AdaptiveGpuTier gpuTier)
        {
            var sb = new StringBuilder();
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine("ЭТАП 4. БЕЗОПАСНЫЕ ПАРАМЕТРЫ ЗАПУСКА STEAM ДЛЯ CS2");
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine($"Подобрано под {s.Cpu} и Source 2 (без устаревших флагов -high и -threads):");
            sb.AppendLine(launchOptions);
            sb.AppendLine("• НЕ используйте -high и -threads в CS2 (движок Source 2 сам управляет потоками; -high вызывает микрофризы ввода и звука).");
            sb.AppendLine("• НЕ добавляйте -allow_third_party_software на FACEIT (конфликт с доверенным режимом/античитом).");
            sb.AppendLine($"• Автоматически применено под класс GPU ({TierLabel(gpuTier)}, {gpuVendor}) и экран {s.ScreenRefreshRateHz} Hz.");
            return sb.ToString().TrimEnd();
        }

        private static string TierLabel(AdaptiveGpuTier tier) => tier switch
        {
            AdaptiveGpuTier.Entry => "Начальный/Базовый (приоритет FPS)",
            AdaptiveGpuTier.Mid => "Средний/Оптимальный (FPS + Тени)",
            AdaptiveGpuTier.High => "Мощный/Киберспорт (макс. чёткость и FPS)",
            _ => "Оптимальный"
        };

        private static (AdaptiveGpuVendor Vendor, AdaptiveGpuTier Tier, bool IsLegacyPreRtx) ClassifyGpu(HardwareSpecsResult s)
        {
            string gpu = (s.Gpu ?? "").ToUpperInvariant();
            int vram = s.VramGb > 0 ? s.VramGb : ParseVramGb(s.Vram);

            if (s.HasBasicMicrosoftAdapter || gpu.Contains("BASIC") || gpu.Contains("БАЗОВЫЙ") || gpu.Contains("НУЖЕН ДРАЙВЕР"))
                return (AdaptiveGpuVendor.Basic, AdaptiveGpuTier.Entry, false);

            if (gpu.Contains("NVIDIA") || gpu.Contains("GEFORCE") || gpu.Contains("GTX") || gpu.Contains("RTX"))
            {
                bool legacy = gpu.Contains("GTX 9") || gpu.Contains("GTX 10") || gpu.Contains("MX1") || gpu.Contains("MX2") || gpu.Contains("MX3") || gpu.Contains("GTX 7");
                bool isHigh = gpu.Contains("RTX 3070") || gpu.Contains("RTX 3080") || gpu.Contains("RTX 3090")
                           || gpu.Contains("RTX 4070") || gpu.Contains("RTX 4080") || gpu.Contains("RTX 4090")
                           || gpu.Contains("RTX 5070") || gpu.Contains("RTX 5080") || gpu.Contains("RTX 5090")
                           || vram >= 10;
                bool isEntry = gpu.Contains("GTX 1050") || gpu.Contains("GTX 1030") || gpu.Contains("GTX 1650")
                            || gpu.Contains("GTX 950") || gpu.Contains("GTX 960") || gpu.Contains("MX")
                            || (vram > 0 && vram <= 4 && !gpu.Contains("RTX 3050") && !gpu.Contains("RTX 4050"));

                var tier = isHigh ? AdaptiveGpuTier.High : isEntry ? AdaptiveGpuTier.Entry : AdaptiveGpuTier.Mid;
                return (AdaptiveGpuVendor.Nvidia, tier, legacy);
            }

            if (gpu.Contains("AMD") || gpu.Contains("RADEON"))
            {
                bool isHigh = gpu.Contains("RX 6800") || gpu.Contains("RX 6900") || gpu.Contains("RX 7700")
                           || gpu.Contains("RX 7800") || gpu.Contains("RX 7900") || vram >= 10;
                bool isEntry = gpu.Contains("VEGA") || gpu.Contains("RX 550") || gpu.Contains("RX 560")
                            || gpu.Contains("R7 ") || gpu.Contains("R5 ") || (vram > 0 && vram <= 4);

                var tier = isHigh ? AdaptiveGpuTier.High : isEntry ? AdaptiveGpuTier.Entry : AdaptiveGpuTier.Mid;
                return (AdaptiveGpuVendor.Amd, tier, false);
            }

            if (gpu.Contains("INTEL"))
            {
                var tier = gpu.Contains("ARC") && vram >= 6 ? AdaptiveGpuTier.Mid : AdaptiveGpuTier.Entry;
                return (AdaptiveGpuVendor.Intel, tier, false);
            }

            return (AdaptiveGpuVendor.Unknown, vram >= 8 ? AdaptiveGpuTier.Mid : AdaptiveGpuTier.Entry, false);
        }

        private static int ParseVramGb(string? vram)
        {
            if (string.IsNullOrWhiteSpace(vram)) return 4;
            var m = Regex.Match(vram, @"(\d+)");
            return m.Success && int.TryParse(m.Groups[1].Value, out int gb) ? gb : 4;
        }

        private static (string Vendor, string CleanModel, string BiosKey) DetectBoardVendor(string? motherboard)
        {
            string raw = (motherboard ?? "").Trim();
            string up = raw.ToUpperInvariant();

            string vendor = "GENERIC";
            string key = "Del / F2";
            if (up.Contains("ASUS")) { vendor = "ASUS"; key = "F2 или Del (F7 — Advanced Mode)"; }
            else if (up.Contains("MSI") || up.Contains("MICRO-STAR")) { vendor = "MSI"; key = "Del (F7 — Advanced Mode)"; }
            else if (up.Contains("GIGABYTE")) { vendor = "GIGABYTE"; key = "Del (F2 — Advanced Mode)"; }
            else if (up.Contains("ASROCK")) { vendor = "ASROCK"; key = "F2 или Del (F6 — Advanced Mode)"; }
            else if (up.Contains("LENOVO")) { vendor = "LENOVO"; key = "F2 или Fn+F2 (кнопка Novo)"; }
            else if (up.Contains("HEWLETT") || up.StartsWith("HP")) { vendor = "HP"; key = "F10 (Esc -> F10)"; }
            else if (up.Contains("DELL")) { vendor = "DELL"; key = "F2"; }
            else if (up.Contains("ACER")) { vendor = "ACER"; key = "F2"; }

            string cleanModel = Regex.Replace(
                raw,
                @"(ASUSTeK\s+COMPUTER\s+INC\.?|ASUS|Micro-Star\s+International\s+Co\.,?\s*Ltd\.?|Gigabyte\s+Technology\s+Co\.,?\s*Ltd\.?|ASRock|LENOVO|Dell\s+Inc\.?|Hewlett-Packard|HP|Acer|Inc\.?|Corp\.?)",
                "",
                RegexOptions.IgnoreCase).Trim(' ', ',', '.', '-', '_');

            if (string.IsNullOrWhiteSpace(cleanModel) ||
                cleanModel.Contains("O.E.M", StringComparison.OrdinalIgnoreCase) ||
                cleanModel.Contains("Default string", StringComparison.OrdinalIgnoreCase) ||
                cleanModel.Contains("Не определена", StringComparison.OrdinalIgnoreCase))
            {
                cleanModel = string.IsNullOrWhiteSpace(raw) ? "Ваш ПК" : raw;
            }

            return (vendor, cleanModel, key);
        }
    }
}
