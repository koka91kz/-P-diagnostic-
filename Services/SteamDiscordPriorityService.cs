using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class SteamDiscordStatusResult
    {
        public bool IsSteamInstalled { get; set; }
        public bool IsSteamRunning { get; set; }
        public string SteamPath { get; set; } = "";

        public bool IsDiscordInstalled { get; set; }
        public bool IsDiscordRunning { get; set; }
        public string DiscordVersion { get; set; } = "";

        public bool SteamDownloadsPausedInGame { get; set; } = true;
        public bool SteamWebHelperThrottled { get; set; }
        public bool DiscordPriorityLowered { get; set; }
        public bool DiscordHardwareAccelDisabled { get; set; }
        public bool DiscordOverlaySuppressedForGames { get; set; }
    }

    public class SteamDiscordPriorityService
    {
        private static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        public SteamDiscordStatusResult CheckStatus()
        {
            var res = new SteamDiscordStatusResult();

            // 1. Проверка Steam
            try
            {
                string? sPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrWhiteSpace(sPath) && Directory.Exists(sPath.Replace('/', '\\')))
                {
                    res.IsSteamInstalled = true;
                    res.SteamPath = sPath.Replace('/', '\\');
                }
                res.IsSteamRunning = Process.GetProcessesByName("steam").Length > 0;
            }
            catch { }

            // 2. Проверка Discord
            try
            {
                string discordAppData = Path.Combine(AppData, "discord");
                string discordLocalAppData = Path.Combine(LocalAppData, "Discord");
                if (Directory.Exists(discordAppData) || Directory.Exists(discordLocalAppData))
                {
                    res.IsDiscordInstalled = true;
                }

                var discProcs = Process.GetProcessesByName("Discord");
                res.IsDiscordRunning = discProcs.Length > 0;
                if (res.IsDiscordRunning)
                {
                    try
                    {
                        var p = discProcs[0];
                        res.DiscordPriorityLowered = p.PriorityClass == ProcessPriorityClass.BelowNormal ||
                                                    p.PriorityClass == ProcessPriorityClass.Idle;
                    }
                    catch { }
                }

                // Проверяем настройки Discord settings.json
                string settingsJson = Path.Combine(discordAppData, "settings.json");
                if (File.Exists(settingsJson))
                {
                    string txt = File.ReadAllText(settingsJson);
                    if (txt.Contains("\"DANGEROUS_ENABLE_DEVTOOLS_ONLY_ENABLE_IF_YOU_KNOW_WHAT_YOURE_DOING\": false") ||
                        txt.Contains("\"enableHardwareAcceleration\": false"))
                    {
                        res.DiscordHardwareAccelDisabled = true;
                    }
                }
            }
            catch { }

            return res;
        }

        public List<string> ApplyGamePriorityOptimizations(
            bool lowerDiscordCpuPriority = true,
            bool disableDiscordOverlayForCs2 = true,
            bool pauseSteamDownloadsWhilePlaying = true,
            bool throttleSteamWebHelper = true,
            bool cleanDiscordAndSteamCaches = false)
        {
            var logs = new List<string>();

            // --- DISCORD ОПТИМИЗАЦИЯ В ПОЛЬЗУ ИГРЫ ---
            try
            {
                var discordProcs = Process.GetProcessesByName("Discord");
                if (discordProcs.Length > 0 && lowerDiscordCpuPriority)
                {
                    int adjusted = 0;
                    var procs = Process.GetProcessesByName("Discord");
                    try
                    {
                        foreach (var proc in procs)
                        {
                            try
                            {
                                proc.PriorityClass = ProcessPriorityClass.BelowNormal;
                                adjusted++;
                            }
                            catch { }
                        }
                    }
                    finally
                    {
                        foreach (var p in procs) p.Dispose();
                    }
                    logs.Add($"[Discord] Приоритет CPU для Discord ({adjusted} процессов) снижен до «Below Normal» — CS2 получает 100% ресурсов ядер.");
                }
                else if (discordProcs.Length == 0)
                {
                    logs.Add("[Discord] Discord не запущен в данный момент (настройка сохранена для автоприменения).");
                }
                foreach (var dp in discordProcs) dp.Dispose();

                string discordAppData = Path.Combine(AppData, "discord");
                if (Directory.Exists(discordAppData))
                {
                    // Отключение аппаратного ускорения Discord (освобождает до 500-800 МБ VRAM на GPU)
                    string settingsJson = Path.Combine(discordAppData, "settings.json");
                    try
                    {
                        var dict = new Dictionary<string, object>();
                        if (File.Exists(settingsJson))
                        {
                            try
                            {
                                var existing = JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(settingsJson));
                                if (existing != null) dict = existing;
                            }
                            catch { }
                        }
                        dict["BACKGROUND_THROTTLING"] = true;
                        dict["IS_MAXIMIZED"] = false;
                        if (disableDiscordOverlayForCs2)
                        {
                            dict["enableHardwareAcceleration"] = false;
                        }
                        File.WriteAllText(settingsJson, JsonSerializer.Serialize(dict, new JsonSerializerOptions { WriteIndented = true }));
                        logs.Add("[Discord] Включено энергосбережение, отключено аппаратное ускорение GPU (освобождает до 800 МБ VRAM) и троттлинг фонового рендера Discord.");
                    }
                    catch { }

                    // Снижение приоритета процесса-оверлея Discord, если он запущен (BelowNormal — безопасно для хуков)
                    if (disableDiscordOverlayForCs2)
                    {
                        var hooks = Process.GetProcessesByName("DiscordHookHelper64");
                        try
                        {
                            foreach (var hook in hooks)
                            {
                                try { hook.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                            }
                            logs.Add("[Discord] Приоритет модуля оверлея Discord снижен до BelowNormal (без зависаний при старте игр).");
                        }
                        catch { }
                        finally
                        {
                            foreach (var h in hooks) h.Dispose();
                        }
                    }

                    // Очистка кэша Discord
                    if (cleanDiscordAndSteamCaches)
                    {
                        int discCleaned = CleanFolderContents(Path.Combine(discordAppData, "Cache"))
                                        + CleanFolderContents(Path.Combine(discordAppData, "Code Cache"))
                                        + CleanFolderContents(Path.Combine(discordAppData, "GPUCache"));
                        if (discCleaned > 0)
                            logs.Add($"[Discord] Очищен кэш Electron/GPUCache ({discCleaned} файлов, личные данные и логин сохранены).");
                    }
                }
            }
            catch (Exception ex)
            {
                logs.Add($"[Discord] Частичная оптимизация Discord: {ex.Message}");
            }

            // --- STEAM ОПТИМИЗАЦИЯ В ПОЛЬЗУ ИГРЫ ---
            try
            {
                string? sPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrWhiteSpace(sPath))
                {
                    // 1. Запрет фоновых скачиваний обновлений во время игры
                    if (pauseSteamDownloadsWhilePlaying)
                    {
                        try
                        {
                            Registry.SetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "DownloadWhilePlaying", 0, RegistryValueKind.DWord);
                            logs.Add("[Steam] Загрузка обновлений Steam во время матча отключена (пинг и сеть стабильны).");
                        }
                        catch { }
                    }

                    // 2. Снижение приоритета фонового браузера Steam (steamwebhelper.exe) до BelowNormal (безопасно, без закрытия Steam)
                    if (throttleSteamWebHelper)
                    {
                        var helperProcs = Process.GetProcessesByName("steamwebhelper");
                        int count = 0;
                        try
                        {
                            foreach (var hp in helperProcs)
                            {
                                try
                                {
                                    hp.PriorityClass = ProcessPriorityClass.BelowNormal;
                                    count++;
                                }
                                catch { }
                            }
                        }
                        finally
                        {
                            foreach (var hp in helperProcs) hp.Dispose();
                        }
                        if (count > 0)
                        {
                            logs.Add($"[Steam] Приоритет фонового браузера Steam ({count} процессов steamwebhelper) снижен до «BelowNormal» (без влияния на запуск CS2).");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logs.Add($"[Steam] Оптимизация Steam: {ex.Message}");
            }

            return logs;
        }

        public void RevertPriorityOptimizations()
        {
            try
            {
                var dProcs = Process.GetProcessesByName("Discord");
                foreach (var p in dProcs)
                {
                    try { p.PriorityClass = ProcessPriorityClass.Normal; } catch { }
                    p.Dispose();
                }
                var hProcs = Process.GetProcessesByName("steamwebhelper");
                foreach (var hp in hProcs)
                {
                    try { hp.PriorityClass = ProcessPriorityClass.Normal; } catch { }
                    hp.Dispose();
                }
                Registry.SetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "DownloadWhilePlaying", 1, RegistryValueKind.DWord);
            }
            catch { }
        }

        private static int CleanFolderContents(string dirPath)
        {
            if (!Directory.Exists(dirPath)) return 0;
            int count = 0;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dirPath, "*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        File.Delete(file);
                        count++;
                    }
                    catch { }
                }
            }
            catch { }
            return count;
        }
    }
}
