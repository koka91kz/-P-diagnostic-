using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
        /// Очищает временные файлы обновления и в фоне обновляет ярлык для установленной копии.
        /// Возвращает true, если текущий процесс должен завершиться.
        /// </summary>
        public static bool HandleStartupInstallAndRelocate(string[] args)
        {
            try
            {
                EnsureDirectories();
                CleanupTempUpdateLeftovers();
                if (IsRunningFromInstallDir())
                {
                    _ = Task.Run(() => EnsureDesktopShortcut());
                }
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
    }
}
