import React, { useState } from 'react';
import { X, RefreshCw, Download, CheckCircle2, AlertTriangle, GitBranch, ExternalLink } from 'lucide-react';

interface UpdateModalProps {
  isOpen: boolean;
  onClose: () => void;
  githubRepo: string;
  onSaveGithubRepo: (repo: string) => void;
}

interface GitHubUpdateStatus {
  loading: boolean;
  checked: boolean;
  error?: string;
  normalizedRepo?: string;
  commitMessage?: string;
  commitDate?: string;
  releaseTag?: string;
  releaseDate?: string;
  exeDownloadUrl?: string;
}

export function normalizeGithubRepo(raw: string): string | null {
  const m = raw
    .trim()
    .match(/(?:github\.com\/)?([A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+?)(?:\.git|\/.*)?$/);
  return m ? m[1] : null;
}

export const UpdateModal: React.FC<UpdateModalProps> = ({
  isOpen,
  onClose,
  githubRepo,
  onSaveGithubRepo,
}) => {
  const [repoInput, setRepoInput] = useState(githubRepo);
  const [status, setStatus] = useState<GitHubUpdateStatus>({
    loading: false,
    checked: false,
  });

  if (!isOpen) return null;

  const handleCheckUpdate = async () => {
    const slug = normalizeGithubRepo(repoInput);
    if (!slug) {
      setStatus({
        loading: false,
        checked: true,
        error: 'Укажите репозиторий в формате логин/репозиторий или ссылку https://github.com/логин/репозиторий',
      });
      return;
    }

    onSaveGithubRepo(slug);
    setRepoInput(slug);
    setStatus({ loading: true, checked: false, normalizedRepo: slug });

    try {
      const [releaseRes, commitRes] = await Promise.allSettled([
        fetch(`https://api.github.com/repos/${slug}/releases/latest`),
        fetch(`https://api.github.com/repos/${slug}/commits?per_page=1`),
      ]);

      let releaseTag: string | undefined;
      let releaseDate: string | undefined;
      let exeDownloadUrl: string | undefined;

      if (releaseRes.status === 'fulfilled' && releaseRes.value.ok) {
        const rel = await releaseRes.value.json();
        releaseTag = rel.tag_name;
        releaseDate = rel.published_at ? new Date(rel.published_at).toLocaleString() : undefined;
        const exeAsset = Array.isArray(rel.assets)
          ? rel.assets.find((a: { name?: string }) =>
              String(a.name || '').toLowerCase().endsWith('.exe')
            )
          : null;
        if (exeAsset?.browser_download_url) {
          exeDownloadUrl = exeAsset.browser_download_url;
        }
      }

      let commitMessage: string | undefined;
      let commitDate: string | undefined;
      let repoMissing = false;

      if (commitRes.status === 'fulfilled') {
        if (commitRes.value.ok) {
          const commits = await commitRes.value.json();
          if (Array.isArray(commits) && commits[0]) {
            commitMessage = commits[0].commit?.message?.split('\n')[0];
            commitDate = commits[0].commit?.author?.date
              ? new Date(commits[0].commit.author.date).toLocaleString()
              : undefined;
          }
        } else if (commitRes.value.status === 404) {
          repoMissing = true;
        }
      }

      if (repoMissing) {
        setStatus({
          loading: false,
          checked: true,
          normalizedRepo: slug,
          error: `Репозиторий ${slug} не найден или он приватный (GitHub API вернул 404).`,
        });
        return;
      }

      setStatus({
        loading: false,
        checked: true,
        normalizedRepo: slug,
        commitMessage,
        commitDate,
        releaseTag,
        releaseDate,
        exeDownloadUrl,
      });
    } catch {
      setStatus({
        loading: false,
        checked: true,
        normalizedRepo: slug,
        error: 'Не удалось связаться с api.github.com. Проверьте интернет.',
      });
    }
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#0e1117] border border-[#252c3d] rounded-2xl w-full max-w-xl flex flex-col shadow-2xl overflow-hidden">
        {/* Header */}
        <div className="px-5 py-3.5 bg-[#131722] border-b border-[#212737] flex items-center justify-between gap-3">
          <div className="flex items-center gap-2.5 min-w-0">
            <div className="w-8 h-8 rounded-xl bg-sky-500/15 border border-sky-500/30 flex items-center justify-center shrink-0">
              <GitBranch className="w-4 h-4 text-sky-400" />
            </div>
            <div className="min-w-0">
              <span className="text-xs font-bold text-slate-100 font-mono block truncate">
                Обновление приложения с GitHub
              </span>
              <span className="text-[10px] text-slate-400 block truncate">
                Синхронизация коммитов и готового CS2CompReady.exe в 1 клик
              </span>
            </div>
          </div>

          <button
            onClick={onClose}
            className="text-slate-400 hover:text-white p-1.5 rounded-lg hover:bg-[#1f2535] transition-colors cursor-pointer shrink-0"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Body */}
        <div className="p-5 space-y-4 text-xs">
          <div className="space-y-2">
            <label className="text-[11px] font-bold text-slate-300 font-mono block">
              Ваш репозиторий GitHub (логин/репозиторий или ссылка)
            </label>
            <div className="flex flex-col sm:flex-row gap-2">
              <input
                type="text"
                value={repoInput}
                onChange={(e) => setRepoInput(e.target.value)}
                placeholder="например: mynick/cs2-compready"
                className="flex-1 bg-[#141824] border border-[#262f42] text-slate-100 rounded-lg px-3 py-2 text-xs font-mono focus:outline-none focus:border-sky-500"
              />
              <button
                onClick={handleCheckUpdate}
                disabled={status.loading || !repoInput.trim()}
                className="px-4 py-2 bg-sky-500 hover:bg-sky-400 text-slate-950 font-bold rounded-lg transition-colors flex items-center justify-center gap-1.5 cursor-pointer disabled:opacity-40 whitespace-nowrap"
              >
                <RefreshCw className={`w-3.5 h-3.5 ${status.loading ? 'animate-spin' : ''}`} />
                <span>{status.loading ? 'Проверка...' : 'Обновить'}</span>
              </button>
            </div>
            <p className="text-[10px] text-slate-400 leading-relaxed">
              После сохранения этот адрес автоматически вшивается в скачиваемый{' '}
              <code className="text-amber-300">CS2CompReady_Setup.cmd</code> и в{' '}
              <code className="text-sky-300">CS2CompReady.exe</code> — на ПК достаточно нажать кнопку «Обновить».
            </p>
          </div>

          {status.checked && (
            <div className="p-3.5 rounded-xl bg-[#131722] border border-[#222a3d] space-y-2.5">
              {status.error ? (
                <div className="flex items-start gap-2 text-rose-300">
                  <AlertTriangle className="w-4 h-4 text-rose-400 shrink-0 mt-0.5" />
                  <span>{status.error}</span>
                </div>
              ) : (
                <>
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-semibold text-emerald-400 flex items-center gap-1.5">
                      <CheckCircle2 className="w-4 h-4" />
                      Репозиторий подключен: {status.normalizedRepo}
                    </span>
                    <a
                      href={`https://github.com/${status.normalizedRepo}/actions`}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="text-[10px] text-sky-400 hover:underline flex items-center gap-1"
                    >
                      <span>Actions</span>
                      <ExternalLink className="w-3 h-3" />
                    </a>
                  </div>

                  {status.commitMessage && (
                    <div className="text-[11px] text-slate-300 bg-[#0d1018] p-2 rounded-lg border border-[#1d2333]">
                      <span className="text-slate-400 font-mono block text-[10px]">Последний коммит:</span>
                      <span className="font-medium">{status.commitMessage}</span>
                      {status.commitDate && (
                        <span className="text-slate-500 text-[10px] block mt-0.5">{status.commitDate}</span>
                      )}
                    </div>
                  )}

                  {status.exeDownloadUrl ? (
                    <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 pt-1">
                      <div>
                        <span className="text-emerald-300 font-bold block">
                          Готовая сборка на GitHub: {status.releaseTag}
                        </span>
                        {status.releaseDate && (
                          <span className="text-[10px] text-slate-400">{status.releaseDate}</span>
                        )}
                      </div>
                      <a
                        href={status.exeDownloadUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="px-3.5 py-2 bg-emerald-600 hover:bg-emerald-500 text-white rounded-lg font-bold text-xs flex items-center justify-center gap-1.5 whitespace-nowrap"
                      >
                        <Download className="w-3.5 h-3.5" />
                        <span>Скачать свежий .EXE</span>
                      </a>
                    </div>
                  ) : (
                    <p className="text-[11px] text-amber-300/90">
                      Готовый .exe релиз еще не опубликован в Releases. Добавьте файл workflow из{' '}
                      <code className="text-slate-200">BuildKit</code> в ваш репозиторий, и после следующего push здесь появится кнопка скачивания .EXE.
                    </p>
                  )}
                </>
              )}
            </div>
          )}

          <div className="flex items-center justify-between pt-2 border-t border-[#1e2330]">
            <button
              onClick={() => window.location.reload()}
              className="text-[11px] text-slate-400 hover:text-slate-200 underline decoration-dotted cursor-pointer"
            >
              Перезагрузить веб-панель
            </button>
            <button
              onClick={onClose}
              className="px-4 py-1.5 bg-[#1b2232] hover:bg-[#242e44] text-slate-200 rounded-lg font-semibold cursor-pointer"
            >
              Закрыть
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
