using System;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class BiosOptimizerWindow : Window
    {
        private sealed class BiosSupportLinks
        {
            public string VendorName { get; init; } = "";
            public string CleanModel { get; init; } = "";
            public string BiosUrl { get; init; } = "";
            public string BoardDriversUrl { get; init; } = "";
            public string GpuDriverUrl { get; init; } = "";
            public string GpuLabel { get; init; } = "";
        }

        private readonly HardwareSpecsResult? _specs;
        private readonly Action<string> _onLog;
        private readonly BiosSupportLinks _links;
        private readonly AdaptiveProfileService _adaptiveService = new();
        private readonly AdaptivePcOptimizationProfile _adaptive;

        public BiosOptimizerWindow(HardwareSpecsResult? specs, Action<string> onLog, NetworkJitterResult? net = null)
        {
            _specs = specs;
            _onLog = onLog;
            _links = ResolveSupportLinks(_specs);
            _adaptive = _adaptiveService.BuildProfile(_specs, net);

            Title = "CS2 CompReady // 5-этапный профиль под этот ПК (BIOS + FACEIT AC + GPU + CS2)";
            Width = 900;
            Height = 710;
            MinWidth = 740;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            header.Children.Add(new TextBlock
            {
                Text = "🤖 ПЕРСОНАЛЬНЫЙ ПРОФИЛЬ BIOS, FACEIT AC, ДРАЙВЕРОВ И 3D-ПАНЕЛИ ДЛЯ ВАШЕГО ПК",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            string board = _specs?.Motherboard ?? "Не определена";
            string bios = _specs?.BiosVersion ?? "N/A";
            string sbText = _specs?.SecureBootEnabled == true ? "SecureBoot: Вкл ✓" : _specs?.SecureBootEnabled == false ? "SecureBoot: ВЫКЛ ⚠" : "SecureBoot: проверить";
            string tpmText = _specs?.TpmEnabled == true ? "TPM 2.0: OK ✓" : _specs?.TpmEnabled == false ? "TPM 2.0: ВЫКЛ ⚠" : "TPM 2.0: проверить";
            header.Children.Add(new TextBlock
            {
                Text = $"Плата: {board} | BIOS: {bios} | {sbText} | {tpmText}",
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Карточка с готовыми кликабельными ссылками для скачивания BIOS и драйверов
            var linksCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x19, 0x26)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x35, 0x4D)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var linksStack = new StackPanel();
            linksStack.Children.Add(new TextBlock
            {
                Text = $"ПОДГОТОВЛЕННЫЕ ПРЯМЫЕ ССЫЛКИ ДЛЯ {_links.CleanModel.ToUpperInvariant()} (НАЖМИТЕ ДЛЯ ПЕРЕХОДА В БРАУЗЕР):",
                Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0xF3, 0xD0)),
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 6)
            });

            linksStack.Children.Add(BuildClickableLinkRow(
                "Обновление BIOS (UEFI):",
                _links.BiosUrl,
                Color.FromRgb(0x38, 0xBD, 0xF8)));

            linksStack.Children.Add(BuildClickableLinkRow(
                $"Драйверы платы ({_links.CleanModel}):",
                _links.BoardDriversUrl,
                Color.FromRgb(0x34, 0xD3, 0x99)));

            linksStack.Children.Add(BuildClickableLinkRow(
                $"{_links.GpuLabel}:",
                _links.GpuDriverUrl,
                Color.FromRgb(0xFB, 0xBF, 0x24)));

            linksCard.Child = linksStack;
            Grid.SetRow(linksCard, 1);
            root.Children.Add(linksCard);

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
                Text = _adaptive.Full5StageGuideText
            };
            Grid.SetRow(contentBox, 2);
            root.Children.Add(contentBox);

            var bottomPanel = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var btnOpenBiosSite = new Button
            {
                Content = $"🌐 Скачать BIOS для {_links.CleanModel} (в браузер)",
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnOpenBiosSite.Click += (_, _) => OpenUrlInBrowser(_links.BiosUrl, $"страница обновления BIOS для {_links.CleanModel}");

            var btnOpenDriversSite = new Button
            {
                Content = $"⬇ Драйверы платы и GPU (в браузер)",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x2C, 0x46)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnOpenDriversSite.Click += (_, _) =>
            {
                OpenUrlInBrowser(_links.BoardDriversUrl, $"драйверы платы {_links.CleanModel}");
                if (!string.Equals(_links.GpuDriverUrl, _links.BoardDriversUrl, StringComparison.OrdinalIgnoreCase))
                {
                    OpenUrlInBrowser(_links.GpuDriverUrl, _links.GpuLabel);
                }
            };

            var btnFlashGuide = new Button
            {
                Content = "💡 Инструкция по прошивке",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnFlashGuide.Click += (_, _) =>
            {
                var answer = MessageBox.Show(
                    $"Как безопасно обновить BIOS для {_links.CleanModel}:\n\n" +
                    $"1. Скачайте файл BIOS с официальной страницы:\n   {_links.BiosUrl}\n" +
                    "2. Распакуйте архив с BIOS на пустую USB-флешку (FAT32) или в корень диска C:.\n" +
                    "3. Перезагрузите ПК, зайдите в BIOS (клавиша F2 или Del) и запустите встроенную утилиту (ASUS EZ Flash / M-Flash / Q-Flash).\n" +
                    "4. Не выключайте питание ноутбука/ПК во время прошивки! После обновления включите XMP/EXPO.\n\n" +
                    "Открыть подготовленную страницу скачивания BIOS в браузере прямо сейчас?",
                    "Инструкция по обновлению BIOS",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (answer == MessageBoxResult.Yes)
                {
                    OpenUrlInBrowser(_links.BiosUrl, $"страница BIOS {_links.CleanModel}");
                }
            };

            var btnCopyGuide = new Button
            {
                Content = "📋 Скопировать 5-этапный гайд",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x26, 0x17, 0x3B)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnCopyGuide.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(_adaptive.Full5StageGuideText);
                    btnCopyGuide.Content = "✓ Скопировано в буфер!";
                }
                catch { }
            };

            var btnSaveGuide = new Button
            {
                Content = "💾 Сохранить в .TXT",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x35)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnSaveGuide.Click += (_, _) =>
            {
                try
                {
                    string path = _adaptiveService.SaveGuideReportToDisk(_adaptive);
                    _onLog($"[BIOS / FACEIT] Персональный 5-этапный профиль сохранён: {path}");
                    MessageBox.Show($"Персональный 5-этапный гайд именно под ваш ПК сохранён:\n{path}", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            var btnClose = new Button
            {
                Content = "Закрыть",
                Padding = new Thickness(16, 8, 16, 8),
                Margin = new Thickness(0, 0, 0, 4),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnClose.Click += (_, _) => Close();

            bottomPanel.Children.Add(btnOpenBiosSite);
            bottomPanel.Children.Add(btnOpenDriversSite);
            bottomPanel.Children.Add(btnCopyGuide);
            bottomPanel.Children.Add(btnSaveGuide);
            bottomPanel.Children.Add(btnFlashGuide);
            bottomPanel.Children.Add(btnClose);
            Grid.SetRow(bottomPanel, 3);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private UIElement BuildClickableLinkRow(string label, string url, Color linkColor)
        {
            var tb = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 2)
            };
            tb.Inlines.Add(new Run(label + " ") { Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)) });

            var hyperlink = new Hyperlink(new Run(url))
            {
                Foreground = new SolidColorBrush(linkColor)
            };
            hyperlink.Click += (_, _) => OpenUrlInBrowser(url, label.TrimEnd(':'));
            tb.Inlines.Add(hyperlink);
            return tb;
        }

        private void OpenUrlInBrowser(string url, string description)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                _onLog($"[BIOS / Drivers] Открыта ссылка в браузере ({description}): {url}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось открыть браузер автоматически.\nСсылка скопирована ниже:\n{url}\n\nОшибка: {ex.Message}",
                    "Открытие ссылки", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static BiosSupportLinks ResolveSupportLinks(HardwareSpecsResult? s)
        {
            string rawBoard = (s?.Motherboard ?? "").Trim();
            string upperBoard = rawBoard.ToUpperInvariant();

            string vendor = "GENERIC";
            if (upperBoard.Contains("ASUS")) vendor = "ASUS";
            else if (upperBoard.Contains("MSI") || upperBoard.Contains("MICRO-STAR")) vendor = "MSI";
            else if (upperBoard.Contains("GIGABYTE")) vendor = "GIGABYTE";
            else if (upperBoard.Contains("ASROCK")) vendor = "ASROCK";
            else if (upperBoard.Contains("LENOVO")) vendor = "LENOVO";
            else if (upperBoard.Contains("HEWLETT") || upperBoard.StartsWith("HP")) vendor = "HP";
            else if (upperBoard.Contains("DELL")) vendor = "DELL";
            else if (upperBoard.Contains("ACER")) vendor = "ACER";

            string cleanModel = Regex.Replace(
                rawBoard,
                @"(ASUSTeK\s+COMPUTER\s+INC\.?|ASUS|Micro-Star\s+International\s+Co\.,?\s*Ltd\.?|Gigabyte\s+Technology\s+Co\.,?\s*Ltd\.?|ASRock|LENOVO|Dell\s+Inc\.?|Hewlett-Packard|HP|Acer|Inc\.?|Corp\.?)",
                "",
                RegexOptions.IgnoreCase).Trim(' ', ',', '.', '-', '_');

            if (string.IsNullOrWhiteSpace(cleanModel) ||
                cleanModel.Contains("O.E.M", StringComparison.OrdinalIgnoreCase) ||
                cleanModel.Contains("Default string", StringComparison.OrdinalIgnoreCase) ||
                cleanModel.Contains("Не определена", StringComparison.OrdinalIgnoreCase))
            {
                cleanModel = string.IsNullOrWhiteSpace(rawBoard) ? "PC Motherboard" : rawBoard;
            }

            string encodedModel = Uri.EscapeDataString(cleanModel);
            string modelSlug = Regex.Replace(cleanModel, @"\s+", "-").Trim('-');
            string biosUrl;
            string driversUrl;

            switch (vendor)
            {
                case "ASUS":
                    biosUrl = $"https://www.asus.com/supportonly/{Uri.EscapeDataString(modelSlug)}/HelpDesk_BIOS/";
                    driversUrl = $"https://www.asus.com/supportonly/{Uri.EscapeDataString(modelSlug)}/HelpDesk_Download/";
                    break;
                case "MSI":
                    biosUrl = $"https://www.msi.com/search/{encodedModel}";
                    driversUrl = $"https://www.msi.com/search/{encodedModel}";
                    break;
                case "GIGABYTE":
                    biosUrl = $"https://www.gigabyte.com/Search?kw={encodedModel}";
                    driversUrl = $"https://www.gigabyte.com/Search?kw={encodedModel}";
                    break;
                case "ASROCK":
                    biosUrl = $"https://www.asrock.com/support/index.asp?Model={encodedModel}";
                    driversUrl = $"https://www.asrock.com/support/index.asp?Model={encodedModel}";
                    break;
                case "LENOVO":
                    biosUrl = $"https://pcsupport.lenovo.com/search?query={encodedModel}";
                    driversUrl = $"https://pcsupport.lenovo.com/search?query={encodedModel}";
                    break;
                case "HP":
                    biosUrl = $"https://www.google.com/search?q={Uri.EscapeDataString("site:support.hp.com " + cleanModel + " BIOS drivers download")}";
                    driversUrl = "https://support.hp.com/drivers";
                    break;
                case "DELL":
                    biosUrl = $"https://www.dell.com/support/search/en-us#q={encodedModel}&tab=DriversAndDownloads";
                    driversUrl = "https://www.dell.com/support/home/products?app=drivers";
                    break;
                case "ACER":
                    biosUrl = $"https://www.google.com/search?q={Uri.EscapeDataString("site:acer.com " + cleanModel + " BIOS driver download")}";
                    driversUrl = "https://www.acer.com/support/drivers-and-manuals";
                    break;
                default:
                    biosUrl = $"https://www.google.com/search?q={Uri.EscapeDataString(cleanModel + " official BIOS update download")}";
                    driversUrl = $"https://www.google.com/search?q={Uri.EscapeDataString(cleanModel + " official drivers download")}";
                    break;
            }

            string gpuUpper = (s?.Gpu ?? "").ToUpperInvariant();
            string gpuUrl;
            string gpuLabel;
            if (gpuUpper.Contains("NVIDIA") || gpuUpper.Contains("GEFORCE") || gpuUpper.Contains("GTX") || gpuUpper.Contains("RTX"))
            {
                gpuUrl = "https://www.nvidia.com/Download/index.aspx";
                gpuLabel = "Драйвер видеокарты NVIDIA";
            }
            else if (gpuUpper.Contains("AMD") || gpuUpper.Contains("RADEON"))
            {
                gpuUrl = "https://www.amd.com/en/support/download/drivers.html";
                gpuLabel = "Драйвер видеокарты AMD Radeon";
            }
            else if (gpuUpper.Contains("INTEL"))
            {
                gpuUrl = "https://www.intel.com/content/www/us/en/download-center/home.html";
                gpuLabel = "Драйверы Intel Graphics / Chipset";
            }
            else
            {
                gpuUrl = "https://www.catalog.update.microsoft.com/";
                gpuLabel = "Microsoft Update Catalog (Драйверы)";
            }

            return new BiosSupportLinks
            {
                VendorName = vendor,
                CleanModel = cleanModel,
                BiosUrl = biosUrl,
                BoardDriversUrl = driversUrl,
                GpuDriverUrl = gpuUrl,
                GpuLabel = gpuLabel
            };
        }
    }
}
