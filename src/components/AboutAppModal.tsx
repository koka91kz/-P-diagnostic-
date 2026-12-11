import React, { useState } from 'react';
import { X, BookOpen, Copy, Check } from 'lucide-react';

interface AboutAppModalProps {
  isOpen: boolean;
  onClose: () => void;
}

interface GuideSection {
  category: string;
  badge: string;
  title: string;
  accentClass: string;
  summary: string;
  bullets: string[];
}

const GUIDE_SECTIONS: GuideSection[] = [
  {
    category: 'Буст и Диагностика',
    badge: 'ГЛАВНАЯ ПАНЕЛЬ',
    title: '1. Диагностика ПК, BIOS и Индекс готовности к CS2',
    accentClass: 'text-amber-400 border-amber-500/40 bg-amber-500/10',
    summary:
      'Считывает реальные параметры железа, Windows и сети без скрытых фоновых служб.',
    bullets: [
      'Определение CPU (ядра/потоки), GPU и версии видеодрайвера, объёма и частоты RAM (XMP/EXPO), материнской платы и версии BIOS.',
      'Проверка флагов Windows: схема питания, троттлинг, GameDVR, Игровой режим, HAGS, свободное место на диске C: и тип сети (LAN / Wi-Fi).',
      'Живой тест сети (15 ICMP-зондов до игровых узлов Valve): реальный пинг, Jitter и процент потери пакетов.',
      'Индекс готовности (0–100%) и разбор «Что мешает 100%?» с точным объяснением узких мест.',
    ],
  },
  {
    category: 'Буст и Диагностика',
    badge: '1 КЛИК + ПРОФИЛЬ',
    title: '2. «🚀 БУСТ ПК» и «💾 Сохранить и выйти»',
    accentClass: 'text-emerald-400 border-emerald-500/40 bg-emerald-500/10',
    summary:
      'Быстрое ускорение системы в 1 клик и фиксация всех параметров под ваш компьютер.',
    bullets: [
      '«🚀 БУСТ ПК» активирует схему «Максимальная производительность», отключает парковку ядер CPU, задаёт Win32PrioritySeparation = 0x26, отключает PowerThrottling и NetworkThrottlingIndex, включает TCPNoDelay / TcpAckFrequency=1, MMCSS Games, Raw Mouse 1:1, отключает GameDVR, очищает Standby RAM и кэш DirectX/Temp.',
      '«💾 Сохранить и выйти» рядом с бустом применяет и сохраняет весь комплекс настроек и профиль ПК (saved_pc_profile.json), затем полностью закрывает программу (0% нагрузки на CPU/RAM в фоне).',
      'Пошаговый план (5 шагов) позволяет выбрать галочками, какие открытые программы закрыть перед игрой, а какие важные (Discord, OBS, браузер с документами) оставить.',
    ],
  },
  {
    category: 'Игры и CS2',
    badge: 'BUSTGAME 🚀',
    title: '3. Меню «🚀 BUSTGAME» — Автопоиск Steam и буст любых игр',
    accentClass: 'text-yellow-400 border-yellow-500/40 bg-yellow-500/10',
    summary:
      'Автоматически распознаёт Counter-Strike 2 и игры в Steam, Epic Games и Riot, добавляя их в меню оптимизации.',
    bullets: [
      'Глубокий поиск папок Steam через запущенный процесс, реестр всех пользователей Windows, libraryfolders.vdf, appmanifest_*.acf, папки steamapps\\common и ярлыки рабочего стола (плюс ручной выбор папки Steam).',
      'Точный расчёт FPS под процессор, видеокарту и ОЗУ: показывает базовый FPS и FPS после буста (+35% до +60%), плавность 1% Low и пресет графики для каждой игры.',
      'Приоритет над Steam и Discord: снижает CPU Discord до «Below Normal» (игра получает 100% ресурсов ядер), отключает оверлеи и освобождает до 800 МБ VRAM, блокирует фоновые обновления Steam во время игры.',
      'Добавление своих игр через .exe, ярлык .url (Steam) или .lnk — программа сама находит реальный исполняемый файл игры.',
      'Автонастройка в 1 клик: дискретная GPU (GpuPreference=2), высокий приоритет CPU, отключение оптимизации во весь экран (FSO Off), сетевой приоритет QoS DSCP 46 и запуск с бустом.',
    ],
  },
  {
    category: 'Игры и CS2',
    badge: 'CS2 FPS & КОНФИГ',
    title: '4. Оптимизатор CS2 FPS, конструктор autoexec.cfg и очистка кэша',
    accentClass: 'text-teal-400 border-teal-500/40 bg-teal-500/10',
    summary:
      'Точная настройка Counter-Strike 2 под пинг и частоту обновления вашего монитора.',
    bullets: [
      'Генерация персонального autoexec.cfg (fps_max, rate, cl_net_buffer_ticks, low latency sleep, видимость моделей) с автоматическим резервным копированием autoexec_prev.cfg.',
      'Безопасная очистка TEMP, кэша шейдеров DirectX / NVIDIA / AMD и дампов падений Steam (.mdmp) без удаления личных файлов.',
    ],
  },
  {
    category: 'Сеть и Драйверы',
    badge: 'ДРАЙВЕРЫ И ДЕВАЙСЫ',
    title: '5. Центр драйверов, Периферия и тест мыши/экрана (Hz/FPS)',
    accentClass: 'text-sky-400 border-sky-500/40 bg-sky-500/10',
    summary:
      'Контроль всех устройств от видеокарты и монитора до мыши, клавиатуры и наушников.',
    bullets: [
      'Выпадающий список драйверов со значками устройств, фильтром «Только требующие обновления», установкой WHQL через Microsoft Update API и прямыми ссылками на производителей.',
      'Адекватная обработка системных виртуальных адаптеров Windows без ложных критических тревог.',
      'Встроенные замеры реальной герцовки экрана / 1% Low FPS и частоты опроса мыши (Polling Hz) до 8000 Hz.',
    ],
  },
  {
    category: 'Сеть и Драйверы',
    badge: 'СЕТЬ И QOS',
    title: '6. Сетевой оптимизатор (QoS DSCP 46, TCPNoDelay и DNS)',
    accentClass: 'text-blue-400 border-blue-500/40 bg-blue-500/10',
    summary:
      'Минимизация джиттера и задержек при передаче пакетов в онлайн-матчах.',
    bullets: [
      'Отключение энергосбережения сетевой карты и NetworkThrottlingIndex.',
      'Политика QoS DSCP 46 для игрового трафика cs2.exe, отключение алгоритма Нейгла (TCPNoDelay=1) и очистка DNS-кэша.',
    ],
  },
  {
    category: 'ИИ и Безопасность',
    badge: 'GEMINI ИИ + BIOS',
    title: '7. ИИ-Аналитик (Gemini), разбор BIOS и Safe-by-Design',
    accentClass: 'text-indigo-400 border-indigo-500/40 bg-indigo-500/10',
    summary:
      'Безопасный ИИ-аудит конфигурации и полный откат любых системных изменений.',
    bullets: [
      'Основной ИИ-провайдер — Google Gemini (с переключением моделей Gemini 2.5/2.0 и опциональным OpenAI/Ollama), разбор BIOS (XMP/EXPO, ReBAR, C-States, Secure Boot) с ссылкой на обновление платы.',
      'Быстрые команды выполняются строго с вашего подтверждения; перед каждым бустом создаётся Backups\\restore.reg + restore_state.json для полного отката.',
      'Автообновление с GitHub Releases по кнопке «↻ Обновить» с датой, временем и историей изменений.',
    ],
  },
];

const CATEGORIES = ['Все', 'Буст и Диагностика', 'Игры и CS2', 'Сеть и Драйверы', 'ИИ и Безопасность'];

export const AboutAppModal: React.FC<AboutAppModalProps> = ({ isOpen, onClose }) => {
  const [activeCategory, setActiveCategory] = useState('Все');
  const [copied, setCopied] = useState(false);

  if (!isOpen) return null;

  const visibleSections =
    activeCategory === 'Все'
      ? GUIDE_SECTIONS
      : GUIDE_SECTIONS.filter((s) => s.category === activeCategory);

  const handleCopyAll = () => {
    const plain = [
      '=== CS2 COMPREADY ENGINE v1.4 — ПОЛНОЕ ОПИСАНИЕ ПРИЛОЖЕНИЯ ===',
      'Safe-by-Design • 0% нагрузки в фоне • Полная обратимость настроек',
      '',
      ...GUIDE_SECTIONS.flatMap((s) => [
        `[${s.badge}] ${s.title}`,
        s.summary,
        ...s.bullets.map((b) => `  • ${b}`),
        '',
      ]),
    ].join('\n');

    navigator.clipboard.writeText(plain);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#11141d] border border-[#242b3c] rounded-2xl w-full max-w-4xl max-h-[88vh] flex flex-col shadow-2xl overflow-hidden">
        {/* Header */}
        <div className="px-5 py-4 bg-[#0d1017] border-b border-[#1f2534] flex items-center justify-between gap-3 shrink-0">
          <div className="flex items-center gap-2.5">
            <div className="w-8 h-8 rounded-lg bg-blue-500/15 border border-blue-500/30 flex items-center justify-center text-blue-300 shrink-0">
              <BookOpen className="w-4 h-4" />
            </div>
            <div>
              <h3 className="text-sm font-bold text-slate-100">
                Полное описание приложения CS2 CompReady Engine v1.4
              </h3>
              <p className="text-[11px] text-slate-400">
                Все возможности, кнопки, автопоиск Steam/игр, сохранение профиля ПК и защита Safe-by-Design
              </p>
            </div>
          </div>

          <button
            onClick={onClose}
            className="w-8 h-8 rounded-lg bg-[#181d29] hover:bg-[#22293a] text-slate-400 hover:text-slate-200 flex items-center justify-center transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Category Filter Tabs */}
        <div className="px-5 py-2.5 bg-[#0f131b] border-b border-[#1c2230] flex flex-wrap gap-1.5 shrink-0">
          {CATEGORIES.map((cat) => {
            const active = cat === activeCategory;
            return (
              <button
                key={cat}
                onClick={() => setActiveCategory(cat)}
                className={`px-3 py-1 rounded-lg text-xs font-semibold border transition-colors cursor-pointer ${
                  active
                    ? 'bg-amber-500/15 text-amber-300 border-amber-500/40'
                    : 'bg-[#161b26] text-slate-400 border-[#242c3d] hover:text-slate-200'
                }`}
              >
                {cat}
              </button>
            );
          })}
        </div>

        {/* Content */}
        <div className="flex-1 overflow-y-auto p-5 space-y-3">
          {visibleSections.map((sec) => (
            <div
              key={sec.title}
              className="bg-[#151924] border border-[#232a3b] rounded-xl p-4 space-y-2"
            >
              <div className="flex flex-wrap items-center gap-2">
                <span
                  className={`text-[10px] font-mono font-bold px-2 py-0.5 rounded border ${sec.accentClass}`}
                >
                  {sec.badge}
                </span>
                <h4 className="text-sm font-bold text-slate-100">{sec.title}</h4>
              </div>
              <p className="text-xs text-slate-300 leading-relaxed">{sec.summary}</p>
              <ul className="space-y-1 text-xs text-slate-400 list-disc pl-5">
                {sec.bullets.map((b, i) => (
                  <li key={i} className="leading-relaxed">
                    {b}
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </div>

        {/* Footer */}
        <div className="px-5 py-3 bg-[#0d1017] border-t border-[#1f2534] flex flex-wrap items-center justify-between gap-2 shrink-0">
          <span className="text-[11px] text-slate-400">
            Zero Background Footprint · Полная обратимость через Backups/restore.reg
          </span>
          <div className="flex items-center gap-2">
            <button
              onClick={handleCopyAll}
              className="px-3.5 py-1.5 rounded-lg bg-[#182235] hover:bg-[#202d45] text-sky-300 border border-sky-500/30 text-xs font-semibold flex items-center gap-1.5 transition-colors cursor-pointer"
            >
              {copied ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copied ? 'Скопировано!' : 'Скопировать всё описание'}</span>
            </button>
            <button
              onClick={onClose}
              className="px-4 py-1.5 rounded-lg bg-amber-500 hover:bg-amber-400 text-slate-950 text-xs font-bold transition-colors cursor-pointer"
            >
              Закрыть
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
