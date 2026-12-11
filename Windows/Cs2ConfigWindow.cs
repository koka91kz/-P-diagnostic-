using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class Cs2ConfigWindow : Window
    {
        private readonly Cs2ConfigService _cfgService = new();
        private readonly TextBox _txtPath;
        private readonly TextBox _txtConfig;

        public Cs2ConfigWindow(HardwareSpecsResult? specs, NetworkJitterResult? net, Action<string> onLog)
        {
            Title = "CS2 CompReady // Генератор и установка autoexec.cfg";
            Width = 640;
            Height = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            string detected = _cfgService.DetectCs2CfgDirectory()
                ?? @"C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive\game\csgo\cfg";

            var pathPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            pathPanel.Children.Add(new TextBlock
            {
                Text = "Папка cfg игры Counter-Strike 2:",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 4)
            });
            _txtPath = new TextBox
            {
                Text = detected,
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x28, 0x31, 0x44)),
                Padding = new Thickness(8, 6, 8, 6),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11
            };
            pathPanel.Children.Add(_txtPath);
            Grid.SetRow(pathPanel, 0);
            grid.Children.Add(pathPanel);

            int recFps = Cs2ConfigService.GetRecommendedFpsMax(specs);
            int recMaxPing = specs?.NetworkType == "Wi-Fi" ? 75 : 60;
            var adaptiveProfile = new AdaptiveProfileService().BuildProfile(specs, net);

            _txtConfig = new TextBox
            {
                Text = _cfgService.BuildAutoexec(specs, net, recFps, recMaxPing),
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x67, 0xE8, 0xF9)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                Padding = new Thickness(10),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };
            Grid.SetRow(_txtConfig, 1);
            grid.Children.Add(_txtConfig);

            var btnSave = new Button
            {
                Content = "💾 Установить autoexec.cfg + параметры запуска в Steam",
                Margin = new Thickness(0, 12, 0, 0),
                Padding = new Thickness(14, 10, 14, 10),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnSave.Click += (_, _) =>
            {
                try
                {
                    string saved = _cfgService.SaveAutoexecWithBackup(_txtPath.Text.Trim(), _txtConfig.Text);
                    var (updatedSteam, _) = new AdaptiveProfileService().ApplyCs2LaunchOptionsToSteam(adaptiveProfile.SteamLaunchOptions);
                    try { Clipboard.SetText(adaptiveProfile.SteamLaunchOptions); } catch { }
                    onLog($"[CS2 Config] Установлен {saved} | Параметры запуска ({adaptiveProfile.SteamLaunchOptions}) {(updatedSteam > 0 ? "записаны в Steam" : "скопированы в буфер")}.");
                    MessageBox.Show(
                        $"Файл успешно записан:\n{saved}\n\nПерсональные параметры запуска под ваш CPU ({adaptiveProfile.SteamLaunchOptions}):\n" +
                        (updatedSteam > 0
                            ? "✓ Автоматически записаны в Steam (с бэкапом localconfig). Перезапустите Steam, если он сейчас открыт."
                            : "Скопированы в буфер обмена — вставьте в Steam -> Свойства CS2 -> Параметры запуска."),
                        "Готово",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка записи: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            Grid.SetRow(btnSave, 2);
            grid.Children.Add(btnSave);

            Content = grid;
        }
    }
}