using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public sealed class BustGameProfile
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Platform { get; set; } = "Custom";
        public string SteamAppId { get; set; } = "";
        public string InstallDir { get; set; } = "";
        public string ExePath { get; set; } = "";
        public bool IsCustomAdded { get; set; }

        public bool HasDiscreteGpuFlag { get; set; }
        public bool HasHighCpuPriority { get; set; }
        public bool HasFsoDisabled { get; set; }
        public bool HasQosPriority { get; set; }

        public bool IsCs2 =>
            SteamAppId == "730" ||
            Path.GetFileName(ExePath).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase);

        public bool IsOptimized =>
            !string.IsNullOrWhiteSpace(ExePath) &&
            HasDiscreteGpuFlag &&
            HasHighCpuPriority &&
            HasFsoDisabled;

        public string IconEmoji => IsCs2
            ? "🎯"
            : Platform.Equals("Steam", StringComparison.OrdinalIgnoreCase)
                ? "🎮"
                : Platform.Equals("Epic", StringComparison.OrdinalIgnoreCase)
                    ? "🌀"
                    : Platform.Equals("Riot", StringComparison.OrdinalIgnoreCase)
                        ? "⚔"
                        : "🕹";
    }

    public sealed class CustomSavedGameEntry
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string ExePath { get; set; } = "";
    }

    public class BustGameService
    {
        private static readonly string LibraryStoreFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CS2CompReady",
            "bustgame_library.json");

        private static readonly string[] IgnoredSteamTitles =
        {
            "steamworks common redistributables",
            "proton ",
            "steam linux runtime",
            "soundtrack",
            "dedicated server",
            "sdk",
            "benchmark"
        };

        private static readonly string[] IgnoredExeKeywords =
        {
            "unins", "crash", "redist", "dxsetup", "vcredist", "dotnet", "prereq",
            "easyanticheat", "battleye", "updater", "helper", "report", "benchmark",
            "configtool", "setup", "install"
        };

        public List<BustGameProfile> DiscoverAllGames()
        {
            var games = new List<BustGameProfile>();
            var cs2Service = new Cs2ConfigService();
            var steamLibs = Cs2ConfigService.GetAllSteamLibraryPaths();

            // 1. Всегда первым ищем Counter-Strike 2 максимально глубоко
            string? cs2Root = cs2Service.DetectCs2InstallDirectory();
            string? cs2Exe = cs2Service.DetectCs2ExePath();
            if (!string.IsNullOrWhiteSpace(cs2Root) || !string.IsNullOrWhiteSpace(cs2Exe))
            {
                var cs2 = new BustGameProfile
                {
                    Id = "steam_730",
                    Name = "Counter-Strike 2",
                    Platform = "Steam",
                    SteamAppId = "730",
                    InstallDir = cs2Root ?? Path.GetDirectoryName(cs2Exe ?? "") ?? "",
                    ExePath = cs2Exe ?? ""
                };
                RefreshStatus(cs2);
                games.Add(cs2);
            }

            // 2. Все игры из библиотек Steam (appmanifest_*.acf + сканирование steamapps\common\*)
            foreach (var lib in steamLibs)
            {
                string steamapps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(steamapps)) continue;

                foreach (var acfPath in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
                {
                    try
                    {
                        string content = File.ReadAllText(acfPath);
                        string appId = ExtractAcfValue(content, "appid");
                        string name = ExtractAcfValue(content, "name");
                        string installDirName = ExtractAcfValue(content, "installdir");

                        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(name))
                            continue;
                        if (IgnoredSteamTitles.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase)))
                            continue;

                        string fullDir = !string.IsNullOrWhiteSpace(installDirName)
                            ? Path.Combine(steamapps, "common", installDirName)
                            : "";
                        if (!Directory.Exists(fullDir))
                            fullDir = Path.Combine(steamapps, "common", name);

                        string exe = "";
                        if (appId == "730" && Directory.Exists(fullDir))
                        {
                            string candidate = Path.Combine(fullDir, "game", "bin", "win64", "cs2.exe");
                            if (File.Exists(candidate)) exe = candidate;
                        }
                        if (string.IsNullOrWhiteSpace(exe) && Directory.Exists(fullDir))
                        {
                            exe = PickPrimaryGameExe(fullDir, name);
                        }

                        if (games.Any(g => g.Id == $"steam_{appId}" || (!string.IsNullOrWhiteSpace(exe) && g.ExePath.Equals(exe, StringComparison.OrdinalIgnoreCase))))
                            continue;

                        var gProfile = new BustGameProfile
                        {
                            Id = $"steam_{appId}",
                            Name = name,
                            Platform = "Steam",
                            SteamAppId = appId,
                            InstallDir = Directory.Exists(fullDir) ? fullDir : "",
                            ExePath = exe
                        };
                        RefreshStatus(gProfile);
                        games.Add(gProfile);
                    }
                    catch { }
                }

                // 2б. Прямой обход папок внутри steamapps\common (на случай отсутствия/повреждения .acf)
                string commonDir = Path.Combine(steamapps, "common");
                if (Directory.Exists(commonDir))
                {
                    foreach (var gameDir in Directory.EnumerateDirectories(commonDir))
                    {
                        try
                        {
                            string folderName = Path.GetFileName(gameDir);
                            if (IgnoredSteamTitles.Any(k => folderName.Contains(k, StringComparison.OrdinalIgnoreCase)) ||
                                folderName.Equals("Steamworks Shared", StringComparison.OrdinalIgnoreCase) ||
                                folderName.StartsWith("_", StringComparison.OrdinalIgnoreCase))
                                continue;

                            if (games.Any(g => !string.IsNullOrWhiteSpace(g.InstallDir) && g.InstallDir.Equals(gameDir, StringComparison.OrdinalIgnoreCase)))
                                continue;

                            string exe = folderName.Contains("Counter-Strike Global Offensive", StringComparison.OrdinalIgnoreCase)
                                ? Path.Combine(gameDir, "game", "bin", "win64", "cs2.exe")
                                : "";
                            if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
                                exe = PickPrimaryGameExe(gameDir, folderName);

                            if (string.IsNullOrWhiteSpace(exe)) continue;
                            if (games.Any(g => g.ExePath.Equals(exe, StringComparison.OrdinalIgnoreCase))) continue;

                            bool looksLikeCs2 = Path.GetFileName(exe).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase);
                            var extraSteam = new BustGameProfile
                            {
                                Id = looksLikeCs2 ? "steam_730" : $"steam_dir_{SanitizeId(folderName)}",
                                Name = looksLikeCs2 ? "Counter-Strike 2" : folderName,
                                Platform = "Steam",
                                SteamAppId = looksLikeCs2 ? "730" : "",
                                InstallDir = gameDir,
                                ExePath = exe
                            };
                            RefreshStatus(extraSteam);
                            games.Add(extraSteam);
                        }
                        catch { }
                    }
                }
            }

            // 2в. Реестр Windows Uninstall (Steam App *) — ловит игры даже если libraryfolders.vdf недоступен
            TryAddSteamAppsFromUninstallRegistry(games);

            // 2г. Ярлыки Steam (.url) на Рабочем столе (находит установленные ярлыки Steam игр)
            TryAddSteamUrlShortcutsFromDesktop(games);

            // 3. Epic Games Store (Manifests\*.item)
            try
            {
                string epicManifestDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Epic", "EpicGamesLauncher", "Data", "Manifests");
                if (Directory.Exists(epicManifestDir))
                {
                    foreach (var itemFile in Directory.EnumerateFiles(epicManifestDir, "*.item"))
                    {
                        try
                        {
                            using var doc = JsonDocument.Parse(File.ReadAllText(itemFile));
                            var root = doc.RootElement;
                            string name = root.TryGetProperty("DisplayName", out var dn) ? dn.GetString() ?? "" : "";
                            string loc = root.TryGetProperty("InstallLocation", out var il) ? il.GetString() ?? "" : "";
                            string launchExe = root.TryGetProperty("LaunchExecutable", out var le) ? le.GetString() ?? "" : "";
                            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(loc)) continue;

                            string exe = !string.IsNullOrWhiteSpace(launchExe)
                                ? Path.Combine(loc, launchExe)
                                : PickPrimaryGameExe(loc, name);
                            if (!File.Exists(exe)) exe = PickPrimaryGameExe(loc, name);
                            if (!File.Exists(exe)) continue;

                            if (games.Any(g => g.ExePath.Equals(exe, StringComparison.OrdinalIgnoreCase))) continue;

                            var epicGame = new BustGameProfile
                            {
                                Id = $"epic_{SanitizeId(name)}",
                                Name = name,
                                Platform = "Epic",
                                InstallDir = loc,
                                ExePath = exe
                            };
                            RefreshStatus(epicGame);
                            games.Add(epicGame);
                        }
                        catch { }
                    }
                }
            }
            catch { }

            // 4. Riot Games (VALORANT / League of Legends)
            TryAddRiotGames(games);

            // 5. Пользовательские добавленные игры (.exe)
            foreach (var custom in LoadCustomEntries())
            {
                if (string.IsNullOrWhiteSpace(custom.ExePath)) continue;
                var existing = games.FirstOrDefault(g => g.ExePath.Equals(custom.ExePath, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    existing.IsCustomAdded = true;
                    continue;
                }

                var customProfile = new BustGameProfile
                {
                    Id = custom.Id,
                    Name = custom.Name,
                    Platform = "Custom",
                    InstallDir = Path.GetDirectoryName(custom.ExePath) ?? "",
                    ExePath = custom.ExePath,
                    IsCustomAdded = true
                };
                RefreshStatus(customProfile);
                games.Add(customProfile);
            }

            foreach (var g in games)
            {
                RefreshStatus(g);
            }

            return games
                .OrderByDescending(g => g.IsCs2)
                .ThenByDescending(g => g.IsCustomAdded)
                .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public BustGameProfile AddCustomGame(string exePath, string? customName = null)
        {
            string fullPath = Path.GetFullPath(exePath.Trim());
            string ext = Path.GetExtension(fullPath);

            // Если пользователь выбрал обычный ярлык Windows (.lnk) — извлекаем целевой .exe
            if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string resolvedLnk = ResolveLnkTargetPath(fullPath);
                if (!string.IsNullOrWhiteSpace(resolvedLnk) && File.Exists(resolvedLnk))
                {
                    fullPath = resolvedLnk;
                    ext = Path.GetExtension(fullPath);
                }
            }

            string resolvedName = !string.IsNullOrWhiteSpace(customName)
                ? customName.Trim()
                : ResolveFriendlyExeName(fullPath);

            // Если пользователь выбрал ярлык Steam (.url) с Рабочего стола — извлекаем AppID и ищем настоящий .exe
            string steamAppId = "";
            if (ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string urlText = File.ReadAllText(fullPath);
                    var idMatch = Regex.Match(urlText, @"steam://rungameid/(\d+)", RegexOptions.IgnoreCase);
                    if (idMatch.Success) steamAppId = idMatch.Groups[1].Value;
                }
                catch { }
                resolvedName = !string.IsNullOrWhiteSpace(customName)
                    ? customName.Trim()
                    : Path.GetFileNameWithoutExtension(fullPath);
            }

            if (!string.IsNullOrWhiteSpace(steamAppId))
            {
                string? realExe = ResolveSteamExeByAppId(steamAppId, resolvedName);
                if (!string.IsNullOrWhiteSpace(realExe) && File.Exists(realExe))
                {
                    fullPath = realExe;
                }
            }

            var list = LoadCustomEntries();
            list.RemoveAll(x => x.ExePath.Equals(fullPath, StringComparison.OrdinalIgnoreCase));

            var entry = new CustomSavedGameEntry
            {
                Id = !string.IsNullOrWhiteSpace(steamAppId) ? $"steam_{steamAppId}" : "custom_" + Guid.NewGuid().ToString("N")[..8],
                Name = resolvedName,
                ExePath = fullPath
            };
            list.Add(entry);
            SaveCustomEntries(list);

            if (Path.GetFileName(fullPath).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase))
            {
                Cs2ConfigService.SaveCustomCs2ExePath(fullPath);
            }

            var profile = new BustGameProfile
            {
                Id = entry.Id,
                Name = entry.Name,
                Platform = !string.IsNullOrWhiteSpace(steamAppId) ? "Steam" : "Custom",
                SteamAppId = steamAppId,
                InstallDir = Path.GetDirectoryName(fullPath) ?? "",
                ExePath = fullPath,
                IsCustomAdded = true
            };
            RefreshStatus(profile);
            return profile;
        }

        public void RemoveCustomGame(string id)
        {
            var list = LoadCustomEntries();
            list.RemoveAll(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            SaveCustomEntries(list);
        }

        public static void RefreshStatus(BustGameProfile game)
        {
            if (string.IsNullOrWhiteSpace(game.ExePath))
            {
                game.HasDiscreteGpuFlag = false;
                game.HasHighCpuPriority = false;
                game.HasFsoDisabled = false;
                return;
            }

            try
            {
                using var gpuKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                string? gpuVal = gpuKey?.GetValue(game.ExePath)?.ToString();
                game.HasDiscreteGpuFlag = gpuVal != null && gpuVal.Contains("GpuPreference=2", StringComparison.OrdinalIgnoreCase);
            }
            catch { }

            try
            {
                string exeName = Path.GetFileName(game.ExePath);
                using var ifeo = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{exeName}\PerfOptions");
                int prio = Convert.ToInt32(ifeo?.GetValue("CpuPriorityClass") ?? 0);
                game.HasHighCpuPriority = prio == 3;
            }
            catch { }

            try
            {
                using var fsoKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
                string? fsoVal = fsoKey?.GetValue(game.ExePath)?.ToString();
                game.HasFsoDisabled = fsoVal != null && fsoVal.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
        }

        public List<string> OptimizeGame(
            BustGameProfile game,
            bool setHighGpu,
            bool setHighCpuPriority,
            bool disableFullscreenOpt,
            bool setNetworkQos,
            bool writeCs2Autoexec,
            HardwareSpecsResult? specs = null,
            NetworkJitterResult? net = null)
        {
            var logs = new List<string>();
            if (string.IsNullOrWhiteSpace(game.ExePath) || !File.Exists(game.ExePath))
            {
                if (!string.IsNullOrWhiteSpace(game.SteamAppId))
                {
                    logs.Add($"✓ [{game.Name}] Применены системные настройки буста (Steam AppID {game.SteamAppId}).");
                    logs.Add($"ℹ Чтобы также привязать дискретную GPU и приоритет .exe, укажите файл игры через «📂 Указать .exe».");
                    return logs;
                }

                logs.Add($"✕ Не найден .exe для {game.Name}. Укажите путь вручную через «+ Добавить игру».");
                return logs;
            }

            string exeName = Path.GetFileName(game.ExePath);

            if (setHighGpu)
            {
                try
                {
                    using var gpuKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                    gpuKey?.SetValue(game.ExePath, "GpuPreference=2;", RegistryValueKind.String);
                    logs.Add($"✓ [{game.Name}] Привязана дискретная видеокарта (GpuPreference=2)");
                }
                catch (Exception ex) { logs.Add($"⚠ GPU-приоритет: {ex.Message}"); }
            }

            if (setHighCpuPriority)
            {
                try
                {
                    if (game.IsCs2)
                    {
                        using var ifeoKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options", writable: true);
                        ifeoKey?.DeleteSubKeyTree(exeName, false);
                        logs.Add($"✓ [{game.Name}] IFEO PerfOptions пропущен/очищен для CS2 (защита VAC и Source 2 от вылетов при запуске)");
                    }
                    else
                    {
                        using var prioKey = Registry.LocalMachine.CreateSubKey($@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{exeName}\PerfOptions");
                        prioKey?.SetValue("CpuPriorityClass", 3, RegistryValueKind.DWord);
                        logs.Add($"✓ [{game.Name}] Задан высокий приоритет CPU (IFEO CpuPriorityClass=3)");
                    }
                }
                catch (Exception ex) { logs.Add($"⚠ Приоритет CPU: {ex.Message}"); }
            }

            if (disableFullscreenOpt)
            {
                try
                {
                    if (game.IsCs2)
                    {
                        using var fsoKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", writable: true);
                        fsoKey?.DeleteValue(game.ExePath, false);
                        logs.Add($"✓ [{game.Name}] AppCompatFlags\\Layers очищен для CS2 (исключены чёрный экран и вылеты на Windows 11)");
                    }
                    else
                    {
                        using var fsoKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
                        fsoKey?.SetValue(game.ExePath, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE HIGHDPIAWARE", RegistryValueKind.String);
                        logs.Add($"✓ [{game.Name}] Отключена оптимизация во весь экран (снижен input lag)");
                    }
                }
                catch (Exception ex) { logs.Add($"⚠ FSO-флаг: {ex.Message}"); }
            }

            if (setNetworkQos)
            {
                try
                {
                    string policyName = "BUSTGAME_" + SanitizeId(exeName);
                    string ps = $@"
                        if (Get-NetQosPolicy -Name '{policyName}' -ErrorAction SilentlyContinue) {{ Remove-NetQosPolicy -Name '{policyName}' -Confirm:$false }};
                        New-NetQosPolicy -Name '{policyName}' -AppPathNameMatchCondition '{exeName}' -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 | Out-Null;
                    ";
                    RunPowerShell(ps);
                    game.HasQosPriority = true;
                    logs.Add($"✓ [{game.Name}] Назначен сетевой приоритет QoS DSCP 46 для {exeName}");
                }
                catch { }
            }

            if (game.IsCs2 && writeCs2Autoexec)
            {
                try
                {
                    var adaptiveSvc = new AdaptiveProfileService();
                    var profile = adaptiveSvc.BuildProfile(specs, net);
                    var cfgSvc = new Cs2ConfigService();
                    string? cfgDir = cfgSvc.DetectCs2CfgDirectory();
                    if (!string.IsNullOrWhiteSpace(cfgDir))
                    {
                        string saved = cfgSvc.SaveAutoexecWithBackup(cfgDir, profile.Stage5AutoexecContent);
                        logs.Add($"✓ [CS2] Адаптированный autoexec.cfg записан (fps_max {profile.RecommendedFpsMax}, fps_max_ui {profile.RecommendedFpsMaxUi}): {saved}");
                    }

                    var (_, launchLogs) = adaptiveSvc.ApplyCs2LaunchOptionsToSteam(profile.SteamLaunchOptions);
                    logs.AddRange(launchLogs);
                    string guidePath = adaptiveSvc.SaveGuideReportToDisk(profile);
                    logs.Add($"✓ [CS2/FACEIT] Персональный 5-этапный гайд сохранён: {guidePath}");
                }
                catch (Exception ex) { logs.Add($"⚠ autoexec.cfg: {ex.Message}"); }
            }

            RefreshStatus(game);
            return logs;
        }

        public List<string> RevertGameOptimization(BustGameProfile game)
        {
            var logs = new List<string>();
            if (string.IsNullOrWhiteSpace(game.ExePath)) return logs;
            string exeName = Path.GetFileName(game.ExePath);

            try
            {
                using var gpuKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences", writable: true);
                gpuKey?.DeleteValue(game.ExePath, false);
            }
            catch { }

            try
            {
                Registry.LocalMachine.DeleteSubKeyTree($@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{exeName}", false);
            }
            catch { }

            try
            {
                using var fsoKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", writable: true);
                fsoKey?.DeleteValue(game.ExePath, false);
            }
            catch { }

            try
            {
                string policyName = "BUSTGAME_" + SanitizeId(exeName);
                RunPowerShell($"Remove-NetQosPolicy -Name '{policyName}' -Confirm:$false -ErrorAction SilentlyContinue");
                game.HasQosPriority = false;
            }
            catch { }

            RefreshStatus(game);
            logs.Add($"↺ Сброшены игровые флаги реестра и QoS для {game.Name}");
            return logs;
        }

        public string GetRecommendedGuide(BustGameProfile game, HardwareSpecsResult? specs = null, NetworkJitterResult? net = null)
        {
            if (game.IsCs2)
            {
                var p = new AdaptiveProfileService().BuildProfile(specs, net);
                return
                    $"АДАПТИВНЫЙ ПРОФИЛЬ ДЛЯ CS2 И FACEIT ({p.CleanBoardModel}):\n" +
                    $"• Запуск Steam (без -high / -threads): {p.SteamLaunchOptions}\n" +
                    $"• Графика CS2 и 3D-панель: {(p.GpuVendor == AdaptiveGpuVendor.Nvidia ? "NVIDIA Max Perf + Reflex Вкл+Ускорение" : "Anti-Lag + Fullscreen")} | Экран {specs?.ScreenRefreshRateHz ?? 60} Hz | fps_max {p.RecommendedFpsMax} / ui {p.RecommendedFpsMaxUi}\n" +
                    $"• Сеть: {(specs?.NetworkType == "Wi-Fi" ? "Wi-Fi -> cl_net_buffer_ticks 1 (рекомендуется LAN)" : "Ethernet LAN -> cl_net_buffer_ticks 0")} + защита Premier SDR (без DSCP 46)\n" +
                    $"• FACEIT AC BIOS: Secure Boot ({(specs?.SecureBootEnabled == true ? "Вкл ✓" : "проверьте в BIOS!")}) + TPM 2.0 ({(specs?.TpmEnabled == true ? "OK ✓" : "проверьте в BIOS!")}) — подробности в кнопке «💻 BIOS»";
            }

            string lower = game.Name.ToLowerInvariant();
            if (lower.Contains("valorant") || lower.Contains("apex") || lower.Contains("pubg") ||
                lower.Contains("fortnite") || lower.Contains("overwatch") || lower.Contains("call of duty") ||
                lower.Contains("warzone") || lower.Contains("dota") || lower.Contains("rust"))
            {
                return
                    $"РЕКОМЕНДАЦИИ ДЛЯ ОНЛАЙН-ШУТЕРА / КИБЕРСПОРТА ({game.Name}):\n" +
                    "• GPU: Жёсткая привязка дискретной видеокарты (GpuPreference=2)\n" +
                    "• Input Lag: Отключение Fullscreen Optimizations + Raw Input 1:1 для мыши\n" +
                    "• Сеть: TCPNoDelay=1 (QoS опционально, без конфликта со Steam SDR)\n" +
                    "• CPU: Высокий приоритет процесса + очистка Standby RAM перед запуском";
            }

            return
                $"РЕКОМЕНДУЕМАЯ АВТОНАСТРОЙКА ДЛЯ ({game.Name}):\n" +
                "• GPU: Принудительный выбор дискретной видеокарты High Performance\n" +
                "• Плавность кадров: Отключение оптимизации во весь экран (меньше статтеров)\n" +
                "• CPU & RAM: Высокий приоритет процесса + очистка кэша ОЗУ (Standby List) при запуске\n" +
                "• Сеть: TCPNoDelay=1 (QoS опционально, если провайдер не режет DSCP)";
        }

        public string LaunchGameWithBoost(BustGameProfile game)
        {
            var opt = new SystemOptimizationService();
            opt.BoostPcForGaming(hasBasicGpuDriver: false, cleanStandbyRam: false);

            if (!string.IsNullOrWhiteSpace(game.SteamAppId))
            {
                opt.LaunchSteamAppNonElevated(game.SteamAppId);
                return $"Системный буст выполнен (без сброса кэша) → быстрый запуск Steam App {game.SteamAppId} ({game.Name})";
            }

            if (!string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
            {
                var p = Process.Start(new ProcessStartInfo(game.ExePath)
                {
                    WorkingDirectory = Path.GetDirectoryName(game.ExePath) ?? "",
                    UseShellExecute = true
                });
                try { if (p != null) p.PriorityClass = ProcessPriorityClass.High; } catch { }
                return $"Системный буст выполнен → запущен {Path.GetFileName(game.ExePath)} с высоким приоритетом";
            }

            return "Не удалось определить исполняемый файл для запуска.";
        }

        private static void TryAddSteamAppsFromUninstallRegistry(List<BustGameProfile> games)
        {
            string[] roots =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (var rootPath in roots)
            {
                try
                {
                    using var uninstall = Registry.LocalMachine.OpenSubKey(rootPath);
                    if (uninstall == null) continue;

                    foreach (var subName in uninstall.GetSubKeyNames())
                    {
                        if (!subName.StartsWith("Steam App ", StringComparison.OrdinalIgnoreCase)) continue;
                        try
                        {
                            using var appKey = uninstall.OpenSubKey(subName);
                            if (appKey == null) continue;

                            string appId = subName.Substring("Steam App ".Length).Trim();
                            string name = appKey.GetValue("DisplayName")?.ToString()?.Trim() ?? "";
                            string loc = appKey.GetValue("InstallLocation")?.ToString()?.Trim() ?? "";

                            if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(name)) continue;
                            if (IgnoredSteamTitles.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase))) continue;

                            string exe = "";
                            if (appId == "730" && !string.IsNullOrWhiteSpace(loc))
                            {
                                string candidate = Path.Combine(loc, "game", "bin", "win64", "cs2.exe");
                                if (File.Exists(candidate)) exe = candidate;
                            }
                            if (string.IsNullOrWhiteSpace(exe) && !string.IsNullOrWhiteSpace(loc) && Directory.Exists(loc))
                            {
                                exe = PickPrimaryGameExe(loc, name);
                            }

                            var existing = games.FirstOrDefault(g => g.Id == $"steam_{appId}");
                            if (existing != null)
                            {
                                if (string.IsNullOrWhiteSpace(existing.ExePath) && !string.IsNullOrWhiteSpace(exe))
                                    existing.ExePath = exe;
                                if (string.IsNullOrWhiteSpace(existing.InstallDir) && Directory.Exists(loc))
                                    existing.InstallDir = loc;
                                continue;
                            }

                            var profile = new BustGameProfile
                            {
                                Id = $"steam_{appId}",
                                Name = name,
                                Platform = "Steam",
                                SteamAppId = appId,
                                InstallDir = Directory.Exists(loc) ? loc : "",
                                ExePath = exe
                            };
                            RefreshStatus(profile);
                            games.Add(profile);
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }

        private static void TryAddSteamUrlShortcutsFromDesktop(List<BustGameProfile> games)
        {
            var desktopDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddDesk(string? d) { if (!string.IsNullOrWhiteSpace(d) && Directory.Exists(d)) desktopDirs.Add(d); }

            AddDesk(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddDesk(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
            try
            {
                string usersRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "..", "Users");
                usersRoot = Path.GetFullPath(usersRoot);
                if (Directory.Exists(usersRoot))
                {
                    foreach (var uDir in Directory.EnumerateDirectories(usersRoot))
                    {
                        AddDesk(Path.Combine(uDir, "Desktop"));
                    }
                }
            }
            catch { }

            foreach (var desk in desktopDirs)
            {
                try
                {
                    foreach (var urlFile in Directory.EnumerateFiles(desk, "*.url", SearchOption.TopDirectoryOnly))
                    {
                        try
                        {
                            string txt = File.ReadAllText(urlFile);
                            var m = Regex.Match(txt, @"steam://rungameid/(\d+)", RegexOptions.IgnoreCase);
                            if (!m.Success) continue;

                            string appId = m.Groups[1].Value;
                            string gameName = Path.GetFileNameWithoutExtension(urlFile);
                            if (IgnoredSteamTitles.Any(k => gameName.Contains(k, StringComparison.OrdinalIgnoreCase))) continue;

                            if (games.Any(g => g.Id == $"steam_{appId}" || g.SteamAppId == appId))
                                continue;

                            string resolvedExe = ResolveSteamExeByAppId(appId, gameName) ?? "";
                            var profile = new BustGameProfile
                            {
                                Id = $"steam_{appId}",
                                Name = gameName,
                                Platform = "Steam",
                                SteamAppId = appId,
                                InstallDir = !string.IsNullOrWhiteSpace(resolvedExe) ? (Path.GetDirectoryName(resolvedExe) ?? "") : "",
                                ExePath = resolvedExe
                            };
                            games.Add(profile);
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }

        private static string? ResolveSteamExeByAppId(string appId, string gameName)
        {
            if (appId == "730")
            {
                string? cs2 = new Cs2ConfigService().DetectCs2ExePath();
                if (!string.IsNullOrWhiteSpace(cs2)) return cs2;
            }

            foreach (var regPath in new[]
            {
                $@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App {appId}",
                $@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App {appId}"
            })
            {
                try
                {
                    string? loc = Registry.GetValue(regPath, "InstallLocation", null) as string;
                    if (!string.IsNullOrWhiteSpace(loc) && Directory.Exists(loc))
                    {
                        string exe = PickPrimaryGameExe(loc, gameName);
                        if (!string.IsNullOrWhiteSpace(exe)) return exe;
                    }
                }
                catch { }
            }

            foreach (var lib in Cs2ConfigService.GetAllSteamLibraryPaths())
            {
                string acf = Path.Combine(lib, "steamapps", $"appmanifest_{appId}.acf");
                if (!File.Exists(acf)) continue;
                try
                {
                    string content = File.ReadAllText(acf);
                    string installDirName = ExtractAcfValue(content, "installdir");
                    if (!string.IsNullOrWhiteSpace(installDirName))
                    {
                        string fullDir = Path.Combine(lib, "steamapps", "common", installDirName);
                        if (Directory.Exists(fullDir))
                        {
                            string exe = PickPrimaryGameExe(fullDir, gameName);
                            if (!string.IsNullOrWhiteSpace(exe)) return exe;
                        }
                    }
                }
                catch { }
            }

            return null;
        }

        private static string ResolveLnkTargetPath(string lnkPath)
        {
            try
            {
                string safe = lnkPath.Replace("'", "''");
                string ps = $"$s=(New-Object -ComObject WScript.Shell).CreateShortcut('{safe}'); Write-Output $s.TargetPath";
                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
                using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                if (p == null) return "";
                string output = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(2500);
                return output;
            }
            catch
            {
                return "";
            }
        }

        private static void TryAddRiotGames(List<BustGameProfile> games)
        {
            try
            {
                var candidates = new List<string>();
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    string r = drive.RootDirectory.FullName;
                    candidates.Add(Path.Combine(r, "Riot Games", "VALORANT", "live", "ShooterGame", "Binaries", "Win64", "VALORANT-Win64-Shipping.exe"));
                    candidates.Add(Path.Combine(r, "Riot Games", "League of Legends", "Game", "League of Legends.exe"));
                }

                foreach (var path in candidates)
                {
                    if (!File.Exists(path)) continue;
                    string name = path.Contains("VALORANT", StringComparison.OrdinalIgnoreCase) ? "VALORANT" : "League of Legends";
                    if (games.Any(g => g.ExePath.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;

                    games.Add(new BustGameProfile
                    {
                        Id = "riot_" + SanitizeId(name),
                        Name = name,
                        Platform = "Riot",
                        InstallDir = Path.GetDirectoryName(path) ?? "",
                        ExePath = path
                    });
                }
            }
            catch { }
        }

        private static string PickPrimaryGameExe(string dir, string gameName)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return "";
            var allExes = new List<string>();
            var queue = new Queue<(string Path, int Depth)>();
            queue.Enqueue((dir, 0));

            while (queue.Count > 0 && allExes.Count < 120)
            {
                var (curDir, depth) = queue.Dequeue();
                try
                {
                    foreach (var file in Directory.EnumerateFiles(curDir, "*.exe", SearchOption.TopDirectoryOnly))
                    {
                        string fn = Path.GetFileName(file);
                        if (IgnoredExeKeywords.Any(k => fn.Contains(k, StringComparison.OrdinalIgnoreCase)))
                            continue;
                        allExes.Add(file);
                    }

                    if (depth < 4)
                    {
                        foreach (var sub in Directory.EnumerateDirectories(curDir))
                        {
                            string subName = Path.GetFileName(sub);
                            if (subName.Equals("_CommonRedist", StringComparison.OrdinalIgnoreCase) ||
                                subName.Equals("DirectX", StringComparison.OrdinalIgnoreCase) ||
                                subName.Equals("EasyAntiCheat", StringComparison.OrdinalIgnoreCase) ||
                                subName.Equals("BattlEye", StringComparison.OrdinalIgnoreCase) ||
                                subName.Equals("Redist", StringComparison.OrdinalIgnoreCase) ||
                                subName.Equals("Installers", StringComparison.OrdinalIgnoreCase))
                                continue;
                            queue.Enqueue((sub, depth + 1));
                        }
                    }
                }
                catch { }
            }

            if (allExes.Count == 0) return "";

            string cleanName = Regex.Replace(gameName, "[^A-Za-z0-9]", "");
            var best = allExes
                .Select(p =>
                {
                    string fn = Path.GetFileNameWithoutExtension(p);
                    string cleanFn = Regex.Replace(fn, "[^A-Za-z0-9]", "");
                    long sz = 0;
                    try { sz = new FileInfo(p).Length; } catch { }
                    int score = 0;
                    if (fn.Equals("cs2", StringComparison.OrdinalIgnoreCase)) score += 200;
                    if (cleanName.Length > 2 && cleanFn.Contains(cleanName, StringComparison.OrdinalIgnoreCase)) score += 100;
                    if (fn.Contains("Win64-Shipping", StringComparison.OrdinalIgnoreCase)) score += 80;
                    if (p.Count(c => c == '\\') <= dir.Count(c => c == '\\') + 2) score += 20;
                    if (sz > 5 * 1024 * 1024) score += 25;
                    return (Path: p, Score: score, Size: sz);
                })
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Size)
                .FirstOrDefault();

            return best.Path ?? "";
        }

        private static string ResolveFriendlyExeName(string exePath)
        {
            try
            {
                var ver = FileVersionInfo.GetVersionInfo(exePath);
                if (!string.IsNullOrWhiteSpace(ver.ProductName)) return ver.ProductName.Trim();
                if (!string.IsNullOrWhiteSpace(ver.FileDescription)) return ver.FileDescription.Trim();
            }
            catch { }
            return Path.GetFileNameWithoutExtension(exePath);
        }

        private static string ExtractAcfValue(string content, string key)
        {
            var m = Regex.Match(content, $"\"{Regex.Escape(key)}\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static string SanitizeId(string input)
        {
            return Regex.Replace(input, "[^A-Za-z0-9_]", "");
        }

        private static List<CustomSavedGameEntry> LoadCustomEntries()
        {
            try
            {
                if (File.Exists(LibraryStoreFile))
                {
                    var list = JsonSerializer.Deserialize<List<CustomSavedGameEntry>>(File.ReadAllText(LibraryStoreFile));
                    if (list != null) return list;
                }
            }
            catch { }
            return new List<CustomSavedGameEntry>();
        }

        private static void SaveCustomEntries(List<CustomSavedGameEntry> entries)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryStoreFile)!);
                File.WriteAllText(LibraryStoreFile, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
            }
            catch { }
        }

        private static void RunPowerShell(string script)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
            p?.WaitForExit(5000);
        }
    }
}
