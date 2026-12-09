using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class ReleaseCheckResult
    {
        public bool Success { get; set; }
        public bool IsNewer { get; set; }
        public string TagName { get; set; } = "";
        public string PublishedAt { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
    }

    public class SelfUpdateService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };
        private static readonly string RepoConfigPath = Path.Combine(AppContext.BaseDirectory, "github_repo.txt");
        private static readonly string UpdateStatePath = Path.Combine(AppContext.BaseDirectory, "update_state.txt");

        static SelfUpdateService()
        {
            if (!Http.DefaultRequestHeaders.Contains("User-Agent"))
                Http.DefaultRequestHeaders.Add("User-Agent", "CS2CompReady-Updater/1.4");
        }

        public string? GetSavedRepo()
        {
            if (!File.Exists(RepoConfigPath)) return null;
            return NormalizeRepo(File.ReadAllText(RepoConfigPath));
        }

        public void SaveRepo(string input)
        {
            string? clean = NormalizeRepo(input);
            if (!string.IsNullOrWhiteSpace(clean))
                File.WriteAllText(RepoConfigPath, clean);
        }

        public static string? NormalizeRepo(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var m = Regex.Match(raw.Trim(), @"(?:github\.com/)?([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+?)(?:\.git|/.*)?$");
            return m.Success ? m.Groups[1].Value : null;
        }

        public async Task<ReleaseCheckResult> CheckLatestReleaseAsync(string repoInput)
        {
            string? repo = NormalizeRepo(repoInput);
            if (string.IsNullOrWhiteSpace(repo))
                return new ReleaseCheckResult { Success = false, ErrorMessage = "Неверный формат. Укажите owner/repo." };

            try
            {
                string apiUrl = $"https://api.github.com/repos/{repo}/releases/latest";
                var resp = await Http.GetAsync(apiUrl);
                if (!resp.IsSuccessStatusCode)
                {
                    return new ReleaseCheckResult
                    {
                        Success = false,
                        ErrorMessage = $"Релиз не найден ({(int)resp.StatusCode}). Проверьте, что репозиторий публичный и GitHub Actions завершил сборку Release."
                    };
                }

                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                var root = doc.RootElement;
                string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "latest" : "latest";
                string published = root.TryGetProperty("published_at", out var p) ? p.GetString() ?? "" : "";

                string exeUrl = "";
                if (root.TryGetProperty("assets", out var assets))
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString() ?? "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            exeUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(exeUrl))
                    return new ReleaseCheckResult { Success = false, ErrorMessage = "В последнем релизе GitHub не найден файл .exe." };

                string prevState = File.Exists(UpdateStatePath) ? File.ReadAllText(UpdateStatePath).Trim() : "";
                string currentStamp = $"{tag}|{published}";

                return new ReleaseCheckResult
                {
                    Success = true,
                    IsNewer = prevState != currentStamp,
                    TagName = tag,
                    PublishedAt = published,
                    DownloadUrl = exeUrl
                };
            }
            catch (Exception ex)
            {
                return new ReleaseCheckResult { Success = false, ErrorMessage = $"Ошибка сети: {ex.Message}" };
            }
        }

        public async Task<bool> DownloadAndApplyUpdateAsync(ReleaseCheckResult release)
        {
            try
            {
                string? currentExe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(currentExe) || !currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    return false;

                string dir = Path.GetDirectoryName(currentExe) ?? AppContext.BaseDirectory;
                string newExe = Path.Combine(dir, "CS2CompReady_new.exe");
                string backupDir = Path.Combine(dir, "Backups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                string backupExe = Path.Combine(backupDir, "CS2CompReady_prev.exe");

                byte[] data = await Http.GetByteArrayAsync(release.DownloadUrl);
                if (data.Length < 100_000 || data[0] != 0x4D || data[1] != 0x5A)
                    return false;

                await File.WriteAllBytesAsync(newExe, data);
                File.Copy(currentExe, backupExe, true);
                File.WriteAllText(UpdateStatePath, $"{release.TagName}|{release.PublishedAt}");

                string batPath = Path.Combine(Path.GetTempPath(), "cs2_compready_swap.cmd");
                string bat = $"@echo off\r\ntimeout /t 2 /nobreak >nul\r\nmove /y \"{newExe}\" \"{currentExe}\" >nul\r\nstart \"\" \"{currentExe}\"\r\ndel \"%~f0\"\r\n";
                File.WriteAllText(batPath, bat);

                Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{batPath}\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                Environment.Exit(0);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}