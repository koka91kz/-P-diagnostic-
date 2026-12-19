export interface GitHubToolItem {
  id: string;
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
  {
    id: 'winutil',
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
    id: 'presentmon',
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
  {
    id: 'pcoh',
    name: 'PC Optimization Hub',
    repo: 'BoringBoredom/PC-Optimization-Hub',
    url: 'https://github.com/BoringBoredom/PC-Optimization-Hub',
    badge: 'Гайд + MSI Mode',
    bestFor: 'Снижение статтеров',
    description:
      'Проверенная база знаний с GitHub по снижению DPC-задержек, настройке MSI Mode для GPU и устранению фризов в шутерах.',
    safetyNote: 'Справочник и обратимые методы без рискованных «игровых сборок» Windows.',
  },
];
