import React, { useState } from 'react';
import { GoogleUserAccount } from '../types/boostlab';
import { X, ShieldCheck, ArrowRight, Mail, Trash2 } from 'lucide-react';

interface GoogleAuthModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSelectAccount: (account: GoogleUserAccount) => void;
}

const SAVED_ACCOUNTS_KEY = 'boostlab_saved_google_accounts_v1';

function loadSavedAccounts(): GoogleUserAccount[] {
  try {
    const raw = localStorage.getItem(SAVED_ACCOUNTS_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

export const GoogleLogoSvg: React.FC<{ className?: string }> = ({ className = 'w-4 h-4' }) => (
  <svg viewBox="0 0 24 24" className={className} aria-hidden="true">
    <path
      fill="#EA4335"
      d="M12 5.04c1.68 0 3.18.58 4.37 1.71l3.27-3.27C17.65 1.63 15.08.6 12 .6 7.36.6 3.35 3.26 1.4 7.13l3.82 2.96C6.12 7.21 8.82 5.04 12 5.04z"
    />
    <path
      fill="#4285F4"
      d="M23.49 12.27c0-.79-.07-1.55-.2-2.27H12v4.51h6.47c-.29 1.48-1.14 2.74-2.4 3.58l3.7 2.87c2.16-1.99 3.72-4.93 3.72-8.69z"
    />
    <path
      fill="#FBBC05"
      d="M5.22 14.91c-.23-.69-.36-1.43-.36-2.19s.13-1.5.36-2.19L1.4 7.57C.51 9.35 0 11.36 0 13.5c0 2.14.51 4.15 1.4 5.93l3.82-2.96z"
    />
    <path
      fill="#34A853"
      d="M12 24c3.24 0 5.95-1.07 7.93-2.91l-3.7-2.87c-1.08.73-2.46 1.16-4.23 1.16-3.18 0-5.88-2.17-6.84-5.05l-3.82 2.96C3.35 21.34 7.36 24 12 24z"
    />
  </svg>
);

export const GoogleAuthModal: React.FC<GoogleAuthModalProps> = ({
  isOpen,
  onClose,
  onSelectAccount,
}) => {
  const [customEmail, setCustomEmail] = useState('');
  const [customName, setCustomName] = useState('');
  const [savedAccounts, setSavedAccounts] = useState<GoogleUserAccount[]>(() => loadSavedAccounts());

  if (!isOpen) return null;

  const handleCustomSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const cleanEmail = customEmail.trim();
    if (!cleanEmail) return;
    const normalizedEmail = cleanEmail.includes('@') ? cleanEmail : `${cleanEmail}@gmail.com`;
    const displayName =
      customName.trim() ||
      normalizedEmail
        .split('@')[0]
        .replace(/[._-]/g, ' ')
        .replace(/\b\w/g, (c) => c.toUpperCase());
    const words = displayName.split(/\s+/).filter(Boolean);
    const initials =
      words.length >= 2
        ? `${words[0][0]}${words[1][0]}`.toUpperCase()
        : displayName.slice(0, 2).toUpperCase();

    const account: GoogleUserAccount = {
      id: `acc_${Date.now()}`,
      name: displayName,
      email: normalizedEmail,
      avatarInitials: initials || 'BL',
      avatarColor: '#2563EB',
    };

    const nextSaved = [
      account,
      ...savedAccounts.filter((a) => a.email.toLowerCase() !== normalizedEmail.toLowerCase()),
    ].slice(0, 4);
    setSavedAccounts(nextSaved);
    try {
      localStorage.setItem(SAVED_ACCOUNTS_KEY, JSON.stringify(nextSaved));
    } catch {
      // ignore storage errors
    }

    onSelectAccount(account);
    setCustomEmail('');
    setCustomName('');
    onClose();
  };

  const handleRemoveSaved = (email: string) => {
    const next = savedAccounts.filter((a) => a.email !== email);
    setSavedAccounts(next);
    try {
      localStorage.setItem(SAVED_ACCOUNTS_KEY, JSON.stringify(next));
    } catch {
      // ignore
    }
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/75 backdrop-blur-md flex items-center justify-center p-4">
      <div className="w-full max-w-md rounded-2xl bg-[#131B2E]/95 backdrop-blur-xl border border-white/10 shadow-2xl overflow-hidden">
        <div className="px-5 py-4 border-b border-white/10 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="w-8 h-8 rounded-lg bg-white/10 border border-white/10 flex items-center justify-center">
              <GoogleLogoSvg className="w-4.5 h-4.5" />
            </div>
            <div>
              <h3 className="text-sm font-bold text-slate-100">Вход через Google</h3>
              <p className="text-[11px] text-slate-400">
                Синхронизация профилей ПК и кривых V/F в BoostLab
              </p>
            </div>
          </div>
          <button
            onClick={onClose}
            className="w-7 h-7 rounded-lg flex items-center justify-center text-slate-400 hover:text-slate-100 hover:bg-white/10 transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="p-5 space-y-4">
          {savedAccounts.length > 0 && (
            <div className="space-y-2">
              <span className="text-[11px] font-medium text-slate-400 block">
                Ваши сохранённые аккаунты:
              </span>
              {savedAccounts.map((acc) => (
                <div
                  key={acc.id}
                  className="w-full p-3 rounded-xl bg-[#0B0F19]/75 hover:bg-[#2563EB]/15 border border-white/10 hover:border-[#2563EB]/60 flex items-center justify-between gap-2 transition-all group"
                >
                  <button
                    type="button"
                    onClick={() => {
                      onSelectAccount(acc);
                      onClose();
                    }}
                    className="flex-1 flex items-center justify-between gap-3 min-w-0 text-left cursor-pointer"
                  >
                    <div className="flex items-center gap-3 min-w-0">
                      <div
                        className="w-9 h-9 rounded-full flex items-center justify-center text-xs font-bold text-white shrink-0 border border-white/15"
                        style={{ backgroundColor: acc.avatarColor }}
                      >
                        {acc.avatarInitials}
                      </div>
                      <div className="min-w-0">
                        <div className="text-xs font-bold text-slate-100 truncate">{acc.name}</div>
                        <div className="text-[11px] text-slate-400 truncate font-mono">{acc.email}</div>
                      </div>
                    </div>
                    <ArrowRight className="w-4 h-4 text-slate-500 group-hover:text-[#2563EB] transition-colors shrink-0" />
                  </button>
                  <button
                    type="button"
                    onClick={() => handleRemoveSaved(acc.email)}
                    className="p-1.5 rounded-lg text-slate-500 hover:text-rose-400 hover:bg-white/10 transition-colors cursor-pointer shrink-0"
                    title="Удалить из списка"
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                </div>
              ))}
            </div>
          )}

          <form
            onSubmit={handleCustomSubmit}
            className={`${savedAccounts.length > 0 ? 'pt-3 border-t border-white/10' : ''} space-y-2.5`}
          >
            <span className="text-[11px] font-medium text-slate-300 flex items-center gap-1.5">
              <Mail className="w-3.5 h-3.5 text-[#2563EB]" />
              <span>Введите ваш Google-аккаунт:</span>
            </span>
            <input
              type="text"
              value={customName}
              onChange={(e) => setCustomName(e.target.value)}
              placeholder="Ваше имя или ник (необязательно)"
              className="w-full px-3 py-2.5 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:border-[#2563EB]"
            />
            <div className="flex gap-2">
              <input
                type="email"
                value={customEmail}
                onChange={(e) => setCustomEmail(e.target.value)}
                placeholder="name@gmail.com"
                required
                className="flex-1 px-3 py-2.5 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:border-[#2563EB]"
              />
              <button
                type="submit"
                className="px-4 py-2.5 rounded-lg bg-[#2563EB] hover:bg-blue-500 text-white text-xs font-bold transition-colors cursor-pointer whitespace-nowrap"
              >
                Войти
              </button>
            </div>
          </form>

          <div className="flex items-center gap-2 text-[11px] text-[#10B981] bg-[#10B981]/10 border border-[#10B981]/25 rounded-lg px-3 py-2">
            <ShieldCheck className="w-4 h-4 shrink-0" />
            <span>Безопасная локальная привязка профиля без отправки паролей и телеметрии игры.</span>
          </div>
        </div>
      </div>
    </div>
  );
};
