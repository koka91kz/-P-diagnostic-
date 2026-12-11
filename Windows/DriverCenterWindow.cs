using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class DriverCenterWindow : Window
    {
        private readonly DriverUpdateService _driverService;
        private readonly Action<string> _onLog;
        private readonly Func<Task> _onRefreshMain;

        private List<DetectedDeviceInfo> _devices;
        private readonly ListBox _deviceListBox;
        private readonly TextBlock _txtStatus;
        private readonly TextBlock _txtSelectedLink;
        private readonly ProgressBar _progress;
        private readonly Button _btnInstallAll;
        private readonly Button _btnOpenVendorSite;
        private readonly Button _btnOpenCatalog;

        public DriverCenterWindow(
            DriverUpdateService driverService,
            List<DetectedDeviceInfo> initialDevices,
            Action<string> onLog,
            Func<Task> onRefreshMain)
        {
            _driverService = driverService;
            _devices = initialDevices;
            _onLog = onLog;
            _onRefreshMain = onRefreshMain;

            Title = "CS2 CompReady // Все устройства и драйверы (со ссылками на скачивание)";
            Width = 940;
            Height = 650;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topBar = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            topBar.Children.Add(new TextBlock
            {
                Text = "РАСПОЗНАННОЕ ОБОРУДОВАНИЕ ПК (GPU, МОНИТОР, МЫШЬ, WI-FI, ЗВУК, ЧИПСЕТ):",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 13
            });
            _txtStatus = new TextBlock
            {
                Text = $"Найдено устройств: {_devices.Count} | Требуют внимания: {_devices.Count(d => d.NeedsAttention)}",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 6)
            };
            topBar.Children.Add(_txtStatus);

            _progress = new ProgressBar { Height = 6, Visibility = Visibility.Collapsed, Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)), Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)), BorderThickness = new Thickness(0) };
            topBar.Children.Add(_progress);

            Grid.SetRow(topBar, 0);
            grid.Children.Add(topBar);

            _deviceListBox = new ListBox
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5
            };
            _deviceListBox.SelectionChanged += (_, _) => UpdateSelectedLinkBar();
            Grid.SetRow(_deviceListBox, 1);
            grid.Children.Add(_deviceListBox);

            // Панель прямой ссылки для выбранного устройства
            var linkBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x18, 0x24)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x24, 0x30, 0x45)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 10, 0, 0)
            };
            _txtSelectedLink = new TextBlock
            {
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1))
            };
            linkBorder.Child = _txtSelectedLink;
            Grid.SetRow(linkBorder, 2);
            grid.Children.Add(linkBorder);

            var bottomRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };

            var btnRescan = new Button
            {
                Content = "↻ Пересканировать",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnRescan.Click += async (_, _) => await RescanAsync();

            _btnOpenVendorSite = new Button
            {
                Content = "🌐 Скачать с сайта производителя",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x2C, 0x46)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _btnOpenVendorSite.Click += (_, _) => OpenVendorSiteForSelected();

            _btnOpenCatalog = new Button
            {
                Content = "📁 Microsoft Catalog",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x24, 0x33)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _btnOpenCatalog.Click += (_, _) => OpenCatalogForSelected();

            _btnInstallAll = new Button
            {
                Content = "⬇ Найти и установить ВСЕ драйверы из интернета",
                Padding = new Thickness(16, 8, 16, 8),
                Margin = new Thickness(0, 0, 0, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _btnInstallAll.Click += async (_, _) => await InstallAllFromInternetAsync();

            bottomRow.Children.Add(btnRescan);
            bottomRow.Children.Add(_btnOpenVendorSite);
            bottomRow.Children.Add(_btnOpenCatalog);
            bottomRow.Children.Add(_btnInstallAll);
            Grid.SetRow(bottomRow, 3);
            grid.Children.Add(bottomRow);

            Content = grid;
            RenderList();
        }

        private void RenderList()
        {
            _deviceListBox.Items.Clear();
            foreach (var d in _devices)
            {
                string mark = d.NeedsAttention ? "[!]" : "[✓]";
                string extra = string.IsNullOrWhiteSpace(d.SuggestedWingetId) ? "" : $" | Авто-пакет: {d.SuggestedWingetId}";
                _deviceListBox.Items.Add(new ListBoxItem
                {
                    Tag = d,
                    Foreground = d.NeedsAttention
                        ? new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71))
                        : new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                    Content = $"{d.DeviceIcon} {mark} [{d.Category}] {d.DeviceName} | Версия: {d.DriverVersion} ({d.DriverDate}) | {d.StatusLabel}{extra}"
                });
            }

            if (_deviceListBox.Items.Count > 0)
            {
                int preferredIndex = _devices.FindIndex(d => d.NeedsAttention || d.Category == "Видеокарта");
                _deviceListBox.SelectedIndex = preferredIndex >= 0 ? preferredIndex : 0;
            }
            UpdateSelectedLinkBar();
        }

        private DetectedDeviceInfo? GetActiveDevice()
        {
            if (_deviceListBox.SelectedItem is ListBoxItem item && item.Tag is DetectedDeviceInfo info)
                return info;
            return _devices.FirstOrDefault(d => d.NeedsAttention) ?? _devices.FirstOrDefault();
        }

        private void UpdateSelectedLinkBar()
        {
            _txtSelectedLink.Inlines.Clear();
            var dev = GetActiveDevice();
            if (dev == null)
            {
                _txtSelectedLink.Inlines.Add(new Run("Выберите устройство в списке выше, чтобы получить прямую ссылку на скачивание драйвера."));
                return;
            }

            string url = string.IsNullOrWhiteSpace(dev.VendorDownloadUrl) ? dev.CatalogSearchUrl : dev.VendorDownloadUrl;
            string label = string.IsNullOrWhiteSpace(dev.VendorDownloadLabel) ? "Прямая ссылка" : dev.VendorDownloadLabel;

            _txtSelectedLink.Inlines.Add(new Run($"Ссылка для {dev.DeviceName} ({label}): ")
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8))
            });

            var link = new Hyperlink(new Run(url))
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8))
            };
            link.Click += (_, _) => OpenBrowser(url, $"драйвер {dev.DeviceName}");
            _txtSelectedLink.Inlines.Add(link);
        }

        private async Task RescanAsync()
        {
            _txtStatus.Text = "Сканирование PnP-устройств...";
            _devices = await _driverService.ScanAllDevicesAsync();
            RenderList();
            _txtStatus.Text = $"Найдено устройств: {_devices.Count} | Требуют внимания: {_devices.Count(d => d.NeedsAttention)}";
        }

        private void OpenVendorSiteForSelected()
        {
            var dev = GetActiveDevice();
            if (dev == null) return;
            string url = string.IsNullOrWhiteSpace(dev.VendorDownloadUrl) ? dev.CatalogSearchUrl : dev.VendorDownloadUrl;
            OpenBrowser(url, $"официальный сайт драйвера для {dev.DeviceName}");
        }

        private void OpenCatalogForSelected()
        {
            var dev = GetActiveDevice();
            if (dev == null) return;
            OpenBrowser(dev.CatalogSearchUrl, $"Microsoft Update Catalog для {dev.DeviceName} ({dev.HardwareId})");
        }

        private void OpenBrowser(string url, string desc)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                _onLog($"[Drivers] Открыта ссылка в браузере ({desc}): {url}");
            }
            catch { }
        }

        private async Task InstallAllFromInternetAsync()
        {
            _btnInstallAll.IsEnabled = false;
            _progress.Visibility = Visibility.Visible;
            _progress.IsIndeterminate = true;
            _txtStatus.Text = "Шаг 1/3: Сканирование оборудования и поиск WHQL-драйверов на серверах Microsoft...";

            var status = await _driverService.CheckDriversAsync();
            if (status.HasUpdates)
            {
                _progress.IsIndeterminate = false;
                int updCount = status.Updates != null ? (int)status.Updates.Count : status.DeviceNames.Count;
                _txtStatus.Text = $"Шаг 2/3: Скачивание и установка {updCount} WHQL-драйверов ({string.Join(", ", status.DeviceNames)})...";
                bool ok = await _driverService.DownloadAndInstallPendingDriversAsync(p => Dispatcher.Invoke(() => _progress.Value = p));
                _onLog(ok ? "[Drivers] WHQL-драйверы Windows Update установлены." : "[Drivers] Часть пакетов WHQL требует перезагрузки.");
            }
            else
            {
                _onLog("[Drivers] В базе Windows Update новых WHQL-пакетов нет, проверяем фирменные драйверы производителей...");
            }

            // Шаг 3: Установка фирменного ПО/драйверов для проблемных или игровых устройств (NVIDIA / Intel / Logitech / Razer)
            var vendorPackages = _devices
                .Where(d => (d.NeedsAttention || d.Category == "Видеокарта") && !string.IsNullOrWhiteSpace(d.SuggestedWingetId))
                .Select(d => d.SuggestedWingetId!)
                .Distinct()
                .ToList();

            foreach (var pkg in vendorPackages)
            {
                _progress.IsIndeterminate = true;
                _txtStatus.Text = $"Шаг 3/3: Загрузка и установка официального пакета {pkg} через Winget...";
                var (ok, log) = await _driverService.InstallPackageViaWingetAsync(pkg);
                _onLog($"[Winget {pkg}] {(ok ? "Установлен ✓" : "См. журнал")}: {log}");
            }

            await RescanAsync();
            await _onRefreshMain();
            _progress.Visibility = Visibility.Collapsed;
            _btnInstallAll.IsEnabled = true;

            MessageBox.Show(
                "Проверка и установка драйверов из интернета завершена!\nЕсли устанавливался видеодрайвер NVIDIA/AMD/Intel или WHQL-пакет — перезагрузите ПК.",
                "Центр драйверов CS2 CompReady",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}