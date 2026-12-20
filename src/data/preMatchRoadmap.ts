import { SidebarNavKey } from '../components/Sidebar';

export type RoadmapStepStatus = 'pending' | 'done' | 'skipped';

export interface PreMatchStepDefinition {
  number: number;
  id: string;
  phase: string;
  priorityLabel: string;
  title: string;
  whyNeeded: string;
  whatToDo: string;
  actionButtonText: string;
  actionKey: string;
  targetNav: SidebarNavKey;
  targetNavLabel: string;
}

export interface PreMatchLiveContext {
  restorePointDone: boolean;
  hardwareScanned: boolean;
  faceitReady: boolean;
  powerProfileApplied: boolean;
  driversChecked: boolean;
  autoBoostAndAntiLagOn: boolean;
  gameDvrOff: boolean;
  steamDiscordDeprioritized: boolean;
  pingAndDnsDone: boolean;
  networkTweaksApplied: boolean;
  mouseAccelOff: boolean;
  autoexecSaved: boolean;
  steamLaunchApplied: boolean;
  preMatchCleaned: boolean;
}

export const PRE_MATCH_STEPS: PreMatchStepDefinition[] = [
  {
    number: 1,
    id: 'restore_backup',
    phase: 'Этап 1 · Безопасность',
    priorityLabel: 'Обязательно',
    title: 'Создать точку восстановления Windows и бэкап реестра',
    whyNeeded:
      'Защищает систему перед любыми настройками: при желании вы сможете вернуть все параметры Windows обратно в один клик.',
    whatToDo:
      'Нажмите «Создать точку восстановления» — программа сохранит снимок Windows и бэкап реестра.',
    actionButtonText: 'Создать точку восстановления',
    actionKey: 'create_restore',
    targetNav: 'pc',
    targetNavLabel: '4. Оптимизация ПК',
  },
  {
    number: 2,
    id: 'hardware_wmi_check',
    phase: 'Этап 1 · Диагностика',
    priorityLabel: 'Обязательно',
    title: 'Проверить железо, температуры, Dual Channel ОЗУ и кабель GPU',
    whyNeeded:
      'Показывает реальные характеристики, температуры CPU/GPU, режим памяти и предупредит, если монитор подключён ко встроенной графике.',
    whatToDo:
      'Нажмите «Запустить ИИ-Анализ» или загрузите WMI-отчёт — система автоматически выявит слабые места.',
    actionButtonText: 'Запустить ИИ-Анализ ПК',
    actionKey: 'open_ai_audit',
    targetNav: 'pc',
    targetNavLabel: '4. Оптимизация ПК',
  },
  {
    number: 3,
    id: 'faceit_bios_xmp',
    phase: 'Этап 1 · BIOS и Античит',
    priorityLabel: 'Для FACEIT и +FPS',
    title: 'Проверить готовность к FACEIT (Secure Boot, TPM 2.0) и XMP/EXPO',
    whyNeeded:
      'Без Secure Boot и TPM 2.0 не запустится античит FACEIT, а без XMP/EXPO в BIOS память работает медленнее и крадёт до 20% FPS.',
    whatToDo:
      'Откройте «Буст CS2 и FACEIT» / гайд BIOS, проверьте зелёные индикаторы и отметьте шаг после проверки.',
    actionButtonText: 'Открыть проверку FACEIT и BIOS',
    actionKey: 'open_faceit_bios',
    targetNav: 'game_cs2',
    targetNavLabel: '🎮 Игры и CS2 Hub',
  },
  {
    number: 4,
    id: 'power_profile_vf',
    phase: 'Этап 2 · Система и питание',
    priorityLabel: 'Обязательно',
    title: 'Включить профиль «Киберспорт» и применить кривую V/F',
    whyNeeded:
      'Активирует схему максимальной производительности и стабилизирует частоты, убирая просадки 1% Low FPS в перестрелках.',
    whatToDo:
      'Нажмите «Применить профиль и V/F» — параметры питания и частот применяются одним действием.',
    actionButtonText: 'Применить профиль и V/F',
    actionKey: 'apply_power_vf',
    targetNav: 'overview',
    targetNavLabel: 'Обзор BoostLab',
  },
  {
    number: 5,
    id: 'drivers_check',
    phase: 'Этап 2 · Драйверы',
    priorityLabel: 'Рекомендуется',
    title: 'Проверить драйверы видеокарты (GPU), чипсета и сети',
    whyNeeded:
      'Устаревший драйвер видеокарты или LAN-адаптера — частая причина вылетов, микрофризов и высокого отклика кадров.',
    whatToDo:
      'Откройте раздел «4. Оптимизация ПК» → Центр драйверов и убедитесь, что критических обновлений нет.',
    actionButtonText: 'Проверить драйверы',
    actionKey: 'open_drivers_center',
    targetNav: 'pc',
    targetNavLabel: '4. Оптимизация ПК',
  },
  {
    number: 6,
    id: 'autoboost_antilag',
    phase: 'Этап 2 · Защита матча',
    priorityLabel: 'Обязательно',
    title: 'Включить Авто-буст игр и Anti-Lag Guard (пауза Windows Update)',
    whyNeeded:
      'При запуске CS2 службы Windows Update (wuauserv/BITS) ставятся на паузу, чтобы закачка обновлений не дала лаги посреди раунда.',
    whatToDo:
      'Нажмите «Включить Авто-буст и Anti-Lag» — оба защитных переключателя активируются сразу.',
    actionButtonText: 'Включить Авто-буст и Anti-Lag',
    actionKey: 'enable_autoboost_antilag',
    targetNav: 'game_cs2',
    targetNavLabel: '🎮 Игры и CS2 Hub',
  },
  {
    number: 7,
    id: 'disable_gamedvr',
    phase: 'Этап 2 · Задержка кадра',
    priorityLabel: 'Обязательно',
    title: 'Отключить GameDVR и фоновую запись Xbox Game Bar',
    whyNeeded:
      'Скрытая запись видео в Windows постоянно нагружает видеокарту и добавляет инпут-лаг при стрельбе.',
    whatToDo:
      'Нажмите «Отключить GameDVR» — в реестре пропишется GameDVR_Enabled = 0.',
    actionButtonText: 'Отключить GameDVR',
    actionKey: 'disable_gamedvr',
    targetNav: 'game_cs2',
    targetNavLabel: '🎮 Игры и CS2 Hub',
  },
  {
    number: 8,
    id: 'steam_discord_priority',
    phase: 'Этап 2 · Приоритет ЦП',
    priorityLabel: 'Рекомендуется',
    title: 'Снизить приоритет фоновых процессов Steam и Discord',
    whyNeeded:
      'Браузерные вкладки SteamWebHelper и Discord не будут отбирать ядра CPU у игры в дымах и активных раундах.',
    whatToDo:
      'Нажмите «Понизить нагрузку Steam/Discord» — голос продолжит работать, но игра получит главный приоритет.',
    actionButtonText: 'Приоритет игре над Steam/Discord',
    actionKey: 'apply_steam_discord_priority',
    targetNav: 'game_cs2',
    targetNavLabel: '🎮 Игры и CS2 Hub',
  },
  {
    number: 9,
    id: 'ping_before_dns',
    phase: 'Этап 3 · Сеть и пинг',
    priorityLabel: 'Обязательно',
    title: 'Замерить пинг «ДО» и очистить кэш DNS',
    whyNeeded:
      'Фиксирует реальный пинг и джиттер до серверов и очищает устаревшие записи DNS без принудительной смены провайдера DNS.',
    whatToDo:
      'Нажмите «Замерить пинг и очистить кэш DNS» — программа измерит маршрут, сохраняя ваш стабильный DNS (1.1.1.1 можно выбрать отдельно при желании).',
    actionButtonText: 'Замер пинга + Flush DNS',
    actionKey: 'measure_and_dns',
    targetNav: 'network',
    targetNavLabel: '3. Буст сети и пинга',
  },
  {
    number: 10,
    id: 'network_tweaks_after',
    phase: 'Этап 3 · Сеть и пинг',
    priorityLabel: 'Обязательно',
    title: 'Применить сетевые твики (TCPNoDelay, сон NIC Off, защита Premier SDR)',
    whyNeeded:
      'Убирает склейку пакетов алгоритма Нейгла, не даёт сетевой карте засыпать и удаляет конфликтный DSCP 46 от скачков пинга 1000 мс в Premier.',
    whatToDo:
      'Нажмите «Применить сеть + замер ПОСЛЕ» — изменения обратимы и не ломают сеть.',
    actionButtonText: 'Применить сеть и замер ПОСЛЕ',
    actionKey: 'apply_network_tweaks',
    targetNav: 'network',
    targetNavLabel: '3. Буст сети и пинга',
  },
  {
    number: 11,
    id: 'mouse_1to1_hz',
    phase: 'Этап 4 · Девайсы и аим',
    priorityLabel: 'Обязательно',
    title: 'Отключить акселерацию мыши Windows (Raw Input 1:1)',
    whyNeeded:
      'Отключает «повышенную точность указателя», чтобы прицел двигался строго 1:1 на любой скорости движения.',
    whatToDo:
      'Нажмите «Отключить акселерацию 1:1» (при желании проверьте частоту опроса мыши Hz в разделе 4).',
    actionButtonText: 'Отключить акселерацию (1:1)',
    actionKey: 'disable_mouse_accel',
    targetNav: 'pc',
    targetNavLabel: '4. Оптимизация ПК',
  },
  {
    number: 12,
    id: 'cs2_best_config',
    phase: 'Этап 4 · Конфиг CS2',
    priorityLabel: 'Обязательно',
    title: 'Подобрать лучший autoexec.cfg и графику CS2 под ваше железо',
    whyNeeded:
      'Собирает оптимальные соревновательные настройки и команды autoexec.cfg под ваш CPU, GPU и герцовку экрана.',
    whatToDo:
      'Откройте конструктор конфига, выберите пресет под свой ПК (или ПРО-игрока) и сохраните его.',
    actionButtonText: 'Собрать лучший конфиг CS2',
    actionKey: 'open_best_autoexec',
    targetNav: 'game_cs2',
    targetNavLabel: '🎮 Игры и CS2 Hub',
  },
  {
    number: 13,
    id: 'steam_launch_options',
    phase: 'Этап 4 · Конфиг CS2',
    priorityLabel: 'Рекомендуется',
    title: 'Применить безопасные параметры запуска Steam (-console -nojoy +exec autoexec.cfg)',
    whyNeeded:
      'Гарантирует автоматический запуск autoexec.cfg при старте игры без вредных флагов вроде -high.',
    whatToDo:
      'Скопируйте или запишите сгенерированные параметры в разделе «2. Буст CS2 и FACEIT».',
    actionButtonText: 'Открыть параметры запуска Steam',
    actionKey: 'open_steam_launch',
    targetNav: 'game_cs2',
    targetNavLabel: '🎮 Игры и CS2 Hub',
  },
  {
    number: 14,
    id: 'prematch_clean_launch',
    phase: 'Этап 5 · Старт матча',
    priorityLabel: 'Перед каждым матчем',
    title: 'Выполнить «Чистый старт» (ОЗУ + %TEMP% + DNS) и запустить CS2',
    whyNeeded:
      'Освобождает Standby RAM и временные файлы перед поиском матча, сохраняя кэш шейдеров GPU от фризов.',
    whatToDo:
      'Нажмите «Чистый старт перед матчем», затем запускайте CS2!',
    actionButtonText: 'Выполнить «Чистый старт»',
    actionKey: 'run_prematch_clean',
    targetNav: 'pc',
    targetNavLabel: '4. Оптимизация ПК',
  },
];

export function isRoadmapStepAutoDone(
  stepId: string,
  ctx: PreMatchLiveContext
): boolean {
  switch (stepId) {
    case 'restore_backup':
      return ctx.restorePointDone;
    case 'hardware_wmi_check':
      return ctx.hardwareScanned;
    case 'faceit_bios_xmp':
      return ctx.faceitReady;
    case 'power_profile_vf':
      return ctx.powerProfileApplied;
    case 'drivers_check':
      return ctx.driversChecked;
    case 'autoboost_antilag':
      return ctx.autoBoostAndAntiLagOn;
    case 'disable_gamedvr':
      return ctx.gameDvrOff;
    case 'steam_discord_priority':
      return ctx.steamDiscordDeprioritized;
    case 'ping_before_dns':
      return ctx.pingAndDnsDone;
    case 'network_tweaks_after':
      return ctx.networkTweaksApplied;
    case 'mouse_1to1_hz':
      return ctx.mouseAccelOff;
    case 'cs2_best_config':
      return ctx.autoexecSaved;
    case 'steam_launch_options':
      return ctx.steamLaunchApplied;
    case 'prematch_clean_launch':
      return ctx.preMatchCleaned;
    default:
      return false;
  }
}

export function evaluateRoadmapStatus(
  step: PreMatchStepDefinition,
  manualDoneIds: string[],
  skippedIds: string[],
  ctx: PreMatchLiveContext
): RoadmapStepStatus {
  if (manualDoneIds.includes(step.id) || isRoadmapStepAutoDone(step.id, ctx)) {
    return 'done';
  }
  if (skippedIds.includes(step.id)) {
    return 'skipped';
  }
  return 'pending';
}
