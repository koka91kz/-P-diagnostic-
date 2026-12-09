using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class AiCommandWindow : Window
    {
        private readonly AiAnalysisService _aiService;
        private readonly SafeCommandService _cmdService;
        private readonly DriverUpdateService _driverService;
        private readonly HardwareSpecsResult? _specs;
        private readonly NetworkJitterResult? _net;
        private readonly List<DetectedDeviceInfo> _devices;
        private readonly Func<Task> _onSystemChanged;

        private readonly TextBox _chatHistory;
        private readonly TextBox _inputBox;
        private readonly Border _proposalCard;
        private readonly TextBlock _proposalTitle;
        private readonly TextBlock _proposalCmd;
        private SafeCommandProposal? _activeProposal;

        public AiCommandWindow(
            AiAnalysisService aiService,
            SafeCommandService cmdService,
            DriverUpdateService driverService,
            HardwareSpecsResult? specs,
            NetworkJitterResult? net,
            List<DetectedDeviceInfo> devices,
            Func<Task> onSystemChanged)
        {
            _aiService = aiService;
            _cmdService = cmdService;
            _driverService = driverService;
            _specs = specs;
            _net = net;
            _devices = devices;
            _onSystemChanged = onSystemChanged;

            Title = "CS2 CompReady // Помощник ИИ и Команды (Safe-by-Design)";
            Width = 820;
            Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var quickPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            AddQuickButton(quickPanel, "Помоги найти драйвер", "не могу найти драйвер помоги");
            AddQuickButton(quickPanel, "Устранить все дефекты", "устрани все дефекты");
            AddQuickButton(quickPanel, "Список программ", "покажи список программ");
            AddQuickButton(quickPanel, "Полезное ПО (DX/C++)", "покажи полезные программы");
            AddQuickButton(quickPanel, "Очистить TEMP-мусор", "очисти временные файлы");
            AddQuickButton(quickPanel, "Автозагрузка", "проверь автозагрузку");
            AddQuickButton(quickPanel, "Проверка Windows (SFC)", "проверь целостность windows");
            AddQuickButton(quickPanel, "Откл. GameDVR", "отключи gamedvr");
            AddQuickButton(quickPanel, "Очистить ОЗУ", "очисти озу");
            AddQuickButton(quickPanel, "Разбор BIOS", "покажи bios");

            var btnApiKey = new Button
            {
                Content = "🔑 API-ключ Gemini",
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Color.FromRgb(0x23, 0x1C, 0x10)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                BorderThickness = new Thickness(0)
            };
            btnApiKey.Click += (_, _) => PromptGeminiKey();
            quickPanel.Children.Add(btnApiKey);

            Grid.SetRow(quickPanel, 0);
            root.Children.Add(quickPanel);

            _chatHistory = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(10),
                Text = _aiService.BuildLocalReport(_specs, _net, _devices)
            };
            Grid.SetRow(_chatHistory, 1);
            root.Children.Add(_chatHistory);

            _proposalCard = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(12),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1D, 0x2B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                BorderThickness = new Thickness(1)
            };
            var cardGrid = new Grid();
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cardInfo = new StackPanel();
            _proposalTitle = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12 };
            _proposalCmd = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)), FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 10, 0) };
            cardInfo.Children.Add(_proposalTitle);
            cardInfo.Children.Add(_proposalCmd);
            Grid.SetColumn(cardInfo, 0);
            cardGrid.Children.Add(cardInfo);

            var btnExec = new Button
            {
                Content = "▶ Выполнить команду",
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(14, 8, 14, 8),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center
            };
            btnExec.Click += async (_, _) => await ExecuteActiveProposalAsync();
            Grid.SetColumn(btnExec, 1);
            cardGrid.Children.Add(btnExec);
            _proposalCard.Child = cardGrid;
            Grid.SetRow(_proposalCard, 2);
            root.Children.Add(_proposalCard);

            var inputGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _inputBox = new TextBox
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x34, 0x4B)),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12
            };
            _inputBox.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await SendPromptAsync(_inputBox.Text); };
            Grid.SetColumn(_inputBox, 0);
            inputGrid.Children.Add(_inputBox);

            var btnSend = new Button
            {
                Content = "Спросить / Дать команду",
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(14, 8, 14, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnSend.Click += async (_, _) => await SendPromptAsync(_inputBox.Text);
            Grid.SetColumn(btnSend, 1);
            inputGrid.Children.Add(btnSend);

            Grid.SetRow(inputGrid, 3);
            root.Children.Add(inputGrid);

            Content = root;
        }

        private void PromptGeminiKey()
        {
            string keyPath = Path.Combine(AppContext.BaseDirectory, "gemini_key.txt");
            var dlg = new Window
            {
                Title = "Ключ Gemini AI (необязательно)",
                Width = 440,
                Height = 180,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D))
            };
            var p = new StackPanel { Margin = new Thickness(16) };
            p.Children.Add(new TextBlock { Text = "Вставьте бесплатный Gemini API Key для живого ИИ-ответа прямо в окне:", Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            var tb = new TextBox { Text = File.Exists(keyPath) ? File.ReadAllText(keyPath).Trim() : "", Padding = new Thickness(6), Background = Brushes.Black, Foreground = Brushes.White };
            p.Children.Add(tb);
            var ok = new Button { Content = "Сохранить", Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(14, 6, 14, 6), HorizontalAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), Foreground = Brushes.Black, FontWeight = FontWeights.Bold };
            ok.Click += (_, _) => { File.WriteAllText(keyPath, tb.Text.Trim()); dlg.Close(); };
            p.Children.Add(ok);
            dlg.Content = p;
            dlg.ShowDialog();
        }

        private void AddQuickButton(WrapPanel panel, string label, string prompt)
        {
            var btn = new Button
            {
                Content = label,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                BorderThickness = new Thickness(0)
            };
            btn.Click += async (_, _) => await SendPromptAsync(prompt);
            panel.Children.Add(btn);
        }

        private async Task SendPromptAsync(string text)
        {
            string q = text.Trim();
            if (string.IsNullOrWhiteSpace(q)) return;
            _inputBox.Text = "";
            AppendChat($"\n> Вы: {q}");

            var (reply, suggested) = await _aiService.AskInteractiveAsync(q, _specs, _net, _cmdService, _devices);
            AppendChat($"[ИИ-Помощник]:\n{reply}");

            if (suggested != null)
            {
                _activeProposal = suggested;
                _proposalTitle.Text = suggested.Title;
                _proposalCmd.Text = suggested.CommandPreview;
                _proposalCard.Visibility = Visibility.Visible;
            }
            else
            {
                _proposalCard.Visibility = Visibility.Collapsed;
            }
        }

        private async Task ExecuteActiveProposalAsync()
        {
            if (_activeProposal == null) return;
            AppendChat("[Выполнение] Подождите...");
            var (ok, output) = await _cmdService.ExecuteProposalAsync(_activeProposal);
            AppendChat(ok ? $"[Выполнено ✓]:\n{output}" : $"[Ошибка ✕]:\n{output}");
            _proposalCard.Visibility = Visibility.Collapsed;
            await _onSystemChanged();
        }

        private void AppendChat(string text)
        {
            _chatHistory.AppendText("\n" + text + "\n");
            _chatHistory.ScrollToEnd();
        }
    }
}