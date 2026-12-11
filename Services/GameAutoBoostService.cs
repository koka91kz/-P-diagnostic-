using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace CS2CompReady.Services
{
    public sealed class AutoBoostConfig
    {
        public bool AutoBoostOnGameLaunch { get; set; }
    }

    public sealed class GameAutoBoostService : IDisposable
    {
        private readonly string _configPath = AppInstallService.GetAppDataPath("autoboost_config.json");
        private readonly SystemOptimizationService _opt = new();
        private Timer? _pollTimer;
        private int _isChecking;
        private bool _boostActiveForGame;
        private string? _savedOriginalSchemeGuid;
        private string _activeGameName = "";

        public bool IsEnabled { get; private set; }
        public bool IsCurrentlyBoosted => _boostActiveForGame;
        public string ActiveGameName => _activeGameName;

        public event Action<string>? StatusLog;
        public event Action? StateChanged;

        public GameAutoBoostService()
        {
            LoadConfig();
        }

        public void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var cfg = JsonSerializer.Deserialize<AutoBoostConfig>(File.ReadAllText(_configPath));
                    if (cfg != null) IsEnabled = cfg.AutoBoostOnGameLaunch;
                }
            }
            catch { }
        }

        public void SetEnabled(bool enabled)
        {
            IsEnabled = enabled;
            try
            {
                AppInstallService.EnsureDirectories();
                File.WriteAllText(
                    _configPath,
                    JsonSerializer.Serialize(new AutoBoostConfig { AutoBoostOnGameLaunch = enabled }, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }

            if (enabled)
            {
                StartMonitoring();
                StatusLog?.Invoke("[Авто-буст] Мониторинг запуска cs2.exe и игр включён (проверка каждые 3 сек, ~0% CPU).");
            }
            else
            {
                StopMonitoring(restoreIfActive: true);
                StatusLog?.Invoke("[Авто-буст] Автоматический буст при запуске игр выключен.");
            }
            StateChanged?.Invoke();
        }

        public void StartMonitoring()
        {
            if (_pollTimer != null) return;
            _pollTimer = new Timer(_ => CheckProcessesTick(), null, 800, 3000);
        }

        public void StopMonitoring(bool restoreIfActive = true)
        {
            try { _pollTimer?.Dispose(); } catch { }
            _pollTimer = null;

            if (restoreIfActive && _boostActiveForGame)
            {
                RestoreNormalPowerScheme();
            }
        }

        private void CheckProcessesTick()
        {
            if (!IsEnabled) return;
            if (Interlocked.Exchange(ref _isChecking, 1) == 1) return;

            try
            {
                var watched = new List<string> { "cs2" };
                try
                {
                    foreach (var g in new BustGameService().DiscoverAllGames())
                    {
                        if (!string.IsNullOrWhiteSpace(g.ExePath))
                        {
                            string pn = Path.GetFileNameWithoutExtension(g.ExePath);
                            if (!string.IsNullOrWhiteSpace(pn) && !watched.Contains(pn, StringComparer.OrdinalIgnoreCase))
                                watched.Add(pn);
                        }
                    }
                }
                catch { }

                Process? foundProc = null;
                string foundName = "";
                foreach (var name in watched)
                {
                    var list = Process.GetProcessesByName(name);
                    if (list.Length > 0)
                    {
                        foundProc = list[0];
                        foundName = name + ".exe";
                        for (int i = 1; i < list.Length; i++) list[i].Dispose();
                        break;
                    }
                }

                if (foundProc != null)
                {
                    try
                    {
                        if (!_boostActiveForGame)
                        {
                            _savedOriginalSchemeGuid = CaptureCurrentPowerSchemeGuid();
                            _opt.ApplyPowerPlanAndUnparkCores();
                            _opt.CleanMemoryStandbyList(Array.Empty<string>());
                            _boostActiveForGame = true;
                            _activeGameName = foundName;

                            try { foundProc.PriorityClass = ProcessPriorityClass.High; } catch { }
                            StatusLog?.Invoke($"[Авто-буст] Обнаружен запуск {foundName}: включена «Максимальная производительность» + очищен кэш ОЗУ.");
                            StateChanged?.Invoke();
                        }
                    }
                    finally
                    {
                        foundProc.Dispose();
                    }
                }
                else if (_boostActiveForGame)
                {
                    RestoreNormalPowerScheme();
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _isChecking, 0);
            }
        }

        private void RestoreNormalPowerScheme()
        {
            string closedGame = _activeGameName;
            _boostActiveForGame = false;
            _activeGameName = "";

            string targetGuid = !string.IsNullOrWhiteSpace(_savedOriginalSchemeGuid) && Guid.TryParse(_savedOriginalSchemeGuid, out _)
                ? _savedOriginalSchemeGuid!
                : "381b4222-f694-41f0-9685-ff5bb260df2e"; // Balanced

            try
            {
                using var p = Process.Start(new ProcessStartInfo("powercfg.exe", $"-setactive {targetGuid}")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                p?.WaitForExit(2000);
            }
            catch { }

            StatusLog?.Invoke($"[Авто-буст] Игра {closedGame} закрыта — возвращён исходный режим электропитания.");
            StateChanged?.Invoke();
        }

        private static string? CaptureCurrentPowerSchemeGuid()
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("powercfg.exe", "/getactivescheme")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                string outTxt = p?.StandardOutput.ReadToEnd() ?? "";
                p?.WaitForExit(1500);
                foreach (var token in outTxt.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (Guid.TryParse(token, out _)) return token;
                }
            }
            catch { }
            return null;
        }

        public void Dispose()
        {
            StopMonitoring(restoreIfActive: false);
        }
    }
}
