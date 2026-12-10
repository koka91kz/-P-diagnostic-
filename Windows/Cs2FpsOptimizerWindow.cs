using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class Cs2FpsOptimizerWindow : Window
    {
        private readonly Cs2ConfigService _configService = new();
        private readonly SystemOptimizationService _optService = new();
        private readonly Action<string> _onLog;

        private readonly TextBox _logBox;
        private readonly CheckBox _chkRawInput;
        private readonly CheckBox _chkAutoexec;
        private readonly CheckBox _chkLaunchOptions;
        private readonly CheckBox _chkMaxPower;
        private readonly CheckBox _chkGameDvrOff;

        public Cs2FpsOptimizerWindow(Action<string> onLog)
        {
            _onLog = onLog ?? throw new ArgumentNullException(nameof(onLog));

            Title = "CS2 CompReady // Оптимизатор FPS и плавности";
            Width = 820;
            Height = 650;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel
            {
                Margin = new Thickness(0, 0, 0, 12)
            };

            header.Children.Add(new TextBlock
            {
                Text = "🎮 НАСТРОЙКА CS2",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });

            header.Children.Add(new TextBlock
            {
                Text = "Создание autoexec.cfg и применение выбранных системных настроек.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });

            root.Children.Add(header);

            var optionsCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var optionsPanel = new StackPanel();

            _chkAutoexec = CreateCheckBox(
                "Создать autoexec.cfg в папке CS2",
                isChecked: true);

            _chkLaunchOptions = CreateCheckBox(
                "Показать рекомендуемые параметры запуска Steam",
                isChecked: true);

            _chkRawInput = CreateCheckBox(
                "Применить настройки мыши и MMCSS Games",
                isChecked: true);

            _chkMaxPower = CreateCheckBox(
                "Включить схему высокой производительности и отключить парковку ядер",
                isChecked: true);

            _chkGameDvrOff = CreateCheckBox(
                "Отключить Xbox GameDVR",
                isChecked: true);

            optionsPanel.Children.Add(_chkAutoexec);
            optionsPanel.Children.Add(_chkLaunchOptions);
            optionsPanel.Children.Add(_chkRawInput);
            optionsPanel.Children.Add(_chkMaxPower);
            optionsPanel.Children.Add(_chkGameDvrOff);

            optionsCard.Child = optionsPanel;
            Grid.SetRow(optionsCard, 1);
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
                Text = "[CS2 FPS] Выберите настройки и нажмите кнопку применения."
            };

            Grid.SetRow(_logBox, 2);
            root.Children.Add(_logBox);

            var bottomPanel = new Grid
            {
                Margin = new Thickness(0, 12, 0, 0)
            };

            bottomPanel.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(
                new ColumnDefinition { Width = GridLength.Auto });

            var btnApply = new Button
            {
                Content = "⚡ Применить выбранные настройки",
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

            Grid.SetRow(bottomPanel, 3);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private static CheckBox CreateCheckBox(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 5, 0, 5)
            };
        }

        private async Task ApplyFpsOptimizationsAsync()
        {
            _logBox.Text = "[FPS Engine] Применение выбранных настроек CS2...\n";

            // Получаем значения элементов управления в UI-потоке до Task.Run.
            bool createAutoexec = _chkAutoexec.IsChecked == true;
            bool showLaunchOptions = _chkLaunchOptions.IsChecked == true;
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
                            AppendLog("✕ Не удалось найти папку CS2 для autoexec.cfg.");
                        }
                        else
                        {
                            string content = _configService.BuildAutoexec(
                                specs: null,
                                net: null,
                                fpsMax: 300,
                                maxPing: 80);

                            string savedPath =
                                _configService.SaveAutoexecWithBackup(cfgDir, content);

                            AppendLog($"✓ autoexec.cfg сохранён: {savedPath}");
                        }
                    }

                    if (applyMouseTweaks || applyPowerPlan)
                    {
                        if (applyPowerPlan)
                        {
                            _optService.ApplyPowerPlanAndUnparkCores();
                            AppendLog("✓ Схема высокой производительности применена.");
                        }

                        _optService.ApplyMMCSSAndMouseTweaks();
                        AppendLog("✓ Настройки мыши и MMCSS Games применены.");
                    }

                    if (disableGameDvr)
                    {
                        _optService.DisableGameDvr();
                        AppendLog("✓ GameDVR отключён.");
                    }

                    if (showLaunchOptions)
                    {
                        AppendLog(
                            "ℹ Рекомендуемые параметры запуска CS2:\n" +
                            "-novid -nojoy\n" +
                            "Добавьте их вручную в свойства CS2 в Steam.");
                    }
                });

                AppendLog("\n[Готово] Обработка выбранных настроек завершена.");
                _onLog("[CS2 FPS] Обработка настроек завершена.");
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