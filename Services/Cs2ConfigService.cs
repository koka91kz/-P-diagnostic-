using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class Cs2ConfigService
    {
        private static readonly string CustomPathFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CS2CompReady",
            "cs2_path.txt");

        private static readonly string CustomSteamPathFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CS2CompReady",
            "steam_path.txt");

        public static void SaveCustomSteamPath(string steamFolder)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(steamFolder)) return;
                string clean = steamFolder.Trim().Trim('"').Replace('/', '\\');
                if (Directory.Exists(Path.Combine(clean, "steamapps")) || File.Exists(Path.Combine(clean, "steam.exe")))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(CustomSteamPathFile)!);
                    File.WriteAllText(CustomSteamPathFile, clean, Encoding.UTF8);
                }
            }
            catch { }
        }

        public static List<string> GetAllSteamLibraryPaths()
        {
            var libraries = new List<string>();

            void AddIfDir(string? p)
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                string clean = p.Replace('/', '\\').Trim().Trim('"');
                if (clean.EndsWith("\\steamapps", StringComparison.OrdinalIgnoreCase))
                {
                    clean = Directory.GetParent(clean)?.FullName ?? clean;
                }
                if (Directory.Exists(clean) && !libraries.Any(l => string.Equals(l, clean, StringComparison.OrdinalIgnoreCase)))
                    libraries.Add(clean);
            }

            void AddSteamExeOrCmd(string? raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return;
                var m = Regex.Match(raw, @"([A-Za-z]:\\[^""*?<>|\r\n]+?steam\.exe)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    AddIfDir(Path.GetDirectoryName(m.Groups[1].Value));
                }
                else
                {
                    AddIfDir(raw);
                }
            }

            // 0. Пользовательский сохранённый путь к Steam
            try
            {
                if (File.Exists(CustomSteamPathFile))
                {
                    AddIfDir(File.ReadAllText(CustomSteamPathFile).Trim());
                }
            }
            catch { }

            // 1. Запущенный процесс Steam (steam.exe / steamwebhelper.exe)
            try
            {
                foreach (var procName in new[] { "steam", "steamwebhelper" })
                {
                    foreach (var proc in System.Diagnostics.Process.GetProcessesByName(procName))
                    {
                        try
                        {
                            string? exe = proc.MainModule?.FileName;
                            if (!string.IsNullOrWhiteSpace(exe))
                            {
                                string? dir = Path.GetDirectoryName(exe);
                                if (!string.IsNullOrWhiteSpace(dir))
                                {
                                    // steamwebhelper лежит в ...\Steam\bin\cef\...\steamwebhelper.exe
                                    var cur = new DirectoryInfo(dir);
                                    for (int up = 0; up < 5 && cur != null; up++)
                                    {
                                        if (Directory.Exists(Path.Combine(cur.FullName, "steamapps")) ||
                                            File.Exists(Path.Combine(cur.FullName, "steam.exe")))
                                        {
                                            AddIfDir(cur.FullName);
                                            break;
                                        }
                                        cur = cur.Parent;
                                    }
                                }
                            }
                        }
                        catch { }
                        finally { proc.Dispose(); }
                    }
                }
            }
            catch { }

            // 2. Реестр Windows (HKCU, HKLM, HKCR и все SID пользователей в HKEY_USERS на случай UAC-разделения)
            try
            {
                AddIfDir(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string);
                AddSteamExeOrCmd(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) as string);
                AddIfDir(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
                AddIfDir(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string);
                AddSteamExeOrCmd(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Classes\steam\Shell\Open\Command", "", null) as string);
                AddSteamExeOrCmd(Registry.GetValue(@"HKEY_CLASSES_ROOT\steam\Shell\Open\Command", "", null) as string);
                AddSteamExeOrCmd(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam", "UninstallString", null) as string);
                AddSteamExeOrCmd(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam", "UninstallString", null) as string);

                foreach (var sid in Registry.Users.GetSubKeyNames())
                {
                    if (sid.StartsWith(".", StringComparison.OrdinalIgnoreCase) || sid.EndsWith("_Classes", StringComparison.OrdinalIgnoreCase))
                        continue;
                    try
                    {
                        using var uSteam = Registry.Users.OpenSubKey($@"{sid}\Software\Valve\Steam");
                        if (uSteam != null)
                        {
                            AddIfDir(uSteam.GetValue("SteamPath") as string);
                            AddSteamExeOrCmd(uSteam.GetValue("SteamExe") as string);
                        }
                    }
                    catch { }
                }
            }
            catch { }

            // 3. Поиск папок Steam и steamapps на глубине 1-2 по всем готовым дискам
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)) continue;
                    string root = drive.RootDirectory.FullName;

                    string[] directCandidates =
                    {
                        Path.Combine(root, "Steam"),
                        Path.Combine(root, "Program Files (x86)", "Steam"),
                        Path.Combine(root, "Program Files", "Steam"),
                        Path.Combine(root, "SteamLibrary"),
                        Path.Combine(root, "SteamGames"),
                        Path.Combine(root, "Games", "Steam"),
                        Path.Combine(root, "Games", "SteamLibrary"),
                        Path.Combine(root, "Game", "Steam"),
                        Path.Combine(root, "Игры", "Steam"),
                        Path.Combine(root, "Игры", "SteamLibrary")
                    };
                    foreach (var c in directCandidates)
                    {
                        if (Directory.Exists(Path.Combine(c, "steamapps")) || File.Exists(Path.Combine(c, "steam.exe")))
                            AddIfDir(c);
                    }

                    // Если на диске в корне лежит сама папка steamapps
                    if (Directory.Exists(Path.Combine(root, "steamapps")))
                        AddIfDir(root);

                    // Быстрый просмотр папок верхнего уровня (depth 1 и 2) только на наличие steamapps / steam.exe
                    foreach (var dir in Directory.EnumerateDirectories(root))
                    {
                        string folderName = Path.GetFileName(dir);
                        if (folderName.Equals("Windows", StringComparison.OrdinalIgnoreCase) ||
                            folderName.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase) ||
                            folderName.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                            continue;

                        try
                        {
                            if (Directory.Exists(Path.Combine(dir, "steamapps")) || File.Exists(Path.Combine(dir, "steam.exe")))
                                AddIfDir(dir);

                            foreach (var sub in Directory.EnumerateDirectories(dir))
                            {
                                if (Directory.Exists(Path.Combine(sub, "steamapps")) || File.Exists(Path.Combine(sub, "steam.exe")))
                                    AddIfDir(sub);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            // 4. Читаем libraryfolders.vdf (и в steamapps/, и в config/) из каждой найденной папки Steam
            for (int i = 0; i < libraries.Count; i++)
            {
                string lib = libraries[i];
                string[] vdfCandidates =
                {
                    Path.Combine(lib, "steamapps", "libraryfolders.vdf"),
                    Path.Combine(lib, "config", "libraryfolders.vdf")
                };

                foreach (var vdfPath in vdfCandidates)
                {
                    if (!File.Exists(vdfPath)) continue;
                    try
                    {
                        string vdf = File.ReadAllText(vdfPath);
                        foreach (Match m in Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                        {
                            AddIfDir(m.Groups[1].Value.Replace("\\\\", "\\"));
                        }
                        foreach (Match m in Regex.Matches(vdf, "\"\\d+\"\\s+\"([A-Za-z]:[^\"*?<>|\r\n]+)\""))
                        {
                            AddIfDir(m.Groups[1].Value.Replace("\\\\", "\\"));
                        }
                    }
                    catch { }
                }
            }

            return libraries;
        }

        public static void SaveCustomCs2ExePath(string exePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(exePath)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(CustomPathFile)!);
                File.WriteAllText(CustomPathFile, exePath.Trim(), Encoding.UTF8);
            }
            catch { }
        }

        public string? DetectCs2InstallDirectory()
        {
            // 1. Пользовательский сохранённый путь (если задавался вручную)
            try
            {
                if (File.Exists(CustomPathFile))
                {
                    string saved = File.ReadAllText(CustomPathFile).Trim();
                    string? root = NormalizeToCs2Root(saved);
                    if (!string.IsNullOrWhiteSpace(root)) return root;
                }
            }
            catch { }

            // 2. Запущенный процесс cs2.exe (самый точный способ)
            try
            {
                foreach (var proc in System.Diagnostics.Process.GetProcessesByName("cs2"))
                {
                    try
                    {
                        string? exe = proc.MainModule?.FileName;
                        string? root = NormalizeToCs2Root(exe);
                        if (!string.IsNullOrWhiteSpace(root)) return root;
                    }
                    catch { }
                    finally { proc.Dispose(); }
                }
            }
            catch { }

            // 3. Ключ удаления Steam App 730 в реестре Windows
            string[] uninstallKeys =
            {
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 730",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 730"
            };
            foreach (var regKey in uninstallKeys)
            {
                try
                {
                    string? loc = Registry.GetValue(regKey, "InstallLocation", null) as string;
                    string? root = NormalizeToCs2Root(loc);
                    if (!string.IsNullOrWhiteSpace(root)) return root;
                }
                catch { }
            }

            // 4. Все библиотеки Steam (из libraryfolders.vdf + стандартных мест на всех дисках)
            var libs = GetAllSteamLibraryPaths();
            foreach (var lib in libs)
            {
                try
                {
                    string direct = Path.Combine(lib, "steamapps", "common", "Counter-Strike Global Offensive");
                    string? root = NormalizeToCs2Root(direct);
                    if (!string.IsNullOrWhiteSpace(root)) return root;

                    // Проверяем appmanifest_730.acf на случай нестандартного имени папки
                    string acf = Path.Combine(lib, "steamapps", "appmanifest_730.acf");
                    if (File.Exists(acf))
                    {
                        string txt = File.ReadAllText(acf);
                        var m = Regex.Match(txt, "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        if (m.Success)
                        {
                            string candidate = Path.Combine(lib, "steamapps", "common", m.Groups[1].Value);
                            root = NormalizeToCs2Root(candidate);
                            if (!string.IsNullOrWhiteSpace(root)) return root;
                        }
                    }
                }
                catch { }
            }

            // 5. Глубокий поиск на 1-2 уровня по всем локальным дискам (если папка игр нестандартная, например D:\MyGames\CS2)
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    string rootDir = drive.RootDirectory.FullName;

                    string[] directNames = { "Counter-Strike Global Offensive", "Counter-Strike 2", "CS2" };
                    foreach (var name in directNames)
                    {
                        var found = NormalizeToCs2Root(Path.Combine(rootDir, name));
                        if (!string.IsNullOrWhiteSpace(found)) return found;
                    }

                    foreach (var dir in Directory.EnumerateDirectories(rootDir))
                    {
                        string folderName = Path.GetFileName(dir);
                        if (folderName.Equals("Windows", StringComparison.OrdinalIgnoreCase) ||
                            folderName.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase) ||
                            folderName.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string? cs2Candidate = NormalizeToCs2Root(Path.Combine(dir, "steamapps", "common", "Counter-Strike Global Offensive"))
                                            ?? NormalizeToCs2Root(Path.Combine(dir, "Counter-Strike Global Offensive"))
                                            ?? NormalizeToCs2Root(Path.Combine(dir, "Counter-Strike 2"))
                                            ?? NormalizeToCs2Root(dir);
                        if (!string.IsNullOrWhiteSpace(cs2Candidate)) return cs2Candidate;
                    }
                }
            }
            catch { }

            return null;
        }

        public string? DetectCs2ExePath()
        {
            string? root = DetectCs2InstallDirectory();
            if (string.IsNullOrWhiteSpace(root)) return null;
            string exe = Path.Combine(root, "game", "bin", "win64", "cs2.exe");
            return File.Exists(exe) ? exe : null;
        }

        public string? DetectCs2CfgDirectory()
        {
            string? root = DetectCs2InstallDirectory();
            if (string.IsNullOrWhiteSpace(root)) return null;

            string cfgDir = Path.Combine(root, "game", "csgo", "cfg");
            if (Directory.Exists(cfgDir)) return cfgDir;

            if (Directory.Exists(Path.Combine(root, "game")))
            {
                try
                {
                    Directory.CreateDirectory(cfgDir);
                    return cfgDir;
                }
                catch { }
            }
            return null;
        }

        private static string? NormalizeToCs2Root(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string p = path.Trim().Trim('"').Replace('/', '\\');

            if (File.Exists(p) && Path.GetFileName(p).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase))
            {
                // ...\Counter-Strike Global Offensive\game\bin\win64\cs2.exe -> 3 уровня вверх
                var win64 = Directory.GetParent(p);
                var bin = win64?.Parent;
                var game = bin?.Parent;
                var root = game?.Parent;
                if (root != null && Directory.Exists(root.FullName)) return root.FullName;
            }

            if (Directory.Exists(p))
            {
                if (File.Exists(Path.Combine(p, "game", "bin", "win64", "cs2.exe")) ||
                    Directory.Exists(Path.Combine(p, "game", "csgo")))
                {
                    return p;
                }
                if (File.Exists(Path.Combine(p, "bin", "win64", "cs2.exe")))
                {
                    return Directory.GetParent(p)?.FullName;
                }
            }
            return null;
        }

        public static int GetRecommendedFpsMax(HardwareSpecsResult? specs)
        {
            if (specs == null) return 0;
            int hz = specs.ScreenRefreshRateHz >= 60 ? specs.ScreenRefreshRateHz : 60;
            bool isLaptop = specs.IsLaptop || specs.HasBattery;
            int vram = specs.VramGb > 0 ? specs.VramGb : 4;

            if (isLaptop && vram <= 4)
            {
                return hz >= 120 ? hz : 144;
            }
            if (isLaptop)
            {
                return hz >= 144 ? Math.Max(240, hz * 2) : 240;
            }
            // На мощных ПК (240+ Hz) не режем FPS вручную, чтобы избежать Frame Boundary джиттера
            return hz >= 240 ? 0 : 0;
        }

        public static int GetRecommendedFpsMaxUi(HardwareSpecsResult? specs)
        {
            return (specs?.IsLaptop == true || specs?.HasBattery == true) ? 60 : 120;
        }

        public string BuildAutoexec(HardwareSpecsResult? specs, NetworkJitterResult? net, int fpsMax, int maxPing)
        {
            bool unstableNet = (net?.Jitter ?? 0) > 3.5 || (net?.PacketLossPercent ?? 0) > 0 || specs?.NetworkType == "Wi-Fi";
            int effectiveFpsUi = GetRecommendedFpsMaxUi(specs);
            string hwTag = specs != null ? $"{specs.Cpu} | {specs.Gpu} | {specs.NetworkType} | {specs.ScreenRefreshRateHz}Hz" : "PC";

            var sb = new StringBuilder();
            sb.AppendLine($"// === CS2 CompReady Adaptive Autoexec (Safe-by-Design) [{hwTag}] ===");
            sb.AppendLine();
            sb.AppendLine("// --- Сеть и соединение ---");
            sb.AppendLine(unstableNet
                ? "rate 524288                    // Сбалансировано для Wi-Fi / нестабильного канала"
                : "rate 786432                    // Стабильная пропускная способность по умолчанию CS2");
            sb.AppendLine(unstableNet
                ? "cl_net_buffer_ticks 1          // Компенсация джиттера/Wi-Fi (1 тик)"
                : "cl_net_buffer_ticks 0          // Минимальная задержка (LAN / 0% потерь)");
            sb.AppendLine("net_maxroutable 1100           // Защита от фрагментации пакетов Valve SDR (Premier) и скачков пинга");
            sb.AppendLine($"mm_dedicated_search_maxping {maxPing}");
            sb.AppendLine();
            sb.AppendLine("// --- FPS, фреймтайм и охлаждение ---");
            sb.AppendLine($"fps_max {fpsMax}                    // Подобрано под ваш экран и железо (0 = без ограничения)");
            sb.AppendLine($"fps_max_ui {effectiveFpsUi}                  // Ограничение FPS в главном меню против нагрева");
            sb.AppendLine("cl_showfps 1                   // Счетчик FPS");
            sb.AppendLine("engine_low_latency_sleep_after_client_tick true // Стабильный фреймтайм Source 2 без микростаттеров");
            sb.AppendLine("r_player_visibility_mode 1     // Повышенный контраст моделей игроков");
            sb.AppendLine("cl_hud_telemetry_frametime_show 2");
            sb.AppendLine("cl_hud_telemetry_ping_show 2");
            sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
            sb.AppendLine();
            sb.AppendLine("// --- Радар, звук и соревновательное удобство ---");
            sb.AppendLine("cl_radar_always_centered 0     // Видно всю карту на радаре");
            sb.AppendLine("cl_radar_scale 0.35            // Удобный масштаб радара");
            sb.AppendLine("cl_use_opens_buy_menu 0        // Клавиша E не открывает меню закупки");
            sb.AppendLine("r_drawtracers_firstperson 1    // Трассеры от пуль при стрельбе");
            sb.AppendLine("snd_headphone_eq 0");
            sb.AppendLine();
            sb.AppendLine("// --- Полезные соревновательные бинды ---");
            sb.AppendLine("bind \"c\" \"toggle cl_radar_scale 0.35 0.7\"   // Переключение масштаба радара на C");
            sb.AppendLine("bind \"alt\" \"player_ping\"                    // Быстрая метка на Alt");
            sb.AppendLine("bind \"n\" \"sv_cheats 1; noclip\"              // Полет для тренировки раскидок локально");
            sb.AppendLine();
            sb.AppendLine("host_writeconfig");
            return sb.ToString();
        }

        public string BuildAutoexecPreset(string presetId, HardwareSpecsResult? specs, NetworkJitterResult? net)
        {
            int recMax = GetRecommendedFpsMax(specs);
            int recUi = GetRecommendedFpsMaxUi(specs);
            string id = (presetId ?? "").Trim().ToLowerInvariant();

            if (id == "best_for_pc" || id == "smart_pc" || id == "best")
            {
                return BuildBestForPcAutoexec(specs, net);
            }

            if (id == "faceit_lan" || id == "faceit")
            {
                var sb = new StringBuilder();
                sb.AppendLine("// === CS2 CompReady Autoexec [Пресет: FACEIT / LAN] ===");
                sb.AppendLine("rate 786432                        // Стабильная максимальная пропускная способность Sub-Tick");
                sb.AppendLine("cl_net_buffer_ticks 0              // Нулевой сетевой буфер для LAN/оптики (мин. инпут-лаг)");
                sb.AppendLine("mm_dedicated_search_maxping 50");
                sb.AppendLine($"fps_max {(recMax > 0 ? Math.Max(recMax, 240) : 0)}                        // 0 = без искусственного лимита кадров");
                sb.AppendLine($"fps_max_ui {recUi}");
                sb.AppendLine("engine_low_latency_sleep_after_client_tick true // Стабильный фреймтайм Source 2 без статтеров");
                sb.AppendLine("snd_mixahead 0.025                 // Стабильный буфер звука без треска и заиканий");
                sb.AppendLine("r_player_visibility_mode 1         // Повышенный контраст моделей игроков");
                sb.AppendLine("cl_hud_telemetry_frametime_show 2");
                sb.AppendLine("cl_hud_telemetry_ping_show 2");
                sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
                sb.AppendLine("cl_radar_always_centered 0");
                sb.AppendLine("cl_radar_scale 0.35");
                sb.AppendLine("cl_use_opens_buy_menu 0");
                sb.AppendLine("r_drawtracers_firstperson 1");
                sb.AppendLine("bind \"alt\" \"player_ping\"");
                sb.AppendLine("host_writeconfig");
                return sb.ToString();
            }

            if (id == "wifi_buffer" || id == "wifi")
            {
                var sb = new StringBuilder();
                sb.AppendLine("// === CS2 CompReady Autoexec [Пресет: Wi-Fi с буфером тиков] ===");
                sb.AppendLine("rate 524288                        // Оптимальный битрейт без захлёбывания Wi-Fi канала");
                sb.AppendLine("cl_net_buffer_ticks 1              // Буфер 1 тик — гасит телепорты и скачки джиттера на Wi-Fi");
                sb.AppendLine("mm_dedicated_search_maxping 75");
                sb.AppendLine($"fps_max {(recMax > 0 ? recMax : 240)}");
                sb.AppendLine($"fps_max_ui {recUi}");
                sb.AppendLine("engine_low_latency_sleep_after_client_tick true // Стабильный фреймтайм Source 2 без статтеров");
                sb.AppendLine("snd_mixahead 0.025                 // Стабильный буфер звука без треска и заиканий");
                sb.AppendLine("r_player_visibility_mode 1");
                sb.AppendLine("cl_hud_telemetry_frametime_show 2");
                sb.AppendLine("cl_hud_telemetry_ping_show 2");
                sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
                sb.AppendLine("cl_radar_always_centered 0");
                sb.AppendLine("cl_radar_scale 0.35");
                sb.AppendLine("cl_use_opens_buy_menu 0");
                sb.AppendLine("host_writeconfig");
                return sb.ToString();
            }

            if (id == "low_end_pc" || id == "low_end" || id == "weak_pc")
            {
                var lowSb = new StringBuilder();
                lowSb.AppendLine("// === CS2 CompReady Autoexec [Пресет: Слабый ПК (i5 5-го пок. / 2-4 ядра)] ===");
                lowSb.AppendLine("rate 524288                        // Меньше нагрузки на слабый CPU при разборе пакетов");
                lowSb.AppendLine("cl_net_buffer_ticks 1              // Плавное сглаживание при редких просадках CPU");
                lowSb.AppendLine("mm_dedicated_search_maxping 75");
                lowSb.AppendLine("fps_max 120                        // Ровный фреймтайм без перегрева и 100% упора CPU");
                lowSb.AppendLine("fps_max_ui 45                      // Минимальный нагрев и нагрузка в главном меню");
                lowSb.AppendLine("cl_showfps 1");
                lowSb.AppendLine("engine_low_latency_sleep_after_client_tick true // Стабильный фреймтайм Source 2 без статтеров");
                lowSb.AppendLine("snd_mixahead 0.05                  // Увеличенный буфер звука — без треска на 2-4 ядрах");
                lowSb.AppendLine("r_player_visibility_mode 1         // Хорошая видимость противников на низких настройках");
                lowSb.AppendLine("r_drawtracers_firstperson 0        // Снижает нагрузку от отрисовки трассеров");
                lowSb.AppendLine("cl_hud_telemetry_frametime_show 2");
                lowSb.AppendLine("cl_hud_telemetry_ping_show 2");
                lowSb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
                lowSb.AppendLine("cl_radar_always_centered 0");
                lowSb.AppendLine("cl_radar_scale 0.35");
                lowSb.AppendLine("cl_use_opens_buy_menu 0");
                lowSb.AppendLine("snd_headphone_eq 0");
                lowSb.AppendLine("host_writeconfig");
                return lowSb.ToString();
            }

            // По умолчанию — «Макс. FPS (без лимита, безопасно для High-End CPU / i9 KF)»
            var maxSb = new StringBuilder();
            maxSb.AppendLine("// === CS2 CompReady Autoexec [Пресет: Макс. FPS — без лимита кадров] ===");
            maxSb.AppendLine(specs?.NetworkType == "Wi-Fi" ? "rate 524288" : "rate 786432");
            maxSb.AppendLine(specs?.NetworkType == "Wi-Fi" ? "cl_net_buffer_ticks 1" : "cl_net_buffer_ticks 0");
            maxSb.AppendLine("mm_dedicated_search_maxping 65");
            maxSb.AppendLine("fps_max 0                          // Снято ограничение FPS — максимум возможностей ПК");
            maxSb.AppendLine($"fps_max_ui {recUi}                     // Ограничение FPS в главном меню против нагрева");
            maxSb.AppendLine("cl_showfps 1");
            maxSb.AppendLine("engine_low_latency_sleep_after_client_tick true // Стабильный фреймтайм Source 2 без вылетов");
            maxSb.AppendLine("snd_mixahead 0.025                 // Стабильный буфер звука без треска");
            maxSb.AppendLine("r_player_visibility_mode 1         // Чёткий контраст силуэтов");
            maxSb.AppendLine("cl_hud_telemetry_frametime_show 2");
            maxSb.AppendLine("cl_hud_telemetry_ping_show 2");
            maxSb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
            maxSb.AppendLine("cl_radar_always_centered 0");
            maxSb.AppendLine("cl_radar_scale 0.35");
            maxSb.AppendLine("cl_use_opens_buy_menu 0");
            maxSb.AppendLine("r_drawtracers_firstperson 1");
            maxSb.AppendLine("snd_headphone_eq 0");
            maxSb.AppendLine("host_writeconfig");
            return maxSb.ToString();
        }

        public string BuildBestForPcAutoexec(HardwareSpecsResult? specs, NetworkJitterResult? net)
        {
            var sb = new StringBuilder();
            bool isWifi = specs?.NetworkType == "Wi-Fi" || (net?.Jitter ?? 0) > 3.0 || (net?.PacketLossPercent ?? 0) > 0;
            int rate = isWifi ? 524288 : 786432;
            int buffer = isWifi ? 1 : 0;
            int hz = specs?.ScreenRefreshRateHz > 0 ? specs.ScreenRefreshRateHz : 144;
            int recMax = GetRecommendedFpsMax(specs);
            int recUi = specs?.IsLaptop == true ? 64 : 120;

            sb.AppendLine("// ===============================================================================");
            sb.AppendLine("// 🔥 CS2 CompReady // ЛУЧШИЙ КОНФИГ ПОД ВАШ ПК (СТАБИЛЬНЫЙ FPS И МИН. ЗАДЕРЖКА)");
            sb.AppendLine($"// Процессор: {specs?.Cpu ?? "Авто"} ({specs?.CpuCores ?? 6} ядер / {specs?.LogicalProcessors ?? 12} потоков)");
            sb.AppendLine($"// Видеокарта: {specs?.Gpu ?? "Авто"} ({specs?.Vram ?? "VRAM"}) | Платформа: {(specs?.IsLaptop == true ? "Ноутбук" : "ПК")}");
            sb.AppendLine($"// Экран: {hz} Hz | Сеть: {specs?.NetworkType ?? "Ethernet"} (Буфер тиков: {buffer})");
            sb.AppendLine("// ===============================================================================");
            sb.AppendLine();
            sb.AppendLine("// --- СЕТЬ, HITREG И СУБ-ТИК ---");
            sb.AppendLine($"rate {rate}                       // Стабильный сетевой битрейт без потерь пакетов");
            sb.AppendLine($"cl_net_buffer_ticks {buffer}              // {(buffer == 0 ? "0 = минимальная задержка тиков для оптики/LAN" : "1 = сглаживание скачков Wi-Fi и джиттера")}");
            sb.AppendLine("net_maxroutable 1100               // Защита пакетов Premier SDR от фрагментации на PPPoE/роутере");
            sb.AppendLine("mm_dedicated_search_maxping 50");
            sb.AppendLine();
            sb.AppendLine("// --- FPS И СТАБИЛЬНОСТЬ ВРЕМЕНИ КАДРА ---");
            sb.AppendLine($"fps_max {(recMax > 0 ? recMax : 0)}                          // 0 = без ограничения FPS");
            sb.AppendLine($"fps_max_ui {recUi}                     // Ограничение FPS в главном меню для сбережения температур");
            sb.AppendLine("engine_low_latency_sleep_after_client_tick true // Стабильный фреймтайм Source 2");
            sb.AppendLine("r_player_visibility_mode 1         // Высокий контраст контуров игроков");
            sb.AppendLine();
            sb.AppendLine("// --- ТЕЛЕМЕТРИЯ FACEIT & СОСТЯЗАНИЙ ---");
            sb.AppendLine("cl_hud_telemetry_frametime_show 2  // Мониторинг времени кадра (ms)");
            sb.AppendLine("cl_hud_telemetry_ping_show 2       // Мониторинг пинга в реальном времени");
            sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2 // Мониторинг дропов пакетов");
            sb.AppendLine();
            sb.AppendLine("// --- КИБЕРСПОРТИВНЫЙ РАДАР И ЗВУК ---");
            sb.AppendLine("cl_radar_always_centered 0         // Обзор всей карты на радаре");
            sb.AppendLine("cl_radar_scale 0.35                // Оптимальный масштаб карты");
            sb.AppendLine("cl_radar_rotate 1");
            sb.AppendLine("cl_radar_icon_scale_min 0.6");
            sb.AppendLine("cl_use_opens_buy_menu 0            // Запрет случайного открытия магазина на E");
            sb.AppendLine("snd_headphone_eq 0                 // Чистый нейтральный звук без искажения шагов");
            sb.AppendLine("snd_mixahead 0.025                 // Стабильный буфер звука без треска и заиканий");
            sb.AppendLine("cl_autohelp 0                      // Отключение всплывающих подсказок");
            sb.AppendLine("gameinstructor_enable 0");
            sb.AppendLine("r_drawtracers_firstperson 1        // Трассеры от первого лица для контроля спрея");
            sb.AppendLine();
            sb.AppendLine("// --- КИБЕРСПОРТИВНЫЕ БИНДЫ ---");
            sb.AppendLine("bind \"mwheeldown\" \"+jump\"          // Прыжок на колесо мыши вниз (распрыг)");
            sb.AppendLine("bind \"mwheelup\" \"+jump\"            // Прыжок на колесо мыши вверх");
            sb.AppendLine("bind \"alt\" \"player_ping\"           // Быстрая метка врага/позиции на Alt");
            sb.AppendLine();
            sb.AppendLine("host_writeconfig");
            return sb.ToString();
        }

        public string SaveAutoexecWithBackup(string cfgDir, string content)
        {
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string target = Path.Combine(cfgDir, "autoexec.cfg");
            if (File.Exists(target))
            {
                string backupDir = AppInstallService.BackupsDir;
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                File.Copy(target, Path.Combine(backupDir, "autoexec_prev.cfg"), true);
            }
            File.WriteAllText(target, content, new UTF8Encoding(false));
            return target;
        }

        public static string BuildSafeSteamLaunchOptions(bool useConsole, bool useNoJoy, bool useExecAutoexec, int fpsMax = 0, bool forceUncappedFpsZero = false)
        {
            var args = new List<string>();
            if (useConsole) args.Add("-console");
            if (useNoJoy) args.Add("-nojoy");
            if (useExecAutoexec) args.Add("+exec autoexec.cfg");
            if (forceUncappedFpsZero) args.Add("+fps_max 0");
            else if (fpsMax > 0) args.Add($"+fps_max {fpsMax}");
            return string.Join(" ", args);
        }

        public static string SanitizeLaunchOptions(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "-console -nojoy +exec autoexec.cfg";
            // Убираем устаревшие/вредные флаги -high и -threads <N>
            string cleaned = Regex.Replace(raw, @"(^|\s)-threads\s+\d+(?=\s|$)", " ", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"(^|\s)-high(?=\s|$)", " ", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"\s{2,}", " ").Trim();
            return string.IsNullOrWhiteSpace(cleaned) ? "-console -nojoy +exec autoexec.cfg" : cleaned;
        }

        public sealed record ProCrosshairPreset(
            string Key,
            string PlayerName,
            string Description,
            string DpiSensNote,
            string ResolutionNote,
            int VideoWidth,
            int VideoHeight,
            string[] Commands);

        public static IReadOnlyList<ProCrosshairPreset> GetProCrosshairPresets() => new[]
        {
            new ProCrosshairPreset(
                "monesy",
                "m0NESY",
                "AWP / Снайпер · 400 DPI · Sens 2.0 (800 eDPI) · 1280×960 (4:3)",
                "400 DPI | sensitivity 2.0 | zoom 1.0 | eDPI 800",
                "1280×960 (4:3 Stretched)",
                1280,
                960,
                new[]
                {
                    "// Профиль: m0NESY (400 DPI, sensitivity 2.0, 800 eDPI, 1280x960 4:3 Stretched)",
                    "sensitivity \"2.0\"",
                    "zoom_sensitivity_ratio \"1.0\"",
                    "m_yaw \"0.022\"",
                    "m_pitch \"0.022\"",
                    "cl_crosshairstyle 4",
                    "cl_crosshairsize 2",
                    "cl_crosshairthickness 0",
                    "cl_crosshairgap -3",
                    "cl_crosshair_drawoutline 0",
                    "cl_crosshairdot 0",
                    "cl_crosshaircolor 1",
                    "cl_crosshairalpha 255",
                    "cl_crosshair_sniper_width 1",
                    "cl_crosshair_recoil 0",
                    "viewmodel_fov 68",
                    "viewmodel_offset_x 2.5",
                    "viewmodel_offset_y 0",
                    "viewmodel_offset_z -1.5",
                    "viewmodel_presetpos 2",
                    "cl_radar_always_centered 0",
                    "cl_radar_scale 0.35",
                    "cl_radar_icon_scale_min 0.7",
                    "cl_hud_radar_scale 1.15",
                    "cl_hud_color 0",
                    "snd_headphone_eq 0",
                    "snd_spatialize_lerp 0.5",
                    "snd_steamaudio_enable_perspective_correction 1",
                    "snd_mute_losefocus 0"
                }),
            new ProCrosshairPreset(
                "donk",
                "donk",
                "Агрессивный рифлер · 800 DPI · Sens 1.25 (1000 eDPI) · 1280×960 (4:3)",
                "800 DPI | sensitivity 1.25 | zoom 1.0 | eDPI 1000",
                "1280×960 (4:3 Stretched)",
                1280,
                960,
                new[]
                {
                    "// Профиль: donk (800 DPI, sensitivity 1.25, 1000 eDPI, 1280x960 4:3 Stretched)",
                    "sensitivity \"1.25\"",
                    "zoom_sensitivity_ratio \"1.0\"",
                    "m_yaw \"0.022\"",
                    "m_pitch \"0.022\"",
                    "cl_crosshairstyle 4",
                    "cl_crosshairsize 1",
                    "cl_crosshairthickness 0",
                    "cl_crosshairgap -4",
                    "cl_crosshair_drawoutline 0",
                    "cl_crosshairdot 0",
                    "cl_crosshaircolor 4",
                    "cl_crosshairalpha 255",
                    "cl_crosshair_sniper_width 1",
                    "cl_crosshair_recoil 0",
                    "viewmodel_fov 68",
                    "viewmodel_offset_x 2.5",
                    "viewmodel_offset_y 0",
                    "viewmodel_offset_z -1.5",
                    "viewmodel_presetpos 2",
                    "cl_radar_always_centered 0",
                    "cl_radar_scale 0.35",
                    "cl_radar_icon_scale_min 0.65",
                    "cl_hud_radar_scale 1.15",
                    "cl_hud_color 1",
                    "snd_headphone_eq 1",
                    "snd_spatialize_lerp 0.5",
                    "snd_steamaudio_enable_perspective_correction 1",
                    "snd_mute_losefocus 0"
                }),
            new ProCrosshairPreset(
                "zywoo",
                "ZywOo",
                "Универсальный гибрид · 400 DPI · Sens 2.0 (800 eDPI) · 1280×960 (4:3)",
                "400 DPI | sensitivity 2.0 | zoom 1.0 | eDPI 800",
                "1280×960 (4:3 Stretched)",
                1280,
                960,
                new[]
                {
                    "// Профиль: ZywOo (400 DPI, sensitivity 2.0, 800 eDPI, 1280x960 4:3 Stretched)",
                    "sensitivity \"2.0\"",
                    "zoom_sensitivity_ratio \"1.0\"",
                    "m_yaw \"0.022\"",
                    "m_pitch \"0.022\"",
                    "cl_crosshairstyle 4",
                    "cl_crosshairsize 2",
                    "cl_crosshairthickness 0.5",
                    "cl_crosshairgap -3",
                    "cl_crosshair_drawoutline 0",
                    "cl_crosshairdot 0",
                    "cl_crosshaircolor 1",
                    "cl_crosshairalpha 255",
                    "cl_crosshair_sniper_width 1",
                    "cl_crosshair_recoil 0",
                    "viewmodel_fov 68",
                    "viewmodel_offset_x 2.5",
                    "viewmodel_offset_y 0",
                    "viewmodel_offset_z -1.5",
                    "viewmodel_presetpos 2",
                    "cl_radar_always_centered 0",
                    "cl_radar_scale 0.4",
                    "cl_radar_icon_scale_min 0.6",
                    "cl_hud_radar_scale 1.1",
                    "cl_hud_color 0",
                    "snd_headphone_eq 0",
                    "snd_spatialize_lerp 0.4",
                    "snd_steamaudio_enable_perspective_correction 1",
                    "snd_mute_losefocus 0"
                }),
            new ProCrosshairPreset(
                "niko",
                "NiKo",
                "One-Tap рифлер · 800 DPI · Sens 0.755 (604 eDPI) · 1152×864 (4:3)",
                "800 DPI | sensitivity 0.755 | zoom 1.0 | eDPI 604",
                "1152×864 (4:3 Stretched)",
                1152,
                864,
                new[]
                {
                    "// Профиль: NiKo (800 DPI, sensitivity 0.755, 604 eDPI, 1152x864 4:3 Stretched)",
                    "sensitivity \"0.755\"",
                    "zoom_sensitivity_ratio \"1.0\"",
                    "m_yaw \"0.022\"",
                    "m_pitch \"0.022\"",
                    "cl_crosshairstyle 4",
                    "cl_crosshairsize 1.5",
                    "cl_crosshairthickness 0.5",
                    "cl_crosshairgap -4",
                    "cl_crosshair_drawoutline 0",
                    "cl_crosshairdot 1",
                    "cl_crosshaircolor 4",
                    "cl_crosshairalpha 255",
                    "cl_crosshair_sniper_width 1",
                    "cl_crosshair_recoil 0",
                    "viewmodel_fov 68",
                    "viewmodel_offset_x 2.5",
                    "viewmodel_offset_y 0",
                    "viewmodel_offset_z -1.5",
                    "viewmodel_presetpos 2",
                    "cl_radar_always_centered 0",
                    "cl_radar_scale 0.35",
                    "cl_radar_icon_scale_min 0.6",
                    "cl_hud_radar_scale 1.15",
                    "cl_hud_color 2",
                    "snd_headphone_eq 0",
                    "snd_spatialize_lerp 0.5",
                    "snd_steamaudio_enable_perspective_correction 1",
                    "snd_mute_losefocus 0"
                }),
            new ProCrosshairPreset(
                "s1mple",
                "s1mple",
                "Снайпер / GOAT · 400 DPI · Sens 3.09 (1236 eDPI) · 1280×960 (4:3)",
                "400 DPI | sensitivity 3.09 | zoom 1.0 | eDPI 1236",
                "1280×960 (4:3 Stretched)",
                1280,
                960,
                new[]
                {
                    "// Профиль: s1mple (400 DPI, sensitivity 3.09, 1236 eDPI, 1280x960 4:3 Stretched)",
                    "sensitivity \"3.09\"",
                    "zoom_sensitivity_ratio \"1.0\"",
                    "m_yaw \"0.022\"",
                    "m_pitch \"0.022\"",
                    "cl_crosshairstyle 4",
                    "cl_crosshairsize 1",
                    "cl_crosshairthickness 1",
                    "cl_crosshairgap -2",
                    "cl_crosshair_drawoutline 0",
                    "cl_crosshairdot 0",
                    "cl_crosshaircolor 4",
                    "cl_crosshairalpha 255",
                    "cl_crosshair_sniper_width 1",
                    "cl_crosshair_recoil 0",
                    "viewmodel_fov 68",
                    "viewmodel_offset_x 2.5",
                    "viewmodel_offset_y 0",
                    "viewmodel_offset_z -1.5",
                    "viewmodel_presetpos 2",
                    "cl_radar_always_centered 0",
                    "cl_radar_scale 0.45",
                    "cl_radar_icon_scale_min 0.7",
                    "cl_hud_radar_scale 1.1",
                    "cl_hud_color 0",
                    "snd_headphone_eq 0",
                    "snd_spatialize_lerp 0.5",
                    "snd_steamaudio_enable_perspective_correction 1",
                    "snd_mute_losefocus 0"
                }),
            new ProCrosshairPreset(
                "ropz",
                "ropz",
                "Люркер / Точный аим · 400 DPI · Sens 1.77 (708 eDPI) · 1920×1080 (16:9)",
                "400 DPI | sensitivity 1.77 | zoom 1.0 | eDPI 708",
                "1920×1080 (16:9 Native)",
                1920,
                1080,
                new[]
                {
                    "// Профиль: ropz (400 DPI, sensitivity 1.77, 708 eDPI, 1920x1080 16:9 Native)",
                    "sensitivity \"1.77\"",
                    "zoom_sensitivity_ratio \"1.0\"",
                    "m_yaw \"0.022\"",
                    "m_pitch \"0.022\"",
                    "cl_crosshairstyle 4",
                    "cl_crosshairsize 2",
                    "cl_crosshairthickness 0.5",
                    "cl_crosshairgap -3",
                    "cl_crosshair_drawoutline 0",
                    "cl_crosshairdot 0",
                    "cl_crosshaircolor 1",
                    "cl_crosshairalpha 255",
                    "cl_crosshair_sniper_width 1",
                    "cl_crosshair_recoil 0",
                    "viewmodel_fov 68",
                    "viewmodel_offset_x 2",
                    "viewmodel_offset_y 2",
                    "viewmodel_offset_z -2",
                    "viewmodel_presetpos 2",
                    "cl_radar_always_centered 0",
                    "cl_radar_scale 0.4",
                    "cl_radar_icon_scale_min 0.6",
                    "cl_hud_radar_scale 1.1",
                    "cl_hud_color 1",
                    "snd_headphone_eq 0",
                    "snd_spatialize_lerp 0.5",
                    "snd_steamaudio_enable_perspective_correction 1",
                    "snd_mute_losefocus 0"
                })
        };

        public string AppendProCrosshairToAutoexec(string existingCfg, string proKey)
        {
            var presets = GetProCrosshairPresets();
            var preset = presets.FirstOrDefault(p => p.Key.Equals(proKey, StringComparison.OrdinalIgnoreCase)) ?? presets[0];

            // Удаляем как старый блок прицела, так и новый полный блок про-конфига + дублирующие команды
            string cleaned = Regex.Replace(
                existingCfg ?? "",
                @"(\r?\n)*// --- (?:Прицел про-игрока и Viewmodel|Полный конфиг про-игрока).*?// --- Конец блока (?:прицела|про-конфига) ---(\r?\n)*",
                Environment.NewLine,
                RegexOptions.Singleline);

            var block = new StringBuilder();
            block.AppendLine($"// --- Полный конфиг про-игрока [{preset.PlayerName}] ---");
            foreach (var cmd in preset.Commands)
            {
                block.AppendLine(cmd);
            }
            block.AppendLine("// --- Конец блока про-конфига ---");

            int hwIdx = cleaned.LastIndexOf("host_writeconfig", StringComparison.OrdinalIgnoreCase);
            if (hwIdx >= 0)
            {
                return cleaned.Substring(0, hwIdx).TrimEnd()
                     + Environment.NewLine + Environment.NewLine
                     + block.ToString()
                     + Environment.NewLine
                     + cleaned.Substring(hwIdx);
            }

            return cleaned.TrimEnd() + Environment.NewLine + Environment.NewLine + block.ToString() + "host_writeconfig" + Environment.NewLine;
        }

        public string BuildProVideoTxt(string proKey, HardwareSpecsResult? specs)
        {
            var presets = GetProCrosshairPresets();
            var preset = presets.FirstOrDefault(p => p.Key.Equals(proKey, StringComparison.OrdinalIgnoreCase)) ?? presets[0];
            return BuildCs2VideoTxt(specs, preset.VideoWidth, preset.VideoHeight, $"{preset.PlayerName} {preset.ResolutionNote}");
        }

        public string AppendCommunityBindsToAutoexec(string existingCfg)
        {
            string cleaned = Regex.Replace(
                existingCfg ?? "",
                @"(\r?\n)*// --- Бинды сообщества \(PINPAL.*?// --- Конец блока биндов сообщества ---(\r?\n)*",
                Environment.NewLine,
                RegexOptions.Singleline);

            var block = new StringBuilder();
            block.AppendLine("// --- Бинды сообщества (PINPAL / Vektor010 / ndunnett) ---");
            block.AppendLine("// Клатч-режим: переключение голосового чата клавишей V");
            block.AppendLine("alias \"clutch_on\" \"voice_modenable 0; echo [BoostLab] Clutch: voice MUTED; alias clutch_toggle clutch_off\"");
            block.AppendLine("alias \"clutch_off\" \"voice_modenable 1; echo [BoostLab] Clutch: voice ON; alias clutch_toggle clutch_on\"");
            block.AppendLine("alias \"clutch_toggle\" \"clutch_on\"");
            block.AppendLine("bind \"v\" \"clutch_toggle\"");
            block.AppendLine("// Быстрая смена руки и зум радара");
            block.AppendLine("bind \"h\" \"switchhands\"");
            block.AppendLine("bind \"c\" \"toggle cl_radar_scale 0.35 0.7\"");
            block.AppendLine("// Быстрый запуск тренировочного конфига гранат (exec prac)");
            block.AppendLine("alias \"prac\" \"exec prac\"");
            block.AppendLine("// Чистый звук Source 2");
            block.AppendLine("snd_mixahead \"0.025\"");
            block.AppendLine("snd_mute_losefocus \"0\"");
            block.AppendLine("// --- Конец блока биндов сообщества ---");

            int hwIdx = cleaned.LastIndexOf("host_writeconfig", StringComparison.OrdinalIgnoreCase);
            if (hwIdx >= 0)
            {
                return cleaned.Substring(0, hwIdx).TrimEnd()
                     + Environment.NewLine + Environment.NewLine
                     + block.ToString()
                     + Environment.NewLine
                     + cleaned.Substring(hwIdx);
            }

            return cleaned.TrimEnd() + Environment.NewLine + Environment.NewLine + block.ToString() + "host_writeconfig" + Environment.NewLine;
        }

        public string BuildCs2PracCfg()
        {
            return string.Join(Environment.NewLine, new[]
            {
                "// ============================================================================",
                "// BoostLab CS2 - Тренировка гранат и раскидок (prac.cfg, стиль PINPAL)",
                "// Напишите в консоли CS2: exec prac",
                "// ============================================================================",
                "sv_cheats \"1\"",
                "bot_kick",
                "mp_warmup_end",
                "mp_roundtime \"60\"",
                "mp_roundtime_defuse \"60\"",
                "mp_roundtime_hostage \"60\"",
                "mp_freezetime \"0\"",
                "mp_buy_anywhere \"1\"",
                "mp_buytime \"9999\"",
                "mp_maxmoney \"60000\"",
                "mp_startmoney \"60000\"",
                "sv_infinite_ammo \"1\"",
                "ammo_grenade_limit_total \"5\"",
                "sv_grenade_trajectory_prac_pipreview \"1\"",
                "sv_grenade_trajectory_prac_trailtime \"8\"",
                "sv_showimpacts \"1\"",
                "sv_showimpacts_time \"6\"",
                "mp_autoteambalance \"0\"",
                "mp_limitteams \"0\"",
                "// T = повтор последней гранаты, N = noclip",
                "bind \"t\" \"sv_rethrow_last_grenade\"",
                "bind \"n\" \"noclip\"",
                "mp_restartgame \"1\"",
                "echo \"[BoostLab] prac.cfg загружен! T = повтор гранаты, N = noclip.\""
            }) + Environment.NewLine;
        }

        public string SavePracCfg(string cfgDirectory)
        {
            if (!Directory.Exists(cfgDirectory)) Directory.CreateDirectory(cfgDirectory);
            string target = Path.Combine(cfgDirectory, "prac.cfg");
            File.WriteAllText(target, BuildCs2PracCfg(), new UTF8Encoding(false));
            return target;
        }

        public string BuildNvidiaProfileInspectorCs2Nip()
        {
            return @"<?xml version=""1.0"" encoding=""utf-8""?>
<ArrayOfProfile>
  <Profile>
    <ProfileName>Counter-strike 2</ProfileName>
    <Executeables>
      <string>cs2.exe</string>
    </Executeables>
    <Settings>
      <ProfileSetting>
        <SettingNameInfo>Preferred refresh rate</SettingNameInfo>
        <SettingID>6600001</SettingID>
        <SettingValue>1</SettingValue>
        <ValueType>Dword</ValueType>
      </ProfileSetting>
      <ProfileSetting>
        <SettingNameInfo>Power management mode</SettingNameInfo>
        <SettingID>274197361</SettingID>
        <SettingValue>1</SettingValue>
        <ValueType>Dword</ValueType>
      </ProfileSetting>
      <ProfileSetting>
        <SettingNameInfo>Low Latency Mode</SettingNameInfo>
        <SettingID>277041154</SettingID>
        <SettingValue>1</SettingValue>
        <ValueType>Dword</ValueType>
      </ProfileSetting>
      <ProfileSetting>
        <SettingNameInfo>Texture filtering - Quality</SettingNameInfo>
        <SettingID>13510289</SettingID>
        <SettingValue>20</SettingValue>
        <ValueType>Dword</ValueType>
      </ProfileSetting>
      <ProfileSetting>
        <SettingNameInfo>Threaded optimization</SettingNameInfo>
        <SettingID>549528094</SettingID>
        <SettingValue>1</SettingValue>
        <ValueType>Dword</ValueType>
      </ProfileSetting>
      <ProfileSetting>
        <SettingNameInfo>Vertical Sync</SettingNameInfo>
        <SettingID>11041231</SettingID>
        <SettingValue>138504007</SettingValue>
        <ValueType>Dword</ValueType>
      </ProfileSetting>
    </Settings>
  </Profile>
</ArrayOfProfile>
";
        }

        public sealed class Cs2PortableProfile
        {
            public string EngineVersion { get; set; } = "1.5.0";
            public string ExportedAtLocal { get; set; } = "";
            public string SourceDeviceMode { get; set; } = "";
            public string AutoexecPreset { get; set; } = "max_fps";
            public string ProCrosshairKey { get; set; } = "";
            public string SteamLaunchOptions { get; set; } = "-console -nojoy +exec autoexec.cfg";
            public string AutoexecContent { get; set; } = "";
        }

        public string ExportProfileToJson(Cs2PortableProfile profile)
        {
            profile.EngineVersion = "1.5.0";
            profile.ExportedAtLocal = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            profile.SteamLaunchOptions = SanitizeLaunchOptions(profile.SteamLaunchOptions);
            return System.Text.Json.JsonSerializer.Serialize(profile, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        }

        public Cs2PortableProfile? ImportProfileFromJson(string json)
        {
            var profile = System.Text.Json.JsonSerializer.Deserialize<Cs2PortableProfile>(json);
            if (profile != null)
            {
                profile.SteamLaunchOptions = SanitizeLaunchOptions(profile.SteamLaunchOptions);
            }
            return profile;
        }

        public string ClassifyHardwareTier(HardwareSpecsResult? specs)
        {
            if (specs == null) return "Mid-Range";
            string gpu = (specs.Gpu ?? "").ToUpperInvariant();
            int vram = specs.VramGb;
            int ram = specs.RamTotalGb;
            int cores = specs.CpuCores > 0 ? specs.CpuCores : 4;

            bool isHigh = gpu.Contains("4070") || gpu.Contains("4080") || gpu.Contains("4090")
                       || gpu.Contains("5070") || gpu.Contains("5080") || gpu.Contains("5090")
                       || gpu.Contains("7800") || gpu.Contains("7900") || gpu.Contains("8800") || gpu.Contains("8900")
                       || (vram >= 12 && ram >= 24 && cores >= 8);

            if (isHigh) return "High-End / Pro";

            bool isLow = specs.HasBasicMicrosoftAdapter
                      || gpu.Contains("UHD") || gpu.Contains("HD GRAPHICS") || gpu.Contains("IRIS")
                      || gpu.Contains("VEGA") || gpu.Contains("GTX 7") || gpu.Contains("GTX 9")
                      || gpu.Contains("GTX 1050") || gpu.Contains("GTX 1060") || gpu.Contains("GTX 1650")
                      || ram < 16 || cores <= 4 || (vram > 0 && vram <= 4 && !gpu.Contains("RTX"));

            if (isLow) return "Low-End";
            return "Mid-Range";
        }

        public string? DetectActiveSteamUserLocalCfgDirectory()
        {
            try
            {
                int activeUserId = 0;
                try
                {
                    var activeVal = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
                    if (activeVal != null) activeUserId = Convert.ToInt32(activeVal);
                }
                catch { }

                foreach (var lib in GetAllSteamLibraryPaths())
                {
                    string userdata = Path.Combine(lib, "userdata");
                    if (!Directory.Exists(userdata)) continue;

                    if (activeUserId > 0)
                    {
                        string directCfg = Path.Combine(userdata, activeUserId.ToString(), "730", "local", "cfg");
                        if (Directory.Exists(directCfg)) return directCfg;
                    }

                    // Берём последний активный аккаунтuserdata\<ID>\730\local\cfg
                    var candidate = Directory.EnumerateDirectories(userdata)
                        .Select(u => Path.Combine(u, "730", "local", "cfg"))
                        .Where(Directory.Exists)
                        .OrderByDescending(d => Directory.GetLastWriteTimeUtc(d))
                        .FirstOrDefault();

                    if (!string.IsNullOrWhiteSpace(candidate))
                        return candidate;
                }
            }
            catch { }
            return null;
        }

        public string BuildCs2VideoTxt(HardwareSpecsResult? specs, int? overrideWidth = null, int? overrideHeight = null, string? proLabel = null, string? modeOverride = null)
        {
            string tier = ClassifyHardwareTier(specs);
            string mode = (modeOverride ?? "").Trim().ToLowerInvariant();
            bool isLowEndMode = mode == "low_end_pc" || mode == "low_end" || mode == "weak_pc";
            bool isMaxFpsMode = mode == "max_fps";
            string gpu = (specs?.Gpu ?? "").ToUpperInvariant();
            bool isNvidia = gpu.Contains("NVIDIA") || gpu.Contains("RTX") || gpu.Contains("GTX");

            string csmQuality = isLowEndMode || isMaxFpsMode || tier == "Low-End" ? "0" : "1";
            string msaa = isLowEndMode || isMaxFpsMode || tier == "Low-End" ? "0" : "2";
            string shaderQual = "0";
            string particleQual = "0";
            string textureDetail = isLowEndMode || isMaxFpsMode || tier == "Low-End" ? "0" : "1";
            string texMaxRes = isLowEndMode ? "512" : (textureDetail == "0" ? "1024" : "2048");
            string aoQual = "0";                              // Ambient Occlusion Выкл — убирает статтеры и просадки P1%
            string lowLatency = "1";                          // Reflex Вкл (без +Boost, чтобы не вызывать LowLatencySleep пики)

            int w = isLowEndMode ? 1024 : 1280;
            int h = isLowEndMode ? 768 : 960;
            int hz = specs?.ScreenRefreshRateHz >= 60 ? specs.ScreenRefreshRateHz : 144;
            if (overrideWidth.HasValue && overrideHeight.HasValue && overrideWidth.Value > 0 && overrideHeight.Value > 0)
            {
                w = overrideWidth.Value;
                h = overrideHeight.Value;
            }
            else if (!isLowEndMode && !isMaxFpsMode && !string.IsNullOrWhiteSpace(specs?.CurrentResolution))
            {
                var parts = specs.CurrentResolution.Split('x', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && int.TryParse(parts[0], out int pw) && int.TryParse(parts[1], out int ph) && tier == "High-End / Pro")
                {
                    w = pw;
                    h = ph;
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("\"video.cfg\"");
            sb.AppendLine("{");
            sb.AppendLine($"\t\"Version\"\t\t\"16\"");
            sb.AppendLine($"\t\"VendorID\"\t\t\"{(isNvidia ? "4318" : "4098")}\"");
            sb.AppendLine($"\t\"setting.cpu_level\"\t\t\"{(isLowEndMode || isMaxFpsMode || tier == "Low-End" ? "0" : "1")}\"");
            sb.AppendLine($"\t\"setting.gpu_level\"\t\t\"0\"");
            sb.AppendLine($"\t\"setting.mat_antialias\"\t\t\"0\"");
            sb.AppendLine($"\t\"setting.msaa_samples\"\t\t\"{msaa}\"");
            sb.AppendLine($"\t\"setting.r_csgo_cmaa_enable\"\t\t\"{(!isLowEndMode && !isMaxFpsMode && msaa == "0" ? "1" : "0")}\"");
            sb.AppendLine($"\t\"setting.csm_quality_level\"\t\t\"{csmQuality}\"");
            sb.AppendLine($"\t\"setting.shaderquality\"\t\t\"{shaderQual}\"");
            sb.AppendLine($"\t\"setting.particle_fallback_multiplier\"\t\t\"{particleQual}\"");
            sb.AppendLine($"\t\"setting.r_texturefilteringquality\"\t\t\"{(isLowEndMode || isMaxFpsMode || tier == "Low-End" ? "0" : "2")}\"");
            sb.AppendLine($"\t\"setting.r_aoproxy_enable\"\t\t\"{aoQual}\"");
            sb.AppendLine($"\t\"setting.r_low_latency\"\t\t\"{lowLatency}\"");
            sb.AppendLine($"\t\"setting.mat_vsync\"\t\t\"0\"");
            sb.AppendLine($"\t\"setting.fullscreen\"\t\t\"1\"");
            sb.AppendLine($"\t\"setting.nowindowborder\"\t\t\"0\"");
            sb.AppendLine($"\t\"setting.defaultres\"\t\t\"{w}\"");
            sb.AppendLine($"\t\"setting.defaultresheight\"\t\t\"{h}\"");
            sb.AppendLine($"\t\"setting.refreshrate_numerator\"\t\t\"{hz}\"");
            sb.AppendLine($"\t\"setting.refreshrate_denominator\"\t\t\"1\"");
            sb.AppendLine($"\t\"setting.r_texture_stream_max_resolution\"\t\t\"{texMaxRes}\"");
            sb.AppendLine("}");
            return sb.ToString();
        }

        public string SaveCs2VideoWithBackup(string localCfgDir, string content)
        {
            if (!Directory.Exists(localCfgDir)) Directory.CreateDirectory(localCfgDir);
            string target = Path.Combine(localCfgDir, "cs2_video.txt");
            if (File.Exists(target))
            {
                string localBak = Path.Combine(localCfgDir, "cs2_video.txt.bak");
                if (!File.Exists(localBak))
                {
                    File.Copy(target, localBak, true);
                }
                string backupDir = AppInstallService.BackupsDir;
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                File.Copy(target, Path.Combine(backupDir, "cs2_video_prev.txt"), true);
            }
            File.WriteAllText(target, content, new UTF8Encoding(false));
            return target;
        }

        public List<string> RestoreAllConfigBackups()
        {
            var logs = new List<string>();
            string? cfgDir = DetectCs2CfgDirectory();
            string backupDir = AppInstallService.BackupsDir;

            if (!string.IsNullOrWhiteSpace(cfgDir))
            {
                string autoexecTarget = Path.Combine(cfgDir, "autoexec.cfg");
                string[] bakCandidates =
                {
                    Path.Combine(backupDir, "autoexec_prev.cfg"),
                    Path.Combine(cfgDir, "autoexec_prev.cfg"),
                    Path.Combine(cfgDir, "autoexec.cfg.bak")
                };
                var foundAutoBak = bakCandidates.FirstOrDefault(File.Exists);
                if (!string.IsNullOrWhiteSpace(foundAutoBak))
                {
                    File.Copy(foundAutoBak, autoexecTarget, true);
                    logs.Add($"✓ Восстановлен прежний autoexec.cfg из бэкапа ({Path.GetFileName(foundAutoBak)}).");
                }
            }

            string? localCfgDir = DetectActiveSteamUserLocalCfgDirectory();
            if (!string.IsNullOrWhiteSpace(localCfgDir))
            {
                string videoTarget = Path.Combine(localCfgDir, "cs2_video.txt");
                string[] videoBakCandidates =
                {
                    Path.Combine(localCfgDir, "cs2_video.txt.bak"),
                    Path.Combine(backupDir, "cs2_video_prev.txt")
                };
                var foundVidBak = videoBakCandidates.FirstOrDefault(File.Exists);
                if (!string.IsNullOrWhiteSpace(foundVidBak))
                {
                    File.Copy(foundVidBak, videoTarget, true);
                    logs.Add($"✓ Восстановлен прежний cs2_video.txt из бэкапа ({videoTarget}).");
                }
            }

            return logs;
        }

        public (string CleanedText, List<string> RemovedCommands) CleanLegacyCsgoAutoexec(string rawText)
        {
            var removed = new List<string>();
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return (rawText ?? "", removed);
            }

            var legacyKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "cl_interp", "cl_interp_ratio", "cl_updaterate", "cl_cmdrate",
                "cl_interpolate", "cl_lagcompensation", "cl_resend",
                "r_dynamic", "r_eyegloss", "r_eyemove", "muzzleflash_light",
                "mat_queue_mode", "mat_disable_bloom", "fps_max_menu",
                "cl_bob_lower_amt", "cl_bobamt_lat", "cl_bobamt_vert", "cl_bobcycle",
                "cl_righthand", "cl_forcepreload", "snd_legacy_surround",
                "dsp_enhance_stereo", "net_graph", "net_graphpos", "net_graphheight"
            };

            var outputLines = new List<string>();
            var lines = rawText.Replace("\r\n", "\n").Split('\n');
            foreach (var rawLine in lines)
            {
                string trimmed = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    outputLines.Add(rawLine);
                    continue;
                }

                string firstToken = trimmed.Split(new[] { ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim('"') ?? "";
                if (legacyKeys.Contains(firstToken))
                {
                    removed.Add(firstToken);
                    continue;
                }

                if (firstToken.Equals("-high", StringComparison.OrdinalIgnoreCase)
                    || firstToken.Equals("-threads", StringComparison.OrdinalIgnoreCase)
                    || firstToken.Equals("-nod3d9ex", StringComparison.OrdinalIgnoreCase)
                    || firstToken.Equals("-d3d9ex", StringComparison.OrdinalIgnoreCase)
                    || firstToken.Equals("+mat_queue_mode", StringComparison.OrdinalIgnoreCase))
                {
                    removed.Add(firstToken);
                    continue;
                }

                if (firstToken.Equals("rate", StringComparison.OrdinalIgnoreCase))
                {
                    var tokens = trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (tokens.Length >= 2 && int.TryParse(tokens[1].Trim('"', ';'), out int rVal) && (rVal < 196608 || rVal > 1000000))
                    {
                        outputLines.Add("rate \"786432\"");
                        removed.Add($"rate {rVal} → 786432");
                        continue;
                    }
                }

                outputLines.Add(rawLine);
            }

            return (string.Join("\r\n", outputLines), removed);
        }
    }
}