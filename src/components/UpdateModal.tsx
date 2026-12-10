import React, { useState, useEffect, useRef } from 'react';
import { X, RefreshCw, Download, CheckCircle2, AlertTriangle, GitBranch, ExternalLink, Clock, FileText } from 'lucide-react';

interface UpdateModalProps {
  isOpen: boolean;
  onClose: () => void;
  githubRepo: string;
  onSaveGithubRepo: (repo: string) => void;
}

interface CommitLogEntry {
  sha: string;
  message: string;
  date: string;
  author: string;
}

interface GitHubUpdateStatus {
  loading: boolean;
  checked: boolean;
  error?: string;
  normalizedRepo?: string;
  releaseTag?: string;
  releaseName?: string;
  releaseBody?: string;
  releaseDate?: string;
  exeSizeMb?: string;
  exeDownloadUrl?: string;
  commits?: CommitLogEntry[];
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
  const [repoInput, setRepoInput] = useState(githubRepo || 'koka91kz/-P-diagnostic-');
  const [status, setStatus] = useState<GitHubUpdateStatus>({
    loading: false,
    checked: false,
  });

  const onSaveRef = useRef(onSaveGithubRepo);
  onSaveRef.current = onSaveGithubRepo;

  const currentRepoRef = useRef(githubRepo);
  currentRepoRef.current = githubRepo;

  const hasCheckedForOpenRef = useRef(false);

  const performCheck = async (targetInput?: string, persist = false) => {
    const raw = targetInput ?? repoInput;
    const slug = normalizeGithubRepo(raw || currentRepoRef.current || 'koka91kz/-P-diagnostic-');
    if (!slug) {
      setStatus({
        loading: false,
        checked: true,
        error: 'Укажите репозиторий в формате логин/репозиторий или ссылку https://github.com/логин/репозиторий',
      });
      return;
    }

    if (persist && onSaveRef.current) {
      onSaveRef.current(slug);
    }
    setRepoInput(slug);
    setStatus({ loading: true, checked: false, normalizedRepo: slug });

    try {
      const [releaseRes, commitRes] = await Promise.allSettled([
        fetch(`https://api.github.com/repos/${slug}/releases/latest`),
        fetch(`https://api.github.com/repos/${slug}/commits?per_page=8`),
      ]);

      let releaseTag: string | undefined;
      let releaseName: string | undefined;
      let releaseBody: string | undefined;
      let releaseDate: string | undefined;
      let exeSizeMb: string | undefined;
      let exeDownloadUrl: string | undefined;

      if (releaseRes.status === 'fulfilled' && releaseRes.value.ok) {
        const rel = await releaseRes.value.json();
        releaseTag = rel.tag_name;
        releaseName = rel.name;
        releaseBody = typeof rel.body === 'string' ? rel.body.trim() : undefined;
        const exeAsset = Array.isArray(rel.assets)
          ? rel.assets.find((a: { name?: string }) =>
              String(a.name || '').toLowerCase().endsWith('.exe')
            )
          : null;
        const rawDate = exeAsset?.updated_at || rel.published_at;
        releaseDate = rawDate ? new Date(rawDate).toLocaleString('ru-RU') : undefined;
        if (exeAsset?.browser_download_url) {
          exeDownloadUrl = exeAsset.browser_download_url;
        }
        if (typeof exeAsset?.size === 'number' && exeAsset.size > 0) {
          exeSizeMb = (exeAsset.size / (1024 * 1024)).toFixed(1);
        }
      }

      const commits: CommitLogEntry[] = [];
      let repoMissing = false;

      if (commitRes.status === 'fulfilled') {
        if (commitRes.value.ok) {
          const rawCommits = await commitRes.value.json();
          if (Array.isArray(rawCommits)) {
            for (const c of rawCommits) {
              commits.push({
                sha: String(c.sha || '').slice(0, 7),
                message: String(c.commit?.message || '').trim(),
                date: c.commit?.author?.date
                  ? new Date(c.commit.author.date).toLocaleString('ru-RU')
                  : '',
                author: String(c.commit?.author?.name || ''),
              });
            }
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
        releaseTag,
        releaseName,
        releaseBody,
        releaseDate,
        exeSizeMb,
        exeDownloadUrl,
        commits,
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

  useEffect(() => {
    if (isOpen) {
      if (!hasCheckedForOpenRef.current) {
        hasCheckedForOpenRef.current = true;
        const target = githubRepo || 'koka91kz/-P-diagnostic-';
        setRepoInput(target);
        void performCheck(target, false);
      }
    } else {
      hasCheckedForOpenRef.current = false;
    }
  }, [isOpen]);

  if (!isOpen) return null;

  return (
    <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#0e1117] border border-[#252c3d] rounded-2xl w-full max-w-2xl max-h-[88vh] flex flex-col shadow-2xl overflow-hidden">
        {/* Header */}
        <div className="px-5 py-3.5 bg-[#131722] border-b border-[#212737] flex items-center justify-between gap-3 shrink-0">
          <div className="flex items-center gap-2.5 min-w-0">
            <div className="w-8 h-8 rounded-xl bg-sky-500/15 border border-sky-500/30 flex items-center justify-center shrink-0">
              <GitBranch className="w-4 h-4 text-sky-400" />
            </div>
            <div className="min-w-0">
              <span className="text-xs font-bold text-slate-100 font-mono block truncate">
                Обновление и история изменений (GitHub)
              </span>
              <span className="text-[10px] text-slate-400 block truncate">
                Точная дата, время сборки, описание релиза и список последних коммитов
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
        <div className="p-5 space-y-4 text-xs overflow-y-auto">
          <div className="space-y-2">
            <label className="text-[11px] font-bold text-slate-300 font-mono block">
              Ваш репозиторий GitHub (логин/репозиторий или ссылка)
            </label>
            <div className="flex flex-col sm:flex-row gap-2">
              <input
                type="text"
                value={repoInput}
                onChange={(e) => setRepoInput(e.target.value)}
                placeholder="например: koka91kz/-P-diagnostic-"
                className="flex-1 bg-[#141824] border border-[#262f42] text-slate-100 rounded-lg px-3 py-2 text-xs font-mono focus:outline-none focus:border-sky-500"
              />
              <button
                onClick={() => void performCheck(repoInput, true)}
                disabled={status.loading || !repoInput.trim()}
                className="px-4 py-2 bg-sky-500 hover:bg-sky-400 text-slate-950 font-bold rounded-lg transition-colors flex items-center justify-center gap-1.5 cursor-pointer disabled:opacity-40 whitespace-nowrap"
              >
                <RefreshCw className={`w-3.5 h-3.5 ${status.loading ? 'animate-spin' : ''}`} />
                <span>{status.loading ? 'Загрузка...' : 'Проверить'}</span>
              </button>
            </div>
          </div>

          {status.checked && (
            <div className="p-3.5 rounded-xl bg-[#131722] border border-[#222a3d] space-y-3">
              {status.error ? (
                <div className="flex items-start gap-2 text-rose-300">
                  <AlertTriangle className="w-4 h-4 text-rose-400 shrink-0 mt-0.5" />
                  <span>{status.error}</span>
                </div>
              ) : (
                <>
                  <div className="flex items-center justify-between gap-2 flex-wrap">
                    <span className="font-semibold text-emerald-400 flex items-center gap-1.5">
                      <CheckCircle2 className="w-4 h-4" />
                      Репозиторий: {status.normalizedRepo}
                    </span>
                    <a
                      href={`https://github.com/${status.normalizedRepo}/actions`}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="text-[10px] text-sky-400 hover:underline flex items-center gap-1"
                    >
                      <span>GitHub Actions</span>
                      <ExternalLink className="w-3 h-3" />
                    </a>
                  </div>

                  {status.exeDownloadUrl ? (
                    <div className="p-3 rounded-lg bg-[#0d121c] border border-emerald-500/25 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                      <div className="space-y-0.5">
                        <span className="text-emerald-300 font-bold block">
                          {status.releaseName || 'Последняя сборка'} ({status.releaseTag})
                          {status.exeSizeMb ? ` · ${status.exeSizeMb} MB` : ''}
                        </span>
                        {status.releaseDate && (
                          <span className="text-[11px] text-amber-300 flex items-center gap-1 font-mono">
                            <Clock className="w-3 h-3" />
                            Дата и время выхода: {status.releaseDate}
                          </span>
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
                      Готовый .exe релиз еще не опубликован в Releases.
                    </p>
                  )}

                  {status.releaseBody && (
                    <div className="text-[11px] text-slate-300 bg-[#0d1018] p-3 rounded-lg border border-[#1d2333] space-y-1">
                      <span className="text-amber-300 font-mono flex items-center gap-1 text-[10px] font-bold">
                        <FileText className="w-3 h-3" />
                        Что изменилось в этом релизе:
                      </span>
                      <pre className="whitespace-pre-wrap font-sans text-slate-200 leading-relaxed">{status.releaseBody}</pre>
                    </div>
                  )}

                  {status.commits && status.commits.length > 0 && (
                    <div className="text-[11px] text-slate-300 bg-[#0d1018] p-3 rounded-lg border border-[#1d2333] space-y-2">
                      <span className="text-sky-300 font-mono block text-[10px] font-bold">
                        Последние обновления (дата, время и описание коммитов):
                      </span>
                      <div className="space-y-1.5 max-h-48 overflow-y-auto pr-1">
                        {status.commits.map((c) => (
                          <div key={c.sha} className="border-b border-[#192030] pb-1.5 last:border-none last:pb-0">
                            <div className="flex items-center justify-between gap-2 text-[10px] text-slate-400 font-mono">
                              <span>{c.date}</span>
                              <span className="text-sky-400">{c.sha}</span>
                            </div>
                            <div className="text-slate-200 font-medium whitespace-pre-wrap mt-0.5">{c.message}</div>
                          </div>
                        ))}
                      </div>
                    </div>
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
