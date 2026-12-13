using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace CS2CompReady.Services
{
    public static class AppInstallService
    {
        public static string InstallDir { get; } = Path.Combine(
            Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\",
            "CS2CompReady");

        public static string InstalledExePath => Path.Combine(InstallDir, "CS2CompReady.exe");
        public static string BackupsDir => Path.Combine(InstallDir, "Backups");
        public static string DownloadsDir => Path.Combine(InstallDir, "Downloads");
        public static string CustomToolsJsonPath => Path.Combine(InstallDir, "custom_tools.json");

        public static string GetAppDataPath(string fileName)
        {
            EnsureDirectories();
            return Path.Combine(InstallDir, fileName);
        }

        public static string GetBackupPath(string fileName)
        {
            EnsureDirectories();
            return Path.Combine(BackupsDir, fileName);
        }

        public static void EnsureDirectories()
        {
            try
            {
                if (!Directory.Exists(InstallDir)) Directory.CreateDirectory(InstallDir);
                if (!Directory.Exists(BackupsDir)) Directory.CreateDirectory(BackupsDir);
                if (!Directory.Exists(DownloadsDir)) Directory.CreateDirectory(DownloadsDir);
            }
            catch { }
        }

        public static bool IsRunningFromInstallDir()
        {
            try
            {
                string? currentExe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(currentExe)) return true;
                if (!currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return true;
                if (Path.GetFileName(currentExe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)) return true;

                string normCur = Path.GetFullPath(currentExe).TrimEnd('\\');
                string normTarget = Path.GetFullPath(InstalledExePath).TrimEnd('\\');
                return string.Equals(normCur, normTarget, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return true;
            }
        }

        /// <summary>
        /// Очищает временные файлы обновления и поддерживает ярлык для установленной копии.
        /// Возвращает true, если текущий процесс должен завершиться.
        /// </summary>
        public static bool HandleStartupInstallAndRelocate(string[] args)
        {
            try
            {
                EnsureDirectories();
                CleanupTempUpdateLeftovers();
                if (IsRunningFromInstallDir())
                    EnsureDesktopShortcut();
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static void EnsureDesktopShortcut()
        {
            try
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrWhiteSpace(desktopDir) || !Directory.Exists(desktopDir)) return;

                string shortcutPath = Path.Combine(desktopDir, "CS2 CompReady.lnk");
                string escShortcut = shortcutPath.Replace("'", "''");
                string escTarget = InstalledExePath.Replace("'", "''");
                string escWorkDir = InstallDir.Replace("'", "''");

                // Используем UTF-16LE Base64, чтобы кириллические пути Рабочего стола (например, C:\Users\Привет\Desktop) работали безошибочно
                string ps = $@"
$wsh = New-Object -ComObject WScript.Shell
$sc = $wsh.CreateShortcut('{escShortcut}')
$sc.TargetPath = '{escTarget}'
$sc.WorkingDirectory = '{escWorkDir}'
$sc.IconLocation = '{escTarget},0'
$sc.Description = 'CS2 CompReady Engine - Оптимизация CS2 и FACEIT'
$sc.Save()
";
                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
                using var p = Process.Start(new ProcessStartInfo("powershell.exe",
                    $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encoded}")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                p?.WaitForExit(3500);
            }
            catch { }
        }

        private static void CleanupPassedDesktopInstaller(string[] args)
        {
            try
            {
                if (args == null || args.Length == 0) return;
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (!string.Equals(args[i], "--cleanup-desktop-exe", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string candidate = args[i + 1].Trim().Trim('"');
                    if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate)) continue;

                    string desktopDir = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)).TrimEnd('\\');
                    string candDir = Path.GetFullPath(Path.GetDirectoryName(candidate) ?? "").TrimEnd('\\');
                    if (string.Equals(candDir, desktopDir, StringComparison.OrdinalIgnoreCase) &&
                        candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(InstalledExePath), StringComparison.OrdinalIgnoreCase))
                    {
                        Thread.Sleep(350);
                        try { File.Delete(candidate); } catch { }
                    }
                }
            }
            catch { }
        }

        private static void CleanupTempUpdateLeftovers()
        {
            try
            {
                foreach (var dir in new[]
                {
                    InstallDir,
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                }.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
                    foreach (var name in new[] { "CS2CompReady_new.tmp", "CS2CompReady_new.exe" })
                    {
                        string p = Path.Combine(dir, name);
                        if (File.Exists(p))
                        {
                            try { File.Delete(p); } catch { }
                        }
                    }
                }
            }
            catch { }
        }

        private static void MigrateLegacyFilesToInstallDir(string oldDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(oldDir) || !Directory.Exists(oldDir)) return;
                if (string.Equals(Path.GetFullPath(oldDir).TrimEnd('\\'), Path.GetFullPath(InstallDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return;

                foreach (var fileName in new[] { "github_repo.txt", "update_state.txt", "update_history.txt" })
                {
                    string src = Path.Combine(oldDir, fileName);
                    string dst = Path.Combine(InstallDir, fileName);
                    if (File.Exists(src))
                    {
                        try
                        {
                            if (!File.Exists(dst)) File.Copy(src, dst, false);
                            File.Delete(src);
                        }
                        catch { }
                    }
                }

                string oldBackups = Path.Combine(oldDir, "Backups");
                if (Directory.Exists(oldBackups))
                {
                    foreach (var f in Directory.EnumerateFiles(oldBackups))
                    {
                        try
                        {
                            string dst = Path.Combine(BackupsDir, Path.GetFileName(f));
                            if (!File.Exists(dst)) File.Copy(f, dst, false);
                            File.Delete(f);
                        }
                        catch { }
                    }

                    try
                    {
                        if (!Directory.EnumerateFileSystemEntries(oldBackups).Any())
                            Directory.Delete(oldBackups, false);
                    }
                    catch { }
                }
            }
            catch { }
        }
    }
}
