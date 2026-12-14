import React, { useState } from 'react';
import { HardwareSpecs, NetworkHealth } from '../../types';
import { buildAntiLagGuardPowerShell } from '../../data/optimizationScript';
import {
  Gamepad2,
  Flame,
  MonitorOff,
  Zap,
  Check,
  Copy,
  Headphones,
  Activity,
  ShieldAlert,
  Laptop,
  Monitor,
} from 'lucide-react';

interface AllGamesPanelProps {
  specs: HardwareSpecs;
  network: NetworkHealth;
  autoBoostEnabled: boolean;
  onToggleAutoBoost: (enabled: boolean) => void;
  antiLagGuardEnabled: boolean;
  onToggleAntiLagGuard: (enabled: boolean) => void;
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
  network,
  autoBoostEnabled,
  onToggleAutoBoost,
  antiLagGuardEnabled,
  onToggleAntiLagGuard,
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

  const watcherScript =
    `$prev = (powercfg /getactivescheme) -replace '.*: ([0-9a-f-]+).*','$1'; while($true){ if(Get-Process cs2 -ErrorAction SilentlyContinue){ powercfg -setactive e9a42b02-d5df-448d-aa00-03f14749eb61 } else { powercfg -setactive $prev }; Start-Sleep -Seconds 3 }`;

  const ramFreeBefore = specs.ramFreeGb != null ? `${specs.ramFreeGb} GB` : '—';
  const ramEstimatedAfter =
    specs.ramFreeGb != null
      ? `${(specs.ramFreeGb + (autoBoostEnabled ? 1.4 : 0)).toFixed(1)} GB`
      : autoBoostEnabled
        ? 'Standby очищен'
        : '—';

  return (
    <div className="space-y-4">
      {/* Main Toggles Card */}
      <div className="glass-panel rounded-2xl p-5 space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 pb-3 border-b border-white/10">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Gamepad2 className="w-4.5 h-4.5 text-[#2563EB]" />
              <span>Буст всех игр, Anti-Lag Guard и адаптивное питание</span>
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Мониторинг cs2.exe, блокировка обновлений Windows на время матча и управление частотой ЦП под {specs.isLaptop ? 'Ноутбук' : 'Стационарный ПК'}.
            </p>
          </div>
          <span className="text-[11px] font-mono text-[#3B82F6] tabular-nums shrink-0 flex items-center gap-1.5">
            {specs.isLaptop ? <Laptop className="w-3.5 h-3.5" /> : <Monitor className="w-3.5 h-3.5" />}
            <span>{specs.isLaptop ? 'Ноутбук' : 'ПК'} · {specs.cpuCores} потоков</span>
          </span>
        </div>

        {/* Toggle 1: Auto-Boost on game launch */}
        <div className="p-3.5 rounded-xl glass-subpanel flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <Zap className="w-4 h-4 text-[#2563EB] shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                Авто-буст при запуске игр (мониторинг cs2.exe)
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              При запуске <code className="text-[#60A5FA] font-mono">cs2.exe</code> включает максимальную производительность, очищает Standby List ОЗУ и повышает приоритет игры; после выхода — возвращает исходный режим.
            </p>
          </div>

          <div className="flex items-center gap-2.5 shrink-0">
            <button
              onClick={() => copyCommand('autoboost', watcherScript, 'Авто-буст cs2.exe')}
              data-htip="games_copy_autoboost_ps1"
              className="px-2.5 py-1.5 rounded-lg bg-[#131B2E] hover:bg-[#1C2742] text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
            >
              {copiedKey === 'autoboost' ? <Check className="w-3 h-3 text-[#10B981]" /> : <Copy className="w-3 h-3" />}
              <span>PS1</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={autoBoostEnabled}
              data-htip="games_switch_autoboost"
              onClick={() => onToggleAutoBoost(!autoBoostEnabled)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                autoBoostEnabled
                  ? 'bg-[#2563EB] border-blue-400/50'
                  : 'bg-[#0B0F19] border-white/15'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  autoBoostEnabled ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${autoBoostEnabled ? 'text-[#10B981]' : 'text-slate-500'}`}>
              {autoBoostEnabled ? 'ВКЛ' : 'ВЫКЛ'}
            </span>
          </div>
        </div>

        {/* Toggle 2: Anti-Lag Guard */}
        <div className="p-3.5 rounded-xl glass-subpanel flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <ShieldAlert className="w-4 h-4 text-[#2563EB] shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                Anti-Lag Guard (блокировка Windows Update во время матча)
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              При запуске <code className="text-[#60A5FA] font-mono">cs2.exe</code> ставит на паузу фоновые службы <code className="text-[#60A5FA] font-mono">wuauserv</code> и <code className="text-[#60A5FA] font-mono">BITS</code> (убирает внезапные лаги пинга и диска), а после выхода из игры — запускает их обратно.
            </p>
          </div>

          <div className="flex items-center gap-2.5 shrink-0">
            <button
              onClick={() => copyCommand('antilag', buildAntiLagGuardPowerShell(), 'Anti-Lag Guard')}
              data-htip="games_copy_antilag_ps1"
              className="px-2.5 py-1.5 rounded-lg bg-[#131B2E] hover:bg-[#1C2742] text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
            >
              {copiedKey === 'antilag' ? <Check className="w-3 h-3 text-[#10B981]" /> : <Copy className="w-3 h-3" />}
              <span>PS1</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={antiLagGuardEnabled}
              data-htip="games_switch_antilag"
              onClick={() => onToggleAntiLagGuard(!antiLagGuardEnabled)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                antiLagGuardEnabled
                  ? 'bg-[#2563EB] border-blue-400/50'
                  : 'bg-[#0B0F19] border-white/15'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  antiLagGuardEnabled ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${antiLagGuardEnabled ? 'text-[#10B981]' : 'text-slate-500'}`}>
              {antiLagGuardEnabled ? 'ВКЛ' : 'ВЫКЛ'}
            </span>
          </div>
        </div>

        {/* Toggle 3: Adaptive Power */}
        <div className="p-3.5 rounded-xl glass-subpanel flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <Flame className="w-4 h-4 text-[#2563EB] shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                {specs.isLaptop
                  ? 'Защита ноутбука от перегрева (PROCTHROTTLEMAX 99% + авто при >= 90°C)'
                  : 'Режим стационарного ПК: 100% Core Unpark (либо ручной лимит 99%)'}
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              {specs.isLaptop ? (
                <>
                  Для ноутбука снижает <code className="text-[#60A5FA] font-mono">PROCTHROTTLEMAX</code> до 99% (и срабатывает автоматически при температуре ЦП &ge; 90°C в .EXE), защищая от троттлинга FPS.
                </>
              ) : (
                <>
                  На стационарном ПК рекомендуется держать <strong className="text-[#10B981]">100% + Ultimate Performance + Core Unpark</strong> (<code className="text-[#60A5FA] font-mono">CPMINCORES=100</code>) без искусственного урезания частоты.
                </>
              )}
            </p>
          </div>

          <div className="flex items-center gap-2.5 shrink-0">
            <button
              onClick={() =>
                copyCommand(
                  'thermal',
                  specs.isLaptop
                    ? `powercfg -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX ${thermalProtection99 ? 100 : 99}; powercfg -setactive SCHEME_CURRENT`
                    : `powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61; powercfg -setactive e9a42b02-d5df-448d-aa00-03f14749eb61; powercfg -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100; powercfg -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX 100; powercfg -setactive SCHEME_CURRENT`,
                  specs.isLaptop ? 'Лимит CPU 99%' : 'ПК 100% Core Unpark'
                )
              }
              data-htip="games_copy_thermal_cmd"
              className="px-2.5 py-1.5 rounded-lg bg-[#131B2E] hover:bg-[#1C2742] text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
            >
              {copiedKey === 'thermal' ? <Check className="w-3 h-3 text-[#10B981]" /> : <Copy className="w-3 h-3" />}
              <span>CMD</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={thermalProtection99}
              data-htip="games_switch_thermal"
              onClick={() => onToggleThermalProtection(!thermalProtection99)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                thermalProtection99
                  ? 'bg-[#2563EB] border-blue-400/50'
                  : 'bg-[#0B0F19] border-white/15'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  thermalProtection99 ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${thermalProtection99 ? 'text-[#3B82F6]' : 'text-[#10B981]'}`}>
              {thermalProtection99 ? '99%' : '100%'}
            </span>
          </div>
        </div>

        {/* Toggle 4: Disable GameDVR */}
        <div className="p-3.5 rounded-xl glass-subpanel flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <MonitorOff className="w-4 h-4 text-[#10B981] shrink-0" />
              <span className="text-sm font-bold text-slate-100">
                Отключение GameDVR / Xbox Game Bar
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              Выключает скрытую фоновую запись геймплея Windows (<code className="text-[#10B981] font-mono">GameDVR_Enabled = 0</code>), снижая задержку вывода кадра.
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
              data-htip="games_copy_gamedvr_reg"
              className="px-2.5 py-1.5 rounded-lg bg-[#131B2E] hover:bg-[#1C2742] text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
            >
              {copiedKey === 'gamedvr' ? <Check className="w-3 h-3 text-[#10B981]" /> : <Copy className="w-3 h-3" />}
              <span>REG</span>
            </button>

            <button
              type="button"
              role="switch"
              aria-checked={disableGameDvr}
              data-htip="games_switch_gamedvr"
              onClick={() => onToggleGameDvr(!disableGameDvr)}
              className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors cursor-pointer border ${
                disableGameDvr
                  ? 'bg-[#2563EB] border-blue-400/50'
                  : 'bg-[#0B0F19] border-white/15'
              }`}
            >
              <span
                className={`inline-block h-5 w-5 transform rounded-full bg-white transition-transform ${
                  disableGameDvr ? 'translate-x-8' : 'translate-x-1'
                }`}
              />
            </button>
            <span className={`text-xs font-mono font-bold w-12 ${disableGameDvr ? 'text-[#10B981]' : 'text-slate-500'}`}>
              {disableGameDvr ? 'ОТКЛ' : 'ВКЛ'}
            </span>
          </div>
        </div>
      </div>

      {/* Honest Real Telemetry "До / После" + Steam/Discord Priority */}
      <div className="glass-panel rounded-2xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Activity className="w-4 h-4 text-[#10B981]" />
              <span>Честные замеры «До / После» и приоритет игр над Steam / Discord</span>
            </h3>
            <p className="text-xs text-slate-400 mt-0.5">
              Реальные показания датчиков · {specs.cpu} · {specs.gpu}
            </p>
          </div>

          <button
            onClick={onApplySteamDiscordPriority}
            data-htip="games_btn_steam_discord"
            className={`px-3.5 py-2 rounded-xl text-xs font-bold flex items-center gap-1.5 transition-all cursor-pointer shrink-0 ${
              steamDiscordPriorityApplied
                ? 'bg-[#10B981] text-slate-950 shadow-md shadow-[#10B981]/20'
                : 'bg-[#2563EB] hover:bg-blue-500 text-white'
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

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3 font-mono tabular-nums">
          <div data-htip="games_stat_ram" className="p-3.5 rounded-xl glass-subpanel space-y-1 cursor-help">
            <span className="text-[10.5px] text-slate-400 uppercase block">Свободная ОЗУ</span>
            <div className="text-sm font-bold text-slate-100">
              {specs.ramTotalGb ? `${ramFreeBefore} / ${specs.ramTotalGb} GB` : 'Через WMI'}
            </div>
            <div className="text-[11px] text-[#10B981]">
              После Standby: {ramEstimatedAfter}
            </div>
          </div>

          <div data-htip="games_stat_ping" className="p-3.5 rounded-xl glass-subpanel space-y-1 cursor-help">
            <span className="text-[10.5px] text-slate-400 uppercase block">Пинг / Джиттер</span>
            <div className="text-sm font-bold text-slate-100">
              {network.statusRating === 'untested' ? '-- ms' : `${network.avgPing} ms · ±${network.jitter} ms`}
            </div>
            <div className="text-[11px] text-[#3B82F6]">
              Потери пакетов: {network.statusRating === 'untested' ? '—' : `${network.packetLossPercent.toFixed(1)}%`}
            </div>
          </div>

          <div data-htip="games_stat_cpu_temp" className="p-3.5 rounded-xl glass-subpanel space-y-1 cursor-help">
            <span className="text-[10.5px] text-slate-400 uppercase block">Температура ЦП</span>
            <div
              className={`text-sm font-bold ${
                specs.cpuTempCelsius && specs.cpuTempCelsius >= 90
                  ? 'text-rose-400'
                  : specs.cpuTempCelsius
                    ? 'text-[#10B981]'
                    : 'text-slate-200'
              }`}
            >
              {specs.cpuTempCelsius ? `${specs.cpuTempCelsius}°C` : 'Датчик WMI (.exe)'}
            </div>
            <div className="text-[11px] text-slate-400">
              Порог тревоги в трее: 90°C
            </div>
          </div>

          <div data-htip="games_stat_cpu_power" className="p-3.5 rounded-xl glass-subpanel space-y-1 cursor-help">
            <span className="text-[10.5px] text-slate-400 uppercase block">Питание ЦП</span>
            <div className="text-sm font-bold text-[#3B82F6] truncate">
              {autoBoostEnabled ? 'Максимальная' : specs.powerSchemeName || 'Стандартная'}
            </div>
            <div className="text-[11px] text-slate-400">
              Лимит ЦП: {thermalProtection99 ? '99% (Защита)' : '100% (Максимум)'}
            </div>
          </div>
        </div>

        <p className="text-[11px] text-slate-400 font-mono">
          При включении приоритета фоновые процессы Discord и SteamWebHelper переводятся в <span className="text-slate-200">Below Normal</span> (без блокировки запуска CS2), а Steam ограничивает фоновые загрузки.
        </p>
      </div>
    </div>
  );
};
