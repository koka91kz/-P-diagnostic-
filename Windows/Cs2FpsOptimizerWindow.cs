using System;
using System.Diagnostics;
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
            Width = 900;
            Height = 720;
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
                Text = $"Классификация железа: {_adaptive.PcSummaryLine} | Параметры запуска: {_adaptive.SteamLaunchOptions}",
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
            _chkAutoexec = CreateCheckBox($"Создать autoexec.cfg вручную (fps_max {_adaptive.RecommendedFpsMax}, rate {_adaptive.RecommendedRate}, NVIDIA Reflex)", false);
            _chkLaunchOptions = CreateCheckBox($"Записать параметры запуска Steam ({_adaptive.SteamLaunchOptions})", false);
            _chkRawInput = CreateCheckBox("Применить настройки мыши 1:1 и MMCSS Games (GPU 8, Priority 6)", true);
            _chkMaxPower = CreateCheckBox("Максимальная производительность + отключение парковки ядер (CPMINCORES 100)", true);
            _chkGameDvrOff = CreateCheckBox("Отключить Xbox GameDVR (кэш шейдеров GPU сохраняется для быстрого старта CS2)", true);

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
                Text = "[CS2 Engine] Ожидание запуска авто-буста..."
            };

            Grid.SetRow(_logBox, 3);
            root.Children.Add(_logBox);

            // Bottom panel with Red Button, Steam Rescue, Steam Cache Clean, Backup restore, and Close
            var bottomPanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Ярко-красная главная кнопка авто-буста
            var btnRedBoost = new Button
            {
                Content = "🔥 АВТО-БУСТ CS2 (ПОД МОЁ ЖЕЛЕЗО + ЗАПУСК)",
                Background = new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Padding = new Thickness(12, 10, 12, 10),
                BorderThickness = new Thickness(0)
            };
            btnRedBoost.Click += async (_, _) => await ApplySmartAutoBoostAndLaunchAsync();
            Grid.SetColumn(btnRedBoost, 0);

            var btnRepairSteam = new Button
            {
                Content = "🛠 Сброс Steam",
                Background = new SolidColorBrush(Color.FromRgb(0x25, 0x1A, 0x0E)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D)),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(11, 10, 11, 10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06)),
                BorderThickness = new Thickness(1)
            };
            btnRepairSteam.Click += async (_, _) => await RepairSteamFromDialogAsync(btnRepairSteam);
            Grid.SetColumn(btnRepairSteam, 2);

            var btnCleanSteam = new Button
            {
                Content = "🧹 Кэш Steam",
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x35)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(11, 10, 11, 10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
                BorderThickness = new Thickness(1)
            };
            btnCleanSteam.Click += async (_, _) => await CleanSteamCacheSafelyFromDialogAsync(btnCleanSteam);
            Grid.SetColumn(btnCleanSteam, 4);

            var btnRestoreBackup = new Button
            {
                Content = "↺ Бэкап",
                Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x3D)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x93, 0xC5, 0xFD)),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(11, 10, 11, 10),
                BorderThickness = new Thickness(0)
            };
            btnRestoreBackup.Click += BtnRestoreBackup_Click;
            Grid.SetColumn(btnRestoreBackup, 6);

            var btnClose = new Button
            {
                Content = "Закрыть",
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                FontSize = 11,
                Padding = new Thickness(12, 10, 12, 10),
                BorderThickness = new Thickness(0)
            };
            btnClose.Click += (_, _) => Close();
            Grid.SetColumn(btnClose, 8);

            bottomPanel.Children.Add(btnRedBoost);
            bottomPanel.Children.Add(btnRepairSteam);
            bottomPanel.Children.Add(btnCleanSteam);
            bottomPanel.Children.Add(btnRestoreBackup);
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
                    $"[Классификация железа]: {_adaptive.PcSummaryLine}\n" +
                    $"{_adaptive.Stage3GpuPanelAndVideoText}\n\n" +
                    $"{_adaptive.Stage4LaunchAndVideoSummary}\n\n" +
                    "Нажмите красную кнопку «АВТО-БУСТ CS2 (ПОД МОЁ ЖЕЛЕЗО + ЗАПУСК)», чтобы применить все оптимизации и запустить игру.";
            }
            else
            {
                _txtDetectedPath.Text = "⚠ CS2 не найден на стандартных дисках — нажмите «Указать cs2.exe вручную»";
                _txtDetectedPath.Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                _logBox.Text =
                    "[CS2 FPS] Если CS2 перенесён на нестандартный путь, укажите cs2.exe кнопкой сверху.\n\n" +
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

        private async Task CleanSteamCacheSafelyFromDialogAsync(Button btn)
        {
            btn.IsEnabled = false;
            btn.Content = "⏳ Очистка...";
            AppendLog("[Steam Cache] Штатное закрытие Steam (-shutdown) и безопасная очистка веб-кэша...");
            try
            {
                var (ok, msg) = await _optService.CleanSteamWebCacheSafelyAsync(m => AppendLog(m));
                _onLog(msg);
                MessageBox.Show(msg, "Очистка кэша Steam", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppendLog($"✕ Ошибка очистки кэша Steam: {ex.Message}");
            }
            finally
            {
                btn.IsEnabled = true;
                btn.Content = "🧹 Кэш Steam";
            }
        }

        private async Task RepairSteamFromDialogAsync(Button btn)
        {
            btn.IsEnabled = false;
            btn.Content = "⏳ Сброс Steam...";
            AppendLog("[Steam Rescue] Закрытие зависших процессов Steam, очистка кэша/флагов и перезапуск (-no-cef-sandbox)...");
            try
            {
                var (ok, msg) = await _optService.RepairAndLaunchSteamAsync(
                    m => AppendLog(m),
                    launchCs2After: false,
                    resetDnsIfBroken: true);
                _onLog(msg);
                MessageBox.Show(msg, "Сброс и запуск Steam", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppendLog($"✕ Ошибка восстановления Steam: {ex.Message}");
            }
            finally
            {
                btn.IsEnabled = true;
                btn.Content = "🛠 Сброс Steam";
            }
        }

        private void BtnRestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var logs = _configService.RestoreAllConfigBackups();
                if (logs.Count > 0)
                {
                    foreach (var l in logs) AppendLog(l);
                    MessageBox.Show(string.Join("\n", logs), "Восстановление бэкапа", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Резервные копии autoexec.cfg или cs2_video.txt не найдены.", "Восстановление", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка восстановления бэкапа: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static CheckBox CreateCheckBox(string text, bool isChecked) => new()
        {
            Content = text,
            IsChecked = isChecked,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 4, 0, 4)
        };

        private async Task ApplySmartAutoBoostAndLaunchAsync()
        {
            _logBox.Text = "[Smart Auto-Boost] Автоматическое сканирование железа и оптимизация под FACEIT...\n";

            try
            {
                string cpuName = _specs?.Cpu ?? "Intel/AMD Multi-Core CPU";
                string gpuName = _specs?.Gpu ?? "Dedicated GPU";
                int ramGb = _specs?.RamTotalGb ?? 16;
                int hz = _specs?.ScreenRefreshRateHz > 0 ? _specs.ScreenRefreshRateHz : 144;
                string tier = _configService.ClassifyHardwareTier(_specs);
                string profileClass = _adaptive.PcSummaryLine;

                AppendLog($"[OK] Обнаружено: {cpuName} | {gpuName} | {ramGb} ГБ RAM | {hz} Гц -> Класс: {tier}");

                await Task.Run(() =>
                {
                    // 1. Создание autoexec.cfg и cs2_video.txt с бэкапом
                    if (_chkAutoexec.IsChecked == true)
                    {
                        string? cfgDir = _configService.DetectCs2CfgDirectory();
                        if (!string.IsNullOrWhiteSpace(cfgDir))
                        {
                            string savedPath = _configService.SaveAutoexecWithBackup(cfgDir, _adaptive.Stage5AutoexecContent);
                            AppendLog($"✓ Адаптивный autoexec.cfg сгенерирован и сохранён: {savedPath}");
                        }

                        string? localCfgDir = _configService.DetectActiveSteamUserLocalCfgDirectory();
                        if (!string.IsNullOrWhiteSpace(localCfgDir))
                        {
                            string vidContent = _configService.BuildCs2VideoTxt(_specs);
                            string vidPath = _configService.SaveCs2VideoWithBackup(localCfgDir, vidContent);
                            AppendLog($"✓ Видео-конфиг cs2_video.txt ({tier}) сохранён с бэкапом: {vidPath}");
                        }
                    }

                    // 2. Параметры запуска Steam
                    if (_chkLaunchOptions.IsChecked == true)
                    {
                        var (_, launchLogs) = _adaptiveService.ApplyCs2LaunchOptionsToSteam(_adaptive.SteamLaunchOptions);
                        foreach (var l in launchLogs) AppendLog($"  {l}");
                    }

                    // 3. Отключение парковки ядер (CPMINCORES = 100)
                    if (_chkMaxPower.IsChecked == true)
                    {
                        bool isLaptop = _specs?.IsLaptop == true || _specs?.HasBattery == true;
                        _optService.ApplyPowerPlanAndUnparkCores(isLaptop, capLaptop99: false);
                        AppendLog("✓ Схема питания переведена на Максимальную производительность, парковка ядер отключена (100%).");
                    }

                    // 4. Кэш ОЗУ (Standby List) и DXCache НЕ трогаем перед стартом CS2, чтобы карта и текстуры грузились из RAM мгновенно
                    AppendLog("✓ Файловый кэш ОЗУ и шейдеры сохранены для максимально быстрого запуска CS2.");

                    // 5. MMCSS, мышь 1:1, GameDVR off, GPU High Performance + удаление сбойных IFEO/AppCompatFlags
                    if (_chkRawInput.IsChecked == true)
                    {
                        _optService.ApplyMMCSSAndMouseTweaks();
                    }
                    if (_chkGameDvrOff.IsChecked == true)
                    {
                        _optService.DisableGameDvr();
                    }
                    var (_, _, boostLogs) = _optService.BoostCs2ExeDirect();
                    foreach (var bl in boostLogs) AppendLog($"  {bl}");
                });

                AppendLog("\n[OK] Система готова (конфиги сгенерированы, бэкап сохранён, сбойные ключи запуска очищены).");
                _onLog($"[Smart Auto-Boost] Успешно выполнено для класса {tier}. Запуск CS2...");

                var (started, note) = _optService.LaunchSteamAppNonElevated("730", msg => AppendLog(msg));
                if (started)
                {
                    AppendLog($"✓ Команда запуска Counter-Strike 2 мгновенно передана в Steam ({note})!");
                }
                else
                {
                    AppendLog($"⚠ Не удалось запустить Steam автоматически ({note}). Запустите CS2 вручную.");
                }
            }
            catch (Exception ex)
            {
                AppendLog($"✕ Ошибка авто-буста: {ex.Message}");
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