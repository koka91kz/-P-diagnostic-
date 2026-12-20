import React, { useState, useEffect } from 'react';
import {
  HardwareSpecs,
  NetworkHealth,
  FrameBenchmarkResult,
  MousePollingResult,
  AIAnalysisResult,
  AIChatMessage,
  AIRecommendation,
} from '../types';
import { copyToClipboard } from '../utils/clipboard';
import {
  X,
  Bot,
  ShieldCheck,
  Send,
  Sparkles,
  Check,
  Terminal,
  AlertTriangle,
  Lock,
  Unlock,
  RefreshCw,
  Cpu,
  Download,
  Sliders,
} from 'lucide-react';

interface AIAnalyzerModalProps {
  isOpen: boolean;
  onClose: () => void;
  specs: HardwareSpecs;
  network: NetworkHealth;
  frameBenchmark: FrameBenchmarkResult | null;
  mousePolling?: MousePollingResult | null;
  isOptimized: boolean;
  onApplyAIRecommendation?: (rec: AIRecommendation) => void;
  onOpenImportModal: () => void;
}

const AI_CACHE_KEY = 'cs2_compready_ai_cache_v1';

export const AIAnalyzerModal: React.FC<AIAnalyzerModalProps> = ({
  isOpen,
  onClose,
  specs,
  network,
  frameBenchmark,
  mousePolling,
  isOptimized,
  onApplyAIRecommendation,
  onOpenImportModal,
}) => {
  const [hasPermission, setHasPermission] = useState<boolean>(false);
  const [analysis, setAnalysis] = useState<AIAnalysisResult | null>(() => {
    try {
      const saved = localStorage.getItem(AI_CACHE_KEY);
      if (saved) {
        const parsed = JSON.parse(saved);
        return parsed?.analysis || null;
      }
    } catch {
      // ignore storage errors
    }
    return null;
  });
  const [isAnalyzing, setIsAnalyzing] = useState(false);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const [chatMessages, setChatMessages] = useState<AIChatMessage[]>([
    {
      id: 'welcome',
      role: 'model',
      text: 'Здравствуйте! Я ваш бесплатный ИИ-инженер (Gemini 4). Включите разрешение на чтение телеметрии сверху и нажмите «Запустить ИИ-анализ ПК и BIOS». Я ничего не меняю и не удаляю на компьютере без вашего ручного одобрения.',
      timestamp: Date.now(),
    },
  ]);
  const [inputQuery, setInputQuery] = useState('');
  const [isSendingChat, setIsSendingChat] = useState(false);
  const [approvedRecIds, setApprovedRecIds] = useState<Set<string>>(new Set());

  useEffect(() => {
    if (analysis) {
      try {
        localStorage.setItem(AI_CACHE_KEY, JSON.stringify({ analysis, savedAt: Date.now() }));
      } catch {
        // ignore storage quota errors
      }
    }
  }, [analysis]);

  if (!isOpen) return null;

  const handleRunAnalysis = async () => {
    if (!hasPermission) {
      setErrorMsg('Сначала нажмите «Дать доступ к чтению» справа, чтобы разрешить ИИ прочитать параметры ПК и BIOS.');
      return;
    }

    setIsAnalyzing(true);
    setErrorMsg(null);

    try {
      const response = await fetch('/api/ai/analyze-system', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          userGrantedAccess: hasPermission,
          specs,
          network,
          frameBenchmark,
          mousePolling,
          isOptimized,
        }),
      });

      const resData = await response.json();

      if (!response.ok || !resData.success) {
        throw new Error(resData.message || 'Ошибка генерации анализа.');
      }

      setAnalysis(resData.data);
      setApprovedRecIds(new Set());
      setChatMessages((prev) => [
        ...prev,
        {
          id: Date.now().toString(),
          role: 'model',
          text: `Аудит завершен! Оценка готовности: ${resData.data.readinessScoreAI}%. Подготовлено ${resData.data.biosRecommendations?.length || 0} попунктных рекомендаций по BIOS и ${resData.data.actionableRecommendations?.length || 0} безопасных настроек Windows.`,
          timestamp: Date.now(),
        },
      ]);
    } catch (err: unknown) {
      const e = err as Error;
      setErrorMsg(e.message || 'Сбой подключения к серверу анализа.');
    } finally {
      setIsAnalyzing(false);
    }
  };

  const handleSendMessage = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!inputQuery.trim() || isSendingChat) return;

    const userText = inputQuery.trim();
    setInputQuery('');

    const newMsg: AIChatMessage = {
      id: Date.now().toString(),
      role: 'user',
      text: userText,
      timestamp: Date.now(),
    };

    setChatMessages((prev) => [...prev, newMsg]);
    setIsSendingChat(true);

    try {
      const history = chatMessages.map((m) => ({ role: m.role, text: m.text }));
      const response = await fetch('/api/ai/chat', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          message: userText,
          userGrantedAccess: hasPermission,
          specs: hasPermission ? specs : null,
          history: history.slice(-6),
        }),
      });

      const resData = await response.json();
      if (!response.ok || !resData.success) {
        throw new Error(resData.message || 'Ошибка чата.');
      }

      setChatMessages((prev) => [
        ...prev,
        {
          id: (Date.now() + 1).toString(),
          role: 'model',
          text: resData.reply,
          timestamp: Date.now(),
        },
      ]);
    } catch (err: unknown) {
      const e = err as Error;
      setChatMessages((prev) => [
        ...prev,
        {
          id: (Date.now() + 1).toString(),
          role: 'model',
          text: `Ошибка связи: ${e.message}`,
          timestamp: Date.now(),
        },
      ]);
    } finally {
      setIsSendingChat(false);
    }
  };

  const toggleApprove = (rec: AIRecommendation) => {
    const updated = new Set(approvedRecIds);
    if (updated.has(rec.id)) {
      updated.delete(rec.id);
    } else {
      updated.add(rec.id);
      if (onApplyAIRecommendation) {
        onApplyAIRecommendation(rec);
      }
    }
    setApprovedRecIds(updated);
  };

  const handleDownloadApprovedScript = () => {
    if (!analysis || approvedRecIds.size === 0) return;
    const approvedItems = analysis.actionableRecommendations.filter((r) => approvedRecIds.has(r.id));

    const scriptBody = [
      '# ============================================================================',
      '# CS2 CompReady - Персональный скрипт одобренных пользователем настроек',
      `# Создано: ${new Date().toLocaleString()}`,
      '# ВНИМАНИЕ: Сюда включены ТОЛЬКО пункты, которые вы лично одобрили.',
      '# ============================================================================',
      'if (-NOT ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {',
      '    Write-Warning "Запустите PowerShell от имени Администратора!"',
      '    Exit',
      '}',
      '',
      ...approvedItems.flatMap((item, idx) => [
        `# [${idx + 1}] ${item.title}`,
        `Write-Host "[${idx + 1}/${approvedItems.length}] ${item.title}..." -ForegroundColor Cyan`,
        item.exactCommandOrAction,
        '',
      ]),
      'Write-Host "Все одобренные настройки применены!" -ForegroundColor Green',
    ].join('\n');

    const blob = new Blob([scriptBody], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'CS2_AI_Approved_Tweaks.ps1';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-xs flex items-center justify-center p-3 sm:p-5">
      <div className="bg-[#0e1117] border border-[#252c3d] rounded-2xl w-full max-w-5xl max-h-[92vh] flex flex-col shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
        {/* Header */}
        <div className="px-5 py-3.5 bg-[#131722] border-b border-[#212737] flex items-center justify-between">
          <div className="flex items-center gap-3">
            <div className="w-8 h-8 rounded-xl bg-amber-500/15 border border-amber-500/30 flex items-center justify-center">
              <Bot className="w-4 h-4 text-amber-400" />
            </div>
            <div>
              <div className="flex items-center gap-2">
                <span className="text-xs font-bold text-slate-100 font-mono tracking-wider">
                  ИИ-ИНЖЕНЕР АНАЛИЗА ПК И BIOS
                </span>
                <span className="text-[10px] bg-emerald-500/10 text-emerald-400 border border-emerald-500/20 px-1.5 py-0.5 rounded font-mono">
                  Бесплатный агент · Gemini 4
                </span>
              </div>
              <span className="text-[10px] text-slate-400">
                Режим чтения (Read-Only) · Попунктный разбор BIOS · 0 изменений без вашего подтверждения
              </span>
            </div>
          </div>

          <button
            onClick={onClose}
            className="text-slate-400 hover:text-white p-1 rounded-lg hover:bg-[#1f2535] transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Permission Gate Strip */}
        <div className="px-5 py-2.5 bg-[#161a25] border-b border-[#202737] flex flex-col lg:flex-row lg:items-center justify-between gap-3 text-xs">
          <div className="flex items-center gap-2">
            {hasPermission ? (
              <Unlock className="w-4 h-4 text-emerald-400 shrink-0" />
            ) : (
              <Lock className="w-4 h-4 text-amber-400 shrink-0" />
            )}
            <div>
              <span className="font-semibold text-slate-200">
                {hasPermission
                  ? `Доступ к чтению телеметрии: РАЗРЕШЕН (${specs.source === 'windows_report' ? 'Полный WMI + BIOS' : 'Browser API'})`
                  : 'Доступ к ПК: ОЖИДАЕТ ВАШЕГО РАЗРЕШЕНИЯ'}
              </span>
              <p className="text-[10px] text-slate-400">
                {specs.source !== 'windows_report'
                  ? 'Совет: нажмите «Считать WMI / BIOS» чтобы ИИ увидел вашу материнскую плату, XMP и версию BIOS.'
                  : 'Загружены реальные данные SMBIOS/BIOS и WMI. Удаление файлов заблокировано.'}
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2 shrink-0">
            {specs.source !== 'windows_report' && (
              <button
                onClick={() => {
                  onClose();
                  onOpenImportModal();
                }}
                className="px-2.5 py-1.5 rounded-lg text-[11px] font-semibold bg-[#1e2536] hover:bg-[#273047] text-slate-200 border border-[#2f3b54] transition-colors cursor-pointer"
              >
                Загрузить BIOS с ПК
              </button>
            )}

            <button
              onClick={() => {
                setHasPermission(!hasPermission);
                setErrorMsg(null);
              }}
              className={`px-3 py-1.5 rounded-lg text-xs font-mono font-medium transition-colors cursor-pointer ${
                hasPermission
                  ? 'bg-emerald-500/20 text-emerald-300 border border-emerald-500/30'
                  : 'bg-amber-500/20 text-amber-300 border border-amber-500/30'
              }`}
            >
              {hasPermission ? '✓ Доступ разрешен' : 'Дать доступ к чтению'}
            </button>

            <button
              onClick={handleRunAnalysis}
              disabled={isAnalyzing || !hasPermission}
              className="bg-amber-500 hover:bg-amber-400 text-slate-950 px-3.5 py-1.5 rounded-lg font-bold text-xs transition-colors flex items-center gap-1.5 cursor-pointer disabled:opacity-40"
            >
              <Sparkles className={`w-3.5 h-3.5 ${isAnalyzing ? 'animate-spin' : ''}`} />
              <span>{isAnalyzing ? 'Исследую ПК и BIOS...' : 'Запустить ИИ-анализ ПК и BIOS'}</span>
            </button>
          </div>
        </div>

        {/* Body */}
        <div className="flex-1 overflow-y-auto grid grid-cols-1 lg:grid-cols-12 divide-y lg:divide-y-0 lg:divide-x divide-[#1e2330]">
          {/* Left: AI Diagnosis, BIOS Point-by-Point & Safe Approvals (7 cols) */}
          <div className="lg:col-span-7 p-4 space-y-4 overflow-y-auto max-h-[560px]">
            {errorMsg && (
              <div className="p-3 rounded-lg bg-rose-950/20 border border-rose-500/30 text-rose-300 text-xs flex items-center gap-2">
                <AlertTriangle className="w-4 h-4 shrink-0 text-rose-400" />
                <span>{errorMsg}</span>
              </div>
            )}

            {!analysis ? (
              <div className="text-center py-10 px-4 space-y-3">
                <div className="w-12 h-12 rounded-2xl bg-amber-500/10 border border-amber-500/20 flex items-center justify-center mx-auto text-amber-400">
                  <Cpu className="w-6 h-6" />
                </div>
                <h4 className="text-sm font-bold text-slate-200">
                  Интеллектуальный аудит системы и настроек BIOS
                </h4>
                <p className="text-xs text-slate-400 max-w-md mx-auto leading-relaxed">
                  1. Нажмите <strong>«Дать доступ к чтению»</strong> сверху.<br />
                  2. Нажмите <strong>«Запустить ИИ-анализ ПК и BIOS»</strong> — ИИ проверит XMP/EXPO памяти, Resizable BAR, Secure Boot, VBS и даст попунктную инструкцию для вашей материнской платы.
                </p>
              </div>
            ) : (
              <div className="space-y-4">
                {/* Overall Verdict */}
                <div className="p-3.5 rounded-xl bg-[#141824] border border-[#232c3f]">
                  <div className="flex items-center justify-between mb-1.5">
                    <span className="text-[11px] font-bold text-slate-400 uppercase font-mono">
                      Вердикт ИИ-инженера
                    </span>
                    <span className="text-xs font-mono font-bold text-amber-400">
                      Готовность: {analysis.readinessScoreAI}%
                    </span>
                  </div>
                  <p className="text-xs text-slate-200 leading-relaxed font-medium">
                    {analysis.overallVerdict}
                  </p>
                  <p className="text-[10px] text-emerald-400/90 mt-2 font-mono flex items-center gap-1">
                    <ShieldCheck className="w-3 h-3 shrink-0" />
                    <span>{analysis.safetyDisclaimer}</span>
                  </p>
                </div>

                {/* BIOS POINT-BY-POINT SECTION */}
                <div className="p-3.5 rounded-xl bg-[#121622] border border-indigo-500/30 space-y-3">
                  <div className="flex items-center justify-between">
                    <div className="flex items-center gap-2">
                      <Sliders className="w-4 h-4 text-indigo-400" />
                      <span className="text-[11px] font-bold text-indigo-300 uppercase font-mono">
                        Попунктный план настройки BIOS ({analysis.biosRecommendations?.length || 0})
                      </span>
                    </div>
                    <span className="text-[10px] text-slate-400 font-mono">
                      {specs.bios.motherboardVendor} {specs.bios.motherboardModel}
                    </span>
                  </div>

                  <p className="text-[11px] text-slate-300 leading-relaxed">
                    {analysis.biosSummary}
                  </p>

                  <div className="space-y-2">
                    {analysis.biosRecommendations?.map((item) => (
                      <div
                        key={item.stepNumber}
                        className="p-2.5 rounded-lg bg-[#0d1018] border border-[#1f2638] text-xs space-y-1"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-bold text-slate-100">
                            {item.stepNumber}. {item.settingName}
                          </span>
                          <span
                            className={`text-[9px] px-1.5 py-0.5 rounded font-mono uppercase shrink-0 ${
                              item.priority === 'critical'
                                ? 'bg-rose-500/20 text-rose-300'
                                : item.priority === 'recommended'
                                  ? 'bg-amber-500/20 text-amber-300'
                                  : 'bg-slate-700 text-slate-300'
                            }`}
                          >
                            {item.priority === 'critical' ? 'Критично' : item.priority === 'recommended' ? 'Рекомендуется' : 'Опция'}
                          </span>
                        </div>
                        <div className="text-[11px] text-slate-400">
                          <span>Сейчас: </span>
                          <span className="text-slate-200">{item.currentDetectedState}</span>
                          <span> → Сделать: </span>
                          <span className="text-emerald-400 font-semibold">{item.recommendedAction}</span>
                        </div>
                        <div className="text-[10px] font-mono text-indigo-300 bg-[#141926] px-2 py-1 rounded border border-[#222b42]">
                          Путь в BIOS: {item.biosMenuPath}
                        </div>
                        <div className="text-[10px] text-slate-400">
                          Эффект в CS2: {item.cs2Impact}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>

                {/* CS2 Recommended Launch Args */}
                {analysis.cs2RecommendedLaunchArgs && (
                  <div className="p-3 rounded-xl bg-[#11141c] border border-[#1e2330]">
                    <div className="flex items-center justify-between mb-1">
                      <span className="text-[10px] font-bold text-slate-400 uppercase font-mono">
                        Параметры запуска CS2 в Steam
                      </span>
                      <button
                        onClick={() => void copyToClipboard(analysis.cs2RecommendedLaunchArgs)}
                        className="text-[10px] text-amber-400 hover:underline cursor-pointer"
                      >
                        Копировать
                      </button>
                    </div>
                    <code className="text-xs text-emerald-400 font-mono block bg-[#090b0f] p-2 rounded border border-[#1a1f2b]">
                      {analysis.cs2RecommendedLaunchArgs}
                    </code>
                  </div>
                )}

                {/* Detected Bottlenecks */}
                {analysis.bottlenecks?.length > 0 && (
                  <div>
                    <span className="text-[11px] font-bold text-slate-400 uppercase font-mono block mb-2">
                      Узкие места системы ({analysis.bottlenecks.length})
                    </span>
                    <div className="space-y-2">
                      {analysis.bottlenecks.map((b, idx) => (
                        <div
                          key={idx}
                          className="p-2.5 rounded-lg bg-[#141720] border border-[#1f2533] text-xs"
                        >
                          <div className="flex items-center gap-2">
                            <strong className="text-slate-200">{b.component}</strong>
                            <span
                              className={`text-[9px] px-1.5 py-0.2 rounded font-mono uppercase ${
                                b.severity === 'high'
                                  ? 'bg-rose-500/20 text-rose-400'
                                  : b.severity === 'medium'
                                    ? 'bg-amber-500/20 text-amber-400'
                                    : 'bg-slate-700 text-slate-300'
                              }`}
                            >
                              {b.severity}
                            </span>
                          </div>
                          <p className="text-[11px] text-slate-400 mt-0.5">{b.issue}</p>
                          <p className="text-[10px] text-amber-300/80 mt-0.5">В CS2: {b.impactOnCS2}</p>
                        </div>
                      ))}
                    </div>
                  </div>
                )}

                {/* Safe Windows Recommendations with Manual User Approval */}
                <div>
                  <div className="flex items-center justify-between mb-2 gap-2">
                    <span className="text-[11px] font-bold text-slate-400 uppercase font-mono">
                      Твики Windows (Только с вашего одобрения)
                    </span>
                    {approvedRecIds.size > 0 && (
                      <button
                        onClick={handleDownloadApprovedScript}
                        className="flex items-center gap-1 text-[10px] font-bold bg-emerald-600 hover:bg-emerald-500 text-white px-2.5 py-1 rounded transition-colors cursor-pointer"
                      >
                        <Download className="w-3 h-3" />
                        <span>Скачать .PS1 ({approvedRecIds.size} одобрено)</span>
                      </button>
                    )}
                  </div>

                  <div className="space-y-2">
                    {analysis.actionableRecommendations?.map((rec) => {
                      const isApproved = approvedRecIds.has(rec.id);
                      return (
                        <div
                          key={rec.id}
                          className={`p-3 rounded-xl border transition-all ${
                            isApproved
                              ? 'bg-emerald-950/20 border-emerald-500/40'
                              : 'bg-[#141722] border-[#222938]'
                          }`}
                        >
                          <div className="flex items-start justify-between gap-3">
                            <div>
                              <div className="flex items-center gap-2">
                                <span className="font-semibold text-xs text-slate-200">{rec.title}</span>
                                <span className="text-[9px] bg-slate-800 text-slate-400 px-1.5 py-0.5 rounded font-mono uppercase">
                                  {rec.category}
                                </span>
                              </div>
                              <p className="text-[11px] text-slate-400 mt-1 leading-tight">
                                {rec.safeDescription}
                              </p>
                              <div className="mt-1.5 text-[10px] text-emerald-400/90 font-mono">
                                Польза: {rec.expectedBenefit}
                              </div>
                            </div>

                            <button
                              onClick={() => toggleApprove(rec)}
                              className={`px-3 py-1 rounded-lg text-xs font-semibold shrink-0 transition-colors cursor-pointer flex items-center gap-1 ${
                                isApproved
                                  ? 'bg-emerald-500 text-slate-950'
                                  : 'bg-[#1d2433] hover:bg-[#252f44] text-slate-300 border border-[#2e3a52]'
                              }`}
                            >
                              {isApproved ? (
                                <>
                                  <Check className="w-3.5 h-3.5" />
                                  <span>Одобрено</span>
                                </>
                              ) : (
                                <span>Одобрить</span>
                              )}
                            </button>
                          </div>

                          <div className="mt-2 pt-2 border-t border-[#1c2230]">
                            <code className="text-[10px] text-amber-300/90 font-mono block bg-[#0a0c10] p-1.5 rounded border border-[#191e2b] break-all">
                              {rec.exactCommandOrAction}
                            </code>
                          </div>
                        </div>
                      );
                    })}
                  </div>
                </div>
              </div>
            )}
          </div>

          {/* Right: Chat with AI Engineer (5 cols) */}
          <div className="lg:col-span-5 bg-[#0a0c10] p-4 flex flex-col justify-between max-h-[560px]">
            <div className="flex-1 flex flex-col min-h-0">
              <div className="flex items-center justify-between pb-2 mb-2 border-b border-[#1b202c]">
                <div className="flex items-center gap-1.5">
                  <Terminal className="w-3.5 h-3.5 text-amber-400" />
                  <span className="text-xs font-bold text-slate-300 font-mono">
                    Чат с ИИ-инженером (BIOS &amp; Windows)
                  </span>
                </div>
                <span className="text-[10px] text-slate-500 font-mono">
                  {hasPermission ? 'Чтение разрешено' : 'Без телеметрии'}
                </span>
              </div>

              <div className="space-y-2.5 overflow-y-auto flex-1 pr-1">
                {chatMessages.map((msg) => {
                  const isModel = msg.role === 'model';
                  return (
                    <div
                      key={msg.id}
                      className={`flex flex-col ${isModel ? 'items-start' : 'items-end'}`}
                    >
                      <div
                        className={`p-2.5 rounded-xl text-xs max-w-[92%] leading-relaxed whitespace-pre-wrap ${
                          isModel
                            ? 'bg-[#141824] border border-[#212838] text-slate-200'
                            : 'bg-amber-500/20 border border-amber-500/30 text-amber-200'
                        }`}
                      >
                        {msg.text}
                      </div>
                      <span className="text-[9px] text-slate-500 mt-0.5 px-1 font-mono">
                        {isModel ? 'ИИ-Инженер' : 'Вы'}
                      </span>
                    </div>
                  );
                })}
                {isSendingChat && (
                  <div className="flex items-center gap-1.5 text-xs text-slate-500 italic p-2 font-mono">
                    <RefreshCw className="w-3 h-3 animate-spin text-amber-400" />
                    <span>Формирую ответ...</span>
                  </div>
                )}
              </div>
            </div>

            <form onSubmit={handleSendMessage} className="mt-3 pt-2 border-t border-[#1b202c]">
              <div className="flex items-center gap-2">
                <input
                  type="text"
                  value={inputQuery}
                  onChange={(e) => setInputQuery(e.target.value)}
                  placeholder="Спросите про BIOS, XMP, PBO, ReBAR, FPS..."
                  className="flex-1 bg-[#131620] border border-[#222736] text-slate-200 text-xs px-3 py-2 rounded-lg focus:outline-none focus:border-amber-500"
                />
                <button
                  type="submit"
                  disabled={!inputQuery.trim() || isSendingChat}
                  className="bg-amber-500 hover:bg-amber-400 text-slate-950 p-2 rounded-lg transition-colors cursor-pointer disabled:opacity-40"
                >
                  <Send className="w-3.5 h-3.5" />
                </button>
              </div>
            </form>
          </div>
        </div>

        {/* Footer */}
        <div className="px-5 py-2.5 bg-[#12151e] border-t border-[#1f2535] text-[11px] text-slate-400 flex flex-col sm:flex-row items-center justify-between gap-2">
          <div className="flex items-center gap-1.5 text-emerald-400/90">
            <ShieldCheck className="w-3.5 h-3.5" />
            <span>ИИ никогда не удаляет файлы и не изменяет BIOS автоматически — только попунктные инструкции.</span>
          </div>
          <span className="font-mono text-slate-500 text-[10px]">
            Model: Gemini 4 Hydrogen (Free)
          </span>
        </div>
      </div>
    </div>
  );
};
