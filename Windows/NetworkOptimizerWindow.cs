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
    public class NetworkOptimizerWindow : Window
    {
        private readonly SystemOptimizationService _optService = new();
        private readonly NetworkJitterService _jitterService = new();
        private readonly Action<string> _onLog;

        private readonly TextBox _logBox;
        private readonly CheckBox _chkQosp46;
        private readonly CheckBox _chkThrottling;
        private readonly CheckBox _chkDnsFlush;
        private readonly CheckBox _chkNicPower;

        public NetworkOptimizerWindow(Action<string> onLog)
        {
            _onLog = onLog;

            Title = "CS2 CompReady // Полная оптимизация сети, Wi-Fi и Ethernet";
            Width = 800;
            Height = 620;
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
                Text = "🌐 ПОЛНАЯ НАСТРОЙКА СЕТИ (WI-FI / ETHERNET) ДЛЯ CS2 И ОНЛАЙНА",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            header.Children.Add(new TextBlock
            {
                Text = "Устранение скачков джиттера, потерь пакетов, отключение сна NIC и защита Premier SDR от пинга 1000 мс.",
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

            _chkQosp46 = new CheckBox { Content = "Включить QoS DSCP 46 для cs2.exe (выкл. по умолчанию — может вызывать 1000 мс в Premier SDR)", IsChecked = false, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkThrottling = new CheckBox { Content = "Отключить сетевой троттлинг и алгоритм Нейгла (TCPNoDelay = 1)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkNicPower = new CheckBox { Content = "Отключить энергосбережение сетевого адаптера и EEE (убирает микролаги и отвалы)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkDnsFlush = new CheckBox { Content = "Сбросить кэш DNS и обновить конфигурацию (ipconfig /flushdns)", IsChecked = true, Foreground = Brushes.White, FontSize = 12 };

            optsPanel.Children.Add(_chkQosp46);
            optsPanel.Children.Add(_chkThrottling);
            optsPanel.Children.Add(_chkNicPower);
            optsPanel.Children.Add(_chkDnsFlush);
            optionsCard.Child = optsPanel;
            Grid.SetRow(optionsCard, 1);
            root.Children.Add(optionsCard);

            _logBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(10),
                Text = "[Network Engine] Нажмите кнопку ниже для запуска полной сетевой оптимизации..."
            };
            Grid.SetRow(_logBox, 2);
            root.Children.Add(_logBox);

            var bottomPanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnApply = new Button
            {
                Content = "⚡ Оптимизировать сеть и замерить пинг",
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0)
            };
            btnApply.Click += async (_, _) => await ApplyNetworkOptimizationsAsync();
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
            Grid.SetColumn(btnClose, 2);

            bottomPanel.Children.Add(btnApply);
            bottomPanel.Children.Add(btnClose);
            Grid.SetRow(bottomPanel, 3);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private async Task ApplyNetworkOptimizationsAsync()
        {
            bool useDscp = _chkQosp46.IsChecked == true;
            bool useNagle = _chkThrottling.IsChecked == true;
            bool useNicPower = _chkNicPower.IsChecked == true;
            bool useFlush = _chkDnsFlush.IsChecked == true;

            _logBox.Text = "[Network Engine] Применение выбранных сетевых параметров для CS2...\n";
            await Task.Run(() =>
            {
                var logs = _optService.ApplySelectedNetworkTweaks(useNagle, useNicPower, useFlush, useDscp);
                foreach (var l in logs) AppendLog(l);

                AppendLog("[Test] Замер пинга и джиттера до игровых узлов Valve (15 ICMP зондов)...");
                var result = _jitterService.Run15ProbeJitterTestAsync().GetAwaiter().GetResult();
                AppendLog($"[Результат] Пинг: {result.AvgPing:F1}ms | Jitter: ±{result.Jitter:F2}ms | Потери: {result.PacketLossPercent:F1}%");
            });

            _onLog("[Network] Выбранные сетевые настройки применены.");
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
