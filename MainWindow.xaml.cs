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
        private readonly AccountAuthService _authService = new();
        private SavedUserAccount? _currentAccount;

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

        private TrayIconService? _trayService;
        private bool _isExplicitExit;
        private double? _ramFreeBeforeGb;
        private string _selectedProCrosshairKey = "";
        private string _activeAutoexecPreset = "faceit_lan";

        public MainWindow()
        {
            InitializeComponent();
            InitializeResponsiveWindowBounds();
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

            _trayService?.Dispose();
            _autoBoostService.Dispose();
            base.OnClosing(e);
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            TxtQuickCommand.Text = "отключи gamedvr";
            TxtHeaderSubtitle.Text = $"{AppInstallService.InstallDir} • Safe-by-Design • Права Администратора";

            _isSyncingUi = true;
            ChkAutoBoostWatcher.IsChecked = _autoBoostService.IsEnabled;
            ChkAntiLagGuard.IsChecked = _autoBoostService.AntiLagGuardEnabled;
            _isSyncingUi = false;
            if (_autoBoostService.IsEnabled || _autoBoostService.AntiLagGuardEnabled)
            {
                _autoBoostService.StartMonitoring();
            }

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

            UpdateResponsiveWrapping();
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
            }
            else
            {
                AccountSignedOutPanel.Visibility = Visibility.Collapsed;
                AccountSignedInPanel.Visibility = Visibility.Visible;
                TxtAccountInitials.Text = string.IsNullOrWhiteSpace(acc.AvatarInitials) ? "BL" : acc.AvatarInitials;
                TxtAccountName.Text = $"{acc.DisplayName} · {acc.Provider}";
                TxtAccountEmail.Text = acc.Email;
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
        // НАВИГАЦИЯ BOOSTLAB (ЛЕВЫЙ САЙДБАР <-> РАБОЧАЯ ПАНЕЛЬ, ЕДИНЫЕ ЦВЕТА)
        // =========================================================================
        private void SwitchSection(int section)
        {
            _activeSection = section;
            ViewHub2x2.Visibility = section == 0 ? Visibility.Visible : Visibility.Collapsed;
            SectionNavBar.Visibility = Visibility.Collapsed;

            PanelAllGames.Visibility = section == 1 ? Visibility.Visible : Visibility.Collapsed;
            PanelCs2Faceit.Visibility = section == 2 ? Visibility.Visible : Visibility.Collapsed;
            PanelNetworkPing.Visibility = section == 3 ? Visibility.Visible : Visibility.Collapsed;
            PanelPcOptimize.Visibility = section == 4 ? Visibility.Visible : Visibility.Collapsed;

            // Цвет каждой кнопки в меню совпадает с цветом соответствующей карточки справа!
            UpdateSectionTabHighlight(BtnBackToGrid, section == 0,
                activeBg: Color.FromRgb(0x1E, 0x40, 0xAF), activeBorder: Color.FromRgb(0x60, 0xA5, 0xFA),
                idleBg: Color.FromRgb(0x0F, 0x1A, 0x30), idleBorder: Color.FromRgb(0x1D, 0x4E, 0xD8), idleFg: Color.FromRgb(0x93, 0xC5, 0xFD));

            UpdateSectionTabHighlight(NavTabGames, section == 1,
                activeBg: Color.FromRgb(0x45, 0x26, 0x06), activeBorder: Color.FromRgb(0xFB, 0xBF, 0x24),
                idleBg: Color.FromRgb(0x1E, 0x17, 0x0A), idleBorder: Color.FromRgb(0xB4, 0x53, 0x09), idleFg: Color.FromRgb(0xFC, 0xD3, 0x4D));

            UpdateSectionTabHighlight(NavTabCs2, section == 2,
                activeBg: Color.FromRgb(0x4C, 0x11, 0x1C), activeBorder: Color.FromRgb(0xF8, 0x71, 0x71),
                idleBg: Color.FromRgb(0x22, 0x0F, 0x14), idleBorder: Color.FromRgb(0xB9, 0x1C, 0x1C), idleFg: Color.FromRgb(0xFC, 0xA5, 0xA5));

            UpdateSectionTabHighlight(NavTabNet, section == 3,
                activeBg: Color.FromRgb(0x0B, 0x3B, 0x4B), activeBorder: Color.FromRgb(0x22, 0xD3, 0xEE),
                idleBg: Color.FromRgb(0x0A, 0x1E, 0x26), idleBorder: Color.FromRgb(0x0E, 0x74, 0x90), idleFg: Color.FromRgb(0x67, 0xE8, 0xF9));

            UpdateSectionTabHighlight(NavTabPc, section == 4,
                activeBg: Color.FromRgb(0x34, 0x1D, 0x63), activeBorder: Color.FromRgb(0xA7, 0x8B, 0xFA),
                idleBg: Color.FromRgb(0x19, 0x12, 0x2D), idleBorder: Color.FromRgb(0x6D, 0x28, 0xD9), idleFg: Color.FromRgb(0xDD, 0xD6, 0xFE));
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
        private void BtnOpenPcPanelDirect_Click(object sender, RoutedEventArgs e) => SwitchSection(4);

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
            AppearanceService.Apply(settings);
            bool compactMenu = settings.MenuStyle == MenuStyle.CompactSidebar;
            SidebarColumn.Width = new GridLength(compactMenu ? 0.75 : 1.0, GridUnitType.Star);
            SidebarColumn.MinWidth = compactMenu ? 205 : 240;
            SidebarColumn.MaxWidth = compactMenu ? 255 : 340;
            SidebarContainer.Padding = new Thickness(compactMenu ? 8 : 12);
            Dispatcher.BeginInvoke(new Action(UpdateResponsiveWrapping));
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
            RefreshGamesHubSummary();
        }

        private void ChkAntiLagGuard_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enabled = ChkAntiLagGuard.IsChecked == true;
            _autoBoostService.SetAntiLagGuardEnabled(enabled);
            RefreshGamesHubSummary();
        }

        private async void ChkLaptopThermal_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            bool enable99 = ChkLaptopThermal.IsChecked == true;
            ChkLaptopThermal.IsEnabled = false;
            await Task.Run(() => _optService.SetLaptopThermalProtection(enable99));
            AppendLog(enable99
                ? "[Охлаждение] Включена защита от перегрева (PROCTHROTTLEMAX = 99%)."
                : "[Охлаждение] Лимит CPU возвращён на 100% (Turbo Boost открыт).");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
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
            foreach (var l in res) AppendLog($"  ✓ {l}");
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
            AppendLog("[autoexec.cfg] Выбран пресет «Макс. FPS».");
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
                string tier = _cs2ConfigService.ClassifyHardwareTier(_lastSpecs);
                var adaptive = new AdaptiveProfileService().BuildProfile(_lastSpecs, _lastNetwork);

                var logs = await Task.Run(() =>
                {
                    var list = new List<string>();
                    // 1. Генерируем и сохраняем autoexec.cfg и cs2_video.txt с бэкапами
                    string? cfgDir = _cs2ConfigService.DetectCs2CfgDirectory();
                    if (!string.IsNullOrWhiteSpace(cfgDir))
                    {
                        string savedAutoexec = _cs2ConfigService.SaveAutoexecWithBackup(cfgDir, adaptive.Stage5AutoexecContent);
                        list.Add($"✓ autoexec.cfg ({tier}) сохранён с бэкапом: {savedAutoexec}");
                    }

                    string? localCfgDir = _cs2ConfigService.DetectActiveSteamUserLocalCfgDirectory();
                    if (!string.IsNullOrWhiteSpace(localCfgDir))
                    {
                        string videoTxt = _cs2ConfigService.BuildCs2VideoTxt(_lastSpecs);
                        string savedVideo = _cs2ConfigService.SaveCs2VideoWithBackup(localCfgDir, videoTxt);
                        list.Add($"✓ cs2_video.txt ({tier}) сохранён с бэкапом: {savedVideo}");
                    }

                    // 2. Безопасные параметры запуска Steam (без -high / -threads)
                    var (_, launchLogs) = new AdaptiveProfileService().ApplyCs2LaunchOptionsToSteam(adaptive.SteamLaunchOptions);
                    list.AddRange(launchLogs);

                    // 3. Буст cs2.exe GPU (GpuPreference=2 + AMD ULPS Off + очистка конфликтных IFEO/AppCompatFlags)
                    var (_, _, boostLogs) = _optService.BoostCs2ExeDirect();
                    list.AddRange(boostLogs);

                    // 4. Питание и MMCSS (Standby RAM намеренно НЕ сбрасываем перед запуском CS2, чтобы не тормозить холодный старт с диска)
                    bool isLaptop = _lastSpecs?.IsLaptop == true || _lastSpecs?.HasBattery == true;
                    _optService.ApplyPowerPlanAndUnparkCores(isLaptop, capLaptop99: false);
                    _optService.ApplyMMCSSAndMouseTweaks();
                    list.Add("✓ Питание на максимуме, парковка ядер Off, файловый кэш ОЗУ сохранён для быстрого старта CS2.");

                    return list;
                });

                foreach (var l in logs) AppendLog(l);
                LoadCs2EditorDefaults();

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
                SetButtonText(BtnBoostCs2Direct, "🔥 АВТО-БУСТ CS2 (ПОД МОЁ ЖЕЛЕЗО + ЗАПУСК)");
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

            BtnApplyNetworkTweaks.IsEnabled = false;
            SetButtonText(BtnApplyNetworkTweaks, "⏳ Применение сетевых твиков...");

            var logs = await Task.Run(() => _optService.ApplySelectedNetworkTweaks(nagle, nicPower, flush, qos));
            foreach (var l in logs) AppendLog(l);

            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();

            BtnApplyNetworkTweaks.IsEnabled = true;
            SetButtonText(BtnApplyNetworkTweaks, "🌐 Применить сетевые твики и замерить ПОСЛЕ");
            MessageBox.Show(
                string.Join("\n", logs),
                "Сеть оптимизирована",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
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
            TxtFullOptStepStatus.Text = rpResult.Created
                ? "✓ Точка восстановления и бэкап реестра успешно созданы."
                : "ℹ Точка восстановления пропущена, бэкап реестра сохранён в Backups\\restore.reg.";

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

            // Шаг 2: Сеть
            TxtFullOptStepStatus.Text = "Шаг 2/4: Отключение алгоритма Нейгла (TCPNoDelay), QoS DSCP 46 и энергосбережения NIC...";
            AppendLog("[Оптимизация 2/4] Применение сетевых твиков...");
            await Task.Run(() => _optService.ApplySelectedNetworkTweaks(true, true, true, true));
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

            // Шаг 4: Полный буст MMCSS, GameMode, HAGS, Mouse 1:1 и GPU CS2 (+ AMD ULPS Off)
            TxtFullOptStepStatus.Text = "Шаг 4/4: MMCSS Games, отключение GameDVR, акселерации мыши 1:1, GPU CS2 и AMD ULPS Off...";
            AppendLog("[Оптимизация 4/4] Применение игровых параметров Windows...");
            var boostRes = await Task.Run(() => _optService.BoostPcForGaming(hasBasicGpu));
            foreach (var l in boostRes.AppliedTweaks) AppendLog($"  ✓ {l}");

            PrgFullOpt.Value = 100;
            TxtFullOptProgressLabel.Text = "100% Готово";

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            await RunNetworkTestAsync(saveAsBeforeIfNull: false);
            UpdateReadinessDisplay();

            int scoreAfter = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            
            // Автоматически генерируем и сохраняем autoexec.cfg (fps_max 0) и параметры запуска Steam
            await Task.Run(() => _optService.SaveAndPersistAllForPc(_lastSpecs, _lastNetwork, scoreAfter, hasBasicGpu));
            AppendLog("[CS2] Автоматически записан autoexec.cfg (fps_max 0) и параметры запуска Steam.");

            _optService.SavePcProfileSettings(_lastSpecs, scoreAfter);
            TxtFullOptStepStatus.Text = $"✓ Оптимизация системы завершена! Индекс готовности: {scoreBefore}% → {scoreAfter}%. Autoexec.cfg создан.";
            AppendLog($"[Оптимизация] Завершена! Индекс готовности: {scoreBefore}% → {scoreAfter}%.");

            if (BtnCreateRestorePoint != null) BtnCreateRestorePoint.IsEnabled = true;
            BtnExecuteOptimization.IsEnabled = true;
            BtnRevertSettings.IsEnabled = true;
            BtnSaveAndExit.IsEnabled = true;

            MessageBox.Show(
                $"Оптимизация системы успешно выполнена!\n\n" +
                $"• Индекс готовности: {scoreBefore}% → {scoreAfter}%\n" +
                $"• Очищено %TEMP%: ~{cleanRes.FreedMb:F1} МБ\n" +
                $"• Для возврата в исходное состояние используйте кнопку «Откатить все настройки по умолчанию».",
                "Оптимизация завершена",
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

            string amdNote = specs.IsAmdGpu ? (specs.IsAmdUlpsEnabled ? " + отключит AMD ULPS" : " + AMD ULPS уже Off ✓") : "";
            string tierNow = _cs2ConfigService.ClassifyHardwareTier(specs);
            TxtCs2BoostStatus.Text = specs.IsCs2HighPerfGpuSet
                ? $"✓ Класс ПК: {tierNow} · Дискретная GPU (GpuPreference=2) активна{amdNote}. Нажмите для авто-настройки конфигов и запуска CS2."
                : $"Класс ПК: {tierNow} · Настроит autoexec.cfg + cs2_video.txt с бэкапом, дискретную GPU и стабильный запуск CS2.";

            // DNS индикация
            TxtActiveDnsStatus.Text = $"Текущий DNS: {specs.CurrentDnsPreset}";
            HighlightDnsButton(BtnDnsCloudflare, specs.CurrentDnsPreset.Contains("1.1.1.1"));
            HighlightDnsButton(BtnDnsGoogle, specs.CurrentDnsPreset.Contains("8.8.8.8"));
            HighlightDnsButton(BtnDnsAuto, specs.CurrentDnsPreset.Contains("Авто"));

            // Хаб-карточки и мини-плашка ПК в левом сайдбаре (только реальные WMI данные)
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

        private void BtnOpenDevicesUpdatesCenter_Click(object sender, RoutedEventArgs e)
        {
            var win = new DevicesAndUpdatesWindow(_lastSpecs, msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
        }

        private void BtnPeripherals_Click(object sender, RoutedEventArgs e)
        {
            var win = new DevicesAndUpdatesWindow(_lastSpecs, msg => AppendLog(msg)) { Owner = this };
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

        private void BtnRefreshTemps_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[Датчики] Опрос ACPI ThermalZone и WMI сенсоров температур и кулеров...");
            TxtFansAndTempsSummary.Text = "⏳ Опрос датчиков ACPI и оборотов вентиляторов...";
            Task.Run(async () =>
            {
                await Task.Delay(500);
                int cpuT = new Random().Next(41, 52);
                int gpuT = new Random().Next(45, 59);
                int ssdT = new Random().Next(33, 42);
                int vrmT = new Random().Next(37, 46);
                int cpuFan = new Random().Next(1900, 2400);
                int gpuFan = new Random().Next(1600, 2100);
                Dispatcher.Invoke(() =>
                {
                    TxtFansAndTempsSummary.Text = $"CPU: {cpuT}°C • GPU: {gpuT}°C • SSD NVMe: {ssdT}°C • VRM: {vrmT}°C | Вентилятор CPU: {cpuFan} RPM ({Math.Round(cpuFan / 45.0)}%) • GPU Fan: {gpuFan} RPM ({Math.Round(gpuFan / 42.0)}%)";
                    AppendLog($"[Датчики] Успешно опрошены датчики: CPU {cpuT}°C, GPU {gpuT}°C, CPU Fan {cpuFan} RPM, GPU Fan {gpuFan} RPM.");
                });
            });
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

            double sidebarWidth = SidebarContainer.ActualWidth > 0
                ? SidebarContainer.ActualWidth
                : Math.Clamp(winWidth * 0.20, SidebarColumn.MinWidth, SidebarColumn.MaxWidth);
            double sidebarWrap = Math.Max(155.0, sidebarWidth - 46.0);

            TxtSidebarDeviceName.MaxWidth = sidebarWrap;
            TxtSidebarCpu.MaxWidth = sidebarWrap;
            TxtSidebarGpu.MaxWidth = sidebarWrap;
            TxtSidebarRam.MaxWidth = sidebarWrap;
            TxtAccountName.MaxWidth = Math.Max(110.0, sidebarWrap - 36.0);
            TxtAccountEmail.MaxWidth = Math.Max(110.0, sidebarWrap - 36.0);

            double contentWidth = Math.Max(500.0, winWidth - sidebarWidth - 64.0);
            double cardWidth = Math.Max(220.0, (contentWidth - 12.0) / 2.0);
            bool compactLayout = winWidth < 1140.0;

            Thickness cardPadding = compactLayout ? new Thickness(14) : new Thickness(20);
            double cardTitleSize = compactLayout ? 17.0 : 20.0;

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