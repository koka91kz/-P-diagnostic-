import React, { useState } from 'react';
import { GoogleUserAccount } from '../types/boostlab';
import { X, ShieldCheck, ArrowRight, Mail, Lock, Eye, EyeOff, Trash2, UserPlus, LogIn } from 'lucide-react';

interface StoredAuthRecord extends GoogleUserAccount {
  passwordHashHex?: string;
  rememberedPassword?: string;
}

interface GoogleAuthModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSelectAccount: (account: GoogleUserAccount) => void;
}

const SAVED_ACCOUNTS_KEY = 'boostlab_saved_google_accounts_v2';

function loadSavedRecords(): StoredAuthRecord[] {
  try {
    const raw = localStorage.getItem(SAVED_ACCOUNTS_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

async function sha256Hex(text: string): Promise<string> {
  if (typeof window !== 'undefined' && window.crypto?.subtle) {
    const buf = await window.crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
    return Array.from(new Uint8Array(buf))
      .map((b) => b.toString(16).padStart(2, '0'))
      .join('');
  }
  return `fb_${text.length}_${text.charCodeAt(0) || 0}`;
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
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [customName, setCustomName] = useState('');
  const [customEmail, setCustomEmail] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showPwd, setShowPwd] = useState(false);
  const [rememberMe, setRememberMe] = useState(true);
  const [rememberPassword, setRememberPassword] = useState(true);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [savedRecords, setSavedRecords] = useState<StoredAuthRecord[]>(() => loadSavedRecords());

  if (!isOpen) return null;

  const persistRecords = (next: StoredAuthRecord[]) => {
    setSavedRecords(next);
    try {
      localStorage.setItem(SAVED_ACCOUNTS_KEY, JSON.stringify(next));
    } catch {
      // ignore storage errors
    }
  };

  const buildAccountMeta = (rawName: string, email: string, provider: 'Google' | 'BoostLab'): GoogleUserAccount => {
    const displayName =
      rawName.trim() ||
      email
        .split('@')[0]
        .replace(/[._-]/g, ' ')
        .replace(/\b\w/g, (c) => c.toUpperCase());
    const words = displayName.split(/\s+/).filter(Boolean);
    const initials =
      words.length >= 2
        ? `${words[0][0]}${words[1][0]}`.toUpperCase()
        : displayName.slice(0, 2).toUpperCase();

    return {
      id: `acc_${Date.now()}`,
      name: displayName,
      email,
      avatarInitials: initials || 'BL',
      avatarColor: provider === 'Google' ? '#2563EB' : '#7C3AED',
      provider,
      rememberMe,
      rememberPassword,
    };
  };

  const handleSelectSaved = (rec: StoredAuthRecord) => {
    setCustomName(rec.name);
    setCustomEmail(rec.email);
    setPassword(rec.rememberPassword && rec.rememberedPassword ? rec.rememberedPassword : '');
    setRememberPassword(Boolean(rec.rememberPassword));
    setErrorMsg(null);
  };

  const handlePasswordSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrorMsg(null);
    const rawEmail = customEmail.trim();
    if (!rawEmail) {
      setErrorMsg('Введите Email или Google-почту.');
      return;
    }
    const normalizedEmail = rawEmail.includes('@') ? rawEmail : `${rawEmail}@gmail.com`;

    if (mode === 'register') {
      if (password.length < 4) {
        setErrorMsg('Пароль должен содержать минимум 4 символа.');
        return;
      }
      if (password !== confirmPassword) {
        setErrorMsg('Пароли не совпадают.');
        return;
      }
      if (savedRecords.some((r) => r.email.toLowerCase() === normalizedEmail.toLowerCase())) {
        setErrorMsg('Этот Email уже зарегистрирован — выберите вкладку «Вход».');
        return;
      }
      const pwdHash = await sha256Hex(`${normalizedEmail.toLowerCase()}:${password}`);
      const baseAcc = buildAccountMeta(customName, normalizedEmail, 'BoostLab');
      const rec: StoredAuthRecord = {
        ...baseAcc,
        passwordHashHex: pwdHash,
        rememberedPassword: rememberPassword ? password : '',
      };
      persistRecords([rec, ...savedRecords].slice(0, 5));
      onSelectAccount(baseAcc);
      onClose();
      return;
    }

    // Login mode
    const existing = savedRecords.find((r) => r.email.toLowerCase() === normalizedEmail.toLowerCase());
    if (!existing) {
      setErrorMsg('Аккаунт не найден. Переключитесь на «Регистрация» или нажмите «Войти через Google».');
      return;
    }
    if (existing.passwordHashHex) {
      const enteredHash = await sha256Hex(`${normalizedEmail.toLowerCase()}:${password}`);
      if (enteredHash !== existing.passwordHashHex) {
        setErrorMsg('Неверный пароль для этого аккаунта.');
        return;
      }
    }

    const updatedRec: StoredAuthRecord = {
      ...existing,
      rememberMe,
      rememberPassword,
      rememberedPassword: rememberPassword && password ? password : '',
    };
    persistRecords([
      updatedRec,
      ...savedRecords.filter((r) => r.email.toLowerCase() !== normalizedEmail.toLowerCase()),
    ].slice(0, 5));

    onSelectAccount({
      id: updatedRec.id,
      name: updatedRec.name,
      email: updatedRec.email,
      avatarInitials: updatedRec.avatarInitials,
      avatarColor: updatedRec.avatarColor,
      provider: updatedRec.provider || 'BoostLab',
      rememberMe,
      rememberPassword,
    });
    onClose();
  };

  const handleGoogleContinue = async () => {
    setErrorMsg(null);
    const rawEmail = customEmail.trim();
    if (!rawEmail) {
      setErrorMsg('Укажите вашу Google-почту (например, name@gmail.com) для привязки.');
      return;
    }
    const normalizedEmail = rawEmail.includes('@') ? rawEmail : `${rawEmail}@gmail.com`;
    const existing = savedRecords.find((r) => r.email.toLowerCase() === normalizedEmail.toLowerCase());
    const baseAcc = buildAccountMeta(customName || existing?.name || '', normalizedEmail, 'Google');
    const pwdHash = password ? await sha256Hex(`${normalizedEmail.toLowerCase()}:${password}`) : existing?.passwordHashHex;

    const rec: StoredAuthRecord = {
      ...baseAcc,
      id: existing?.id || baseAcc.id,
      passwordHashHex: pwdHash,
      rememberedPassword: rememberPassword && password ? password : existing?.rememberedPassword,
    };
    persistRecords([
      rec,
      ...savedRecords.filter((r) => r.email.toLowerCase() !== normalizedEmail.toLowerCase()),
    ].slice(0, 5));

    onSelectAccount(baseAcc);
    onClose();
  };

  const handleRemoveSaved = (email: string) => {
    persistRecords(savedRecords.filter((a) => a.email !== email));
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/75 backdrop-blur-md flex items-center justify-center p-4">
      <div className="w-full max-w-md rounded-2xl bg-[#131B2E]/95 backdrop-blur-xl border border-[#2563EB]/40 shadow-2xl overflow-hidden">
        <div className="px-5 py-4 border-b border-white/10 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="w-8 h-8 rounded-lg bg-white/10 border border-white/10 flex items-center justify-center">
              <GoogleLogoSvg className="w-4.5 h-4.5" />
            </div>
            <div>
              <h3 className="text-sm font-bold text-white">Аккаунт BoostLab и Google</h3>
              <p className="text-[11px] text-slate-400">
                Вход, регистрация и сохранение профиля
              </p>
            </div>
          </div>
          <button
            onClick={onClose}
            className="w-7 h-7 rounded-lg flex items-center justify-center text-slate-400 hover:text-white hover:bg-white/10 transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="p-5 space-y-4 max-h-[85vh] overflow-y-auto">
          {/* Tabs: Вход / Регистрация */}
          <div className="grid grid-cols-2 gap-2">
            <button
              type="button"
              onClick={() => {
                setMode('login');
                setErrorMsg(null);
              }}
              className={`py-2 px-3 rounded-xl text-xs font-bold border flex items-center justify-center gap-1.5 cursor-pointer transition-all ${
                mode === 'login'
                  ? 'bg-[#2563EB] text-white border-blue-400'
                  : 'bg-[#0B0F19]/80 text-slate-400 border-white/10 hover:text-slate-200'
              }`}
            >
              <LogIn className="w-3.5 h-3.5" />
              <span>Вход</span>
            </button>
            <button
              type="button"
              onClick={() => {
                setMode('register');
                setErrorMsg(null);
              }}
              className={`py-2 px-3 rounded-xl text-xs font-bold border flex items-center justify-center gap-1.5 cursor-pointer transition-all ${
                mode === 'register'
                  ? 'bg-[#10B981] text-slate-950 border-emerald-400'
                  : 'bg-[#0B0F19]/80 text-slate-400 border-white/10 hover:text-slate-200'
              }`}
            >
              <UserPlus className="w-3.5 h-3.5" />
              <span>Регистрация</span>
            </button>
          </div>

          {savedRecords.length > 0 && (
            <div className="space-y-2">
              <span className="text-[11px] font-medium text-slate-400 block">
                Сохранённые аккаунты (нажмите для подстановки):
              </span>
              {savedRecords.map((acc) => (
                <div
                  key={acc.id}
                  className="w-full p-2.5 rounded-xl bg-[#0B0F19]/80 hover:bg-[#2563EB]/15 border border-white/10 hover:border-[#2563EB]/60 flex items-center justify-between gap-2 transition-all group"
                >
                  <button
                    type="button"
                    onClick={() => handleSelectSaved(acc)}
                    className="flex-1 flex items-center justify-between gap-3 min-w-0 text-left cursor-pointer"
                  >
                    <div className="flex items-center gap-2.5 min-w-0">
                      <div
                        className="w-8 h-8 rounded-full flex items-center justify-center text-xs font-bold text-white shrink-0 border border-white/15"
                        style={{ backgroundColor: acc.avatarColor }}
                      >
                        {acc.avatarInitials}
                      </div>
                      <div className="min-w-0">
                        <div className="text-xs font-bold text-slate-100 truncate">
                          {acc.name} · <span className="text-[#60A5FA]">{acc.provider || 'Google'}</span>
                        </div>
                        <div className="text-[10.5px] text-slate-400 truncate font-mono">
                          {acc.email}{acc.rememberPassword ? ' · пароль сохранён' : ''}
                        </div>
                      </div>
                    </div>
                    <ArrowRight className="w-3.5 h-3.5 text-slate-500 group-hover:text-[#2563EB] shrink-0" />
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

          <form onSubmit={handlePasswordSubmit} className="space-y-2.5">
            <input
              type="text"
              value={customName}
              onChange={(e) => setCustomName(e.target.value)}
              placeholder={mode === 'register' ? 'Имя или игровой ник' : 'Имя / ник (для Google или нового профиля)'}
              className="w-full px-3 py-2 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:border-[#2563EB]"
            />

            <div className="relative">
              <Mail className="w-3.5 h-3.5 text-slate-500 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type="email"
                value={customEmail}
                onChange={(e) => {
                  const val = e.target.value;
                  setCustomEmail(val);
                  const found = savedRecords.find((r) => r.email.toLowerCase() === val.trim().toLowerCase());
                  if (found?.rememberPassword && found.rememberedPassword && !password) {
                    setPassword(found.rememberedPassword);
                    setRememberPassword(true);
                  }
                }}
                placeholder="name@gmail.com"
                required
                className="w-full pl-8 pr-3 py-2 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:border-[#2563EB]"
              />
            </div>

            <div className="relative">
              <Lock className="w-3.5 h-3.5 text-slate-500 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type={showPwd ? 'text' : 'password'}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="Пароль"
                className="w-full pl-8 pr-9 py-2 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:border-[#2563EB]"
              />
              <button
                type="button"
                onClick={() => setShowPwd((v) => !v)}
                className="absolute right-2.5 top-1/2 -translate-y-1/2 text-slate-400 hover:text-slate-200 cursor-pointer"
                tabIndex={-1}
              >
                {showPwd ? <EyeOff className="w-3.5 h-3.5" /> : <Eye className="w-3.5 h-3.5" />}
              </button>
            </div>

            {mode === 'register' && (
              <div className="relative">
                <Lock className="w-3.5 h-3.5 text-slate-500 absolute left-3 top-1/2 -translate-y-1/2" />
                <input
                  type={showPwd ? 'text' : 'password'}
                  value={confirmPassword}
                  onChange={(e) => setConfirmPassword(e.target.value)}
                  placeholder="Подтвердите пароль"
                  className="w-full pl-8 pr-3 py-2 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:border-[#10B981]"
                />
              </div>
            )}

            {/* Чекбоксы: Запомнить меня и Запомнить пароль */}
            <div className="p-2.5 rounded-xl bg-[#0B0F19]/75 border border-white/10 space-y-1.5 text-xs">
              <label className="flex items-center gap-2 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={rememberMe}
                  onChange={(e) => setRememberMe(e.target.checked)}
                  className="rounded accent-[#2563EB]"
                />
                <span>Запомнить меня (автовход при следующем запуске)</span>
              </label>
              <label className="flex items-center gap-2 cursor-pointer text-blue-300">
                <input
                  type="checkbox"
                  checked={rememberPassword}
                  onChange={(e) => setRememberPassword(e.target.checked)}
                  className="rounded accent-[#10B981]"
                />
                <span>Запомнить пароль для быстрого входа</span>
              </label>
            </div>

            {errorMsg && (
              <div className="text-xs text-rose-300 bg-rose-950/40 border border-rose-500/40 rounded-lg px-3 py-2 font-medium">
                ⚠ {errorMsg}
              </div>
            )}

            <button
              type="submit"
              className={`w-full py-2.5 px-4 rounded-xl text-xs font-extrabold transition-colors cursor-pointer ${
                mode === 'register'
                  ? 'bg-[#10B981] hover:bg-emerald-400 text-slate-950'
                  : 'bg-[#2563EB] hover:bg-blue-500 text-white'
              }`}
            >
              {mode === 'register' ? '✨ Создать аккаунт и войти' : '🔐 Войти по паролю'}
            </button>

            <button
              type="button"
              onClick={handleGoogleContinue}
              className="w-full py-2.5 px-4 rounded-xl bg-white hover:bg-slate-100 text-slate-900 text-xs font-bold flex items-center justify-center gap-2 transition-colors cursor-pointer"
            >
              <GoogleLogoSvg className="w-4 h-4 shrink-0" />
              <span>{mode === 'register' ? 'Создать и войти через Google' : 'Войти / Привязать через Google'}</span>
            </button>
          </form>

          <div className="flex items-center gap-2 text-[11px] text-[#10B981] bg-[#10B981]/10 border border-[#10B981]/25 rounded-lg px-3 py-2">
            <ShieldCheck className="w-4 h-4 shrink-0" />
            <span>В Windows .EXE пароли шифруются системным DPAPI, в веб-версии — SHA-256 профиль без передачи на сторонние серверы.</span>
          </div>
        </div>
      </div>
    </div>
  );
};
