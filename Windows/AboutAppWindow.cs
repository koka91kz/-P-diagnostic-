using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CS2CompReady.Windows
{
    public class AboutAppWindow : Window
    {
        private sealed record GuideSection(
            string Category,
            string Badge,
            string Title,
            string AccentHex,
            string Summary,
            string[] Bullets);

        private readonly StackPanel _cardsPanel;
        private readonly Dictionary<string, Button> _tabButtons = new();
        private readonly Button _btnCopy;
        private string _activeCategory = "Все";

        private static readonly GuideSection[] Sections =
        {
            new(
                "Панель и Режимы",
                "ENGINE v1.5 · 2x2",
                "1. Архитектура 2×2 и авто-определение ПК / Ноутбук (WMI ChassisTypes)",
                "#F59E0B",
                "Главный экран «Панель» разделён на 4 крупные карточки без лишнего визуального шума. Тип устройства определяется автоматически через WMI.",
                new[]
                {
                    "• Шапка окна показывает реальный режим устройства: «Режим: Стационарный ПК» или «Режим: Ноутбук» (по кодам Win32_SystemEnclosure -> ChassisTypes).",
                    "• Честная телеметрия «До / После» — никаких вымышленных прогнозов FPS: только реальные замеры свободной ОЗУ, пинга, джиттера, потерь пакетов и температуры CPU (°C).",
                    "• Системный трей (NotifyIcon): при закрытии окна во время активного Авто-буста программа сворачивается в трей, каждые 5 секунд обновляет CPU °C / Ping и предупреждает при перегреве >= 90°C."
                }
            ),
            new(
                "Буст игр и Anti-Lag Guard",
                "РАЗДЕЛ 01",
                "2. «Буст всех игр» — Авто-буст, Anti-Lag Guard и адаптивное питание",
                "#FBBF24",
                "Полный контроль ресурсов для cs2.exe и остальных установленных игр (Steam, Epic Games, Riot) с автоматическим возвратом настроек после выхода из игры.",
                new[]
                {
                    "• Авто-буст при запуске игр: при старте игры включает производительный профиль, очищает кэш ОЗУ (Standby List) и повышает приоритет процесса; при закрытии возвращает исходную схему питания.",
                    "• Anti-Lag Guard: автоматически ставит на паузу службы Windows Update (wuauserv и BITS) на время матча и включает их обратно после закрытия игры.",
                    "• Адаптивное питание: на Стационарном ПК разблокирует Ultimate Performance + Core Unpark 100% без ограничения 99%; на Ноутбуке включает умную защиту от троттлинга PROCTHROTTLEMAX = 99%.",
                    "• Отключение GameDVR / Xbox Game Bar и понижение приоритета фоновых процессов Steam/Discord."
                }
            ),
            new(
                "CS2, FACEIT и Про-прицелы",
                "РАЗДЕЛ 02",
                "3. «Буст CS2 и FACEIT» — Безопасный запуск, Макс. FPS, Слабый ПК и Ремонт",
                "#10B981",
                "Инструменты под FACEIT Anti-Cheat, Source 2 и быстрый перенос настроек между мощным ПК и ноутбуком.",
                new[]
                {
                    "• Виджет готовности к FACEIT: проверка Secure Boot (Confirm-SecureBootUEFI), TPM 2.0 (WMI Win32_Tpm) и типа подключения (Ethernet LAN / Wi-Fi).",
                    "• Редактор autoexec.cfg и cs2_video.txt: «Лучший под мой ПК», «Макс. FPS (fps_max 0)», «Слабый ПК (i5 5-го пок., 1024×768, fps_max 120)», «FACEIT / LAN», «Wi-Fi с буфером тиков» и конфиги про-игроков.",
                    "• Чистые параметры запуска Steam: -console, -nojoy, +exec autoexec.cfg и опциональный +fps_max (вредные флаги -high и -threads исключены).",
                    "• «Забустить CS2» назначает дискретную GPU (GpuPreference=2) без принудительного отключения HAGS и AMD ULPS; отдельно есть кнопка ремонта вылетов и долгого запуска CS2.",
                    "• Экспорт и Импорт профиля (JSON): мгновенный перенос autoexec.cfg, про-прицела и параметров запуска между компьютерами."
                }
            ),
            new(
                "Сеть, Пинг и Чистый старт",
                "РАЗДЕЛ 03 & 04",
                "4. «Буст сети и пинга», Pre-Match Cleaner и «Полная оптимизация ПК»",
                "#38BDF8",
                "Замеры канала без фейков, точечные сетевые твики и безопасная подготовка ПК перед каждым матчем.",
                new[]
                {
                    "• Замер «До / После» (Ping, Jitter, Packet Loss) по 15 зондам + быстрый переключатель DNS (Cloudflare 1.1.1.1, Google 8.8.8.8, Авто DHCP).",
                    "• Сетевые твики (откл. энергосбережения только физических NIC, QoS DSCP 46, Flush DNS) вынесены отдельно от «Аварийного сброса сети» (netsh winsock reset с предупреждением о перезагрузке).",
                    "• Диагностика WMI/BIOS: на Стационарном ПК проверяет XMP/EXPO ОЗУ и напоминает подключить кабель монитора в дискретную видеокарту.",
                    "• «Чистый старт перед матчем (Pre-Match Cleaner)»: чистит %TEMP%, Standby RAM и DNS без удаления кэша шейдеров GPU (быстрый старт CS2 без статтеров)."
                }
            ),
            new(
                "Центр девайсов и Safe-by-Design",
                "ДЕВАЙСЫ И БЕЗОПАСНОСТЬ",
                "5. Умный Центр периферии/обновлений, Точка восстановления и полный откат",
                "#A78BFA",
                "Автоматическое распознавание игровой периферии по VID, обновления через winget и 100% обратимость всех настроек.",
                new[]
                {
                    "• Центр девайсов и обновлений: сканирует WMI (Logitech VID_046D, Razer VID_1532, SteelSeries VID_1038, HyperX, ASUS, Lamzu, Pulsar, Bloody), проверяет winget upgrade --include-unknown, хранит свои утилиты в custom_tools.json и качает выбранное в C:\\CS2CompReady\\Downloads только после вашего подтверждения (с предупреждением, если запущен cs2.exe).",
                    "• Safe-by-Design: при полной оптимизации создаётся Точка восстановления Windows (Checkpoint-Computer) и бэкап C:\\CS2CompReady\\Backups\\restore.reg с кнопкой «Откатить все настройки по умолчанию»."
                }
            )
        };

        public AboutAppWindow()
        {
            Title = "CS2 CompReady Engine v1.5 // Описание программы и всех функций";
            Width = 880;
            Height = 680;
            MinWidth = 720;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x12));

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            headerPanel.Children.Add(new TextBlock
            {
                Text = "📖 ПОЛНОЕ ОПИСАНИЕ ПРИЛОЖЕНИЯ CS2 COMPREADY ENGINE v1.5",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 15
            });
            headerPanel.Children.Add(new TextBlock
            {
                Text = "Safe-by-Design • Авто-режим ПК/Ноутбук • Anti-Lag Guard • Макс. FPS / Слабый ПК (i5 5-го пок.) • Ремонт CS2 и Центр периферии/обновлений.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetRow(headerPanel, 0);
            root.Children.Add(headerPanel);

            var tabsBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            string[] categories = { "Все", "Панель и Режимы", "Буст игр и Anti-Lag Guard", "CS2, FACEIT и Про-прицелы", "Сеть, Пинг и Чистый старт", "Центр девайсов и Safe-by-Design" };
            foreach (var cat in categories)
            {
                var btn = new Button
                {
                    Content = cat,
                    Padding = new Thickness(11, 6, 11, 6),
                    Margin = new Thickness(0, 0, 6, 6),
                    BorderThickness = new Thickness(1),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                };
                string captured = cat;
                btn.Click += (_, _) =>
                {
                    _activeCategory = captured;
                    UpdateTabStyles();
                    RenderSections();
                };
                _tabButtons[cat] = btn;
                tabsBar.Children.Add(btn);
            }
            Grid.SetRow(tabsBar, 1);
            root.Children.Add(tabsBar);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 0, 4, 0)
            };
            _cardsPanel = new StackPanel();
            scroll.Content = _cardsPanel;
            Grid.SetRow(scroll, 2);
            root.Children.Add(scroll);

            var bottomBar = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomBar.Children.Add(new TextBlock
            {
                Text = "Все изменения обратимы: C:\\CS2CompReady\\Backups\\restore.reg + Точка восстановления Windows.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 280, 0)
            });

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            _btnCopy = new Button
            {
                Content = "📋 Скопировать описание (TXT)",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x35)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0)
            };
            _btnCopy.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(BuildPlainTextGuide());
                    _btnCopy.Content = "✓ Описание скопировано";
                }
                catch { }
            };

            var btnClose = new Button
            {
                Content = "Закрыть",
                Padding = new Thickness(16, 8, 16, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x12)),
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnClose.Click += (_, _) => Close();

            actions.Children.Add(_btnCopy);
            actions.Children.Add(btnClose);
            bottomBar.Children.Add(actions);

            Grid.SetRow(bottomBar, 3);
            root.Children.Add(bottomBar);

            Content = root;
            UpdateTabStyles();
            RenderSections();
        }

        private void UpdateTabStyles()
        {
            foreach (var kv in _tabButtons)
            {
                bool active = kv.Key == _activeCategory;
                kv.Value.Background = active
                    ? new SolidColorBrush(Color.FromRgb(0x2B, 0x21, 0x10))
                    : new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22));
                kv.Value.Foreground = active
                    ? new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24))
                    : new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
                kv.Value.BorderBrush = active
                    ? new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B))
                    : new SolidColorBrush(Color.FromRgb(0x23, 0x2A, 0x3B));
            }
        }

        private void RenderSections()
        {
            _cardsPanel.Children.Clear();
            var filtered = _activeCategory == "Все"
                ? Sections
                : Sections.Where(s => s.Category == _activeCategory);

            foreach (var sec in filtered)
            {
                var accent = (Color)ColorConverter.ConvertFromString(sec.AccentHex);
                var card = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x13, 0x16, 0x1F)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x27, 0x36)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(14),
                    Margin = new Thickness(0, 0, 0, 10)
                };

                var stack = new StackPanel();
                var topRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 0, 0, 6)
                };
                topRow.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(40, accent.R, accent.G, accent.B)),
                    BorderBrush = new SolidColorBrush(accent),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 8, 0),
                    Child = new TextBlock
                    {
                        Text = sec.Badge,
                        Foreground = new SolidColorBrush(accent),
                        FontSize = 9.5,
                        FontWeight = FontWeights.Bold
                    }
                });
                topRow.Children.Add(new TextBlock
                {
                    Text = sec.Title,
                    Foreground = Brushes.White,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                });
                stack.Children.Add(topRow);

                stack.Children.Add(new TextBlock
                {
                    Text = sec.Summary,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 6)
                });

                foreach (var b in sec.Bullets)
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = b,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                        FontSize = 11.5,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(4, 2, 0, 2)
                    });
                }

                card.Child = stack;
                _cardsPanel.Children.Add(card);
            }
        }

        private static string BuildPlainTextGuide()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== CS2 COMPREADY ENGINE v1.5 — ПОЛНОЕ ОПИСАНИЕ ПРИЛОЖЕНИЯ ===");
            sb.AppendLine("Safe-by-Design • Авто-режим ПК/Ноутбук • Честные замеры • Полная обратимость");
            sb.AppendLine();
            foreach (var sec in Sections)
            {
                sb.AppendLine($"[{sec.Badge}] {sec.Title}");
                sb.AppendLine(sec.Summary);
                foreach (var b in sec.Bullets)
                {
                    sb.AppendLine("  " + b);
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
