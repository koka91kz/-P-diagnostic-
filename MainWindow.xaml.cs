using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CS2CompReady.Services;
using CS2CompReady.Windows;

namespace CS2CompReady
{
    public partial class MainWindow : Window
    {
        private readonly HardwareDiagnosticService _diagService = new();
        private readonly NetworkJitterService _jitterService = new();
        private readonly DriverUpdateService _driverService = new();
        private readonly SystemOptimizationService _optService = new();
        private readonly BackupService _backupService = new();
        private readonly AiAnalysisService _aiService = new();
        private readonly SafeCommandService _cmdService = new();
        private readonly SelfUpdateService _updateService = new();
        private readonly Cs2ConfigService _cs2ConfigService = new();
        private readonly GameAutoBoostService _autoBoostService = new();

        private HardwareSpecsResult? _lastSpecs;
        private NetworkJitterResult? _beforeNetwork;
        private NetworkJitterResult? _lastNetwork;
        private ReleaseCheckResult? _latestReleaseCache;

        private List<DetectedDeviceInfo> _lastDevices = new();
        private List<string> _pendingWhqlNames = new();
        private bool _isUpdatingWhql;
        private bool _isDriversDrawerOpen;
        private bool _showOnlyAttentionInDrawer;
        private bool _isScanningDevices = true;
        private bool _isSyncingUi;
        private int _activeSection; // 0 = Hub 2x2, 1 = Games, 2 = CS2/FACEIT, 3 = Network, 4 = PC

        public MainWindow()
        {
            InitializeComponent();
            try
            {
                Icon = System.Windows.Media.Imaging.BitmapFrame.Create(
                    new Uri("pack://application:,,,/Assets/app_icon.ico", UriKind.Absolute));
            }
            catch { }

            _autoBoostService.StatusLog += msg => Dispatcher.Invoke(() => AppendLog(msg));
            _autoBoostService.StateChanged += () => Dispatcher.Invoke(RefreshGamesHubSummary);

            StateChanged += MainWindow_StateChanged;
            Loaded += MainWindow_Loaded;
            Closed += (_, _) => _autoBoostService.Dispose();
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            TxtQuickCommand.Text = "отключи gamedvr";
            TxtHeaderSubtitle.Text = $"{AppInstallService.InstallDir} • Safe-by-Design • Права Администратора";

            _isSyncingUi = true;
            ChkAutoBoostWatcher.IsChecked = _autoBoostService.IsEnabled;
            _isSyncingUi = false;
            if (_autoBoostService.IsEnabled)
            {
                _autoBoostService.StartMonitoring();
            }

            await RunInitialDiagnosticsAsync();
        }

        private async Task RunInitialDiagnosticsAsync()
        {
            _isScanningDevices = true;
            UpdateToggleDriversButtonLabel();
            AppendLog($"[Install] Папка программы: {AppInstallService.InstallDir} (бэкапы и файлы: {AppInstallService.BackupsDir})");
            AppendLog("[Diag] Сканирование железа, WMI/BIOS, FACEIT (Secure Boot / TPM 2.0), ОЗУ и температур...");

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            LoadCs2EditorDefaults();

            var savedProfile = _optService.LoadSavedPcProfile();
            if (savedProfile != null)
            {
                AppendLog($"[Profile] Загружен профиль ПК от {savedProfile.SavedAtLocal} (индекс: {savedProfile.ReadinessScore}%).");
            }

            await RunNetworkTestAsync(saveAsBeforeIfNull: true);
            UpdateReadinessDisplay();

            _lastDevices = await _driverService.ScanAllDevicesAsync();
            int issueDevices = _lastDevices.Count(d => d.NeedsAttention);

            var driverState = await _driverService.CheckDriversAsync();
            _isScanningDevices = false;
            _pendingWhqlNames = driverState.HasUpdates ? driverState.DeviceNames.ToList() : new List<string>();
            if (driverState.HasUpdates)
            {
                int updCount = driverState.Updates != null ? (int)driverState.Updates.Count : driverState.DeviceNames.Count;
                TxtDriverIcon.Text = "▲";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("WarningAmber");
                TxtDriverSummary.Text = $"Устройств: {_lastDevices.Count} | Доступно {updCount} WHQL обновлений: {string.Join(", ", driverState.DeviceNames)}";
                BtnUpdateDrivers.Visibility = Visibility.Visible;
                BtnUpdateDrivers.Content = $"⬇ Установить WHQL ({updCount})";
            }
            else if (issueDevices > 0)
            {
                TxtDriverIcon.Text = "!";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("DangerRed");
                TxtDriverSummary.Text = $"Устройств: {_lastDevices.Count} · {issueDevices} без/со старым драйвером";
            }
            else
            {
                TxtDriverIcon.Text = "✓";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                TxtDriverSummary.Text = $"Устройств: {_lastDevices.Count} · GPU {_lastSpecs.GpuDriverVersion} · WHQL актуален";
            }

            UpdateToggleDriversButtonLabel();
            if (_isDriversDrawerOpen) RenderDriversDrawer();

            _ = Task.Run(() =>
            {
                var libs = Cs2ConfigService.GetAllSteamLibraryPaths();
                var discovered = new BustGameService().DiscoverAllGames();
                return (Libs: libs, Games: discovered);
            }).ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion)
                {
                    var libs = t.Result.Libs;
                    var games = t.Result.Games;
                    Dispatcher.Invoke(() =>
                    {
                        if (games.Count > 0)
                        {
                            BtnBustGame.Content = $"🚀 BUSTGAME: Игры ({games.Count})";
                            var fpsEstimates = games.Take(4).Select(g =>
                            {
                                var est = GameFpsEstimatorService.EstimateGameFps(g, _lastSpecs);
                                return $"{g.IconEmoji} {g.Name}: ~{est.BoostedAverageFps} FPS (+{est.GainPercent}%)";
                            }).ToList();

                            TxtGamesFpsList.Text = string.Join("   •   ", fpsEstimates);
                            if (games.Count > 4) TxtGamesFpsList.Text += $"   (всего {games.Count} игр)";
                            TxtGamesHardwareNote.Text = $"Прогноз для: {_lastSpecs?.Cpu ?? "CPU"} | {_lastSpecs?.Gpu ?? "GPU"} | {_lastSpecs?.RamTotalGb ?? 16} GB ({_lastSpecs?.RamChannelMode})";
                            TxtCard1Meta.Text = $"Найдено игр: {games.Count} · Авто-буст: {(_autoBoostService.IsEnabled ? "Вкл ✓" : "Выкл")}";
                        }
                        else
                        {
                            TxtGamesFpsList.Text = "Игры не найдены автоматически. Нажмите «🚀 BUSTGAME: Все игры и .exe», чтобы добавить игру.";
                            TxtCard1Meta.Text = $"Авто-буст: {(_autoBoostService.IsEnabled ? "Вкл ✓" : "Выкл")} · GameDVR: {(_lastSpecs?.GameDvrEnabled == true ? "Вкл" : "Выкл")}";
                        }

                        if (libs.Count > 0)
                        {
                            AppendLog($"[Steam] Обнаружены папки Steam: {string.Join(" | ", libs)}");
                        }
                    });
                }
            });

            _ = PrefetchLatestReleaseInfoAsync();
        }

        // =========================================================================
        // НАВИГАЦИЯ ПО 4 КАРТОЧКАМ (СЕТКА 2x2 <-> РАБОЧАЯ ПАНЕЛЬ)
        // =========================================================================
        private void SwitchSection(int section)
        {
            _activeSection = section;
            ViewHub2x2.Visibility = section == 0 ? Visibility.Visible : Visibility.Collapsed;
            SectionNavBar.Visibility = section == 0 ? Visibility.Collapsed : Visibility.Visible;

            PanelAllGames.Visibility = section == 1 ? Visibility.Visible : Visibility.Collapsed;
            PanelCs2Faceit.Visibility = section == 2 ? Visibility.Visible : Visibility.Collapsed;
            PanelNetworkPing.Visibility = section == 3 ? Visibility.Visible : Visibility.Collapsed;
            PanelPcOptimize.Visibility = section == 4 ? Visibility.Visible : Visibility.Collapsed;

            UpdateSectionTabHighlight(NavTabGames, section == 1, Color.FromRgb(0xF5, 0x9E, 0x0B));
            UpdateSectionTabHighlight(NavTabCs2, section == 2, Color.FromRgb(0x10, 0xB9, 0x81));
            UpdateSectionTabHighlight(NavTabNet, section == 3, Color.FromRgb(0x38, 0xBD, 0xF8));
            UpdateSectionTabHighlight(NavTabPc, section == 4, Color.FromRgb(0xA7, 0x8B, 0xFA));
        }

        private static void UpdateSectionTabHighlight(Button btn, bool active, Color accent)
        {
            btn.Background = new SolidColorBrush(active ? Color.FromRgb(0x1E, 0x26, 0x38) : Color.FromRgb(0x16, 0x1B, 0x26));
            btn.Foreground = new SolidColorBrush(active ? accent : Color.FromRgb(0x94, 0xA3, 0xB8));
            btn.BorderBrush = new SolidColorBrush(active ? accent : Colors.Transparent);
            btn.BorderThickness = new Thickness(active ? 1 : 0);
        }

        private void BtnBackToGrid_Click(object sender, RoutedEventArgs e) => SwitchSection(0);
        private void NavTabGames_Click(object sender, RoutedEventArgs e) => SwitchSection(1);
        private void NavTabCs2_Click(object sender, RoutedEventArgs e) => SwitchSection(2);
        private void NavTabNet_Click(object sender, RoutedEventArgs e) => SwitchSection(3);
        private void NavTabPc_Click(object sender, RoutedEventArgs e) => SwitchSection(4);
        private void BtnOpenPcPanelDirect_Click(object sender, RoutedEventArgs e) => SwitchSection(4);

        // =========================================================================
        // РАЗДЕЛ 1: БУСТ ВСЕХ ИГР
        // =========================================================================
        private void ChkAutoBoostWatcher_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enabled = ChkAutoBoostWatcher.IsChecked == true;
            _autoBoostService.SetEnabled(enabled);
            RefreshGamesHubSummary();
        }

        private async void ChkLaptopThermal_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enable99 = ChkLaptopThermal.IsChecked == true;
            ChkLaptopThermal.IsEnabled = false;
            await Task.Run(() => _optService.SetLaptopThermalProtection(enable99));
            AppendLog(enable99
                ? "[Охлаждение] Включена защита ноутбука от перегрева (PROCTHROTTLEMAX = 99%)."
                : "[Охлаждение] Лимит CPU возвращён на 100% (Turbo Boost открыт).");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            ChkLaptopThermal.IsEnabled = true;
        }

        private async void ChkDisableGameDvr_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool disableDvr = ChkDisableGameDvr.IsChecked == true;
            ChkDisableGameDvr.IsEnabled = false;
            await Task.Run(() => _optService.SetGameDvrEnabled(!disableDvr));
            AppendLog(disableDvr
                ? "[GameDVR] GameDVR и Xbox Game Bar отключены (GameDVR_Enabled = 0)."
                : "[GameDVR] GameDVR и Xbox Game Bar включены обратно.");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();
            ChkDisableGameDvr.IsEnabled = true;
        }

        private async void BtnApplySteamDiscordPriority_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[Priority] Перевод фоновых процессов Steam/Discord в низкий приоритет для максимума ресурсов играм...");
            var res = await Task.Run(() => new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false));
            foreach (var l in res.AppliedActions) AppendLog($"  ✓ {l}");
            MessageBox.Show(
                "Приоритет игр над Steam и Discord настроен!\n\n• " + string.Join("\n• ", res.AppliedActions),
                "Приоритет над Steam и Discord",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void RefreshGamesHubSummary()
        {
            bool auto = _autoBoostService.IsEnabled;
            bool thermal99 = _lastSpecs != null && _lastSpecs.ProcessorMaxThrottlePercent <= 99;
            bool dvrOff = _lastSpecs == null || !_lastSpecs.GameDvrEnabled;
            TxtCard1Meta.Text = $"Авто-буст: {(auto ? (_autoBoostService.IsCurrentlyBoosted ? $"АКТИВЕН ({_autoBoostService.ActiveGameName})" : "Вкл ✓") : "Выкл")} · Лимит 99%: {(thermal99 ? "Вкл ✓" : "Выкл")} · GameDVR: {(dvrOff ? "Выкл ✓" : "Вкл")}";
        }

        // =========================================================================
        // РАЗДЕЛ 2: БУСТ CS2 И FACEIT
        // =========================================================================
        private void LoadCs2EditorDefaults()
        {
            string? detected = _cs2ConfigService.DetectCs2CfgDirectory();
            TxtCs2CfgFolderPath.Text = detected ?? @"C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive\game\csgo\cfg";

            string defaultPreset = _lastSpecs?.NetworkType == "Wi-Fi" ? "wifi_buffer" : "faceit_lan";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset(defaultPreset, _lastSpecs, _lastNetwork);
            UpdateSteamLaunchPreview();
        }

        private void BtnPresetMaxFps_Click(object sender, RoutedEventArgs e)
        {
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset("max_fps", _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран пресет «Макс. FPS».");
        }

        private void BtnPresetFaceitLan_Click(object sender, RoutedEventArgs e)
        {
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset("faceit_lan", _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран пресет «FACEIT / LAN».");
        }

        private void BtnPresetWifiBuffer_Click(object sender, RoutedEventArgs e)
        {
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset("wifi_buffer", _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран пресет «Wi-Fi с буфером тиков».");
        }

        private void BtnSaveAutoexecDirect_Click(object sender, RoutedEventArgs e)
        {
            string targetDir = TxtCs2CfgFolderPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                MessageBox.Show("Укажите путь к папке game\\csgo\\cfg\\ игры CS2.", "CS2 Config", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string savedPath = _cs2ConfigService.SaveAutoexecWithBackup(targetDir, TxtAutoexecEditor.Text);
                AppendLog($"[autoexec.cfg] Файл сохранён (с резервной копией в Backups): {savedPath}");
                MessageBox.Show($"Конфиг autoexec.cfg успешно сохранён:\n{savedPath}\n\nПредыдущая копия (если была) сохранена в {AppInstallService.BackupsDir}.",
                    "autoexec.cfg сохранён", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось сохранить autoexec.cfg:\n{ex.Message}", "Ошибка сохранения", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SteamLaunchCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateSteamLaunchPreview();
        }

        private void UpdateSteamLaunchPreview()
        {
            var parts = new List<string>();
            if (ChkLaunchHigh?.IsChecked == true) parts.Add("-high");
            if (ChkLaunchThreads?.IsChecked == true)
            {
                int cores = _lastSpecs != null && _lastSpecs.CpuCores > 0 ? _lastSpecs.CpuCores : 4;
                parts.Add($"-threads {Math.Clamp(cores + 1, 3, 17)}");
            }
            if (ChkLaunchNojoy?.IsChecked == true) parts.Add("-nojoy");
            if (ChkLaunchConsole?.IsChecked == true) parts.Add("-console");
            if (ChkLaunchExecAutoexec?.IsChecked == true) parts.Add("+exec autoexec.cfg");
            if (TxtSteamLaunchPreview != null) TxtSteamLaunchPreview.Text = string.Join(" ", parts);
        }

        private void BtnCopySteamLaunch_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(TxtSteamLaunchPreview.Text);
                AppendLog($"[Steam] Скопированы параметры запуска: {TxtSteamLaunchPreview.Text}");
            }
            catch { }
        }

        private void BtnApplySteamLaunch_Click(object sender, RoutedEventArgs e)
        {
            string opts = TxtSteamLaunchPreview.Text.Trim();
            var (updated, logs) = new AdaptiveProfileService().ApplyCs2LaunchOptionsToSteam(opts);
            foreach (var l in logs) AppendLog(l);
            try { Clipboard.SetText(opts); } catch { }
            MessageBox.Show(
                updated > 0
                    ? $"Параметры запуска записаны в Steam ({opts}) с бэкапом localconfig.vdf.\nПерезапустите Steam, если он сейчас открыт."
                    : $"Параметры скопированы в буфер обмена ({opts}). Вставьте их в Steam -> Свойства CS2 -> Параметры запуска.",
                "Параметры запуска Steam",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async void BtnBoostCs2Direct_Click(object sender, RoutedEventArgs e)
        {
            BtnBoostCs2Direct.IsEnabled = false;
            BtnBoostCs2Direct.Content = "⏳ Привязка GPU и FSO для cs2.exe...";
            var (gpuOk, fsoOk, logs) = await Task.Run(() => _optService.BoostCs2ExeDirect());
            foreach (var l in logs) AppendLog(l);

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            BtnBoostCs2Direct.IsEnabled = true;
            BtnBoostCs2Direct.Content = gpuOk && fsoOk ? "✓ CS2 забустен (GPU + FSO Off)" : "🚀 Забустить CS2";

            MessageBox.Show(string.Join("\n", logs), "Буст cs2.exe", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // =========================================================================
        // РАЗДЕЛ 3: БУСТ СЕТИ И ПИНГА
        // =========================================================================
        private async void BtnMeasureBefore_Click(object sender, RoutedEventArgs e)
        {
            await RunNetworkTestAsync(saveAsBeforeIfNull: true, forceOverwriteBefore: true);
        }

        private async void BtnRetestNetwork_Click(object sender, RoutedEventArgs e)
        {
            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
        }

        private async Task RunNetworkTestAsync(bool saveAsBeforeIfNull, bool forceOverwriteBefore = false)
        {
            BtnRetestNetwork.IsEnabled = false;
            BtnMeasureBefore.IsEnabled = false;
            PrgNetworkTest.IsIndeterminate = true;
            AppendLog("[Network] Замер пинга и джиттера до серверов CS2 (15 ICMP-зондов)...");

            var result = await _jitterService.Run15ProbeJitterTestAsync();
            _lastNetwork = result;
            if (forceOverwriteBefore || (_beforeNetwork == null && saveAsBeforeIfNull))
            {
                _beforeNetwork = result;
                TxtNetBeforePing.Text = result.SuccessfulProbes > 0 ? $"{result.AvgPing:F1} ms" : "Ошибка";
                TxtNetBeforeJitter.Text = result.SuccessfulProbes > 0 ? $"±{result.Jitter:F2} ms" : "--";
                TxtNetBeforeLoss.Text = $"{result.PacketLossPercent:F1}%";
            }

            PrgNetworkTest.IsIndeterminate = false;
            PrgNetworkTest.Value = 100;

            if (result.SuccessfulProbes == 0)
            {
                TxtAvgPing.Text = "Ошибка";
                TxtJitter.Text = "--";
                TxtPacketLoss.Text = "100%";
                TxtNetworkVerdict.Text = "ICMP заблокирован брандмауэром или отсутствует интернет.";
                TxtCard3Meta.Text = "Сеть: нет ICMP-ответа";
            }
            else
            {
                TxtAvgPing.Text = $"{result.AvgPing:F1} ms";
                TxtJitter.Text = $"±{result.Jitter:F2} ms";
                TxtPacketLoss.Text = $"{result.PacketLossPercent:F1}%";
                TxtPacketLoss.Foreground = result.PacketLossPercent > 0
                    ? (SolidColorBrush)FindResource("DangerRed")
                    : (SolidColorBrush)FindResource("SuccessGreen");

                if (_beforeNetwork != null && _beforeNetwork != result)
                {
                    double pingDiff = _beforeNetwork.AvgPing - result.AvgPing;
                    double jitDiff = _beforeNetwork.Jitter - result.Jitter;
                    TxtNetDeltaVerdict.Text = $"До → После: Пинг {_beforeNetwork.AvgPing:F1} → {result.AvgPing:F1} ms ({(pingDiff >= 0 ? "-" : "+")}{Math.Abs(pingDiff):F1} ms) | Jitter ±{_beforeNetwork.Jitter:F2} → ±{result.Jitter:F2} ms ({(jitDiff >= 0 ? "-" : "+")}{Math.Abs(jitDiff):F2} ms)";
                }
                else
                {
                    TxtNetDeltaVerdict.Text = $"Зафиксирована базовая точка «ДО»: {result.AvgPing:F1} ms · Jitter ±{result.Jitter:F2} ms (примените твики и нажмите «Замер ПОСЛЕ»).";
                }

                TxtNetworkVerdict.Text = $"Узел {result.TargetHost} · {(_lastSpecs?.NetworkType ?? "LAN")} · {(_lastSpecs?.CurrentDnsPreset ?? "Авто DHCP")}";
                TxtCard3Meta.Text = $"Пинг: {result.AvgPing:F1} ms · Jitter ±{result.Jitter:F2} ms · DNS: {_lastSpecs?.CurrentDnsPreset ?? "Авто"}";
            }

            BtnRetestNetwork.IsEnabled = true;
            BtnMeasureBefore.IsEnabled = true;
        }

        private async void BtnDnsCloudflare_Click(object sender, RoutedEventArgs e) => await SwitchDnsAsync("cloudflare");
        private async void BtnDnsGoogle_Click(object sender, RoutedEventArgs e) => await SwitchDnsAsync("google");
        private async void BtnDnsAuto_Click(object sender, RoutedEventArgs e) => await SwitchDnsAsync("auto");

        private async Task SwitchDnsAsync(string preset)
        {
            BtnDnsCloudflare.IsEnabled = false;
            BtnDnsGoogle.IsEnabled = false;
            BtnDnsAuto.IsEnabled = false;

            string msg = await Task.Run(() => _optService.SetDnsPreset(preset));
            AppendLog($"[DNS] {msg}");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);

            BtnDnsCloudflare.IsEnabled = true;
            BtnDnsGoogle.IsEnabled = true;
            BtnDnsAuto.IsEnabled = true;
            MessageBox.Show(msg, "Быстрый переключатель DNS", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnApplyNetworkTweaks_Click(object sender, RoutedEventArgs e)
        {
            bool nagle = ChkNetNagle.IsChecked == true;
            bool nicPower = ChkNetNicPower.IsChecked == true;
            bool qos = ChkNetQos46.IsChecked == true;
            bool flush = ChkNetDnsFlush.IsChecked == true;
            bool winsock = ChkNetWinsock.IsChecked == true;

            BtnApplyNetworkTweaks.IsEnabled = false;
            BtnApplyNetworkTweaks.Content = "⏳ Применение сетевых твиков...";

            var logs = await Task.Run(() => _optService.ApplySelectedNetworkTweaks(nagle, nicPower, flush, winsock, qos));
            foreach (var l in logs) AppendLog(l);

            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();

            BtnApplyNetworkTweaks.IsEnabled = true;
            BtnApplyNetworkTweaks.Content = "🌐 Применить сетевые твики и замерить ПОСЛЕ";
            MessageBox.Show(
                string.Join("\n", logs) + (winsock ? "\n\nПримечание: после сброса Winsock изменения полностью вступят в силу после перезагрузки ПК." : ""),
                "Сеть оптимизирована",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // =========================================================================
        // РАЗДЕЛ 4: ПОЛНАЯ ОПТИМИЗАЦИЯ ПК, %TEMP%, МЫШЬ И ТОЧКА ВОССТАНОВЛЕНИЯ
        // =========================================================================
        private async void BtnCleanCache_Click(object sender, RoutedEventArgs e)
        {
            BtnCleanCache.IsEnabled = false;
            BtnCleanCache.Content = "⏳ Очистка...";
            AppendLog("[Cleaner] Быстрая очистка %TEMP% и C:\\Windows\\Temp...");

            var (deleted, freedMb) = await Task.Run(() => _optService.QuickCleanTempFolder());

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();

            TxtQuickCleanResult.Text = $"✓ Очищено файлов: {deleted} · Освобождено: {freedMb:F1} МБ (C: {_lastSpecs.SystemDriveFreeGb} GB свободно)";
            AppendLog($"[Cleaner] Быстрая очистка завершена: удалено {deleted} файлов, освобождено {freedMb:F1} МБ.");

            BtnCleanCache.Content = "🧹 Быстрая очистка";
            BtnCleanCache.IsEnabled = true;
        }

        private async void BtnToggleMouseAccel_Click(object sender, RoutedEventArgs e)
        {
            bool currentlyDisabled = _lastSpecs?.IsMouseAccelerationDisabled ?? false;
            bool nextDisable = !currentlyDisabled;
            await Task.Run(() => _optService.SetMouseAccelerationDisabled(nextDisable));
            AppendLog(nextDisable
                ? "[Мышь] Акселерация мыши отключена (Raw Input 1:1, MouseSpeed=0)."
                : "[Мышь] Восстановлена стандартная акселерация мыши Windows.");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
        }

        private async void BtnExecuteOptimization_Click(object sender, RoutedEventArgs e)
        {
            if (_lastSpecs == null) return;

            BtnExecuteOptimization.IsEnabled = false;
            BtnRevertSettings.IsEnabled = false;
            BtnSaveAndExit.IsEnabled = false;
            PrgFullOpt.Value = 5;
            TxtFullOptProgressLabel.Text = "5%";

            int scoreBefore = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            bool hasBasicGpu = _lastSpecs.HasBasicMicrosoftAdapter || _lastSpecs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase);

            // Шаг 1: Точка восстановления Windows + локальный бэкап
            TxtFullOptStepStatus.Text = "Шаг 1/5: Создание Точки восстановления Windows (Checkpoint-Computer) и бэкапа реестра...";
            AppendLog("[Полная оптимизация 1/5] Создание Точки восстановления Windows...");
            var rpResult = await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                return _optService.CreateWindowsRestorePoint();
            });
            AppendLog("  " + rpResult.Message);
            PrgFullOpt.Value = 25;
            TxtFullOptProgressLabel.Text = "25%";

            // Шаг 2: Питание, ядра и приоритет
            TxtFullOptStepStatus.Text = "Шаг 2/5: Схема питания «Максимальная производительность», Core Unpark и Win32PrioritySeparation...";
            AppendLog("[Полная оптимизация 2/5] Настройка схемы питания и процессора...");
            await Task.Run(() => _optService.ApplyPowerPlanAndUnparkCores());
            PrgFullOpt.Value = 45;
            TxtFullOptProgressLabel.Text = "45%";

            // Шаг 3: Сеть
            TxtFullOptStepStatus.Text = "Шаг 3/5: Отключение алгоритма Нейгла (TCPNoDelay), QoS DSCP 46 и энергосбережения NIC...";
            AppendLog("[Полная оптимизация 3/5] Применение сетевых твиков...");
            await Task.Run(() => _optService.ApplySelectedNetworkTweaks(true, true, true, false, true));
            PrgFullOpt.Value = 65;
            TxtFullOptProgressLabel.Text = "65%";

            // Шаг 4: Очистка %TEMP%, ОЗУ Standby List и приоритет Steam/Discord
            var runningApps = _optService.GetRunningHeavyUserAppsDetailed();
            var appsToClose = new List<string>();
            if (runningApps.Count > 0)
            {
                var dlg = new BackgroundAppsWindow(runningApps) { Owner = this };
                if (dlg.ShowDialog() == true) appsToClose = dlg.SelectedProcessNamesToClose;
            }
            TxtFullOptStepStatus.Text = "Шаг 4/5: Очистка %TEMP%, Standby List ОЗУ и приоритет игр над Steam/Discord...";
            AppendLog("[Полная оптимизация 4/5] Очистка ОЗУ, %TEMP% и настройка приоритета Steam/Discord...");
            var cleanRes = await Task.Run(() =>
            {
                _optService.CleanMemoryStandbyList(appsToClose);
                new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false);
                return _optService.QuickCleanTempFolder();
            });
            TxtQuickCleanResult.Text = $"✓ Очищено {cleanRes.DeletedFiles} файлов (~{cleanRes.FreedMb:F1} МБ)";
            PrgFullOpt.Value = 85;
            TxtFullOptProgressLabel.Text = "85%";

            // Шаг 5: Полный буст MMCSS, GameMode, HAGS, Mouse 1:1 и GPU CS2
            TxtFullOptStepStatus.Text = "Шаг 5/5: MMCSS Games, отключение GameDVR, акселерации мыши 1:1 и GPU для CS2...";
            AppendLog("[Полная оптимизация 5/5] Применение игровых параметров Windows...");
            var boostRes = await Task.Run(() => _optService.BoostPcForGaming(hasBasicGpu));
            foreach (var l in boostRes.AppliedTweaks) AppendLog($"  ✓ {l}");

            PrgFullOpt.Value = 100;
            TxtFullOptProgressLabel.Text = "100% Готово";

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            UpdateReadinessDisplay();

            int scoreAfter = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            _optService.SavePcProfileSettings(_lastSpecs, scoreAfter);
            TxtFullOptStepStatus.Text = $"✓ Полная оптимизация завершена! Индекс готовности: {scoreBefore}% → {scoreAfter}%. Все изменения обратимы.";
            AppendLog($"[Полная оптимизация] Завершена! Индекс готовности: {scoreBefore}% → {scoreAfter}%.");

            BtnExecuteOptimization.IsEnabled = true;
            BtnRevertSettings.IsEnabled = true;
            BtnSaveAndExit.IsEnabled = true;

            MessageBox.Show(
                $"Полная оптимизация компьютера выполнена!\n\n" +
                $"• {rpResult.Message}\n" +
                $"• Индекс готовности: {scoreBefore}% → {scoreAfter}%\n" +
                $"• Очищено %TEMP%: ~{cleanRes.FreedMb:F1} МБ\n" +
                $"• Для возврата в исходное состояние используйте кнопку «Откатить все настройки по умолчанию».",
                "Полная оптимизация завершена",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async void BtnRevertSettings_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                "Откатить все оптимизации к стандартным настройкам Windows по умолчанию (схема питания, реестр, TCPNoDelay, мышь, Steam/Discord)?",
                "Откат настроек по умолчанию",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                AppendLog("[Revert] Откат всех системных параметров Windows по умолчанию...");
                await Task.Run(() => _optService.RevertAllToWindowsDefaults());
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
                PrgFullOpt.Value = 0;
                TxtFullOptProgressLabel.Text = "Сброшено";
                TxtFullOptStepStatus.Text = "Все настройки возвращены к значениям по умолчанию из резервной копии.";
                MessageBox.Show("Все настройки успешно возвращены к параметрам по умолчанию.", "Откат завершён", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void BtnSaveAndExit_Click(object sender, RoutedEventArgs e)
        {
            if (_lastSpecs == null) return;
            bool hasBasicGpu = _lastSpecs.HasBasicMicrosoftAdapter || _lastSpecs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase);

            AppendLog("[Save & Exit] Сохранение профиля ПК, autoexec.cfg и завершение работы (0% нагрузки в фоне)...");
            var savedTuple = await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false);
                return _optService.SaveAndPersistAllForPc(_lastSpecs, _lastNetwork, 0, hasBasicGpu);
            });

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            int scoreAfter = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            _optService.SavePcProfileSettings(_lastSpecs, scoreAfter);

            MessageBox.Show(
                $"Профиль и настройки для этого ПК сохранены (индекс: {scoreAfter}%).\nПрограмма сейчас закроется (0% нагрузки в фоне).",
                "Сохранить и выйти",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            Application.Current.Shutdown();
            Environment.Exit(0);
        }

        // =========================================================================
        // ОБНОВЛЕНИЕ UI ПО ДАННЫМ WMI/BIOS
        // =========================================================================
        private void ApplySpecsToUi(HardwareSpecsResult specs)
        {
            _isSyncingUi = true;
            ChkLaptopThermal.IsChecked = specs.ProcessorMaxThrottlePercent <= 99;
            ChkDisableGameDvr.IsChecked = !specs.GameDvrEnabled;
            _isSyncingUi = false;

            // Карточка 4 & Панель 4
            TxtCpu.Text = $"CPU: {specs.Cpu} ({specs.CpuCores} физ. / {specs.LogicalProcessors} лог.)";
            TxtGpu.Text = $"GPU: {specs.Gpu} ({specs.Vram}) · Драйвер {specs.GpuDriverVersion}";
            bool gpuNeedsAttention = specs.HasBasicMicrosoftAdapter || specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase);
            TxtGpu.Foreground = gpuNeedsAttention
                ? (SolidColorBrush)FindResource("DangerRed")
                : (SolidColorBrush)FindResource("TextPrimary");

            if (!string.IsNullOrWhiteSpace(specs.SecondaryGpuWarning))
            {
                TxtGpuWarning.Text = specs.SecondaryGpuWarning;
                TxtGpuWarning.Visibility = Visibility.Visible;
            }
            else
            {
                TxtGpuWarning.Text = "";
                TxtGpuWarning.Visibility = Visibility.Collapsed;
            }

            TxtRam.Text = $"RAM: {specs.RamTotalGb} GB {specs.RamChannelMode} @ {specs.RamSpeedMhz} MHz · Свободно {specs.RamFreeGb:F1} GB · C: {specs.SystemDriveFreeGb} GB";
            string tempStr = specs.CpuTempCelsius.HasValue ? $"{specs.CpuTempCelsius.Value:F1} °C (ACPI)" : "датчик ACPI не открыт";
            TxtBiosInfo.Text = $"Плата: {specs.Motherboard} · BIOS: {specs.BiosVersion} · Температура: {tempStr}";
            TxtGamingFlags.Text = $"Питание: {specs.ActivePowerSchemeName} (CPU макс: {specs.ProcessorMaxThrottlePercent}%) · GameDVR: {(specs.GameDvrEnabled ? "Вкл" : "Выкл")} · HAGS: {(specs.HagsEnabled ? "Вкл" : "Выкл")}";

            TxtMouseAccelStatus.Text = specs.IsMouseAccelerationDisabled
                ? "✓ Акселерация выключена (Raw Input 1:1 активен)"
                : "⚠ Акселерация Windows включена — рекомендуется отключить для точного аима";
            BtnToggleMouseAccel.Content = specs.IsMouseAccelerationDisabled
                ? "✓ Акселерация выкл (1:1)"
                : "🖱 Отключить акселерацию";

            // FACEIT 3 индикатора (Зеленый / Красный)
            SetFaceitBadge(BadgeFaceitSecureBoot, TxtFaceitSecureBoot, specs.SecureBootEnabled == true,
                "✓ ВКЛЮЧЁН (Готов)", specs.SecureBootEnabled == false ? "✕ ВЫКЛЮЧЕН (Нужен для FACEIT)" : "✕ Не подтверждён");
            SetFaceitBadge(BadgeFaceitTpm, TxtFaceitTpm, specs.TpmEnabled == true,
                "✓ TPM 2.0 АКТИВЕН", specs.TpmEnabled == false ? "✕ ОТКЛЮЧЁН (Включите в BIOS)" : "✕ Не найден");
            SetFaceitBadge(BadgeFaceitNetwork, TxtFaceitNetwork, specs.NetworkType == "Ethernet",
                $"✓ Кабель Ethernet LAN", $"⚠ {specs.NetworkType} (возможен джиттер)");

            TxtCs2BoostStatus.Text = (specs.IsCs2HighPerfGpuSet && specs.IsCs2FsoDisabled)
                ? "✓ Для cs2.exe уже активны: Дискретная видеокарта (GpuPreference=2) и Отключение полноэкранной оптимизации."
                : "Привяжет cs2.exe к дискретной видеокарте (GpuPreference=2) и отключит полноэкранную оптимизацию Windows.";

            // DNS индикация
            TxtActiveDnsStatus.Text = $"Текущий DNS: {specs.CurrentDnsPreset}";
            HighlightDnsButton(BtnDnsCloudflare, specs.CurrentDnsPreset.Contains("1.1.1.1"));
            HighlightDnsButton(BtnDnsGoogle, specs.CurrentDnsPreset.Contains("8.8.8.8"));
            HighlightDnsButton(BtnDnsAuto, specs.CurrentDnsPreset.Contains("Авто"));

            // Хаб-карточки
            string sbShort = specs.SecureBootEnabled == true ? "SecureBoot ✓" : "SecureBoot ✕";
            string tpmShort = specs.TpmEnabled == true ? "TPM 2.0 ✓" : "TPM 2.0 ✕";
            TxtCard2Meta.Text = $"FACEIT: {sbShort} · {tpmShort} · {specs.NetworkType}";
            TxtCard4Meta.Text = $"RAM: {specs.RamChannelMode} · Свободно C: {specs.SystemDriveFreeGb} GB";
            TxtHubSystemSummary.Text = $"{specs.Cpu} · {specs.Gpu} · {specs.RamTotalGb} GB ({specs.RamChannelMode}) · {specs.ScreenRefreshRateHz} Hz";
            RefreshGamesHubSummary();
        }

        private static void SetFaceitBadge(Border border, TextBlock label, bool ok, string okText, string failText)
        {
            var color = ok ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0xEF, 0x44, 0x44);
            var bg = ok ? Color.FromRgb(0x0C, 0x1E, 0x18) : Color.FromRgb(0x22, 0x10, 0x13);
            border.BorderBrush = new SolidColorBrush(color);
            border.Background = new SolidColorBrush(bg);
            label.Foreground = new SolidColorBrush(color);
            label.Text = ok ? okText : failText;
        }

        private static void HighlightDnsButton(Button btn, bool active)
        {
            btn.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(0x38, 0xBD, 0xF8) : Color.FromRgb(0x2A, 0x33, 0x47));
            btn.Background = new SolidColorBrush(active ? Color.FromRgb(0x13, 0x28, 0x3F) : Color.FromRgb(0x16, 0x1D, 0x2B));
        }

        private void UpdateReadinessDisplay()
        {
            if (_lastSpecs == null) return;
            int score = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            int predicted = _diagService.CalculatePredictedBoostScore(_lastSpecs, _lastNetwork);
            BtnReadinessHeader.Content = $"Готовность: {score}%";
            BtnReadinessHeader.Foreground = new SolidColorBrush(score >= 82
                ? Color.FromRgb(0x10, 0xB9, 0x81)
                : score >= 65 ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0xEF, 0x44, 0x44));
            TxtHubSubSummary.Text = predicted > score
                ? $"Индекс готовности к CS2: {score}% (после полной оптимизации станет {predicted}%). Выберите нужный раздел ниже."
                : $"Индекс готовности к CS2: {score}% · Система настроена оптимально.";
        }

        // =========================================================================
        // БЫСТРАЯ КОМАНДА, ДРАЙВЕРЫ, ОКНА И ОБНОВЛЕНИЕ
        // =========================================================================
        private async void BtnRunQuickCommand_Click(object sender, RoutedEventArgs e) => await RunQuickCommandFromInputAsync();

        private async void TxtQuickCommand_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) await RunQuickCommandFromInputAsync();
        }

        private async Task RunQuickCommandFromInputAsync()
        {
            string input = TxtQuickCommand.Text.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            var proposal = _cmdService.InterpretUserPrompt(input, _lastSpecs, _lastNetwork);
            if (proposal.IsBlocked)
            {
                AppendLog($"[BLOCKED] {proposal.Description}");
                MessageBox.Show(proposal.Description, "Защита Safe-by-Design", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (proposal.IsInfoOnly)
            {
                AppendLog($"[AI Info] {proposal.Title}: {proposal.Description}");
                return;
            }

            if (MessageBox.Show($"{proposal.Title}\n\n{proposal.Description}\n\nКоманда:\n{proposal.CommandPreview}\n\nВыполнить сейчас?",
                "Подтверждение команды", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            BtnRunQuickCommand.IsEnabled = false;
            var (ok, output) = await _cmdService.ExecuteProposalAsync(proposal);
            AppendLog(ok ? $"[Command OK] {output}" : $"[Command Error] {output}");
            BtnRunQuickCommand.IsEnabled = true;

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();
        }

        private void BtnAiAudit_Click(object sender, RoutedEventArgs e)
        {
            var win = new AiCommandWindow(_aiService, _cmdService, _driverService, _lastSpecs, _lastNetwork, _lastDevices, async () =>
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                _lastDevices = await _driverService.ScanAllDevicesAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
            }) { Owner = this };
            win.ShowDialog();
        }

        private void BtnAllDrivers_Click(object sender, RoutedEventArgs e)
        {
            var win = new DriverCenterWindow(_driverService, _lastDevices, msg => AppendLog(msg), async () =>
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                _lastDevices = await _driverService.ScanAllDevicesAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
            }) { Owner = this };
            win.ShowDialog();
        }

        private void BtnMouseTest_Click(object sender, RoutedEventArgs e)
        {
            var win = new MousePollingWindow((hz, avgFps, low1) =>
            {
                AppendLog($"[Bench] Мышь: {hz} Hz | FPS: {avgFps} (1% Low: {low1})");
            }) { Owner = this };
            win.ShowDialog();
        }

        private void BtnOpenDeviceMgr_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true }); } catch { }
        }

        private void BtnBiosOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new BiosOptimizerWindow(_lastSpecs, msg => AppendLog(msg), _lastNetwork) { Owner = this };
            win.ShowDialog();
        }

        private void BtnAboutApp_Click(object sender, RoutedEventArgs e)
        {
            var win = new AboutAppWindow { Owner = this };
            win.ShowDialog();
        }

        private void BtnBustGame_Click(object sender, RoutedEventArgs e)
        {
            var win = new BustGameWindow(_lastSpecs, _lastNetwork, msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
        }

        private void BtnCs2FpsOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new Cs2FpsOptimizerWindow(msg => AppendLog(msg), _lastSpecs, _lastNetwork) { Owner = this };
            win.ShowDialog();
        }

        private void BtnPeripherals_Click(object sender, RoutedEventArgs e)
        {
            var win = new PeripheralsWindow(_driverService, _lastDevices, msg => AppendLog(msg), async () =>
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                _lastDevices = await _driverService.ScanAllDevicesAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
            }) { Owner = this };
            win.ShowDialog();
        }

        private void UpdateToggleDriversButtonLabel()
        {
            int updatesCount = _pendingWhqlNames.Count + _lastDevices.Count(d => d.NeedsAttention);
            string arrow = _isDriversDrawerOpen ? "▴" : "▾";
            BtnToggleDriversList.Content = _isScanningDevices && _lastDevices.Count == 0
                ? $"{arrow} Сканирование..."
                : updatesCount > 0
                    ? $"{arrow} Обновления ({updatesCount})"
                    : $"{arrow} Список ({_lastDevices.Count})";
        }

        private void BtnToggleDriversList_Click(object sender, RoutedEventArgs e)
        {
            _isDriversDrawerOpen = !_isDriversDrawerOpen;
            DriversExpandPanel.Visibility = _isDriversDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
            UpdateToggleDriversButtonLabel();
            if (_isDriversDrawerOpen) RenderDriversDrawer();
        }

        private void BtnFilterUpdatesOnly_Click(object sender, RoutedEventArgs e)
        {
            _showOnlyAttentionInDrawer = true;
            RenderDriversDrawer();
        }

        private void BtnFilterAllDrivers_Click(object sender, RoutedEventArgs e)
        {
            _showOnlyAttentionInDrawer = false;
            RenderDriversDrawer();
        }

        private void RenderDriversDrawer()
        {
            DriversDrawerListPanel.Children.Clear();
            var list = _showOnlyAttentionInDrawer
                ? _lastDevices.Where(d => d.NeedsAttention).ToList()
                : _lastDevices;

            TxtDriversDrawerInfo.Text = $"Устройств в списке: {list.Count} из {_lastDevices.Count}";
            foreach (var d in list)
            {
                var row = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x20, 0x27, 0x38)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var st = new StackPanel();
                st.Children.Add(new TextBlock { Text = $"{d.DeviceIcon} {d.DeviceName}", Foreground = Brushes.White, FontSize = 11.5, FontWeight = FontWeights.SemiBold });
                st.Children.Add(new TextBlock { Text = $"[{d.Category}] Версия: {d.DriverVersion} ({d.DriverDate})", Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), FontSize = 10 });
                g.Children.Add(st);

                var badge = new TextBlock
                {
                    Text = d.NeedsAttention ? "⚠ ВНИМАНИЕ" : "✓ OK",
                    Foreground = new SolidColorBrush(d.NeedsAttention ? Color.FromRgb(0xF8, 0x71, 0x71) : Color.FromRgb(0x10, 0xB9, 0x81)),
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(badge, 1);
                g.Children.Add(badge);

                row.Child = g;
                DriversDrawerListPanel.Children.Add(row);
            }
        }

        private async void BtnUpdateDrivers_Click(object sender, RoutedEventArgs e)
        {
            BtnUpdateDrivers.IsEnabled = false;
            BtnUpdateDrivers.Content = "⏳ Установка...";
            PrgDriverUpdate.Visibility = Visibility.Visible;
            _isUpdatingWhql = true;
            bool ok = await _driverService.DownloadAndInstallPendingDriversAsync(p => Dispatcher.Invoke(() => PrgDriverUpdate.Value = p));
            PrgDriverUpdate.Visibility = Visibility.Collapsed;
            _isUpdatingWhql = false;
            _lastDevices = await _driverService.ScanAllDevicesAsync();
            if (ok) _pendingWhqlNames.Clear();
            BtnUpdateDrivers.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
            BtnUpdateDrivers.IsEnabled = true;
            UpdateToggleDriversButtonLabel();
            RenderDriversDrawer();
        }

        private void BtnReadinessBreakdown_Click(object sender, RoutedEventArgs e)
        {
            if (_lastSpecs == null) return;
            var bottlenecks = _diagService.GetReadinessBottlenecks(_lastSpecs, _lastNetwork);
            MessageBox.Show(
                bottlenecks.Count == 0
                    ? "Узких мест не найдено — система максимально готова к CS2!"
                    : "Что сейчас снижает индекс готовности:\n\n• " + string.Join("\n• ", bottlenecks),
                "Разбор готовности ПК",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void BtnOpenAppFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AppInstallService.EnsureDirectories();
                Process.Start(new ProcessStartInfo(AppInstallService.InstallDir) { UseShellExecute = true });
            }
            catch { }
        }

        private void BtnToggleConsoleLog_Click(object sender, RoutedEventArgs e)
        {
            bool open = ConsoleDrawerBorder.Visibility == Visibility.Visible;
            ConsoleDrawerBorder.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        }

        private void BtnLaunchCS2AndExit_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo { FileName = "steam://rungameid/730", UseShellExecute = true }); } catch { }
            Environment.Exit(0);
        }

        private void BtnUpdateInfo_Click(object sender, RoutedEventArgs e)
        {
            var win = new UpdateInfoWindow(_updateService, _latestReleaseCache, msg => AppendLog(msg), RunUpdateFlowAsync) { Owner = this };
            win.ShowDialog();
        }

        private async void BtnUpdateApp_Click(object sender, RoutedEventArgs e) => await RunUpdateFlowAsync();

        private async Task PrefetchLatestReleaseInfoAsync()
        {
            try
            {
                string repo = _updateService.GetEffectiveRepo();
                _latestReleaseCache = await _updateService.CheckLatestReleaseAsync(repo);
                if (_latestReleaseCache.Success && _latestReleaseCache.IsNewer)
                {
                    BtnUpdateInfo.Content = "📋!";
                    BtnUpdateInfo.Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                    BtnUpdateInfo.Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x12));
                }
            }
            catch { }
        }

        private async Task RunUpdateFlowAsync()
        {
            string? repo = _updateService.GetSavedRepo();
            if (string.IsNullOrWhiteSpace(repo))
            {
                repo = _updateService.GetEffectiveRepo();
                _updateService.SaveRepo(repo);
            }

            BtnUpdateApp.IsEnabled = false;
            BtnUpdateApp.Content = "Проверка...";
            try
            {
                var info = await _updateService.CheckLatestReleaseAsync(repo);
                _latestReleaseCache = info;
                if (!info.Success)
                {
                    MessageBox.Show(info.ErrorMessage, "Обновление CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string msg = info.IsNewer
                    ? $"Найдено обновление ({info.TagName}) от {info.PublishedLocalFormatted}.\nСкачать в {AppInstallService.InstallDir} и перезапустить?"
                    : $"Установлена актуальная версия ({info.TagName}) от {info.PublishedLocalFormatted}.\nПерекачать свежую сборку?";

                if (MessageBox.Show(msg, "Обновление с GitHub", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    BtnUpdateApp.Content = "⏳ 0%";
                    var (success, errorMsg) = await _updateService.DownloadAndApplyUpdateAsync(info, (percent, _, _) =>
                    {
                        Dispatcher.Invoke(() => BtnUpdateApp.Content = $"⏳ {percent}%");
                    });
                    if (!success) MessageBox.Show(errorMsg, "Ошибка обновления", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            finally
            {
                BtnUpdateApp.IsEnabled = true;
                BtnUpdateApp.Content = "↻ Обновить";
            }
        }

        private void AppendLog(string line)
        {
            TxtConsoleLog.Text += line + "\n";
            TxtLastLogLine.Text = line;
            LogScrollViewer.ScrollToEnd();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void BtnMaximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                MaxHeight = SystemParameters.WorkArea.Height + 14;
                MaxWidth = SystemParameters.WorkArea.Width + 14;
                RootGrid.Margin = new Thickness(24);
                BtnMaximize.Content = "❐";
            }
            else
            {
                MaxHeight = double.PositiveInfinity;
                MaxWidth = double.PositiveInfinity;
                RootGrid.Margin = new Thickness(18);
                BtnMaximize.Content = "□";
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Environment.Exit(0);
    }
}