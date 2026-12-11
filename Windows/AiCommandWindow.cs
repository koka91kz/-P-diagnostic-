using System;
using System.Collections.Generic;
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
            _specs = specs;
            _net = net;
            _devices = devices;
            _onSystemChanged = onSystemChanged;

            Title = "CS2 CompReady // Помощник ИИ и Команды (Safe-by-Design)";
            Width = 820;
            Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid
            {
                Margin = new Thickness(16)
            };

            root.RowDefinitions.Add(new RowDefinition
            {
                Height = GridLength.Auto
            });

            root.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(1, GridUnitType.Star)
            });

            root.RowDefinitions.Add(new RowDefinition
            {
                Height = GridLength.Auto
            });

            root.RowDefinitions.Add(new RowDefinition
            {
                Height = GridLength.Auto
            });

            var quickPanel = new WrapPanel
            {
                Margin = new Thickness(0, 0, 0, 10)
            };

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

            var btnProviderSettings = new Button
            {
                Content = "⚙ ИИ-провайдеры",
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Color.FromRgb(0x23, 0x1C, 0x10)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                BorderThickness = new Thickness(0)
            };

            btnProviderSettings.Click += (_, _) => PromptProviderSettings();
            quickPanel.Children.Add(btnProviderSettings);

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

            cardGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });

            cardGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                });

            var cardInfo = new StackPanel();

            _proposalTitle = new TextBlock
            {
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 12
            };

            _proposalCmd = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 10, 0)
            };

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

            var inputGrid = new Grid
            {
                Margin = new Thickness(0, 10, 0, 0)
            };

            inputGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });

            inputGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                });

            _inputBox = new TextBox
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x34, 0x4B)),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12
            };

            _inputBox.KeyDown += async (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    await SendPromptAsync(_inputBox.Text);
                }
            };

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

        private void PromptProviderSettings()
        {
            AiProviderSettings settings = AiAnalysisService.LoadProviderSettings();

            var dialog = new Window
            {
                Title = "Настройки ИИ-провайдеров",
                Width = 560,
                Height = 690,
                MinWidth = 480,
                MinHeight = 560,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D))
            };

            var root = new DockPanel
            {
                Margin = new Thickness(16)
            };

            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var saveButton = new Button
            {
                Content = "Сохранить",
                Padding = new Thickness(16, 8, 16, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                MinWidth = 110
            };

            var cancelButton = new Button
            {
                Content = "Отмена",
                Padding = new Thickness(16, 8, 16, 8),
                Margin = new Thickness(8, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2D, 0x3B)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                MinWidth = 90
            };

            cancelButton.Click += (_, _) => dialog.Close();

            DockPanel.SetDock(footer, Dock.Bottom);
            footer.Children.Add(saveButton);
            footer.Children.Add(cancelButton);
            root.Children.Add(footer);

            var form = new StackPanel();

            form.Children.Add(new TextBlock
            {
                Text =
                    "Основной ИИ: Google Gemini (с авто-переключением моделей при лимите токенов).\n" +
                    "Резервные (по желанию): OpenAI-совместимый API → локальный Ollama.",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var geminiEnabled = new CheckBox
            {
                Content = "Включить Google Gemini (основной ИИ)",
                IsChecked = settings.GeminiEnabled,
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            };

            form.Children.Add(geminiEnabled);

            var geminiKey = AddPasswordField(
                form,
                "Gemini API key (введите ваш ключ Google AI Studio)",
                settings.GeminiApiKey);

            var btnGetGeminiKey = new Button
            {
                Content = "🔑 Получить бесплатный ключ Gemini (Google AI Studio)",
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x26, 0x3B)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                Padding = new Thickness(10, 5, 10, 5),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, -4, 0, 10),
                FontSize = 11
            };
            btnGetGeminiKey.Click += (_, _) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://aistudio.google.com/app/apikey")
                    {
                        UseShellExecute = true
                    });
                }
                catch { }
            };
            form.Children.Add(btnGetGeminiKey);

            var geminiModel = AddTextField(
                form,
                "Основная модель Gemini (автопереключение: 4-hydrogen → 3.8-flash → 3.5-flash-lite)",
                settings.GeminiModel,
                "gemini-4-hydrogen");

            AddSeparator(form);

            var openAiEnabled = new CheckBox
            {
                Content = "Резерв: OpenAI-совместимый API (необязательно)",
                IsChecked = settings.OpenAiEnabled,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 8)
            };

            form.Children.Add(openAiEnabled);

            var openAiKey = AddPasswordField(
                form,
                "OpenAI API key",
                settings.OpenAiApiKey);

            var openAiBaseUrl = AddTextField(
                form,
                "OpenAI-compatible Base URL",
                settings.OpenAiBaseUrl,
                "https://api.openai.com/v1");

            var openAiModel = AddTextField(
                form,
                "OpenAI-compatible model",
                settings.OpenAiModel,
                "gpt-4o-mini");

            AddSeparator(form);

            var ollamaEnabled = new CheckBox
            {
                Content = "Резерв: локальный Ollama (только если установлен на ПК)",
                IsChecked = settings.OllamaEnabled,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 8)
            };

            form.Children.Add(ollamaEnabled);

            var ollamaBaseUrl = AddTextField(
                form,
                "Ollama Base URL",
                settings.OllamaBaseUrl,
                "http://localhost:11434");

            var ollamaModel = AddTextField(
                form,
                "Установленная модель Ollama",
                settings.OllamaModel,
                "llama3.2");

            form.Children.Add(new TextBlock
            {
                Text =
                    "Включайте Ollama только если у вас локально запущен сервер Ollama (ollama pull llama3.2).",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 12)
            });

            saveButton.Click += (_, _) =>
            {
                try
                {
                    var updatedSettings = new AiProviderSettings
                    {
                        GeminiEnabled = geminiEnabled.IsChecked == true,
                        GeminiApiKey = geminiKey.Password.Trim(),
                        GeminiModel = geminiModel.Text.Trim(),

                        OpenAiEnabled = openAiEnabled.IsChecked == true,
                        OpenAiApiKey = openAiKey.Password.Trim(),
                        OpenAiBaseUrl = openAiBaseUrl.Text.Trim(),
                        OpenAiModel = openAiModel.Text.Trim(),

                        OllamaEnabled = ollamaEnabled.IsChecked == true,
                        OllamaBaseUrl = ollamaBaseUrl.Text.Trim(),
                        OllamaModel = ollamaModel.Text.Trim()
                    };

                    AiAnalysisService.SaveProviderSettings(updatedSettings);

                    MessageBox.Show(
                        dialog,
                        "Настройки ИИ-провайдеров сохранены.",
                        "Готово",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    dialog.Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        dialog,
                        $"Не удалось сохранить настройки:\n{ex.Message}",
                        "Ошибка",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            };

            root.Children.Add(
                new ScrollViewer
                {
                    Content = form,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                });

            dialog.Content = root;
            dialog.ShowDialog();
        }

        private static PasswordBox AddPasswordField(
            Panel parent,
            string label,
            string value)
        {
            parent.Children.Add(
                new TextBlock
                {
                    Text = label,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    Margin = new Thickness(0, 0, 0, 4)
                });

            var box = new PasswordBox
            {
                Password = value ?? "",
                Padding = new Thickness(8, 6, 8, 6),
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x34, 0x47)),
                Margin = new Thickness(0, 0, 0, 10)
            };

            parent.Children.Add(box);
            return box;
        }

        private static TextBox AddTextField(
            Panel parent,
            string label,
            string value,
            string placeholder)
        {
            parent.Children.Add(
                new TextBlock
                {
                    Text = label,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    Margin = new Thickness(0, 0, 0, 4)
                });

            var box = new TextBox
            {
                Text = string.IsNullOrWhiteSpace(value) ? placeholder : value,
                Padding = new Thickness(8, 6, 8, 6),
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x34, 0x47)),
                Margin = new Thickness(0, 0, 0, 10)
            };

            parent.Children.Add(box);
            return box;
        }

        private static void AddSeparator(Panel parent)
        {
            parent.Children.Add(
                new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x34, 0x47)),
                    Margin = new Thickness(0, 4, 0, 12)
                });
        }

        private void AddQuickButton(WrapPanel panel, string label, string prompt)
        {
            var button = new Button
            {
                Content = label,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                BorderThickness = new Thickness(0)
            };

            button.Click += async (_, _) => await SendPromptAsync(prompt);
            panel.Children.Add(button);
        }

        private async Task SendPromptAsync(string text)
        {
            string question = text.Trim();

            if (string.IsNullOrWhiteSpace(question))
            {
                return;
            }

            _inputBox.Text = "";
            AppendChat($"\n> Вы: {question}");

            try
            {
                var (reply, suggested) =
                    await _aiService.AskInteractiveAsync(
                        question,
                        _specs,
                        _net,
                        _cmdService,
                        _devices);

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
                    _activeProposal = null;
                    _proposalCard.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception ex)
            {
                _activeProposal = null;
                _proposalCard.Visibility = Visibility.Collapsed;
                AppendChat($"[Ошибка ИИ]: {ex.Message}");
            }
        }

        private async Task ExecuteActiveProposalAsync()
        {
            if (_activeProposal == null)
            {
                return;
            }

            AppendChat("[Выполнение] Подождите...");

            var (success, output) =
                await _cmdService.ExecuteProposalAsync(_activeProposal);

            AppendChat(
                success
                    ? $"[Выполнено ✓]:\n{output}"
                    : $"[Ошибка ✕]:\n{output}");

            _activeProposal = null;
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