using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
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

        private HardwareSpecsResult? _lastSpecs;
        private NetworkJitterResult? _lastNetwork;
        private ReleaseCheckResult? _latestReleaseCache;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            TxtQuickCommand.Text = "отключи gamedvr";
            await RunInitialDiagnosticsAsync();
        }

        private List<DetectedDeviceInfo> _lastDevices = new();

        private async Task RunInitialDiagnosticsAsync()
        {
            AppendLog("[Diag] Сканирование железа, BIOS, GameDVR, HAGS, схемы питания и ОЗУ...");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);

            await RunNetworkTestAsync();
            UpdateReadinessDisplay();

            _lastDevices = await _driverService.ScanAllDevicesAsync();
            int issueDevices = _lastDevices.Count(d => d.NeedsAttention);

            var driverState = await _driverService.CheckDriversAsync();
            if (driverState.HasUpdates)
            {
                TxtDriverIcon.Text = "▲";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("WarningAmber");
                TxtDriverSummary.Text = $"Устройств: {_lastDevices.Count} | Доступно {driverState.Updates.Count} WHQL обновлений: {string.Join(", ", driverState.DeviceNames)}";
                BtnUpdateDrivers.Visibility = Visibility.Visible;
            }
            else if (issueDevices > 0)
            {
                TxtDriverIcon.Text = "!";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("DangerRed");
                TxtDriverSummary.Text = $"Распознано устройств: {_lastDevices.Count} · ВНИМАНИЕ: {issueDevices} без/со старым драйвером (откройте «Все драйверы»)";
            }
            else
            {
                TxtDriverIcon.Text = "✓";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                TxtDriverSummary.Text = $"Распознано устройств (от мыши до монитора): {_lastDevices.Count} · GPU {_lastSpecs.GpuDriverVersion} · WHQL актуален";
            }

            _ = PrefetchLatestReleaseInfoAsync();
        }

        private async Task PrefetchLatestReleaseInfoAsync()
        {
            try
            {
                string repo = _updateService.GetEffectiveRepo();
                _latestReleaseCache = await _updateService.CheckLatestReleaseAsync(repo);
                if (_latestReleaseCache.Success)
                {
                    string lastCommit = _latestReleaseCache.RecentCommits.Count > 0
                        ? _latestReleaseCache.RecentCommits[0].Message
                        : _latestReleaseCache.ReleaseName;
                    BtnUpdateInfo.ToolTip = $"Последнее обновление: {_latestReleaseCache.PublishedLocalFormatted} ({_latestReleaseCache.RelativeAgeText})\nЧто нового: {lastCommit}\n\nНажмите, чтобы открыть полное описание.";
                    if (_latestReleaseCache.IsNewer)
                    {
                        BtnUpdateInfo.Content = "📋!";
                        BtnUpdateInfo.Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                        BtnUpdateInfo.Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x12));
                        AppendLog($"[Updater] Доступно обновление на GitHub ({_latestReleaseCache.PublishedLocalFormatted}): {lastCommit}");
                    }
                }
            }
            catch { }
        }

        private async Task RunNetworkTestAsync()
        {
            BtnRetestNetwork.IsEnabled = false;
            PrgNetworkTest.IsIndeterminate = true;
            AppendLog("[Network] Отправка 15 ICMP-зондов до игровых узлов Valve...");

            _lastNetwork = await _jitterService.Run15ProbeJitterTestAsync();
            PrgNetworkTest.IsIndeterminate = false;
            PrgNetworkTest.Value = 100;

            if (_lastNetwork.SuccessfulProbes == 0)
            {
                TxtAvgPing.Text = "Ошибка";
                TxtJitter.Text = "--";
                TxtPacketLoss.Text = "100%";
                TxtNetworkVerdict.Text = "ICMP-пакеты заблокированы брандмауэром или отсутствует сеть.";
            }
            else
            {
                TxtAvgPing.Text = $"{_lastNetwork.AvgPing:F1} ms";
                TxtJitter.Text = $"±{_lastNetwork.Jitter:F2} ms";
                TxtPacketLoss.Text = $"{_lastNetwork.PacketLossPercent:F1}%";

                if (_lastNetwork.Jitter > 2.5 || _lastNetwork.PacketLossPercent > 0)
                {
                    TxtJitter.Foreground = (SolidColorBrush)FindResource("WarningAmber");
                    TxtNetworkVerdict.Text = $"Узел {_lastNetwork.TargetHost}: высокий джиттер/потери. Нужен кабель или QoS DSCP 46.";
                }
                else
                {
                    TxtJitter.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                    TxtNetworkVerdict.Text = $"Узел {_lastNetwork.TargetHost}: тракт стабилен для sub-tick регистрации.";
                }
            }

            BtnRetestNetwork.IsEnabled = true;
        }

        private void UpdateReadinessDisplay()
        {
            if (_lastSpecs == null) return;
            int score = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            TxtReadinessScore.Text = $"{score}%";
            int predicted = Math.Min(98, score + (_lastSpecs.IsUltimatePowerActive ? 8 : 22) + (_lastSpecs.IsNetworkThrottled ? 12 : 0));
            TxtPredictedScore.Text = score >= 90 ? "Система близка к идеалу" : $"Прогноз после твика: {predicted}%";
        }

        private async void BtnExecuteOptimization_Click(object sender, RoutedEventArgs e)
        {
            BtnExecuteOptimization.IsEnabled = false;
            BtnRevertSettings.IsEnabled = false;

            await ExecuteStepAsync(1, TxtStep1Icon, "Создание Backups/restore.reg и restore_state.json",
                () => _backupService.CreateFullBackup());

            await ExecuteStepAsync(2, TxtStep2Icon, "Активация Ultimate Performance и отключение парковки ядер CPU",
                () => _optService.ApplyPowerPlanAndUnparkCores());

            await ExecuteStepAsync(3, TxtStep3Icon, "Отключение NetworkThrottling, энергосбережения NIC, QoS DSCP 46 и DNS Flush",
                () => _optService.ApplyNetworkQoSOptimizations());

            var runningHeavyApps = _optService.GetRunningHeavyUserApps();
            bool closeHeavyApps = false;
            if (runningHeavyApps.Count > 0)
            {
                var res = MessageBox.Show(
                    $"Обнаружены фоновые программы, потребляющие ОЗУ/сеть:\n{string.Join(", ", runningHeavyApps)}\n\nМягко закрыть их перед очисткой кэша памяти?",
                    "Подтверждение пользователя", MessageBoxButton.YesNo, MessageBoxImage.Question);
                closeHeavyApps = res == MessageBoxResult.Yes;
            }

            await ExecuteStepAsync(4, TxtStep4Icon, "Очистка кэша Standby List (NtSetSystemInformation) и освобождение ОЗУ",
                () => _optService.CleanMemoryStandbyList(closeHeavyApps));

            await ExecuteStepAsync(5, TxtStep5Icon, "Настройка MMCSS Games, Raw Input и отключение GameDVR",
                () => _optService.ApplyMMCSSAndMouseTweaks());

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();
            AppendLog("[Success] Все безопасные настройки применены. 0% нагрузки в фоне.");

            BtnExecuteOptimization.Visibility = Visibility.Collapsed;
            BtnLaunchCS2AndExit.Visibility = Visibility.Visible;
            BtnRevertSettings.IsEnabled = true;
        }

        private async void BtnFixAllDefects_Click(object sender, RoutedEventArgs e)
        {
            BtnFixAllDefects.IsEnabled = false;
            BtnExecuteOptimization.IsEnabled = false;
            bool hasBasicGpu = _lastSpecs?.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase) ?? false;

            AppendLog("[Auto-Fix] Запуск комплексного устранения всех найденных дефектов...");
            await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                _optService.FixAllDetectedDefects(hasBasicGpu);
            });

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            await RunNetworkTestAsync();
            UpdateReadinessDisplay();

            AppendLog("[Auto-Fix] Программно устраняемые дефекты исправлены (Питание, Сеть/QoS/DNS, GameDVR/GameMode/HAGS, ОЗУ).");

            if (_lastSpecs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase))
            {
                var openUpd = MessageBox.Show(
                    "Системные дефекты устранены!\n\nОстался 1 аппаратный дефект: активен «Базовый видеоадаптер (Майкрософт)» без видеодрайвера NVIDIA/AMD.\nОткрыть Центр обновления Windows и Диспетчер устройств для установки видеодрайвера?",
                    "Требуется видеодрайвер",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (openUpd == MessageBoxResult.Yes)
                {
                    try { Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true }); } catch { }
                    try { Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true }); } catch { }
                }
            }

            BtnFixAllDefects.IsEnabled = true;
            BtnExecuteOptimization.Visibility = Visibility.Collapsed;
            BtnLaunchCS2AndExit.Visibility = Visibility.Visible;
        }

        private void ApplySpecsToUi(HardwareSpecsResult specs)
        {
            TxtCpu.Text = $"CPU: {specs.Cpu} ({specs.CpuCores} физ. / {specs.LogicalProcessors} лог.)";
            TxtGpu.Text = $"GPU: {specs.Gpu} ({specs.Vram}) [Drv {specs.GpuDriverVersion}]";
            TxtGpu.Foreground = specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase)
                ? (SolidColorBrush)FindResource("DangerRed")
                : (SolidColorBrush)FindResource("TextPrimary");

            TxtRam.Text = $"RAM: {specs.RamTotalGb} GB ({specs.RamSpeedMhz} MHz, свободно {specs.RamFreeGb:F1} GB) · C: {specs.SystemDriveFreeGb} GB";
            TxtBiosInfo.Text = $"Плата: {specs.Motherboard} | BIOS: {specs.BiosVersion}";
            TxtGamingFlags.Text = $"Питание: {specs.ActivePowerSchemeName} | GameDVR: {(specs.GameDvrEnabled ? "Вкл(лаг)" : "Выкл")} | HAGS: {(specs.HagsEnabled ? "Вкл" : "Выкл")} | Троттлинг: {(specs.IsNetworkThrottled ? "Да" : "Нет")}";
            TxtNetworkType.Text = $"Сеть: {specs.NetworkType} ({specs.NetworkAdapterName})";
            TxtNetworkWarning.Text = specs.NetworkType == "Wi-Fi"
                ? "Wi-Fi дает скачки джиттера и потери пакетов. По возможности подключите Ethernet."
                : "";
        }

        private async Task ExecuteStepAsync(int stepNum, System.Windows.Controls.TextBlock icon, string desc, Action action)
        {
            icon.Text = "⏳";
            icon.Foreground = (SolidColorBrush)FindResource("AccentGold");
            AppendLog($"[Step {stepNum}/5] {desc}...");
            await Task.Run(action);
            icon.Text = "✓";
            icon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
        }

        private async void BtnRunQuickCommand_Click(object sender, RoutedEventArgs e)
        {
            await RunQuickCommandFromInputAsync();
        }

        private async void TxtQuickCommand_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await RunQuickCommandFromInputAsync();
            }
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

            var confirm = MessageBox.Show(
                $"{proposal.Title}\n\n{proposal.Description}\n\nКоманда:\n{proposal.CommandPreview}\n\nВыполнить сейчас?",
                "Подтверждение команды (Safe-by-Design)",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnRunQuickCommand.IsEnabled = false;
            AppendLog($"[Command] Запуск: {proposal.Title}...");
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
            })
            {
                Owner = this
            };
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
            })
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnMouseTest_Click(object sender, RoutedEventArgs e)
        {
            var win = new MousePollingWindow((hz, avgFps, low1) =>
            {
                TxtBenchSummary.Text = $"Мышь: {hz} Hz | Экран/Кадры: {avgFps} FPS (1% Low: {low1})";
                AppendLog($"[Bench] Мышь: {hz} Hz | FPS: {avgFps} (1% Low: {low1})");
            })
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnCs2Config_Click(object sender, RoutedEventArgs e)
        {
            var win = new Cs2ConfigWindow(_lastSpecs, _lastNetwork, msg => AppendLog(msg))
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnOpenDeviceMgr_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true });
                AppendLog("[System] Открыт Диспетчер устройств (проверьте раздел Видеоадаптеры).");
            }
            catch (Exception ex)
            {
                AppendLog($"[System] Не удалось открыть Диспетчер устройств: {ex.Message}");
            }
        }

        private void BtnBiosOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new BiosOptimizerWindow(_lastSpecs, msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
        }

        private void BtnCs2FpsOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new Cs2FpsOptimizerWindow(msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
        }

        private void BtnNetworkOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new NetworkOptimizerWindow(msg => AppendLog(msg)) { Owner = this };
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
            })
            { Owner = this };
            win.ShowDialog();
        }

        private async void BtnUpdateDrivers_Click(object sender, RoutedEventArgs e)
        {
            BtnUpdateDrivers.IsEnabled = false;
            PrgDriverUpdate.Visibility = Visibility.Visible;
            AppendLog("[Driver Center] Скачивание и установка WHQL пакетов через Windows Update API...");

            bool ok = await _driverService.DownloadAndInstallPendingDriversAsync(
                p => Dispatcher.Invoke(() => PrgDriverUpdate.Value = p));

            PrgDriverUpdate.Visibility = Visibility.Collapsed;
            if (ok)
            {
                BtnUpdateDrivers.Visibility = Visibility.Collapsed;
                TxtDriverIcon.Text = "✓";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                TxtDriverSummary.Text = "WHQL-драйверы успешно установлены через Microsoft.Update.Session.";
                AppendLog("[Driver Center] Установка WHQL драйверов завершена.");
            }
            else
            {
                BtnUpdateDrivers.IsEnabled = true;
                AppendLog("[Driver Center] Не удалось установить часть обновлений (возможно, требуется перезагрузка).");
            }
        }

        private void BtnLaunchCS2AndExit_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "steam://rungameid/730", UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось запустить Steam: {ex.Message}", "CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            Environment.Exit(0);
        }

        private async void BtnRevertSettings_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Восстановить исходные параметры Windows из Backups?", "Откат настроек", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                AppendLog("[Revert] Восстановление реестра, схемы питания и параметров NIC...");
                await Task.Run(() => _backupService.RevertFullBackup());
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
                BtnExecuteOptimization.Visibility = Visibility.Visible;
                BtnExecuteOptimization.IsEnabled = true;
                BtnLaunchCS2AndExit.Visibility = Visibility.Collapsed;
                MessageBox.Show("Исходные настройки успешно восстановлены.", "CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnUpdateInfo_Click(object sender, RoutedEventArgs e)
        {
            var win = new UpdateInfoWindow(_updateService, _latestReleaseCache, msg => AppendLog(msg), RunUpdateFlowAsync)
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private async void BtnUpdateApp_Click(object sender, RoutedEventArgs e)
        {
            await RunUpdateFlowAsync();
        }

        private async Task RunUpdateFlowAsync()
        {
            string? repo = _updateService.GetSavedRepo();
            if (string.IsNullOrWhiteSpace(repo))
            {
                repo = PromptForGitHubRepo(_updateService.GetEffectiveRepo());
                if (string.IsNullOrWhiteSpace(repo)) return;
                _updateService.SaveRepo(repo);
            }

            BtnUpdateApp.IsEnabled = false;
            BtnUpdateApp.Content = "Проверка...";
            AppendLog($"[Updater] Проверка обновлений в GitHub ({repo})...");

            try
            {
                var info = await _updateService.CheckLatestReleaseAsync(repo);
                _latestReleaseCache = info;
                if (!info.Success)
                {
                    AppendLog($"[Updater] {info.ErrorMessage}");
                    var changeRepo = MessageBox.Show(
                        $"{info.ErrorMessage}\n\nХотите указать другой репозиторий GitHub?",
                        "Обновление CS2 CompReady",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (changeRepo == MessageBoxResult.Yes)
                    {
                        string? nextRepo = PromptForGitHubRepo(repo);
                        if (!string.IsNullOrWhiteSpace(nextRepo)) _updateService.SaveRepo(nextRepo);
                    }
                    return;
                }

                string latestCommitLine = info.RecentCommits.Count > 0
                    ? $"\nПоследнее изменение: {info.RecentCommits[0].Message}"
                    : "";
                string releaseNotesPreview = string.IsNullOrWhiteSpace(info.ReleaseBody)
                    ? latestCommitLine
                    : $"\n\nОписание обновления:\n{info.ReleaseBody}";
                string sizeInfo = info.FileSizeBytes > 0 ? $" · {info.FileSizeBytes / (1024.0 * 1024.0):F1} MB" : "";

                string msg = info.IsNewer
                    ? $"Найдено обновление на GitHub ({info.TagName}{sizeInfo})!\nДата и время выхода: {info.PublishedLocalFormatted} ({info.RelativeAgeText}){releaseNotesPreview}\n\nСкачать и перезапустить программу?"
                    : $"У вас уже установлена последняя версия ({info.TagName}{sizeInfo}).\nДата сборки: {info.PublishedLocalFormatted} ({info.RelativeAgeText}){releaseNotesPreview}\n\nВсё равно перекачать свежий файл с GitHub?";

                if (MessageBox.Show(msg, "Обновление с GitHub", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    BtnUpdateApp.Content = "Скачивание...";
                    AppendLog($"[Updater] Скачивание {info.DownloadUrl}...");
                    bool launched = await _updateService.DownloadAndApplyUpdateAsync(info);
                    if (!launched)
                    {
                        MessageBox.Show("Не удалось скачать или проверить .exe файл.", "Ошибка обновления", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            finally
            {
                BtnUpdateApp.IsEnabled = true;
                BtnUpdateApp.Content = "↻ Обновить";
            }
        }

        private string? PromptForGitHubRepo(string? current = null)
        {
            var dlg = new Window
            {
                Title = "Репозиторий GitHub для обновлений",
                Width = 440,
                Height = 190,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D))
            };

            var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(16) };
            panel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Введите логин/репозиторий (например: koka91kz/-P-diagnostic-) или ссылку GitHub:",
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var box = new System.Windows.Controls.TextBox
            {
                Text = current ?? "",
                Padding = new Thickness(8, 6, 8, 6),
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x34, 0x47))
            };
            panel.Children.Add(box);

            var btnOk = new System.Windows.Controls.Button
            {
                Content = "Сохранить и проверить",
                Margin = new Thickness(0, 12, 0, 0),
                Padding = new Thickness(14, 7, 14, 7),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold
            };
            string? result = null;
            btnOk.Click += (_, _) => { result = box.Text.Trim(); dlg.Close(); };
            panel.Children.Add(btnOk);

            dlg.Content = panel;
            dlg.ShowDialog();
            return result;
        }

        private void AppendLog(string line)
        {
            TxtConsoleLog.Text += line + "\n";
            LogScrollViewer.ScrollToEnd();
        }

        private async void BtnRetestNetwork_Click(object sender, RoutedEventArgs e) => await RunNetworkTestAsync();
        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void BtnClose_Click(object sender, RoutedEventArgs e) => Environment.Exit(0);
    }
}