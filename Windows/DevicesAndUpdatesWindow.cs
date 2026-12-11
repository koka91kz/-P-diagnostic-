using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class DevicesAndUpdatesWindow : Window
    {
        private readonly DeviceAndAppUpdateCenterService _centerService = new();
        private readonly HardwareSpecsResult? _specs;
        private readonly Action<string> _onLog;

        private List<DetectedGamingPeripheral> _peripherals = new();
        private List<WingetUpgradeItem> _wingetUpgrades = new();
        private List<GamingUtilityItem> _utilities = new();

        private readonly StackPanel _peripheralsPanel;
        private readonly StackPanel _wingetPanel;
        private readonly StackPanel _utilitiesPanel;
        private readonly TextBlock _txtScanStatus;
        private readonly TextBlock _txtProgressStatus;
        private readonly ProgressBar _progressBar;
        private readonly Button _btnScanAll;
        private readonly Button _btnApplyConfirmed;
        private readonly TextBox _txtCustomTitle;
        private readonly TextBox _txtCustomTarget;
        private readonly CheckBox _chkCustomIsWinget;

        private readonly List<(CheckBox Box, WingetUpgradeItem Item)> _wingetChecks = new();
        private readonly List<(CheckBox Box, GamingUtilityItem Item)> _utilChecks = new();

        public DevicesAndUpdatesWindow(HardwareSpecsResult? specs, Action<string> onLog)
        {
            _specs = specs;
            _onLog = onLog ?? (_ => { });

            Title = "CS2 CompReady Engine v1.5 // Центр девайсов, периферии и обновлений ПК";
            Width = 1040;
            Height = 760;
            MinWidth = 880;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Peripherals strip
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2 columns: Winget + Utilities
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Add custom tool
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Progress + Confirm execute

            // 0. Header
            var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = "🎛 УМНЫЙ ЦЕНТР ДРАЙВЕРОВ, ПЕРИФЕРИИ И ОБНОВЛЕНИЙ ПК",
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontWeight = FontWeights.Bold,
                FontSize = 15
            });
            _txtScanStatus = new TextBlock
            {
                Text = "Сканирование периферии по VID (Logitech, Razer, SteelSeries, HyperX, ASUS, Lamzu, Pulsar, Bloody) и winget...",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 3, 0, 0)
            };
            titleStack.Children.Add(_txtScanStatus);
            Grid.SetColumn(titleStack, 0);
            header.Children.Add(titleStack);

            var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnScanAll = MakeBtn("🔄 Проверить и обновить все программы и периферию на ПК", Color.FromRgb(0x16, 0x22, 0x35), Color.FromRgb(0x38, 0xBD, 0xF8), true);
            _btnScanAll.Margin = new Thickness(0, 0, 8, 0);
            _btnScanAll.Click += async (_, _) => await ScanEverythingAsync();

            var btnOpenDownloads = MakeBtn("📂 Downloads", Color.FromRgb(0x1B, 0x22, 0x32), Color.FromRgb(0xFB, 0xBF, 0x24), false);
            btnOpenDownloads.ToolTip = AppInstallService.DownloadsDir;
            btnOpenDownloads.Click += (_, _) =>
            {
                AppInstallService.EnsureDirectories();
                try { Process.Start(new ProcessStartInfo(AppInstallService.DownloadsDir) { UseShellExecute = true }); } catch { }
            };

            topActions.Children.Add(_btnScanAll);
            topActions.Children.Add(btnOpenDownloads);
            Grid.SetColumn(topActions, 1);
            header.Children.Add(topActions);

            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // 1. Detected WMI Peripherals
            var periphCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x23, 0x30)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var periphStack = new StackPanel();
            periphStack.Children.Add(new TextBlock
            {
                Text = "ОБНАРУЖЕННАЯ ПЕРИФЕРИЯ И УСТРОЙСТВА (WMI PnP VID / ЗВУК / МОНИТОР):",
                Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 6)
            });
            _peripheralsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            var periphScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _peripheralsPanel
            };
            periphStack.Children.Add(periphScroll);
            periphCard.Child = periphStack;
            Grid.SetRow(periphCard, 1);
            root.Children.Add(periphCard);

            // 2. Main 2-column grid
            var mainGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

            // Left: Winget updates
            var leftCard = MakeSectionCard("ОБНОВЛЕНИЯ УСТАНОВЛЕННЫХ ПРОГРАММ (WINGET UPGRADE)", Color.FromRgb(0x10, 0xB9, 0x81), out _wingetPanel);
            Grid.SetColumn(leftCard, 0);
            mainGrid.Children.Add(leftCard);

            // Right: Recommended Utilities + Custom tools
            var rightCard = MakeSectionCard("ФИРМЕННОЕ ПО ПЕРИФЕРИИ, ДРАЙВЕРЫ GPU И КИБЕРСПОРТ-УТИЛИТЫ", Color.FromRgb(0xA7, 0x8B, 0xFA), out _utilitiesPanel);
            Grid.SetColumn(rightCard, 2);
            mainGrid.Children.Add(rightCard);

            Grid.SetRow(mainGrid, 2);
            root.Children.Add(mainGrid);

            // 3. Custom User Tool row (custom_tools.json)
            var customBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x23, 0x30)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var customGrid = new Grid();
            customGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            customGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            customGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            customGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            customGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            customGrid.Children.Add(new TextBlock
            {
                Text = "➕ Своя утилита:",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontWeight = FontWeights.SemiBold,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _txtCustomTitle = new TextBox
            {
                Text = "Например: Discord",
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x2E, 0x42)),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetColumn(_txtCustomTitle, 1);
            customGrid.Children.Add(_txtCustomTitle);

            _txtCustomTarget = new TextBox
            {
                Text = "Discord.Discord (Winget ID) или https://...",
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x67, 0xE8, 0xF9)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x2E, 0x42)),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_txtCustomTarget, 2);
            customGrid.Children.Add(_txtCustomTarget);

            _chkCustomIsWinget = new CheckBox
            {
                Content = "Это Winget ID",
                IsChecked = true,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_chkCustomIsWinget, 3);
            customGrid.Children.Add(_chkCustomIsWinget);

            var btnAddCustom = MakeBtn("Добавить в custom_tools.json", Color.FromRgb(0x1E, 0x29, 0x3B), Color.FromRgb(0x34, 0xD3, 0x99), true);
            btnAddCustom.Click += BtnAddCustom_Click;
            Grid.SetColumn(btnAddCustom, 4);
            customGrid.Children.Add(btnAddCustom);

            customBorder.Child = customGrid;
            Grid.SetRow(customBorder, 3);
            root.Children.Add(customBorder);

            // 4. Progress + Confirmed Install bar
            var footer = new StackPanel();
            _progressBar = new ProgressBar
            {
                Height = 7,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1B, 0x26)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 6)
            };
            footer.Children.Add(_progressBar);

            var actionGrid = new Grid();
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtProgressStatus = new TextBlock
            {
                Text = $"Папка скачивания: {AppInstallService.DownloadsDir} • Обновление начинается только после вашего подтверждения.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(_txtProgressStatus, 0);
            actionGrid.Children.Add(_txtProgressStatus);

            _btnApplyConfirmed = MakeBtn("⚡ Разрешить и обновить / скачать выбранное", Color.FromRgb(0x10, 0xB9, 0x81), Color.FromRgb(0x04, 0x21, 0x17), true);
            _btnApplyConfirmed.Margin = new Thickness(0, 0, 8, 0);
            _btnApplyConfirmed.Click += async (_, _) => await ExecuteConfirmedBatchAsync();
            Grid.SetColumn(_btnApplyConfirmed, 1);
            actionGrid.Children.Add(_btnApplyConfirmed);

            var btnClose = MakeBtn("Закрыть", Color.FromRgb(0x1B, 0x22, 0x32), Brushes.White, false);
            btnClose.Click += (_, _) => Close();
            Grid.SetColumn(btnClose, 2);
            actionGrid.Children.Add(btnClose);

            footer.Children.Add(actionGrid);
            Grid.SetRow(footer, 4);
            root.Children.Add(footer);

            Content = root;
            Loaded += async (_, _) => await ScanEverythingAsync();
        }

        private async Task ScanEverythingAsync()
        {
            _btnScanAll.IsEnabled = false;
            _btnApplyConfirmed.IsEnabled = false;
            _progressBar.IsIndeterminate = true;
            _txtScanStatus.Text = "⏳ Сканирование WMI (VID устройств) и поиск доступных обновлений через winget...";

            var periphTask = _centerService.ScanPeripheralsViaWmiAsync();
            var wingetTask = _centerService.ScanWingetUpgradesAsync();
            await Task.WhenAll(periphTask, wingetTask);

            _peripherals = periphTask.Result;
            var (upgrades, wingetMsg) = wingetTask.Result;
            _wingetUpgrades = upgrades;
            _utilities = _centerService.BuildUtilitiesCatalog(_specs, _peripherals);

            RenderPeripherals();
            RenderWingetList();
            RenderUtilitiesList();

            _progressBar.IsIndeterminate = false;
            _progressBar.Value = 0;
            _txtScanStatus.Text = $"✓ Устройств (VID/Звук/Монитор): {_peripherals.Count} • {wingetMsg}";
            _btnScanAll.IsEnabled = true;
            _btnApplyConfirmed.IsEnabled = true;
        }

        private void RenderPeripherals()
        {
            _peripheralsPanel.Children.Clear();
            if (_peripherals.Count == 0)
            {
                _peripheralsPanel.Children.Add(new TextBlock
                {
                    Text = "Игровая периферия по известным VID не обнаружена (стандартные HID/USB).",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 11.5
                });
                return;
            }

            foreach (var p in _peripherals)
            {
                var chip = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1D, 0x2B)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x28, 0x35, 0x4E)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                var st = new StackPanel();
                st.Children.Add(new TextBlock
                {
                    Text = $"{p.Brand} · {p.Category}",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                    FontWeight = FontWeights.Bold,
                    FontSize = 10.5
                });
                st.Children.Add(new TextBlock
                {
                    Text = $"{p.DeviceName} ({p.VendorId})",
                    Foreground = Brushes.White,
                    FontSize = 11,
                    MaxWidth = 260,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                chip.Child = st;
                _peripheralsPanel.Children.Add(chip);
            }
        }

        private void RenderWingetList()
        {
            _wingetPanel.Children.Clear();
            _wingetChecks.Clear();

            if (_wingetUpgrades.Count == 0)
            {
                _wingetPanel.Children.Add(new TextBlock
                {
                    Text = "Обновлений через winget не найдено (или winget не установлен в этой системе).",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                });
                return;
            }

            foreach (var upg in _wingetUpgrades)
            {
                var box = new CheckBox
                {
                    IsChecked = upg.IsSelected,
                    Foreground = Brushes.White,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 0, 6),
                    Content = $"{upg.Name} [{upg.Id}]  ({upg.InstalledVersion} → {upg.AvailableVersion})"
                };
                _wingetChecks.Add((box, upg));
                _wingetPanel.Children.Add(box);
            }
        }

        private void RenderUtilitiesList()
        {
            _utilitiesPanel.Children.Clear();
            _utilChecks.Clear();

            foreach (var util in _utilities)
            {
                var row = new Border
                {
                    Background = new SolidColorBrush(util.IsRecommendedForThisPc ? Color.FromRgb(0x13, 0x21, 0x1D) : Color.FromRgb(0x14, 0x18, 0x22)),
                    BorderBrush = new SolidColorBrush(util.IsRecommendedForThisPc ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0x23, 0x2A, 0x3B)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 0, 0, 6)
                };

                var st = new StackPanel();
                string tag = util.IsRecommendedForThisPc ? " [РЕКОМЕНДУЕТСЯ ПОД ВАШ ПК]" : (util.IsCustom ? " [СВОЯ ССЫЛКА]" : "");
                var box = new CheckBox
                {
                    IsChecked = util.IsSelected,
                    Foreground = util.IsRecommendedForThisPc ? new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99)) : Brushes.White,
                    FontWeight = util.IsRecommendedForThisPc ? FontWeights.Bold : FontWeights.SemiBold,
                    FontSize = 11.5,
                    Content = $"{util.Title}{tag} ({util.ActionType})"
                };
                st.Children.Add(box);
                st.Children.Add(new TextBlock
                {
                    Text = util.Description,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 10.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(22, 2, 0, 0)
                });
                row.Child = st;
                _utilChecks.Add((box, util));
                _utilitiesPanel.Children.Add(row);
            }
        }

        private void BtnAddCustom_Click(object sender, RoutedEventArgs e)
        {
            string title = _txtCustomTitle.Text.Trim();
            string target = _txtCustomTarget.Text.Trim();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(target) || target.Contains("(Winget ID)"))
            {
                MessageBox.Show("Введите название программы и точный Winget ID (или прямую ссылку https://...).", "Своя утилита", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _centerService.AddCustomTool(title, target, _chkCustomIsWinget.IsChecked == true);
            _utilities = _centerService.BuildUtilitiesCatalog(_specs, _peripherals);
            RenderUtilitiesList();
            _onLog($"[Devices Center] Добавлена своя утилита в custom_tools.json: {title}");
        }

        private async Task ExecuteConfirmedBatchAsync()
        {
            var selectedUpgrades = _wingetChecks.Where(x => x.Box.IsChecked == true).Select(x => x.Item).ToList();
            var selectedUtils = _utilChecks.Where(x => x.Box.IsChecked == true).Select(x => x.Item).ToList();

            if (selectedUpgrades.Count == 0 && selectedUtils.Count == 0)
            {
                MessageBox.Show("Отметьте галочками хотя бы одно обновление или утилиту.", "Центр обновлений", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool cs2Active = DeviceAndAppUpdateCenterService.IsCs2Running();
            var previewLines = new List<string>();
            if (cs2Active)
            {
                previewLines.Add("⚠ ВНИМАНИЕ: Сейчас запущен процесс cs2.exe! Установка утилит/драйверов во время матча может вызвать фриз или перезапуск видеодрайвера.");
                previewLines.Add("");
            }

            if (selectedUpgrades.Count > 0)
            {
                previewLines.Add($"Обновления winget ({selectedUpgrades.Count}):");
                foreach (var u in selectedUpgrades.Take(8))
                    previewLines.Add($"  • {u.Name} ({u.InstalledVersion} → {u.AvailableVersion})");
            }
            if (selectedUtils.Count > 0)
            {
                previewLines.Add($"Утилиты и драйверы ({selectedUtils.Count}):");
                foreach (var t in selectedUtils.Take(8))
                    previewLines.Add($"  • {t.Title} [{t.ActionType}]");
            }

            previewLines.Add("");
            previewLines.Add($"Файлы скачиваются в: {AppInstallService.DownloadsDir}");
            previewLines.Add("Разрешить выполнение выбранных действий?");

            if (MessageBox.Show(
                string.Join("\n", previewLines),
                cs2Active ? "⚠ Подтверждение (CS2 запущен!)" : "Подтверждение установки и обновлений",
                MessageBoxButton.YesNo,
                cs2Active ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            _btnApplyConfirmed.IsEnabled = false;
            _btnScanAll.IsEnabled = false;
            _progressBar.Value = 0;

            var progress = new Progress<(int Percent, string Status)>(p =>
            {
                _progressBar.Value = p.Percent;
                _txtProgressStatus.Text = p.Status;
            });

            var logs = await _centerService.ExecuteConfirmedBatchAsync(selectedUpgrades, selectedUtils, progress, CancellationToken.None);
            foreach (var l in logs) _onLog($"[Devices Center] {l}");

            _btnApplyConfirmed.IsEnabled = true;
            _btnScanAll.IsEnabled = true;

            MessageBox.Show(string.Join("\n", logs), "Обновление завершено", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static Border MakeSectionCard(string title, Color titleColor, out StackPanel contentPanel)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x23, 0x30)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            grid.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(titleColor),
                FontWeight = FontWeights.Bold,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 8)
            });

            contentPanel = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = contentPanel
            };
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);
            card.Child = grid;
            return card;
        }

        private static Button MakeBtn(string text, Color bg, Brush fg, bool bold) => new()
        {
            Content = text,
            Background = new SolidColorBrush(bg),
            Foreground = fg,
            FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold,
            Padding = new Thickness(12, 7, 12, 7),
            BorderThickness = new Thickness(0)
        };

        private static Button MakeBtn(string text, Color bg, Color fg, bool bold) =>
            MakeBtn(text, bg, new SolidColorBrush(fg), bold);
    }
}
