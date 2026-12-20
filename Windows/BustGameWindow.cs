using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;
using Microsoft.Win32;

namespace CS2CompReady.Windows
{
    public class BustGameWindow : Window
    {
        private readonly BustGameService _gameService = new();
        private readonly SystemOptimizationService _optService = new();
        private readonly BackupService _backupService = new();
        private readonly SteamDiscordPriorityService _steamDiscordService = new();
        private readonly HardwareSpecsResult? _specs;
        private readonly NetworkJitterResult? _net;
        private readonly Action<string> _onLog;

        private List<BustGameProfile> _games = new();
        private BustGameProfile? _selectedGame;

        private readonly StackPanel _gamesListPanel;
        private readonly TextBlock _txtCountHeader;
        private readonly TextBlock _txtSelectedTitle;
        private readonly TextBlock _txtSelectedPath;
        private readonly TextBlock _txtSelectedStatus;
        private readonly TextBox _txtRecommendations;
        private readonly TextBox _txtActionLog;

        // Панель честного статуса оптимизации и железа ПК
        private readonly Border _borderStatusCard;
        private readonly TextBlock _txtOptSummaryMain;
        private readonly TextBlock _txtOptSummarySub;
        private readonly TextBlock _txtOptSummaryHw;

        // Чекбоксы автонастройки игры
        private readonly CheckBox _chkHighGpu;
        private readonly CheckBox _chkHighCpu;
        private readonly CheckBox _chkDisableFso;
        private readonly CheckBox _chkQosNetwork;
        private readonly CheckBox _chkCs2Autoexec;

        // Чекбоксы приоритета Steam и Discord
        private readonly CheckBox _chkDiscordPriority;
        private readonly CheckBox _chkDiscordOverlay;
        private readonly CheckBox _chkSteamPriority;

        private readonly Button _btnOptimizeOne;
        private readonly Button _btnLaunchGame;
        private readonly Button _btnRevertGame;
        private readonly Button _btnRemoveCustom;
        private readonly Button _btnChangeExe;
        private readonly Button _btnSteamDiscord;

        public BustGameWindow(HardwareSpecsResult? specs, NetworkJitterResult? net, Action<string> onLog)
        {
            _specs = specs;
            _net = net;
            _onLog = onLog ?? (_ => { });

            Title = "CS2 CompReady Engine v1.5 // BUSTGAME 🚀 — Автопоиск игр и приоритет Steam/Discord";
            Width = 1040;
            Height = 740;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0E, 0x15));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Заголовок и верхние действия
            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = "🚀 BUSTGAME — АВТОПОИСК ИГР, ДИСКРЕТНАЯ GPU И ПРИОРИТЕТ STEAM / DISCORD",
                Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                FontWeight = FontWeights.Bold,
                FontSize = 15
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Автопоиск игр на ПК, привязка дискретной GPU, отключение FSO, QoS DSCP 46 и приоритет игры над Steam и Discord.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(titleStack, 0);
            headerGrid.Children.Add(titleStack);

            var topButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var btnPickSteam = MakeButton("📂 Папка Steam", Color.FromRgb(0x13, 0x25, 0x2C), Color.FromRgb(0x67, 0xE8, 0xF9), true);
            btnPickSteam.Margin = new Thickness(0, 0, 6, 0);
            btnPickSteam.ToolTip = "Указать папку Steam (steam.exe), если она находится на другом диске";
            btnPickSteam.Click += async (_, _) => await PickSteamFolderAsync();

            var btnAddGame = MakeButton("+ Добавить игру (.exe)", Color.FromRgb(0x16, 0x26, 0x3B), Color.FromRgb(0x38, 0xBD, 0xF8), true);
            btnAddGame.Margin = new Thickness(0, 0, 6, 0);
            btnAddGame.Click += BtnAddCustomGame_Click;

            var btnRescan = MakeButton("🔍 Найти игры", Color.FromRgb(0x1B, 0x22, 0x32), Brushes.White, false);
            btnRescan.Margin = new Thickness(0, 0, 6, 0);
            btnRescan.Click += async (_, _) => await ScanGamesAsync();

            var btnOptimizeAll = MakeButton("🚀 Автонастройка всех игр", Color.FromRgb(0xF5, 0x9E, 0x0B), Color.FromRgb(0x0B, 0x0D, 0x12), true);
            btnOptimizeAll.Click += async (_, _) => await OptimizeAllGamesAsync();

            topButtons.Children.Add(btnPickSteam);
            topButtons.Children.Add(btnAddGame);
            topButtons.Children.Add(btnRescan);
            topButtons.Children.Add(btnOptimizeAll);
            Grid.SetColumn(topButtons, 1);
            headerGrid.Children.Add(topButtons);

            Grid.SetRow(headerGrid, 0);
            root.Children.Add(headerGrid);

            // Основная сетка: слева список игр, справа студия настройки
            var contentGrid = new Grid();
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(350) });
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Левая панель
            var leftCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x16, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10)
            };
            var leftStack = new Grid();
            leftStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _txtCountHeader = new TextBlock
            {
                Text = "Поиск игр на ПК...",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Margin = new Thickness(2, 0, 2, 8)
            };
            Grid.SetRow(_txtCountHeader, 0);
            leftStack.Children.Add(_txtCountHeader);

            _gamesListPanel = new StackPanel();
            var listScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _gamesListPanel
            };
            Grid.SetRow(listScroll, 1);
            leftStack.Children.Add(listScroll);
            leftCard.Child = leftStack;
            Grid.SetColumn(leftCard, 0);
            contentGrid.Children.Add(leftCard);

            // Правая панель
            var rightCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x16, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14)
            };

            var rightGrid = new Grid();
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: инфо игры
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: карточка прогноза FPS
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: рекомендации
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: чекбоксы автонастройки + steam/discord
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 4: кнопки действий
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 5: консоль логов

            // 0: Инфо выбранной игры
            var infoHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            infoHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            infoHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var gameTextStack = new StackPanel();
            _txtSelectedTitle = new TextBlock
            {
                Text = "Выберите игру слева или добавьте свою (.exe)",
                Foreground = Brushes.White,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold
            };
            _txtSelectedPath = new TextBlock
            {
                Text = "Путь: —",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 10.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 2)
            };
            _txtSelectedStatus = new TextBlock
            {
                Text = "Статус: ожидание выбора",
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            gameTextStack.Children.Add(_txtSelectedTitle);
            gameTextStack.Children.Add(_txtSelectedPath);
            gameTextStack.Children.Add(_txtSelectedStatus);
            Grid.SetColumn(gameTextStack, 0);
            infoHeader.Children.Add(gameTextStack);

            _btnChangeExe = MakeButton("📂 Указать .exe", Color.FromRgb(0x1B, 0x24, 0x36), Color.FromRgb(0x93, 0xC5, 0xFD), false);
            _btnChangeExe.VerticalAlignment = VerticalAlignment.Top;
            _btnChangeExe.Click += BtnChangeSelectedExe_Click;
            Grid.SetColumn(_btnChangeExe, 1);
            infoHeader.Children.Add(_btnChangeExe);

            Grid.SetRow(infoHeader, 0);
            rightGrid.Children.Add(infoHeader);

            // 1: Карточка реального состояния оптимизации и железа ПК
            _borderStatusCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0C, 0x14, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x3A, 0x5F)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed
            };
            var statusStack = new StackPanel();
            _txtOptSummaryMain = new TextBlock
            {
                Text = "📊 Проверка параметров оптимизации...",
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontWeight = FontWeights.Bold,
                FontSize = 12
            };
            _txtOptSummarySub = new TextBlock
            {
                Text = "",
                Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99)),
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _txtOptSummaryHw = new TextBlock
            {
                Text = "",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 10.5,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            statusStack.Children.Add(_txtOptSummaryMain);
            statusStack.Children.Add(_txtOptSummarySub);
            statusStack.Children.Add(_txtOptSummaryHw);
            _borderStatusCard.Child = statusStack;
            Grid.SetRow(_borderStatusCard, 1);
            rightGrid.Children.Add(_borderStatusCard);

            // 2: Рекомендации
            _txtRecommendations = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0E, 0x16)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0xF3, 0xD0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
                FontSize = 11,
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 8),
                Text = "Здесь появятся оптимальные рекомендации для выбранной игры."
            };
            Grid.SetRow(_txtRecommendations, 2);
            rightGrid.Children.Add(_txtRecommendations);

            // 3: Чекбоксы автонастройки + приоритет Steam и Discord
            var checksBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x12, 0x1C)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x27, 0x38)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var checksPanel = new StackPanel();

            checksPanel.Children.Add(new TextBlock
            {
                Text = "НАСТРОЙКИ СИСТЕМЫ И ИГРОВОГО ПРОЦЕССА:",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontWeight = FontWeights.Bold,
                FontSize = 10,
                Margin = new Thickness(0, 0, 0, 3)
            });

            _chkHighGpu = MakeCheck("Дискретная видеокарта — Высокая производительность (GpuPreference=2)", true);
            _chkHighCpu = MakeCheck("Высокий приоритет CPU (IFEO PerfOptions — автоматически пропускается для CS2 ради VAC/старта)", true);
            _chkDisableFso = MakeCheck("Отключить оптимизацию во весь экран (для CS2 безопасно очищается во избежание чёрного экрана)", true);
            _chkQosNetwork = MakeCheck("Игровой сетевой приоритет QoS DSCP 46 (выкл. по умолчанию — может вызывать пинг 1000 мс в CS2 Premier)", false);
            _chkCs2Autoexec = MakeCheck("[Только CS2, опционально] Создать оптимальный autoexec.cfg в найденной папке игры", false);

            checksPanel.Children.Add(_chkHighGpu);
            checksPanel.Children.Add(_chkHighCpu);
            checksPanel.Children.Add(_chkDisableFso);
            checksPanel.Children.Add(_chkQosNetwork);
            checksPanel.Children.Add(_chkCs2Autoexec);

            // Блок приоритета над Steam и Discord
            checksPanel.Children.Add(new TextBlock
            {
                Text = "ПРИОРИТЕТ ИГРЫ НАД STEAM И DISCORD (0% ЗАДЕРЖЕК И +VRAM):",
                Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                FontWeight = FontWeights.Bold,
                FontSize = 10,
                Margin = new Thickness(0, 6, 0, 3)
            });

            _chkDiscordPriority = MakeCheck("Приоритет Discord: снизить CPU до «Below Normal» (игра получает 100% ядер)", true);
            _chkDiscordOverlay = MakeCheck("Discord: отключить оверлей и фоновое аппаратное ускорение (освобождает до 800 МБ VRAM)", true);
            _chkSteamPriority = MakeCheck("Steam: запретить обновления во время игры и снизить приоритет steamwebhelper", true);

            checksPanel.Children.Add(_chkDiscordPriority);
            checksPanel.Children.Add(_chkDiscordOverlay);
            checksPanel.Children.Add(_chkSteamPriority);

            checksBorder.Child = checksPanel;
            Grid.SetRow(checksBorder, 3);
            rightGrid.Children.Add(checksBorder);

            // 4: Кнопки управления выбранной игрой
            var gameActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _btnOptimizeOne = MakeButton("⚡ Автонастройка игры", Color.FromRgb(0xF5, 0x9E, 0x0B), Color.FromRgb(0x0B, 0x0D, 0x12), true);
            _btnOptimizeOne.Margin = new Thickness(0, 0, 6, 5);
            _btnOptimizeOne.Click += async (_, _) => await OptimizeSelectedGameAsync();

            _btnSteamDiscord = MakeButton("🎙 Настроить Steam & Discord для игры", Color.FromRgb(0x1E, 0x1B, 0x4B), Color.FromRgb(0xA5, 0xB4, 0xFC), true);
            _btnSteamDiscord.Margin = new Thickness(0, 0, 6, 5);
            _btnSteamDiscord.Click += (_, _) => ApplySteamDiscordPriority();

            _btnLaunchGame = MakeButton("▶ Буст и запуск игры", Color.FromRgb(0x10, 0xB9, 0x81), Color.FromRgb(0x04, 0x21, 0x17), true);
            _btnLaunchGame.Margin = new Thickness(0, 0, 6, 5);
            _btnLaunchGame.Click += async (_, _) => await LaunchSelectedGameAsync();

            _btnRevertGame = MakeButton("↺ Сбросить твики", Color.FromRgb(0x1E, 0x29, 0x3B), Color.FromRgb(0xCB, 0xD5, 0xE1), false);
            _btnRevertGame.Margin = new Thickness(0, 0, 6, 5);
            _btnRevertGame.Click += (_, _) => RevertSelectedGame();

            _btnRemoveCustom = MakeButton("🗑 Удалить из списка", Color.FromRgb(0x2E, 0x17, 0x1B), Color.FromRgb(0xF8, 0x71, 0x71), false);
            _btnRemoveCustom.Margin = new Thickness(0, 0, 0, 5);
            _btnRemoveCustom.Visibility = Visibility.Collapsed;
            _btnRemoveCustom.Click += (_, _) => RemoveSelectedCustomGame();

            gameActions.Children.Add(_btnOptimizeOne);
            gameActions.Children.Add(_btnSteamDiscord);
            gameActions.Children.Add(_btnLaunchGame);
            gameActions.Children.Add(_btnRevertGame);
            gameActions.Children.Add(_btnRemoveCustom);
            Grid.SetRow(gameActions, 4);
            rightGrid.Children.Add(gameActions);

            // 5: Консоль BUSTGAME
            _txtActionLog = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x08, 0x0A, 0x0F)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x25, 0x34)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10.5,
                Padding = new Thickness(8),
                Text = "[BUSTGAME] Инициализация автоматического поиска игр..."
            };
            Grid.SetRow(_txtActionLog, 5);
            rightGrid.Children.Add(_txtActionLog);

            rightCard.Child = rightGrid;
            Grid.SetColumn(rightCard, 2);
            contentGrid.Children.Add(rightCard);

            Grid.SetRow(contentGrid, 1);
            root.Children.Add(contentGrid);

            // Низ окна
            var footer = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            footer.Children.Add(new TextBlock
            {
                Text = "Все изменения применяются безопасно через стандартные ключи Windows и полностью обратимы.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            });
            var btnClose = MakeButton("Закрыть", Color.FromRgb(0x1B, 0x22, 0x32), Brushes.White, false);
            btnClose.HorizontalAlignment = HorizontalAlignment.Right;
            btnClose.Click += (_, _) => Close();
            footer.Children.Add(btnClose);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
            Loaded += async (_, _) => await ScanGamesAsync();
        }

        private async Task ScanGamesAsync()
        {
            _txtCountHeader.Text = "⏳ Поиск CS2 и игр на всех дисках...";
            AppendLocalLog("[Scan] Глубокое сканирование CS2, Steam, Epic Games, Riot, ярлыков и реестра...");

            string? previousId = _selectedGame?.Id;
            var scanResult = await Task.Run(() =>
            {
                var libs = Cs2ConfigService.GetAllSteamLibraryPaths();
                var list = _gameService.DiscoverAllGames();
                return (Libs: libs, Games: list);
            });

            _games = scanResult.Games;

            RenderGamesList();
            if (!string.IsNullOrWhiteSpace(previousId))
            {
                SelectGame(_games.FirstOrDefault(g => g.Id == previousId) ?? _games.FirstOrDefault());
            }
            else
            {
                SelectGame(_games.FirstOrDefault());
            }

            if (scanResult.Libs.Count > 0)
            {
                AppendLocalLog($"[Steam] Найдено папок Steam ({scanResult.Libs.Count}): {string.Join(" | ", scanResult.Libs)}");
            }
            else
            {
                AppendLocalLog("[Steam] Папка Steam не обнаружена автоматически — нажмите «📂 Папка Steam» вверху и выберите steam.exe.");
            }

            AppendLocalLog($"[Scan] Найдено игр: {_games.Count}. CS2 найден: {(_games.Any(g => g.IsCs2) ? "Да" : "Нет (укажите cs2.exe или папку Steam)")}");
        }

        private async Task PickSteamFolderAsync()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Выберите steam.exe (или любой файл в папке Steam)",
                Filter = "Steam (steam.exe)|steam.exe|Игры / файлы (*.*)|*.*",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() != true) return;

            string? dir = Path.GetDirectoryName(dlg.FileName);
            while (!string.IsNullOrWhiteSpace(dir))
            {
                if (Directory.Exists(Path.Combine(dir, "steamapps")) || File.Exists(Path.Combine(dir, "steam.exe")))
                {
                    Cs2ConfigService.SaveCustomSteamPath(dir);
                    AppendLocalLog($"[Steam] Сохранена папка Steam: {dir}");
                    _onLog($"[BUSTGAME] Указана папка Steam: {dir}");
                    await ScanGamesAsync();
                    return;
                }
                dir = Path.GetDirectoryName(dir);
            }

            string? fallback = Path.GetDirectoryName(dlg.FileName);
            if (!string.IsNullOrWhiteSpace(fallback))
            {
                Cs2ConfigService.SaveCustomSteamPath(fallback);
                await ScanGamesAsync();
            }
        }

        private void RenderGamesList()
        {
            _gamesListPanel.Children.Clear();
            _txtCountHeader.Text = $"БИБЛИОТЕКА ИГР ({_games.Count})";

            if (_games.Count == 0)
            {
                _gamesListPanel.Children.Add(new TextBlock
                {
                    Text = "Игры не найдены автоматически.\nНажмите «+ Добавить игру (.exe)» вверху, чтобы добавить CS2 или любую другую игру.",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11.5,
                    Margin = new Thickness(4)
                });
                return;
            }

            foreach (var game in _games)
            {
                bool isSel = _selectedGame?.Id == game.Id;
                var card = new Border
                {
                    Background = new SolidColorBrush(isSel ? Color.FromRgb(0x1C, 0x27, 0x3D) : Color.FromRgb(0x16, 0x1B, 0x28)),
                    BorderBrush = new SolidColorBrush(isSel ? Color.FromRgb(0xF5, 0x9E, 0x0B) : Color.FromRgb(0x22, 0x2A, 0x3D)),
                    BorderThickness = new Thickness(isSel ? 1.5 : 1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = System.Windows.Input.Cursors.Hand
                };

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var iconTxt = new TextBlock
                {
                    Text = game.IconEmoji,
                    FontSize = 18,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                Grid.SetColumn(iconTxt, 0);
                row.Children.Add(iconTxt);

                var info = new StackPanel();
                info.Children.Add(new TextBlock
                {
                    Text = game.Name,
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = 12,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.Children.Add(new TextBlock
                {
                    Text = $"{game.Platform} · {(string.IsNullOrWhiteSpace(game.ExePath) ? "нет .exe" : Path.GetFileName(game.ExePath))}",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 10,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.Children.Add(new TextBlock
                {
                    Text = $"GPU: {(game.HasDiscreteGpuFlag ? "✓" : "—")} · CPU: {(game.HasHighCpuPriority ? "✓" : "—")} · FSO Off: {(game.HasFsoDisabled ? "✓" : "—")}",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(info, 1);
                row.Children.Add(info);

                var badge = new TextBlock
                {
                    Text = game.IsOptimized ? "✓ БУСТ" : "○ СТОК",
                    Foreground = new SolidColorBrush(game.IsOptimized ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0xF5, 0x9E, 0x0B)),
                    FontWeight = FontWeights.Bold,
                    FontSize = 10,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                Grid.SetColumn(badge, 2);
                row.Children.Add(badge);

                card.Child = row;
                card.MouseLeftButtonDown += (_, _) =>
                {
                    SelectGame(game);
                    RenderGamesList();
                };
                _gamesListPanel.Children.Add(card);
            }
        }

        private void SelectGame(BustGameProfile? game)
        {
            _selectedGame = game;
            bool hasGame = game != null;
            _btnOptimizeOne.IsEnabled = hasGame;
            _btnLaunchGame.IsEnabled = hasGame;
            _btnRevertGame.IsEnabled = hasGame;
            _btnChangeExe.IsEnabled = hasGame;
            _btnSteamDiscord.IsEnabled = hasGame;

            if (game == null)
            {
                _txtSelectedTitle.Text = "Выберите игру слева или добавьте свою (.exe)";
                _txtSelectedPath.Text = "Путь: —";
                _txtSelectedStatus.Text = "Статус: нет выбранной игры";
                _borderStatusCard.Visibility = Visibility.Collapsed;
                _txtRecommendations.Text = "Нажмите «+ Добавить игру (.exe)», чтобы добавить любую игру с вашего ПК.";
                _btnRemoveCustom.Visibility = Visibility.Collapsed;
                _chkCs2Autoexec.Visibility = Visibility.Collapsed;
                return;
            }

            _txtSelectedTitle.Text = $"{game.IconEmoji} {game.Name} ({game.Platform})";
            _txtSelectedPath.Text = $"Файл: {(string.IsNullOrWhiteSpace(game.ExePath) ? "Не найден" : game.ExePath)}";
            _txtSelectedStatus.Text = game.IsOptimized
                ? "✓ Автонастройка применена (Дискретная GPU + CPU High + FSO Off)"
                : "⚠ Стандартные настройки Windows — нажмите «⚡ Автонастройка игры»";
            _txtSelectedStatus.Foreground = new SolidColorBrush(game.IsOptimized
                ? Color.FromRgb(0x10, 0xB9, 0x81)
                : Color.FromRgb(0xF5, 0x9E, 0x0B));

            _borderStatusCard.Visibility = Visibility.Visible;
            _txtOptSummaryMain.Text = $"🎮 Флаги Windows: GPU High {(game.HasDiscreteGpuFlag ? "✓" : "✕")}  |  CPU High {(game.HasHighCpuPriority ? "✓" : "✕")}  |  FSO Off {(game.HasFsoDisabled ? "✓" : "✕")}  |  QoS DSCP 46 {(game.HasQosPriority ? "✓" : "—")}";
            _txtOptSummarySub.Text = $"{(_specs?.DeviceModeLabel ?? "ПК")}  •  Свободно ОЗУ: {(_specs?.RamFreeGb ?? 0):F1} / {(_specs?.RamTotalGb ?? 16)} GB  •  Экран: {(_specs?.ScreenRefreshRateHz ?? 60)} Hz";
            _txtOptSummaryHw.Text = $"Система: {_specs?.Cpu ?? "CPU"}  •  {_specs?.Gpu ?? "GPU"}  •  Питание: {_specs?.ActivePowerSchemeName ?? "—"}";

            _txtRecommendations.Text = _gameService.GetRecommendedGuide(game, _specs, _net);
            _chkCs2Autoexec.Visibility = game.IsCs2 ? Visibility.Visible : Visibility.Collapsed;
            _btnRemoveCustom.Visibility = game.IsCustomAdded ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnAddCustomGame_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Выберите файл игры (.exe) или ярлык (.url / .lnk)",
                Filter = "Игры и ярлыки (*.exe;*.url;*.lnk)|*.exe;*.url;*.lnk|Все файлы (*.*)|*.*",
                CheckFileExists = true
            };

            if (dlg.ShowDialog() != true) return;

            var added = _gameService.AddCustomGame(dlg.FileName);
            _games.RemoveAll(g => g.ExePath.Equals(added.ExePath, StringComparison.OrdinalIgnoreCase));
            _games.Insert(0, added);
            SelectGame(added);
            RenderGamesList();

            AppendLocalLog($"[+] Добавлена игра: {added.Name} ({added.ExePath})");
            _onLog($"[BUSTGAME] Добавлена игра: {added.Name}");
        }

        private void BtnChangeSelectedExe_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedGame == null) return;
            var dlg = new OpenFileDialog
            {
                Title = $"Укажите .exe для {_selectedGame.Name}",
                Filter = "Исполняемые файлы (*.exe)|*.exe",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() != true) return;

            _selectedGame.ExePath = dlg.FileName;
            _selectedGame.InstallDir = Path.GetDirectoryName(dlg.FileName) ?? "";
            if (_selectedGame.IsCs2 || Path.GetFileName(dlg.FileName).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase))
            {
                Cs2ConfigService.SaveCustomCs2ExePath(dlg.FileName);
            }
            else
            {
                _gameService.AddCustomGame(dlg.FileName, _selectedGame.Name);
            }
            BustGameService.RefreshStatus(_selectedGame);
            SelectGame(_selectedGame);
            RenderGamesList();
            AppendLocalLog($"[Path] Обновлён путь к игре: {dlg.FileName}");
        }

        private void ApplySteamDiscordPriority()
        {
            AppendLocalLog("[Priority] Применение лучшего в мире приоритета игры над Steam и Discord...");
            var logs = _steamDiscordService.ApplyGamePriorityOptimizations(
                _chkDiscordPriority.IsChecked == true,
                _chkDiscordOverlay.IsChecked == true,
                _chkSteamPriority.IsChecked == true,
                _chkSteamPriority.IsChecked == true,
                false);

            foreach (var l in logs)
            {
                AppendLocalLog(l);
                _onLog(l);
            }
            MessageBox.Show("Приоритет Steam и Discord в пользу игры успешно настроен!\n\n• CPU процессы Discord переведены в фоновый режим\n• Оверлей и фоновое ускорение отключены для экономии VRAM\n• Фоновые обновления Steam во время игры запрещены",
                "🎙 Приоритет Steam и Discord", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task OptimizeSelectedGameAsync()
        {
            if (_selectedGame == null) return;
            bool gpu = _chkHighGpu.IsChecked == true;
            bool cpu = _chkHighCpu.IsChecked == true;
            bool fso = _chkDisableFso.IsChecked == true;
            bool qos = _chkQosNetwork.IsChecked == true;
            bool cs2Cfg = _chkCs2Autoexec.IsChecked == true;
            var target = _selectedGame;

            _btnOptimizeOne.IsEnabled = false;
            AppendLocalLog($"[Boost] Применение автонастройки и приоритета над Steam/Discord для {target.Name}...");

            var logs = await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                _optService.BoostPcForGaming(false);

                // Применяем приоритет Steam и Discord
                var sdLogs = _steamDiscordService.ApplyGamePriorityOptimizations(
                    _chkDiscordPriority.IsChecked == true,
                    _chkDiscordOverlay.IsChecked == true,
                    _chkSteamPriority.IsChecked == true,
                    _chkSteamPriority.IsChecked == true,
                    false);

                var gLogs = _gameService.OptimizeGame(target, gpu, cpu, fso, qos, cs2Cfg, _specs, _net);
                sdLogs.AddRange(gLogs);
                return sdLogs;
            });

            foreach (var l in logs) AppendLocalLog(l);
            _onLog($"[BUSTGAME] Автонастройка и приоритет Steam/Discord выполнены: {target.Name}");
            SelectGame(target);
            RenderGamesList();
            _btnOptimizeOne.IsEnabled = true;
        }

        private async Task OptimizeAllGamesAsync()
        {
            if (_games.Count == 0)
            {
                MessageBox.Show("Сначала добавьте хотя бы одну игру (.exe).", "BUSTGAME", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            AppendLocalLog($"[Boost All] Автонастройка системы, Steam/Discord и всех найденных игр ({_games.Count})...");
            await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                _optService.BoostPcForGaming(false);
                var sdLogs = _steamDiscordService.ApplyGamePriorityOptimizations(true, true, true, true, false);
                foreach (var l in sdLogs) Dispatcher.Invoke(() => AppendLocalLog(l));

                foreach (var g in _games)
                {
                    var logs = _gameService.OptimizeGame(g, true, true, true, true, g.IsCs2, _specs, _net);
                    foreach (var l in logs) Dispatcher.Invoke(() => AppendLocalLog(l));
                }
            });

            SelectGame(_selectedGame);
            RenderGamesList();
            _onLog($"[BUSTGAME] Автонастройка выполнена для всех игр ({_games.Count}) + приоритет над Steam/Discord.");
            MessageBox.Show($"Автонастройка по рекомендациям применена для всех {_games.Count} игр + Steam и Discord отдают приоритет игре!", "🚀 BUSTGAME", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task LaunchSelectedGameAsync()
        {
            if (_selectedGame == null) return;
            var target = _selectedGame;
            AppendLocalLog($"[Launch] Запуск системного буста, приоритета Steam/Discord и игры {target.Name}...");

            // Обеспечиваем фоновый приоритет Discord перед запуском
            _steamDiscordService.ApplyGamePriorityOptimizations(true, true, true, true, false);

            string msg = await Task.Run(() => _gameService.LaunchGameWithBoost(target));
            AppendLocalLog($"▶ {msg}");
            _onLog($"[BUSTGAME] {msg}");
        }

        private void RevertSelectedGame()
        {
            if (_selectedGame == null) return;
            var logs = _gameService.RevertGameOptimization(_selectedGame);
            foreach (var l in logs) AppendLocalLog(l);
            SelectGame(_selectedGame);
            RenderGamesList();
        }

        private void RemoveSelectedCustomGame()
        {
            if (_selectedGame == null || !_selectedGame.IsCustomAdded) return;
            _gameService.RemoveCustomGame(_selectedGame.Id);
            AppendLocalLog($"🗑 Удалена из списка: {_selectedGame.Name}");
            _games.Remove(_selectedGame);
            SelectGame(_games.FirstOrDefault());
            RenderGamesList();
        }

        private void AppendLocalLog(string line)
        {
            _txtActionLog.Text += Environment.NewLine + line;
            _txtActionLog.ScrollToEnd();
        }

        private static Button MakeButton(string text, Color bg, Brush fg, bool bold) => new()
        {
            Content = text,
            Background = new SolidColorBrush(bg),
            Foreground = fg,
            FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold,
            Padding = new Thickness(12, 7, 12, 7),
            BorderThickness = new Thickness(0)
        };

        private static Button MakeButton(string text, Color bg, Color fg, bool bold) =>
            MakeButton(text, bg, new SolidColorBrush(fg), bold);

        private static CheckBox MakeCheck(string text, bool isChecked) => new()
        {
            Content = text,
            IsChecked = isChecked,
            Foreground = Brushes.White,
            FontSize = 11,
            Margin = new Thickness(0, 2, 0, 2)
        };
    }
}
