using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class CommitHistoryItem
    {
        public string ShaShort { get; set; } = "";
        public string DateLocal { get; set; } = "";
        public string Author { get; set; } = "";
        public string Message { get; set; } = "";
    }

    public class ReleaseCheckResult
    {
        public bool Success { get; set; }
        public bool IsNewer { get; set; }
        public string RepoSlug { get; set; } = "";
        public string TagName { get; set; } = "";
        public string ReleaseName { get; set; } = "";
        public string ReleaseBody { get; set; } = "";
        public string PublishedAt { get; set; } = "";
        public string PublishedLocalFormatted { get; set; } = "";
        public string RelativeAgeText { get; set; } = "";
        public long FileSizeBytes { get; set; }
        public string DownloadUrl { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public List<CommitHistoryItem> RecentCommits { get; set; } = new();
    }

    public class SelfUpdateService
    {
        public const string DefaultRepo = "koka91kz/-P-diagnostic-";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(35) };
        private static readonly HttpClient DownloadClient = new(new HttpClientHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 10
        })
        {
            Timeout = TimeSpan.FromMinutes(15)
        };
        private static readonly string RepoConfigPath = AppInstallService.GetAppDataPath("github_repo.txt");
        private static readonly string UpdateStatePath = AppInstallService.GetAppDataPath("update_state.txt");
        private static readonly string UpdateHistoryPath = AppInstallService.GetAppDataPath("update_history.txt");

        static SelfUpdateService()
        {
            if (!Http.DefaultRequestHeaders.Contains("User-Agent"))
                Http.DefaultRequestHeaders.Add("User-Agent", "CS2CompReady-Updater/1.4");
            if (!DownloadClient.DefaultRequestHeaders.Contains("User-Agent"))
                DownloadClient.DefaultRequestHeaders.Add("User-Agent", "CS2CompReady-Updater/1.4");
        }

        public string? GetSavedRepo()
        {
            if (!File.Exists(RepoConfigPath)) return null;
            return NormalizeRepo(File.ReadAllText(RepoConfigPath));
        }

        public string GetEffectiveRepo() => GetSavedRepo() ?? DefaultRepo;

        public void SaveRepo(string input)
        {
            string? clean = NormalizeRepo(input);
            if (!string.IsNullOrWhiteSpace(clean))
                File.WriteAllText(RepoConfigPath, clean);
        }

        public string GetLastInstalledInfoText()
        {
            try
            {
                if (File.Exists(UpdateHistoryPath))
                    return File.ReadAllText(UpdateHistoryPath, Encoding.UTF8).Trim();
            }
            catch { }

            string exeDate = "неизвестно";
            try
            {
                string? exe = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
                    exeDate = File.GetLastWriteTime(exe).ToString("dd.MM.yyyy HH:mm:ss");
            }
            catch { }

            return $"Текущая версия файла на ПК (дата файла .exe): {exeDate}\nВстроенный набор модулей: v1.4 (Периферия & Экран + Автонастройка CS2, Анализ BIOS, ИИ-FPS CS2, Сеть & Wi-Fi, Драйверы WHQL, ИИ-Чат, Safe-by-Design).";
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
                        RepoSlug = repo,
                        ErrorMessage = $"Релиз не найден ({(int)resp.StatusCode}). Проверьте, что репозиторий публичный и GitHub Actions завершил сборку Release."
                    };
                }

                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                var root = doc.RootElement;
                string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "latest" : "latest";
                string releaseName = root.TryGetProperty("name", out var n) ? n.GetString() ?? "Latest Release" : "Latest Release";
                string releaseBody = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
                string published = root.TryGetProperty("published_at", out var p) ? p.GetString() ?? "" : "";

                string exeUrl = "";
                long exeSize = 0;
                string assetUpdated = "";
                if (root.TryGetProperty("assets", out var assets))
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString() ?? "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            exeUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                            if (asset.TryGetProperty("size", out var sz)) exeSize = sz.GetInt64();
                            if (asset.TryGetProperty("updated_at", out var ua)) assetUpdated = ua.GetString() ?? "";
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(exeUrl))
                    return new ReleaseCheckResult { Success = false, RepoSlug = repo, ErrorMessage = "В последнем релизе GitHub не найден файл .exe." };

                string effectiveIso = !string.IsNullOrWhiteSpace(assetUpdated) ? assetUpdated : published;
                var (localFormatted, relAge) = FormatIsoToLocal(effectiveIso);

                var commits = await FetchRecentCommitsAsync(repo);

                string prevState = File.Exists(UpdateStatePath) ? File.ReadAllText(UpdateStatePath).Trim() : "";
                string currentStamp = $"{tag}|{effectiveIso}";

                return new ReleaseCheckResult
                {
                    Success = true,
                    IsNewer = prevState != currentStamp,
                    RepoSlug = repo,
                    TagName = tag,
                    ReleaseName = releaseName,
                    ReleaseBody = releaseBody.Trim(),
                    PublishedAt = effectiveIso,
                    PublishedLocalFormatted = localFormatted,
                    RelativeAgeText = relAge,
                    FileSizeBytes = exeSize,
                    DownloadUrl = exeUrl,
                    RecentCommits = commits
                };
            }
            catch (Exception ex)
            {
                return new ReleaseCheckResult { Success = false, RepoSlug = repo, ErrorMessage = $"Ошибка сети: {ex.Message}" };
            }
        }

        private async Task<List<CommitHistoryItem>> FetchRecentCommitsAsync(string repo)
        {
            var list = new List<CommitHistoryItem>();
            try
            {
                var resp = await Http.GetAsync($"https://api.github.com/repos/{repo}/commits?per_page=8");
                if (!resp.IsSuccessStatusCode) return list;

                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    string sha = item.TryGetProperty("sha", out var s) ? s.GetString() ?? "" : "";
                    string shaShort = sha.Length >= 7 ? sha.Substring(0, 7) : sha;
                    string msg = "";
                    string author = "";
                    string dateIso = "";

                    if (item.TryGetProperty("commit", out var c))
                    {
                        msg = c.TryGetProperty("message", out var m) ? (m.GetString() ?? "").Trim() : "";
                        if (c.TryGetProperty("author", out var a))
                        {
                            author = a.TryGetProperty("name", out var an) ? an.GetString() ?? "" : "";
                            dateIso = a.TryGetProperty("date", out var ad) ? ad.GetString() ?? "" : "";
                        }
                    }

                    var (localDt, _) = FormatIsoToLocal(dateIso);
                    list.Add(new CommitHistoryItem
                    {
                        ShaShort = shaShort,
                        DateLocal = localDt,
                        Author = author,
                        Message = msg
                    });
                }
            }
            catch { }
            return list;
        }

        private static (string LocalFormatted, string RelativeText) FormatIsoToLocal(string iso)
        {
            if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            {
                var local = dto.ToLocalTime();
                var span = DateTimeOffset.Now - local;
                string rel = span.TotalMinutes < 2 ? "только что"
                    : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} мин. назад"
                    : span.TotalDays < 1 ? $"{(int)span.TotalHours} ч. назад"
                    : $"{(int)span.TotalDays} дн. назад";
                return (local.ToString("dd.MM.yyyy HH:mm:ss"), rel);
            }
            return (iso, "");
        }

        public async Task<(bool Success, string ErrorMessage)> DownloadAndApplyUpdateAsync(
            ReleaseCheckResult release,
            Action<int, double, double>? onProgress = null)
        {
            try
            {
                string? runningExe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(runningExe) || !runningExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    return (false, "Приложение запущено не как .exe файл (режим разработки/скрипт).");
                }

                AppInstallService.EnsureDirectories();
                string dir = AppInstallService.InstallDir;
                string currentExe = AppInstallService.InstalledExePath;
                string tempExe = Path.Combine(dir, "CS2CompReady_new.tmp");
                string newExe = Path.Combine(dir, "CS2CompReady_new.exe");
                string backupDir = AppInstallService.BackupsDir;
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                string backupExe = Path.Combine(backupDir, "CS2CompReady_prev.exe");

                if (File.Exists(tempExe))
                {
                    try { File.Delete(tempExe); } catch { }
                }

                using (var response = await DownloadClient.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        return (false, $"GitHub вернул HTTP статус {(int)response.StatusCode} ({response.ReasonPhrase})");
                    }

                    long totalBytes = response.Content.Headers.ContentLength ?? release.FileSizeBytes;
                    long downloadedBytes = 0;

                    await using (var contentStream = await response.Content.ReadAsStreamAsync())
                    await using (var fileStream = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                    {
                        byte[] buffer = new byte[65536];
                        int bytesRead;
                        int lastReportedPercent = -1;

                        while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead);
                            downloadedBytes += bytesRead;

                            if (totalBytes > 0)
                            {
                                int percent = (int)((downloadedBytes * 100) / totalBytes);
                                if (percent != lastReportedPercent)
                                {
                                    lastReportedPercent = percent;
                                    double currentMb = downloadedBytes / (1024.0 * 1024.0);
                                    double totalMb = totalBytes / (1024.0 * 1024.0);
                                    onProgress?.Invoke(percent, currentMb, totalMb);
                                }
                            }
                        }
                    }
                }

                var fi = new FileInfo(tempExe);
                if (fi.Length < 10_000_000)
                {
                    try { File.Delete(tempExe); } catch { }
                    return (false, $"Скачанный файл слишком мал ({fi.Length / 1024} КБ), возможно соединение оборвалось.");
                }

                using (var fs = File.OpenRead(tempExe))
                {
                    byte[] header = new byte[2];
                    int read = fs.Read(header, 0, 2);
                    if (read < 2 || header[0] != 0x4D || header[1] != 0x5A) // 'M', 'Z'
                    {
                        try { File.Delete(tempExe); } catch { }
                        return (false, "Скачанный файл повреждён или не является исполняемым файлом Windows (.exe).");
                    }
                }

                if (File.Exists(newExe))
                {
                    try { File.Delete(newExe); } catch { }
                }
                File.Move(tempExe, newExe);

                if (File.Exists(currentExe))
                {
                    File.Copy(currentExe, backupExe, true);
                }
                else if (File.Exists(runningExe))
                {
                    File.Copy(runningExe, backupExe, true);
                }
                File.WriteAllText(UpdateStatePath, $"{release.TagName}|{release.PublishedAt}");

                var hist = new StringBuilder();
                hist.AppendLine($"Обновлено на ПК: {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
                hist.AppendLine($"Релиз GitHub: {release.ReleaseName} ({release.TagName}) от {release.PublishedLocalFormatted}");
                if (!string.IsNullOrWhiteSpace(release.ReleaseBody))
                    hist.AppendLine($"Описание:\n{release.ReleaseBody}");
                if (release.RecentCommits.Count > 0)
                    hist.AppendLine($"Последний коммит: [{release.RecentCommits[0].ShaShort}] {release.RecentCommits[0].Message}");
                File.WriteAllText(UpdateHistoryPath, hist.ToString(), Encoding.UTF8);
                AppInstallService.EnsureDesktopShortcut();

                int currentPid = Process.GetCurrentProcess().Id;
                string escNew = newExe.Replace("'", "''");
                string escCur = currentExe.Replace("'", "''");
                string escDir = dir.Replace("'", "''");

                string psSwapScript = $@"
$pidToWait = {currentPid}
for ($i = 0; $i -lt 40; $i++) {{
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) {{ break }}
    Start-Sleep -Milliseconds 250
}}
Start-Sleep -Milliseconds 300
$src = '{escNew}'
$dst = '{escCur}'
$dir = '{escDir}'
for ($try = 0; $try -lt 15; $try++) {{
    try {{
        if (Test-Path -LiteralPath $src) {{
            Move-Item -LiteralPath $src -Destination $dst -Force -ErrorAction Stop
            break
        }} elseif (Test-Path -LiteralPath $dst) {{
            break
        }}
    }} catch {{
        Start-Sleep -Milliseconds 400
    }}
}}
if (Test-Path -LiteralPath $dst) {{
    Start-Process -FilePath $dst -WorkingDirectory $dir
}}
";
                string encodedSwap = Convert.ToBase64String(Encoding.Unicode.GetBytes(psSwapScript));
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encodedSwap}")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                Environment.Exit(0);
                return (true, "");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }
    }
}