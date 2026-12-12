import React from 'react';
import { BoundPcDevice, GoogleUserAccount } from '../types/boostlab';
import { GoogleLogoSvg } from './GoogleAuthModal';
import {
  LayoutDashboard,
  Gamepad2,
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
} from 'lucide-react';

export type SidebarNavKey =
  | 'overview'
  | 'games'
  | 'cs2'
  | 'network'
  | 'pc'
  | 'code'
  | 'scripts';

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
}) => {
  const selectedPc = boundPcs.find((p) => p.id === selectedPcId) || boundPcs[0];

  const navItems: {
    key: SidebarNavKey;
    label: string;
    icon: React.ComponentType<{ className?: string }>;
    badge?: string;
  }[] = [
    { key: 'overview', label: 'Обзор BoostLab', icon: LayoutDashboard },
    { key: 'games', label: 'Буст всех игр', icon: Gamepad2 },
    { key: 'cs2', label: 'Буст CS2 и FACEIT', icon: Target, badge: 'PRO' },
    { key: 'network', label: 'Буст сети и пинга', icon: Globe },
    { key: 'pc', label: 'Оптимизация ПК', icon: Zap },
    { key: 'code', label: 'Сборка .EXE', icon: Code2 },
    { key: 'scripts', label: 'Скачать для ПК', icon: Download },
  ];

  const handleNavClick = (key: SidebarNavKey) => {
    onSelectNav(key);
    onCloseMobile();
  };

  const sidebarContent = (
    <div className="h-full flex flex-col justify-between bg-[#131B2E]/85 backdrop-blur-xl border-r border-white/10 p-3.5 select-none">
      <div className="space-y-4 overflow-y-auto pr-0.5">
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

        {/* Account Block (Google OAuth + Bound PC Selector) */}
        <div className="rounded-xl bg-[#0B0F19]/75 border border-white/10 p-3 space-y-2.5">
          {!googleUser ? (
            <button
              onClick={onOpenGoogleAuth}
              className="w-full py-2.5 px-3 rounded-xl bg-white/95 hover:bg-white text-slate-900 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-sm"
            >
              <GoogleLogoSvg className="w-4 h-4 shrink-0" />
              <span className="whitespace-nowrap">Войти через Google</span>
            </button>
          ) : (
            <div className="space-y-2.5">
              <div className="flex items-center justify-between gap-2">
                <div className="flex items-center gap-2.5 min-w-0">
                  <div
                    className="w-8 h-8 rounded-full flex items-center justify-center text-xs font-bold text-white shrink-0 border border-white/15"
                    style={{ backgroundColor: googleUser.avatarColor }}
                  >
                    {googleUser.avatarInitials}
                  </div>
                  <div className="min-w-0">
                    <div className="text-xs font-bold text-slate-100 truncate">
                      {googleUser.name}
                    </div>
                    <div className="text-[10px] text-[#10B981] font-mono truncate">
                      Google Sync · Онлайн
                    </div>
                  </div>
                </div>
                <button
                  onClick={onSignOut}
                  title="Выйти из аккаунта"
                  className="p-1.5 rounded-lg text-slate-400 hover:text-rose-300 hover:bg-white/10 transition-colors cursor-pointer shrink-0"
                >
                  <LogOut className="w-3.5 h-3.5" />
                </button>
              </div>
            </div>
          )}

          {/* Bound PC Dropdown Selector (Available always so user can switch rigs or sync after login) */}
          <div className="space-y-1.5 pt-1 border-t border-white/10">
            <label className="text-[10px] font-mono uppercase tracking-wider text-slate-400 flex items-center justify-between">
              <span>Привязанный ПК</span>
              <span className={selectedPc?.online ? 'text-[#10B981]' : 'text-slate-500'}>
                {selectedPc?.online ? 'Онлайн' : 'Офлайн'}
              </span>
            </label>
            <div className="relative">
              <select
                value={selectedPcId}
                onChange={(e) => onSelectPc(e.target.value)}
                className="w-full appearance-none rounded-lg bg-[#131B2E] border border-white/10 hover:border-[#2563EB]/60 text-xs font-semibold text-slate-100 pl-2.5 pr-7 py-2 focus:outline-none focus:border-[#2563EB] cursor-pointer"
              >
                {boundPcs.map((pc) => (
                  <option key={pc.id} value={pc.id} className="bg-[#0B0F19] text-slate-100">
                    {pc.isLaptop ? '💻' : '🖥️'} {pc.label} • {pc.online ? 'Онлайн' : 'Офлайн'}
                  </option>
                ))}
              </select>
              <ChevronDown className="w-3.5 h-3.5 text-slate-400 pointer-events-none absolute right-2.5 top-1/2 -translate-y-1/2" />
            </div>

            {/* Hardware Spec Mini-Strip */}
            {selectedPc && (
              <div className="rounded-lg bg-[#131B2E]/65 border border-white/10 p-2 space-y-1 text-[10.5px] font-mono">
                <div className="flex items-center gap-1.5 text-slate-200 truncate" title={selectedPc.cpu}>
                  {selectedPc.isLaptop ? (
                    <Laptop className="w-3 h-3 text-[#2563EB] shrink-0" />
                  ) : (
                    <Monitor className="w-3 h-3 text-[#2563EB] shrink-0" />
                  )}
                  <span className="truncate">{selectedPc.cpu}</span>
                </div>
                <div className="text-slate-400 truncate" title={selectedPc.gpu}>
                  GPU: <span className="text-slate-200">{selectedPc.gpu}</span>
                </div>
                <div className="text-slate-400 truncate" title={selectedPc.ram}>
                  RAM: <span className="text-[#10B981]">{selectedPc.ram}</span>
                </div>
              </div>
            )}
          </div>
        </div>

        {/* Vertical Navigation */}
        <nav className="space-y-1" aria-label="Разделы BoostLab">
          {navItems.map((item) => {
            const Icon = item.icon;
            const isActive = activeNav === item.key;
            return (
              <button
                key={item.key}
                onClick={() => handleNavClick(item.key)}
                className={`w-full px-3 py-2.5 rounded-xl text-xs font-semibold flex items-center justify-between gap-2 transition-all cursor-pointer ${
                  isActive
                    ? 'bg-[#2563EB] text-white shadow-md shadow-[#2563EB]/25 border border-blue-400/30'
                    : 'text-slate-300 hover:text-white hover:bg-white/5 border border-transparent'
                }`}
              >
                <span className="flex items-center gap-2.5 min-w-0">
                  <Icon
                    className={`w-4 h-4 shrink-0 ${
                      isActive ? 'text-white' : 'text-slate-400'
                    }`}
                  />
                  <span className="truncate">{item.label}</span>
                </span>
                {item.badge && (
                  <span
                    className={`text-[9.5px] font-mono font-bold px-1.5 py-0.5 rounded ${
                      isActive
                        ? 'bg-white/20 text-white'
                        : 'bg-[#10B981]/15 text-[#10B981]'
                    }`}
                  >
                    {item.badge}
                  </span>
                )}
              </button>
            );
          })}
        </nav>
      </div>

      {/* Bottom Pinned Settings Button */}
      <div className="pt-3 border-t border-white/10">
        <button
          onClick={() => {
            onCloseMobile();
            onOpenSettings();
          }}
          className="w-full px-3 py-2.5 rounded-xl bg-[#0B0F19]/65 hover:bg-white/10 border border-white/10 text-xs font-semibold text-slate-200 flex items-center justify-between transition-all cursor-pointer"
        >
          <span className="flex items-center gap-2.5">
            <Settings className="w-4 h-4 text-slate-400" />
            <span>Настройки</span>
          </span>
          <span className="text-[10px] font-mono text-slate-400">WMI · GitHub</span>
        </button>
      </div>
    </div>
  );

  return (
    <>
      {/* Desktop Fixed Sidebar */}
      <aside className="hidden lg:block w-[272px] shrink-0 sticky top-0 h-screen">
        {sidebarContent}
      </aside>

      {/* Mobile Slide-Over Drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden flex">
          <div
            className="fixed inset-0 bg-black/70 backdrop-blur-xs"
            onClick={onCloseMobile}
          />
          <aside className="relative z-10 w-[280px] max-w-[85vw] h-full">
            {sidebarContent}
          </aside>
        </div>
      )}
    </>
  );
};
