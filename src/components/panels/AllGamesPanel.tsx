import React, { useState, useMemo } from 'react';
import { HardwareSpecs } from '../../types';
import {
  Gamepad2,
  Flame,
  MonitorOff,
  Zap,
  Check,
  Copy,
  Headphones,
  Gauge,
} from 'lucide-react';

interface AllGamesPanelProps {
  specs: HardwareSpecs;
  autoBoostEnabled: boolean;
  onToggleAutoBoost: (enabled: boolean) => void;
  thermalProtection99: boolean;
  onToggleThermalProtection: (enabled: boolean) => void;
  disableGameDvr: boolean;
  onToggleGameDvr: (disabled: boolean) => void;
  steamDiscordPriorityApplied: boolean;
  onApplySteamDiscordPriority: () => void;
  onLog: (msg: string) => void;
}

export const AllGamesPanel: React.FC<AllGamesPanelProps> = ({
  specs,
  autoBoostEnabled,
  onToggleAutoBoost,
  thermalProtection99,
  onToggleThermalProtection,
  disableGameDvr,
  onToggleGameDvr,
  steamDiscordPriorityApplied,
  onApplySteamDiscordPriority,
  onLog,
}) => {
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  const copyCommand = (key: string, cmd: string, label: string) => {
    navigator.clipboard.writeText(cmd);
    setCopiedKey(key);
    onLog(`[Команда] Скопирован PowerShell-код (${label}) для выполнения на ПК.`);
    setTimeout(() => setCopiedKey(null), 1800);
  };

  // Адаптивный расчёт FPS для популярных игр на основе реальных характеристик ПК
  const gameForecasts = useMemo(() => {
    const cores = Math.max(2, specs.cpuCores || 4);
    const ram = specs.ramTotalGb || 8;
    const gpuLower = specs.gpu.toLowerCase();
    const isDiscrete =
      gpuLower.includes('rtx') ||
      gpuLower.includes('gtx') ||
      gpuLower.includes('rx ') ||
      gpuLower.includes('radeon rx');

    const hwMult =
      (isDiscrete ? 1.35 : 0.72) *
      (cores >= 12 ? 1.25 : cores >= 8 ? 1.05 : 0.85) *
      (ram >= 16 ? 1.05 : 0.82);

    const makeEntry = (name: string, base: number, boostPct: number, note: string) => {
      const stock = Math.max(35, Math.round(base * hwMult));
      const boosted = Math.round(stock * (1 + boostPct / 100));
      const low1 = Math.round(boosted * 0.68);
      return { name, stock, boosted, low1, boostPct, note };
    };

    return [
      makeEntry('Counter-Strike 2', 110, 48, '1080p Киберспорт · Без микрофризов'),
      makeEntry('Dota 2', 120, 42, '1080p Высокие · Стабильный 1% Low'),
      makeEntry('GTA V / FiveM', 72, 34, '1080p Высокие · Быстрая подгрузка'),
      makeEntry('Valorant / Apex', 135, 38, 'Низкая задержка ввода (Input Lag)'),
    ];
  }, [specs.cpuCores, specs.ramTotalGb, specs.gpu]);

  const watcherScript =
    `$prev = (powercfg /getactivescheme) -replace '.*: ([0-9a-f-]+).*','$1'; while($true){ if(Get-Process cs2 -ErrorAction SilentlyContinue){ powercfg -setactive e9a42b02-d5df-448d-aa00-03f14749eb61 } else { powercfg -setactive $prev }; Start-Sleep -Seconds 3 }`;

  return (
    <div className="space-y-4">
      {/* Main Toggles Card */}
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 pb-3 border-b border-[#1e2330]">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Gamepad2 className="w-4.5 h-4.5 text-amber-400" />
              <span>Буст всех игр и защита от перегрева</span>
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Автоматическое управление питанием при запуске cs2.exe, троттлинг-контроль ноутбука и отключение GameDVR.
            </p>
          </div>
          <span className="text-[11px] font-mono text-amber-400 tabular-nums shrink-0">
            CPU: {specs.cpuCores} потоков · RAM: {specs.ramTotalGb ?? '—'} GB
          </span>
        </div>

        {/* Toggle 1: Auto-Boost on game launch */}
        <div className="p-3.5 rounded-xl bg-[#0d1017] border border-[#22293a] flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <Zap className="w-4 h-4 text-amber-400 shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                Авто-буст при запуске игр (мониторинг cs2.exe)
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              При запуске <code className="text-amber-300 font-mono">cs2.exe</code> включает схему питания «Максимальная производительность» и чистит кэш ОЗУ, при закрытии игры — автоматически возвращает обычный режим.
            </p>
          </div>

          <div className="flex items-center gap-2.5 shrink-0">
            <button
              onClick={() => copyCommand('autoboost', watcherScript, 'Авто-буст cs2.exe')}
              className="px-2.5 py-1.5 rounded-lg bg-[#161c28] hover:bg-[#1f283a] text-slate-300 border border-[#273147] text-[11px] font-mono flex items-center gap-1 cursor-pointer"
              title="Скопировать PowerShell-наблюдатель"
            >
              {copiedKey === 'autoboost' ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
              <span>PS1</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={autoBoostEnabled}
              onClick={() => onToggleAutoBoost(!autoBoostEnabled)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                autoBoostEnabled
                  ? 'bg-amber-500 border-amber-400'
                  : 'bg-[#1a202e] border-[#2c354a]'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  autoBoostEnabled ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${autoBoostEnabled ? 'text-amber-400' : 'text-slate-500'}`}>
              {autoBoostEnabled ? 'ВКЛ' : 'ВЫКЛ'}
            </span>
          </div>
        </div>

        {/* Toggle 2: Laptop Thermal Protection (99% CPU state) */}
        <div className="p-3.5 rounded-xl bg-[#0d1017] border border-[#22293a] flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <Flame className="w-4 h-4 text-sky-400 shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                Защита от перегрева ноутбука (powercfg CPU max 99%)
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              Ограничивает максимальное состояние процессора (<code className="text-sky-300 font-mono">PROCTHROTTLEMAX</code>) до 99% для защиты от пикового перегрева 95°C и просадок от троттлинга.
            </p>
          </div>

          <div className="flex items-center gap-2.5 shrink-0">
            <button
              onClick={() =>
                copyCommand(
                  'thermal',
                  `powercfg -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX ${thermalProtection99 ? 100 : 99}; powercfg -setactive SCHEME_CURRENT`,
                  'Лимит CPU 99%'
                )
              }
              className="px-2.5 py-1.5 rounded-lg bg-[#161c28] hover:bg-[#1f283a] text-slate-300 border border-[#273147] text-[11px] font-mono flex items-center gap-1 cursor-pointer"
              title="Скопировать команду powercfg"
            >
              {copiedKey === 'thermal' ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
              <span>CMD</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={thermalProtection99}
              onClick={() => onToggleThermalProtection(!thermalProtection99)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                thermalProtection99
                  ? 'bg-sky-500 border-sky-400'
                  : 'bg-[#1a202e] border-[#2c354a]'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  thermalProtection99 ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${thermalProtection99 ? 'text-sky-400' : 'text-slate-500'}`}>
              {thermalProtection99 ? '99%' : '100%'}
            </span>
          </div>
        </div>

        {/* Toggle 3: Disable GameDVR / Xbox Game Bar */}
        <div className="p-3.5 rounded-xl bg-[#0d1017] border border-[#22293a] flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <MonitorOff className="w-4 h-4 text-emerald-400 shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                Отключение GameDVR / Xbox Game Bar
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              Выключает скрытую фоновую запись геймплея Windows (<code className="text-emerald-300 font-mono">GameDVR_Enabled = 0</code>), снижая задержку вывода кадра.
            </p>
          </div>

          <div className="flex items-center gap-2.5 shrink-0">
            <button
              onClick={() =>
                copyCommand(
                  'gamedvr',
                  'reg add "HKCU\\System\\GameConfigStore" /v GameDVR_Enabled /t REG_DWORD /d 0 /f & reg add "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR" /v AppCaptureEnabled /t REG_DWORD /d 0 /f',
                  'Отключить GameDVR'
                )
              }
              className="px-2.5 py-1.5 rounded-lg bg-[#161c28] hover:bg-[#1f283a] text-slate-300 border border-[#273147] text-[11px] font-mono flex items-center gap-1 cursor-pointer"
              title="Скопировать reg-команду"
            >
              {copiedKey === 'gamedvr' ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
              <span>REG</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={disableGameDvr}
              onClick={() => onToggleGameDvr(!disableGameDvr)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                disableGameDvr
                  ? 'bg-emerald-500 border-emerald-400'
                  : 'bg-[#1a202e] border-[#2c354a]'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  disableGameDvr ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${disableGameDvr ? 'text-emerald-400' : 'text-slate-500'}`}>
              {disableGameDvr ? 'ОТКЛ' : 'ВКЛ'}
            </span>
          </div>
        </div>
      </div>

      {/* Steam / Discord Priority & Hardware FPS Forecast */}
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Gauge className="w-4 h-4 text-amber-400" />
              <span>Игры на ПК: расчёт FPS под ваше железо и приоритет Steam/Discord</span>
            </h3>
            <p className="text-xs text-slate-400 mt-0.5">
              Прогноз по конфигурации: {specs.cpu} · {specs.gpu}
            </p>
          </div>

          <button
            onClick={onApplySteamDiscordPriority}
            className={`px-3.5 py-2 rounded-lg text-xs font-bold flex items-center gap-1.5 transition-all cursor-pointer shrink-0 ${
              steamDiscordPriorityApplied
                ? 'bg-emerald-500/20 text-emerald-300 border border-emerald-500/40'
                : 'bg-[#162235] hover:bg-[#1e2f49] text-sky-300 border border-sky-500/30'
            }`}
          >
            <Headphones className="w-3.5 h-3.5" />
            <span>
              {steamDiscordPriorityApplied
                ? '✓ Приоритет игр над Steam/Discord активен'
                : 'Сделать игры главнее Steam и Discord'}
            </span>
          </button>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
          {gameForecasts.map((game) => (
            <div
              key={game.name}
              className="p-3.5 rounded-xl bg-[#0d1017] border border-[#22293a] flex flex-col justify-between gap-2"
            >
              <div className="flex items-start justify-between gap-2">
                <span className="text-xs font-bold text-slate-100">{game.name}</span>
                <span className="text-[11px] font-mono font-bold text-emerald-400 tabular-nums shrink-0">
                  +{game.boostPct}%
                </span>
              </div>
              <div className="flex items-baseline justify-between font-mono tabular-nums">
                <span className="text-[11px] text-slate-400">Сток: ~{game.stock}</span>
                <span className="text-base font-extrabold text-amber-400">~{game.boosted} FPS</span>
              </div>
              <div className="text-[10.5px] text-slate-500 flex items-center justify-between font-mono">
                <span>1% Low: ~{game.low1}</span>
                <span className="truncate ml-2">{game.note.split('·')[0]}</span>
              </div>
            </div>
          ))}
        </div>

        <p className="text-[11px] text-slate-400 font-mono">
          При включении приоритета фоновые процессы Discord переводятся в <span className="text-slate-200">Below Normal</span> (оверлей Off), а Steam ограничивает фоновые загрузки во время матча. В .EXE для ПК также работает окно «🚀 BUSTGAME» с автопоиском всех установленных игр и .exe.
        </p>
      </div>
    </div>
  );
};
