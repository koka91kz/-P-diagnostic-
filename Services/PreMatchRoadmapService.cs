using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public enum RoadmapStepStatus
    {
        Pending,
        Done,
        Skipped
    }

    public sealed class PreMatchStepDefinition
    {
        public int Number { get; init; }
        public string Id { get; init; } = "";
        public string Phase { get; init; } = "";
        public string PriorityLabel { get; init; } = "";
        public string Title { get; init; } = "";
        public string WhyNeeded { get; init; } = "";
        public string WhatToDo { get; init; } = "";
        public string ActionButtonText { get; init; } = "";
        public string ActionKey { get; init; } = "";
        public int TargetSection { get; init; } // 0=Hub, 1=Games, 2=Cs2, 3=Network, 4=Pc
        public string TargetSectionName { get; init; } = "";
    }

    public sealed class PreMatchLiveContext
    {
        public bool RestorePointOrBackupDone { get; init; }
        public bool HardwareScanned { get; init; }
        public bool FaceitReady { get; init; }
        public bool PowerProfileApplied { get; init; }
        public bool DriversChecked { get; init; }
        public bool AutoBoostAndAntiLagOn { get; init; }
        public bool GameDvrOff { get; init; }
        public bool SteamDiscordDeprioritized { get; init; }
        public bool PingBeforeAndDnsDone { get; init; }
        public bool NetworkTweaksApplied { get; init; }
        public bool MouseAccelOff { get; init; }
        public bool AutoexecSaved { get; init; }
        public bool SteamLaunchApplied { get; init; }
        public bool PreMatchCleaned { get; init; }
    }

    public sealed class PreMatchRoadmapStore
    {
        public List<string> ManualDoneIds { get; set; } = new();
        public List<string> SkippedIds { get; set; } = new();
    }

    public sealed class PreMatchRoadmapService
    {
        private static readonly string StorePath = Path.Combine(AppInstallService.InstallDir, "prematch_roadmap.json");

        public static IReadOnlyList<PreMatchStepDefinition> Steps { get; } = new List<PreMatchStepDefinition>
        {
            new()
            {
                Number = 1,
                Id = "restore_backup",
                Phase = "Этап 1 · Безопасность",
                PriorityLabel = "Обязательно",
                Title = "Создать точку восстановления Windows и бэкап реестра",
                WhyNeeded = "Защищает систему перед любыми настройками: при желании вы сможете вернуть все параметры Windows обратно в один клик.",
                WhatToDo = "Нажмите «Создать точку восстановления» — программа сама сохранит снимок Windows и экспорт реестра в C:\\CS2CompReady\\Backups.",
                ActionButtonText = "🛡 Создать точку восстановления",
                ActionKey = "create_restore",
                TargetSection = 4,
                TargetSectionName = "4. Оптимизация ПК"
            },
            new()
            {
                Number = 2,
                Id = "hardware_wmi_check",
                Phase = "Этап 1 · Диагностика",
                PriorityLabel = "Обязательно",
                Title = "Проверить железо, температуры, Dual Channel ОЗУ и кабель GPU",
                WhyNeeded = "Сразу показывает, нет ли перегрева CPU/GPU, работает ли память в двухканальном режиме и подключён ли монитор к видеокарте.",
                WhatToDo = "Нажмите «Проверить ПК и ИИ-Анализ» — программа прочитает WMI-датчики и выделит слабые места именно вашего компьютера.",
                ActionButtonText = "⚡ Запустить ИИ-Анализ ПК и BIOS",
                ActionKey = "open_ai_audit",
                TargetSection = 4,
                TargetSectionName = "4. Оптимизация ПК"
            },
            new()
            {
                Number = 3,
                Id = "faceit_bios_xmp",
                Phase = "Этап 1 · BIOS и Античит",
                PriorityLabel = "Для FACEIT и +FPS",
                Title = "Проверить готовность к FACEIT (Secure Boot, TPM 2.0) и XMP/EXPO",
                WhyNeeded = "Без Secure Boot и TPM 2.0 не запустится античит FACEIT, а без XMP/EXPO в BIOS оперативная память работает медленнее и крадёт 10–20% FPS.",
                WhatToDo = "Нажмите «Открыть гайд BIOS»: проверьте зелёные статусы FACEIT и при необходимости включите XMP/DOCP в BIOS (или отметьте шаг готовым).",
                ActionButtonText = "💻 Открыть гайд BIOS и FACEIT",
                ActionKey = "open_bios_guide",
                TargetSection = 2,
                TargetSectionName = "2. Буст CS2 и FACEIT"
            },
            new()
            {
                Number = 4,
                Id = "power_profile_vf",
                Phase = "Этап 2 · Система и питание",
                PriorityLabel = "Обязательно",
                Title = "Включить профиль «Киберспорт» и максимальную производительность CPU",
                WhyNeeded = "Снимает парковку ядер CPU (Core Unpark) и держит стабильную частоту без сбросов, убирая просадки 1% Low FPS в перестрелках.",
                WhatToDo = "Нажмите «Применить профиль Киберспорт» — включится схема максимальной производительности (или безопасный режим для ноутбука).",
                ActionButtonText = "⚡ Применить профиль и питание",
                ActionKey = "apply_power_vf",
                TargetSection = 0,
                TargetSectionName = "Обзор BoostLab"
            },
            new()
            {
                Number = 5,
                Id = "drivers_check",
                Phase = "Этап 2 · Драйверы",
                PriorityLabel = "Рекомендуется",
                Title = "Проверить драйверы видеокарты (GPU), чипсета и сети",
                WhyNeeded = "Устаревший драйвер видеокарты или LAN-адаптера — частая причина вылетов, микрофризов и высокого отклика кадров.",
                WhatToDo = "Нажмите «Открыть центр девайсов и драйверов» — убедитесь, что GPU и сеть без предупреждений, при необходимости установите WHQL.",
                ActionButtonText = "🎛 Проверить девайсы и драйверы",
                ActionKey = "open_drivers_center",
                TargetSection = 4,
                TargetSectionName = "4. Оптимизация ПК"
            },
            new()
            {
                Number = 6,
                Id = "autoboost_antilag",
                Phase = "Этап 2 · Защита матча",
                PriorityLabel = "Обязательно",
                Title = "Включить Авто-буст игр и Anti-Lag Guard (пауза Windows Update)",
                WhyNeeded = "Когда вы запускаете CS2, BoostLab ставит службы обновления Windows (wuauserv/BITS) на паузу, чтобы закачка не вызвала скачки пинга посреди раунда.",
                WhatToDo = "Нажмите «Включить Авто-буст + Anti-Lag Guard» — оба защитных переключателя активируются автоматически.",
                ActionButtonText = "🎮 Включить Авто-буст и Anti-Lag",
                ActionKey = "enable_autoboost_antilag",
                TargetSection = 1,
                TargetSectionName = "1. Буст всех игр"
            },
            new()
            {
                Number = 7,
                Id = "disable_gamedvr",
                Phase = "Этап 2 · Задержка кадра",
                PriorityLabel = "Обязательно",
                Title = "Отключить GameDVR и фоновую запись Xbox Game Bar",
                WhyNeeded = "Скрытая запись видео в Windows постоянно нагружает кодировщик видеокарты и добавляет заметный инпут-лаг.",
                WhatToDo = "Нажмите «Отключить GameDVR» — в реестре пропишется GameDVR_Enabled = 0 (отключает только фоновый захват).",
                ActionButtonText = "🚫 Отключить GameDVR",
                ActionKey = "disable_gamedvr",
                TargetSection = 1,
                TargetSectionName = "1. Буст всех игр"
            },
            new()
            {
                Number = 8,
                Id = "steam_discord_priority",
                Phase = "Этап 2 · Приоритет ЦП",
                PriorityLabel = "Рекомендуется",
                Title = "Снизить приоритет фоновых процессов Steam и Discord",
                WhyNeeded = "Браузерные вкладки SteamWebHelper и Discord не будут отбирать ядра процессора у игры во время дымов и стрельбы.",
                WhatToDo = "Нажмите «Понизить нагрузку Steam/Discord» — голосовой чат продолжит работать, но игра получит главный приоритет.",
                ActionButtonText = "🎧 Приоритет игре над Steam/Discord",
                ActionKey = "apply_steam_discord_priority",
                TargetSection = 1,
                TargetSectionName = "1. Буст всех игр"
            },
            new()
            {
                Number = 9,
                Id = "ping_before_dns",
                Phase = "Этап 3 · Сеть и пинг",
                PriorityLabel = "Обязательно",
                Title = "Сделать замер пинга «ДО» и проверить DNS (без принудительной смены)",
                WhyNeeded = "Фиксирует исходный пинг и джиттер. Если ваш провайдер замедляет или фильтрует сторонний DNS, автоматический DHCP сохранит быстрый запуск Steam.",
                WhatToDo = "Нажмите «Замерить пинг и очистить кэш DNS» — при необходимости вы сами выберете Cloudflare или Google DNS в разделе сети.",
                ActionButtonText = "🌐 Замер пинга + сброс кэша DNS",
                ActionKey = "measure_and_dns",
                TargetSection = 3,
                TargetSectionName = "3. Буст сети и пинга"
            },
            new()
            {
                Number = 10,
                Id = "network_tweaks_after",
                Phase = "Этап 3 · Сеть и пинг",
                PriorityLabel = "Обязательно",
                Title = "Применить сетевые твики (TCPNoDelay, сон NIC Off, защита Premier SDR)",
                WhyNeeded = "Убирает задержку склейки пакетов Нейгла, не даёт сетевой карте засыпать и очищает конфликтный DSCP 46 от скачков пинга 1000 мс в Premier.",
                WhatToDo = "Нажмите «Применить сетевые твики и замер ПОСЛЕ» — изменения безопасны (без сброса Winsock).",
                ActionButtonText = "⚡ Применить сеть + замер ПОСЛЕ",
                ActionKey = "apply_network_tweaks",
                TargetSection = 3,
                TargetSectionName = "3. Буст сети и пинга"
            },
            new()
            {
                Number = 11,
                Id = "mouse_1to1_hz",
                Phase = "Этап 4 · Девайсы и аим",
                PriorityLabel = "Обязательно",
                Title = "Отключить акселерацию мыши Windows (Raw Input 1:1)",
                WhyNeeded = "Отключает «повышенную точность указателя», чтобы прицел двигался строго 1:1 независимо от резкости движения рукой.",
                WhatToDo = "Нажмите «Отключить акселерацию мыши 1:1» (при желании там же откройте «Тест мыши Hz» для проверки 1000+ Гц).",
                ActionButtonText = "🖱 Отключить акселерацию (1:1)",
                ActionKey = "disable_mouse_accel",
                TargetSection = 4,
                TargetSectionName = "4. Оптимизация ПК"
            },
            new()
            {
                Number = 12,
                Id = "cs2_best_config",
                Phase = "Этап 4 · Конфиг CS2",
                PriorityLabel = "Обязательно",
                Title = "Установить лучший autoexec.cfg и графику CS2 под ваше железо",
                WhyNeeded = "Подбирает оптимальные соревновательные настройки видео и autoexec.cfg именно под ваш CPU, GPU и герцовку монитора.",
                WhatToDo = "Нажмите «Собрать лучший конфиг и сохранить в CS2» — старые файлы предварительно сохранятся в бэкап.",
                ActionButtonText = "🔥 Собрать и сохранить лучший конфиг",
                ActionKey = "save_best_autoexec",
                TargetSection = 2,
                TargetSectionName = "2. Буст CS2 и FACEIT"
            },
            new()
            {
                Number = 13,
                Id = "steam_launch_options",
                Phase = "Этап 4 · Конфиг CS2",
                PriorityLabel = "Рекомендуется",
                Title = "Записать безопасные параметры запуска Steam (-console -nojoy +exec autoexec.cfg)",
                WhyNeeded = "Гарантирует автоматическую загрузку вашего autoexec.cfg при каждом запуске CS2 без старых флагов вроде -high.",
                WhatToDo = "Нажмите «Записать параметры в Steam» — параметры автоматически добавятся в конфиг Steam (localconfig.vdf).",
                ActionButtonText = "⚙ Записать параметры запуска Steam",
                ActionKey = "apply_steam_launch",
                TargetSection = 2,
                TargetSectionName = "2. Буст CS2 и FACEIT"
            },
            new()
            {
                Number = 14,
                Id = "prematch_clean_launch",
                Phase = "Этап 5 · Старт матча",
                PriorityLabel = "Перед каждым матчем",
                Title = "Выполнить «Чистый старт» (ОЗУ + %TEMP% + DNS) и запустить CS2",
                WhyNeeded = "Освобождает кэш Standby RAM перед игрой, сохраняя кэш шейдеров GPU (без долгих загрузок и фризов на первой карте).",
                WhatToDo = "Нажмите «🧹 Чистый старт перед матчем», затем жмите зелёную кнопку «▶ Запустить CS2 (В трей)» внизу окна!",
                ActionButtonText = "🧹 Чистый старт и подготовка к CS2",
                ActionKey = "run_prematch_clean",
                TargetSection = 4,
                TargetSectionName = "4. Оптимизация ПК"
            }
        };

        public PreMatchRoadmapStore LoadStore()
        {
            try
            {
                if (File.Exists(StorePath))
                {
                    var loaded = JsonSerializer.Deserialize<PreMatchRoadmapStore>(
                        File.ReadAllText(StorePath, Encoding.UTF8),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (loaded != null)
                    {
                        loaded.ManualDoneIds ??= new List<string>();
                        loaded.SkippedIds ??= new List<string>();
                        return loaded;
                    }
                }
            }
            catch { }

            return new PreMatchRoadmapStore();
        }

        public void SaveStore(PreMatchRoadmapStore store)
        {
            try
            {
                AppInstallService.EnsureDirectories();
                File.WriteAllText(
                    StorePath,
                    JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }),
                    new UTF8Encoding(false));
            }
            catch { }
        }

        public static bool IsAutoDetectedDone(string stepId, PreMatchLiveContext ctx) => stepId switch
        {
            "restore_backup" => ctx.RestorePointOrBackupDone,
            "hardware_wmi_check" => ctx.HardwareScanned,
            "faceit_bios_xmp" => ctx.FaceitReady,
            "power_profile_vf" => ctx.PowerProfileApplied,
            "drivers_check" => ctx.DriversChecked,
            "autoboost_antilag" => ctx.AutoBoostAndAntiLagOn,
            "disable_gamedvr" => ctx.GameDvrOff,
            "steam_discord_priority" => ctx.SteamDiscordDeprioritized,
            "ping_before_dns" => ctx.PingBeforeAndDnsDone,
            "network_tweaks_after" => ctx.NetworkTweaksApplied,
            "mouse_1to1_hz" => ctx.MouseAccelOff,
            "cs2_best_config" => ctx.AutoexecSaved,
            "steam_launch_options" => ctx.SteamLaunchApplied,
            "prematch_clean_launch" => ctx.PreMatchCleaned,
            _ => false
        };

        public static RoadmapStepStatus EvaluateStatus(
            PreMatchStepDefinition step,
            PreMatchRoadmapStore store,
            PreMatchLiveContext ctx)
        {
            if (store.ManualDoneIds.Contains(step.Id) || IsAutoDetectedDone(step.Id, ctx))
                return RoadmapStepStatus.Done;
            if (store.SkippedIds.Contains(step.Id))
                return RoadmapStepStatus.Skipped;
            return RoadmapStepStatus.Pending;
        }
    }
}
