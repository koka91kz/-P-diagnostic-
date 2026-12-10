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

            // 2. Все игры из библиотек Steam (libraryfolders.vdf + appmanifest_*.acf)
            foreach (var lib in Cs2ConfigService.GetAllSteamLibraryPaths())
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

                        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDirName))
                            continue;
                        if (appId == "730") continue; // CS2 уже добавлена выше
                        if (IgnoredSteamTitles.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase)))
                            continue;

                        string fullDir = Path.Combine(steamapps, "common", installDirName);
                        if (!Directory.Exists(fullDir)) continue;

                        string exe = PickPrimaryGameExe(fullDir, name);
                        if (string.IsNullOrWhiteSpace(exe)) continue;

                        if (games.Any(g => g.Id == $"steam_{appId}" || g.ExePath.Equals(exe, StringComparison.OrdinalIgnoreCase)))
                            continue;

                        var gProfile = new BustGameProfile
                        {
                            Id = $"steam_{appId}",
                            Name = name,
                            Platform = "Steam",
                            SteamAppId = appId,
                            InstallDir = fullDir,
                            ExePath = exe
                        };
                        RefreshStatus(gProfile);
                        games.Add(gProfile);
                    }
                    catch { }
                }
            }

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
            string resolvedName = !string.IsNullOrWhiteSpace(customName)
                ? customName.Trim()
                : ResolveFriendlyExeName(fullPath);

            var list = LoadCustomEntries();
            list.RemoveAll(x => x.ExePath.Equals(fullPath, StringComparison.OrdinalIgnoreCase));

            var entry = new CustomSavedGameEntry
            {
                Id = "custom_" + Guid.NewGuid().ToString("N")[..8],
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
                Platform = "Custom",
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

        public void RefreshStatus(BustGameProfile game)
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
                    using var prioKey = Registry.LocalMachine.CreateSubKey($@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{exeName}\PerfOptions");
                    prioKey?.SetValue("CpuPriorityClass", 3, RegistryValueKind.DWord);
                    logs.Add($"✓ [{game.Name}] Задан высокий приоритет CPU (IFEO CpuPriorityClass=3)");
                }
                catch (Exception ex) { logs.Add($"⚠ Приоритет CPU: {ex.Message}"); }
            }

            if (disableFullscreenOpt)
            {
                try
                {
                    using var fsoKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
                    fsoKey?.SetValue(game.ExePath, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE HIGHDPIAWARE", RegistryValueKind.String);
                    logs.Add($"✓ [{game.Name}] Отключена оптимизация во весь экран (снижен input lag)");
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
                    var cfgSvc = new Cs2ConfigService();
                    string? cfgDir = cfgSvc.DetectCs2CfgDirectory();
                    if (!string.IsNullOrWhiteSpace(cfgDir))
                    {
                        string content = cfgSvc.BuildAutoexec(specs, net, 400, 75);
                        string saved = cfgSvc.SaveAutoexecWithBackup(cfgDir, content);
                        logs.Add($"✓ [CS2] Автоматически обновлён конфиг: {saved}");
                    }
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

        public string GetRecommendedGuide(BustGameProfile game)
        {
            if (game.IsCs2)
            {
                return
                    "РЕКОМЕНДАЦИИ ДЛЯ COUNTER-STRIKE 2:\n" +
                    "• GPU: NVIDIA/AMD «Высокая производительность» (обязательно для ноутбуков)\n" +
                    "• CPU: Высокий приоритет + схема «Максимальная производительность»\n" +
                    "• Экран: Полноэкранный режим (Fullscreen) + Disable Fullscreen Optimizations\n" +
                    "• Сеть: QoS DSCP 46 для cs2.exe + autoexec.cfg (engine_low_latency_sleep_after_client_tick true)\n" +
                    "• Параметры запуска Steam: -novid -nojoy -high";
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
                    "• Сеть: QoS DSCP 46 (игровые пакеты без очереди) + TCPNoDelay=1\n" +
                    "• CPU: Высокий приоритет процесса + очистка Standby RAM перед запуском";
            }

            return
                $"РЕКОМЕНДУЕМАЯ АВТОНАСТРОЙКА ДЛЯ ({game.Name}):\n" +
                "• GPU: Принудительный выбор дискретной видеокарты High Performance\n" +
                "• Плавность кадров: Отключение оптимизации во весь экран (меньше статтеров)\n" +
                "• CPU & RAM: Высокий приоритет процесса + очистка кэша ОЗУ (Standby List) при запуске\n" +
                "• Сеть: Приоритет пакетов QoS DSCP 46";
        }

        public string LaunchGameWithBoost(BustGameProfile game)
        {
            var opt = new SystemOptimizationService();
            opt.BoostPcForGaming(false);

            if (!string.IsNullOrWhiteSpace(game.SteamAppId))
            {
                Process.Start(new ProcessStartInfo($"steam://rungameid/{game.SteamAppId}") { UseShellExecute = true });
                return $"Системный буст выполнен → запуск Steam App {game.SteamAppId} ({game.Name})";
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

        private static void TryAddRiotGames(List<BustGameProfile> games)
        {
            try
            {
                string[] candidates =
                {
                    @"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe",
                    @"D:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe",
                    @"C:\Riot Games\League of Legends\Game\League of Legends.exe",
                    @"D:\Riot Games\League of Legends\Game\League of Legends.exe"
                };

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
            try
            {
                var allExes = Directory.EnumerateFiles(dir, "*.exe", SearchOption.AllDirectories)
                    .Where(p => !IgnoredExeKeywords.Any(k => Path.GetFileName(p).Contains(k, StringComparison.OrdinalIgnoreCase)))
                    .Take(80)
                    .ToList();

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
            catch
            {
                return "";
            }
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
