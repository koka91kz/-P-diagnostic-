using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class BackgroundAppsWindow : Window
    {
        private sealed class AppRowBinding
        {
            public RunningUserAppInfo App { get; init; } = null!;
            public CheckBox CheckBox { get; init; } = null!;
        }

        private readonly List<AppRowBinding> _rows = new();
        private readonly TextBlock _txtSummary;
        private readonly Button _btnConfirm;

        public List<string> SelectedProcessNamesToClose { get; private set; } = new();

        public BackgroundAppsWindow(List<RunningUserAppInfo> apps)
        {
            Title = "CS2 CompReady // Выбор фоновых программ перед очисткой памяти";
            Width = 760;
            Height = 600;
            MinWidth = 620;
            MinHeight = 460;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Заголовок и понятное объяснение
            var header = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x14, 0x19, 0x24)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x30, 0x45)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var headerStack = new StackPanel();
            headerStack.Children.Add(new TextBlock
            {
                Text = "ВЫБЕРИТЕ, КАКИЕ ПРОГРАММЫ МОЖНО ЗАКРЫТЬ ПЕРЕД ИГРОЙ В CS2",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 13.5
            });
            headerStack.Children.Add(new TextBlock
            {
                Text = "Отметьте галочками только лишние программы (браузеры, торренты, сторонние лаунчеры). " +
                       "Всё, где галочка снята (например, важные документы, Telegram, Discord или OBS), останется открытым. " +
                       "Закрытие выполняется мягко — как нажатие на крестик окна.",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 0)
            });
            _txtSummary = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontWeight = FontWeights.SemiBold,
                FontSize = 11.5,
                Margin = new Thickness(0, 8, 0, 0)
            };
            headerStack.Children.Add(_txtSummary);
            header.Child = headerStack;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Панель быстрых кнопок выбора
            var quickBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };

            var btnSelectRecommended = MakeQuickButton("✓ Выбрать рекомендуемые (браузеры/торренты)", Color.FromRgb(0x1E, 0x29, 0x3B), Brushes.White);
            btnSelectRecommended.Click += (_, _) =>
            {
                foreach (var r in _rows) r.CheckBox.IsChecked = r.App.RecommendClose;
                UpdateSelectionSummary();
            };

            var btnSelectNone = MakeQuickButton("☐ Снять все галочки (ничего не закрывать)", Color.FromRgb(0x1E, 0x29, 0x3B), Brushes.White);
            btnSelectNone.Click += (_, _) =>
            {
                foreach (var r in _rows) r.CheckBox.IsChecked = false;
                UpdateSelectionSummary();
            };

            var btnSelectAll = MakeQuickButton("☑ Выбрать все", Color.FromRgb(0x1E, 0x29, 0x3B), Brushes.White);
            btnSelectAll.Click += (_, _) =>
            {
                foreach (var r in _rows) r.CheckBox.IsChecked = true;
                UpdateSelectionSummary();
            };

            quickBar.Children.Add(btnSelectRecommended);
            quickBar.Children.Add(btnSelectNone);
            quickBar.Children.Add(btnSelectAll);
            Grid.SetRow(quickBar, 1);
            root.Children.Add(quickBar);

            // Прокручиваемый список программ с галочками
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Padding = new Thickness(6)
            };
            var listPanel = new StackPanel();

            foreach (var app in apps)
            {
                var card = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x12, 0x16, 0x20)),
                    BorderBrush = new SolidColorBrush(app.RecommendClose
                        ? Color.FromRgb(0x47, 0x35, 0x14)
                        : Color.FromRgb(0x23, 0x2B, 0x3C)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };

                var rowGrid = new Grid();
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var chk = new CheckBox
                {
                    IsChecked = app.RecommendClose,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 10, 0)
                };
                chk.Checked += (_, _) => UpdateSelectionSummary();
                chk.Unchecked += (_, _) => UpdateSelectionSummary();
                Grid.SetColumn(chk, 0);
                rowGrid.Children.Add(chk);

                var infoStack = new StackPanel { Cursor = System.Windows.Input.Cursors.Hand };
                infoStack.MouseLeftButtonUp += (_, _) => chk.IsChecked = !(chk.IsChecked == true);

                var topLine = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                topLine.Children.Add(new TextBlock
                {
                    Text = app.FriendlyName,
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = 12.5,
                    Margin = new Thickness(0, 0, 8, 0)
                });
                topLine.Children.Add(new TextBlock
                {
                    Text = $"[{app.Category}]",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                });
                topLine.Children.Add(new TextBlock
                {
                    Text = app.RecommendClose ? "• Можно закрыть для CS2" : "• Важная/пользовательская (не выбрано)",
                    Foreground = new SolidColorBrush(app.RecommendClose
                        ? Color.FromRgb(0xF5, 0x9E, 0x0B)
                        : Color.FromRgb(0x38, 0xBD, 0xF8)),
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                });
                infoStack.Children.Add(topLine);

                if (!string.IsNullOrWhiteSpace(app.WindowTitle))
                {
                    infoStack.Children.Add(new TextBlock
                    {
                        Text = $"Открытое окно: «{app.WindowTitle}»",
                        Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0xF3, 0xD0)),
                        FontSize = 11,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                infoStack.Children.Add(new TextBlock
                {
                    Text = $"{app.ImpactNote} · процесс: {app.ProcessName}.exe",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 10.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                });

                Grid.SetColumn(infoStack, 1);
                rowGrid.Children.Add(infoStack);

                var statsStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(12, 0, 0, 0)
                };
                statsStack.Children.Add(new TextBlock
                {
                    Text = $"{app.MemoryMb} МБ ОЗУ",
                    Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                    FontWeight = FontWeights.Bold,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Right
                });
                statsStack.Children.Add(new TextBlock
                {
                    Text = $"{app.ProcessCount} проц.",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Right
                });
                Grid.SetColumn(statsStack, 2);
                rowGrid.Children.Add(statsStack);

                card.Child = rowGrid;
                listPanel.Children.Add(card);
                _rows.Add(new AppRowBinding { App = app, CheckBox = chk });
            }

            scroll.Content = listPanel;
            Grid.SetRow(scroll, 2);
            root.Children.Add(scroll);

            // Нижние кнопки подтверждения
            var footer = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var btnKeepAll = new Button
            {
                Content = "Оставить всё открытым (только очистить кэш ОЗУ)",
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x24, 0x33)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnKeepAll.Click += (_, _) =>
            {
                SelectedProcessNamesToClose = new List<string>();
                DialogResult = true;
                Close();
            };

            _btnConfirm = new Button
            {
                Content = "✓ Продолжить",
                Padding = new Thickness(16, 9, 16, 9),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _btnConfirm.Click += (_, _) =>
            {
                SelectedProcessNamesToClose = _rows
                    .Where(r => r.CheckBox.IsChecked == true)
                    .Select(r => r.App.ProcessName)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                DialogResult = true;
                Close();
            };

            footer.Children.Add(btnKeepAll);
            footer.Children.Add(_btnConfirm);
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            Content = root;
            UpdateSelectionSummary();
        }

        private static Button MakeQuickButton(string text, Color bg, Brush fg)
        {
            return new Button
            {
                Content = text,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(bg),
                Foreground = fg,
                FontSize = 11,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        private void UpdateSelectionSummary()
        {
            long totalMb = _rows.Sum(r => r.App.MemoryMb);
            var selected = _rows.Where(r => r.CheckBox.IsChecked == true).ToList();
            long selectedMb = selected.Sum(r => r.App.MemoryMb);

            _txtSummary.Text = selected.Count > 0
                ? $"Найдено программ: {_rows.Count} (всего ~{totalMb} МБ ОЗУ) · Будет закрыто: {selected.Count} (освободится ~{selectedMb} МБ)"
                : $"Найдено программ: {_rows.Count} (всего ~{totalMb} МБ ОЗУ) · Все программы останутся открытыми";

            _btnConfirm.Content = selected.Count > 0
                ? $"✓ Мягко закрыть выбранные ({selected.Count}) и очистить ОЗУ"
                : "✓ Не закрывать программы и очистить кэш ОЗУ";
        }
    }
}
