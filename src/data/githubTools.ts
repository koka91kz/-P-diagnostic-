export type GitHubToolCategory = 'pc' | 'cs2' | 'network';

export interface GitHubToolItem {
  id: string;
  category: GitHubToolCategory;
  name: string;
  repo: string;
  url: string;
  badge: string;
  bestFor: string;
  description: string;
  command?: string;
  commandLabel?: string;
  safetyNote: string;
}

export const GITHUB_OPEN_SOURCE_TOOLS: GitHubToolItem[] = [
  // === БУСТ ПК ===
  {
    id: 'timerresolution',
    category: 'pc',
    name: 'TimerResolution (0.5 ms)',
    repo: 'valleyofdoom/TimerResolution',
    url: 'https://github.com/valleyofdoom/TimerResolution',
    badge: 'Таймер 0.5 мс',
    bestFor: 'Input Lag / 1% Low',
    description:
      'Фиксирует точный таймер Windows NtSetTimerResolution на 0.5 ms (с утилитой замера MeasureSleep) для плавного фреймтайма без статтеров.',
    command:
      'Set-ItemProperty "HKLM:\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\kernel" -Name "GlobalTimerResolutionRequests" -Value 1 -Type DWord -Force',
    commandLabel: 'Win11 Reg PS1',
    safetyNote: 'Для Windows 11 22H2+ ключ GlobalTimerResolutionRequests обязателен, без bcdedit.',
  },
  {
    id: 'nvidiaprofileinspector',
    category: 'pc',
    name: 'NVIDIA Profile Inspector',
    repo: 'Orbmu2k/nvidiaProfileInspector',
    url: 'https://github.com/Orbmu2k/nvidiaProfileInspector',
    badge: 'Драйвер NVIDIA',
    bestFor: 'Импорт .nip CS2',
    description:
      'Тонкая настройка профиля cs2.exe в драйвере NVIDIA (Low Latency, Refresh Rate Highest, High Performance) в один импорт .nip-файла.',
    command: 'winget install --id Orbmu2k.nvidiaProfileInspector --exact',
    commandLabel: 'WinGet',
    safetyNote: 'Безопасный импорт только для профиля Counter-Strike 2 (без правки чужих игр).',
  },
  {
    id: 'gointerruptpolicy',
    category: 'pc',
    name: 'GoInterruptPolicy (MSI Mode)',
    repo: 'spddl/GoInterruptPolicy',
    url: 'https://github.com/spddl/GoInterruptPolicy',
    badge: 'MSI Mode & IRQ',
    bestFor: 'Убрать статтеры',
    description:
      'Показывает и переводит прерывания видеокарты и сетевой карты в режим Message Signaled Interrupts (MSI) без перегрузки CPU0.',
    command:
      'Get-CimInstance Win32_VideoController | Select Name,PNPDeviceID; Get-NetAdapter -Physical | Select Name,InterfaceDescription,PnpDeviceID',
    commandLabel: 'Check PCI',
    safetyNote: 'Переключайте MSI Mode только для GPU и сетевой карты, не трогайте SATA/USB.',
  },
  {
    id: 'optimizer',
    category: 'pc',
    name: 'Hellzerg Optimizer',
    repo: 'hellzerg/optimizer',
    url: 'https://github.com/hellzerg/optimizer',
    badge: 'Анти-Блоат',
    bestFor: 'Слабый ПК (i5)',
    description:
      'Открытая утилита отключения телеметрии, рекламы в поиске Bing, фоновых виджетов и Copilot — освобождает ОЗУ и CPU для CS2.',
    command:
      'Start-Process "https://github.com/hellzerg/optimizer/releases/latest"',
    commandLabel: 'Релизы GH',
    safetyNote: 'Используйте только безопасные обратимые пункты (Телеметрия, Поиск, Приложения).',
  },
  {
    id: 'fancontrol',
    category: 'pc',
    name: 'FanControl',
    repo: 'Rem0o/FanControl.Releases',
    url: 'https://github.com/Rem0o/FanControl.Releases',
    badge: 'Охлаждение',
    bestFor: 'Защита от троттлинга',
    description:
      'Гибкие кривые оборотов корпусных вентиляторов, CPU и GPU — снижает нагрев и сбросы частот в долгих катках.',
    command: 'winget install --id Rem0o.FanControl --exact',
    commandLabel: 'WinGet',
    safetyNote: 'Не замедляет вентиляторы ниже порога безопасности; легко закрывается из трея.',
  },
  {
    id: 'winutil',
    category: 'pc',
    name: 'Chris Titus Tech WinUtil',
    repo: 'ChrisTitusTech/winutil',
    url: 'https://github.com/ChrisTitusTech/winutil',
    badge: 'Windows 10/11',
    bestFor: 'Для любого ПК',
    description:
      'Популярная открытая утилита для безопасной настройки Windows, отключения телеметрии и установки программ через WinGet.',
    command: 'irm "https://christitus.com/win" | iex',
    commandLabel: 'Копировать PS1',
    safetyNote: 'Используйте профиль Desktop/Standard и создайте точку восстановления.',
  },
  {
    id: 'cpusetsetter',
    category: 'pc',
    name: 'CPUSetSetter',
    repo: 'SimonvBez/CPUSetSetter',
    url: 'https://github.com/SimonvBez/CPUSetSetter',
    badge: 'P-ядра / X3D',
    bestFor: 'Мощный ПК (i9 KF)',
    description:
      'Направляет cs2.exe только на быстрые производительные ядра (P-cores), убирая скачки потоков на энергоэффективные E-cores.',
    safetyNote: 'VAC-безопасен: не лезет в файлы игры, работает средствами Windows API.',
  },
  {
    id: 'sophiapp',
    category: 'pc',
    name: 'SophiApp',
    repo: 'farag2/SophiApp',
    url: 'https://github.com/farag2/SophiApp',
    badge: 'GUI Твикер',
    bestFor: 'Слабый и средний ПК',
    description:
      'Наглядная программа с открытым кодом для тонкой очистки фоновых служб, Game Mode и уведомлений Windows без поломки системы.',
    command: 'winget install --id TeamSophia.SophiApp --exact',
    commandLabel: 'WinGet',
    safetyNote: 'Каждая настройка объясняется на русском языке и легко откатывается.',
  },
  {
    id: 'lhm',
    category: 'pc',
    name: 'LibreHardwareMonitor',
    repo: 'LibreHardwareMonitor/LibreHardwareMonitor',
    url: 'https://github.com/LibreHardwareMonitor/LibreHardwareMonitor',
    badge: 'Температуры',
    bestFor: 'Контроль перегрева',
    description:
      'Точный мониторинг температур процессора, видеокарты, NVMe SSD и частот в реальном времени (помогает ловить троттлинг и вылеты).',
    command: 'winget install --id LibreHardwareMonitor.LibreHardwareMonitor --exact',
    commandLabel: 'WinGet',
    safetyNote: 'Полностью бесплатный open-source аналог дорогих утилит мониторинга.',
  },
  {
    id: 'pcoh',
    category: 'pc',
    name: 'PC Optimization Hub',
    repo: 'BoringBoredom/PC-Optimization-Hub',
    url: 'https://github.com/BoringBoredom/PC-Optimization-Hub',
    badge: 'Гайд + MSI Mode',
    bestFor: 'Снижение статтеров',
    description:
      'Проверенная база знаний с GitHub по снижению DPC-задержек, настройке MSI Mode для GPU и устранению фризов в шутерах.',
    safetyNote: 'Справочник и обратимые методы без рискованных «игровых сборок» Windows.',
  },

  // === БУСТ CS2 ===
  {
    id: 'pinpal_autoexec',
    category: 'cs2',
    name: 'PINPAL CS2-Autoexec',
    repo: 'PINPAL/CS2-Autoexec',
    url: 'https://github.com/PINPAL/CS2-Autoexec',
    badge: 'Autoexec + Prac',
    bestFor: 'Бинды и раскидки',
    description:
      'Классический соревновательный autoexec для Source 2 + конфиг тренировки гранат prac.cfg (sv_rethrow_last_grenade, бескон. смоки).',
    safetyNote: 'Клатч-бинд, prac.cfg и про-алиасы уже встроены в редактор раздела «Буст CS2».',
  },
  {
    id: 'vektor_autoexec',
    category: 'cs2',
    name: 'Vektor010 cs2-autoexec',
    repo: 'Vektor010/cs2-autoexec',
    url: 'https://github.com/Vektor010/cs2-autoexec',
    badge: 'Звук и радар',
    bestFor: 'Source 2 чистый конфиг',
    description:
      'Современный CS2-конфиг без мёртвых команд CS:GO: быстрый отклик звука snd_mixahead 0.025, зум радара и чистый HUD.',
    safetyNote: 'Содержит только актуальные CVar-команды движка Source 2.',
  },
  {
    id: 'ndunnett_config',
    category: 'cs2',
    name: 'ndunnett cs2-config',
    repo: 'ndunnett/cs2-config',
    url: 'https://github.com/ndunnett/cs2-config',
    badge: 'Алиасы CS2',
    bestFor: 'Смена рук / разминка',
    description:
      'Удобные алиасы для смены рук (switchhands), мгновенной очистки деколей на разминке и точного масштабирования радара.',
    safetyNote: 'Безопасно для VAC и FACEIT: без автоматизации стрельбы и Snap Tap.',
  },
  {
    id: 'capframex',
    category: 'cs2',
    name: 'CapFrameX',
    repo: 'CXWorld/CapFrameX',
    url: 'https://github.com/CXWorld/CapFrameX',
    badge: '0.1% Low / FPS',
    bestFor: 'Анализ статтеров',
    description:
      'Точный захват фреймтайма, 1% и 0.1% Low FPS на базе PresentMon. Выгруженный CSV можно сразу сравнить «До / После» у нас в BoostLab!',
    command: 'winget install --id CXWorld.CapFrameX --exact',
    commandLabel: 'WinGet',
    safetyNote: 'Не забудьте отключать оверлей RTSS/CapFrameX перед запуском FACEIT AC.',
  },
  {
    id: 'presentmon',
    category: 'cs2',
    name: 'Intel PresentMon',
    repo: 'GameTechDev/PresentMon',
    url: 'https://github.com/GameTechDev/PresentMon',
    badge: '1% Low / FPS',
    bestFor: 'Честный замер FPS',
    description:
      'Профессиональный инструмент замера среднего FPS, 1% Low и времени кадра (frametime), чтобы видеть реальный результат настроек CS2.',
    command: 'winget install --id Intel.PresentMon --exact',
    commandLabel: 'WinGet',
    safetyNote: 'Официальный проект Intel с открытым исходным кодом.',
  },

  // === БУСТ СЕТИ ===
  {
    id: 'zapret',
    category: 'network',
    name: 'zapret (DPI Bypass)',
    repo: 'bol-van/zapret',
    url: 'https://github.com/bol-van/zapret',
    badge: 'DPI / Discord / SDR',
    bestFor: 'Стабильный маршрут',
    description:
      'Открытый инструмент локального обхода DPI-фильтрации провайдера без VPN — помогает при блокировке голосового Discord и обрывах Steam/SDR.',
    command: 'Start-Process "https://github.com/bol-van/zapret/releases/latest"',
    commandLabel: 'Релизы GH',
    safetyNote: 'Не меняет IP и не добавляет VPN-пингов; используйте официальный репозиторий bol-van.',
  },
  {
    id: 'goodbyedpi',
    category: 'network',
    name: 'GoodbyeDPI',
    repo: 'ValdikSS/GoodbyeDPI',
    url: 'https://github.com/ValdikSS/GoodbyeDPI',
    badge: 'Anti-DPI Lite',
    bestFor: 'Лёгкий фикс DPI',
    description:
      'Лёгкий драйверный фильтр пакетов против DPI-замедлений провайдера без туннелей и потери пропускной способности канала.',
    command: 'Start-Process "https://github.com/ValdikSS/GoodbyeDPI/releases/latest"',
    commandLabel: 'Релизы GH',
    safetyNote: 'На время игры на FACEIT рекомендуется проверять отсутствие конфликта WinDivert.',
  },
  {
    id: 'tcp_optimizer',
    category: 'network',
    name: 'MTU & TCP-Optimizer (Built-in)',
    repo: 'BoostLab / Windows Netsh & TCP',
    url: 'https://learn.microsoft.com/windows-server/networking/technologies/network-subsystem/net-sub-performance-tuning',
    badge: 'MTU + EEE + Nagle',
    bestFor: 'Без фрагментации',
    description:
      'Автоподбор чистого MTU (1500/1492/1480 без фрагментации), отключение *EEE/GreenEthernet и TCPNoDelay=1 строго на активном шлюзе.',
    command:
      'netsh interface ipv4 show subinterfaces; Get-NetAdapterAdvancedProperty | Where-Object { $_.RegistryKeyword -match "EEE|Green" }',
    commandLabel: 'Check MTU/EEE',
    safetyNote: 'Встроен одной кнопкой в раздел «Буст Сети» — не ломает маршруты Steam SDR.',
  },
];
