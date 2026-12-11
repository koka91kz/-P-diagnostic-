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
                "Буст и Диагностика",
                "ГЛАВНАЯ ПАНЕЛЬ",
                "1. Диагностика ПК, BIOS и Индекс готовности к CS2",
                "#F59E0B",
                "При запуске программа считывает реальные параметры железа, Windows и сети без скрытой фоновой работы.",
                new[]
                {
                    "• Определение CPU (ядра/потоки), GPU и версии видеодрайвера, объёма и частоты RAM (XMP/EXPO), материнской платы и версии BIOS.",
                    "• Проверка критических флагов Windows: схема питания, троттлинг питания, GameDVR, Игровой режим (GameMode), аппаратное планирование GPU (HAGS), свободное место на SSD C: и тип подключения (LAN / Wi-Fi).",
                    "• Живой тест сети (15 ICMP-зондов до игровых узлов Valve): точный замер среднего пинга, Jitter и процента потери пакетов.",
                    "• Индекс готовности (0–100%) с кнопкой «🔍 Что мешает 100%?» — подробно показывает, какие настройки уже улучшены, а что упирается в Wi-Fi, батарею или драйвер."
                }
            ),
            new(
                "Буст и Диагностика",
                "1 КЛИК + ПРОФИЛЬ",
                "2. «🚀 БУСТ ПК» и «💾 СОХРАНИТЬ И ВЫЙТИ»",
                "#10B981",
                "Две главные кнопки быстрого ускорения системы и фиксации настроек под ваш компьютер.",
                new[]
                {
                    "• «🚀 БУСТ ПК» — за 1 нажатие создаёт резервную копию, активирует схему «Максимальная производительность» (Ultimate Performance / High Performance), отключает парковку ядер CPU, включает Win32PrioritySeparation = 0x26, отключает PowerThrottling и NetworkThrottlingIndex, включает TCPNoDelay/TcpAckFrequency=1, MMCSS Games, Raw Mouse 1:1, отключает GameDVR, включает GameMode/HAGS, очищает Standby RAM и кэш DirectX/Temp.",
                    "• «💾 СОХРАНИТЬ И ВЫЙТИ» (рядом с бустом) — применяет и фиксирует весь комплекс настроек, сохраняет профиль вашего ПК (%LocalAppData%\\CS2CompReady\\saved_pc_profile.json) и конфиг, после чего полностью закрывает программу (0% нагрузки на CPU и ОЗУ в фоне).",
                    "• Пошаговый план (5 шагов) — даёт интерактивный контроль, включая окно выбора открытых программ с галочками, чтобы вы сами решали, какие программы закрыть перед игрой, а какие важные (Discord, OBS, документы) оставить открытыми."
                }
            ),
            new(
                "Игры и CS2",
                "BUSTGAME 🚀",
                "3. Меню «🚀 BUSTGAME» — Автопоиск CS2 и оптимизация любых игр",
                "#FBBF24",
                "Единый игровой центр: сам находит Counter-Strike 2 и остальные установленные игры, настраивает их и запускает с повышенным приоритетом.",
                new[]
                {
                    "• Глубокий автопоиск CS2: проверяет запущенный cs2.exe, реестр Steam App 730, все библиотеки из libraryfolders.vdf и локальные диски (плюс ручной выбор cs2.exe).",
                    "• Автоматическое обнаружение игр Steam, Epic Games и Riot Games.",
                    "• Точный расчёт FPS под процессор, видеокарту и ОЗУ ПК: показывает базовый FPS и FPS после буста (+35% до +60%), плавность 1% Low и оптимальный пресет графики для каждой игры.",
                    "• Лучший в мире приоритет над Steam и Discord: снижает CPU Discord до «Below Normal» (CS2 получает 100% ресурсов ядер), отключает оверлеи и освобождает до 800 МБ VRAM, блокирует скачивания Steam во время матча.",
                    "• Добавление своих игр: можно выбрать .exe или даже готовый ярлык .url с рабочего стола (при выборе ярлыка Steam программа сама распознаёт AppID и находит настоящий файл игры).",
                    "• Автонастройка игры в 1 клик: выделение дискретной видеокарты (GpuPreference=2), отключение оптимизации во весь экран (Disable Fullscreen Optimizations), QoS DSCP 46 для трафика, запись оптимального autoexec.cfg (для CS2) и запуск в высоком приоритете CPU."
                }
            ),
            new(
                "Игры и CS2",
                "CS2 FPS & КОНФИГ",
                "4. Меню «🎮 CS2 FPS», «⚙ Конфиг» и «🧹 Очистка кэша»",
                "#34D399",
                "Специализированные инструменты для стабильного фреймтайма и чёткого ввода в Counter-Strike 2.",
                new[]
                {
                    "• «🎮 CS2 FPS» — автоподбор параметров запуска (-high -threads [ядра+1] -nojoy -console +exec autoexec.cfg) с прямой записью в Steam (и резервной копией localconfig), привязка дискретной GPU и рекомендации 3D-панели.",
                    "• «⚙ Конфиг» — генератор адаптивного autoexec.cfg (rate, cl_net_buffer_ticks 0/1, cq_netgraph 1, fps_max под экран, fps_max_ui 60 для ноутбуков, радар cl_radar_always_centered 0, cl_use_opens_buy_menu 0 и бинды C/Alt/N).",
                    "• «🧹 Очистить кэш CS2 / DirectX / Temp» — безопасная очистка временных папок Windows, кэша шейдеров DirectX/NVIDIA/AMD и старых дампов падений Steam (.mdmp) без удаления личных файлов."
                }
            ),
            new(
                "Сеть и Драйверы",
                "ДРАЙВЕРЫ И ДЕВАЙСЫ",
                "5. Умный Центр Драйверов, «🎧 Девайсы» и «🎯 Hz/FPS»",
                "#38BDF8",
                "Полный контроль всех устройств компьютера — от видеокарты и сетевого адаптера до клавиатуры, мыши, наушников и монитора.",
                new[]
                {
                    "• Центр драйверов (▾ Показать список) — показывает все устройства со значками по типам (GPU, монитор, клавиатура, мышь, аудио, сеть, диски), статусом обновления и фильтром «Только требующие обновления».",
                    "• Прямая установка WHQL-драйверов через Microsoft Update API + прямые ссылки на официальные страницы AMD, NVIDIA, Intel и производителей устройств.",
                    "• Встроенные виртуальные компоненты Windows (например, Microsoft Basic Display/Render Driver) корректно помечаются без ложных критических тревог, пока доступна основная видеокарта.",
                    "• «🎧 Девайсы» — проверка частоты опроса USB-порта, настроек аудио 48 kHz и параметров экрана. «🎯 Hz/FPS» — реальный тест герцовки монитора, 1% Low FPS и частоты опроса мыши (Polling Hz)."
                }
            ),
            new(
                "Сеть и Драйверы",
                "СЕТЬ И РЕГИСТРАЦИЯ",
                "6. Меню «🌐 Сеть» — Стабильная sub-tick регистрация без джиттера",
                "#60A5FA",
                "Сетевые оптимизации уровня ОС для снижения скачков пинга и потери пакетов в онлайн-матчах.",
                new[]
                {
                    "• Отключение NetworkThrottlingIndex и энергосбережения сетевой карты (EEE / Power Management), чтобы сетевой чип не «засыпал» во время раунда.",
                    "• Создание политики QoS DSCP 46 для приоритета игровых пакетов cs2.exe, настройка TCPNoDelay / TcpAckFrequency = 1 и очистка кэша DNS.",
                    "• Быстрая проверка оптимальных игровых DNS (Cloudflare / Google / Quad9) и рекомендации по переходу с Wi-Fi на Ethernet-кабель."
                }
            ),
            new(
                "ИИ и Безопасность",
                "GEMINI ИИ + BIOS",
                "7. «⚡ ИИ-Чат», «💻 BIOS (5 этапов FACEIT/CS2)» и Командная строка",
                "#C4B5FD",
                "Умный помощник для разбора узких мест вашего ПК, BIOS под FACEIT Anti-Cheat и безопасного выполнения системных команд.",
                new[]
                {
                    "• Основной ИИ-провайдер — Google Gemini (с автоматическим переключением актуальных моделей), а также OpenAI или локальная Ollama в настройках чата.",
                    "• «💻 BIOS» — формирует индивидуальный 5-этапный гайд под ваш ПК: проверка Secure Boot и TPM 2.0 для FACEIT AC, VT-x/SVM и VBS, XMP/EXPO, ReBAR, стратегия видеодрайвера без лишнего ПО, настройки 3D-панели NVIDIA/AMD, пресет графики CS2 и ссылки на прошивку BIOS.",
                    "• Быстрая командная строка внизу окна понимает команды на русском («отключи gamedvr», «фризит кс 2», «очисти озу», «разбор bios») и всегда просит подтверждение перед выполнением."
                }
            ),
            new(
                "ИИ и Безопасность",
                "SAFE-BY-DESIGN",
                "8. Безопасность, полный откат, 0% в фоне и автообновление",
                "#34D399",
                "Приложение создано по принципу Safe-by-Design: никаких фоновых служб, драйверов в ядро или необратимых изменений.",
                new[]
                {
                    "• Zero Background Footprint: после нажатия «💾 СОХРАНИТЬ И ВЫЙТИ» или «Закрыть» процесс полностью выгружается и не потребляет ни процента CPU/RAM во время игры.",
                    "• Чистая установка в C:\\CS2CompReady: при первом запуске даже с Рабочего стола или из Загрузок программа сама переносит свои файлы, Backups и обновления в C:\\CS2CompReady, а на Рабочем столе оставляет чистый ярлык (без лишних папок).",
                    "• Полная обратимость: перед изменениями сохраняется C:\\CS2CompReady\\Backups\\restore.reg и restore_state.json; кнопка «Вернуть исходные настройки» возвращает исходные параметры реестра, сети и схемы питания.",
                    "• «↻ Обновить» и «📋» — проверка новых сборок прямо из GitHub Releases с датой, временем, списком коммитов и безопасным Unicode-обновлением .exe в C:\\CS2CompReady."
                }
            )
        };

        public AboutAppWindow()
        {
            Title = "CS2 CompReady // Полное описание приложения и всех функций";
            Width = 860;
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

            // Заголовок
            var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            headerPanel.Children.Add(new TextBlock
            {
                Text = "📖 ПОЛНОЕ ОПИСАНИЕ ПРИЛОЖЕНИЯ CS2 COMPREADY ENGINE v1.4",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 15
            });
            headerPanel.Children.Add(new TextBlock
            {
                Text = "Подробное руководство по всем разделам, кнопкам, настройкам оптимизации, системе профилей и безопасности Safe-by-Design.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetRow(headerPanel, 0);
            root.Children.Add(headerPanel);

            // Вкладки-фильтры по разделам
            var tabsBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            string[] categories = { "Все", "Буст и Диагностика", "Игры и CS2", "Сеть и Драйверы", "ИИ и Безопасность" };
            foreach (var cat in categories)
            {
                var btn = new Button
                {
                    Content = cat,
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 6, 6),
                    BorderThickness = new Thickness(1),
                    FontSize = 11.5,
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

            // Скролл с карточками разделов
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 0, 4, 0)
            };
            _cardsPanel = new StackPanel();
            scroll.Content = _cardsPanel;
            Grid.SetRow(scroll, 2);
            root.Children.Add(scroll);

            // Нижняя панель
            var bottomBar = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomBar.Children.Add(new TextBlock
            {
                Text = "Совет: нажмите «💾 СОХРАНИТЬ И ВЫЙТИ» на главном экране, чтобы закрепить настройки для этого ПК и закрыть программу с 0% нагрузки.",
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
                Content = "📋 Скопировать всё описание",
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
            sb.AppendLine("=== CS2 COMPREADY ENGINE v1.4 — ПОЛНОЕ ОПИСАНИЕ ПРИЛОЖЕНИЯ ===");
            sb.AppendLine("Safe-by-Design • 0% нагрузки в фоне • Полная обратимость настроек");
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
