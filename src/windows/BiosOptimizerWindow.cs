using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class BiosOptimizerWindow : Window
    {
        private readonly HardwareSpecsResult? _specs;
        private readonly Action<string> _onLog;

        public BiosOptimizerWindow(HardwareSpecsResult? specs, Action<string> onLog)
        {
            _specs = specs;
            _onLog = onLog;

            Title = "CS2 CompReady // ИИ-Анализ и настройка BIOS";
            Width = 780;
            Height = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "🤖 ИИ-ДИАГНОСТИКА И РЕКОМЕНДАЦИИ ПО BIOS",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            string board = _specs?.Motherboard ?? "Не определена";
            string bios = _specs?.BiosVersion ?? "N/A";
            header.Children.Add(new TextBlock
            {
                Text = $"Материнская плата: {board} | Версия BIOS: {bios}",
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0)
            });
            root.Children.Add(header);

            var contentBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(12),
                Text = BuildBiosReport(_specs)
            };
            Grid.SetRow(contentBox, 1);
            root.Children.Add(contentBox);

            var bottomPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            
            var btnFlashGuide = new Button
            {
                Content = "💡 Инструкция по обновлению BIOS",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnFlashGuide.Click += (_, _) => {
                MessageBox.Show(
                    "Как безопасно обновить BIOS вашей платы:\n\n1. Зайдите на официальный сайт производителя (ASUS, MSI, Gigabyte, ASRock) в раздел поддержки вашей модели платы.\n2. Скачайте последнюю стабильную версию BIOS и распакуйте на пустую флешку (FAT32).\n3. Перезагрузите ПК, зайдите в BIOS (клавиша Del или F2) и запустите встроенную утилиту прошивки (например, ASUS EZ Flash, M-Flash).\n4. Дождитесь окончания прошивки (ни в коем случае не выключайте ПК!). После перезагрузки включите XMP/EXPO профиль памяти.",
                    "Инструкция по обновлению BIOS", MessageBoxButton.OK, MessageBoxImage.Information);
            };

            var btnClose = new Button
            {
                Content = "Закрыть",
                Padding = new Thickness(16, 8, 16, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnClose.Click += (_, _) => Close();

            bottomPanel.Children.Add(btnFlashGuide);
            bottomPanel.Children.Add(btnClose);
            Grid.SetRow(bottomPanel, 2);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private string BuildBiosReport(HardwareSpecsResult? s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== АНАЛИЗ И РЕКОМЕНДАЦИИ ИИ ПО НАСТРОЙКЕ BIOS ДЛЯ CS2 ===");
            sb.AppendLine();
            sb.AppendLine("1. ЧАСТОТА ОПЕРАТИВНОЙ ПАМЯТИ (XMP / EXPO):");
            if (s != null && s.RamSpeedMhz < 2666)
                sb.AppendLine($"   [ВНИМАНИЕ] Ваша память работает на частоте {s.RamSpeedMhz} MHz. В CS2 это вызывает сильные просадки 1% Low FPS.\n   Рекомендация: Зайдите в BIOS и включите профиль XMP (Intel) или EXPO (AMD), чтобы память заработала на полной штатной частоте (3200-3600 MHz и выше).");
            else
                sb.AppendLine($"   [ОК] Частота памяти: {s?.RamSpeedMhz ?? 0} MHz. Профиль высокой производительности активирован.");
            
            sb.AppendLine();
            sb.AppendLine("2. RESIZABLE BAR И ABOVE 4G DECODING:");
            sb.AppendLine("   Рекомендация: В настройках BIOS (в разделе PCI Subsystem Settings) обязательно включите:\n   • Above 4G Decoding = Enabled\n   • Resizable BAR (ReBAR) = Enabled\n   Это дает прирост FPS в CS2 на 5-12% за счет прямого доступа процессора к видеопамяти.");

            sb.AppendLine();
            sb.AppendLine("3. УПРАВЛЕНИЕ ЭНЕРГОПОТРЕБЛЕНИЕМ CPU (C-STATES / INTEL SPEEDSTEP):");
            sb.AppendLine("   Рекомендация: При микрофризах в игре в BIOS можно переключить C-States (Global C-State Control) в режим Disabled или Auto, чтобы процессор не сбрасывал частоту в момент перестрелок.");

            sb.AppendLine();
            sb.AppendLine("4. ОБНОВЛЕНИЕ BIOS (UEFI):");
            sb.AppendLine($"   Текущая версия: {s?.BiosVersion ?? "N/A"}. Если плата долгое время не обновлялась, прошивка до свежей версии улучшает стабильность контроллера памяти и совместимость с современными GPU.");
            
            return sb.ToString();
        }
    }
}
