using System;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class UpdateInfoWindow : Window
    {
        private readonly SelfUpdateService _updateService;
        private readonly Action<string> _onLog;
        private readonly Func<Task> _onTriggerUpdate;
        private ReleaseCheckResult? _latestRelease;

        private readonly TextBlock _txtHeaderBadge;
        private readonly TextBox _txtDetails;
        private readonly Button _btnInstallNow;
        private readonly Button _btnRecheck;

        public UpdateInfoWindow(
            SelfUpdateService updateService,
            ReleaseCheckResult? cachedRelease,
            Action<string> onLog,
            Func<Task> onTriggerUpdate)
        {
            _updateService = updateService;
            _latestRelease = cachedRelease;
            _onLog = onLog;
            _onTriggerUpdate = onTriggerUpdate;

            Title = "CS2 CompReady // Описание последнего обновления, дата и история изменений";
            Width = 780;
            Height = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            header.Children.Add(new TextBlock
            {
                Text = "📋 ЧТО ОБНОВИЛОСЬ В ПОСЛЕДНЕЙ ВЕРСИИ (ДАТА, ВРЕМЯ, ПОЛНЫЙ СПИСОК)",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 13.5
            });
            _txtHeaderBadge = new TextBlock
            {
                Text = "Загрузка сведений о последнем релизе GitHub...",
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            header.Children.Add(_txtHeaderBadge);
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            _txtDetails = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(12)
            };
            Grid.SetRow(_txtDetails, 1);
            grid.Children.Add(_txtDetails);

            var bottom = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };

            _btnRecheck = new Button
            {
                Content = "↻ Проверить GitHub заново",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            _btnRecheck.Click += async (_, _) => await RefreshFromGitHubAsync();

            _btnInstallNow = new Button
            {
                Content = "⬇ Скачать и установить обновление сейчас",
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            _btnInstallNow.Click += async (_, _) =>
            {
                Close();
                await _onTriggerUpdate();
            };

            var btnClose = new Button
            {
                Content = "Закрыть",
                Padding = new Thickness(14, 8, 14, 8),
                Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x21, 0x10)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnClose.Click += (_, _) => Close();

            bottom.Children.Add(_btnRecheck);
            bottom.Children.Add(_btnInstallNow);
            bottom.Children.Add(btnClose);
            Grid.SetRow(bottom, 2);
            grid.Children.Add(bottom);

            Content = grid;

            Loaded += async (_, _) =>
            {
                if (_latestRelease != null && _latestRelease.Success)
                    RenderInfo(_latestRelease);
                else
                    await RefreshFromGitHubAsync();
            };
        }

        private async Task RefreshFromGitHubAsync()
        {
            _btnRecheck.IsEnabled = false;
            string repo = _updateService.GetEffectiveRepo();
            _txtHeaderBadge.Text = $"Запрос сведений о последнем релизе и коммитах из {repo}...";
            _latestRelease = await _updateService.CheckLatestReleaseAsync(repo);
            RenderInfo(_latestRelease);
            _btnRecheck.IsEnabled = true;
        }

        private void RenderInfo(ReleaseCheckResult? rel)
        {
            var sb = new StringBuilder();
            string repo = _updateService.GetEffectiveRepo();

            if (rel != null && rel.Success)
            {
                double mb = rel.FileSizeBytes > 0 ? rel.FileSizeBytes / (1024.0 * 1024.0) : 0;
                _txtHeaderBadge.Text = rel.IsNewer
                    ? $"ДОСТУПНО НОВОЕ ОБНОВЛЕНИЕ ({rel.TagName}) • Дата выхода: {rel.PublishedLocalFormatted} ({rel.RelativeAgeText})"
                    : $"Установлена актуальная сборка • Последний релиз от {rel.PublishedLocalFormatted} ({rel.RelativeAgeText})";
                _txtHeaderBadge.Foreground = rel.IsNewer
                    ? new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81))
                    : new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));

                sb.AppendLine("=== ПОСЛЕДНЕЕ ОБНОВЛЕНИЕ НА GITHUB ===");
                sb.AppendLine($"Репозиторий:          {rel.RepoSlug}");
                sb.AppendLine($"Релиз / Версия:       {rel.ReleaseName} ({rel.TagName})");
                sb.AppendLine($"Дата и время выхода:  {rel.PublishedLocalFormatted} ({rel.RelativeAgeText})");
                if (mb > 0)
                    sb.AppendLine($"Размер CS2CompReady.exe: {mb:F1} MB");
                sb.AppendLine($"Статус для этого ПК:  {(rel.IsNewer ? "ЕСТЬ НОВАЯ ВЕРСИЯ (можно обновиться)" : "Совпадает с установленной сборкой")}");
                sb.AppendLine();

                if (!string.IsNullOrWhiteSpace(rel.ReleaseBody))
                {
                    sb.AppendLine("=== ОПИСАНИЕ РЕЛИЗА (RELEASE NOTES) ===");
                    sb.AppendLine(rel.ReleaseBody);
                    sb.AppendLine();
                }

                if (rel.RecentCommits.Count > 0)
                {
                    sb.AppendLine("=== ПОЛНАЯ ИСТОРИЯ ПОСЛЕДНИХ ИЗМЕНЕНИЙ (КОММИТЫ) ===");
                    foreach (var c in rel.RecentCommits)
                    {
                        sb.AppendLine($"• [{c.DateLocal}] ({c.ShaShort}) {c.Message}");
                    }
                    sb.AppendLine();
                }

                _onLog($"[Updater Info] Загружена история релиза ({rel.PublishedLocalFormatted}, коммитов: {rel.RecentCommits.Count}).");
            }
            else
            {
                _txtHeaderBadge.Text = $"Не удалось загрузить релиз из {repo}: {rel?.ErrorMessage}";
                _txtHeaderBadge.Foreground = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
                sb.AppendLine($"=== ОШИБКА ПРОВЕРКИ GITHUB ({repo}) ===");
                sb.AppendLine(rel?.ErrorMessage ?? "Проверьте подключение к интернету.");
                sb.AppendLine();
            }

            sb.AppendLine("=== УСТАНОВЛЕНО СЕЙЧАС НА ЭТОМ ПК ===");
            sb.AppendLine(_updateService.GetLastInstalledInfoText());

            _txtDetails.Text = sb.ToString();
        }
    }
}
