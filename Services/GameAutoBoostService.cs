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
        public bool AntiLagGuardEnabled { get; set; } = true;
    }

    public sealed class GameAutoBoostService : IDisposable
    {
        private readonly string _configPath = AppInstallService.GetAppDataPath("autoboost_config.json");
        private readonly SystemOptimizationService _opt = new();
        private Timer? _pollTimer;
        private int _isChecking;
        private bool _boostActiveForGame;
        private bool _antiLagPausedUpdates;
        private List<string> _pausedServices = new();
        private string? _savedOriginalSchemeGuid;
        private string _activeGameName = "";
        private bool _isLaptopDevice;
        private List<string> _cachedWatchedProcesses = new() { "cs2" };
        private DateTime _lastGameListRefreshUtc = DateTime.MinValue;

        public bool IsEnabled { get; private set; }
        public bool AntiLagGuardEnabled { get; private set; } = true;
        public bool IsCurrentlyBoosted => _boostActiveForGame;
        public bool IsAntiLagGuardActive => _antiLagPausedUpdates;
        public string ActiveGameName => _activeGameName;

        public event Action<string>? StatusLog;
        public event Action? StateChanged;

        public GameAutoBoostService()
        {
            LoadConfig();
            try
            {
                var (_, isLaptop) = HardwareDiagnosticService.DetectChassisMode();
                _isLaptopDevice = isLaptop;
            }
            catch { }
        }

        public void SetDeviceIsLaptop(bool isLaptop)
        {
            _isLaptopDevice = isLaptop;
        }

        public void RefreshWatchedProcessesCache()
        {
            try
            {
                var list = new List<string> { "cs2" };
                foreach (var g in new BustGameService().DiscoverAllGames())
                {
                    if (!string.IsNullOrWhiteSpace(g.ExePath))
                    {
                        string pn = Path.GetFileNameWithoutExtension(g.ExePath);
                        if (!string.IsNullOrWhiteSpace(pn) && !list.Contains(pn, StringComparer.OrdinalIgnoreCase))
                            list.Add(pn);
                    }
                }
                _cachedWatchedProcesses = list;
                _lastGameListRefreshUtc = DateTime.UtcNow;
            }
            catch { }
        }

        public void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var cfg = JsonSerializer.Deserialize<AutoBoostConfig>(File.ReadAllText(_configPath));
                    if (cfg != null)
                    {
                        IsEnabled = cfg.AutoBoostOnGameLaunch;
                        AntiLagGuardEnabled = cfg.AntiLagGuardEnabled;
                    }
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                AppInstallService.EnsureDirectories();
                File.WriteAllText(
                    _configPath,
                    JsonSerializer.Serialize(new AutoBoostConfig
                    {
                        AutoBoostOnGameLaunch = IsEnabled,
                        AntiLagGuardEnabled = AntiLagGuardEnabled
                    }, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        public void SetEnabled(bool enabled)
        {
            IsEnabled = enabled;
            SaveConfig();

            if (enabled || AntiLagGuardEnabled)
            {
                if (enabled)
                {
                    StartMonitoring();
                    StatusLog?.Invoke("[Авто-буст] Лёгкий мониторинг запуска cs2.exe и игр включён (~0% нагрузки CPU/диска).");
                }
                else
                {
                    if (_boostActiveForGame) RestoreAfterGameExit();
                    if (!AntiLagGuardEnabled) StopMonitoring(restoreIfActive: true);
                    StatusLog?.Invoke("[Авто-буст] Автоматический буст питания при запуске игр выключен.");
                }
            }
            else
            {
                StopMonitoring(restoreIfActive: true);
                StatusLog?.Invoke("[Авто-буст] Автоматический буст и Anti-Lag Guard выключены.");
            }
            StateChanged?.Invoke();
        }

        public void SetAntiLagGuardEnabled(bool enabled)
        {
            AntiLagGuardEnabled = enabled;
            SaveConfig();

            if (enabled)
            {
                StartMonitoring();
                StatusLog?.Invoke("[Anti-Lag Guard] Защита от обновлений Windows (wuauserv + BITS) во время матча ВКЛЮЧЕНА.");
            }
            else
            {
                if (_antiLagPausedUpdates)
                {
                    ResumeWindowsUpdates();
                }
                if (!IsEnabled)
                {
                    StopMonitoring(restoreIfActive: true);
                }
                StatusLog?.Invoke("[Anti-Lag Guard] Блокировка обновлений во время матча выключена.");
            }
            StateChanged?.Invoke();
        }

        public void StartMonitoring()
        {
            if (_pollTimer != null) return;
            RefreshWatchedProcessesCache();
            _pollTimer = new Timer(_ => CheckProcessesTick(), null, 1000, 3000);
        }

        public void StopMonitoring(bool restoreIfActive = true)
        {
            try { _pollTimer?.Dispose(); } catch { }
            _pollTimer = null;

            if (restoreIfActive)
            {
                if (_boostActiveForGame) RestoreAfterGameExit();
                if (_antiLagPausedUpdates) ResumeWindowsUpdates();
            }
        }

        public void RestoreAllOnAppExit()
        {
            StopMonitoring(restoreIfActive: true);
        }

        private void CheckProcessesTick()
        {
            if (!IsEnabled && !AntiLagGuardEnabled) return;
            if (Interlocked.Exchange(ref _isChecking, 1) == 1) return;

            try
            {
                // Обновляем список игр не чаще 1 раза в 5 минут и только когда игра НЕ запущена,
                // чтобы не нагружать диск и реестр во время старта или матча CS2!
                if (!_boostActiveForGame && (DateTime.UtcNow - _lastGameListRefreshUtc).TotalMinutes >= 5)
                {
                    RefreshWatchedProcessesCache();
                }

                var watched = _cachedWatchedProcesses;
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
                        if (IsEnabled && !_boostActiveForGame)
                        {
                            _savedOriginalSchemeGuid = CaptureCurrentPowerSchemeGuid();
                            bool cap99 = false;
                            if (_isLaptopDevice)
                            {
                                double? temp = HardwareDiagnosticService.ReadCpuTempQuick();
                                if (temp.HasValue && temp.Value >= 90.0)
                                {
                                    cap99 = true;
                                    StatusLog?.Invoke($"[Тепловой контроль] Ноутбук: температура CPU {temp.Value:F0}°C >= 90°C -> включено ограничение 99% PROCTHROTTLEMAX.");
                                }
                            }
                            _opt.ApplyPowerPlanAndUnparkCores(_isLaptopDevice, cap99);
                            _boostActiveForGame = true;
                            _activeGameName = foundName;

                            // Не трогаем Standby List и не меняем PriorityClass у cs2.exe во время холодного старта,
                            // чтобы не вызывать page-fault просадку и не конфликтовать с VAC / Source 2.
                            if (!foundName.Equals("cs2.exe", StringComparison.OrdinalIgnoreCase))
                            {
                                try { foundProc.PriorityClass = ProcessPriorityClass.High; } catch { }
                            }
                            StatusLog?.Invoke($"[Авто-буст] Обнаружен запуск {foundName}: включён игровой режим питания ({(_isLaptopDevice ? "Ноутбук" : "ПК")}) без вмешательства в кэш и потоки запуска.");
                            StateChanged?.Invoke();
                        }

                        if (AntiLagGuardEnabled && !_antiLagPausedUpdates)
                        {
                            _activeGameName = string.IsNullOrWhiteSpace(_activeGameName) ? foundName : _activeGameName;
                            PauseWindowsUpdates(foundName);
                        }
                    }
                    finally
                    {
                        foundProc.Dispose();
                    }
                }
                else
                {
                    if (_boostActiveForGame)
                    {
                        RestoreAfterGameExit();
                    }
                    if (_antiLagPausedUpdates)
                    {
                        ResumeWindowsUpdates();
                    }
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _isChecking, 0);
            }
        }

        private void PauseWindowsUpdates(string gameName)
        {
            var stopped = _opt.PauseWindowsUpdateServices();
            _pausedServices = stopped;
            _antiLagPausedUpdates = true;
            if (stopped.Count > 0)
                StatusLog?.Invoke($"[Anti-Lag Guard] {gameName} запущен — службы обновлений Windows ({string.Join(", ", stopped)}) поставлены на паузу на время матча.");
            else
                StatusLog?.Invoke($"[Anti-Lag Guard] {gameName} запущен — службы Windows Update уже неактивны (сеть свободна).");
            StateChanged?.Invoke();
        }

        private void ResumeWindowsUpdates()
        {
            var toResume = _pausedServices.Count > 0
                ? _pausedServices.ToArray()
                : new[] { "wuauserv", "BITS" };
            _opt.ResumeWindowsUpdateServices(toResume);
            _pausedServices.Clear();
            _antiLagPausedUpdates = false;
            StatusLog?.Invoke("[Anti-Lag Guard] Игра закрыта — службы Windows Update (wuauserv / BITS) запущены обратно.");
            StateChanged?.Invoke();
        }

        private void RestoreAfterGameExit()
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
            StopMonitoring(restoreIfActive: true);
        }
    }
}
