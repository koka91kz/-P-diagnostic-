using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public sealed class AppearanceSettingsWindow : Window
    {
        private readonly ComboBox _themeBox = new();
        private readonly ComboBox _styleBox = new();
        private readonly Action<AppearanceSettings> _apply;
        private readonly AppearanceThemePalette? _existingCustomPalette;

        public AppearanceSettingsWindow(AppearanceSettings current, Action<AppearanceSettings> apply)
        {
            _apply = apply;
            _existingCustomPalette = current.CustomPalette;
            Title = "Внешний вид";
            Width = 460;
            Height = 300;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.SingleBorderWindow;
            Background = (Brush)Application.Current.Resources["BgDark"];

            bool hasCustomTheme = current.CustomPalette?.IsValid() == true;
            _themeBox.ItemsSource = hasCustomTheme
                ? new[] { "Тёмная", "Ночная чёрная", "Синяя", $"ИИ: {current.CustomPalette!.Name}" }
                : new[] { "Тёмная", "Ночная чёрная", "Синяя" };
            _styleBox.ItemsSource = new[] { "Боковое меню", "Узкое боковое меню (иконки)", "Верхнее меню" };

            _themeBox.Margin = new Thickness(0, 0, 0, 14);
            _styleBox.Margin = new Thickness(0, 0, 0, 4);
            _themeBox.Height = 36;
            _styleBox.Height = 36;

            _themeBox.SelectedIndex = Math.Min((int)current.Theme, _themeBox.Items.Count - 1);
            _styleBox.SelectedIndex = Math.Clamp((int)current.MenuStyle, 0, _styleBox.Items.Count - 1);

            var panel = new StackPanel { Margin = new Thickness(24) };
            panel.Children.Add(CreateLabel("Тема приложения"));
            panel.Children.Add(_themeBox);
            panel.Children.Add(CreateLabel("Стиль меню"));
            panel.Children.Add(_styleBox);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var applyButton = CreateButton("Применить", "#2563EB", "#FFFFFF");
            applyButton.Click += (_, _) => ApplyAndClose();
            var cancelButton = CreateButton("Отмена", "#1E293B", "#CBD5E1");
            cancelButton.Click += (_, _) => Close();
            buttons.Children.Add(cancelButton);
            buttons.Children.Add(applyButton);
            panel.Children.Add(buttons);

            HumanTooltipService.Attach(_themeBox, "Цветовая тема окна", "Выберите цвет фона и панелей программы, чтобы глаза меньше уставали.");
            HumanTooltipService.Attach(_styleBox, "Расположение меню", "Выберите, как показывать разделы: широким списком слева, узкой полоской с иконками или кнопками сверху.");
            HumanTooltipService.Attach(applyButton, "Сохранить внешний вид", "Сразу применяет выбранные цвета и расположение меню и запоминает их на будущее.");

            Content = panel;
        }

        private TextBlock CreateLabel(string text) => new()
        {
            Text = text,
            Foreground = (Brush)Application.Current.Resources["TextPrimary"],
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 6)
        };

        private Button CreateButton(string text, string background, string foreground) => new()
        {
            Content = text,
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(16, 8, 16, 8),
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(background)),
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(foreground)),
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.Bold
        };

        private void ApplyAndClose()
        {
            var settings = new AppearanceSettings
            {
                Theme = (AppearanceTheme)Math.Max(0, _themeBox.SelectedIndex),
                MenuStyle = (MenuStyle)Math.Max(0, _styleBox.SelectedIndex),
                CustomPalette = _existingCustomPalette
            };
            try
            {
                AppearanceService.Save(settings);
                _apply(settings);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Не удалось сохранить настройки внешнего вида: {ex.Message}",
                    "Настройки внешнего вида",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
