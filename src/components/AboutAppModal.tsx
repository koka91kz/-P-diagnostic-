import React, { useState } from 'react';
import { X, BookOpen, Copy, Check } from 'lucide-react';
import { copyToClipboard } from '../utils/clipboard';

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
    badge: 'ГЛАВНАЯ ПАНЕЛЬ 2×2',
    title: '1. Авто-режим ПК / Ноутбук (WMI) и Индекс готовности к CS2',
    accentClass: 'text-amber-400 border-amber-500/40 bg-amber-500/10',
    summary:
      'Определяет форм-фактор устройства через WMI (Win32_SystemEnclosure.ChassisTypes) и адаптирует питание и диагностику.',
    bullets: [
      'Шапка окна показывает «Режим: Стационарный ПК» или «Режим: Ноутбук». Для ПК проверяется XMP/EXPO и напоминается о кабеле монитора в дискретной GPU; для ноутбука доступна защита от перегрева PROCTHROTTLEMAX 99%.',
      'Определение CPU (ядра/потоки), GPU (NVIDIA/AMD/ULPS), объёма и частоты RAM, материнской платы и версии BIOS.',
      'Живой тест сети (15 ICMP/HTTP зондов): честные замеры «До / После» (ОЗУ, Пинг, Джиттер, Потери, Температура CPU °C) без вымышленных прогнозов FPS.',
    ],
  },
  {
    category: 'Буст и Диагностика',
    badge: '1 КЛИК + ОЧИСТКА',
    title: '2. «Чистый старт перед матчем» и Полная оптимизация (Safe-by-Design)',
    accentClass: 'text-emerald-400 border-emerald-500/40 bg-emerald-500/10',
    summary:
      'Безопасная предматчевая очистка кэша шейдеров/Standby RAM и 5-шаговая оптимизация с Точкой восстановления Windows.',
    bullets: [
      '«🧹 Чистый старт перед матчем» очищает D3DSCache, NVIDIA DXCache/GLCache, AMD DxCache, %TEMP%, Standby List ОЗУ, DNS и предупреждает о запущенных браузерах и торрентах.',
      'Перед оптимизацией создаётся Точка восстановления Windows (Checkpoint-Computer) и бэкап C:\\CS2CompReady\\Backups\\restore.reg с кнопкой полного отката.',
      'Кнопка «💾 Сохранить и выйти» сохраняет профиль ПК и полностью выгружает программу (либо остаётся в системном трее при включённом Авто-бусте).',
    ],
  },
  {
    category: 'Игры и CS2',
    badge: 'АВТО-БУСТ & ANTI-LAG GUARD',
    title: '3. Буст всех игр, Anti-Lag Guard и Системный трей',
    accentClass: 'text-yellow-400 border-yellow-500/40 bg-yellow-500/10',
    summary:
      'Фоновый мониторинг cs2.exe и защита от фоновых лагов во время соревновательного матча.',
    bullets: [
      '«Авто-буст при запуске игр» отслеживает cs2.exe: активирует схему Максимальной производительности, чистит Standby List ОЗУ и повышает приоритет игры, а после выхода возвращает исходный план.',
      '«Anti-Lag Guard» на время запущенного cs2.exe ставит на паузу службы Windows Update (wuauserv и BITS) и запускает их обратно сразу после выхода из игры.',
      'Системный трей (в .EXE): обновление телеметрии каждые 5 сек, уведомление при CPU >= 90°C и 1-клик защита от перегрева 99% (включительно безопасный полный выход с восстановлением служб).',
    ],
  },
  {
    category: 'Игры и CS2',
    badge: 'CS2 / FACEIT / PRO',
    title: '4. FACEIT, Pro-прицелы, Макс. FPS, Слабый ПК и Ремонт CS2',
    accentClass: 'text-teal-400 border-teal-500/40 bg-teal-500/10',
    summary:
      'Проверка FACEIT Anti-Cheat, редактор autoexec.cfg, профили под мощный и слабый ПК и восстановление стабильности.',
    bullets: [
      'Виджет готовности к FACEIT: Secure Boot, TPM 2.0 (Win32_Tpm) и тип сети (Ethernet LAN / Wi-Fi).',
      'Пресеты autoexec.cfg и cs2_video.txt: «Лучший под мой ПК», «Макс. FPS (без лимита, fps_max 0)», «Слабый ПК (i5 5-го пок., 1024×768, fps_max 120)», «FACEIT / LAN» и «Wi-Fi с буфером тиков» + про-конфиги (m0NESY, donk, ZywOo, NiKo, s1mple, ropz).',
      'Безопасный конструктор запуска Steam (-console, -nojoy, +exec autoexec.cfg, опционально +fps_max 0 — строго БЕЗ -high и -threads), привязка GPU без рискованного отключения HAGS/AMD ULPS и кнопка полного ремонта CS2.',
    ],
  },
  {
    category: 'Сеть и Драйверы',
    badge: 'ДЕВАЙСЫ (VID) & WINGET',
    title: '5. Умный центр девайсов (VID), утилит и обновлений',
    accentClass: 'text-sky-400 border-sky-500/40 bg-sky-500/10',
    summary:
      'Распознавание периферии по USB VID, обновление программ через winget и каталог киберспорт-утилит.',
    bullets: [
      'WMI-сканер USB VID: Logitech (046D), Razer (1532), SteelSeries (1038), HyperX (0951/03F0), ASUS ROG (0B05), Lamzu (3554), Pulsar (373B), A4Tech Bloody (09DA).',
      'Поиск обновлений установленного ПО через «winget upgrade --include-unknown», загрузка официальных утилит (G HUB/OMM, Synapse, GG, NGENUITY, CRU, TestUFO) и свои ссылки в custom_tools.json.',
      'Пакетная установка/обновление выполняется строго после подтверждения пользователя с предупреждением, если запущен cs2.exe.',
    ],
  },
  {
    category: 'Сеть и Драйверы',
    badge: 'СЕТЬ И ПИНГ',
    title: '6. Сетевой оптимизатор и Аварийный сброс Winsock',
    accentClass: 'text-blue-400 border-blue-500/40 bg-blue-500/10',
    summary:
      'Замеры пинга и джиттера «До / После», DNS-переключатель и безопасные твики без принудительной перезагрузки.',
    bullets: [
      'Быстрый переключатель DNS (Cloudflare 1.1.1.1, Google 8.8.8.8, Авто DHCP), запрет сна только для физических сетевых карт (-Physical), QoS DSCP 46 и ipconfig /flushdns.',
      'Кнопка «⚠ Аварийный сброс сети (netsh winsock reset — требует перезагрузки)» вынесена отдельно и никогда не запускается вместе с обычными твиками.',
      'Блок проверенных open-source утилит с GitHub (WinUtil, CPUSetSetter для P-ядер i9, SophiApp, LibreHardwareMonitor, Intel PresentMon, PC Optimization Hub).',
    ],
  },
  {
    category: 'ИИ и Безопасность',
    badge: 'GEMINI ИИ + BIOS',
    title: '7. ИИ-Аналитик (Gemini), разбор BIOS и Автономный .EXE',
    accentClass: 'text-indigo-400 border-indigo-500/40 bg-indigo-500/10',
    summary:
      'Инженерный разбор BIOS в режиме только для чтения и сборка автономного .EXE (.NET 8 WPF).',
    bullets: [
      'Основной ИИ-провайдер — Google Gemini, разбор BIOS (XMP/EXPO, ReBAR, C-States, Secure Boot) с указанием разделов под производителя вашей материнской платы.',
      'Скачивание одним файлом CS2CompReady_Setup.cmd или сборка единого автономного CS2CompReady.exe с установкой в C:\\CS2CompReady.',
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
      '=== CS2 COMPREADY ENGINE v1.5 — ПОЛНОЕ ОПИСАНИЕ ПРИЛОЖЕНИЯ ===',
      'Safe-by-Design • Авто-режим ПК/Ноутбук • Полная обратимость настроек',
      '',
      ...GUIDE_SECTIONS.flatMap((s) => [
        `[${s.badge}] ${s.title}`,
        s.summary,
        ...s.bullets.map((b) => `  • ${b}`),
        '',
      ]),
    ].join('\n');

    void copyToClipboard(plain);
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
                Полное описание приложения CS2 CompReady Engine v1.5
              </h3>
              <p className="text-[11px] text-slate-400">
                Авто-режим ПК/Ноутбук, Anti-Lag Guard, FACEIT, Pro-прицелы, Центр девайсов (VID/winget) и Safe-by-Design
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
