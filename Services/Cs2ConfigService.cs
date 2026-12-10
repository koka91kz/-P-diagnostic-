using System;
using System.Collections.Generic;
using System.IO;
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

        public static List<string> GetAllSteamLibraryPaths()
        {
            var libraries = new List<string>();

            void AddIfDir(string? p)
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                string clean = p.Replace('/', '\\').Trim().Trim('"');
                if (Directory.Exists(clean) && !libraries.Contains(clean, StringComparer.OrdinalIgnoreCase))
                    libraries.Add(clean);
            }

            try
            {
                AddIfDir(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string);
                string? steamExe = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) as string;
                if (!string.IsNullOrWhiteSpace(steamExe)) AddIfDir(Path.GetDirectoryName(steamExe));
                AddIfDir(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
                AddIfDir(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string);
            }
            catch { }

            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)) continue;
                    string root = drive.RootDirectory.FullName;
                    AddIfDir(Path.Combine(root, "Steam"));
                    AddIfDir(Path.Combine(root, "Program Files (x86)", "Steam"));
                    AddIfDir(Path.Combine(root, "Program Files", "Steam"));
                    AddIfDir(Path.Combine(root, "SteamLibrary"));
                    AddIfDir(Path.Combine(root, "Games", "Steam"));
                    AddIfDir(Path.Combine(root, "Games", "SteamLibrary"));
                    AddIfDir(Path.Combine(root, "Игры", "Steam"));
                    AddIfDir(Path.Combine(root, "Игры", "SteamLibrary"));
                }
            }
            catch { }

            // Читаем libraryfolders.vdf из каждой найденной папки Steam
            for (int i = 0; i < libraries.Count; i++)
            {
                string lib = libraries[i];
                string vdfPath = Path.Combine(lib, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdfPath)) continue;

                try
                {
                    string vdf = File.ReadAllText(vdfPath);
                    foreach (Match m in Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                    {
                        AddIfDir(m.Groups[1].Value.Replace("\\\\", "\\"));
                    }
                    // Поддержка старого формата libraryfolders.vdf ("1" "D:\\SteamLibrary")
                    foreach (Match m in Regex.Matches(vdf, "\"\\d+\"\\s+\"([A-Za-z]:\\\\\\\\[^\"]+)\""))
                    {
                        AddIfDir(m.Groups[1].Value.Replace("\\\\", "\\"));
                    }
                }
                catch { }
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

        public string BuildAutoexec(HardwareSpecsResult? specs, NetworkJitterResult? net, int fpsMax, int maxPing)
        {
            bool unstableNet = (net?.Jitter ?? 0) > 3.5 || (net?.PacketLossPercent ?? 0) > 0 || specs?.NetworkType == "Wi-Fi";
            var sb = new StringBuilder();
            sb.AppendLine("// === CS2 CompReady Autoexec (Safe-by-Design) ===");
            sb.AppendLine($"fps_max {fpsMax}");
            sb.AppendLine($"mm_dedicated_search_maxping {maxPing}");
            sb.AppendLine(unstableNet ? "rate 524288" : "rate 786432");
            sb.AppendLine(unstableNet ? "cl_net_buffer_ticks 1" : "cl_net_buffer_ticks 0");
            sb.AppendLine("engine_low_latency_sleep_after_client_tick true");
            sb.AppendLine("r_player_visibility_mode 1");
            sb.AppendLine("cl_hud_telemetry_frametime_show 2");
            sb.AppendLine("cl_hud_telemetry_ping_show 2");
            sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
            sb.AppendLine("snd_headphone_eq 0");
            sb.AppendLine("host_writeconfig");
            return sb.ToString();
        }

        public string SaveAutoexecWithBackup(string cfgDir, string content)
        {
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string target = Path.Combine(cfgDir, "autoexec.cfg");
            if (File.Exists(target))
            {
                string backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                File.Copy(target, Path.Combine(backupDir, "autoexec_prev.cfg"), true);
            }
            File.WriteAllText(target, content, new UTF8Encoding(false));
            return target;
        }
    }
}