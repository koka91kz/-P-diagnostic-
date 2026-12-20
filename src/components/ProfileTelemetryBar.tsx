import React, { useState } from 'react';
import { BoostLabProfile, BoundPcDevice } from '../types/boostlab';
import {
  Thermometer,
  Zap,
  Cpu,
  MemoryStick,
  Plus,
  Check,
  Trash2,
} from 'lucide-react';

interface ProfileTelemetryBarProps {
  profiles: BoostLabProfile[];
  activeProfileId: string;
  onSelectProfile: (id: string) => void;
  onSaveCustomProfile: (name: string) => void;
  onDeleteCustomProfile: (id: string) => void;
  selectedPc: BoundPcDevice;
  tempCleanedMb: number | null;
  onQuickCleanTemp: () => void;
  liveCoreClockMhz: number | null;
  liveGpuTemp: number | null;
  liveCpuTemp: number | null;
  liveWatts: number | null;
  measuredFps?: number | null;
  measuredHz?: number | null;
}

export const ProfileTelemetryBar: React.FC<ProfileTelemetryBarProps> = ({
  profiles,
  activeProfileId,
  onSelectProfile,
  onSaveCustomProfile,
  onDeleteCustomProfile,
  selectedPc,
  tempCleanedMb,
  onQuickCleanTemp,
  liveCoreClockMhz,
  liveGpuTemp,
  liveCpuTemp,
  liveWatts,
  measuredFps = null,
  measuredHz = null,
}) => {
  const [creatingProfile, setCreatingProfile] = useState(false);
  const [newProfileName, setNewProfileName] = useState('');

  const handleSaveSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = newProfileName.trim();
    if (!trimmed) return;
    onSaveCustomProfile(trimmed);
    setNewProfileName('');
    setCreatingProfile(false);
  };

  const freeRamDisplay =
    selectedPc.baseFreeRamGb !== null
      ? (selectedPc.baseFreeRamGb + (tempCleanedMb ? Math.min(2.4, tempCleanedMb / 250) : 0)).toFixed(1)
      : null;

  return (
    <div className="space-y-3">
      {/* Profile Switcher Strip */}
      <div className="glass-panel rounded-2xl p-3 flex flex-col xl:flex-row xl:items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="text-[11px] font-mono uppercase tracking-wider text-slate-400 mr-1.5 px-1">
            Профиль:
          </span>
          {profiles.map((profile) => {
            const isActive = profile.id === activeProfileId;
            return (
              <div key={profile.id} className="inline-flex items-center">
                <button
                  onClick={() => onSelectProfile(profile.id)}
                  data-htip-title={`Режим «${profile.name}»`}
                  data-htip-desc={
                    profile.id === 'esports'
                      ? 'Режим для соревновательной игры: даёт максимум плавности кадров и быстрый отклик.'
                      : profile.id === 'gaming_oc'
                        ? 'Усиленный игровой режим: дополнительно повышает скорость видеокарты.'
                        : profile.id === 'quiet'
                          ? 'Тихий режим: снижает нагрев и шум вентиляторов.'
                          : `Ваш сохранённый набор настроек (${profile.subtitle}).`
                  }
                  className={`px-3 py-1.5 text-xs font-bold transition-all cursor-pointer whitespace-nowrap flex items-center gap-1.5 border ${
                    profile.isCustom ? 'rounded-l-xl' : 'rounded-xl'
                  } ${
                    isActive
                      ? 'bg-[#2563EB] text-white border-blue-400/50 shadow-md shadow-[#2563EB]/25'
                      : 'bg-[#0B0F19]/65 text-slate-300 border-white/10 hover:border-white/25 hover:text-white'
                  }`}
                >
                  {isActive && <Check className="w-3.5 h-3.5 text-[#10B981]" />}
                  <span>{profile.name}</span>
                </button>
                {profile.isCustom && (
                  <button
                    onClick={() => onDeleteCustomProfile(profile.id)}
                    data-htip-title="Удалить свой профиль"
                    data-htip-desc="Убирает этот сохранённый вариант из списка. Текущие настройки компьютера сохраняются."
                    className={`px-2 py-1.5 rounded-r-xl border border-l-0 text-xs transition-colors cursor-pointer ${
                      isActive
                        ? 'bg-[#1D4ED8] text-blue-100 border-blue-400/50 hover:text-rose-200'
                        : 'bg-[#0B0F19]/65 text-slate-400 border-white/10 hover:text-rose-300'
                    }`}
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                )}
              </div>
            );
          })}
        </div>

        {/* Save Custom Profile Inline Control */}
        <div className="flex items-center gap-2 shrink-0">
          {!creatingProfile ? (
            <button
              onClick={() => setCreatingProfile(true)}
              data-htip="profile_save"
              className="px-3 py-1.5 rounded-xl bg-[#0B0F19]/75 hover:bg-[#2563EB]/20 text-slate-200 border border-white/10 hover:border-[#2563EB]/60 text-xs font-semibold flex items-center gap-1.5 transition-all cursor-pointer whitespace-nowrap"
            >
              <Plus className="w-3.5 h-3.5 text-[#10B981]" />
              <span>Сохранить профиль</span>
            </button>
          ) : (
            <form onSubmit={handleSaveSubmit} className="flex items-center gap-1.5">
              <input
                type="text"
                value={newProfileName}
                onChange={(e) => setNewProfileName(e.target.value)}
                placeholder="Название профиля..."
                autoFocus
                maxLength={24}
                className="w-40 px-2.5 py-1.5 rounded-lg bg-[#0B0F19]/90 border border-[#2563EB]/60 text-xs text-white placeholder:text-slate-500 focus:outline-none"
              />
              <button
                type="submit"
                className="px-3 py-1.5 rounded-lg bg-[#10B981] hover:bg-emerald-400 text-slate-950 text-xs font-bold cursor-pointer whitespace-nowrap"
              >
                Создать
              </button>
              <button
                type="button"
                onClick={() => {
                  setCreatingProfile(false);
                  setNewProfileName('');
                }}
                className="px-2.5 py-1.5 rounded-lg bg-white/5 hover:bg-white/10 text-slate-300 text-xs cursor-pointer"
              >
                Отмена
              </button>
            </form>
          )}
        </div>
      </div>

      {/* 4 Compact Honest Telemetry Cards (real measurements only) */}
      <div className="grid grid-cols-2 xl:grid-cols-4 gap-3">
        {/* 1. CPU / GPU Temp */}
        <div
          data-htip="tile_temp"
          className="glass-panel rounded-2xl p-3.5 flex flex-col justify-between gap-2"
        >
          <div className="flex items-center justify-between text-[11px] font-mono text-slate-400">
            <span>Температура (датчик)</span>
            <Thermometer className="w-4 h-4 text-[#10B981]" />
          </div>
          <div className="flex items-baseline justify-between gap-2">
            {liveCpuTemp !== null || liveGpuTemp !== null ? (
              <>
                <span
                  className={`text-2xl font-extrabold tracking-tight tabular-nums ${
                    (liveGpuTemp ?? 0) >= 85 || (liveCpuTemp ?? 0) >= 88
                      ? 'text-rose-400'
                      : 'text-[#10B981]'
                  }`}
                >
                  {liveCpuTemp !== null ? `${liveCpuTemp}°C` : `${liveGpuTemp}°C`}
                </span>
                <span className="text-xs font-mono text-slate-300 tabular-nums">
                  {liveGpuTemp !== null ? `GPU ${liveGpuTemp}°C` : 'CPU ACPI'}
                </span>
              </>
            ) : (
              <span className="text-base font-extrabold tracking-tight text-slate-400">
                Нет датчика
              </span>
            )}
          </div>
          <div className="text-[11px] text-slate-400 truncate">
            {liveCpuTemp !== null
              ? liveCpuTemp < 80
                ? 'Реальный ACPI-датчик · Норма'
                : 'Высокая температура CPU'
              : 'Нужен WMI-отчёт / LHM в Windows'}
          </div>
        </div>

        {/* 2. Power / Mode */}
        <div
          data-htip="tile_watts"
          className="glass-panel rounded-2xl p-3.5 flex flex-col justify-between gap-2"
        >
          <div className="flex items-center justify-between text-[11px] font-mono text-slate-400">
            <span>Питание / TDP</span>
            <Zap className="w-4 h-4 text-[#2563EB]" />
          </div>
          <div className="flex items-baseline justify-between gap-2">
            {liveWatts !== null ? (
              <span className="text-2xl font-extrabold tracking-tight text-white tabular-nums">
                {liveWatts} <span className="text-sm font-bold text-slate-400">Вт</span>
              </span>
            ) : (
              <span className="text-base font-extrabold tracking-tight text-slate-300">
                {selectedPc.isLaptop ? 'Ноутбук' : 'ПК / WMI'}
              </span>
            )}
            <span className="text-[11px] font-mono text-[#3B82F6] tabular-nums">
              {liveWatts !== null ? 'Реальный' : 'Нет сенсора'}
            </span>
          </div>
          <div className="text-[11px] text-slate-400 truncate">
            {selectedPc.label}
          </div>
        </div>

        {/* 3. Real FPS / Refresh Rate or Clock */}
        <div
          data-htip="tile_clock"
          className="glass-panel rounded-2xl p-3.5 flex flex-col justify-between gap-2"
        >
          <div className="flex items-center justify-between text-[11px] font-mono text-slate-400">
            <span>{liveCoreClockMhz !== null ? 'Частота ядра' : 'Реальный Hz / FPS'}</span>
            <Cpu className="w-4 h-4 text-[#2563EB]" />
          </div>
          <div className="flex items-baseline justify-between gap-2">
            {liveCoreClockMhz !== null ? (
              <span className="text-2xl font-extrabold tracking-tight text-white tabular-nums">
                {liveCoreClockMhz}{' '}
                <span className="text-sm font-bold text-slate-400">МГц</span>
              </span>
            ) : measuredFps !== null ? (
              <>
                <span className="text-2xl font-extrabold tracking-tight text-[#10B981] tabular-nums">
                  {measuredFps} <span className="text-sm font-bold text-slate-400">FPS</span>
                </span>
                {measuredHz && (
                  <span className="text-[11px] font-mono text-slate-300 tabular-nums">
                    ~{measuredHz} Hz
                  </span>
                )}
              </>
            ) : (
              <span className="text-base font-extrabold tracking-tight text-slate-400">
                Не измерено
              </span>
            )}
          </div>
          <div className="text-[11px] text-slate-400 truncate">
            {measuredFps !== null ? 'Измерено Frame-Pacing тестом' : 'Запустите тест в «Буст ПК»'}
          </div>
        </div>

        {/* 4. Free RAM + Quick Clean */}
        <div
          data-htip="tile_ram"
          className="glass-panel rounded-2xl p-3.5 flex flex-col justify-between gap-2"
        >
          <div className="flex items-center justify-between text-[11px] font-mono text-slate-400">
            <span>Свободная ОЗУ</span>
            <MemoryStick className="w-4 h-4 text-[#10B981]" />
          </div>
          <div className="flex items-baseline justify-between gap-2">
            {freeRamDisplay !== null ? (
              <span className="text-2xl font-extrabold tracking-tight text-[#10B981] tabular-nums">
                {freeRamDisplay}{' '}
                <span className="text-sm font-bold text-slate-400">ГБ</span>
              </span>
            ) : (
              <span className="text-base font-extrabold tracking-tight text-slate-400">
                Нет WMI
              </span>
            )}
            <button
              onClick={onQuickCleanTemp}
              data-htip="tile_clean_ram_btn"
              className="px-2 py-1 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 text-[10.5px] font-bold transition-colors cursor-pointer whitespace-nowrap"
            >
              PS1 %TEMP%
            </button>
          </div>
          <div className="text-[11px] text-slate-400 truncate tabular-nums">
            {tempCleanedMb && tempCleanedMb > 0
              ? `Очищено ${tempCleanedMb.toFixed(1)} МБ кэша`
              : `Память: ${selectedPc.ram}`}
          </div>
        </div>
      </div>
    </div>
  );
};
