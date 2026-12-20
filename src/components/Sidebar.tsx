import React from 'react';
import { BoundPcDevice, GoogleUserAccount } from '../types/boostlab';
import { ChangeLedgerEntry } from '../services/changeLedger';
import { GoogleLogoSvg } from './GoogleAuthModal';
import {
  LayoutDashboard,
  Target,
  Globe,
  Zap,
  Code2,
  Download,
  Settings,
  LogOut,
  Monitor,
  Laptop,
  ChevronDown,
  X,
  Compass,
  SlidersHorizontal,
  History,
} from 'lucide-react';

export type SidebarNavKey =
  | 'overview'
  | 'roadmap'
  | 'game_cs2'
  | 'network'
  | 'pc'
  | 'code'
  | 'scripts';

export interface SidebarSettingStatusItem {
  key: string;
  label: string;
  enabled: boolean;
  valueLabel?: string;
}

interface SidebarProps {
  activeNav: SidebarNavKey;
  onSelectNav: (nav: SidebarNavKey) => void;
  googleUser: GoogleUserAccount | null;
  onOpenGoogleAuth: () => void;
  onSignOut: () => void;
  boundPcs: BoundPcDevice[];
  selectedPcId: string;
  onSelectPc: (id: string) => void;
  onOpenSettings: () => void;
  mobileOpen: boolean;
  onCloseMobile: () => void;
  roadmapProgressLabel?: string;
  settingsStatusItems?: SidebarSettingStatusItem[];
  changeLedger?: ChangeLedgerEntry[];
  onOpenSettingsHistory?: () => void;
}

export const Sidebar: React.FC<SidebarProps> = ({
  activeNav,
  onSelectNav,
  googleUser,
  onOpenGoogleAuth,
  onSignOut,
  boundPcs,
  selectedPcId,
  onSelectPc,
  onOpenSettings,
  mobileOpen,
  onCloseMobile,
  roadmapProgressLabel,
  settingsStatusItems = [],
  changeLedger = [],
  onOpenSettingsHistory,
}) => {
  const enabledSettingsCount = settingsStatusItems.filter((item) => item.enabled).length;
  const recentLedgerEntries = [...changeLedger].reverse().slice(0, 3);
  const selectedPc = boundPcs.find((p) => p.id === selectedPcId) || boundPcs[0];

  // 3 clear pillars + Overview (no clutter)
  const mainNavItems: {
    key: SidebarNavKey;
    label: string;
    icon: React.ComponentType<{ className?: string }>;
    badge?: string;
    idleClass: string;
    activeClass: string;
    iconIdleClass: string;
  }[] = [
    {
      key: 'overview',
      label: 'Обзор (Всё в 1 клик)',
      icon: LayoutDashboard,
      idleClass: 'bg-[#0F1A30]/90 text-blue-200 border-[#1D4ED8]/50 hover:border-blue-400/70',
      activeClass: 'bg-[#1E40AF] text-white border-[#60A5FA] shadow-md shadow-blue-950/60',
      iconIdleClass: 'text-[#60A5FA]',
    },
    {
      key: 'pc',
      label: '⚡ 1. Буст ПК',
      icon: Zap,
      idleClass: 'bg-[#19122D]/90 text-violet-200 border-[#6D28D9]/55 hover:border-violet-400/75',
      activeClass: 'bg-[#5B21B6] text-white border-[#A78BFA] shadow-md shadow-violet-950/60',
      iconIdleClass: 'text-[#C4B5FD]',
    },
    {
      key: 'game_cs2',
      label: '🎯 2. Буст CS2',
      icon: Target,
      idleClass: 'bg-[#220F14]/90 text-rose-200 border-[#B91C1C]/55 hover:border-rose-400/75',
      activeClass: 'bg-[#7F1D1D] text-white border-[#F87171] shadow-md shadow-rose-950/60',
      iconIdleClass: 'text-[#F87171]',
    },
    {
      key: 'network',
      label: '🌐 3. Буст Сети',
      icon: Globe,
      idleClass: 'bg-[#0A1E26]/90 text-cyan-200 border-[#0E7490]/55 hover:border-cyan-400/75',
      activeClass: 'bg-[#155E75] text-white border-[#22D3EE] shadow-md shadow-cyan-950/60',
      iconIdleClass: 'text-[#22D3EE]',
    },
  ];

  const extraNavItems: {
    key: SidebarNavKey;
    label: string;
    icon: React.ComponentType<{ className?: string }>;
    badge?: string;
    idleClass: string;
    activeClass: string;
    iconIdleClass: string;
  }[] = [
    {
      key: 'roadmap',
      label: 'Шаги перед матчем',
      icon: Compass,
      badge: roadmapProgressLabel || '14',
      idleClass: 'bg-[#0D241C]/90 text-emerald-200 border-[#10B981]/50 hover:border-emerald-400/75',
      activeClass: 'bg-[#047857] text-white border-[#34D399] shadow-md shadow-emerald-950/60',
      iconIdleClass: 'text-[#34D399]',
    },
    {
      key: 'scripts',
      label: 'Скачать .EXE для ПК',
      icon: Download,
      idleClass: 'bg-[#0D241C]/85 text-emerald-200 border-[#059669]/55 hover:border-emerald-400/75',
      activeClass: 'bg-[#047857] text-white border-[#34D399] shadow-md shadow-emerald-950/60',
      iconIdleClass: 'text-[#34D399]',
    },
    {
      key: 'code',
      label: 'Код .EXE (.NET 8)',
      icon: Code2,
      idleClass: 'bg-[#0B2422]/85 text-teal-200 border-[#0F766E]/55 hover:border-teal-400/75',
      activeClass: 'bg-[#0F766E] text-white border-[#5EEAD4] shadow-md shadow-teal-950/60',
      iconIdleClass: 'text-[#5EEAD4]',
    },
  ];

  const handleNavClick = (key: SidebarNavKey) => {
    onSelectNav(key);
    onCloseMobile();
  };

  const sidebarContent = (
    <div className="h-full flex flex-col justify-between bg-[#111827]/95 backdrop-blur-xl border-r border-white/10 p-3.5 select-none">
      <div className="space-y-3.5 overflow-y-auto pr-0.5">
        {/* Top Brand Logo */}
        <div className="flex items-center justify-between px-1 pt-0.5">
          <div className="flex items-center gap-2.5">
            <div className="w-8 h-8 rounded-xl bg-gradient-to-br from-[#2563EB] to-[#10B981] flex items-center justify-center shadow-lg shadow-[#2563EB]/25 border border-white/15">
              <Zap className="w-4.5 h-4.5 text-white fill-white" />
            </div>
            <div>
              <div className="text-sm font-extrabold tracking-tight text-white leading-none flex items-center gap-1.5">
                <span>BoostLab</span>
                <span className="text-[10px] font-mono text-[#10B981] font-semibold">v1.5</span>
              </div>
              <div className="text-[10px] font-mono text-slate-400 mt-1">
                CS2 CompReady Engine
              </div>
            </div>
          </div>

          <button
            onClick={onCloseMobile}
            className="lg:hidden w-7 h-7 rounded-lg flex items-center justify-center text-slate-400 hover:text-white hover:bg-white/10 cursor-pointer"
            aria-label="Закрыть меню"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Account Block (Google OAuth + Register + Remember Me/Password) */}
        <div className="rounded-xl bg-[#0B0F19]/85 border border-[#2563EB]/45 p-3 space-y-2.5">
          {!googleUser ? (
            <button
              onClick={onOpenGoogleAuth}
              data-htip="sidebar_google_auth"
              className="w-full py-2.5 px-3 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-sm border border-blue-400/50"
            >
              <GoogleLogoSvg className="w-4 h-4 shrink-0 bg-white rounded-full p-0.5" />
              <span className="whitespace-nowrap">Войти / Регистрация (Google)</span>
            </button>
          ) : (
            <div className="space-y-2">
              <div className="flex items-center justify-between gap-2">
                <div className="flex items-center gap-2.5 min-w-0">
                  <div
                    className="w-8 h-8 rounded-full flex items-center justify-center text-xs font-bold text-white shrink-0 border border-white/15"
                    style={{ backgroundColor: googleUser.avatarColor }}
                  >
                    {googleUser.avatarInitials}
                  </div>
                  <div className="min-w-0">
                    <div className="text-xs font-bold text-white break-words">
                      {googleUser.name} · <span className="text-[#60A5FA]">{googleUser.provider || 'Google'}</span>
                    </div>
                    <div className="text-[10.5px] text-[#34D399] font-mono break-all">
                      {googleUser.email}
                    </div>
                  </div>
                </div>
                <button
                  onClick={onSignOut}
                  data-htip-title="Выйти из профиля"
                  data-htip-desc="Отключает ваш профиль на этом устройстве. Настройки самого компьютера останутся прежними."
                  className="p-1.5 rounded-lg text-rose-300 hover:text-rose-200 hover:bg-rose-950/40 transition-colors cursor-pointer shrink-0"
                >
                  <LogOut className="w-3.5 h-3.5" />
                </button>
              </div>
              <button
                onClick={onOpenGoogleAuth}
                data-htip="sidebar_google_auth"
                className="w-full py-1.5 px-2.5 rounded-lg bg-[#172554]/80 hover:bg-[#1E3A8A] border border-blue-400/35 text-[11px] font-semibold text-blue-200 cursor-pointer transition-colors"
              >
                👤 Сменить аккаунт / Настройки входа
              </button>
            </div>
          )}

          {/* Bound PC Selector & Full Unclipped Hardware Specs */}
          <div className="space-y-1.5 pt-2 border-t border-white/10">
            <label className="text-[10px] font-mono uppercase tracking-wider text-slate-400 flex items-center justify-between">
              <span>Ваше устройство</span>
              <span className={selectedPc?.online ? 'text-[#10B981] font-bold' : 'text-slate-500'}>
                {selectedPc?.online ? '● Онлайн' : 'Офлайн'}
              </span>
            </label>
            <div className="relative">
              <select
                value={selectedPcId}
                onChange={(e) => onSelectPc(e.target.value)}
                data-htip="sidebar_device_select"
                className="w-full appearance-none rounded-lg bg-[#131B2E] border border-white/15 hover:border-[#2563EB]/60 text-xs font-semibold text-white pl-2.5 pr-7 py-2 focus:outline-none focus:border-[#2563EB] cursor-pointer"
              >
                {boundPcs.map((pc) => (
                  <option key={pc.id} value={pc.id} className="bg-[#0B0F19] text-slate-100">
                    {pc.isLaptop ? '💻' : '🖥️'} {pc.label} • {pc.online ? 'Онлайн' : 'Офлайн'}
                  </option>
                ))}
              </select>
              <ChevronDown className="w-3.5 h-3.5 text-slate-400 pointer-events-none absolute right-2.5 top-1/2 -translate-y-1/2" />
            </div>

            {/* Full Hardware Spec Strip — NO truncation */}
            {selectedPc && (
              <div
                data-htip="sidebar_device_specs"
                className="rounded-lg bg-[#131B2E]/85 border border-white/10 p-2.5 space-y-1.5 text-[11px] font-mono leading-snug"
              >
                <div className="flex items-start gap-1.5 text-slate-100 break-words">
                  {selectedPc.isLaptop ? (
                    <Laptop className="w-3.5 h-3.5 text-[#60A5FA] shrink-0 mt-0.5" />
                  ) : (
                    <Monitor className="w-3.5 h-3.5 text-[#60A5FA] shrink-0 mt-0.5" />
                  )}
                  <span className="break-words">{selectedPc.cpu}</span>
                </div>
                <div className="text-slate-400 break-words">
                  GPU: <span className="text-blue-200">{selectedPc.gpu}</span>
                </div>
                <div className="text-slate-400 break-words">
                  RAM: <span className="text-[#34D399] font-semibold">{selectedPc.ram}</span>
                </div>
              </div>
            )}
          </div>
        </div>

        {/* Vertical Navigation — Overview + 3 Core Pillars */}
        <nav className="space-y-1.5" aria-label="Основные разделы BoostLab">
          {mainNavItems.map((item) => {
            const Icon = item.icon;
            const isActive = activeNav === item.key;
            return (
              <button
                key={item.key}
                onClick={() => handleNavClick(item.key)}
                data-htip={`nav_${item.key}`}
                className={`w-full px-3 py-2.5 rounded-xl text-xs font-bold flex items-center justify-between gap-2 transition-all cursor-pointer border ${
                  isActive ? item.activeClass : item.idleClass
                }`}
              >
                <span className="flex items-center gap-2.5 min-w-0 text-left">
                  <Icon
                    className={`w-4 h-4 shrink-0 ${
                      isActive ? 'text-white' : item.iconIdleClass
                    }`}
                  />
                  <span>{item.label}</span>
                </span>
              </button>
            );
          })}
        </nav>

        {/* Live Settings Status Menu (real enabled toggles + recorded changes) */}
        <details
          open
          className="rounded-xl bg-[#0B0F19]/80 border border-[#2563EB]/30 p-2.5"
        >
          <summary className="px-1 py-0.5 text-[11px] font-bold text-slate-200 hover:text-white cursor-pointer select-none flex items-center justify-between gap-2">
            <span className="flex items-center gap-1.5 min-w-0">
              <SlidersHorizontal className="w-3.5 h-3.5 text-[#60A5FA] shrink-0" />
              <span className="truncate">Статус настроек</span>
            </span>
            <span className="text-[10px] font-mono font-semibold text-[#34D399] shrink-0">
              {enabledSettingsCount}/{settingsStatusItems.length} · {changeLedger.length} изм.
            </span>
          </summary>

          <div className="pt-2.5 space-y-2.5">
            {settingsStatusItems.length > 0 && (
              <div className="space-y-1">
                {settingsStatusItems.map((item) => (
                  <div
                    key={item.key}
                    className="flex items-center justify-between gap-2 px-1.5 py-1 rounded-lg bg-[#131B2E]/65 border border-white/5 text-[11px]"
                  >
                    <span className="flex items-center gap-1.5 min-w-0 text-slate-200">
                      <span
                        className={`w-1.5 h-1.5 rounded-full shrink-0 ${
                          item.enabled ? 'bg-[#10B981]' : 'bg-slate-500'
                        }`}
                      />
                      <span className="truncate">{item.label}</span>
                    </span>
                    <span
                      className={`text-[10px] font-mono font-semibold shrink-0 ${
                        item.enabled ? 'text-[#34D399]' : 'text-slate-400'
                      }`}
                    >
                      {item.valueLabel ?? (item.enabled ? 'Вкл' : 'Выкл')}
                    </span>
                  </div>
                ))}
              </div>
            )}

            <div className="pt-2 border-t border-white/10 space-y-1.5">
              <div className="flex items-center justify-between px-1 text-[10px] font-mono uppercase tracking-wider text-slate-400">
                <span className="flex items-center gap-1">
                  <History className="w-3 h-3 text-[#60A5FA]" />
                  <span>Изменено</span>
                </span>
                <span className="text-blue-300 font-bold">{changeLedger.length}</span>
              </div>

              {recentLedgerEntries.length === 0 ? (
                <div className="px-1.5 py-1.5 rounded-lg bg-[#131B2E]/45 border border-white/5 text-[10.5px] text-slate-400 leading-snug">
                  Пока нет записанных изменений.
                </div>
              ) : (
                <div className="space-y-1">
                  {recentLedgerEntries.map((entry) => (
                    <div
                      key={entry.id}
                      className="px-1.5 py-1 rounded-lg bg-[#131B2E]/60 border border-white/5 text-[10px] leading-snug"
                    >
                      <div className="flex items-center justify-between gap-1 text-slate-200 font-semibold">
                        <span className="truncate">{entry.setting}</span>
                        <span className="text-[9.5px] font-mono text-slate-500 shrink-0">
                          {entry.displayTime}
                        </span>
                      </div>
                      <div className="text-slate-400 font-mono break-words mt-0.5">
                        {entry.beforeValue} →{' '}
                        <span className={entry.reverted ? 'text-amber-300' : 'text-[#34D399]'}>
                          {entry.afterValue}
                        </span>
                      </div>
                    </div>
                  ))}
                </div>
              )}

              {onOpenSettingsHistory && (
                <button
                  onClick={() => {
                    onOpenSettingsHistory();
                    onCloseMobile();
                  }}
                  className="w-full py-1.5 px-2 rounded-lg bg-[#172554]/65 hover:bg-[#1E3A8A]/80 border border-blue-400/25 text-[10.5px] font-semibold text-blue-200 transition-colors cursor-pointer text-center"
                >
                  Открыть журнал изменений →
                </button>
              )}
            </div>
          </div>
        </details>

        {/* Secondary Tools Collapsed by Default */}
        <details
          open={activeNav === 'roadmap' || activeNav === 'scripts' || activeNav === 'code'}
          className="rounded-xl bg-[#0B0F19]/65 border border-white/10 p-2"
        >
          <summary className="px-1.5 py-1 text-[11px] font-semibold text-slate-400 hover:text-slate-200 cursor-pointer select-none flex items-center justify-between">
            <span>Дополнительно (.EXE, шаги)</span>
            <ChevronDown className="w-3.5 h-3.5" />
          </summary>
          <div className="space-y-1.5 pt-2">
            {extraNavItems.map((item) => {
              const Icon = item.icon;
              const isActive = activeNav === item.key;
              return (
                <button
                  key={item.key}
                  onClick={() => handleNavClick(item.key)}
                  data-htip={`nav_${item.key}`}
                  className={`w-full px-2.5 py-2 rounded-lg text-[11.5px] font-semibold flex items-center justify-between gap-2 transition-all cursor-pointer border ${
                    isActive ? item.activeClass : item.idleClass
                  }`}
                >
                  <span className="flex items-center gap-2 min-w-0 text-left">
                    <Icon
                      className={`w-3.5 h-3.5 shrink-0 ${
                        isActive ? 'text-white' : item.iconIdleClass
                      }`}
                    />
                    <span>{item.label}</span>
                  </span>
                  {item.badge && (
                    <span
                      className={`text-[9.5px] font-mono font-bold px-1.5 py-0.5 rounded shrink-0 ${
                        isActive
                          ? 'bg-white/25 text-white'
                          : 'bg-[#10B981]/20 text-[#34D399]'
                      }`}
                    >
                      {item.badge}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        </details>
      </div>

      {/* Bottom Pinned Settings Button */}
      <div className="pt-3 border-t border-white/10">
        <button
          onClick={() => {
            onCloseMobile();
            onOpenSettings();
          }}
          data-htip="sidebar_settings"
          className="w-full px-3 py-2.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 border border-white/15 text-xs font-semibold text-slate-200 flex items-center justify-between transition-all cursor-pointer"
        >
          <span className="flex items-center gap-2.5">
            <Settings className="w-4 h-4 text-slate-300" />
            <span>Настройки</span>
          </span>
          <span className="text-[10px] font-mono text-slate-400">WMI · GitHub</span>
        </button>
      </div>
    </div>
  );

  return (
    <>
      {/* Desktop Wide Fixed Sidebar */}
      <aside className="hidden lg:block w-[320px] shrink-0 sticky top-0 h-screen">
        {sidebarContent}
      </aside>

      {/* Mobile Slide-Over Drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden flex">
          <div
            className="fixed inset-0 bg-black/70 backdrop-blur-xs"
            onClick={onCloseMobile}
          />
          <aside className="relative z-10 w-[320px] max-w-[90vw] h-full">
            {sidebarContent}
          </aside>
        </div>
      )}
    </>
  );
};
