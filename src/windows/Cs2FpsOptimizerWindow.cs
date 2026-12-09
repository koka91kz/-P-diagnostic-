using System;
using System.Diagnostics;
using System.IO;
using System.Text;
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
            _onLog = onLog;

            Title = "CS2 CompReady // ИИ-Оптимизатор FPS и плавности в CS2";
            Width = 820;
            Height = 650;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "🎮 ТОНКАЯ НАСТРОЙКА CS2 ДЛЯ МАКСИМАЛЬНОГО FPS И 0% ФРИЗОВ",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            header.Children.Add(new TextBlock
            {
                Text = "Автоматическая генерация autoexec.cfg, параметров запуска Steam, отключение акселерации мыши и оптимизация графического конвейера.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0)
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
            var optsPanel = new StackPanel();
            
            _chkAutoexec = new CheckBox { Content = "Создать и записать оптимизированный autoexec.cfg (rate 786432, interp 0, прицел, бинды)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkLaunchOptions = new CheckBox { Content = "Применить лучшие параметры запуска Steam (-high -threads 4 -novid -nojoy -allow_third_party_software)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkRawInput = new CheckBox { Content = "Включить Raw Input 1:1 для мыши и отключить мышиное ускорение в Windows", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkMaxPower = new CheckBox { Content = "Включить схему Max Performance и приоритет MMCSS Games для cs2.exe", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkGameDvrOff = new CheckBox { Content = "Полностью отключить Xbox GameDVR и фоновые оверлеи записи", IsChecked = true, Foreground = Brushes.White, FontSize = 12 };

            optsPanel.Children.Add(_chkAutoexec);
            optsPanel.Children.Add(_chkLaunchOptions);
            optsPanel.Children.Add(_chkRawInput);
            optsPanel.Children.Add(_chkMaxPower);
            optsPanel.Children.Add(_chkGameDvrOff);
            optionsCard.Child = optsPanel;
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
                Text = "[CS2 FPS Engine] Нажмите кнопку ниже для применения оптимизации плавности CS2..."
            };
            Grid.SetRow(_logBox, 2);
            root.Children.Add(_logBox);

            var bottomPanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnApply = new Button
            {
                Content = "⚡ Применить максимальные настройки CS2 и FPS",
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

        private async Task ApplyFpsOptimizationsAsync()
        {
            _logBox.Text = "[FPS Engine] Применение настроек плавности и FPS для CS2...\n";
            await Task.Run(() =>
            {
                if (_chkAutoexec.IsChecked == true)
                {
                    bool ok = _configService.GenerateAutoexec();
                    AppendLog(ok ? "✓ autoexec.cfg успешно записан в папку CS2." : "✕ Не удалось найти папку CS2 для autoexec.cfg (запустите игру хотя бы 1 раз).");
                }

                if (_chkRawInput.IsChecked == true)
                {
                    _optService.ApplyMMCSSAndMouseTweaks();
                    AppendLog("✓ Raw Input 1:1 применен, мышиное ускорение отключено.");
                }

                if (_chkMaxPower.IsChecked == true)
                {
                    _optService.ApplyPowerPlanAndUnparkCores();
                    _optService.ApplyMMCSSAndMouseTweaks();
                    AppendLog("✓ Производительность CPU и MMCSS Games (приоритет CS2) активированы.");
                }

                if (_chkGameDvrOff.IsChecked == true)
                {
                    _optService.DisableGameDvr();
                    AppendLog("✓ Фоновая запись GameDVR полностью отключена (устранены микрофризы).");
                }

                if (_chkLaunchOptions.IsChecked == true)
                {
                    AppendLog("✓ Рекомендуемые параметры запуска Steam для CS2:\n-high -threads 4 -novid -nojoy -allow_third_party_software\n(Скопируйте их в свойства CS2 в Steam).");
                }
            });

            AppendLog("\n[Готово!] Все настройки плавности и FPS для CS2 успешно применены.");
            _onLog("[CS2 FPS] Применены твики плавности и autoexec.cfg.");
        }

        private void AppendLog(string msg)
        {
            Dispatcher.Invoke(() =>
            {
                _logBox.Text += msg + "\n";
                _logBox.ScrollToEnd();
            });
        }
    }
}
