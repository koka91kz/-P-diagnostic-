using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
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
        private readonly Func<Task<string>> _runSelfTest;
        private AiProviderSettings _providerSettings;

        private readonly TextBox _chatHistory;
        private readonly TextBox _inputBox;
        private readonly Button _sendButton;
        private readonly ComboBox _providerModeSelector;
        private readonly TextBlock _thinkingIndicator;
        private readonly DispatcherTimer _thinkingTimer;
        private readonly Border _proposalCard;
        private readonly TextBlock _proposalTitle;
        private readonly TextBlock _proposalCmd;
        private string _thinkingStatus = "Агент думает";
        private bool _isBusy;
        private int _thinkingFrame;
        private SafeCommandProposal? _activeProposal;

        public AiCommandWindow(
            AiAnalysisService aiService,
            SafeCommandService cmdService,
            DriverUpdateService driverService,
            HardwareSpecsResult? specs,
            NetworkJitterResult? net,
            List<DetectedDeviceInfo> devices,
            Func<Task> onSystemChanged,
            Func<Task<string>> runSelfTest)
        {
            _aiService = aiService;
            _cmdService = cmdService;
            _specs = specs;
            _net = net;
            _devices = devices;
            _onSystemChanged = onSystemChanged;
            _runSelfTest = runSelfTest;
            _providerSettings = AiAnalysisService.LoadProviderSettings();

            Title = "CS2 CompReady // ИИ-агент (Safe-by-Design)";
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
            AddQuickButton(quickPanel, "🩺 Самотест приложения", "проведи самотест приложения");
            AddQuickButton(quickPanel, "🎯 Лучшие настройки CS2", "настрой лучшие параметры CS2 под мой ПК");

            quickPanel.Children.Add(new TextBlock
            {
                Text = "ИИ:",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 5, 6)
            });

            _providerModeSelector = new ComboBox
            {
                Width = 190,
                Margin = new Thickness(0, 0, 8, 6),
                Padding = new Thickness(6, 4, 6, 4),
                Background = Brushes.White,
                Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x44, 0x5C)),
                ItemsSource = new[] { "Встроенный чат", "Claude (Anthropic)" },
                SelectedIndex = (int)_providerSettings.AssistantMode,
                ToolTip = "Выбери модель для чата агента"
            };
            _providerModeSelector.SelectionChanged += ProviderModeSelector_SelectionChanged;
            quickPanel.Children.Add(_providerModeSelector);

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

            _thinkingIndicator = new TextBlock
            {
                Text = "● Агент думает",
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Margin = new Thickness(2, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_thinkingIndicator, 2);
            root.Children.Add(_thinkingIndicator);

            _thinkingTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(350)
            };
            _thinkingTimer.Tick += (_, _) =>
            {
                _thinkingFrame = (_thinkingFrame + 1) % 4;
                _thinkingIndicator.Text = $"● {_thinkingStatus}{new string('.', _thinkingFrame)}";
            };
            Closed += (_, _) => _thinkingTimer.Stop();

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

            Grid.SetRow(_proposalCard, 3);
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

            _sendButton = new Button
            {
                Content = "Спросить / Дать команду",
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(14, 8, 14, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };

            _sendButton.Click += async (_, _) => await SendPromptAsync(_inputBox.Text);

            Grid.SetColumn(_sendButton, 1);
            inputGrid.Children.Add(_sendButton);

            Grid.SetRow(inputGrid, 4);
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
                    "Выберите «Встроенный чат» или Claude в списке ИИ в окне агента. " +
                    "Для Claude нужен отдельный Anthropic API-ключ; подписка Claude.ai его не заменяет. " +
                    "В выбранный облачный сервис отправляется текст запроса и диагностический контекст ПК.",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var claudeKey = AddPasswordField(
                form,
                "Anthropic API key",
                settings.ClaudeApiKey);

            var claudeModel = AddTextField(
                form,
                "Модель Claude",
                settings.ClaudeModel,
                "claude-sonnet-4-5");

            var btnGetClaudeKey = new Button
            {
                Content = "🔑 Открыть Anthropic Console для создания API-ключа",
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x26, 0x3B)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0xB5, 0xFD)),
                Padding = new Thickness(10, 5, 10, 5),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, -4, 0, 10),
                FontSize = 11
            };
            btnGetClaudeKey.Click += (_, _) => OpenExternalUrl("https://console.anthropic.com/settings/keys");
            form.Children.Add(btnGetClaudeKey);

            AddSeparator(form);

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
                        AssistantMode = _providerSettings.AssistantMode,
                        ClaudeApiKey = claudeKey.Password.Trim(),
                        ClaudeModel = claudeModel.Text.Trim(),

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
                    _providerSettings = updatedSettings;
                    _providerModeSelector.SelectedIndex = (int)updatedSettings.AssistantMode;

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

        private void ProviderModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_providerModeSelector.SelectedIndex < 0 || _isBusy)
                return;

            AiAssistantMode selectedMode = (AiAssistantMode)_providerModeSelector.SelectedIndex;
            if (_providerSettings.AssistantMode == selectedMode)
                return;

            AiAssistantMode previousMode = _providerSettings.AssistantMode;
            _providerSettings.AssistantMode = selectedMode;
            try
            {
                AiAnalysisService.SaveProviderSettings(_providerSettings);
                AppendChat(
                    selectedMode == AiAssistantMode.Claude
                        ? "[ИИ] Выбран Claude. Для запросов понадобится Anthropic API-ключ."
                        : "[ИИ] Выбран встроенный чат.");
            }
            catch (Exception ex)
            {
                _providerSettings.AssistantMode = previousMode;
                _providerModeSelector.SelectedIndex = (int)previousMode;
                MessageBox.Show(
                    this,
                    $"Не удалось сохранить выбор модели: {ex.Message}",
                    "Настройка ИИ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void OpenExternalUrl(string url)
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Не удалось открыть ссылку: {ex.Message}",
                    "Настройка ИИ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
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
            if (_isBusy)
                return;

            string question = text.Trim();

            if (string.IsNullOrWhiteSpace(question))
            {
                return;
            }

            _inputBox.Text = "";
            AppendChat($"\n> Вы: {question}");
            bool isSelfTest = question.Contains("самотест", StringComparison.OrdinalIgnoreCase) ||
                              question.Contains("самодиагност", StringComparison.OrdinalIgnoreCase) ||
                              question.Contains("проверь приложение", StringComparison.OrdinalIgnoreCase) ||
                              question.Contains("тест приложения", StringComparison.OrdinalIgnoreCase);
            SetBusy(true, isSelfTest ? "Агент проверяет приложение и систему" : "Агент анализирует запрос");

            try
            {
                if (isSelfTest)
                {
                    _activeProposal = null;
                    _proposalCard.Visibility = Visibility.Collapsed;
                    AppendChat("[Самотест] Запускаю диагностику приложения, ПК, сети и устройств...");
                    string report = await _runSelfTest();
                    AppendChat($"[Самотест приложения]\n{report}");
                    return;
                }

                if (IsThemeCreationRequest(question))
                {
                    AppearanceThemePalette palette =
                        await _aiService.GenerateAppearanceThemeAsync(question);
                    var themeSettings = new AppearanceSettings
                    {
                        Theme = AppearanceTheme.Custom,
                        MenuStyle = AppearanceService.Current.MenuStyle,
                        CustomPalette = palette
                    };
                    _activeProposal = new SafeCommandProposal
                    {
                        Title = $"Применить тему «{palette.Name}»",
                        Description = palette.Description +
                                      "\nТема будет сохранена и применена только после вашего подтверждения.",
                        CommandPreview =
                            $"Фон {palette.Background} · Акцент {palette.Accent} · Текст {palette.Text}",
                        BuiltInAction = "apply_custom_theme",
                        ActionPayload = JsonSerializer.Serialize(themeSettings)
                    };
                    _proposalTitle.Text = _activeProposal.Title;
                    _proposalCmd.Text = _activeProposal.CommandPreview;
                    _proposalCard.Visibility = Visibility.Visible;
                    AppendChat(
                        $"[ИИ-агент] Подготовлена тема «{palette.Name}».\n" +
                        $"{palette.Description}\nПодтвердите её применение кнопкой ниже.");
                    return;
                }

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
            finally
            {
                SetBusy(false);
            }
        }

        private async Task ExecuteActiveProposalAsync()
        {
            if (_activeProposal == null || _isBusy)
            {
                return;
            }

            AppendChat("[Выполнение] Подождите...");
            SetBusy(true, "Агент применяет подтверждённое действие");
            try
            {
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
            catch (Exception ex)
            {
                AppendChat($"[Ошибка выполнения]: {ex.Message}");
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool isBusy, string status = "")
        {
            _isBusy = isBusy;
            _inputBox.IsEnabled = !isBusy;
            _sendButton.IsEnabled = !isBusy;
            _thinkingTimer.Stop();
            _thinkingIndicator.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
            if (isBusy)
            {
                _thinkingFrame = 0;
                _thinkingStatus = status;
                _thinkingIndicator.Text = $"● {_thinkingStatus}…";
                _thinkingTimer.Start();
            }
        }

        private static bool IsThemeCreationRequest(string question)
        {
            string lower = question.ToLowerInvariant();
            bool mentionsTheme = Regex.IsMatch(
                lower,
                @"\b(тем[ауыеой]?|оформлени[еяюй]?|палитр[ауыеой]?|дизайн[ауе]?|стил[ьяюе]?|цветов(ую|ой|ая)?)\b");
            bool wantsCreation =
                lower.Contains("придум") ||
                lower.Contains("созд") ||
                lower.Contains("сделай") ||
                lower.Contains("разработ") ||
                lower.Contains("сгенер") ||
                lower.Contains("подбер");
            return mentionsTheme && wantsCreation;
        }

        private void AppendChat(string text)
        {
            _chatHistory.AppendText("\n" + text + "\n");
            _chatHistory.ScrollToEnd();
        }
    }
}