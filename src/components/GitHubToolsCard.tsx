import React, { useState } from 'react';
import { GITHUB_OPEN_SOURCE_TOOLS, GitHubToolCategory } from '../data/githubTools';
import { ExternalLink, Copy, Check, ShieldCheck, Github, Download } from 'lucide-react';
import { copyToClipboard } from '../utils/clipboard';

interface GitHubToolsCardProps {
  onLog: (msg: string) => void;
  defaultCategory?: GitHubToolCategory | 'all';
}

const BATCH_WINGET_PS1 =
  'winget install --id LibreHardwareMonitor.LibreHardwareMonitor --exact --accept-package-agreements --accept-source-agreements; winget install --id Intel.PresentMon --exact --accept-package-agreements --accept-source-agreements; winget install --id CXWorld.CapFrameX --exact --accept-package-agreements --accept-source-agreements; winget install --id Rem0o.FanControl --exact --accept-package-agreements --accept-source-agreements; winget install --id TeamSophia.SophiApp --exact --accept-package-agreements --accept-source-agreements; winget install --id Orbmu2k.nvidiaProfileInspector --exact --accept-package-agreements --accept-source-agreements; Start-Process "https://github.com/valleyofdoom/TimerResolution/releases/latest"; Start-Process "https://github.com/SimonvBez/CPUSetSetter/releases"';

export const GitHubToolsCard: React.FC<GitHubToolsCardProps> = ({
  onLog,
  defaultCategory = 'all',
}) => {
  const [category, setCategory] = useState<GitHubToolCategory | 'all'>(defaultCategory);
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const [copiedBatch, setCopiedBatch] = useState(false);

  const visibleTools =
    category === 'all'
      ? GITHUB_OPEN_SOURCE_TOOLS
      : GITHUB_OPEN_SOURCE_TOOLS.filter((t) => t.category === category);

  const handleCopyCommand = (id: string, name: string, command: string) => {
    void copyToClipboard(command);
    setCopiedId(id);
    onLog(`[GitHub Tools] Скопирована команда для «${name}»: ${command}`);
    setTimeout(() => setCopiedId(null), 2000);
  };

  const handleCopyBatch = () => {
    void copyToClipboard(BATCH_WINGET_PS1);
    setCopiedBatch(true);
    onLog(
      '[GitHub Tools] Скопирован полный WinGet-пакет (LHM + Intel PresentMon + CapFrameX + FanControl + SophiApp + NVIDIA Profile Inspector + релизы TimerResolution / CPUSetSetter). Вставьте в PowerShell (Win+X → Терминал).'
    );
    setTimeout(() => setCopiedBatch(false), 2600);
  };

  return (
    <div className="glass-panel rounded-2xl p-5 border border-emerald-500/25 space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
        <div>
          <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
            <Github className="w-4.5 h-4.5 text-emerald-400" />
            <span>Проверенные open-source утилиты с GitHub ({GITHUB_OPEN_SOURCE_TOOLS.length})</span>
          </h3>
          <p className="text-xs text-slate-400 mt-0.5">
            TimerResolution, NVIDIA Profile Inspector, FanControl, CapFrameX, zapret/GoodbyeDPI и про-конфиги CS2.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2 shrink-0">
          <button
            type="button"
            onClick={handleCopyBatch}
            className="inline-flex items-center gap-1.5 text-[11px] font-bold text-slate-950 bg-emerald-400 hover:bg-emerald-300 px-3 py-1.5 rounded-lg cursor-pointer transition-colors"
            title="Копирует одну команду PowerShell для установки всех проверенных утилит через официальный WinGet"
          >
            {copiedBatch ? <Check className="w-3.5 h-3.5" /> : <Download className="w-3.5 h-3.5" />}
            <span>{copiedBatch ? 'Скрипт скопирован!' : 'Установить пакет WinGet (PS1)'}</span>
          </button>
          <span className="inline-flex items-center gap-1.5 text-[11px] font-mono text-emerald-300 px-2.5 py-1 rounded-lg bg-emerald-950/40 border border-emerald-500/30 shrink-0">
            <ShieldCheck className="w-3.5 h-3.5" />
            <span>VAC-safe</span>
          </span>
        </div>
      </div>

      {/* Category tabs (clean segmented selector, no pills) */}
      <div className="flex flex-wrap items-center gap-1.5 border-b border-white/10 pb-2.5">
        {(
          [
            { id: 'all', label: `Все (${GITHUB_OPEN_SOURCE_TOOLS.length})` },
            {
              id: 'pc',
              label: `⚡ Буст ПК (${GITHUB_OPEN_SOURCE_TOOLS.filter((t) => t.category === 'pc').length})`,
            },
            {
              id: 'cs2',
              label: `🎯 Буст CS2 (${GITHUB_OPEN_SOURCE_TOOLS.filter((t) => t.category === 'cs2').length})`,
            },
            {
              id: 'network',
              label: `🌐 Буст Сети (${GITHUB_OPEN_SOURCE_TOOLS.filter((t) => t.category === 'network').length})`,
            },
          ] as const
        ).map((tab) => (
          <button
            key={tab.id}
            type="button"
            onClick={() => setCategory(tab.id)}
            className={`px-3 py-1.5 rounded-lg text-xs font-bold transition-colors cursor-pointer border ${
              category === tab.id
                ? 'bg-[#2563EB]/25 text-white border-[#2563EB]/60'
                : 'bg-[#0B0F19]/60 text-slate-400 border-white/10 hover:text-slate-200'
            }`}
          >
            {tab.label}
          </button>
        ))}
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-3">
        {visibleTools.map((tool) => (
          <div
            key={tool.id}
            data-htip="pc_github_tool_card"
            className="p-3.5 rounded-xl glass-subpanel border border-white/10 hover:border-emerald-500/40 transition-colors flex flex-col justify-between gap-3"
          >
            <div className="space-y-1.5">
              <div className="flex items-start justify-between gap-2">
                <div>
                  <div className="text-xs font-bold text-slate-100">{tool.name}</div>
                  <div className="text-[10.5px] font-mono text-slate-400">{tool.repo}</div>
                </div>
                <span className="text-[10px] font-mono text-blue-300 bg-blue-950/50 border border-blue-500/30 px-1.5 py-0.5 rounded shrink-0">
                  {tool.bestFor}
                </span>
              </div>

              <p className="text-[11.5px] text-slate-300 leading-relaxed">{tool.description}</p>
              <p className="text-[10.5px] text-emerald-400/90 leading-snug">{tool.safetyNote}</p>
            </div>

            <div className="flex items-center gap-2 pt-1">
              <a
                href={tool.url}
                target="_blank"
                rel="noopener noreferrer"
                className="flex-1 py-1.5 px-2.5 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/15 text-[11px] font-semibold flex items-center justify-center gap-1.5 transition-colors"
              >
                <ExternalLink className="w-3 h-3 text-blue-400" />
                <span>Открыть GitHub</span>
              </a>

              {tool.command && (
                <button
                  type="button"
                  onClick={() => handleCopyCommand(tool.id, tool.name, tool.command!)}
                  className="py-1.5 px-2.5 rounded-lg bg-emerald-600/20 hover:bg-emerald-600/35 text-emerald-300 border border-emerald-500/35 text-[11px] font-mono font-semibold flex items-center gap-1 cursor-pointer transition-colors shrink-0"
                  title={tool.command}
                >
                  {copiedId === tool.id ? (
                    <Check className="w-3 h-3 text-emerald-300" />
                  ) : (
                    <Copy className="w-3 h-3" />
                  )}
                  <span>{copiedId === tool.id ? 'OK' : tool.commandLabel || 'Копировать'}</span>
                </button>
              )}
            </div>
          </div>
        ))}
      </div>
    </div>
  );
};
