using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;
using Microsoft.Win32;

namespace CS2CompReady.Windows
{
    public class Cs2FpsOptimizerWindow : Window
    {
        private readonly Cs2ConfigService _configService = new();
        private readonly SystemOptimizationService _optService = new();
        private readonly AdaptiveProfileService _adaptiveService = new();
        private readonly Action<string> _onLog;
        private readonly HardwareSpecsResult? _specs;
        private readonly NetworkJitterResult? _net;
        private readonly AdaptivePcOptimizationProfile _adaptive;
        private readonly TextBlock _txtDetectedPath;
        private readonly TextBox _logBox;
        private readonly CheckBox _chkRawInput;
        private readonly CheckBox _chkAutoexec;
        private readonly CheckBox _chkLaunchOptions;
        private readonly CheckBox _chkMaxPower;
        private readonly CheckBox _chkGameDvrOff;

        public Cs2FpsOptimizerWindow(Action<string> onLog, HardwareSpecsResult? specs = null, NetworkJitterResult? net = null)
        {
            _onLog = onLog ?? throw new ArgumentNullException(nameof(onLog));
            _specs = specs;
            _net = net;
            _adaptive = _adaptiveService.BuildProfile(_specs, _net);

            Title = "CS2 CompReady // Адаптивный оптимизатор FPS, Launch Options и autoexec.cfg";
            Width = 880;
            Height = 700;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            header.Children.Add(new TextBlock
            {
                Text = "🎮 АДАПТИВНАЯ НАСТРОЙКА CS2 & FACEIT ПОД ВАШ ПК",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            header.Children.Add(new TextBlock
            {
                Text = $"Профиль под ваш ПК: {_adaptive.PcSummaryLine} | Запуск: {_adaptive.SteamLaunchOptions}",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Строка автопоиска папки CS2 + кнопка ручного указания cs2.exe
            var pathBar = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var pathGrid = new Grid();
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtDetectedPath = new TextBlock
            {
                Text = "⏳ Поиск установленного Counter-Strike 2...",
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(_txtDetectedPath, 0);
            pathGrid.Children.Add(_txtDetectedPath);

            var btnPickCs2 = new Button
            {
                Content = "📂 Указать cs2.exe вручную",
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x24, 0x36)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x93, 0xC5, 0xFD)),
                Padding = new Thickness(10, 5, 10, 5),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            btnPickCs2.Click += BtnPickCs2_Click;
            Grid.SetColumn(btnPickCs2, 1);
            pathGrid.Children.Add(btnPickCs2);

            pathBar.Child = pathGrid;
            Grid.SetRow(pathBar, 1);
            root.Children.Add(pathBar);

            var optionsCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var optionsPanel = new StackPanel();
            _chkAutoexec = CreateCheckBox($"Создать адаптивный autoexec.cfg (fps_max {_adaptive.RecommendedFpsMax}, fps_max_ui {_adaptive.RecommendedFpsMaxUi}, rate {_adaptive.RecommendedRate}, cl_net_buffer_ticks {_adaptive.RecommendedNetBufferTicks}) + дискретная GPU", true);
            _chkLaunchOptions = CreateCheckBox($"Записать в Steam и скопировать параметры запуска ({_adaptive.SteamLaunchOptions})", true);
            _chkRawInput = CreateCheckBox("Применить настройки мыши 1:1 и MMCSS Games (GPU 8, Priority 6)", true);
            _chkMaxPower = CreateCheckBox("Включить схему высокой производительности и отключить парковку ядер", true);
            _chkGameDvrOff = CreateCheckBox("Отключить Xbox GameDVR (убирает фоновые фризы)", true);

            optionsPanel.Children.Add(_chkAutoexec);
            optionsPanel.Children.Add(_chkLaunchOptions);
            optionsPanel.Children.Add(_chkRawInput);
            optionsPanel.Children.Add(_chkMaxPower);
            optionsPanel.Children.Add(_chkGameDvrOff);

            optionsCard.Child = optionsPanel;
            Grid.SetRow(optionsCard, 2);
            root.Children.Add(optionsCard);

            _logBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(10),
                Text = "[CS2 FPS] Идёт автоматический поиск папки CS2..."
            };

            Grid.SetRow(_logBox, 3);
            root.Children.Add(_logBox);

            var bottomPanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnApply = new Button
            {
                Content = "⚡ Применить адаптивный профиль для этого ПК",
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0)
            };

            btnApply.Click += async (_, _) => await ApplyFpsOptimizationsAsync();
            Grid.SetColumn(btnApply, 0);

            var btnClose = new Button
            {
                Content = "Закрыть",
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(8, 0, 0, 0)
            };

            btnClose.Click += (_, _) => Close();
            Grid.SetColumn(btnClose, 1);

            bottomPanel.Children.Add(btnApply);
            bottomPanel.Children.Add(btnClose);

            Grid.SetRow(bottomPanel, 4);
            root.Children.Add(bottomPanel);

            Content = root;
            Loaded += async (_, _) => await RefreshDetectedCs2Async();
        }

        private async Task RefreshDetectedCs2Async()
        {
            string? cfgDir = await Task.Run(() => _configService.DetectCs2CfgDirectory());
            if (!string.IsNullOrWhiteSpace(cfgDir))
            {
                _txtDetectedPath.Text = $"✓ CS2 найден автоматически: {cfgDir}";
                _txtDetectedPath.Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81));
                _logBox.Text =
                    $"[CS2 FPS] Папка конфига найдена: {cfgDir}\n\n" +
                    $"{_adaptive.Stage3GpuPanelAndVideoText}\n\n" +
                    $"{_adaptive.Stage4LaunchAndVideoSummary}\n\n" +
                    "Нажмите «⚡ Применить адаптивный профиль для этого ПК», чтобы записать autoexec.cfg, параметры запуска в Steam и системные твики.";
            }
            else
            {
                _txtDetectedPath.Text = "⚠ CS2 не найден на стандартных дисках — нажмите «Указать cs2.exe вручную»";
                _txtDetectedPath.Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                _logBox.Text =
                    "[CS2 FPS] Если CS2 перенесён на нестандартный путь, укажите cs2.exe кнопкой справа.\n\n" +
                    _adaptive.Stage3GpuPanelAndVideoText;
            }
        }

        private async void BtnPickCs2_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Выберите cs2.exe (обычно ...\\game\\bin\\win64\\cs2.exe)",
                Filter = "cs2.exe|cs2.exe|Исполняемые файлы (*.exe)|*.exe",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() != true) return;

            Cs2ConfigService.SaveCustomCs2ExePath(dlg.FileName);
            await RefreshDetectedCs2Async();
        }

        private static CheckBox CreateCheckBox(string text, bool isChecked) => new()
        {
            Content = text,
            IsChecked = isChecked,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 4, 0, 4)
        };

        private async Task ApplyFpsOptimizationsAsync()
        {
            _logBox.Text = "[FPS Engine] Применение адаптивных настроек CS2 под ваш ПК...\n";

            bool createAutoexec = _chkAutoexec.IsChecked == true;
            bool writeLaunchOptions = _chkLaunchOptions.IsChecked == true;
            bool applyMouseTweaks = _chkRawInput.IsChecked == true;
            bool applyPowerPlan = _chkMaxPower.IsChecked == true;
            bool disableGameDvr = _chkGameDvrOff.IsChecked == true;

            try
            {
                await Task.Run(() =>
                {
                    if (createAutoexec)
                    {
                        string? cfgDir = _configService.DetectCs2CfgDirectory();
                        if (string.IsNullOrWhiteSpace(cfgDir))
                        {
                            AppendLog("✕ Папка CS2 не найдена. Нажмите «Указать cs2.exe вручную» справа вверху.");
                        }
                        else
                        {
                            string savedPath = _configService.SaveAutoexecWithBackup(cfgDir, _adaptive.Stage5AutoexecContent);
                            AppendLog($"✓ Адаптивный autoexec.cfg сохранён (fps_max {_adaptive.RecommendedFpsMax}, fps_max_ui {_adaptive.RecommendedFpsMaxUi}): {savedPath}");
                        }

                        string gpuMsg = _optService.SetCs2HighPerformanceGpuPreference();
                        AppendLog($"✓ {gpuMsg}");
                        var (_, _, ulpsLogs) = _optService.DisableAmdUlpsIfPresent();
                        foreach (var u in ulpsLogs) AppendLog(u);
                    }

                    if (writeLaunchOptions)
                    {
                        var (_, launchLogs) = _adaptiveService.ApplyCs2LaunchOptionsToSteam(_adaptive.SteamLaunchOptions);
                        foreach (var l in launchLogs) AppendLog(l);
                    }

                    if (applyMouseTweaks || applyPowerPlan)
                    {
                        if (applyPowerPlan)
                        {
                            bool isLaptop = _specs?.IsLaptop == true || _specs?.HasBattery == true;
                            _optService.ApplyPowerPlanAndUnparkCores(isLaptop, capLaptop99: false);
                            AppendLog("✓ Адаптивная схема производительности применена.");
                        }

                        _optService.ApplyMMCSSAndMouseTweaks();
                        AppendLog("✓ Настройки мыши 1:1 и MMCSS Games применены.");
                    }

                    if (disableGameDvr)
                    {
                        _optService.DisableGameDvr();
                        AppendLog("✓ GameDVR отключён.");
                    }

                    string guideFile = _adaptiveService.SaveGuideReportToDisk(_adaptive);
                    AppendLog($"✓ Персональный 5-этапный гайд сохранён: {guideFile}");
                });

                if (writeLaunchOptions)
                {
                    try { Clipboard.SetText(_adaptive.SteamLaunchOptions); } catch { }
                    AppendLog(
                        $"\nℹ Параметры запуска (также скопированы в буфер обмена):\n{_adaptive.SteamLaunchOptions}\n" +
                        "Важно для FACEIT: НЕ добавляйте флаг -allow_third_party_software!");
                }

                AppendLog("\n" + _adaptive.Stage3GpuPanelAndVideoText);
                AppendLog("\n[Готово] Адаптивная настройка CS2 завершена.");
                _onLog($"[CS2 FPS] Адаптивная настройка под {_specs?.Cpu ?? "ПК"} завершена ({_adaptive.SteamLaunchOptions}).");
            }
            catch (Exception ex)
            {
                AppendLog($"✕ Ошибка применения настроек: {ex.Message}");
                _onLog($"[CS2 FPS] Ошибка: {ex.Message}");
            }
        }

        private void AppendLog(string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => AppendLog(message));
                return;
            }

            _logBox.Text += message + Environment.NewLine;
            _logBox.ScrollToEnd();
        }
    }
}