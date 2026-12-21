using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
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
        private readonly AccountAuthService _authService = new();
        private readonly MetricsHistoryService _metricsHistoryService = new();
        private readonly ChangeLedgerService _changeLedgerService = new();
        private SavedUserAccount? _currentAccount;

        private HardwareSpecsResult? _lastSpecs;
        private NetworkJitterResult? _beforeNetwork;
        private NetworkJitterResult? _lastNetwork;
        private BufferbloatAndRelaysResult? _lastBufferbloat;
        private ReleaseCheckResult? _latestReleaseCache;
        private bool _crosshairLightBg;

        private List<DetectedDeviceInfo> _lastDevices = new();
        private List<string> _pendingWhqlNames = new();
        private bool _isUpdatingWhql;
        private bool _isDriversDrawerOpen;
        private bool _showOnlyAttentionInDrawer;
        private bool _isScanningDevices = true;
        private bool _isSyncingUi;
        private int _activeSection; // 0 = Hub 2x2, 1 = Games, 2 = CS2/FACEIT, 3 = Network, 4 = PC

        private TrayIconService? _trayService;
        private bool _isExplicitExit;
        private double? _ramFreeBeforeGb;
        private string _selectedProCrosshairKey = "";
        private string _activeAutoexecPreset = "faceit_lan";
        private MenuStyle _activeMenuStyle = AppearanceService.Current.MenuStyle;

        private readonly BoostLabProfileService _boostProfileService = new();
        private readonly PreMatchRoadmapService _roadmapService = new();
        private PreMatchRoadmapStore _roadmapStore = new();
        private int _roadmapActiveIndex;
        private bool _roadmapFilterPendingOnly;
        private bool _roadmapRestoreCreated;
        private bool _roadmapDriversChecked;
        private bool _roadmapSteamDiscordApplied;
        private bool _roadmapNetTweaksApplied;
        private bool _roadmapAutoexecSaved;
        private bool _roadmapSteamLaunchApplied;
        private bool _roadmapPreMatchCleaned;

        private BoostLabProfileStore _boostProfileStore = new();
        private List<BoostLabProfile> _boostProfiles = new();
        private BoostLabProfile _activeBoostProfile = BoostLabProfileService.CreateDefaultPresets()[0];
        private readonly List<TelemetrySample> _telemetryHistory = new();
        private DispatcherTimer? _liveTelemetryTimer;
        private int _selectedVfPointIdx = 4;
        private bool _vfAppliedToSystem;
        private bool _isVfTabActive = true;
        private bool _fpsBoostPreviewActive = true;
        private double? _lastTempCleanedMb;
        private int? _liveGpuTemp;
        private int? _liveCpuTemp;
        private int? _liveWatts;
        private int? _liveCoreClockMhz;
        private bool _isPollingSensors;
        private int _telemetryTick = 1;
        private bool _isSyncingVfSliders;

        public MainWindow()
        {
            InitializeComponent();
            InitializeResponsiveWindowBounds();

            foreach (var sv in new[] { SidebarScrollViewer, ViewHub2x2, PanelAllGames, PanelCs2Faceit, PanelNetworkPing, PanelPcOptimize, PanelRoadmap })
            {
                sv.RequestBringIntoView += (_, ev) => ev.Handled = true;
            }

            InitializeBoostLabWidgets();
            InitializeRoadmap();
            ApplyAppearanceSettings(AppearanceService.Current);
            try
            {
                Icon = System.Windows.Media.Imaging.BitmapFrame.Create(
                    new Uri("pack://application:,,,/Assets/app_icon.ico", UriKind.Absolute));
            }
            catch { }

            _autoBoostService.StatusLog += msg => Dispatcher.Invoke(() => AppendLog(msg));
            _autoBoostService.StateChanged += () => Dispatcher.Invoke(RefreshGamesHubSummary);

            StateChanged += MainWindow_StateChanged;
            SizeChanged += MainWindow_SizeChanged;
            Loaded += MainWindow_Loaded;
        }

        private void InitializeResponsiveWindowBounds()
        {
            Rect work = SystemParameters.WorkArea;
            if (work.Width <= 0 || work.Height <= 0)
                return;

            // SystemParameters.WorkArea в WPF уже учитывает системное масштабирование DPI (Windows Scaling).
            double targetMinW = Math.Min(900.0, Math.Max(640.0, Math.Floor(work.Width * 0.92)));
            double targetMinH = Math.Min(600.0, Math.Max(460.0, Math.Floor(work.Height * 0.90)));
            MinWidth = targetMinW;
            MinHeight = targetMinH;

            double targetW = Math.Clamp(Math.Round(work.Width * 0.80), targetMinW, work.Width);
            double targetH = Math.Clamp(Math.Round(work.Height * 0.85), targetMinH, work.Height);

            Width = targetW;
            Height = targetH;
            Left = Math.Max(0.0, Math.Max(work.Left, Math.Round(work.Left + (work.Width - targetW) / 2.0)));
            Top = Math.Max(0.0, Math.Max(work.Top, Math.Round(work.Top + (work.Height - targetH) / 2.0)));
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExplicitExit && (_autoBoostService.IsEnabled || _autoBoostService.AntiLagGuardEnabled))
            {
                e.Cancel = true;
                Hide();
                _trayService?.ShowHiddenToTrayNotice();
                return;
            }

            _liveTelemetryTimer?.Stop();
            _trayService?.Dispose();
            _autoBoostService.Dispose();
            base.OnClosing(e);
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            TxtQuickCommand.Text = "отключи gamedvr";
            TxtHeaderSubtitle.Text = $"{AppInstallService.InstallDir} • Safe-by-Design";

            _isSyncingUi = true;
            ChkAutoBoostWatcher.IsChecked = _autoBoostService.IsEnabled;
            ChkAntiLagGuard.IsChecked = _autoBoostService.AntiLagGuardEnabled;
            if (ChkPinCs2PCores != null) ChkPinCs2PCores.IsChecked = _autoBoostService.PinCs2ToPerformanceCores;
            _isSyncingUi = false;
            if (_autoBoostService.IsEnabled || _autoBoostService.AntiLagGuardEnabled || _autoBoostService.PinCs2ToPerformanceCores)
            {
                _autoBoostService.StartMonitoring();
            }
            RefreshMetricsHistoryUi();
            RefreshChangeLedgerUi();

            _trayService = new TrayIconService(
                () => _autoBoostService.IsEnabled,
                () => _lastSpecs?.IsLaptop ?? false,
                ShowFromTray,
                async () => await RunPreMatchCleanAsync(showDialog: true),
                async () => await EnableThermalProtectionFromTrayAsync(),
                () => PerformFullExit(restoreBackgroundGuards: true));

            var autoUser = _authService.GetAutoLoginAccount();
            ApplyAccountToUi(autoUser);
            if (autoUser != null)
            {
                AppendLog($"[Account] Автовход (Запомнить меня): {autoUser.DisplayName} ({autoUser.Email}).");
            }

            StartLiveTelemetryTimer();
            UpdateResponsiveWrapping();
            DrawVfCurveCanvas();
            await RunInitialDiagnosticsAsync();
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();
        }

        private void PerformFullExit(bool restoreBackgroundGuards)
        {
            _isExplicitExit = true;
            if (restoreBackgroundGuards)
            {
                _autoBoostService.RestoreAllOnAppExit();
            }
            else
            {
                _autoBoostService.StopMonitoring(restoreIfActive: false);
            }
            _trayService?.Dispose();
            _trayService = null;
            Application.Current.Shutdown();
        }

        private async Task RunInitialDiagnosticsAsync()
        {
            _isScanningDevices = true;
            UpdateToggleDriversButtonLabel();
            AppendLog($"[Install] Папка программы: {AppInstallService.InstallDir} (бэкапы и файлы: {AppInstallService.BackupsDir})");
            AppendLog("[Diag] Сканирование железа, WMI/BIOS, FACEIT (Secure Boot / TPM 2.0), ОЗУ и температур...");

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            if (!_ramFreeBeforeGb.HasValue && _lastSpecs.RamFreeGb > 0)
            {
                _ramFreeBeforeGb = _lastSpecs.RamFreeGb;
            }
            _autoBoostService.SetDeviceIsLaptop(_lastSpecs.IsLaptop);
            ApplySpecsToUi(_lastSpecs);
            LoadCs2EditorDefaults();

            var savedProfile = _optService.LoadSavedPcProfile();
            if (savedProfile != null)
            {
                AppendLog($"[Profile] Загружен профиль ПК от {savedProfile.SavedAtLocal} (индекс: {savedProfile.ReadinessScore}%).");
            }

            // Фоновая проверка обновлений на старте (в узкой строке футера, без блокировки)
            _ = Task.Run(async () =>
            {
                try
                {
                    Dispatcher.Invoke(() => TxtLastLogLine.Text = "[Обновление] Проверка новой версии на GitHub...");
                    string repo = _updateService.GetEffectiveRepo();
                    var task = _updateService.CheckLatestReleaseAsync(repo);
                    if (await Task.WhenAny(task, Task.Delay(4000)) == task)
                    {
                        var res = await task;
                        if (res.Success && res.IsNewer)
                        {
                            Dispatcher.Invoke(() =>
                            {
                                TxtLastLogLine.Text = $"[Обновление] Доступна новая версия {res.TagName}! Нажмите «↻ Обновить» вверху.";
                                BtnUpdateApp.Content = $"↻ {res.TagName} доступна!";
                                BtnUpdateApp.Foreground = Brushes.Gold;
                            });
                        }
                        else
                        {
                            Dispatcher.Invoke(() => TxtLastLogLine.Text = $"[Обновление] Установлена актуальная версия ({res.TagName}).");
                        }
                    }
                    else
                    {
                        Dispatcher.Invoke(() => TxtLastLogLine.Text = "[Обновление] Проверка обновлений пропущена (таймаут сети).");
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => TxtLastLogLine.Text = $"[Обновление] Ошибка проверки: {ex.Message}");
                }
            });

            await RunNetworkTestAsync(saveAsBeforeIfNull: true);
            UpdateReadinessDisplay();

            _lastDevices = await _driverService.ScanAllDevicesAsync();
            int issueDevices = _lastDevices.Count(d => d.NeedsAttention);

            var driverState = await _driverService.CheckDriversAsync();
            _isScanningDevices = false;
            _pendingWhqlNames = driverState.HasUpdates ? driverState.DeviceNames.ToList() : new List<string>();
            if (driverState.HasUpdates)
            {
                int updCount = driverState.UpdateCount > 0 ? driverState.UpdateCount : driverState.DeviceNames.Count;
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
                            var gameNames = games.Take(6).Select(g => $"{g.IconEmoji} {g.Name}").ToList();
                            TxtGamesFpsList.Text = "Обнаружены игры: " + string.Join("   •   ", gameNames)
                                + (games.Count > 6 ? $"   (и ещё {games.Count - 6})" : "");
                            TxtGamesHardwareNote.Text = $"{_lastSpecs?.DeviceModeLabel ?? "ПК"} | {_lastSpecs?.Cpu ?? "CPU"} | {_lastSpecs?.Gpu ?? "GPU"}";
                        }
                        else
                        {
                            TxtGamesFpsList.Text = "Игры не найдены автоматически. Нажмите «🚀 BUSTGAME: Игры и профили», чтобы добавить свой .exe.";
                        }
                        RefreshGamesHubSummary();

                        if (libs.Count > 0)
                        {
                            AppendLog($"[Steam] Обнаружены папки Steam: {string.Join(" | ", libs)}");
                        }
                    });
                }
            });

            _ = PrefetchLatestReleaseInfoAsync();
        }

        private void ApplyAccountToUi(SavedUserAccount? acc)
        {
            _currentAccount = acc;
            if (AccountSignedOutPanel == null || AccountSignedInPanel == null) return;

            if (acc == null)
            {
                AccountSignedOutPanel.Visibility = Visibility.Visible;
                AccountSignedInPanel.Visibility = Visibility.Collapsed;
                HumanTooltipService.Attach(
                    SidebarAccountCard,
                    "Ваш профиль и вход",
                    "Войдите в свой профиль, чтобы программа запомнила настройки именно для вас и вашего компьютера.");
            }
            else
            {
                AccountSignedOutPanel.Visibility = Visibility.Collapsed;
                AccountSignedInPanel.Visibility = Visibility.Visible;
                TxtAccountInitials.Text = string.IsNullOrWhiteSpace(acc.AvatarInitials) ? "BL" : acc.AvatarInitials;
                TxtAccountName.Text = $"{acc.DisplayName} · {acc.Provider}";
                TxtAccountEmail.Text = acc.Email;
                HumanTooltipService.Attach(
                    SidebarAccountCard,
                    $"Профиль: {acc.DisplayName}",
                    $"Вы вошли через {acc.Provider} ({acc.Email}). Все настройки и профили сохраняются для этого компьютера.");
            }
        }

        private void BtnOpenAccountAuth_Click(object sender, RoutedEventArgs e)
        {
            var win = new AccountAuthWindow(_authService, acc =>
            {
                ApplyAccountToUi(acc);
                AppendLog($"[Account] Выполнен вход: {acc.DisplayName} ({acc.Email}, {acc.Provider}).");
            })
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnSignOutAccount_Click(object sender, RoutedEventArgs e)
        {
            _authService.SignOut();
            ApplyAccountToUi(null);
            AppendLog("[Account] Выход из аккаунта выполнен (сохранённые данные остались в защищённом хранилище).");
        }

        // =========================================================================
        // НАВИГАЦИЯ BOOSTLAB (ЛЕВЫЙ САЙДБАР / УЗКИЙ РЕЛЬС / ВЕРХНЕЕ МЕНЮ)
        // =========================================================================
        private void SwitchSection(int section)
        {
            _activeSection = section;
            ViewHub2x2.Visibility = section == 0 ? Visibility.Visible : Visibility.Collapsed;
            SectionNavBar.Visibility = _activeMenuStyle == MenuStyle.TopBar ? Visibility.Visible : Visibility.Collapsed;

            PanelAllGames.Visibility = section == 1 ? Visibility.Visible : Visibility.Collapsed;
            PanelCs2Faceit.Visibility = section == 2 ? Visibility.Visible : Visibility.Collapsed;
            PanelNetworkPing.Visibility = section == 3 ? Visibility.Visible : Visibility.Collapsed;
            PanelPcOptimize.Visibility = section == 4 ? Visibility.Visible : Visibility.Collapsed;
            PanelRoadmap.Visibility = section == 5 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var sv in new[] { ViewHub2x2, PanelAllGames, PanelCs2Faceit, PanelNetworkPing, PanelPcOptimize, PanelRoadmap })
            {
                sv.ScrollToHorizontalOffset(0);
                sv.ScrollToVerticalOffset(0);
            }

            // Цвет каждой кнопки в меню (боковом и верхнем) совпадает с цветом соответствующей карточки справа!
            var navPairs = new (Button SidebarBtn, Button TopBtn, bool Active, Color ActiveBg, Color ActiveBorder, Color IdleBg, Color IdleBorder, Color IdleFg)[]
            {
                (BtnBackToGrid, TopNavBackToGrid, section == 0,
                    Color.FromRgb(0x1E, 0x40, 0xAF), Color.FromRgb(0x60, 0xA5, 0xFA),
                    Color.FromRgb(0x0F, 0x1A, 0x30), Color.FromRgb(0x1D, 0x4E, 0xD8), Color.FromRgb(0x93, 0xC5, 0xFD)),
                (NavTabRoadmap, TopNavRoadmap, section == 5,
                    Color.FromRgb(0x04, 0x78, 0x57), Color.FromRgb(0x34, 0xD3, 0x99),
                    Color.FromRgb(0x0D, 0x24, 0x1C), Color.FromRgb(0x10, 0xB9, 0x81), Color.FromRgb(0x34, 0xD3, 0x99)),
                (NavTabGames, TopNavGames, section == 1,
                    Color.FromRgb(0x45, 0x26, 0x06), Color.FromRgb(0xFB, 0xBF, 0x24),
                    Color.FromRgb(0x1E, 0x17, 0x0A), Color.FromRgb(0xB4, 0x53, 0x09), Color.FromRgb(0xFC, 0xD3, 0x4D)),
                (NavTabCs2, TopNavCs2, section == 2,
                    Color.FromRgb(0x4C, 0x11, 0x1C), Color.FromRgb(0xF8, 0x71, 0x71),
                    Color.FromRgb(0x22, 0x0F, 0x14), Color.FromRgb(0xB9, 0x1C, 0x1C), Color.FromRgb(0xFC, 0xA5, 0xA5)),
                (NavTabNet, TopNavNet, section == 3,
                    Color.FromRgb(0x0B, 0x3B, 0x4B), Color.FromRgb(0x22, 0xD3, 0xEE),
                    Color.FromRgb(0x0A, 0x1E, 0x26), Color.FromRgb(0x0E, 0x74, 0x90), Color.FromRgb(0x67, 0xE8, 0xF9)),
                (NavTabPc, TopNavPc, section == 4,
                    Color.FromRgb(0x34, 0x1D, 0x63), Color.FromRgb(0xA7, 0x8B, 0xFA),
                    Color.FromRgb(0x19, 0x12, 0x2D), Color.FromRgb(0x6D, 0x28, 0xD9), Color.FromRgb(0xDD, 0xD6, 0xFE))
            };

            foreach (var p in navPairs)
            {
                UpdateSectionTabHighlight(p.SidebarBtn, p.Active, p.ActiveBg, p.ActiveBorder, p.IdleBg, p.IdleBorder, p.IdleFg);
                UpdateSectionTabHighlight(p.TopBtn, p.Active, p.ActiveBg, p.ActiveBorder, p.IdleBg, p.IdleBorder, p.IdleFg);
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateResponsiveWrapping();
                if (section == 0)
                {
                    if (_isVfTabActive) DrawVfCurveCanvas();
                    else DrawFpsTempChartCanvas();
                }
                else if (section == 5)
                {
                    RefreshRoadmapUi();
                }
            }));
        }

        private static void UpdateSectionTabHighlight(Button btn, bool active, Color activeBg, Color activeBorder, Color idleBg, Color idleBorder, Color idleFg)
        {
            btn.Background = new SolidColorBrush(active ? activeBg : idleBg);
            btn.Foreground = new SolidColorBrush(active ? Colors.White : idleFg);
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold;
            btn.BorderBrush = new SolidColorBrush(active ? activeBorder : idleBorder);
            btn.BorderThickness = new Thickness(active ? 2 : 1);
        }

        private void BtnBackToGrid_Click(object sender, RoutedEventArgs e) => SwitchSection(0);
        private void NavTabGames_Click(object sender, RoutedEventArgs e) => SwitchSection(1);
        private void NavTabCs2_Click(object sender, RoutedEventArgs e) => SwitchSection(2);
        private void NavTabNet_Click(object sender, RoutedEventArgs e) => SwitchSection(3);
        private void NavTabPc_Click(object sender, RoutedEventArgs e) => SwitchSection(4);
        private void NavTabRoadmap_Click(object sender, RoutedEventArgs e) => SwitchSection(5);
        private void BtnOpenPcPanelDirect_Click(object sender, RoutedEventArgs e) => SwitchSection(4);
        private void BtnSidebarOpenLedger_Click(object sender, RoutedEventArgs e) => SwitchSection(4);

        private async void BtnBoostAllInOne_Click(object sender, RoutedEventArgs e)
        {
            if (BtnBoostAllInOne == null) return;
            if (_lastSpecs == null)
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            }

            BtnBoostAllInOne.IsEnabled = false;
            BtnBoostAllInOne.Content = "⏳ Буст ПК + CS2 + Сеть...";
            int scoreBefore = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            bool hasBasicGpu = _lastSpecs.HasBasicMicrosoftAdapter || _lastSpecs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase);
            bool isLaptop = _lastSpecs.IsLaptop;
            bool cap99 = isLaptop && (ChkLaptopThermal?.IsChecked == true);

            try
            {
                AppendLog("[Буст Всё в 1 клик] Запуск комплексной оптимизации: Буст ПК + Буст CS2 + Буст Сети...");

                var summary = await Task.Run(() =>
                {
                    // 1. Буст ПК (питание, ядра, MMCSS, мышь 1:1, GameDVR Off, Steam/Discord priority, %TEMP% без удаления шейдеров)
                    _optService.ApplyPowerPlanAndUnparkCores(isLaptop, cap99);
                    _optService.ApplyMMCSSAndMouseTweaks();
                    var pcRes = _optService.BoostPcForGaming(hasBasicGpu);
                    new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false);
                    var cleanRes = _optService.QuickCleanTempFolder();

                    // 2. Буст CS2 (High-Perf GPU, IFEO/AppCompat cleanup, Anti-Crash проверка, без перезаписи пользовательских конфигов)
                    var (_, _, cs2Logs) = _optService.BoostCs2ExeDirect();
                    var shield = _optService.RunPreMatchCrashShield();
                    foreach (var w in shield.Warnings) cs2Logs.Add($"[Anti-Crash Shield] {w}");

                    // 3. Буст Сети (TCPNoDelay, NIC Power Off, DNS flush; DSCP 46 выключен для защиты Premier SDR)
                    var netLogs = _optService.ApplySelectedNetworkTweaks(disableNagle: true, disableNicPower: true, flushDns: true, applyQos46: false);

                    return (pcRes, cleanRes, cs2Logs, netLogs);
                });

                _autoBoostService.SetEnabled(true);
                _autoBoostService.SetAntiLagGuardEnabled(true);
                _autoBoostService.SetPinCs2ToPerformanceCores(true);
                _isSyncingUi = true;
                if (ChkAutoBoostWatcher != null) ChkAutoBoostWatcher.IsChecked = true;
                if (ChkAntiLagGuard != null) ChkAntiLagGuard.IsChecked = true;
                if (ChkPinCs2PCores != null) ChkPinCs2PCores.IsChecked = true;
                _isSyncingUi = false;

                foreach (var l in summary.pcRes.AppliedTweaks) AppendLog($"  [ПК] ✓ {l}");
                foreach (var l in summary.pcRes.SkippedTweaks) AppendLog($"  [ПК] ⚠ НЕ ПРИМЕНЕНО: {l}");
                foreach (var l in summary.cs2Logs) AppendLog($"  [CS2] {l}");
                foreach (var l in summary.netLogs) AppendLog($"  [Сеть] {l}");
                AppendLog($"  [Очистка] %TEMP%: удалено {summary.cleanRes.DeletedFiles} файлов (~{summary.cleanRes.FreedMb:F1} МБ), кэш шейдеров сохранён.");

                _roadmapNetTweaksApplied = true;
                _roadmapSteamDiscordApplied = true;
                _roadmapPreMatchCleaned = true;

                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                ApplySpecsToUi(_lastSpecs);
                await RunNetworkTestAsync(saveAsBeforeIfNull: false);
                UpdateReadinessDisplay();

                int scoreAfter = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
                await Task.Run(() => _optService.SaveAndPersistAllForPc(_lastSpecs, _lastNetwork, scoreAfter, hasBasicGpu, runSystemBoost: false));
                _optService.SavePcProfileSettings(_lastSpecs, scoreAfter);
                RecordCurrentMetricsSnapshot("Всё в 1 клик", scoreAfter);
                bool hasSkippedAdmin = summary.pcRes.SkippedTweaks.Count > 0;
                string ledgerNote = hasSkippedAdmin
                    ? $"Готовность {scoreAfter}% (пропущено твиков без прав админа: {summary.pcRes.SkippedTweaks.Count})"
                    : $"Готовность {scoreAfter}% (DSCP 46 выкл., Auto-Mode вкл.)";
                _changeLedgerService.RecordChange(
                    "all_in_one",
                    "Буст Всё в 1 клик (ПК + CS2 + Сеть)",
                    $"Готовность {scoreBefore}%",
                    ledgerNote);
                RefreshChangeLedgerUi();

                string adminWarning = hasSkippedAdmin
                    ? $"\n\n⚠ ВАЖНО: Часть системных твиков НЕ ПРИМЕНИЛАСЬ ({summary.pcRes.SkippedTweaks.Count} шт.), т.к. программа запущена без прав администратора:\n• " +
                      string.Join("\n• ", summary.pcRes.SkippedTweaks.Take(5)) +
                      "\n\nЧтобы применить их по-настоящему, закройте программу и запустите .EXE правой кнопкой → «Запуск от имени администратора»."
                    : "";

                MessageBox.Show(
                    $"Комплексный буст «Всё в 1 клик» {(hasSkippedAdmin ? "выполнен ЧАСТИЧНО" : "выполнен")}!\n\n" +
                    $"• Индекс готовности: {scoreBefore}% → {scoreAfter}%\n" +
                    $"• Применено пунктов ПК: {summary.pcRes.AppliedTweaks.Count} | Пропущено: {summary.pcRes.SkippedTweaks.Count}\n" +
                    $"• Очищено %TEMP%: ~{summary.cleanRes.FreedMb:F1} МБ\n" +
                    $"• Сеть: DSCP 46 снят (защита от пинга 1000 мс в Premier SDR)" +
                    adminWarning,
                    hasSkippedAdmin ? "Буст выполнен частично (нужны права админа)" : "Буст Всё в 1 клик завершён",
                    MessageBoxButton.OK,
                    hasSkippedAdmin ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"[Буст Всё в 1 клик] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка комплексного буста: {ex.Message}", "Буст Всё в 1 клик", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnBoostAllInOne.IsEnabled = true;
                BtnBoostAllInOne.Content = "🚀 БУСТ ВСЁ В 1 КЛИК (ПК + CS2 + Сеть)";
            }
        }

        private void BtnAppearanceSettings_Click(object sender, RoutedEventArgs e)
        {
            var window = new AppearanceSettingsWindow(AppearanceService.Current, ApplyAppearanceSettings)
            {
                Owner = this
            };
            window.ShowDialog();
        }

        private void ApplyAppearanceSettings(AppearanceSettings settings)
        {
            _activeMenuStyle = settings.MenuStyle;
            AppearanceService.Apply(settings);

            if (settings.MenuStyle == MenuStyle.TopBar)
            {
                SidebarContainer.Visibility = Visibility.Collapsed;
                SidebarColumn.MinWidth = 0;
                SidebarColumn.MaxWidth = 0;
                SidebarColumn.Width = new GridLength(0);
                SidebarGapColumn.Width = new GridLength(0);
                SectionNavBar.Visibility = Visibility.Visible;
            }
            else if (settings.MenuStyle == MenuStyle.CompactSidebar)
            {
                SectionNavBar.Visibility = Visibility.Collapsed;
                SidebarContainer.Visibility = Visibility.Visible;
                SidebarGapColumn.Width = new GridLength(10);
                SidebarInnerGrid.MinWidth = 72;
                SidebarColumn.MinWidth = 88;
                SidebarColumn.MaxWidth = 98;
                SidebarColumn.Width = new GridLength(92, GridUnitType.Pixel);
                SidebarContainer.Padding = new Thickness(5, 8, 5, 8);

                SidebarAccountCard.Padding = new Thickness(5);
                TxtSidebarAccountLabel.Visibility = Visibility.Collapsed;
                TxtOpenAccountAuth.Text = "G Вход";
                TxtOpenAccountAuth.FontSize = 10;
                BtnOpenAccountAuth.Padding = new Thickness(4, 6, 4, 6);

                Grid.SetColumnSpan(AccountAvatarBorder, 2);
                AccountAvatarBorder.Margin = new Thickness(0, 0, 0, 2);
                AccountDetailsStack.Visibility = Visibility.Collapsed;
                TxtChangeAccount.Text = "👤";
                BtnChangeAccount.Padding = new Thickness(4, 4, 4, 4);
                BtnSignOutAccount.Content = "✕";
                BtnSignOutAccount.Padding = new Thickness(5, 4, 5, 4);
                SidebarSignOutSpacer.Width = new GridLength(3);

                SidebarDeviceCard.Padding = new Thickness(5, 7, 5, 7);
                SidebarDeviceHeaderGrid.Visibility = Visibility.Collapsed;
                TxtSidebarDeviceCompact.Visibility = Visibility.Visible;
                TxtSidebarDeviceName.Visibility = Visibility.Collapsed;
                TxtSidebarCpu.Visibility = Visibility.Collapsed;
                TxtSidebarGpu.Visibility = Visibility.Collapsed;
                TxtSidebarRam.Visibility = Visibility.Collapsed;

                TxtSidebarSectionsHeader.Visibility = Visibility.Collapsed;

                SetCompactSidebarButton(BtnBackToGrid, TxtNavBackToGrid, "🏠\nОбзор", true);
                SetCompactSidebarButton(NavTabPc, TxtNavTabPc, "⚡\nПК", true);
                SetCompactSidebarButton(NavTabCs2, TxtNavTabCs2, "🎯\nCS2", true);
                SetCompactSidebarButton(NavTabNet, TxtNavTabNet, "🌐\nСеть", true);
                SetCompactSidebarButton(NavTabRoadmap, TxtNavTabRoadmap, "🧭\nШаги", true);
                SetCompactSidebarButton(NavTabGames, TxtNavTabGames, "🎮\nИгры", true);
                SetCompactSidebarButton(BtnSidebarBustGame, TxtSidebarBustGame, "🚀\nGames", true);
                SetCompactSidebarButton(BtnSidebarPeripherals, TxtSidebarPeripherals, "🎛\nДевайсы", true);
                SetCompactSidebarButton(BtnSidebarBios, TxtSidebarBios, "💻\nBIOS", true);
                if (SidebarSettingsStatusExpander != null) SidebarSettingsStatusExpander.Visibility = Visibility.Collapsed;
                if (SidebarExtraExpander != null) SidebarExtraExpander.Visibility = Visibility.Collapsed;
            }
            else
            {
                SectionNavBar.Visibility = Visibility.Collapsed;
                SidebarContainer.Visibility = Visibility.Visible;
                SidebarGapColumn.Width = new GridLength(12);
                SidebarInnerGrid.MinWidth = 195;
                SidebarColumn.MinWidth = 240;
                SidebarColumn.MaxWidth = 340;
                SidebarColumn.Width = new GridLength(1.0, GridUnitType.Star);
                SidebarContainer.Padding = new Thickness(12);

                SidebarAccountCard.Padding = new Thickness(10);
                TxtSidebarAccountLabel.Visibility = Visibility.Visible;
                TxtOpenAccountAuth.Text = "G   Войти / Регистрация (Google)";
                TxtOpenAccountAuth.FontSize = 11.5;
                BtnOpenAccountAuth.Padding = new Thickness(10, 8, 10, 8);

                Grid.SetColumnSpan(AccountAvatarBorder, 1);
                AccountAvatarBorder.Margin = new Thickness(0, 0, 8, 0);
                AccountDetailsStack.Visibility = Visibility.Visible;
                TxtChangeAccount.Text = "👤 Сменить / Настроить";
                BtnChangeAccount.Padding = new Thickness(8, 5, 8, 5);
                BtnSignOutAccount.Content = "Выйти";
                BtnSignOutAccount.Padding = new Thickness(10, 5, 10, 5);
                SidebarSignOutSpacer.Width = new GridLength(6);

                SidebarDeviceCard.Padding = new Thickness(11);
                SidebarDeviceHeaderGrid.Visibility = Visibility.Visible;
                TxtSidebarDeviceCompact.Visibility = Visibility.Collapsed;
                TxtSidebarDeviceName.Visibility = Visibility.Visible;
                TxtSidebarCpu.Visibility = Visibility.Visible;
                TxtSidebarGpu.Visibility = Visibility.Visible;
                TxtSidebarRam.Visibility = Visibility.Visible;

                TxtSidebarSectionsHeader.Visibility = Visibility.Visible;
                if (SidebarSettingsStatusExpander != null) SidebarSettingsStatusExpander.Visibility = Visibility.Visible;
                if (SidebarExtraExpander != null) SidebarExtraExpander.Visibility = Visibility.Visible;

                SetCompactSidebarButton(BtnBackToGrid, TxtNavBackToGrid, "🏠  Обзор (Всё в 1 клик)", false);
                SetCompactSidebarButton(NavTabPc, TxtNavTabPc, "⚡  1. Буст ПК", false);
                SetCompactSidebarButton(NavTabCs2, TxtNavTabCs2, "🎯  2. Буст CS2", false);
                SetCompactSidebarButton(NavTabNet, TxtNavTabNet, "🌐  3. Буст Сети", false);
                SetCompactSidebarButton(NavTabRoadmap, TxtNavTabRoadmap, "🧭  Шаги перед матчем", false);
                SetCompactSidebarButton(NavTabGames, TxtNavTabGames, "🎮  Службы и авто-буст игр", false);
                SetCompactSidebarButton(BtnSidebarBustGame, TxtSidebarBustGame, "🚀  BUSTGAME (Все игры)", false);
                SetCompactSidebarButton(BtnSidebarPeripherals, TxtSidebarPeripherals, "🎛  Девайсы и драйверы", false);
                SetCompactSidebarButton(BtnSidebarBios, TxtSidebarBios, "💻  Гайд BIOS (XMP / FACEIT)", false);
            }

            SidebarScrollViewer.ScrollToHorizontalOffset(0);
            SidebarScrollViewer.ScrollToVerticalOffset(0);
            RefreshRoadmapUi();
            SwitchSection(_activeSection);
        }

        private static void SetCompactSidebarButton(Button btn, TextBlock tb, string text, bool compact)
        {
            tb.Text = text;
            tb.TextAlignment = compact ? TextAlignment.Center : TextAlignment.Left;
            btn.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            btn.Padding = compact ? new Thickness(4, 7, 4, 7) : new Thickness(12, 10, 12, 10);
            btn.FontSize = compact ? 10.5 : 12;
        }

        private static void SetButtonText(Button button, string text)
        {
            if (button.Content is TextBlock tb)
            {
                tb.Text = text;
            }
            else
            {
                button.Content = new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center
                };
            }
        }

        // =========================================================================
        // РАЗДЕЛ 1: БУСТ ВСЕХ ИГР
        // =========================================================================
        private void ChkAutoBoostWatcher_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enabled = ChkAutoBoostWatcher.IsChecked == true;
            _autoBoostService.SetEnabled(enabled);
            _changeLedgerService.RecordChange(
                "auto",
                "Авто-буст CS2",
                enabled ? "Выкл" : "Вкл",
                enabled ? "Вкл" : "Выкл");
            RefreshChangeLedgerUi();
            RefreshGamesHubSummary();
        }

        private void ChkAntiLagGuard_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enabled = ChkAntiLagGuard.IsChecked == true;
            _autoBoostService.SetAntiLagGuardEnabled(enabled);
            _changeLedgerService.RecordChange(
                "auto",
                "Anti-Lag Guard",
                enabled ? "Выкл" : "Вкл",
                enabled ? "Вкл" : "Выкл");
            RefreshChangeLedgerUi();
            RefreshGamesHubSummary();
        }

        private void ChkPinCs2PCores_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enabled = ChkPinCs2PCores.IsChecked == true;
            _autoBoostService.SetPinCs2ToPerformanceCores(enabled);
            _changeLedgerService.RecordChange(
                "cs2",
                "Привязка cs2.exe к P-Cores",
                enabled ? "Выкл" : "Вкл",
                enabled ? "Вкл (авто при запуске CS2)" : "Выкл");
            RefreshChangeLedgerUi();
            RefreshGamesHubSummary();
        }

        private async void ChkLaptopThermal_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enable99 = ChkLaptopThermal.IsChecked == true;
            ChkLaptopThermal.IsEnabled = false;
            await Task.Run(() => _optService.SetLaptopThermalProtection(enable99));
            _changeLedgerService.RecordChange(
                "pc",
                "Защита CPU 99%",
                enable99 ? "100% (Turbo)" : "99%",
                enable99 ? "99% (лимит нагрева)" : "100% (Turbo)");
            AppendLog(enable99
                ? "[Охлаждение] Включена защита от перегрева (PROCTHROTTLEMAX = 99%)."
                : "[Охлаждение] Лимит CPU возвращён на 100% (Turbo Boost открыт).");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            RefreshChangeLedgerUi();
            ChkLaptopThermal.IsEnabled = true;
        }

        private async Task EnableThermalProtectionFromTrayAsync()
        {
            await Task.Run(() => _optService.SetLaptopThermalProtection(true));
            AppendLog("[Трей] Включена защита от перегрева (PROCTHROTTLEMAX = 99%).");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
        }

        private async void ChkDisableGameDvr_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool disableDvr = ChkDisableGameDvr.IsChecked == true;
            ChkDisableGameDvr.IsEnabled = false;
            await Task.Run(() => _optService.SetGameDvrEnabled(!disableDvr));
            _changeLedgerService.RecordChange(
                "pc",
                "GameDVR / Game Bar",
                disableDvr ? "Вкл" : "Выкл",
                disableDvr ? "Выкл" : "Вкл");
            AppendLog(disableDvr
                ? "[GameDVR] GameDVR и Xbox Game Bar отключены (GameDVR_Enabled = 0)."
                : "[GameDVR] GameDVR и Xbox Game Bar включены обратно.");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            RefreshChangeLedgerUi();
            UpdateReadinessDisplay();
            ChkDisableGameDvr.IsEnabled = true;
        }

        private async void BtnApplySteamDiscordPriority_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[Priority] Перевод фоновых процессов Steam/Discord в низкий приоритет для максимума ресурсов играм...");
            var res = await Task.Run(() => new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false));
            foreach (var l in res) AppendLog($"  ✓ {l}");
            _roadmapSteamDiscordApplied = true;
            RefreshRoadmapUi();
            MessageBox.Show(
                "Приоритет игр над Steam и Discord настроен!\n\n• " + string.Join("\n• ", res),
                "Приоритет над Steam и Discord",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void RefreshGamesHubSummary()
        {
            bool auto = _autoBoostService.IsEnabled;
            bool guard = _autoBoostService.AntiLagGuardEnabled;
            bool thermal99 = _lastSpecs != null && _lastSpecs.ProcessorMaxThrottlePercent <= 99;
            TxtCard1Meta.Text = $"Авто-буст: {(auto ? (_autoBoostService.IsCurrentlyBoosted ? $"АКТИВЕН ({_autoBoostService.ActiveGameName})" : "Вкл ✓") : "Выкл")} · Anti-Lag Guard: {(guard ? "Вкл ✓" : "Выкл")} · 99%: {(thermal99 ? "Вкл" : "Выкл")}";

            if (TxtRealMetricsSummary != null && _lastSpecs != null)
            {
                string ramBefore = _ramFreeBeforeGb.HasValue ? $"{_ramFreeBeforeGb.Value:F1} GB" : $"{_lastSpecs.RamFreeGb:F1} GB";
                string ramNow = $"{_lastSpecs.RamFreeGb:F1} / {_lastSpecs.RamTotalGb} GB";
                string pingStr = _lastNetwork != null && _lastNetwork.SuccessfulProbes > 0
                    ? (_beforeNetwork != null && _beforeNetwork != _lastNetwork
                        ? $"{_beforeNetwork.AvgPing:F1} → {_lastNetwork.AvgPing:F1} ms (Jitter ±{_lastNetwork.Jitter:F2} ms)"
                        : $"{_lastNetwork.AvgPing:F1} ms (Jitter ±{_lastNetwork.Jitter:F2} ms)")
                    : "идёт замер...";
                string tempStr = _lastSpecs.CpuTempCelsius.HasValue ? $"{_lastSpecs.CpuTempCelsius.Value:F1}°C" : "ACPI недоступен";
                TxtRealMetricsSummary.Text = $"ОЗУ свободно: {ramBefore} → сейчас {ramNow}   •   Пинг: {pingStr}   •   CPU: {tempStr}   •   Питание: {_lastSpecs.ActivePowerSchemeName} ({_lastSpecs.ProcessorMaxThrottlePercent}%)";
            }
        }

        // =========================================================================
        // РАЗДЕЛ 2: БУСТ CS2 И FACEIT
        // =========================================================================
        private void LoadCs2EditorDefaults()
        {
            string? detected = _cs2ConfigService.DetectCs2CfgDirectory();
            TxtCs2CfgFolderPath.Text = detected ?? @"C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive\game\csgo\cfg";

            _activeAutoexecPreset = _lastSpecs?.NetworkType == "Wi-Fi" ? "wifi_buffer" : "faceit_lan";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset(_activeAutoexecPreset, _lastSpecs, _lastNetwork);
            UpdateSteamLaunchPreview();
            DrawCs2CrosshairPreview();
        }

        private void BtnPresetBestForMyPc_Click(object sender, RoutedEventArgs e)
        {
            _activeAutoexecPreset = "best_for_pc";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildBestForPcAutoexec(_lastSpecs, _lastNetwork);
            string cpuSummary = _lastSpecs?.Cpu ?? "CPU";
            string gpuSummary = _lastSpecs?.Gpu ?? "GPU";
            int hz = _lastSpecs?.ScreenRefreshRateHz > 0 ? _lastSpecs.ScreenRefreshRateHz : 144;
            string netSummary = _lastSpecs?.NetworkType ?? "Ethernet";
            AppendLog($"[autoexec.cfg] Сгенерирован лучший соревновательный конфиг под действующий ПК ({cpuSummary} | {gpuSummary} | {hz} Hz | {netSummary}).");
            MessageBox.Show(
                $"Сгенерирован соревновательный autoexec.cfg под характеристики вашего компьютера:\n\n" +
                $"• Процессор: {cpuSummary}\n" +
                $"• Видеокарта: {gpuSummary}\n" +
                $"• Монитор: {hz} Hz\n" +
                $"• Сеть: {netSummary} (Буфер: {(_lastSpecs?.NetworkType == "Wi-Fi" ? "1 тик" : "0 тиков")})\n\n" +
                $"Конфиг загружен в редактор. Нажмите «💾 Сохранить в game\\csgo\\cfg\\», чтобы применить его с автоматическим бэкапом предыдущего файла.",
                "Лучший конфиг под ваш ПК",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void BtnPresetMaxFps_Click(object sender, RoutedEventArgs e)
        {
            _activeAutoexecPreset = "max_fps";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset(_activeAutoexecPreset, _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран пресет «Макс. FPS (без лимита кадров, fps_max 0)». Параметры запуска: -console -nojoy +exec autoexec.cfg +fps_max 0.");
            MessageBox.Show(
                "Загружен безопасный пресет «Макс. FPS (без лимита кадров)»:\n\n" +
                "• fps_max 0 (снято искусственное ограничение кадров — максимум возможностей вашего ПК)\n" +
                "• fps_max_ui ограничен для защиты от перегрева в меню\n" +
                "• Стабильные параметры Source 2 без вылетов (без -high и -threads)\n\n" +
                "Важно: в реальном матче Source 2 даже на мощном i9 KF стабильные 1000 FPS недостижимы на максимальной графике — итоговый FPS зависит от разрешения, видеокарты и карты. Для максимального FPS используйте 1280×960, MSAA Выкл и AO Выкл.",
                "Пресет Макс. FPS",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void BtnPresetLowEndPc_Click(object sender, RoutedEventArgs e)
        {
            _activeAutoexecPreset = "low_end_pc";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset(_activeAutoexecPreset, _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран облегчённый пресет «Слабый ПК (i5 5-го поколения)»: 1024x768, текстуры 512, fps_max 120, snd_mixahead 0.05.");
            MessageBox.Show(
                "Загружен облегчённый конфиг для слабого ПК (например, Intel Core i5 5-го поколения):\n\n" +
                "• fps_max 120 (ровный фреймтайм без 100% упора CPU и перегрева)\n" +
                "• fps_max_ui 45 (лёгкое меню)\n" +
                "• Буфер звука snd_mixahead 0.05 (без треска и заиканий на 2–4 ядрах)\n" +
                "• Рекомендуемая графика: 1024×768, MSAA/тени/AO Выкл, текстуры 512\n\n" +
                "Чтобы сразу применить и запустить CS2, нажмите кнопку «🪶 Запуск CS2 для слабого ПК (i5 5-го пок.)».",
                "Пресет для слабого ПК",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void BtnPresetFaceitLan_Click(object sender, RoutedEventArgs e)
        {
            _activeAutoexecPreset = "faceit_lan";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset(_activeAutoexecPreset, _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран пресет «FACEIT / LAN».");
        }

        private void BtnPresetWifiBuffer_Click(object sender, RoutedEventArgs e)
        {
            _activeAutoexecPreset = "wifi_buffer";
            TxtAutoexecEditor.Text = _cs2ConfigService.BuildAutoexecPreset(_activeAutoexecPreset, _lastSpecs, _lastNetwork);
            AppendLog("[autoexec.cfg] Выбран пресет «Wi-Fi с буфером тиков».");
        }

        private void BtnProCrosshair_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string proKey) return;
            _selectedProCrosshairKey = proKey;
            TxtAutoexecEditor.Text = _cs2ConfigService.AppendProCrosshairToAutoexec(TxtAutoexecEditor.Text, proKey);
            var preset = Cs2ConfigService.GetProCrosshairPresets().FirstOrDefault(p => p.Key.Equals(proKey, StringComparison.OrdinalIgnoreCase));
            string label = preset?.PlayerName ?? proKey;
            TxtSelectedCrosshairNote.Text = preset != null
                ? $"✓ Загружен полный конфиг {label}: {preset.DpiSensNote} · Видео: {preset.ResolutionNote} (прицел, sens, viewmodel, радар, звук)"
                : $"✓ Вставлен конфиг {label} в autoexec.cfg";
            AppendLog($"[autoexec.cfg] Загружен полный конфиг про-игрока {label} ({preset?.DpiSensNote}).");
        }

        private void BtnApplyProVideo_Click(object sender, RoutedEventArgs e)
        {
            string proKey = string.IsNullOrWhiteSpace(_selectedProCrosshairKey) ? "monesy" : _selectedProCrosshairKey;
            var preset = Cs2ConfigService.GetProCrosshairPresets().FirstOrDefault(p => p.Key.Equals(proKey, StringComparison.OrdinalIgnoreCase))
                         ?? Cs2ConfigService.GetProCrosshairPresets()[0];

            string? localCfgDir = _cs2ConfigService.DetectActiveSteamUserLocalCfgDirectory();
            if (string.IsNullOrWhiteSpace(localCfgDir))
            {
                MessageBox.Show(
                    $"Не найдена папка userdata\\<ID>\\730\\local\\cfg Steam.\nЗапустите CS2 хотя бы один раз или убедитесь, что Steam установлен.",
                    "Видео-конфиг ПРО",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                string videoContent = _cs2ConfigService.BuildProVideoTxt(preset.Key, _lastSpecs);
                string savedPath = _cs2ConfigService.SaveCs2VideoWithBackup(localCfgDir, videoContent);
                AppendLog($"[cs2_video.txt] Применены видео-настройки {preset.PlayerName} ({preset.ResolutionNote}) с бэкапом: {savedPath}");
                MessageBox.Show(
                    $"Видео-настройки про-игрока {preset.PlayerName} применены:\n• Разрешение: {preset.ResolutionNote}\n• Reflex Low Latency: On (MSAA 2x, AO Off)\n• Файл: {savedPath}\n\nПрежний cs2_video.txt сохранён в бэкап (кнопка «Вернуть бэкап»).",
                    "Видео ПРО применено",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка записи cs2_video.txt:\n{ex.Message}", "Видео-конфиг ПРО", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnInsertCommunityBinds_Click(object sender, RoutedEventArgs e)
        {
            TxtAutoexecEditor.Text = _cs2ConfigService.AppendCommunityBindsToAutoexec(TxtAutoexecEditor.Text);
            TxtSelectedCrosshairNote.Text = "✓ Добавлены бинды PINPAL / Vektor010 / ndunnett: V = клатч-чат, H = смена руки, C = зум радара, snd_mixahead 0.025";
            AppendLog("[autoexec.cfg] Добавлены бинды сообщества (PINPAL/Vektor010/ndunnett: клатч, switchhands, зум радара).");
        }

        private void BtnSavePracCfg_Click(object sender, RoutedEventArgs e)
        {
            string? cfgDir = !string.IsNullOrWhiteSpace(TxtCs2CfgFolderPath.Text)
                ? TxtCs2CfgFolderPath.Text.Trim()
                : _cs2ConfigService.DetectCs2CfgDirectory();

            if (string.IsNullOrWhiteSpace(cfgDir))
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Сохранить prac.cfg (тренировка гранат CS2)",
                    Filter = "CS2 Config (*.cfg)|*.cfg",
                    FileName = "prac.cfg"
                };
                if (dlg.ShowDialog() != true) return;
                File.WriteAllText(dlg.FileName, _cs2ConfigService.BuildCs2PracCfg(), new UTF8Encoding(false));
                AppendLog($"[CS2 Prac] Файл prac.cfg сохранён: {dlg.FileName}");
                MessageBox.Show($"Файл prac.cfg сохранён:\n{dlg.FileName}\n\nВ CS2 откройте консоль и введите: exec prac", "prac.cfg сохранён", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string path = _cs2ConfigService.SavePracCfg(cfgDir);
            AppendLog($"[CS2 Prac] Тренировочный конфиг гранат записан: {path}");
            MessageBox.Show($"Тренировочный конфиг гранат записан:\n{path}\n\nКлавиша T = повтор последней гранаты, N = noclip.\nВ консоли CS2 на тренировочной карте введите: exec prac", "prac.cfg готов", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnExportNvidiaNip_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Сохранить профиль CS2 для NVIDIA Profile Inspector (.nip)",
                Filter = "NVIDIA Profile (*.nip)|*.nip",
                FileName = "CS2_BoostLab.nip"
            };
            if (dlg.ShowDialog() != true) return;

            File.WriteAllText(dlg.FileName, _cs2ConfigService.BuildNvidiaProfileInspectorCs2Nip(), new UTF8Encoding(false));
            AppendLog($"[NVIDIA Profile Inspector] Профиль CS2_BoostLab.nip сохранён: {dlg.FileName}");
            if (MessageBox.Show(
                $"Профиль для cs2.exe сохранён:\n{dlg.FileName}\n\nОткрыть официальную страницу Orbmu2k/nvidiaProfileInspector на GitHub?",
                "Профиль NVIDIA (.nip)",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/Orbmu2k/nvidiaProfileInspector/releases/latest") { UseShellExecute = true }); } catch { }
            }
        }

        private void BtnExportCs2Profile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Экспорт профиля CS2 (ПК / Ноутбук)",
                Filter = "JSON профиль (*.json)|*.json",
                FileName = $"CS2_Profile_{(_lastSpecs?.IsLaptop == true ? "Laptop" : "Desktop")}.json"
            };
            if (dlg.ShowDialog() != true) return;

            var profile = new Cs2ConfigService.Cs2PortableProfile
            {
                SourceDeviceMode = _lastSpecs?.DeviceModeLabel ?? "Windows PC",
                AutoexecPreset = _activeAutoexecPreset,
                ProCrosshairKey = _selectedProCrosshairKey,
                SteamLaunchOptions = TxtSteamLaunchPreview.Text.Trim(),
                AutoexecContent = TxtAutoexecEditor.Text
            };

            string json = _cs2ConfigService.ExportProfileToJson(profile);
            File.WriteAllText(dlg.FileName, json, System.Text.Encoding.UTF8);
            AppendLog($"[Профиль CS2] Экспортирован переносимый профиль: {dlg.FileName}");
            MessageBox.Show($"Профиль CS2 успешно сохранён:\n{dlg.FileName}\n\nВы можете перенести этот файл между стационарным ПК и ноутбуком.",
                "Экспорт профиля", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnImportCs2Profile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Импорт профиля CS2 (.json)",
                Filter = "JSON профиль (*.json)|*.json"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                string json = File.ReadAllText(dlg.FileName, System.Text.Encoding.UTF8);
                var profile = _cs2ConfigService.ImportProfileFromJson(json);
                if (profile == null || string.IsNullOrWhiteSpace(profile.AutoexecContent))
                {
                    MessageBox.Show("Файл не содержит корректного профиля CS2.", "Импорт профиля", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                TxtAutoexecEditor.Text = profile.AutoexecContent;
                _activeAutoexecPreset = string.IsNullOrWhiteSpace(profile.AutoexecPreset) ? "custom" : profile.AutoexecPreset;
                _selectedProCrosshairKey = profile.ProCrosshairKey ?? "";

                _isSyncingUi = true;
                string safeOpts = profile.SteamLaunchOptions ?? "";
                if (ChkLaunchConsole != null) ChkLaunchConsole.IsChecked = safeOpts.Contains("-console", StringComparison.OrdinalIgnoreCase);
                if (ChkLaunchNojoy != null) ChkLaunchNojoy.IsChecked = safeOpts.Contains("-nojoy", StringComparison.OrdinalIgnoreCase);
                if (ChkLaunchExecAutoexec != null) ChkLaunchExecAutoexec.IsChecked = safeOpts.Contains("+exec autoexec.cfg", StringComparison.OrdinalIgnoreCase);
                _isSyncingUi = false;
                UpdateSteamLaunchPreview();

                AppendLog($"[Профиль CS2] Импортирован профиль ({profile.SourceDeviceMode}, от {profile.ExportedAtLocal}).");
                MessageBox.Show(
                    $"Профиль загружен (источник: {profile.SourceDeviceMode}, {profile.ExportedAtLocal}).\n\nНажмите «Сохранить в game\\csgo\\cfg\\» и «Записать в Steam», чтобы применить его на этом устройстве.",
                    "Импорт завершён", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка чтения профиля:\n{ex.Message}", "Импорт профиля", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CrosshairPreviewBgBorder_Click(object sender, MouseButtonEventArgs e)
        {
            _crosshairLightBg = !_crosshairLightBg;
            if (CrosshairPreviewBgBorder != null)
            {
                CrosshairPreviewBgBorder.Background = new SolidColorBrush(_crosshairLightBg
                    ? Color.FromRgb(0xC8, 0xB8, 0x9A)
                    : Color.FromRgb(0x11, 0x18, 0x27));
            }
        }

        private void TxtAutoexecEditor_TextChanged(object sender, TextChangedEventArgs e)
        {
            DrawCs2CrosshairPreview();
        }

        private void DrawCs2CrosshairPreview()
        {
            if (Cs2CrosshairPreviewCanvas == null || TxtAutoexecEditor == null) return;
            string text = TxtAutoexecEditor.Text ?? "";

            static double ParseCmd(string src, string name, double fallback)
            {
                var m = System.Text.RegularExpressions.Regex.Match(
                    src,
                    $@"(?:^|[\r\n;])\s*{name}\s+""?(-?\d+(?:\.\d+)?)""?",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v))
                    return v;
                return fallback;
            }

            double size = ParseCmd(text, "cl_crosshairsize", 2.0);
            double thickness = ParseCmd(text, "cl_crosshairthickness", 1.0);
            double gap = ParseCmd(text, "cl_crosshairgap", -2.0);
            bool dot = ParseCmd(text, "cl_crosshairdot", 0) >= 1;
            bool outline = ParseCmd(text, "cl_crosshair_drawoutline", 0) >= 1;
            bool tStyle = ParseCmd(text, "cl_crosshair_t", 0) >= 1;
            int colorId = (int)Math.Round(ParseCmd(text, "cl_crosshaircolor", 1));
            int r = Math.Clamp((int)Math.Round(ParseCmd(text, "cl_crosshaircolor_r", 0)), 0, 255);
            int g = Math.Clamp((int)Math.Round(ParseCmd(text, "cl_crosshaircolor_g", 255)), 0, 255);
            int b = Math.Clamp((int)Math.Round(ParseCmd(text, "cl_crosshaircolor_b", 135)), 0, 255);

            Color chColor = colorId switch
            {
                0 => Color.FromRgb(255, 68, 68),
                1 => Color.FromRgb(52, 211, 153),
                2 => Color.FromRgb(250, 204, 21),
                3 => Color.FromRgb(96, 165, 250),
                4 => Color.FromRgb(34, 211, 238),
                _ => Color.FromRgb((byte)r, (byte)g, (byte)b)
            };

            var fillBrush = new SolidColorBrush(chColor);
            var outBrush = outline ? Brushes.Black : Brushes.Transparent;

            Cs2CrosshairPreviewCanvas.Children.Clear();
            double cx = 27.0;
            double cy = 27.0;
            double len = Math.Clamp(size * 2.6, 2.0, 15.0);
            double th = Math.Clamp(thickness * 1.6, 1.0, 4.5);
            double gapPx = Math.Clamp((gap + 5.0) * 0.9, 0.0, 10.0);

            void AddRect(double x, double y, double w, double h)
            {
                var rect = new Rectangle
                {
                    Width = w,
                    Height = h,
                    Fill = fillBrush,
                    Stroke = outBrush,
                    StrokeThickness = outline ? 0.6 : 0
                };
                Canvas.SetLeft(rect, x);
                Canvas.SetTop(rect, y);
                Cs2CrosshairPreviewCanvas.Children.Add(rect);
            }

            AddRect(cx + gapPx, cy - th / 2.0, len, th);
            AddRect(cx - gapPx - len, cy - th / 2.0, len, th);
            AddRect(cx - th / 2.0, cy + gapPx, th, len);
            if (!tStyle)
            {
                AddRect(cx - th / 2.0, cy - gapPx - len, th, len);
            }
            if (dot)
            {
                AddRect(cx - th / 2.0, cy - th / 2.0, th, th);
            }

            if (TxtCrosshairPreviewSpec != null)
            {
                TxtCrosshairPreviewSpec.Text = $"size {size:0.#} · gap {gap:0.#} · th {thickness:0.#} · dot {(dot ? 1 : 0)} · out {(outline ? 1 : 0)}";
            }
        }

        private void BtnCleanLegacyAutoexec_Click(object sender, RoutedEventArgs e)
        {
            var (cleaned, removed) = _cs2ConfigService.CleanLegacyCsgoAutoexec(TxtAutoexecEditor.Text);
            TxtAutoexecEditor.Text = cleaned;
            if (removed.Count > 0)
            {
                string summary = string.Join(", ", removed.Take(6)) + (removed.Count > 6 ? "..." : "");
                AppendLog($"[Autoexec Cleaner] Удалено устаревших команд CS:GO ({removed.Count}): {summary}");
                MessageBox.Show(
                    $"Удалено устаревших команд CS:GO: {removed.Count}\n({summary})\n\nКонфиг в редакторе очищен под Source 2. Нажмите «Сохранить в game\\csgo\\cfg\\» для записи.",
                    "Очистка старых команд CS:GO",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                AppendLog("[Autoexec Cleaner] Устаревших команд CS:GO не найдено.");
                MessageBox.Show(
                    "Устаревших команд CS:GO (cl_interp, cl_updaterate, r_dynamic и т.д.) не найдено — ваш конфиг полностью актуален для CS2.",
                    "Очистка старых команд CS:GO",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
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
                _roadmapAutoexecSaved = true;
                RefreshRoadmapUi();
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
            if (!IsLoaded || _isSyncingUi) return;
            UpdateSteamLaunchPreview();
        }

        private void SteamLaunchCombo_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _isSyncingUi) return;
            UpdateSteamLaunchPreview();
        }

        private void UpdateSteamLaunchPreview()
        {
            int fpsCap = 0;
            if (CmbLaunchFpsMax?.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out int parsed))
            {
                fpsCap = parsed;
            }
            string built = Cs2ConfigService.BuildSafeSteamLaunchOptions(
                ChkLaunchConsole?.IsChecked == true,
                ChkLaunchNojoy?.IsChecked == true,
                ChkLaunchExecAutoexec?.IsChecked == true,
                fpsCap);
            if (TxtSteamLaunchPreview != null) TxtSteamLaunchPreview.Text = built;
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
            string opts = Cs2ConfigService.SanitizeLaunchOptions(TxtSteamLaunchPreview.Text.Trim());
            var (updated, logs) = new AdaptiveProfileService().ApplyCs2LaunchOptionsToSteam(opts);
            foreach (var l in logs) AppendLog(l);
            _roadmapSteamLaunchApplied = true;
            RefreshRoadmapUi();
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
            SetButtonText(BtnBoostCs2Direct, "⏳ Сканирование железа и настройка CS2...");

            try
            {
                var (logs, shield) = await Task.Run(() =>
                {
                    var list = new List<string>();
                    list.Add("ℹ Ваши файлы autoexec.cfg, cs2_video.txt и параметры запуска не изменялись (автоперезапись конфигов отключена).");

                    // 0. Anti-Crash Shield (оверлеи RTSS/Discord/NVIDIA Overlay + файл подкачки)
                    var crashReport = _optService.RunPreMatchCrashShield();
                    foreach (var w in crashReport.Warnings) list.Add($"[Anti-Crash Shield] {w}");

                    // 1. Буст cs2.exe GPU (GpuPreference=2 + очистка конфликтных IFEO/AppCompatFlags без рискованных твиков)
                    var (_, _, boostLogs) = _optService.BoostCs2ExeDirect();
                    list.AddRange(boostLogs);

                    // 2. Питание и MMCSS (Standby RAM намеренно НЕ сбрасываем перед запуском CS2, чтобы не тормозить холодный старт с диска)
                    bool isLaptop = _lastSpecs?.IsLaptop == true || _lastSpecs?.HasBattery == true;
                    _optService.ApplyPowerPlanAndUnparkCores(isLaptop, capLaptop99: false);
                    _optService.ApplyMMCSSAndMouseTweaks();
                    list.Add("✓ Питание на максимуме, парковка ядер Off, файловый кэш ОЗУ сохранён для быстрого старта CS2.");

                    if (_autoBoostService.PinCs2ToPerformanceCores)
                    {
                        var (_, pinMsg) = _autoBoostService.PinCs2ToPerformanceCoresNow();
                        list.Add($"[P-Cores] {pinMsg}");
                    }

                    return (list, crashReport);
                });

                foreach (var l in logs) AppendLog(l);
                _changeLedgerService.RecordChange(
                    "cs2",
                    "Буст CS2 (GPU High-Perf + Anti-Crash)",
                    "Сток / не проверено",
                    "GpuPreference=2, Anti-Crash пройден (конфиги сохранены)");
                RefreshChangeLedgerUi();
                RefreshRoadmapUi();

                if (shield.HasCriticalHazard)
                {
                    var cont = MessageBox.Show(
                        "⚠ Anti-Crash Shield обнаружил потенциальный риск вылета или фризов CS2:\n\n• " +
                        string.Join("\n• ", shield.Warnings) +
                        "\n\nВсё равно запустить Counter-Strike 2 сейчас?",
                        "Anti-Crash Shield перед матчем",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (cont != MessageBoxResult.Yes)
                    {
                        return;
                    }
                }

                SetButtonText(BtnBoostCs2Direct, "✓ Запуск Counter-Strike 2...");
                _optService.LaunchSteamAppNonElevated("730", msg => AppendLog($"[Smart Auto-Boost] {msg}"));

                // Обновляем телеметрию в фоне уже после передачи запуска в Steam
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var fresh = await _diagService.GetHardwareSpecsAsync();
                        Dispatcher.Invoke(() =>
                        {
                            _lastSpecs = fresh;
                            ApplySpecsToUi(fresh);
                        });
                    }
                    catch { }
                });
            }
            catch (Exception ex)
            {
                AppendLog($"[CS2 Auto-Boost] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка авто-буста CS2: {ex.Message}", "CS2 Auto-Boost", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnBoostCs2Direct.IsEnabled = true;
                SetButtonText(BtnBoostCs2Direct, "🎯 БУСТ CS2 + ЗАПУСК");
            }
        }

        private async void BtnLaunchLowEndPc_Click(object sender, RoutedEventArgs e)
        {
            var answer = MessageBox.Show(
                "Режим запуска CS2 для слабого ПК (уровня Intel Core i5 5-го поколения):\n\n" +
                "• Облегчённый autoexec.cfg (fps_max 120, fps_max_ui 45, snd_mixahead 0.05, без трассеров)\n" +
                "• Лёгкий cs2_video.txt (1024×768, тени/MSAA/AO Выкл, текстуры 512, Reflex Вкл)\n" +
                "• Безопасная привязка GPU без рискованных твиков реестра\n\n" +
                "Сохранить эти лёгкие конфиги (с автоматическим бэкапом прежних) перед запуском?\n\n" +
                "Да — сохранить с бэкапом и запустить CS2\n" +
                "Нет — НЕ менять мои файлы, только запустить с лёгким профилем\n" +
                "Отмена — выйти",
                "Запуск CS2 для слабого ПК",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (answer == MessageBoxResult.Cancel) return;

            BtnLaunchLowEndPc.IsEnabled = false;
            SetButtonText(BtnLaunchLowEndPc, "⏳ Подготовка лёгкого режима CS2...");
            try
            {
                _activeAutoexecPreset = "low_end_pc";
                string lowAutoexec = _cs2ConfigService.BuildAutoexecPreset("low_end_pc", _lastSpecs, _lastNetwork);
                string lowVideo = _cs2ConfigService.BuildCs2VideoTxt(_lastSpecs, modeOverride: "low_end_pc");
                TxtAutoexecEditor.Text = lowAutoexec;

                var logs = await Task.Run(() =>
                {
                    var list = new List<string>();
                    if (answer == MessageBoxResult.Yes)
                    {
                        string? cfgDir = _cs2ConfigService.DetectCs2CfgDirectory();
                        if (!string.IsNullOrWhiteSpace(cfgDir))
                        {
                            _cs2ConfigService.SaveAutoexecWithBackup(cfgDir, lowAutoexec);
                            list.Add($"✓ Сохранён лёгкий autoexec.cfg (с бэкапом): {cfgDir}");
                        }
                        else
                        {
                            list.Add("ℹ Папка game\\csgo\\cfg не найдена автоматически — авто-запись autoexec.cfg пропущена.");
                        }

                        string? localCfgDir = _cs2ConfigService.DetectActiveSteamUserLocalCfgDirectory();
                        if (!string.IsNullOrWhiteSpace(localCfgDir))
                        {
                            _cs2ConfigService.SaveCs2VideoWithBackup(localCfgDir, lowVideo);
                            list.Add($"✓ Сохранён лёгкий cs2_video.txt (1024×768, с бэкапом): {localCfgDir}");
                        }
                        else
                        {
                            list.Add("ℹ Папка userdata\\730\\local\\cfg не найдена — авто-запись cs2_video.txt пропущена.");
                        }
                    }
                    else
                    {
                        list.Add("ℹ Ваши файлы конфигов не изменялись. Лёгкий пресет загружен только в редактор.");
                    }

                    var (_, _, boostLogs) = _optService.BoostCs2ExeDirect();
                    list.AddRange(boostLogs);

                    bool isLaptop = _lastSpecs?.IsLaptop == true || _lastSpecs?.HasBattery == true;
                    _optService.ApplyPowerPlanAndUnparkCores(isLaptop, capLaptop99: true);
                    list.Add("✓ Выбран безопасный режим питания с защитой от перегрева и сброса частот.");
                    return list;
                });

                foreach (var l in logs) AppendLog(l);
                SetButtonText(BtnLaunchLowEndPc, "✓ Запуск CS2 (слабый ПК)...");
                _optService.LaunchSteamAppNonElevated("730", msg => AppendLog($"[Low-End Launch] {msg}"));
            }
            catch (Exception ex)
            {
                AppendLog($"[Low-End Launch] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка запуска в режиме слабого ПК: {ex.Message}", "CS2 Слабый ПК", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnLaunchLowEndPc.IsEnabled = true;
                SetButtonText(BtnLaunchLowEndPc, "🪶 Слабый ПК (i5 5-го пок.)");
            }
        }

        private async void BtnCleanSteamCache_Click(object sender, RoutedEventArgs e)
        {
            BtnCleanSteamCache.IsEnabled = false;
            BtnBoostCs2Direct.IsEnabled = false;
            SetButtonText(BtnCleanSteamCache, "⏳ Очистка Steam...");
            TxtCs2BoostStatus.Text = "Выполняется штатное закрытие Steam (-shutdown) и очистка веб-кэша (шейдеры и userdata сохраняются)...";
            AppendLog("[Steam Cache] Запуск безопасной очистки кэша Steam (без удаления shadercache и userdata)...");

            try
            {
                var (success, message) = await _optService.CleanSteamWebCacheSafelyAsync(msg => Dispatcher.Invoke(() => AppendLog(msg)));
                TxtCs2BoostStatus.Text = success
                    ? "✓ Кэш браузера Steam очищен (шейдеры и userdata сохранены). Можно запускать CS2!"
                    : "⚠ Очистка кэша Steam прервана — закройте Steam вручную и повторите.";

                MessageBox.Show(
                    message,
                    "Очистка кэша Steam",
                    MessageBoxButton.OK,
                    success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppendLog($"[Steam Cache] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка очистки кэша Steam: {ex.Message}", "Очистка кэша Steam", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnCleanSteamCache.IsEnabled = true;
                BtnBoostCs2Direct.IsEnabled = true;
                SetButtonText(BtnCleanSteamCache, "🧹 Очистить кэш Steam");
            }
        }

        private async void BtnRebuildShaderCache_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                "Очистить кэш шейдеров DX11 / NVIDIA DXCache / AMD DxCache и кэш Steam 730?\n\n" +
                "• Используйте только если CS2 лагает или вылетает при загрузке карты.\n" +
                "• Убедитесь, что CS2 сейчас полностью закрыта.\n" +
                "• После очистки первый заход на каждую карту займёт 20–40 секунд (компиляция свежих шейдеров).",
                "Пересборка кэша шейдеров DX11/GPU",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            if (BtnRebuildShaderCache != null) BtnRebuildShaderCache.IsEnabled = false;
            try
            {
                var (ok, _, _, message) = await _optService.RebuildGpuShaderCachesAsync(msg => Dispatcher.Invoke(() => AppendLog(msg)));
                TxtCs2BoostStatus.Text = message;
                MessageBox.Show(message, "Кэш шейдеров GPU", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppendLog($"[Shader Cache] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка очистки кэша шейдеров: {ex.Message}", "Кэш шейдеров GPU", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (BtnRebuildShaderCache != null) BtnRebuildShaderCache.IsEnabled = true;
            }
        }

        private async void BtnRepairSteam_Click(object sender, RoutedEventArgs e)
        {
            BtnRepairSteam.IsEnabled = false;
            BtnCleanSteamCache.IsEnabled = false;
            BtnBoostCs2Direct.IsEnabled = false;
            SetButtonText(BtnRepairSteam, "⏳ Сброс зависшего Steam...");
            TxtCs2BoostStatus.Text = "Закрытие зависших процессов Steam, очистка htmlcache/IFEO/AppCompat, сброс DNS на Auto DHCP и запуск Steam...";
            AppendLog("[Steam Rescue] Запуск аварийного сброса и запуска Steam...");

            try
            {
                var (success, message) = await _optService.RepairAndLaunchSteamAsync(
                    msg => Dispatcher.Invoke(() => AppendLog(msg)),
                    launchCs2After: false,
                    resetDnsIfBroken: true);

                TxtCs2BoostStatus.Text = success
                    ? "✓ Steam успешно перезапущен (-no-cef-sandbox; игры и userdata сохранены)."
                    : "⚠ Проверьте статус Steam в сообщении и журнале.";

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var fresh = await _diagService.GetHardwareSpecsAsync();
                        Dispatcher.Invoke(() =>
                        {
                            _lastSpecs = fresh;
                            ApplySpecsToUi(fresh);
                            UpdateReadinessDisplay();
                        });
                    }
                    catch { }
                });

                MessageBox.Show(
                    message,
                    "Сброс и запуск Steam",
                    MessageBoxButton.OK,
                    success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppendLog($"[Steam Rescue] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка восстановления Steam: {ex.Message}", "Сброс и запуск Steam", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnRepairSteam.IsEnabled = true;
                BtnCleanSteamCache.IsEnabled = true;
                BtnBoostCs2Direct.IsEnabled = true;
                SetButtonText(BtnRepairSteam, "🛠 Завис Steam? Сбросить и запустить");
            }
        }

        private async void BtnRepairCs2Stability_Click(object sender, RoutedEventArgs e)
        {
            var verifyChoice = MessageBox.Show(
                "Будут откатаны рискованные системные твики (HAGS, SystemResponsiveness, Win32PrioritySeparation, PROCTHROTTLEMIN, IFEO, AppCompat, TCPNoDelay, QoS), возвращены резервные конфиги CS2 и сброшены приоритеты процессов на Normal.\n\n" +
                "Запустить после этого проверку целостности файлов CS2 в Steam (steam://validate/730)?",
                "Починить вылеты и долгий запуск CS2",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (verifyChoice == MessageBoxResult.Cancel) return;
            bool verifyFiles = verifyChoice == MessageBoxResult.Yes;

            BtnRepairCs2Stability.IsEnabled = false;
            BtnRepairSteam.IsEnabled = false;
            BtnCleanSteamCache.IsEnabled = false;
            BtnBoostCs2Direct.IsEnabled = false;
            SetButtonText(BtnRepairCs2Stability, "⏳ Восстановление CS2...");
            TxtCs2BoostStatus.Text = "Откат рискованных твиков, возврат конфигов и стабилизация CS2...";

            try
            {
                var (ok, message) = await _optService.RepairCs2StabilityAsync(
                    msg => Dispatcher.Invoke(() => AppendLog(msg)),
                    verifyGameFilesInSteam: verifyFiles);

                TxtCs2BoostStatus.Text = ok
                    ? "✓ Стабильные параметры Windows восстановлены. Перезагрузите ПК 1 раз."
                    : "⚠ Проверьте журнал восстановления CS2.";

                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();

                MessageBox.Show(
                    message,
                    "Восстановление CS2 завершено",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"[CS2 Repair] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка восстановления CS2: {ex.Message}", "Восстановление CS2", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnRepairCs2Stability.IsEnabled = true;
                BtnRepairSteam.IsEnabled = true;
                BtnCleanSteamCache.IsEnabled = true;
                BtnBoostCs2Direct.IsEnabled = true;
                SetButtonText(BtnRepairCs2Stability, "🩺 Починить вылеты / долгий старт");
            }
        }

        private void BtnRestoreCs2Backup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var logs = _cs2ConfigService.RestoreAllConfigBackups();
                if (logs.Count > 0)
                {
                    foreach (var l in logs) AppendLog(l);
                    LoadCs2EditorDefaults();
                    MessageBox.Show(string.Join("\n", logs), "Восстановление конфига", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Резервные копии autoexec.cfg и cs2_video.txt ещё не создавались.", "Восстановление бэкапа", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка восстановления: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
                RecordCurrentMetricsSnapshot("Замер сети");
            }

            BtnRetestNetwork.IsEnabled = true;
            BtnMeasureBefore.IsEnabled = true;
        }

        private async void BtnRunBufferbloatTest_Click(object sender, RoutedEventArgs e)
        {
            if (BtnRunBufferbloatTest != null) BtnRunBufferbloatTest.IsEnabled = false;
            if (TxtBufferbloatSummary != null) TxtBufferbloatSummary.Text = "⏳ Замер пинга в покое, под нагрузкой канала и проверка реле Valve SDR...";
            AppendLog("[Bufferbloat & SDR] Запуск нагрузочного теста канала и замера EU реле Valve SDR...");

            try
            {
                var res = await _jitterService.RunBufferbloatAndSdrRelayTestAsync();
                _lastBufferbloat = res;

                if (TxtBufferbloatSummary != null)
                {
                    TxtBufferbloatSummary.Text =
                        $"Оценка {res.Grade} | Простой {res.IdlePingMs:F1} ms → Нагрузка {res.LoadedPingMs:F1} ms (+{res.DeltaMs:F1} ms) | Реком. mm_dedicated_search_maxping {res.RecommendedMaxPing}";
                }
                if (TxtValveRelaysSummary != null)
                {
                    TxtValveRelaysSummary.Text = string.Join(
                        "   |   ",
                        res.Relays.Select(r => $"{r.RegionName}: {(r.PingMs.HasValue ? $"{r.PingMs.Value:F0} ms" : "timeout")}"));
                }
                AppendLog($"[Bufferbloat & SDR] {res.Summary}");
                RecordCurrentMetricsSnapshot($"Bufferbloat {res.Grade}");
            }
            catch (Exception ex)
            {
                AppendLog($"[Bufferbloat & SDR] Ошибка: {ex.Message}");
                if (TxtBufferbloatSummary != null) TxtBufferbloatSummary.Text = $"Ошибка теста: {ex.Message}";
            }
            finally
            {
                if (BtnRunBufferbloatTest != null) BtnRunBufferbloatTest.IsEnabled = true;
            }
        }

        private void BtnClearMetricsHistory_Click(object sender, RoutedEventArgs e)
        {
            _metricsHistoryService.ClearHistory();
            RefreshMetricsHistoryUi();
            AppendLog("[История замеров] Локальная история снимков «До / После» очищена.");
        }

        private void RefreshMetricsHistoryUi()
        {
            if (TxtMetricsHistorySummary == null) return;
            TxtMetricsHistorySummary.Text = _metricsHistoryService.FormatCompactSummary(6);
        }

        private async void BtnRunMtrRoute_Click(object sender, RoutedEventArgs e)
        {
            string regionKey = (CmbMtrRegion?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "frankfurt";
            if (BtnRunMtrRoute != null) BtnRunMtrRoute.IsEnabled = false;
            if (TxtMtrVerdict != null) TxtMtrVerdict.Text = $"⏳ Трассировка узлов до Valve SDR ({regionKey})...";
            if (TxtMtrHopsSummary != null) TxtMtrHopsSummary.Text = "";
            AppendLog($"[MTR] Запуск пошаговой трассировки (TTL 1..14) до {regionKey}...");

            try
            {
                var report = await _jitterService.RunMtrToValveRelayAsync(regionKey);
                if (TxtMtrVerdict != null) TxtMtrVerdict.Text = report.Verdict;
                if (TxtMtrHopsSummary != null)
                {
                    TxtMtrHopsSummary.Text = string.Join(
                        Environment.NewLine,
                        report.Hops.Select(h =>
                            $"#{h.Hop,2}  {h.Host,-16}  потери {h.LossPercent,3:F0}%   avg {(h.AvgMs.HasValue ? $"{h.AvgMs.Value:F1}ms" : "—"),-8}  max {(h.MaxMs.HasValue ? $"{h.MaxMs.Value:F1}ms" : "—")}"));
                }
                AppendLog($"[MTR] {report.Verdict}");
            }
            catch (Exception ex)
            {
                if (TxtMtrVerdict != null) TxtMtrVerdict.Text = $"Ошибка MTR: {ex.Message}";
                AppendLog($"[MTR] Ошибка: {ex.Message}");
            }
            finally
            {
                if (BtnRunMtrRoute != null) BtnRunMtrRoute.IsEnabled = true;
            }
        }

        private void BtnClearChangeLedger_Click(object sender, RoutedEventArgs e)
        {
            _changeLedgerService.Clear();
            RefreshChangeLedgerUi();
            AppendLog("[Журнал изменений] Журнал «Было → Стало» очищен.");
        }

        private void RefreshChangeLedgerUi()
        {
            if (TxtChangeLedgerSummary != null)
            {
                TxtChangeLedgerSummary.Text = _changeLedgerService.FormatCompactSummary(10);
            }
            RefreshSidebarSettingsStatusUi();
        }

        private void RefreshSidebarSettingsStatusUi()
        {
            if (SidebarSettingsStatusExpander == null || TxtSidebarEnabledSummary == null || TxtSidebarChangedHeader == null || TxtSidebarChangedSummary == null)
            {
                return;
            }

            bool isAdmin = SystemOptimizationService.IsRunningAsAdmin();
            bool autoBoost = _autoBoostService.IsEnabled;
            bool antiLag = _autoBoostService.AntiLagGuardEnabled;
            bool pCores = _autoBoostService.PinCs2ToPerformanceCores;
            bool thermal99 = ChkLaptopThermal?.IsChecked == true;
            bool gameDvrOff = ChkDisableGameDvr?.IsChecked == true;

            int enabledCount = (isAdmin ? 1 : 0)
                + (autoBoost ? 1 : 0)
                + (antiLag ? 1 : 0)
                + (pCores ? 1 : 0)
                + (thermal99 ? 1 : 0)
                + (gameDvrOff ? 1 : 0);

            var entries = _changeLedgerService.LoadEntries();
            SidebarSettingsStatusExpander.Header = $"Статус: {enabledCount}/6 вкл · {entries.Count} изм.";

            static string Dot(bool on, string label) => $"{(on ? "●" : "○")} {label}: {(on ? "Вкл" : "Выкл")}";
            TxtSidebarEnabledSummary.Text = string.Join(
                Environment.NewLine,
                $"{(isAdmin ? "●" : "○")} Права Админа: {(isAdmin ? "Да (HKLM OK)" : "Нет (нужен Запуск от адм.)")}",
                Dot(autoBoost, "Авто-буст CS2"),
                Dot(antiLag, "Anti-Lag Guard"),
                Dot(pCores, "P-Cores (CS2)"),
                Dot(thermal99, "Защита CPU 99%"),
                Dot(gameDvrOff, "GameDVR Off"));

            TxtSidebarChangedHeader.Text = $"ИЗМЕНЕНО: {entries.Count}";
            if (entries.Count == 0)
            {
                TxtSidebarChangedSummary.Text = "Пока нет записанных изменений.";
            }
            else
            {
                TxtSidebarChangedSummary.Text = string.Join(
                    Environment.NewLine,
                    entries.AsEnumerable().Reverse().Take(3).Select(e =>
                    {
                        string prefix = e.Reverted ? "↺ " : "";
                        return $"{prefix}{e.Setting}: {e.BeforeValue} → {e.AfterValue} ({e.TimestampLabel})";
                    }));
            }
        }

        private void RecordCurrentMetricsSnapshot(string label, int? scoreOverride = null)
        {
            int score = scoreOverride ?? (_lastSpecs != null ? _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork) : 70);
            _metricsHistoryService.RecordSnapshot(new MetricsHistoryEntry
            {
                Label = label,
                PingMs = _lastNetwork?.SuccessfulProbes > 0 ? Math.Round(_lastNetwork.AvgPing, 1) : 0,
                JitterMs = _lastNetwork?.SuccessfulProbes > 0 ? Math.Round(_lastNetwork.Jitter, 2) : 0,
                BufferbloatDeltaMs = _lastBufferbloat?.DeltaMs,
                BufferbloatGrade = _lastBufferbloat?.Grade ?? "",
                FreeRamGb = _lastSpecs?.RamFreeGb ?? 0,
                ReadinessScore = score,
            });
            RefreshMetricsHistoryUi();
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

            BtnApplyNetworkTweaks.IsEnabled = false;
            SetButtonText(BtnApplyNetworkTweaks, "⏳ Применение сетевых твиков...");

            var logs = await Task.Run(() => _optService.ApplySelectedNetworkTweaks(nagle, nicPower, flush, qos));
            foreach (var l in logs) AppendLog(l);
            _roadmapNetTweaksApplied = true;
            _changeLedgerService.RecordChange(
                "network",
                "Сетевые твики",
                "По умолчанию Windows",
                $"Nagle={(nagle ? "Off" : "—")}, NICPower={(nicPower ? "Off" : "—")}, DSCP46={(qos ? "On" : "Off")}, FlushDNS={(flush ? "Да" : "Нет")}");
            RefreshChangeLedgerUi();

            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();

            BtnApplyNetworkTweaks.IsEnabled = true;
            SetButtonText(BtnApplyNetworkTweaks, "🌐 Применить буст сети в 1 клик");
            MessageBox.Show(
                string.Join("\n", logs),
                "Сеть оптимизирована",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async void BtnFixPremierSdrPing_Click(object sender, RoutedEventArgs e)
        {
            if (BtnFixPremierSdrPing != null) BtnFixPremierSdrPing.IsEnabled = false;
            try
            {
                var (ok, message) = await _optService.RepairPremierSdrPingAsync(msg => Dispatcher.Invoke(() => AppendLog(msg)));
                await RunNetworkTestAsync(saveAsBeforeIfNull: false);
                UpdateReadinessDisplay();
                MessageBox.Show(
                    message,
                    ok ? "Фикс пинга в Premier (SDR) выполнен" : "Premier SDR",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"[Premier SDR Fix] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка фикса Premier SDR: {ex.Message}", "Premier SDR", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (BtnFixPremierSdrPing != null) BtnFixPremierSdrPing.IsEnabled = true;
            }
        }

        private async void BtnEmergencyWinsockReset_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                "Выполнить аварийный сброс сетевого стека Windows (netsh winsock reset)?\n\nИспользуйте эту кнопку только при повреждении сети или ошибках сокетов. После выполнения потребуется перезагрузка ПК.",
                "Аварийный сброс Winsock",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            BtnEmergencyWinsockReset.IsEnabled = false;
            string res = await Task.Run(() => _optService.RunEmergencyWinsockReset());
            AppendLog($"[Network] {res}");
            BtnEmergencyWinsockReset.IsEnabled = true;
            MessageBox.Show(res, "Аварийный сброс сети", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnOptimizeMtuTcp_Click(object sender, RoutedEventArgs e)
        {
            if (BtnOptimizeMtuTcp != null) BtnOptimizeMtuTcp.IsEnabled = false;
            try
            {
                var (ok, message) = await _optService.OptimizeMtuAndTcpAdapterAsync(msg => Dispatcher.Invoke(() => AppendLog(msg)));
                await RunNetworkTestAsync(saveAsBeforeIfNull: false);
                MessageBox.Show(message, ok ? "MTU и TCP-Optimizer применены" : "MTU и адаптер", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"[MTU] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка оптимизации MTU: {ex.Message}", "MTU / TCP", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (BtnOptimizeMtuTcp != null) BtnOptimizeMtuTcp.IsEnabled = true;
            }
        }

        private void BtnOpenDpiBypassTools_Click(object sender, RoutedEventArgs e)
        {
            var choice = MessageBox.Show(
                "Утилиты обхода DPI (без VPN и потери скорости):\n\n" +
                "• bol-van/zapret — стабильность Discord и обход DPI-замедлений\n" +
                "• ValdikSS/GoodbyeDPI — лёгкий фильтр пакетов\n\n" +
                "Да — открыть релизы bol-van/zapret на GitHub\n" +
                "Нет — открыть релизы ValdikSS/GoodbyeDPI на GitHub",
                "Anti-DPI инструменты (GitHub)",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/bol-van/zapret/releases/latest") { UseShellExecute = true }); } catch { }
                AppendLog("[Anti-DPI] Открыт репозиторий bol-van/zapret.");
            }
            else if (choice == MessageBoxResult.No)
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/ValdikSS/GoodbyeDPI/releases/latest") { UseShellExecute = true }); } catch { }
                AppendLog("[Anti-DPI] Открыт репозиторий ValdikSS/GoodbyeDPI.");
            }
        }

        // =========================================================================
        // РАЗДЕЛ 4: ПОЛНАЯ ОПТИМИЗАЦИЯ ПК, ЧИСТЫЙ СТАРТ, %TEMP%, МЫШЬ И ТОЧКА ВОССТАНОВЛЕНИЯ
        // =========================================================================
        private async void BtnPreMatchCleaner_Click(object sender, RoutedEventArgs e)
        {
            await RunPreMatchCleanAsync(showDialog: true);
        }

        private async Task RunPreMatchCleanAsync(bool showDialog)
        {
            BtnPreMatchCleaner.IsEnabled = false;
            BtnPreMatchCleaner.Content = "⏳ Очистка...";
            AppendLog("[Чистый старт] Очистка %TEMP%, Standby RAM и DNS (кэш шейдеров GPU и Steam сохранены)...");

            double freeBefore = _lastSpecs?.RamFreeGb ?? 0;
            var res = await Task.Run(() => _optService.RunPreMatchCleaner());
            _roadmapPreMatchCleaned = true;

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();

            double freeAfter = _lastSpecs.RamFreeGb;
            string heavyWarn = res.RunningHeavyApps.Count > 0
                ? $"⚠ Фоновые программы (могут давать просадки/пинг): {string.Join(", ", res.RunningHeavyApps)}"
                : "✓ Тяжёлые браузеры и торренты не обнаружены.";

            TxtPreMatchStatus.Text = $"✓ %TEMP%: удалено {res.DeletedShaderFiles} (~{res.FreedDiskMb:F1} МБ) • ОЗУ: {freeBefore:F1} → {freeAfter:F1} GB • Шейдеры сохранены • {heavyWarn}";
            AppendLog($"[Чистый старт] %TEMP%: {res.DeletedShaderFiles} (~{res.FreedDiskMb:F1} МБ), ОЗУ свободно: {freeBefore:F1} → {freeAfter:F1} GB. {heavyWarn}");

            BtnPreMatchCleaner.Content = "🧹 Чистый старт";
            BtnPreMatchCleaner.IsEnabled = true;

            if (showDialog)
            {
                MessageBox.Show(
                    $"Чистый старт перед матчем выполнен!\n\n" +
                    $"• Временные файлы (%TEMP%): удалено {res.DeletedShaderFiles} файлов (~{res.FreedDiskMb:F1} МБ)\n" +
                    $"• Кэш шейдеров GPU (DirectX / NVIDIA / AMD) и Steam: СОХРАНЕНЫ (быстрый старт CS2 без вылетов)\n" +
                    $"• Кэш ОЗУ (Standby List): {(res.StandbyRamPurged ? "очищен" : "пропущен (игра уже запущена)")} ({freeBefore:F1} → {freeAfter:F1} GB свободно)\n" +
                    $"• Кэш DNS: сброшен (ipconfig /flushdns)\n\n" +
                    $"{heavyWarn}",
                    "Чистый старт перед матчем",
                    MessageBoxButton.OK,
                    res.RunningHeavyApps.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
        }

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

        private async void BtnApplyPcPowerTools_Click(object sender, RoutedEventArgs e)
        {
            bool globalTimer = ChkPowerToolTimer?.IsChecked == true;
            bool weakPc = ChkPowerToolWeakPc?.IsChecked == true;
            bool msiMode = ChkPowerToolMsiMode?.IsChecked == true;
            if (!globalTimer && !weakPc && !msiMode)
            {
                MessageBox.Show("Отметьте хотя бы один инструмент перед применением.", "Продвинутые инструменты ПК", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (BtnApplyPcPowerTools != null) BtnApplyPcPowerTools.IsEnabled = false;
            try
            {
                var logs = await _optService.ApplyPcPowerToolsAsync(globalTimer, weakPc, msiMode, msg => Dispatcher.Invoke(() => AppendLog(msg)));
                MessageBox.Show(string.Join("\n", logs), "Инструменты ПК применены", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"[PowerTools] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка применения Power-инструментов: {ex.Message}", "Инструменты ПК", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (BtnApplyPcPowerTools != null) BtnApplyPcPowerTools.IsEnabled = true;
            }
        }

        private void BtnOpenFanControl_Click(object sender, RoutedEventArgs e)
        {
            var res = MessageBox.Show(
                "Полезные open-source утилиты с GitHub для этого ПК:\n\n" +
                "• Да — открыть Rem0o/FanControl (кривые вентиляторов CPU/GPU)\n" +
                "• Нет — открыть LibreHardwareMonitor (точные температуры всех датчиков)\n" +
                "• Отмена — открыть valleyofdoom/TimerResolution (утилита 0.5 ms)",
                "Утилиты охлаждения и таймера (GitHub)",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            try
            {
                if (res == MessageBoxResult.Yes)
                    Process.Start(new ProcessStartInfo("https://github.com/Rem0o/FanControl.Releases/releases/latest") { UseShellExecute = true });
                else if (res == MessageBoxResult.No)
                    Process.Start(new ProcessStartInfo("https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/latest") { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo("https://github.com/valleyofdoom/TimerResolution/releases/latest") { UseShellExecute = true });
            }
            catch { }
        }

        private async void BtnCreateRestorePoint_Click(object sender, RoutedEventArgs e)
        {
            if (BtnCreateRestorePoint != null) BtnCreateRestorePoint.IsEnabled = false;
            if (BtnExecuteOptimization != null) BtnExecuteOptimization.IsEnabled = false;

            TxtFullOptStepStatus.Text = "Создание Точки восстановления Windows и бэкапа реестра...";
            AppendLog("[Бэкап] Создание Точки восстановления Windows (Checkpoint-Computer) и резервной копии реестра...");

            var rpResult = await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                return _optService.CreateWindowsRestorePoint();
            });

            AppendLog("  " + rpResult.Message);
            _roadmapRestoreCreated = true;
            TxtFullOptStepStatus.Text = rpResult.Created
                ? "✓ Точка восстановления и бэкап реестра успешно созданы."
                : "ℹ Точка восстановления пропущена, бэкап реестра сохранён в Backups\\restore.reg.";
            RefreshRoadmapUi();

            if (BtnCreateRestorePoint != null) BtnCreateRestorePoint.IsEnabled = true;
            if (BtnExecuteOptimization != null) BtnExecuteOptimization.IsEnabled = true;

            MessageBox.Show(
                rpResult.Message + "\n\nРезервные копии реестра и состояния сохранены в папку C:\\CS2CompReady\\Backups.",
                "Точка восстановления и бэкап",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async void BtnExecuteOptimization_Click(object sender, RoutedEventArgs e)
        {
            if (_lastSpecs == null) return;

            if (BtnCreateRestorePoint != null) BtnCreateRestorePoint.IsEnabled = false;
            if (BtnExecuteOptimization != null) BtnExecuteOptimization.IsEnabled = false;
            BtnRevertSettings.IsEnabled = false;
            BtnSaveAndExit.IsEnabled = false;
            PrgFullOpt.Value = 10;
            TxtFullOptProgressLabel.Text = "10%";

            int scoreBefore = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            bool hasBasicGpu = _lastSpecs.HasBasicMicrosoftAdapter || _lastSpecs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase);

            // Шаг 1: Адаптивное питание, ядра и приоритет
            bool isLaptop = _lastSpecs.IsLaptop;
            bool cap99 = isLaptop && (ChkLaptopThermal.IsChecked == true);
            TxtFullOptStepStatus.Text = isLaptop
                ? "Шаг 1/4: Ноутбук — Высокая производительность, Core Unpark и Win32PrioritySeparation..."
                : "Шаг 1/4: Стационарный ПК — Максимальная производительность, Core Unpark 100% и Win32PrioritySeparation...";
            AppendLog("[Оптимизация 1/4] Настройка схемы питания и процессора...");
            await Task.Run(() => _optService.ApplyPowerPlanAndUnparkCores(isLaptop, cap99));
            PrgFullOpt.Value = 35;
            TxtFullOptProgressLabel.Text = "35%";

            // Шаг 2: Сеть (без DSCP 46 по умолчанию, чтобы не вызывать 1000 мс в Premier SDR)
            TxtFullOptStepStatus.Text = "Шаг 2/4: Отключение алгоритма Нейгла (TCPNoDelay), NetworkThrottlingIndex и энергосбережения NIC...";
            AppendLog("[Оптимизация 2/4] Применение безопасных сетевых твиков (без DSCP 46 для защиты Premier SDR)...");
            await Task.Run(() => _optService.ApplySelectedNetworkTweaks(true, true, true, false));
            PrgFullOpt.Value = 60;
            TxtFullOptProgressLabel.Text = "60%";

            // Шаг 3: Очистка %TEMP%, ОЗУ Standby List и приоритет Steam/Discord
            var runningApps = _optService.GetRunningHeavyUserAppsDetailed();
            var appsToClose = new List<string>();
            if (runningApps.Count > 0)
            {
                var dlg = new BackgroundAppsWindow(runningApps) { Owner = this };
                if (dlg.ShowDialog() == true) appsToClose = dlg.SelectedProcessNamesToClose;
            }
            TxtFullOptStepStatus.Text = "Шаг 3/4: Очистка %TEMP%, Standby List ОЗУ и приоритет игр над Steam/Discord...";
            AppendLog("[Оптимизация 3/4] Очистка ОЗУ, %TEMP% и настройка приоритета Steam/Discord...");
            var cleanRes = await Task.Run(() =>
            {
                _optService.CleanMemoryStandbyList(appsToClose);
                new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false);
                return _optService.QuickCleanTempFolder();
            });
            TxtQuickCleanResult.Text = $"✓ Очищено {cleanRes.DeletedFiles} файлов (~{cleanRes.FreedMb:F1} МБ)";
            PrgFullOpt.Value = 85;
            TxtFullOptProgressLabel.Text = "85%";

            // Шаг 4: Полный буст MMCSS, GameMode, Mouse 1:1 и GPU CS2 (без принудительного HAGS/ULPS)
            TxtFullOptStepStatus.Text = "Шаг 4/4: MMCSS Games, отключение GameDVR, акселерации мыши 1:1 и привязка GPU CS2...";
            AppendLog("[Оптимизация 4/4] Применение игровых параметров Windows...");
            var boostRes = await Task.Run(() => _optService.BoostPcForGaming(hasBasicGpu));
            foreach (var l in boostRes.AppliedTweaks) AppendLog($"  ✓ {l}");
            foreach (var l in boostRes.SkippedTweaks) AppendLog($"  ⚠ НЕ ПРИМЕНЕНО: {l}");

            PrgFullOpt.Value = 100;
            TxtFullOptProgressLabel.Text = "100% Готово";

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            UpdateReadinessDisplay();

            int scoreAfter = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            bool hasSkippedPc = boostRes.SkippedTweaks.Count > 0;
            _changeLedgerService.RecordChange(
                "pc",
                "Оптимизация ПК (4 шага)",
                $"Готовность {scoreBefore}%",
                hasSkippedPc
                    ? $"Готовность {scoreAfter}% (пропущено без прав админа: {boostRes.SkippedTweaks.Count})"
                    : $"Готовность {scoreAfter}% (Питание, Сеть, %TEMP%, Мышь 1:1)");
            RefreshChangeLedgerUi();
            
            await Task.Run(() => _optService.SaveAndPersistAllForPc(_lastSpecs, _lastNetwork, scoreAfter, hasBasicGpu, runSystemBoost: false));

            _optService.SavePcProfileSettings(_lastSpecs, scoreAfter);
            RecordCurrentMetricsSnapshot("Буст ПК", scoreAfter);
            TxtFullOptStepStatus.Text = hasSkippedPc
                ? $"⚠ Завершено частично (пропущено без прав админа: {boostRes.SkippedTweaks.Count}). Индекс: {scoreBefore}% → {scoreAfter}%."
                : $"✓ Оптимизация системы завершена! Индекс готовности: {scoreBefore}% → {scoreAfter}%.";
            AppendLog($"[Оптимизация] Завершена! Применено: {boostRes.AppliedTweaks.Count}, пропущено: {boostRes.SkippedTweaks.Count}. Индекс готовности: {scoreBefore}% → {scoreAfter}%.");

            if (BtnCreateRestorePoint != null) BtnCreateRestorePoint.IsEnabled = true;
            BtnExecuteOptimization.IsEnabled = true;
            BtnRevertSettings.IsEnabled = true;
            BtnSaveAndExit.IsEnabled = true;

            string pcSkipWarn = hasSkippedPc
                ? $"\n\n⚠ Не применено без прав администратора ({boostRes.SkippedTweaks.Count} шт.):\n• " +
                  string.Join("\n• ", boostRes.SkippedTweaks.Take(5)) +
                  "\n\nЗапустите .EXE правой кнопкой → «Запуск от имени администратора», чтобы применить системные твики."
                : "";

            MessageBox.Show(
                $"Оптимизация системы {(hasSkippedPc ? "выполнена ЧАСТИЧНО" : "успешно выполнена")}!\n\n" +
                $"• Индекс готовности: {scoreBefore}% → {scoreAfter}%\n" +
                $"• Применено: {boostRes.AppliedTweaks.Count} | Пропущено: {boostRes.SkippedTweaks.Count}\n" +
                $"• Очищено %TEMP%: ~{cleanRes.FreedMb:F1} МБ\n" +
                $"• Для возврата в исходное состояние используйте кнопку «Откатить все настройки по умолчанию»." +
                pcSkipWarn,
                hasSkippedPc ? "Оптимизация выполнена частично" : "Оптимизация завершена",
                MessageBoxButton.OK,
                hasSkippedPc ? MessageBoxImage.Warning : MessageBoxImage.Information);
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

            AppendLog("[Save & Exit] Сохранение профиля ПК и завершение работы (0% нагрузки в фоне)...");
            var savedTuple = await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                new SteamDiscordPriorityService().ApplyGamePriorityOptimizations(true, true, true, true, false);
                return _optService.SaveAndPersistAllForPc(_lastSpecs, _lastNetwork, 0, hasBasicGpu, runSystemBoost: false);
            });

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            int scoreAfter = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            _optService.SavePcProfileSettings(_lastSpecs, scoreAfter);

            MessageBox.Show(
                $"Профиль и настройки для этого ПК сохранены (индекс: {scoreAfter}%).\nПрограмма сейчас закроется (0% нагрузки в фоне).",
                "Сохранить и выйти",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            PerformFullExit(restoreBackgroundGuards: false);
        }

        // =========================================================================
        // ОБНОВЛЕНИЕ UI ПО ДАННЫМ WMI/BIOS
        // =========================================================================
        private void ApplySpecsToUi(HardwareSpecsResult specs)
        {
            _isSyncingUi = true;
            ChkLaptopThermal.IsChecked = specs.ProcessorMaxThrottlePercent <= 99;
            ChkDisableGameDvr.IsChecked = !specs.GameDvrEnabled;
            ChkAntiLagGuard.IsChecked = _autoBoostService.AntiLagGuardEnabled;
            _isSyncingUi = false;
            RefreshSidebarSettingsStatusUi();

            // Статус ПК / Ноутбук в шапке (WMI Win32_SystemEnclosure.ChassisTypes)
            TxtDeviceModeBadge.Text = specs.DeviceModeLabel;
            if (specs.IsLaptop)
            {
                BadgeDeviceMode.BorderBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                BadgeDeviceMode.Background = new SolidColorBrush(Color.FromRgb(0x23, 0x1A, 0x0E));
                TxtDeviceModeBadge.Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
                TxtThermalTitle.Text = "Защита ноутбука от перегрева (PROCTHROTTLEMAX 99%)";
                TxtThermalDesc.Text = "Режим Ноутбук: снижает пиковый нагрев и троттлинг Turbo Boost на 90°C+, ограничивая PROCTHROTTLEMAX до 99%.";
            }
            else
            {
                BadgeDeviceMode.BorderBrush = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
                BadgeDeviceMode.Background = new SolidColorBrush(Color.FromRgb(0x12, 0x21, 0x36));
                TxtDeviceModeBadge.Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
                TxtThermalTitle.Text = "Тепловой лимит процессора (для ПК рекомендуется 100%)";
                TxtThermalDesc.Text = "Режим Стационарный ПК: ограничение в 99% НЕ рекомендуется — оставьте выключенным для полного Turbo Boost (100% + Core Unpark).";
            }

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

            if (!specs.IsLaptop)
            {
                var notes = new List<string>();
                bool hasIntegrated = specs.AllGpus.Any(g => g.Contains("Intel", StringComparison.OrdinalIgnoreCase) || g.Contains("Vega", StringComparison.OrdinalIgnoreCase) || g.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase));
                bool hasDiscrete = specs.AllGpus.Any(g => g.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || g.Contains("GeForce", StringComparison.OrdinalIgnoreCase) || g.Contains("RTX", StringComparison.OrdinalIgnoreCase) || g.Contains("GTX", StringComparison.OrdinalIgnoreCase) || g.Contains("Radeon RX", StringComparison.OrdinalIgnoreCase));
                if (hasIntegrated && hasDiscrete && specs.Gpu.Contains("Intel", StringComparison.OrdinalIgnoreCase))
                {
                    notes.Add("🔌 Внимание GPU: активна встроенная графика Intel при наличии дискретной видеокарты — проверьте, что кабель монитора воткнут в дискретную видеокарту.");
                }
                if (specs.XmpNeedsAttentionDesktop)
                {
                    notes.Add($"⚡ BIOS XMP/EXPO: частота ОЗУ сейчас {specs.RamSpeedMhz} MHz (JEDEC) — включите профиль XMP/EXPO в BIOS.");
                }
                TxtDesktopCableAndXmpNote.Text = string.Join("  ", notes);
                TxtDesktopCableAndXmpNote.Visibility = notes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                TxtDesktopCableAndXmpNote.Text = specs.HasBattery && !specs.IsPluggedIn
                    ? $"🔋 Ноутбук работает от батареи ({specs.BatteryPercent}%) — подключите блок питания от розетки для максимального FPS!"
                    : "";
                TxtDesktopCableAndXmpNote.Visibility = string.IsNullOrWhiteSpace(TxtDesktopCableAndXmpNote.Text)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }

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

            string tierNow = _cs2ConfigService.ClassifyHardwareTier(specs);
            TxtCs2BoostStatus.Text = specs.IsCs2HighPerfGpuSet
                ? $"✓ Класс ПК: {tierNow} · Дискретная GPU (GpuPreference=2) активна. Нажмите для буста питания и запуска CS2 (ваши конфиги не трогаются)."
                : $"Класс ПК: {tierNow} · Переведёт GPU в высокий режим и стабильно запустит CS2 без перезаписи ваших конфигов.";

            // DNS индикация
            TxtActiveDnsStatus.Text = $"Текущий DNS: {specs.CurrentDnsPreset}";
            HighlightDnsButton(BtnDnsCloudflare, specs.CurrentDnsPreset.Contains("1.1.1.1"));
            HighlightDnsButton(BtnDnsGoogle, specs.CurrentDnsPreset.Contains("8.8.8.8"));
            HighlightDnsButton(BtnDnsAuto, specs.CurrentDnsPreset.Contains("Авто"));

            // Хаб-карточки и мини-плашка ПК в левом сайдбаре (только реальные WMI данные)
            TxtSidebarDeviceCompact.Text = specs.IsLaptop ? "💻 Ноут" : "🖥 ПК";
            SidebarDeviceCard.ToolTip = $"{specs.DeviceModeLabel}\nCPU: {specs.Cpu}\nGPU: {specs.Gpu}\nRAM: {specs.RamTotalGb} GB {specs.RamChannelMode} • {specs.RamSpeedMhz} MHz";
            TxtSidebarDeviceName.Text = $"{(specs.IsLaptop ? "💻" : "🖥️")} {specs.DeviceModeLabel}";
            TxtSidebarCpu.Text = $"CPU: {specs.Cpu} ({specs.CpuCores}C/{specs.LogicalProcessors}T)";
            TxtSidebarGpu.Text = $"GPU: {specs.Gpu}";
            TxtSidebarRam.Text = $"RAM: {specs.RamTotalGb} GB {specs.RamChannelMode} • {specs.RamSpeedMhz} MHz";

            string sbShort = specs.SecureBootEnabled == true ? "SecureBoot ✓" : "SecureBoot ✕";
            string tpmShort = specs.TpmEnabled == true ? "TPM 2.0 ✓" : "TPM 2.0 ✕";
            TxtCard2Meta.Text = $"FACEIT: {sbShort} · {tpmShort} · {specs.NetworkType}";
            TxtCard4Meta.Text = $"{specs.DeviceModeLabel} · RAM: {specs.RamChannelMode} · C: {specs.SystemDriveFreeGb} GB";
            TxtHubSystemSummary.Text = $"{specs.DeviceModeLabel} · {specs.Cpu} · {specs.Gpu} · {specs.RamTotalGb} GB · {specs.ScreenRefreshRateHz} Hz";
            RefreshGamesHubSummary();

            if (specs.CpuTempCelsius.HasValue)
            {
                _liveCpuTemp = (int)Math.Round(specs.CpuTempCelsius.Value);
            }
            UpdateTelemetryTilesUi();
            if (_isVfTabActive) DrawVfCurveCanvas();
            else DrawFpsTempChartCanvas();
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
            RefreshRoadmapUi();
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
            }, RunAgentSelfTestAsync) { Owner = this };
            win.ShowDialog();
        }

        private async Task<string> RunAgentSelfTestAsync()
        {
            AppendLog("[ИИ-агент] Запрошен самотест приложения, оборудования, сети и устройств.");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            _lastDevices = await _driverService.ScanAllDevicesAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();
            return new AgentSelfTestService().Run(_lastSpecs, _lastNetwork, _lastDevices);
        }

        private void BtnAllDrivers_Click(object sender, RoutedEventArgs e)
        {
            _roadmapDriversChecked = true;
            var win = new DriverCenterWindow(_driverService, _lastDevices, msg => AppendLog(msg), async () =>
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                _lastDevices = await _driverService.ScanAllDevicesAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
            }) { Owner = this };
            win.ShowDialog();
            RefreshRoadmapUi();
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

        private void BtnOpenDevicesUpdatesCenter_Click(object sender, RoutedEventArgs e)
        {
            _roadmapDriversChecked = true;
            var win = new DevicesAndUpdatesWindow(_lastSpecs, msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
            RefreshRoadmapUi();
        }

        private void BtnPeripherals_Click(object sender, RoutedEventArgs e)
        {
            _roadmapDriversChecked = true;
            var win = new DevicesAndUpdatesWindow(_lastSpecs, msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
            RefreshRoadmapUi();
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
                HumanTooltipService.Attach(
                    row,
                    d.DeviceName,
                    d.NeedsAttention
                        ? "Для этого устройства нашлось обновление или есть предупреждение. Нажмите кнопку установки драйверов сверху, чтобы обновить."
                        : "Устройство работает исправно, свежая версия уже установлена.");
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
            _optService.LaunchSteamAppNonElevated("730", msg => AppendLog(msg));
            Hide();
            _trayService?.ShowHiddenToTrayNotice();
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

        private static (int? TempC, int? Watts, int? ClockMhz) TryReadNvidiaSmiTelemetry()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "nvidia-smi",
                    Arguments = "--query-gpu=temperature.gpu,power.draw,clocks.gr --format=csv,noheader,nounits",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null) return (null, null, null);
                if (!proc.WaitForExit(1400))
                {
                    try { proc.Kill(); } catch { }
                    return (null, null, null);
                }
                string output = proc.StandardOutput.ReadToEnd().Trim();
                if (string.IsNullOrWhiteSpace(output)) return (null, null, null);
                string firstLine = output.Split('\n')[0].Trim();
                var parts = firstLine.Split(',');
                if (parts.Length < 3) return (null, null, null);

                int? temp = double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tVal)
                    ? (int)Math.Round(tVal)
                    : null;
                int? watts = double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var wVal)
                    ? (int)Math.Round(wVal)
                    : null;
                int? clk = double.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var cVal)
                    ? (int)Math.Round(cVal)
                    : null;
                return (temp, watts, clk);
            }
            catch
            {
                return (null, null, null);
            }
        }

        private void BtnRefreshTemps_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[Датчики] Опрос реальных датчиков: ACPI ThermalZone и nvidia-smi...");
            TxtFansAndTempsSummary.Text = "⏳ Опрос реальных датчиков ACPI и nvidia-smi...";
            Task.Run(() =>
            {
                double? realCpu = HardwareDiagnosticService.ReadCpuTempQuick();
                var (nvTemp, nvWatts, nvClock) = TryReadNvidiaSmiTelemetry();
                int? cpuT = realCpu.HasValue ? (int)Math.Round(realCpu.Value) : null;
                Dispatcher.Invoke(() =>
                {
                    _liveCpuTemp = cpuT;
                    _liveGpuTemp = nvTemp;
                    _liveWatts = nvWatts;
                    _liveCoreClockMhz = nvClock;
                    if (cpuT.HasValue || nvTemp.HasValue)
                    {
                        _telemetryHistory.Add(new TelemetrySample
                        {
                            Tick = _telemetryTick++,
                            FpsBaseline = 0,
                            FpsOptimized = 0,
                            GpuTemp = nvTemp ?? 0,
                            CpuTemp = cpuT ?? 0
                        });
                        while (_telemetryHistory.Count > 30) _telemetryHistory.RemoveAt(0);
                    }
                    UpdateTelemetryTilesUi();
                    if (!_isVfTabActive) DrawFpsTempChartCanvas();

                    string cpuText = cpuT.HasValue ? $"{cpuT}°C (ACPI)" : "нет датчика";
                    string gpuText = nvTemp.HasValue ? $"{nvTemp}°C (nvidia-smi)" : "нет датчика (нужен nvidia-smi или LibreHardwareMonitor)";
                    string pwrText = nvWatts.HasValue ? $"{nvWatts} Вт" : "—";
                    string clkText = nvClock.HasValue ? $"{nvClock} МГц" : "—";
                    TxtFansAndTempsSummary.Text = $"CPU: {cpuText} • GPU: {gpuText} • TDP: {pwrText} • Ядро GPU: {clkText}";
                    AppendLog($"[Датчики] Реальные показания: CPU {cpuText}, GPU {gpuText}, {pwrText}, {clkText}.");
                });
            });
        }

        // =========================================================================
        // BOOSTLAB ПРОФИЛИ, ЖИВАЯ ТЕЛЕМЕТРИЯ И ГРАФИКИ V/F + FPS (ПК ВЕРСИЯ)
        // =========================================================================
        private void InitializeBoostLabWidgets()
        {
            _boostProfileStore = _boostProfileService.LoadStore();
            _boostProfiles = _boostProfileService.GetAllProfiles(_boostProfileStore);
            _activeBoostProfile = _boostProfiles.FirstOrDefault(p => p.Id == _boostProfileStore.ActiveProfileId)?.Clone()
                                  ?? _boostProfiles[0].Clone();
            SeedInitialTelemetryHistory();
            RenderBoostProfileButtons();
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
        }

        private void SeedInitialTelemetryHistory()
        {
            // Без искусственной генерации — история наполняется исключительно реальными замерами ACPI / nvidia-smi.
            _telemetryHistory.Clear();
        }

        private void StartLiveTelemetryTimer()
        {
            _liveTelemetryTimer?.Stop();
            _liveTelemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
            _liveTelemetryTimer.Tick += (_, _) =>
            {
                if (!IsVisible || _activeSection != 0 || _isPollingSensors) return;
                _isPollingSensors = true;

                Task.Run(() =>
                {
                    try
                    {
                        double? realCpu = HardwareDiagnosticService.ReadCpuTempQuick();
                        var (nvTemp, nvWatts, nvClock) = TryReadNvidiaSmiTelemetry();
                        int? cpuT = realCpu.HasValue ? (int)Math.Round(realCpu.Value) : null;

                        Dispatcher.Invoke(() =>
                        {
                            _liveCpuTemp = cpuT;
                            _liveGpuTemp = nvTemp;
                            _liveWatts = nvWatts;
                            _liveCoreClockMhz = nvClock;

                            if (cpuT.HasValue || nvTemp.HasValue)
                            {
                                _telemetryHistory.Add(new TelemetrySample
                                {
                                    Tick = _telemetryTick++,
                                    FpsBaseline = 0,
                                    FpsOptimized = 0,
                                    GpuTemp = nvTemp ?? 0,
                                    CpuTemp = cpuT ?? 0
                                });
                                while (_telemetryHistory.Count > 30)
                                    _telemetryHistory.RemoveAt(0);
                            }

                            UpdateTelemetryTilesUi();
                            if (!_isVfTabActive) DrawFpsTempChartCanvas();
                            else UpdateChartHeaderStats();
                        });
                    }
                    finally
                    {
                        _isPollingSensors = false;
                    }
                });
            };
            _liveTelemetryTimer.Start();
        }

        private void RenderBoostProfileButtons()
        {
            if (BoostProfileButtonsWrap == null) return;
            BoostProfileButtonsWrap.Children.Clear();

            BoostProfileButtonsWrap.Children.Add(new TextBlock
            {
                Text = "ПРОФИЛЬ:",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 8, 2)
            });

            foreach (var profile in _boostProfiles)
            {
                bool active = profile.Id == _activeBoostProfile.Id;
                var container = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 2, 6, 2)
                };

                var btn = new Button
                {
                    Content = active ? $"✓  {profile.Name}" : profile.Name,
                    Padding = new Thickness(11, 6, 11, 6),
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Background = new SolidColorBrush(active ? Color.FromRgb(0x25, 0x63, 0xEB) : Color.FromRgb(0x0B, 0x0F, 0x19)),
                    Foreground = new SolidColorBrush(active ? Colors.White : Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    BorderBrush = new SolidColorBrush(active ? Color.FromRgb(0x60, 0xA5, 0xFA) : Color.FromRgb(0x26, 0x33, 0x4D)),
                    BorderThickness = new Thickness(1)
                };
                string profileId = profile.Id;
                string profileExplain = profile.Id switch
                {
                    "esports" => "Режим для соревновательной игры: даёт максимум плавности кадров, стабильную работу видеокарты и быструю реакцию сети.",
                    "gaming_oc" => "Усиленный игровой режим: дополнительно повышает скорость видеокарты для высокого FPS в тяжёлых сценах.",
                    "quiet" => "Тихий и прохладный режим: снижает нагрев и шум вентиляторов — удобно, если просто смотрите видео или не хотите лишнего шума.",
                    _ => $"Ваш сохранённый набор настроек ({profile.Subtitle})."
                };
                HumanTooltipService.Attach(
                    btn,
                    $"Режим «{profile.Name}»",
                    profileExplain,
                    "Нажмите, чтобы переключить мощность и настройки одним кликом.");
                btn.Click += (_, _) => SelectBoostProfile(profileId);
                container.Children.Add(btn);

                if (profile.IsCustom)
                {
                    var delBtn = new Button
                    {
                        Content = "✕",
                        Padding = new Thickness(7, 6, 7, 6),
                        Margin = new Thickness(2, 0, 0, 0),
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Background = new SolidColorBrush(Color.FromRgb(0x29, 0x15, 0x1B)),
                        Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D)),
                        BorderThickness = new Thickness(1)
                    };
                    HumanTooltipService.Attach(
                        delBtn,
                        "Удалить свой профиль",
                        "Убирает этот сохранённый вариант из списка сверху. Текущие настройки компьютера останутся прежними.");
                    delBtn.Click += (_, _) => DeleteCustomBoostProfile(profileId);
                    container.Children.Add(delBtn);
                }

                BoostProfileButtonsWrap.Children.Add(container);
            }
        }

        private async void SelectBoostProfile(string profileId)
        {
            var found = _boostProfiles.FirstOrDefault(p => p.Id == profileId);
            if (found == null) return;

            _activeBoostProfile = found.Clone();
            _boostProfileStore.ActiveProfileId = found.Id;
            _boostProfileService.SaveStore(_boostProfileStore);
            _vfAppliedToSystem = false;

            RenderBoostProfileButtons();
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
            if (_isVfTabActive) DrawVfCurveCanvas();
            else DrawFpsTempChartCanvas();

            bool isLaptop = _lastSpecs?.IsLaptop ?? false;
            bool cap99 = _activeBoostProfile.ThermalProtection99;
            await Task.Run(() => _optService.ApplyPowerPlanAndUnparkCores(isLaptop, cap99));

            _isSyncingUi = true;
            if (ChkAutoBoostWatcher != null) ChkAutoBoostWatcher.IsChecked = _activeBoostProfile.AutoBoostEnabled;
            if (ChkAntiLagGuard != null) ChkAntiLagGuard.IsChecked = _activeBoostProfile.AntiLagGuardEnabled;
            if (ChkLaptopThermal != null) ChkLaptopThermal.IsChecked = _activeBoostProfile.ThermalProtection99;
            _isSyncingUi = false;

            _autoBoostService.SetEnabled(_activeBoostProfile.AutoBoostEnabled);
            _autoBoostService.SetAntiLagGuardEnabled(_activeBoostProfile.AntiLagGuardEnabled);
            RefreshGamesHubSummary();

            AppendLog($"[Профиль] Активирован профиль «{_activeBoostProfile.Name}» ({_activeBoostProfile.Subtitle}, TDP {_activeBoostProfile.PowerLimitPct}%).");
        }

        private void DeleteCustomBoostProfile(string profileId)
        {
            _boostProfileStore.CustomProfiles.RemoveAll(p => p.Id == profileId);
            if (_boostProfileStore.ActiveProfileId == profileId)
                _boostProfileStore.ActiveProfileId = "esports";
            _boostProfileService.SaveStore(_boostProfileStore);
            _boostProfiles = _boostProfileService.GetAllProfiles(_boostProfileStore);
            _activeBoostProfile = _boostProfiles.FirstOrDefault(p => p.Id == _boostProfileStore.ActiveProfileId)?.Clone()
                                  ?? _boostProfiles[0].Clone();
            RenderBoostProfileButtons();
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
            if (_isVfTabActive) DrawVfCurveCanvas();
            AppendLog("[Профиль] Пользовательский профиль удалён.");
        }

        private void BtnShowNewProfileForm_Click(object sender, RoutedEventArgs e)
        {
            BtnShowNewProfileForm.Visibility = Visibility.Collapsed;
            NewProfileInlinePanel.Visibility = Visibility.Visible;
            TxtNewProfileName.Text = "";
            TxtNewProfileName.Focus();
        }

        private void BtnCancelCustomProfile_Click(object sender, RoutedEventArgs e)
        {
            NewProfileInlinePanel.Visibility = Visibility.Collapsed;
            BtnShowNewProfileForm.Visibility = Visibility.Visible;
        }

        private void BtnCreateCustomProfile_Click(object sender, RoutedEventArgs e)
        {
            string name = TxtNewProfileName.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Введите название нового профиля.", "Сохранение профиля", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var created = _activeBoostProfile.Clone();
            created.Id = "custom_" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            created.Name = name.Length > 24 ? name[..24] : name;
            created.Subtitle = $"Core {(_activeBoostProfile.CoreOffsetMhz >= 0 ? "+" : "")}{_activeBoostProfile.CoreOffsetMhz} МГц · TDP {_activeBoostProfile.PowerLimitPct}%";
            created.IsCustom = true;

            _boostProfileStore.CustomProfiles.Add(created);
            _boostProfileStore.ActiveProfileId = created.Id;
            _boostProfileService.SaveStore(_boostProfileStore);
            _boostProfiles = _boostProfileService.GetAllProfiles(_boostProfileStore);
            _activeBoostProfile = created.Clone();

            NewProfileInlinePanel.Visibility = Visibility.Collapsed;
            BtnShowNewProfileForm.Visibility = Visibility.Visible;
            RenderBoostProfileButtons();
            UpdateTelemetryTilesUi();
            AppendLog($"[Профиль] Сохранён новый профиль «{created.Name}» ({created.Subtitle}).");
        }

        private async void BtnTileCleanRam_Click(object sender, RoutedEventArgs e)
        {
            BtnTileCleanRam.IsEnabled = false;
            BtnTileCleanRam.Content = "Очистка...";
            double beforeRam = _lastSpecs?.RamFreeGb ?? 0;

            var (_, freedMb) = await Task.Run(() =>
            {
                _optService.CleanMemoryStandbyList(Array.Empty<string>());
                return _optService.QuickCleanTempFolder();
            });

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            double gainedGb = Math.Max(0, _lastSpecs.RamFreeGb - beforeRam);
            _lastTempCleanedMb = Math.Max(freedMb, gainedGb * 1024.0);
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();

            AppendLog($"[ОЗУ] Очищен Standby List ОЗУ и %TEMP%: свободно {_lastSpecs.RamFreeGb:F1} / {_lastSpecs.RamTotalGb} ГБ.");
            BtnTileCleanRam.Content = "Очистить ОЗУ";
            BtnTileCleanRam.IsEnabled = true;
        }

        private void UpdateTelemetryTilesUi()
        {
            if (TxtTileGpuTemp == null) return;

            if (_liveGpuTemp.HasValue)
            {
                TxtTileGpuTemp.Text = $"{_liveGpuTemp.Value}°C";
                TxtTileGpuTemp.Foreground = new SolidColorBrush(_liveGpuTemp.Value >= 85
                    ? Color.FromRgb(0xF8, 0x71, 0x71)
                    : Color.FromRgb(0x10, 0xB9, 0x81));
            }
            else if (_liveCpuTemp.HasValue)
            {
                TxtTileGpuTemp.Text = $"{_liveCpuTemp.Value}°C";
                TxtTileGpuTemp.Foreground = new SolidColorBrush(_liveCpuTemp.Value >= 88
                    ? Color.FromRgb(0xF8, 0x71, 0x71)
                    : Color.FromRgb(0x10, 0xB9, 0x81));
            }
            else
            {
                TxtTileGpuTemp.Text = "Нет датчика";
                TxtTileGpuTemp.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            }

            TxtTileCpuTemp.Text = _liveCpuTemp.HasValue ? $"CPU {_liveCpuTemp.Value}°C" : "CPU —";
            TxtTileTempStatus.Text = _liveGpuTemp.HasValue
                ? "Реальные датчики: nvidia-smi / ACPI"
                : _liveCpuTemp.HasValue
                    ? "Реальный датчик: ACPI ThermalZone"
                    : "Установите LibreHardwareMonitor или NVIDIA драйвер";

            TxtTileWatts.Text = _liveWatts.HasValue ? _liveWatts.Value.ToString() : "—";
            TxtTileTdpStatus.Text = _liveWatts.HasValue
                ? "nvidia-smi"
                : (_lastSpecs?.IsLaptop == true
                    ? (_lastSpecs.IsPluggedIn ? "AC Питание" : "От батареи")
                    : "Нет сенсора");
            TxtTileDeviceSub.Text = _lastSpecs != null
                ? $"{(_lastSpecs.IsLaptop ? "Ноутбук" : "ПК")} · {_lastSpecs.ActivePowerSchemeName}"
                : "Определение схемы питания...";

            TxtTileCoreClock.Text = _liveCoreClockMhz.HasValue ? _liveCoreClockMhz.Value.ToString() : "—";
            TxtTileClockNote.Text = _liveCoreClockMhz.HasValue
                ? "Реальная частота (nvidia-smi)"
                : "Нет сенсора частоты GPU";

            double freeRam = _lastSpecs?.RamFreeGb ?? 0;
            TxtTileFreeRam.Text = freeRam > 0 ? $"{freeRam:F1}" : "--.-";
            TxtTileRamSub.Text = _lastTempCleanedMb.HasValue && _lastTempCleanedMb.Value > 0.5
                ? $"Очищено ~{_lastTempCleanedMb.Value:F0} МБ кэша"
                : (_lastSpecs != null ? $"Память: {_lastSpecs.RamTotalGb} GB {_lastSpecs.RamChannelMode}" : "Память: сканирование...");

            UpdateChartHeaderStats();
        }

        private void UpdateChartHeaderStats()
        {
            if (TxtChartFpsGainBadge == null) return;

            if (_telemetryHistory.Count == 0)
            {
                TxtChartFpsGainBadge.Text = "Только реальные датчики (без симуляции)";
                TxtLegendAvgFps.Text = "● CPU Temp: —";
                TxtLegendBaseFps.Text = "● FPS: нужен замер в игре";
                TxtLegendGpuTemp.Text = "● GPU Temp: —";
                return;
            }

            var latest = _telemetryHistory[^1];
            TxtChartFpsGainBadge.Text = $"Реальных точек телеметрии: {_telemetryHistory.Count}";
            TxtLegendAvgFps.Text = latest.CpuTemp > 0 ? $"● CPU Temp: {latest.CpuTemp}°C" : "● CPU Temp: —";
            TxtLegendBaseFps.Text = "● FPS: нужен оверлей в CS2";
            TxtLegendGpuTemp.Text = latest.GpuTemp > 0 ? $"● GPU Temp: {latest.GpuTemp}°C" : "● GPU Temp: —";
        }

        private void BtnTabVfCurve_Click(object sender, RoutedEventArgs e)
        {
            _isVfTabActive = true;
            VfChartTabPanel.Visibility = Visibility.Visible;
            FpsChartTabPanel.Visibility = Visibility.Collapsed;
            BtnTabVfCurve.Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
            BtnTabVfCurve.Foreground = Brushes.White;
            BtnTabFpsTemp.Background = Brushes.Transparent;
            BtnTabFpsTemp.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            Dispatcher.BeginInvoke(new Action(DrawVfCurveCanvas));
        }

        private void BtnTabFpsTemp_Click(object sender, RoutedEventArgs e)
        {
            _isVfTabActive = false;
            VfChartTabPanel.Visibility = Visibility.Collapsed;
            FpsChartTabPanel.Visibility = Visibility.Visible;
            BtnTabFpsTemp.Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
            BtnTabFpsTemp.Foreground = Brushes.White;
            BtnTabVfCurve.Background = Brushes.Transparent;
            BtnTabVfCurve.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            Dispatcher.BeginInvoke(new Action(DrawFpsTempChartCanvas));
        }

        private void BtnToggleFpsBoostPreview_Click(object sender, RoutedEventArgs e)
        {
            _fpsBoostPreviewActive = !_fpsBoostPreviewActive;
            BtnToggleFpsBoostPreview.Content = _fpsBoostPreviewActive ? "Режим: BoostLab ВКЛ" : "Режим: Сток (Без буста)";
            BtnToggleFpsBoostPreview.Background = new SolidColorBrush(_fpsBoostPreviewActive ? Color.FromRgb(0x0D, 0x24, 0x1C) : Color.FromRgb(0x16, 0x1D, 0x2B));
            BtnToggleFpsBoostPreview.BorderBrush = new SolidColorBrush(_fpsBoostPreviewActive ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0x33, 0x41, 0x55));
            BtnToggleFpsBoostPreview.Foreground = new SolidColorBrush(_fpsBoostPreviewActive ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0xCB, 0xD5, 0xE1));
            UpdateChartHeaderStats();
            DrawFpsTempChartCanvas();
        }

        private void SyncVfControlsFromProfile()
        {
            if (SldVfPointMhz == null || _activeBoostProfile.VfCurve.Count == 0) return;
            _selectedVfPointIdx = Math.Clamp(_selectedVfPointIdx, 0, _activeBoostProfile.VfCurve.Count - 1);
            var pt = _activeBoostProfile.VfCurve[_selectedVfPointIdx];

            _isSyncingVfSliders = true;
            SldVfPointMhz.Value = Math.Clamp(pt.Mhz, 1400, 3100);
            SldCoreOffsetMhz.Value = Math.Clamp(_activeBoostProfile.CoreOffsetMhz, -120, 210);
            SldPowerLimitPct.Value = Math.Clamp(_activeBoostProfile.PowerLimitPct, 70, 115);
            _isSyncingVfSliders = false;

            TxtSelectedVfPoint.Text = $"Выбрано: {pt.Mv} мВ → {pt.Mhz} МГц";
            TxtSliderPointLabel.Text = $"Точка {pt.Mv} мВ";
            TxtSliderPointVal.Text = $"{pt.Mhz} МГц";
            TxtSliderCoreOffsetVal.Text = $"{(_activeBoostProfile.CoreOffsetMhz >= 0 ? "+" : "")}{_activeBoostProfile.CoreOffsetMhz} МГц";
            TxtSliderPowerLimitVal.Text = $"{_activeBoostProfile.PowerLimitPct}%";
            BtnApplyVfCurve.Content = _vfAppliedToSystem ? "✓  Кривая (V/F) применена" : "✓  Применить (V/F)";
        }

        private void SldVfPointMhz_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingVfSliders || !IsLoaded || _activeBoostProfile.VfCurve.Count == 0) return;
            _selectedVfPointIdx = Math.Clamp(_selectedVfPointIdx, 0, _activeBoostProfile.VfCurve.Count - 1);
            int nextMhz = (int)Math.Round(e.NewValue);
            _activeBoostProfile.VfCurve[_selectedVfPointIdx].Mhz = nextMhz;
            _vfAppliedToSystem = false;
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
            DrawVfCurveCanvas();
        }

        private void SldCoreOffsetMhz_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingVfSliders || !IsLoaded) return;
            int nextOffset = (int)Math.Round(e.NewValue);
            int delta = nextOffset - _activeBoostProfile.CoreOffsetMhz;
            _activeBoostProfile.CoreOffsetMhz = nextOffset;
            foreach (var pt in _activeBoostProfile.VfCurve)
            {
                pt.Mhz = Math.Clamp(pt.Mhz + delta, 1400, 3100);
            }
            _vfAppliedToSystem = false;
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
            DrawVfCurveCanvas();
        }

        private void SldPowerLimitPct_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingVfSliders || !IsLoaded) return;
            _activeBoostProfile.PowerLimitPct = (int)Math.Round(e.NewValue);
            _vfAppliedToSystem = false;
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
        }

        private void BtnResetVfCurve_Click(object sender, RoutedEventArgs e)
        {
            string baseId = _activeBoostProfile.IsCustom ? "esports" : _activeBoostProfile.Id;
            var def = BoostLabProfileService.GetDefaultPresetById(baseId);
            _activeBoostProfile.VfCurve = def.VfCurve;
            _activeBoostProfile.CoreOffsetMhz = def.CoreOffsetMhz;
            _activeBoostProfile.PowerLimitPct = def.PowerLimitPct;
            _vfAppliedToSystem = false;

            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
            DrawVfCurveCanvas();
            AppendLog($"[BoostLab V/F] Кривая V/F сброшена к заводскому профилю «{def.Name}».");
        }

        private async void BtnApplyVfCurve_Click(object sender, RoutedEventArgs e)
        {
            if (_activeBoostProfile.IsCustom)
            {
                int idx = _boostProfileStore.CustomProfiles.FindIndex(p => p.Id == _activeBoostProfile.Id);
                if (idx >= 0) _boostProfileStore.CustomProfiles[idx] = _activeBoostProfile.Clone();
            }
            else
            {
                _boostProfileStore.EditedPresets[_activeBoostProfile.Id] = _activeBoostProfile.Clone();
            }
            _boostProfileService.SaveStore(_boostProfileStore);
            _boostProfiles = _boostProfileService.GetAllProfiles(_boostProfileStore);

            bool isLaptop = _lastSpecs?.IsLaptop ?? false;
            bool cap99 = _activeBoostProfile.PowerLimitPct <= 92;
            await Task.Run(() =>
            {
                _optService.ApplyPowerPlanAndUnparkCores(isLaptop, cap99);
                _optService.SetCs2HighPerformanceGpuPreference();
            });

            _vfAppliedToSystem = true;
            SyncVfControlsFromProfile();
            UpdateTelemetryTilesUi();
            AppendLog($"[Профиль] Сохранён пресет «{_activeBoostProfile.Name}» (применены только схема питания Windows и GpuPreference=2; напряжения и частоты железа не изменяются).");
        }

        private void VfCurveCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawVfCurveCanvas();
        private void FpsTempChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawFpsTempChartCanvas();

        private void DrawVfCurveCanvas()
        {
            if (VfCurveCanvas == null) return;
            double w = VfCurveCanvas.ActualWidth;
            double h = VfCurveCanvas.ActualHeight;
            if (w < 80 || h < 60 || _activeBoostProfile.VfCurve.Count == 0) return;

            VfCurveCanvas.Children.Clear();

            const double padL = 44, padR = 16, padT = 14, padB = 26;
            double plotW = Math.Max(40, w - padL - padR);
            double plotH = Math.Max(40, h - padT - padB);
            const double minMv = 750, maxMv = 1100;
            const double minMhz = 1350, maxMhz = 3150;

            var gridBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
            var labelBrush = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));

            foreach (int mhzMark in new[] { 1500, 1900, 2300, 2700, 3100 })
            {
                double y = padT + (1.0 - (mhzMark - minMhz) / (maxMhz - minMhz)) * plotH;
                VfCurveCanvas.Children.Add(new Line
                {
                    X1 = padL, Y1 = y, X2 = w - padR, Y2 = y,
                    Stroke = gridBrush,
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 4, 4 }
                });
                var lbl = new TextBlock { Text = mhzMark.ToString(), Foreground = labelBrush, FontSize = 10 };
                Canvas.SetLeft(lbl, 4);
                Canvas.SetTop(lbl, y - 7);
                VfCurveCanvas.Children.Add(lbl);
            }

            var linePts = new PointCollection();
            var areaPts = new PointCollection();
            var screenCoords = new List<(Point Pos, int Index, VfCurvePoint Pt)>();

            for (int i = 0; i < _activeBoostProfile.VfCurve.Count; i++)
            {
                var pt = _activeBoostProfile.VfCurve[i];
                double x = padL + ((pt.Mv - minMv) / (maxMv - minMv)) * plotW;
                double clampedMhz = Math.Clamp(pt.Mhz, minMhz, maxMhz);
                double y = padT + (1.0 - (clampedMhz - minMhz) / (maxMhz - minMhz)) * plotH;

                VfCurveCanvas.Children.Add(new Line
                {
                    X1 = x, Y1 = padT, X2 = x, Y2 = padT + plotH,
                    Stroke = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                    StrokeThickness = 1
                });

                bool isSel = i == _selectedVfPointIdx;
                var mvLbl = new TextBlock
                {
                    Text = $"{pt.Mv}mV",
                    Foreground = new SolidColorBrush(isSel ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0x64, 0x74, 0x8B)),
                    FontSize = 9.5,
                    FontWeight = isSel ? FontWeights.Bold : FontWeights.Normal
                };
                Canvas.SetLeft(mvLbl, x - 18);
                Canvas.SetTop(mvLbl, h - 20);
                VfCurveCanvas.Children.Add(mvLbl);

                var p = new Point(x, y);
                linePts.Add(p);
                areaPts.Add(p);
                screenCoords.Add((p, i, pt));
            }

            if (areaPts.Count > 1)
            {
                areaPts.Add(new Point(screenCoords[^1].Pos.X, padT + plotH));
                areaPts.Add(new Point(screenCoords[0].Pos.X, padT + plotH));
                VfCurveCanvas.Children.Add(new Polygon
                {
                    Points = areaPts,
                    Fill = new LinearGradientBrush(
                        Color.FromArgb(115, 37, 99, 235),
                        Color.FromArgb(8, 37, 99, 235),
                        90)
                });
            }

            VfCurveCanvas.Children.Add(new Polyline
            {
                Points = linePts,
                Stroke = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
                StrokeThickness = 2.6,
                StrokeLineJoin = PenLineJoin.Round
            });

            foreach (var item in screenCoords)
            {
                bool isSel = item.Index == _selectedVfPointIdx;
                double r = isSel ? 6.5 : 4.5;
                var node = new Ellipse
                {
                    Width = r * 2,
                    Height = r * 2,
                    Fill = new SolidColorBrush(isSel ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0x25, 0x63, 0xEB)),
                    Stroke = Brushes.White,
                    StrokeThickness = isSel ? 2.0 : 1.2,
                    Cursor = Cursors.Hand,
                    ToolTip = $"{item.Pt.Mv} мВ → {item.Pt.Mhz} МГц"
                };
                Canvas.SetLeft(node, item.Pos.X - r);
                Canvas.SetTop(node, item.Pos.Y - r);

                var hit = new Ellipse
                {
                    Width = 24,
                    Height = 24,
                    Fill = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = $"{item.Pt.Mv} мВ → {item.Pt.Mhz} МГц"
                };
                int capturedIdx = item.Index;
                hit.MouseLeftButtonDown += (_, _) =>
                {
                    _selectedVfPointIdx = capturedIdx;
                    SyncVfControlsFromProfile();
                    UpdateTelemetryTilesUi();
                    DrawVfCurveCanvas();
                };
                Canvas.SetLeft(hit, item.Pos.X - 12);
                Canvas.SetTop(hit, item.Pos.Y - 12);

                VfCurveCanvas.Children.Add(node);
                VfCurveCanvas.Children.Add(hit);
            }
        }

        private void DrawFpsTempChartCanvas()
        {
            if (FpsTempChartCanvas == null) return;
            double w = FpsTempChartCanvas.ActualWidth;
            double h = FpsTempChartCanvas.ActualHeight;
            if (w < 80 || h < 60) return;

            FpsTempChartCanvas.Children.Clear();

            if (_telemetryHistory.Count < 2)
            {
                var info = new TextBlock
                {
                    Text = "График строится только по реальным датчикам (ACPI ThermalZone / nvidia-smi).\nИскусственные кривые и генератор случайных чисел отключены — подождите 6 секунд или нажмите «Обновить датчики».",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    Width = Math.Max(120, w - 40)
                };
                Canvas.SetLeft(info, 20);
                Canvas.SetTop(info, Math.Max(20, (h - 44) / 2.0));
                FpsTempChartCanvas.Children.Add(info);
                return;
            }

            const double padL = 42, padR = 16, padT = 14, padB = 20;
            double plotW = Math.Max(40, w - padL - padR);
            double plotH = Math.Max(40, h - padT - padB);
            const double minTemp = 25;
            const double maxTemp = 100;

            var gridBrush = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255));
            var labelBrush = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            foreach (int tMark in new[] { 40, 60, 80, 95 })
            {
                double y = padT + (1.0 - (tMark - minTemp) / (maxTemp - minTemp)) * plotH;
                FpsTempChartCanvas.Children.Add(new Line
                {
                    X1 = padL, Y1 = y, X2 = w - padR, Y2 = y,
                    Stroke = gridBrush,
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 4, 4 }
                });
                var lbl = new TextBlock { Text = $"{tMark}°C", Foreground = labelBrush, FontSize = 10 };
                Canvas.SetLeft(lbl, 4);
                Canvas.SetTop(lbl, y - 7);
                FpsTempChartCanvas.Children.Add(lbl);
            }

            var cpuPts = new PointCollection();
            var gpuPts = new PointCollection();

            for (int i = 0; i < _telemetryHistory.Count; i++)
            {
                var s = _telemetryHistory[i];
                double x = padL + ((double)i / (_telemetryHistory.Count - 1)) * plotW;
                if (s.CpuTemp > 0)
                {
                    double yCpu = padT + (1.0 - (Math.Clamp(s.CpuTemp, minTemp, maxTemp) - minTemp) / (maxTemp - minTemp)) * plotH;
                    cpuPts.Add(new Point(x, yCpu));
                }
                if (s.GpuTemp > 0)
                {
                    double yGpu = padT + (1.0 - (Math.Clamp(s.GpuTemp, minTemp, maxTemp) - minTemp) / (maxTemp - minTemp)) * plotH;
                    gpuPts.Add(new Point(x, yGpu));
                }
            }

            if (gpuPts.Count >= 2)
            {
                FpsTempChartCanvas.Children.Add(new Polyline
                {
                    Points = gpuPts,
                    Stroke = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)),
                    StrokeThickness = 2.4,
                    StrokeLineJoin = PenLineJoin.Round
                });
            }
            if (cpuPts.Count >= 2)
            {
                FpsTempChartCanvas.Children.Add(new Polyline
                {
                    Points = cpuPts,
                    Stroke = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                    StrokeThickness = 2.4,
                    StrokeLineJoin = PenLineJoin.Round
                });
            }
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void BtnMaximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void MainWindow_SizeChanged(object? sender, SizeChangedEventArgs e)
        {
            UpdateResponsiveWrapping();
        }

        private void UpdateResponsiveWrapping()
        {
            double winWidth = ActualWidth > 0 ? ActualWidth : Width;
            if (double.IsNaN(winWidth) || winWidth <= 0)
                return;

            double sidebarWidth;
            if (_activeMenuStyle == MenuStyle.TopBar)
            {
                sidebarWidth = 0;
            }
            else if (_activeMenuStyle == MenuStyle.CompactSidebar)
            {
                sidebarWidth = SidebarContainer.ActualWidth > 0 ? SidebarContainer.ActualWidth : 92.0;
            }
            else
            {
                sidebarWidth = SidebarContainer.ActualWidth > 0
                    ? SidebarContainer.ActualWidth
                    : Math.Clamp(winWidth * 0.20, SidebarColumn.MinWidth, SidebarColumn.MaxWidth);
                double sidebarWrap = Math.Max(155.0, sidebarWidth - 46.0);

                TxtSidebarDeviceName.MaxWidth = sidebarWrap;
                TxtSidebarCpu.MaxWidth = sidebarWrap;
                TxtSidebarGpu.MaxWidth = sidebarWrap;
                TxtSidebarRam.MaxWidth = sidebarWrap;
                TxtAccountName.MaxWidth = Math.Max(110.0, sidebarWrap - 36.0);
                TxtAccountEmail.MaxWidth = Math.Max(110.0, sidebarWrap - 36.0);
            }

            double contentWidth = Math.Max(460.0, winWidth - sidebarWidth - 64.0);
            double cardWidth = Math.Max(190.0, (contentWidth - 24.0) / 3.0);
            bool compactLayout = contentWidth < 860.0;

            if (TelemetryTilesGrid != null)
                TelemetryTilesGrid.Columns = contentWidth < 800.0 ? 2 : 4;

            var horizScrollMode = contentWidth < 530.0 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            foreach (var sv in new[] { ViewHub2x2, PanelAllGames, PanelCs2Faceit, PanelNetworkPing, PanelPcOptimize, PanelRoadmap })
            {
                if (sv != null) sv.HorizontalScrollBarVisibility = horizScrollMode;
            }

            Thickness cardPadding = compactLayout ? new Thickness(14) : new Thickness(18);
            double cardTitleSize = compactLayout ? 17.0 : 19.0;

            foreach (Button card in new[] { CardGamesBtn, CardCs2Btn, CardNetBtn, CardPcBtn })
            {
                card.Padding = cardPadding;
            }

            foreach (TextBlock title in new[] { TxtCard1Title, TxtCard2Title, TxtCard3Title, TxtCard4Title })
            {
                title.FontSize = cardTitleSize;
                title.MaxWidth = Math.Max(140.0, cardWidth - 78.0);
            }

            double cardBodyWrap = Math.Max(180.0, cardWidth - (compactLayout ? 34.0 : 48.0));
            foreach (TextBlock desc in new[] { TxtCard1Desc, TxtCard2Desc, TxtCard3Desc, TxtCard4Desc })
            {
                desc.MaxWidth = cardBodyWrap;
            }

            double cardMetaWrap = Math.Max(115.0, cardBodyWrap - 88.0);
            foreach (TextBlock meta in new[] { TxtCard1Meta, TxtCard2Meta, TxtCard3Meta, TxtCard4Meta })
            {
                meta.MaxWidth = cardMetaWrap;
            }

            double summaryWrap = Math.Max(260.0, contentWidth - 360.0);
            TxtHubSystemSummary.MaxWidth = summaryWrap;
            TxtHubSubSummary.MaxWidth = summaryWrap;
            TxtFansAndTempsSummary.MaxWidth = Math.Max(260.0, contentWidth - 230.0);
            if (TxtHubStepTitle != null) TxtHubStepTitle.MaxWidth = Math.Max(240.0, contentWidth - 380.0);
            if (TxtHubStepHint != null) TxtHubStepHint.MaxWidth = Math.Max(240.0, contentWidth - 380.0);

            if (_activeSection == 0)
            {
                if (_isVfTabActive) DrawVfCurveCanvas();
                else DrawFpsTempChartCanvas();
            }
        }

        // =========================================================================
        // ПОШАГОВАЯ ПОДГОТОВКА К МАТЧУ (14 ШАГОВ)
        // =========================================================================
        private void InitializeRoadmap()
        {
            _roadmapStore = _roadmapService.LoadStore();
            RefreshRoadmapUi();
        }

        private PreMatchLiveContext BuildRoadmapLiveContext()
        {
            bool hasBackupFile = _backupService.HasRestoreBackup();
            bool hwOk = _lastSpecs != null && !string.IsNullOrWhiteSpace(_lastSpecs.Cpu);
            bool faceitOk = _lastSpecs?.SecureBootEnabled == true && _lastSpecs?.TpmEnabled == true;
            bool powerOk = _vfAppliedToSystem || (_lastSpecs != null &&
                (_lastSpecs.ActivePowerSchemeName.Contains("Макс", StringComparison.OrdinalIgnoreCase) ||
                 _lastSpecs.ActivePowerSchemeName.Contains("Высок", StringComparison.OrdinalIgnoreCase) ||
                 _lastSpecs.ActivePowerSchemeName.Contains("Ultimate", StringComparison.OrdinalIgnoreCase) ||
                 _lastSpecs.ActivePowerSchemeName.Contains("High", StringComparison.OrdinalIgnoreCase)));
            bool autoBoostOk = _autoBoostService.IsEnabled && _autoBoostService.AntiLagGuardEnabled;
            bool dvrOff = _lastSpecs?.GameDvrEnabled == false;
            bool pingDnsOk = _lastNetwork != null && _lastNetwork.SuccessfulProbes > 0;
            bool mouseOk = _lastSpecs?.IsMouseAccelerationDisabled == true;

            return new PreMatchLiveContext
            {
                RestorePointOrBackupDone = _roadmapRestoreCreated || hasBackupFile,
                HardwareScanned = hwOk,
                FaceitReady = faceitOk,
                PowerProfileApplied = powerOk,
                DriversChecked = _roadmapDriversChecked,
                AutoBoostAndAntiLagOn = autoBoostOk,
                GameDvrOff = dvrOff,
                SteamDiscordDeprioritized = _roadmapSteamDiscordApplied,
                PingBeforeAndDnsDone = pingDnsOk,
                NetworkTweaksApplied = _roadmapNetTweaksApplied,
                MouseAccelOff = mouseOk,
                AutoexecSaved = _roadmapAutoexecSaved,
                SteamLaunchApplied = _roadmapSteamLaunchApplied,
                PreMatchCleaned = _roadmapPreMatchCleaned
            };
        }

        private void RefreshRoadmapUi()
        {
            if (RoadmapStepsListPanel == null) return;

            var steps = PreMatchRoadmapService.Steps;
            var ctx = BuildRoadmapLiveContext();
            var statuses = steps.Select(s => PreMatchRoadmapService.EvaluateStatus(s, _roadmapStore, ctx)).ToList();

            int doneCount = statuses.Count(st => st == RoadmapStepStatus.Done);
            int total = steps.Count;
            int pct = total > 0 ? (int)Math.Round(doneCount * 100.0 / total) : 0;

            if (_activeMenuStyle == MenuStyle.CompactSidebar)
                TxtNavTabRoadmap.Text = $"🧭\n{doneCount}/{total}";
            else
                TxtNavTabRoadmap.Text = $"🧭  Шаги перед матчем ({doneCount}/{total})";

            TopNavRoadmap.Content = $"🧭 Шаги к матчу ({doneCount}/{total})";

            int spotlightIdx = _roadmapActiveIndex;
            if (spotlightIdx < 0 || spotlightIdx >= total) spotlightIdx = 0;

            int firstPendingIdx = statuses.FindIndex(st => st == RoadmapStepStatus.Pending);
            var hubStep = firstPendingIdx >= 0 ? steps[firstPendingIdx] : steps[^1];
            bool allDone = firstPendingIdx < 0;

            TxtHubStepBadge.Text = allDone
                ? $"ГОТОВО {total} / {total} ✓"
                : $"СЕЙЧАС: ШАГ {hubStep.Number} / {total}";
            TxtHubStepProgress.Text = $"Выполнено {doneCount} из {total} ({pct}%)";
            TxtHubStepTitle.Text = allDone
                ? "Все шаги подготовки к матчу выполнены!"
                : hubStep.Title;
            TxtHubStepHint.Text = allDone
                ? "ПК полностью готов. Нажмите «Запустить CS2 (В трей)» внизу окна и приятной игры!"
                : hubStep.WhatToDo;
            PrgHubRoadmap.Maximum = total;
            PrgHubRoadmap.Value = doneCount;
            BtnHubStepAction.Content = allDone ? "▶ Запустить CS2" : hubStep.ActionButtonText;
            BtnHubStepNext.Visibility = allDone ? Visibility.Collapsed : Visibility.Visible;

            TxtRoadmapCountSummary.Text = $"Выполнено: {doneCount} из {total} ({pct}%)";
            PrgRoadmapTotal.Maximum = total;
            PrgRoadmapTotal.Value = doneCount;

            BtnRoadmapFilterAll.Background = new SolidColorBrush(!_roadmapFilterPendingOnly ? Color.FromRgb(0x1E, 0x40, 0xAF) : Color.FromRgb(0x13, 0x1B, 0x2E));
            BtnRoadmapFilterAll.Foreground = new SolidColorBrush(!_roadmapFilterPendingOnly ? Colors.White : Color.FromRgb(0xCB, 0xD5, 0xE1));
            BtnRoadmapFilterPending.Background = new SolidColorBrush(_roadmapFilterPendingOnly ? Color.FromRgb(0x1E, 0x40, 0xAF) : Color.FromRgb(0x13, 0x1B, 0x2E));
            BtnRoadmapFilterPending.Foreground = new SolidColorBrush(_roadmapFilterPendingOnly ? Colors.White : Color.FromRgb(0xCB, 0xD5, 0xE1));

            var activeStep = steps[spotlightIdx];
            var activeStatus = statuses[spotlightIdx];

            TxtRoadmapActiveBadge.Text = $"ШАГ {activeStep.Number} / {total}";
            TxtRoadmapActivePhase.Text = activeStep.Phase;
            TxtRoadmapActivePriority.Text = $"• {activeStep.PriorityLabel}";
            TxtRoadmapActiveTitle.Text = activeStep.Title;
            TxtRoadmapActiveWhy.Text = activeStep.WhyNeeded;
            TxtRoadmapActiveWhatToDo.Text = activeStep.WhatToDo;
            BtnRoadmapRunAction.Content = activeStep.ActionButtonText;
            BtnRoadmapOpenSection.Content = $"Открыть: {activeStep.TargetSectionName} →";

            if (activeStatus == RoadmapStepStatus.Done)
            {
                TxtRoadmapActiveStatus.Text = "✅ Выполнено";
                TxtRoadmapActiveStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
                BadgeRoadmapActiveStatus.Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x24, 0x1C));
                BadgeRoadmapActiveStatus.BorderBrush = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81));
                BtnRoadmapToggleDone.Content = "↺ Снять отметку";
            }
            else if (activeStatus == RoadmapStepStatus.Skipped)
            {
                TxtRoadmapActiveStatus.Text = "⏭ Пропущено";
                TxtRoadmapActiveStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
                BadgeRoadmapActiveStatus.Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
                BadgeRoadmapActiveStatus.BorderBrush = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));
                BtnRoadmapToggleDone.Content = "✓ Отметить готовым";
            }
            else
            {
                TxtRoadmapActiveStatus.Text = "⏳ Ожидает выполнения";
                TxtRoadmapActiveStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
                BadgeRoadmapActiveStatus.Background = new SolidColorBrush(Color.FromRgb(0x25, 0x1F, 0x14));
                BadgeRoadmapActiveStatus.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06));
                BtnRoadmapToggleDone.Content = "✓ Отметить готовым";
            }

            BtnRoadmapPrev.IsEnabled = spotlightIdx > 0;
            BtnRoadmapNext.IsEnabled = spotlightIdx < total - 1;

            RoadmapStepsListPanel.Children.Clear();
            for (int i = 0; i < total; i++)
            {
                var step = steps[i];
                var st = statuses[i];
                if (_roadmapFilterPendingOnly && st == RoadmapStepStatus.Done) continue;

                bool isSelected = i == spotlightIdx;
                int capturedIdx = i;
                string capturedAction = step.ActionKey;

                var rowBorder = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                    Background = new SolidColorBrush(isSelected
                        ? Color.FromRgb(0x13, 0x25, 0x42)
                        : st == RoadmapStepStatus.Done
                            ? Color.FromRgb(0x0B, 0x18, 0x15)
                            : Color.FromRgb(0x0B, 0x0F, 0x19)),
                    BorderBrush = new SolidColorBrush(isSelected
                        ? Color.FromRgb(0x3B, 0x82, 0xF6)
                        : st == RoadmapStepStatus.Done
                            ? Color.FromRgb(0x06, 0x5F, 0x46)
                            : Color.FromRgb(0x1E, 0x29, 0x3B))
                };

                rowBorder.MouseLeftButtonUp += (_, _) =>
                {
                    _roadmapActiveIndex = capturedIdx;
                    RefreshRoadmapUi();
                };

                var rowGrid = new Grid();
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var numBadge = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush(st == RoadmapStepStatus.Done
                        ? Color.FromRgb(0x0D, 0x24, 0x1C)
                        : isSelected ? Color.FromRgb(0x1E, 0x40, 0xAF) : Color.FromRgb(0x16, 0x22, 0x35))
                };
                numBadge.Child = new TextBlock
                {
                    Text = st == RoadmapStepStatus.Done ? $"✓ {step.Number}/{total}" : $"{step.Number}/{total}",
                    Foreground = new SolidColorBrush(st == RoadmapStepStatus.Done ? Color.FromRgb(0x34, 0xD3, 0x99) : Colors.White),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold
                };
                Grid.SetColumn(numBadge, 0);
                rowGrid.Children.Add(numBadge);

                var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                textStack.Children.Add(new TextBlock
                {
                    Text = step.Title,
                    Foreground = new SolidColorBrush(st == RoadmapStepStatus.Skipped ? Color.FromRgb(0x94, 0xA3, 0xB8) : Colors.White),
                    FontSize = 12.5,
                    FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                });
                textStack.Children.Add(new TextBlock
                {
                    Text = $"{step.Phase} • {step.PriorityLabel}",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 10.5,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(textStack, 1);
                rowGrid.Children.Add(textStack);

                var quickBtn = new Button
                {
                    Content = st == RoadmapStepStatus.Done ? "Повторить" : "▶ Сделать",
                    Padding = new Thickness(11, 5, 11, 5),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush(st == RoadmapStepStatus.Done ? Color.FromRgb(0x16, 0x22, 0x35) : Color.FromRgb(0x10, 0xB9, 0x81)),
                    Foreground = new SolidColorBrush(st == RoadmapStepStatus.Done ? Color.FromRgb(0x93, 0xC5, 0xFD) : Color.FromRgb(0x04, 0x21, 0x17)),
                    BorderThickness = new Thickness(0)
                };
                quickBtn.Click += async (_, args) =>
                {
                    args.Handled = true;
                    _roadmapActiveIndex = capturedIdx;
                    await ExecuteRoadmapStepActionAsync(capturedAction, steps[capturedIdx].Id);
                };
                HumanTooltipService.Attach(
                    quickBtn,
                    st == RoadmapStepStatus.Done ? $"Повторить шаг {step.Number}" : $"Выполнить шаг {step.Number}",
                    step.WhatToDo);
                Grid.SetColumn(quickBtn, 2);
                rowGrid.Children.Add(quickBtn);

                rowBorder.Child = rowGrid;
                HumanTooltipService.Attach(
                    rowBorder,
                    $"Шаг {step.Number} из {total}: {step.Title}",
                    step.WhyNeeded,
                    "Нажмите на строку, чтобы открыть подробную подсказку сверху.");
                RoadmapStepsListPanel.Children.Add(rowBorder);
            }
        }

        private async Task ExecuteRoadmapStepActionAsync(string actionKey, string stepId)
        {
            switch (actionKey)
            {
                case "create_restore":
                    BtnCreateRestorePoint_Click(this, new RoutedEventArgs());
                    return;

                case "open_ai_audit":
                    BtnAiAudit_Click(this, new RoutedEventArgs());
                    break;

                case "open_bios_guide":
                    BtnBiosOptimizer_Click(this, new RoutedEventArgs());
                    if (!_roadmapStore.ManualDoneIds.Contains(stepId))
                    {
                        _roadmapStore.ManualDoneIds.Add(stepId);
                        _roadmapService.SaveStore(_roadmapStore);
                    }
                    break;

                case "apply_power_vf":
                    BtnApplyVfCurve_Click(this, new RoutedEventArgs());
                    break;

                case "open_drivers_center":
                    _roadmapDriversChecked = true;
                    BtnOpenDevicesUpdatesCenter_Click(this, new RoutedEventArgs());
                    break;

                case "enable_autoboost_antilag":
                    _isSyncingUi = true;
                    ChkAutoBoostWatcher.IsChecked = true;
                    ChkAntiLagGuard.IsChecked = true;
                    _isSyncingUi = false;
                    _autoBoostService.SetEnabled(true);
                    _autoBoostService.SetAntiLagGuardEnabled(true);
                    RefreshGamesHubSummary();
                    AppendLog("[Шаги] Авто-буст при запуске игр и Anti-Lag Guard включены.");
                    break;

                case "disable_gamedvr":
                    await Task.Run(() => _optService.SetGameDvrEnabled(false));
                    _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                    ApplySpecsToUi(_lastSpecs);
                    AppendLog("[Шаги] GameDVR и фоновая запись отключены.");
                    break;

                case "apply_steam_discord_priority":
                    BtnApplySteamDiscordPriority_Click(this, new RoutedEventArgs());
                    return;

                case "measure_and_dns":
                    await RunNetworkTestAsync(saveAsBeforeIfNull: true, forceOverwriteBefore: _beforeNetwork == null);
                    await Task.Run(() =>
                    {
                        try
                        {
                            using var p = Process.Start(new ProcessStartInfo("ipconfig.exe", "/flushdns")
                            {
                                CreateNoWindow = true,
                                UseShellExecute = false
                            });
                            p?.WaitForExit(2000);
                        }
                        catch { }
                    });
                    AppendLog("[Шаги] Замер сети выполнен и кэш DNS очищен (текущий DNS сохранён без принудительного переключения).");
                    UpdateReadinessDisplay();
                    RefreshRoadmapUi();
                    return;

                case "apply_network_tweaks":
                    BtnApplyNetworkTweaks_Click(this, new RoutedEventArgs());
                    return;

                case "disable_mouse_accel":
                    await Task.Run(() => _optService.SetMouseAccelerationDisabled(true));
                    _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                    ApplySpecsToUi(_lastSpecs);
                    AppendLog("[Шаги] Акселерация мыши отключена (Raw Input 1:1).");
                    break;

                case "save_best_autoexec":
                    _activeAutoexecPreset = "best_for_pc";
                    TxtAutoexecEditor.Text = _cs2ConfigService.BuildBestForPcAutoexec(_lastSpecs, _lastNetwork);
                    BtnSaveAutoexecDirect_Click(this, new RoutedEventArgs());
                    return;

                case "apply_steam_launch":
                    BtnApplySteamLaunch_Click(this, new RoutedEventArgs());
                    return;

                case "run_prematch_clean":
                    await RunPreMatchCleanAsync(showDialog: true);
                    return;

                case "launch_cs2":
                    BtnLaunchCS2AndExit_Click(this, new RoutedEventArgs());
                    return;
            }

            UpdateReadinessDisplay();
            RefreshRoadmapUi();
        }

        private async void BtnHubStepAction_Click(object sender, RoutedEventArgs e)
        {
            var steps = PreMatchRoadmapService.Steps;
            var ctx = BuildRoadmapLiveContext();
            var statuses = steps.Select(s => PreMatchRoadmapService.EvaluateStatus(s, _roadmapStore, ctx)).ToList();
            int firstPendingIdx = statuses.FindIndex(st => st == RoadmapStepStatus.Pending);

            if (firstPendingIdx < 0)
            {
                BtnLaunchCS2AndExit_Click(this, new RoutedEventArgs());
                return;
            }

            _roadmapActiveIndex = firstPendingIdx;
            await ExecuteRoadmapStepActionAsync(steps[firstPendingIdx].ActionKey, steps[firstPendingIdx].Id);
        }

        private void BtnHubStepNext_Click(object sender, RoutedEventArgs e)
        {
            var steps = PreMatchRoadmapService.Steps;
            var ctx = BuildRoadmapLiveContext();
            var statuses = steps.Select(s => PreMatchRoadmapService.EvaluateStatus(s, _roadmapStore, ctx)).ToList();
            int firstPendingIdx = statuses.FindIndex(st => st == RoadmapStepStatus.Pending);
            if (firstPendingIdx >= 0)
            {
                var step = steps[firstPendingIdx];
                if (!_roadmapStore.SkippedIds.Contains(step.Id))
                    _roadmapStore.SkippedIds.Add(step.Id);
                _roadmapService.SaveStore(_roadmapStore);
                _roadmapActiveIndex = Math.Min(steps.Count - 1, firstPendingIdx + 1);
            }
            RefreshRoadmapUi();
        }

        private async void BtnRoadmapRunAction_Click(object sender, RoutedEventArgs e)
        {
            var steps = PreMatchRoadmapService.Steps;
            var step = steps[Math.Clamp(_roadmapActiveIndex, 0, steps.Count - 1)];
            await ExecuteRoadmapStepActionAsync(step.ActionKey, step.Id);
        }

        private void BtnRoadmapOpenSection_Click(object sender, RoutedEventArgs e)
        {
            var steps = PreMatchRoadmapService.Steps;
            var step = steps[Math.Clamp(_roadmapActiveIndex, 0, steps.Count - 1)];
            SwitchSection(step.TargetSection);
        }

        private void BtnRoadmapToggleDone_Click(object sender, RoutedEventArgs e)
        {
            var steps = PreMatchRoadmapService.Steps;
            var step = steps[Math.Clamp(_roadmapActiveIndex, 0, steps.Count - 1)];
            var ctx = BuildRoadmapLiveContext();
            var curStatus = PreMatchRoadmapService.EvaluateStatus(step, _roadmapStore, ctx);

            if (curStatus == RoadmapStepStatus.Done)
            {
                _roadmapStore.ManualDoneIds.RemoveAll(id => id == step.Id);
                _roadmapStore.SkippedIds.RemoveAll(id => id == step.Id);
            }
            else
            {
                _roadmapStore.SkippedIds.RemoveAll(id => id == step.Id);
                if (!_roadmapStore.ManualDoneIds.Contains(step.Id))
                    _roadmapStore.ManualDoneIds.Add(step.Id);
                if (_roadmapActiveIndex < steps.Count - 1)
                    _roadmapActiveIndex++;
            }

            _roadmapService.SaveStore(_roadmapStore);
            RefreshRoadmapUi();
        }

        private void BtnRoadmapSkip_Click(object sender, RoutedEventArgs e)
        {
            var steps = PreMatchRoadmapService.Steps;
            var step = steps[Math.Clamp(_roadmapActiveIndex, 0, steps.Count - 1)];
            _roadmapStore.ManualDoneIds.RemoveAll(id => id == step.Id);
            if (!_roadmapStore.SkippedIds.Contains(step.Id))
                _roadmapStore.SkippedIds.Add(step.Id);
            _roadmapService.SaveStore(_roadmapStore);
            if (_roadmapActiveIndex < steps.Count - 1)
                _roadmapActiveIndex++;
            RefreshRoadmapUi();
        }

        private void BtnRoadmapPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_roadmapActiveIndex > 0) _roadmapActiveIndex--;
            RefreshRoadmapUi();
        }

        private void BtnRoadmapNext_Click(object sender, RoutedEventArgs e)
        {
            if (_roadmapActiveIndex < PreMatchRoadmapService.Steps.Count - 1) _roadmapActiveIndex++;
            RefreshRoadmapUi();
        }

        private void BtnRoadmapFilterAll_Click(object sender, RoutedEventArgs e)
        {
            _roadmapFilterPendingOnly = false;
            RefreshRoadmapUi();
        }

        private void BtnRoadmapFilterPending_Click(object sender, RoutedEventArgs e)
        {
            _roadmapFilterPendingOnly = true;
            RefreshRoadmapUi();
        }

        private void BtnRoadmapReset_Click(object sender, RoutedEventArgs e)
        {
            _roadmapStore.ManualDoneIds.Clear();
            _roadmapStore.SkippedIds.Clear();
            _roadmapService.SaveStore(_roadmapStore);
            _roadmapActiveIndex = 0;
            RefreshRoadmapUi();
            AppendLog("[Шаги] Отметки прогресса подготовки к матчу сброшены.");
        }

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                MaxHeight = SystemParameters.WorkArea.Height + 14;
                MaxWidth = SystemParameters.WorkArea.Width + 14;
                RootGrid.Margin = new Thickness(22);
                BtnMaximize.Content = "❐";
            }
            else
            {
                MaxHeight = double.PositiveInfinity;
                MaxWidth = double.PositiveInfinity;
                RootGrid.Margin = new Thickness(16);
                BtnMaximize.Content = "□";
            }

            Dispatcher.BeginInvoke(new Action(UpdateResponsiveWrapping));
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (_autoBoostService.IsEnabled || _autoBoostService.AntiLagGuardEnabled)
            {
                Hide();
                _trayService?.ShowHiddenToTrayNotice();
            }
            else
            {
                PerformFullExit(restoreBackgroundGuards: true);
            }
        }
    }
}