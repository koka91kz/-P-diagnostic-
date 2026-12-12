using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class PeripheralsWindow : Window
    {
        private readonly PeripheralsService _periphService = new();
        private readonly DriverUpdateService _driverService;
        private readonly Action<string> _onLog;
        private readonly Func<Task> _onRefreshMain;

        private List<DetectedDeviceInfo> _devices;
        private MouseCurrentSettings _mouse = new();
        private KeyboardCurrentSettings _keyboard = new();
        private MonitorCurrentSettings _monitor = new();
        private AudioCurrentSettings _audio = new();

        // Top summary & auto-config
        private readonly TextBlock _txtQuickBadges;
        private readonly Button _btnAutoConfigureAll;

        // Mouse UI
        private readonly TextBlock _txtMouseDevice;
        private readonly TextBlock _txtMouseCurrentBadge;
        private readonly Slider _sliderMouseSens;
        private readonly TextBlock _txtMouseSensVal;
        private readonly CheckBox _chkMouseNoAccel;

        // Keyboard UI
        private readonly TextBlock _txtKeyboardDevice;
        private readonly TextBlock _txtKeyboardCurrentBadge;
        private readonly ComboBox _cmbKeyDelay;
        private readonly Slider _sliderKeySpeed;
        private readonly TextBlock _txtKeySpeedVal;
        private readonly CheckBox _chkDisableStickyKeys;

        // Monitor UI
        private readonly TextBlock _txtMonitorDevice;
        private readonly TextBlock _txtMonitorWarning;
        private readonly ComboBox _cmbDisplayModes;
        private readonly TextBlock _txtMonitorHagsStatus;

        // Audio / Headphones UI
        private readonly TextBlock _txtAudioDevices;
        private readonly TextBlock _txtAudioCurrentBadge;
        private readonly ComboBox _cmbAudioDucking;
        private readonly CheckBox _chkAudioMmcss;

        // Driver panel UI
        private readonly ComboBox _cmbDriverFilter;
        private readonly TextBlock _txtDriverStatus;
        private readonly ProgressBar _prgDrivers;
        private readonly ListBox _lstDrivers;
        private readonly Button _btnUpdateAllDrivers;

        public PeripheralsWindow(
            DriverUpdateService driverService,
            List<DetectedDeviceInfo> initialDevices,
            Action<string> onLog,
            Func<Task> onRefreshMain)
        {
            _driverService = driverService;
            _devices = initialDevices ?? new List<DetectedDeviceInfo>();
            _onLog = onLog;
            _onRefreshMain = onRefreshMain;

            Title = "CS2 CompReady // Периферия, Монитор и Драйверы (Мышь · Клава · Экран · Наушники)";
            Width = 1020;
            Height = 760;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.15, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });

            // ==================== 1. HEADER + 1-CLICK AUTO-CONFIGURE ====================
            var headerCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x2D, 0x40)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var headerLeft = new StackPanel();
            headerLeft.Children.Add(new TextBlock
            {
                Text = "🎧 ЦЕНТР НАСТРОЙКИ И ДРАЙВЕРОВ ПЕРИФЕРИИ И ЭКРАНА",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            headerLeft.Children.Add(new TextBlock
            {
                Text = "Тонкая настройка Мыши, Клавиатуры, Монитора и Наушников по стандартам CS2 + обновление драйверов",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 6)
            });
            _txtQuickBadges = new TextBlock
            {
                Text = "Загрузка параметров устройств...",
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            headerLeft.Children.Add(_txtQuickBadges);
            headerGrid.Children.Add(headerLeft);

            var headerRight = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            _btnAutoConfigureAll = new Button
            {
                Content = "⚡ АВТОНАСТРОЙКА ВСЕГО (РЕКОМЕНДАЦИИ)",
                Padding = new Thickness(16, 11, 16, 11),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x12)),
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _btnAutoConfigureAll.Click += (_, _) => RunAutoConfigureAll();
            headerRight.Children.Add(_btnAutoConfigureAll);
            headerRight.Children.Add(new TextBlock
            {
                Text = "1 клик: мышь 6/11 (1:1), клава 0/31, макс. Hz экрана, звук High",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetColumn(headerRight, 1);
            headerGrid.Children.Add(headerRight);

            headerCard.Child = headerGrid;
            Grid.SetRow(headerCard, 0);
            root.Children.Add(headerCard);

            // ==================== 2. 4-TAB PERIPHERAL SETTINGS ====================
            var tabs = new TabControl
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x2D, 0x40)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 12)
            };

            // --- TAB 1: MOUSE ---
            var mousePanel = CreateTabScrollPanel();
            _txtMouseDevice = CreateInfoLabel("Определение мыши...", Brushes.White, true);
            _txtMouseCurrentBadge = CreateInfoLabel("", new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), false);
            mousePanel.Children.Add(_txtMouseDevice);
            mousePanel.Children.Add(_txtMouseCurrentBadge);

            mousePanel.Children.Add(CreateRecommendationBanner(
                "★ КАК ЛУЧШЕ ВЫСТАВИТЬ МЫШЬ ДЛЯ CS2:",
                "• Скорость указателя Windows: строго 10 (6/11) — честная передача 1:1 без пропуска или удвоения пикселей.\n" +
                "• Повышенная точность указателя (акселерация): ВЫКЛЮЧИТЬ — при резком флике прицел всегда проходит одинаковое расстояние.\n" +
                "• В самой CS2: m_rawinput 1 (включен по умолчанию) + DPI мыши 400 / 800 / 1600, частота опроса 1000+ Hz."));

            var sensRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 4) };
            sensRow.Children.Add(CreateInfoLabel("Скорость указателя Windows (1–20): ", new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), true));
            _txtMouseSensVal = CreateInfoLabel("10 (6/11 — ★ Рекомендуется)", new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)), true);
            sensRow.Children.Add(_txtMouseSensVal);
            mousePanel.Children.Add(sensRow);

            _sliderMouseSens = new Slider { Minimum = 1, Maximum = 20, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
            _sliderMouseSens.ValueChanged += (_, _) =>
            {
                int val = (int)_sliderMouseSens.Value;
                _txtMouseSensVal.Text = val == 10
                    ? "10 (6/11 — ★ Рекомендуется 1:1)"
                    : $"{val} (рекомендуется 10)";
                _txtMouseSensVal.Foreground = val == 10
                    ? new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81))
                    : new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            };
            mousePanel.Children.Add(_sliderMouseSens);

            _chkMouseNoAccel = new CheckBox
            {
                Content = "Отключить «Повышенную точность указателя» (убрать акселерацию Windows)  [★ Рекомендуется: ВКЛ]",
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 12)
            };
            mousePanel.Children.Add(_chkMouseNoAccel);

            var mouseBtns = new WrapPanel();
            mouseBtns.Children.Add(CreateActionButton("✓ Применить настройки мыши", Color.FromRgb(0x10, 0xB9, 0x81), Colors.White, () =>
            {
                _periphService.ApplyMouseSettings((int)_sliderMouseSens.Value, _chkMouseNoAccel.IsChecked == true);
                LoadAllCurrentSettings();
                _onLog($"[Peripherals] Мышь обновлена: скорость {(int)_sliderMouseSens.Value}, без акселерации={_chkMouseNoAccel.IsChecked == true}");
                MessageBox.Show("Настройки мыши применены мгновенно!", "Мышь CS2", MessageBoxButton.OK, MessageBoxImage.Information);
            }));
            mouseBtns.Children.Add(CreateActionButton("★ Выставить как рекомендуется (10 + без акселерации)", Color.FromRgb(0x2B, 0x21, 0x10), Color.FromRgb(0xF5, 0x9E, 0x0B), () =>
            {
                _periphService.ApplyMouseSettings(10, true);
                LoadAllCurrentSettings();
                _onLog("[Peripherals] Применены рекомендуемые параметры мыши (10 / 6-11, акселерация OFF).");
            }));
            mouseBtns.Children.Add(CreateActionButton("🎯 Замерить Hz мыши", Color.FromRgb(0x16, 0x22, 0x35), Color.FromRgb(0x38, 0xBD, 0xF8), () =>
            {
                var win = new MousePollingWindow((hz, fps, low1) =>
                {
                    _onLog($"[Bench] Тест мыши из меню периферии: {hz} Hz | {fps} FPS (1% Low: {low1})");
                })
                { Owner = this };
                win.ShowDialog();
            }));
            mouseBtns.Children.Add(CreateActionButton("⚙ Свойства мыши Windows (main.cpl)", Color.FromRgb(0x1B, 0x22, 0x32), Colors.White, () => OpenExternal("main.cpl")));
            mousePanel.Children.Add(mouseBtns);

            tabs.Items.Add(CreateStyledTab("🖱 Мышь", mousePanel));

            // --- TAB 2: KEYBOARD ---
            var kbPanel = CreateTabScrollPanel();
            _txtKeyboardDevice = CreateInfoLabel("Определение клавиатуры...", Brushes.White, true);
            _txtKeyboardCurrentBadge = CreateInfoLabel("", new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), false);
            kbPanel.Children.Add(_txtKeyboardDevice);
            kbPanel.Children.Add(_txtKeyboardCurrentBadge);

            kbPanel.Children.Add(CreateRecommendationBanner(
                "★ КАК ЛУЧШЕ ВЫСТАВИТЬ КЛАВИАТУРУ ДЛЯ CS2:",
                "• Задержка перед повтором (KeyboardDelay): 0 (Минимальная) — клавиши A/D и стрейфы реагируют максимально быстро.\n" +
                "• Скорость повтора (KeyboardSpeed): 31 (Максимальная) — минимальный интервал повторного опроса.\n" +
                "• Залипание и фильтрация клавиш (StickyKeys / FilterKeys): ОТКЛЮЧИТЬ — Windows не свернет CS2 всплывающим окном при быстром нажатии Shift."));

            kbPanel.Children.Add(CreateInfoLabel("Задержка перед повтором клавиши:", new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), true));
            _cmbKeyDelay = new ComboBox { Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 10), Foreground = Brushes.Black, Background = Brushes.White, FontWeight = FontWeights.SemiBold };
            _cmbKeyDelay.Items.Add("0 — Минимальная задержка (★ Рекомендуется для CS2)");
            _cmbKeyDelay.Items.Add("1 — Короткая (стандарт Windows)");
            _cmbKeyDelay.Items.Add("2 — Средняя");
            _cmbKeyDelay.Items.Add("3 — Длинная");
            kbPanel.Children.Add(_cmbKeyDelay);

            var speedRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            speedRow.Children.Add(CreateInfoLabel("Скорость повтора клавиш (0–31): ", new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), true));
            _txtKeySpeedVal = CreateInfoLabel("31 (★ Рекомендуется макс.)", new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)), true);
            speedRow.Children.Add(_txtKeySpeedVal);
            kbPanel.Children.Add(speedRow);

            _sliderKeySpeed = new Slider { Minimum = 0, Maximum = 31, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
            _sliderKeySpeed.ValueChanged += (_, _) =>
            {
                int val = (int)_sliderKeySpeed.Value;
                _txtKeySpeedVal.Text = val == 31
                    ? "31 (Максимальная — ★ Рекомендуется)"
                    : $"{val} (рекомендуется 31)";
                _txtKeySpeedVal.Foreground = val == 31
                    ? new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81))
                    : new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            };
            kbPanel.Children.Add(_sliderKeySpeed);

            _chkDisableStickyKeys = new CheckBox
            {
                Content = "Отключить «Залипание клавиш», «Фильтрацию ввода» и «Озвучивание»  [★ Рекомендуется: ВКЛ]",
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 12)
            };
            kbPanel.Children.Add(_chkDisableStickyKeys);

            var kbBtns = new WrapPanel();
            kbBtns.Children.Add(CreateActionButton("✓ Применить настройки клавиатуры", Color.FromRgb(0x10, 0xB9, 0x81), Colors.White, () =>
            {
                int delay = Math.Max(0, _cmbKeyDelay.SelectedIndex);
                _periphService.ApplyKeyboardSettings(delay, (int)_sliderKeySpeed.Value, _chkDisableStickyKeys.IsChecked == true);
                LoadAllCurrentSettings();
                _onLog($"[Peripherals] Клавиатура настроена: Delay={delay}, Speed={(int)_sliderKeySpeed.Value}, AntiSticky={_chkDisableStickyKeys.IsChecked == true}");
                MessageBox.Show("Параметры клавиатуры применены!", "Клавиатура CS2", MessageBoxButton.OK, MessageBoxImage.Information);
            }));
            kbBtns.Children.Add(CreateActionButton("★ Выставить как рекомендуется (0 / 31 / Без залипания)", Color.FromRgb(0x2B, 0x21, 0x10), Color.FromRgb(0xF5, 0x9E, 0x0B), () =>
            {
                _periphService.ApplyKeyboardSettings(0, 31, true);
                LoadAllCurrentSettings();
                _onLog("[Peripherals] Применены рекомендуемые параметры клавиатуры (0 / 31, StickyKeys OFF).");
            }));
            kbBtns.Children.Add(CreateActionButton("⚙ Свойства клавиатуры Windows", Color.FromRgb(0x1B, 0x22, 0x32), Colors.White, () => OpenExternal("control.exe", "keyboard")));
            kbPanel.Children.Add(kbBtns);

            tabs.Items.Add(CreateStyledTab("⌨ Клавиатура", kbPanel));

            // --- TAB 3: MONITOR / DISPLAY ---
            var monPanel = CreateTabScrollPanel();
            _txtMonitorDevice = CreateInfoLabel("Определение монитора...", Brushes.White, true);
            _txtMonitorWarning = CreateInfoLabel("", new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), true);
            monPanel.Children.Add(_txtMonitorDevice);
            monPanel.Children.Add(_txtMonitorWarning);

            monPanel.Children.Add(CreateRecommendationBanner(
                "★ КАК ЛУЧШЕ ВЫСТАВИТЬ МОНИТОР ДЛЯ CS2:",
                "• Частота обновления (Hz): всегда ставьте МАКСИМАЛЬНУЮ герцовку (144 / 165 / 240 / 360 Hz) — Windows часто по умолчанию оставляет 60 Hz!\n" +
                "• Кабель и порт: используйте DisplayPort (или HDMI 2.0/2.1), иначе высокие Hz могут быть скрыты.\n" +
                "• Настройки GPU/Windows: включите HAGS, масштабирование экрана 100%, в CS2 используйте полноэкранный режим без ограничений (NVIDIA Reflex Вкл)."));

            monPanel.Children.Add(CreateInfoLabel("Поддерживаемые режимы разрешения и герцовки (Hz) вашего монитора:", new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), true));
            _cmbDisplayModes = new ComboBox { Width = 440, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8), Foreground = Brushes.Black, Background = Brushes.White, FontWeight = FontWeights.SemiBold };
            monPanel.Children.Add(_cmbDisplayModes);

            _txtMonitorHagsStatus = CreateInfoLabel("HAGS: проверка...", new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), false);
            _txtMonitorHagsStatus.Margin = new Thickness(0, 0, 0, 12);
            monPanel.Children.Add(_txtMonitorHagsStatus);

            var monBtns = new WrapPanel();
            monBtns.Children.Add(CreateActionButton("✓ Применить выбранное разрешение и Hz", Color.FromRgb(0x10, 0xB9, 0x81), Colors.White, () =>
            {
                if (_cmbDisplayModes.SelectedItem is ComboBoxItem item && item.Tag is DisplayModeInfo mode)
                {
                    var (ok, msg) = _periphService.ApplyMonitorMode(mode.Width, mode.Height, mode.RefreshRateHz);
                    LoadAllCurrentSettings();
                    _onLog($"[Monitor] {msg}");
                    MessageBox.Show(msg, "Монитор CS2", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
                }
            }));
            monBtns.Children.Add(CreateActionButton("★ Авто-выбор MAX Hz для текущего разрешения", Color.FromRgb(0x2B, 0x21, 0x10), Color.FromRgb(0xF5, 0x9E, 0x0B), () =>
            {
                if (_monitor.CurrentWidth > 0 && _monitor.MaxRefreshHzAtCurrentRes > 0)
                {
                    var (ok, msg) = _periphService.ApplyMonitorMode(_monitor.CurrentWidth, _monitor.CurrentHeight, _monitor.MaxRefreshHzAtCurrentRes);
                    LoadAllCurrentSettings();
                    _onLog($"[Monitor] {msg}");
                    MessageBox.Show(msg, "Максимальная герцовка", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
                }
            }));
            monBtns.Children.Add(CreateActionButton("⚙ Графика и HAGS (Windows)", Color.FromRgb(0x16, 0x22, 0x35), Color.FromRgb(0x38, 0xBD, 0xF8), () => OpenExternal("ms-settings:display-advancedgraphics")));
            monBtns.Children.Add(CreateActionButton("🖥 Экран и масштаб", Color.FromRgb(0x1B, 0x22, 0x32), Colors.White, () => OpenExternal("ms-settings:display")));
            monPanel.Children.Add(monBtns);

            tabs.Items.Add(CreateStyledTab("🖥 Монитор и Экран", monPanel));

            // --- TAB 4: HEADPHONES / AUDIO ---
            var audioPanel = CreateTabScrollPanel();
            _txtAudioDevices = CreateInfoLabel("Определение наушников и звуковых карт...", Brushes.White, true);
            _txtAudioCurrentBadge = CreateInfoLabel("", new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), false);
            audioPanel.Children.Add(_txtAudioDevices);
            audioPanel.Children.Add(_txtAudioCurrentBadge);

            audioPanel.Children.Add(CreateRecommendationBanner(
                "★ КАК ЛУЧШЕ ВЫСТАВИТЬ НАУШНИКИ И ЗВУК ДЛЯ CS2:",
                "• Приглушение звука при связи (Discord/Steam): «Действие не требуется» (3) — иначе тиммейт скажет инфу, а шаги врага в CS2 станут на 80% тише!\n" +
                "• Приоритет планировщика MMCSS Audio: High (Priority 6) — звук шагов и выстрелов не прерывается при нагрузке на CPU.\n" +
                "• Дополнительно в свойствах наушников (mmsys.cpl): формат 24 бит / 48000 Hz, отключите лишние «Улучшения/Виртуальный 7.1» (в CS2 лучше родное стерео + EQ Crispy/Natural)."));

            audioPanel.Children.Add(CreateInfoLabel("Поведение Windows при звонках и голосовом чате (Связь):", new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), true));
            _cmbAudioDucking = new ComboBox { Width = 440, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 10), Foreground = Brushes.Black, Background = Brushes.White, FontWeight = FontWeights.SemiBold };
            _cmbAudioDucking.Items.Add("0 — Отключить все остальные звуки");
            _cmbAudioDucking.Items.Add("1 — Уменьшить громкость других звуков на 80%");
            _cmbAudioDucking.Items.Add("2 — Уменьшить громкость других звуков на 50%");
            _cmbAudioDucking.Items.Add("3 — Действие не требуется (★ Рекомендуется для CS2)");
            audioPanel.Children.Add(_cmbAudioDucking);

            _chkAudioMmcss = new CheckBox
            {
                Content = "Включить высокий приоритет MMCSS для аудиопотока (Priority 6 / High)  [★ Рекомендуется: ВКЛ]",
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 12)
            };
            audioPanel.Children.Add(_chkAudioMmcss);

            var audioBtns = new WrapPanel();
            audioBtns.Children.Add(CreateActionButton("✓ Применить настройки звука", Color.FromRgb(0x10, 0xB9, 0x81), Colors.White, () =>
            {
                int duck = Math.Clamp(_cmbAudioDucking.SelectedIndex, 0, 3);
                _periphService.ApplyAudioSettings(duck, _chkAudioMmcss.IsChecked == true);
                LoadAllCurrentSettings();
                _onLog($"[Audio] Применены настройки звука: Ducking={duck}, MMCSS High={_chkAudioMmcss.IsChecked == true}");
                MessageBox.Show("Настройки наушников и звука применены!", "Звук CS2", MessageBoxButton.OK, MessageBoxImage.Information);
            }));
            audioBtns.Children.Add(CreateActionButton("★ Выставить как рекомендуется (Без приглушения + High)", Color.FromRgb(0x2B, 0x21, 0x10), Color.FromRgb(0xF5, 0x9E, 0x0B), () =>
            {
                _periphService.ApplyAudioSettings(3, true);
                LoadAllCurrentSettings();
                _onLog("[Audio] Применены рекомендуемые параметры звука (Ducking=3, MMCSS High).");
            }));
            audioBtns.Children.Add(CreateActionButton("🎧 Свойства наушников и микрофона (mmsys.cpl)", Color.FromRgb(0x16, 0x22, 0x35), Color.FromRgb(0x38, 0xBD, 0xF8), () => OpenExternal("mmsys.cpl")));
            audioBtns.Children.Add(CreateActionButton("🔊 Микшер громкости Windows", Color.FromRgb(0x1B, 0x22, 0x32), Colors.White, () => OpenExternal("ms-settings:apps-volume")));
            audioPanel.Children.Add(audioBtns);

            tabs.Items.Add(CreateStyledTab("🎧 Наушники и Звук", audioPanel));

            Grid.SetRow(tabs, 1);
            root.Children.Add(tabs);

            // ==================== 3. PERIPHERALS & MONITOR DRIVER MANAGER ====================
            var driverCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x2D, 0x40)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14)
            };

            var driverGrid = new Grid();
            driverGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            driverGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            driverGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var drvTop = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            drvTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            drvTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var drvLeft = new StackPanel();
            drvLeft.Children.Add(new TextBlock
            {
                Text = "ДРАЙВЕРЫ ПЕРИФЕРИИ И ЭКРАНА (МЫШЬ · КЛАВИАТУРА · МОНИТОР · НАУШНИКИ · GPU)",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 12
            });
            _txtDriverStatus = new TextBlock
            {
                Text = "Сканирование драйверов...",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 4)
            };
            drvLeft.Children.Add(_txtDriverStatus);
            _prgDrivers = new ProgressBar
            {
                Height = 5,
                Visibility = Visibility.Collapsed,
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                BorderThickness = new Thickness(0)
            };
            drvLeft.Children.Add(_prgDrivers);
            drvTop.Children.Add(drvLeft);

            _cmbDriverFilter = new ComboBox { Width = 270, Height = 28, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Black, Background = Brushes.White, FontWeight = FontWeights.SemiBold };
            _cmbDriverFilter.Items.Add("Все устройства (Мышь, Клава, Монитор, Звук)");
            _cmbDriverFilter.Items.Add("Только Мышь и Клавиатура");
            _cmbDriverFilter.Items.Add("Только Монитор и Видеокарта");
            _cmbDriverFilter.Items.Add("Только Наушники и Звук");
            _cmbDriverFilter.SelectedIndex = 0;
            _cmbDriverFilter.SelectionChanged += (_, _) => RenderDriverList();
            Grid.SetColumn(_cmbDriverFilter, 1);
            drvTop.Children.Add(_cmbDriverFilter);

            Grid.SetRow(drvTop, 0);
            driverGrid.Children.Add(drvTop);

            _lstDrivers = new ListBox
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5
            };
            Grid.SetRow(_lstDrivers, 1);
            driverGrid.Children.Add(_lstDrivers);

            var drvBottom = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            drvBottom.Children.Add(CreateActionButton("↻ Пересканировать устройства", Color.FromRgb(0x1B, 0x22, 0x32), Colors.White, async () => await RescanDriversAsync()));
            drvBottom.Children.Add(CreateActionButton("🌐 Сайт производителя (скачать)", Color.FromRgb(0x16, 0x2C, 0x46), Color.FromRgb(0x34, 0xD3, 0x99), () => OpenVendorSiteForSelected()));
            drvBottom.Children.Add(CreateActionButton("📁 Catalog (выбранное)", Color.FromRgb(0x16, 0x26, 0x3B), Color.FromRgb(0x38, 0xBD, 0xF8), () => OpenCatalogForSelected()));

            _btnUpdateAllDrivers = CreateActionButton("⬇ Обновить ВСЕ драйверы (Мышь, Клава, Монитор, Наушники)", Color.FromRgb(0x10, 0xB9, 0x81), Colors.White, async () => await UpdateAllPeripheralDriversAsync());
            _btnUpdateAllDrivers.FontWeight = FontWeights.Bold;
            drvBottom.Children.Add(_btnUpdateAllDrivers);

            Grid.SetRow(drvBottom, 2);
            driverGrid.Children.Add(drvBottom);

            driverCard.Child = driverGrid;
            Grid.SetRow(driverCard, 2);
            root.Children.Add(driverCard);

            Content = root;

            LoadAllCurrentSettings();
            RenderDriverList();
        }

        private void LoadAllCurrentSettings()
        {
            _mouse = _periphService.GetMouseSettings();
            _keyboard = _periphService.GetKeyboardSettings();
            _monitor = _periphService.GetMonitorSettings();
            _audio = _periphService.GetAudioSettings();

            // Header summary
            _txtQuickBadges.Text =
                $"Мышь: {_mouse.Sensitivity}/20 (Аксел: {(_mouse.EnhancePointerPrecision ? "ВКЛ ⚠" : "ВЫКЛ ✓")})  |  " +
                $"Клава: Delay {_keyboard.RepeatDelay} / Speed {_keyboard.RepeatSpeed}  |  " +
                $"Экран: {_monitor.CurrentWidth}x{_monitor.CurrentHeight} @ {_monitor.CurrentRefreshHz} Hz (Макс: {_monitor.MaxRefreshHzAtCurrentRes} Hz)  |  " +
                $"Звук: {(_audio.CommunicationsDucking == 3 ? "Без приглушения ✓" : "Приглушается ⚠")}";

            // Mouse UI
            _txtMouseDevice.Text = $"Подключенная мышь: {_mouse.DeviceSummary}";
            _txtMouseCurrentBadge.Text = $"Сейчас: скорость {_mouse.Sensitivity}/20 · Повышенная точность: {(_mouse.EnhancePointerPrecision ? "Включена (плохо для аима!)" : "Отключена (OK)")}";
            _sliderMouseSens.Value = _mouse.Sensitivity;
            _chkMouseNoAccel.IsChecked = !_mouse.EnhancePointerPrecision;

            // Keyboard UI
            _txtKeyboardDevice.Text = $"Подключенная клавиатура: {_keyboard.DeviceSummary}";
            _txtKeyboardCurrentBadge.Text = $"Сейчас: Delay={_keyboard.RepeatDelay}, Speed={_keyboard.RepeatSpeed} · Анти-залипание: {(_keyboard.StickyKeysDisabled && _keyboard.FilterKeysDisabled ? "Настроено (OK)" : "Не выключено ⚠")}";
            _cmbKeyDelay.SelectedIndex = Math.Clamp(_keyboard.RepeatDelay, 0, 3);
            _sliderKeySpeed.Value = _keyboard.RepeatSpeed;
            _chkDisableStickyKeys.IsChecked = _keyboard.StickyKeysDisabled && _keyboard.FilterKeysDisabled;

            // Monitor UI
            _txtMonitorDevice.Text = $"Монитор: {_monitor.MonitorName} · Текущий режим: {_monitor.CurrentWidth}x{_monitor.CurrentHeight} @ {_monitor.CurrentRefreshHz} Hz";
            if (_monitor.MaxRefreshHzAtCurrentRes > _monitor.CurrentRefreshHz)
            {
                _txtMonitorWarning.Text = $"⚠ ВНИМАНИЕ: Ваш экран поддерживает {_monitor.MaxRefreshHzAtCurrentRes} Hz, но сейчас стоит {_monitor.CurrentRefreshHz} Hz! Нажмите «Авто-выбор MAX Hz» или «АВТОНАСТРОЙКА ВСЕГО».";
                _txtMonitorWarning.Foreground = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
            }
            else
            {
                _txtMonitorWarning.Text = $"✓ Отлично: монитор уже работает на максимальной герцовке ({_monitor.CurrentRefreshHz} Hz) для текущего разрешения.";
                _txtMonitorWarning.Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81));
            }

            _cmbDisplayModes.Items.Clear();
            int selectedIdx = 0;
            for (int i = 0; i < _monitor.SupportedModes.Count; i++)
            {
                var mode = _monitor.SupportedModes[i];
                _cmbDisplayModes.Items.Add(new ComboBoxItem
                {
                    Content = mode.DisplayText,
                    Tag = mode
                });
                if (mode.Width == _monitor.CurrentWidth && mode.Height == _monitor.CurrentHeight && mode.RefreshRateHz == _monitor.CurrentRefreshHz)
                    selectedIdx = i;
            }
            if (_cmbDisplayModes.Items.Count > 0)
                _cmbDisplayModes.SelectedIndex = selectedIdx;

            _txtMonitorHagsStatus.Text = _monitor.HagsEnabled
                ? "Аппаратное планирование GPU (HAGS): Включено (★ Рекомендуется для CS2)"
                : "Аппаратное планирование GPU (HAGS): Выключено (рекомендуется включить)";

            // Audio UI
            string devs = _audio.AudioDevices.Count > 0 ? string.Join(" | ", _audio.AudioDevices) : "Аудиоустройства не найдены";
            _txtAudioDevices.Text = $"Наушники и аудиоустройства: {devs}";
            _txtAudioCurrentBadge.Text = $"Сейчас: Приглушение при связи = {_audio.CommunicationsDucking} · MMCSS Audio = {_audio.AudioSchedulingCategory} (Priority {_audio.AudioMmcssPriority})";
            _cmbAudioDucking.SelectedIndex = Math.Clamp(_audio.CommunicationsDucking, 0, 3);
            _chkAudioMmcss.IsChecked = _audio.AudioMmcssPriority >= 6 && _audio.AudioSchedulingCategory.Equals("High", StringComparison.OrdinalIgnoreCase);
        }

        private void RunAutoConfigureAll()
        {
            string summary = _periphService.ApplyAllRecommendedCS2();
            LoadAllCurrentSettings();
            _onLog("[Peripherals Auto-Config] Выполнена автонастройка периферии, экрана и звука по рекомендациям CS2.");
            MessageBox.Show(
                "Автонастройка всех параметров завершена по рекомендациям CS2:\n\n" + summary,
                "Автонастройка CS2 CompReady",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private List<DetectedDeviceInfo> GetFilteredDevices()
        {
            int filterIdx = _cmbDriverFilter.SelectedIndex;
            return _devices.Where(d => filterIdx switch
            {
                1 => d.Category == "Мышь / Клавиатура" || d.Category == "Без драйвера",
                2 => d.Category == "Монитор" || d.Category == "Видеокарта" || d.Category == "Без драйвера",
                3 => d.Category == "Звук" || d.Category == "Без драйвера",
                _ => d.Category is "Мышь / Клавиатура" or "Монитор" or "Звук" or "Видеокарта" or "Без драйвера"
            }).ToList();
        }

        private void RenderDriverList()
        {
            var filtered = GetFilteredDevices();
            _lstDrivers.Items.Clear();

            foreach (var d in filtered)
            {
                string mark = d.NeedsAttention ? "[!]" : "[✓]";
                string extra = string.IsNullOrWhiteSpace(d.SuggestedWingetId) ? "" : $" | Фирменное ПО: {d.SuggestedWingetId}";
                _lstDrivers.Items.Add(new ListBoxItem
                {
                    Tag = d,
                    Foreground = d.NeedsAttention
                        ? new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71))
                        : new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                    Content = $"{d.DeviceIcon} {mark} [{d.Category}] {d.DeviceName} | Версия: {d.DriverVersion} ({d.DriverDate}) | {d.HardwareId} | {d.StatusLabel}{extra}"
                });
            }

            int attention = filtered.Count(d => d.NeedsAttention);
            _txtDriverStatus.Text = $"Показано устройств: {filtered.Count} | Требуют внимания/обновления: {attention}";
        }

        private async Task RescanDriversAsync()
        {
            _txtDriverStatus.Text = "Пересканирование PnP-устройств (Мышь, Клавиатура, Монитор, Наушники)...";
            _devices = await _driverService.ScanAllDevicesAsync();
            RenderDriverList();
            LoadAllCurrentSettings();
            await _onRefreshMain();
        }

        private void OpenVendorSiteForSelected()
        {
            var filtered = GetFilteredDevices();
            DetectedDeviceInfo? dev = null;
            if (_lstDrivers.SelectedItem is ListBoxItem item && item.Tag is DetectedDeviceInfo info)
                dev = info;
            else
                dev = filtered.FirstOrDefault(d => d.NeedsAttention) ?? filtered.FirstOrDefault();

            if (dev == null)
            {
                MessageBox.Show("Устройство не найдено.", "Ссылка на драйвер", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string url = string.IsNullOrWhiteSpace(dev.VendorDownloadUrl) ? dev.CatalogSearchUrl : dev.VendorDownloadUrl;
            OpenExternal(url);
            _onLog($"[Peripherals Drivers] Открыта страница скачивания драйвера для {dev.DeviceName}: {url}");
        }

        private void OpenCatalogForSelected()
        {
            var filtered = GetFilteredDevices();
            DetectedDeviceInfo? dev = null;
            if (_lstDrivers.SelectedItem is ListBoxItem item && item.Tag is DetectedDeviceInfo info)
                dev = info;
            else
                dev = filtered.FirstOrDefault(d => d.NeedsAttention) ?? filtered.FirstOrDefault();

            if (dev == null)
            {
                MessageBox.Show("Устройство не найдено.", "Microsoft Update Catalog", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            OpenExternal(dev.CatalogSearchUrl);
            _onLog($"[Peripherals Drivers] Открыт Microsoft Update Catalog для {dev.DeviceName} ({dev.HardwareId}).");
        }

        private async Task UpdateAllPeripheralDriversAsync()
        {
            _btnUpdateAllDrivers.IsEnabled = false;
            _prgDrivers.Visibility = Visibility.Visible;
            _prgDrivers.IsIndeterminate = true;
            _txtDriverStatus.Text = "Шаг 1/3: Опрос Microsoft.Update.Session для мыши, клавиатуры, монитора, наушников и GPU...";

            var status = await _driverService.CheckDriversAsync();
            if (status.HasUpdates)
            {
                _prgDrivers.IsIndeterminate = false;
                int updCount = status.UpdateCount > 0 ? status.UpdateCount : status.DeviceNames.Count;
                _txtDriverStatus.Text = $"Шаг 2/3: Установка {updCount} WHQL-драйверов ({string.Join(", ", status.DeviceNames)})...";
                bool ok = await _driverService.DownloadAndInstallPendingDriversAsync(p => Dispatcher.Invoke(() => _prgDrivers.Value = p));
                _onLog(ok ? "[Peripherals Drivers] WHQL-драйверы Windows Update установлены." : "[Peripherals Drivers] Часть WHQL-пакетов требует перезагрузки.");
            }
            else
            {
                _onLog("[Peripherals Drivers] Новых WHQL-пакетов в Windows Update нет, проверяем фирменные пакеты периферии...");
            }

            var relevant = GetFilteredDevices();
            var vendorPackages = relevant
                .Where(d => !string.IsNullOrWhiteSpace(d.SuggestedWingetId))
                .Select(d => d.SuggestedWingetId!)
                .Distinct()
                .ToList();

            foreach (var pkg in vendorPackages)
            {
                _prgDrivers.IsIndeterminate = true;
                _txtDriverStatus.Text = $"Шаг 3/3: Проверка/установка фирменного драйвера/ПО {pkg} через Winget...";
                var (ok, log) = await _driverService.InstallPackageViaWingetAsync(pkg);
                _onLog($"[Winget {pkg}] {(ok ? "Готово ✓" : "См. журнал")}: {log}");
            }

            await RescanDriversAsync();
            _prgDrivers.Visibility = Visibility.Collapsed;
            _btnUpdateAllDrivers.IsEnabled = true;

            MessageBox.Show(
                "Обновление драйверов периферии, монитора и звука завершено!\n" +
                (vendorPackages.Count > 0 ? $"Проверены фирменные пакеты: {string.Join(", ", vendorPackages)}\n" : "") +
                "Если обновлялись системные/видеодрайверы — перезагрузите ПК.",
                "Драйверы периферии и экрана",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private static StackPanel CreateTabScrollPanel() => new() { Margin = new Thickness(14) };

        private static TabItem CreateStyledTab(string header, UIElement content)
        {
            return new TabItem
            {
                Header = header,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = content
                }
            };
        }

        private static Border CreateRecommendationBanner(string title, string body)
        {
            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0x21, 0x1D)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 8, 0, 10)
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99)),
                FontWeight = FontWeights.Bold,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 3)
            });
            sp.Children.Add(new TextBlock
            {
                Text = body,
                Foreground = new SolidColorBrush(Color.FromRgb(0xD1, 0xFA, 0xE5)),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            });
            border.Child = sp;
            return border;
        }

        private static TextBlock CreateInfoLabel(string text, Brush fg, bool bold)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = fg,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 2)
            };
        }

        private static Button CreateActionButton(string text, Color bg, Color fg, Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 6),
                Background = new SolidColorBrush(bg),
                Foreground = new SolidColorBrush(fg),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btn.Click += (_, _) => onClick();
            return btn;
        }

        private static void OpenExternal(string target, string? args = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(args))
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true });
            }
            catch { }
        }
    }
}
