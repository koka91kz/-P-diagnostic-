import React from 'react';
import { X, BookOpen, ShieldCheck, Cpu, Wifi, Gamepad2, CheckCircle2 } from 'lucide-react';

interface StartGuideModalProps {
  isOpen: boolean;
  onClose: () => void;
}

export const StartGuideModal: React.FC<StartGuideModalProps> = ({ isOpen, onClose }) => {
  if (!isOpen) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/80 backdrop-blur-md p-4 animate-fadeIn">
      <div className="relative w-full max-w-3xl bg-[#13161F] border border-[#222736] rounded-2xl shadow-2xl overflow-hidden flex flex-col max-h-[90vh]">
        
        {/* Header */}
        <div className="flex items-center justify-between px-6 py-4 border-b border-[#222736] bg-[#0B0D12]">
          <div className="flex items-center space-x-3">
            <div className="p-2 bg-amber-500/10 border border-amber-500/20 rounded-xl text-amber-400">
              <BookOpen className="w-6 h-6" />
            </div>
            <div>
              <h2 className="text-lg font-bold text-slate-100">Инструкция: С чего начать и по порядку</h2>
              <p className="text-xs text-slate-400">Полное руководство по безопасному ускорению CS2 и ПК (v1.5)</p>
            </div>
          </div>
          <button
            onClick={onClose}
            className="p-2 text-slate-400 hover:text-slate-100 bg-[#1A1F2E] hover:bg-[#252B3D] rounded-xl transition"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Content */}
        <div className="p-6 overflow-y-auto space-y-6 text-slate-300 text-sm">
          
          {/* Android Warning Banner */}
          <div className="p-4 rounded-xl bg-amber-500/10 border border-amber-500/30 flex items-start space-x-3 text-amber-200">
            <span className="text-xl">💡</span>
            <div className="space-y-1">
              <h4 className="font-bold text-amber-300 text-xs uppercase tracking-wider">Важное напоминание про .EXE файлы</h4>
              <p className="text-xs text-amber-200/90 leading-relaxed">
                Файл <strong className="text-white">CS2CompReady.exe</strong> — это полноценная программа для настольных ПК и ноутбуков под управлением <strong className="text-white">Windows 10 / 11</strong>. На смартфонах с Android запустить `.exe` невозможно (поэтому телефон предлагает открыть его как текст или архив). Перекиньте скачанный файл на свой компьютер с Windows (по USB, в Телеграм или через облако) и запускайте там!
              </p>
            </div>
          </div>

          {/* Step 1 */}
          <div className="flex items-start space-x-4 p-4 rounded-xl bg-[#1A1F2E]/60 border border-[#2B3548]">
            <div className="flex-shrink-0 w-8 h-8 rounded-full bg-amber-500/20 border border-amber-500/40 text-amber-400 flex items-center justify-center font-bold text-sm">
              1
            </div>
            <div className="space-y-1">
              <h3 className="font-semibold text-slate-100 flex items-center space-x-2">
                <span>Запуск и установка .EXE</span>
                <span className="text-xs px-2 py-0.5 rounded bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">Safe-by-Design</span>
              </h3>
              <p className="text-slate-400 text-xs leading-relaxed">
                Запустите скачанный файл <strong className="text-slate-200">CS2CompReady.exe</strong> от имени Администратора. Приложение автоматически создаст защищенную рабочую папку <code className="text-amber-400">C:\CS2CompReady</code> для бэкапов и выведет аккуратный ярлык на Рабочий стол. Больше файлы не будут распаковываться на рабочий стол при обновлениях.
              </p>
            </div>
          </div>

          {/* Step 2 */}
          <div className="flex items-start space-x-4 p-4 rounded-xl bg-[#1A1F2E]/60 border border-[#2B3548]">
            <div className="flex-shrink-0 w-8 h-8 rounded-full bg-amber-500/20 border border-amber-500/40 text-amber-400 flex items-center justify-center font-bold text-sm">
              2
            </div>
            <div className="space-y-1">
              <h3 className="font-semibold text-slate-100 flex items-center space-x-2">
                <span>Создание бэкапа и точки восстановления</span>
                <ShieldCheck className="w-4 h-4 text-emerald-400" />
              </h3>
              <p className="text-slate-400 text-xs leading-relaxed">
                Перед применением твиков создайте точку восстановления Windows (Checkpoint-Computer) и резервную копию реестра (<code className="text-amber-400">Backups\restore.reg</code>). Это гарантирует 100% обратимость любых изменений в один клик.
              </p>
            </div>
          </div>

          {/* Step 3 */}
          <div className="flex items-start space-x-4 p-4 rounded-xl bg-[#1A1F2E]/60 border border-[#2B3548]">
            <div className="flex-shrink-0 w-8 h-8 rounded-full bg-amber-500/20 border border-amber-500/40 text-amber-400 flex items-center justify-center font-bold text-sm">
              3
            </div>
            <div className="space-y-1">
              <h3 className="font-semibold text-slate-100 flex items-center space-x-2">
                <span>Проверка готовности к FACEIT и железа</span>
                <Cpu className="w-4 h-4 text-indigo-400" />
              </h3>
              <p className="text-slate-400 text-xs leading-relaxed">
                Откройте карточку <strong className="text-slate-200">«Буст CS2 и FACEIT»</strong>, чтобы проверить статус Secure Boot и TPM 2.0 (зеленые индикаторы обязательны для FACEIT AC). На главном экране проверьте температуры процессора, видеокарты и двухканальный режим ОЗУ.
              </p>
            </div>
          </div>

          {/* Step 4 */}
          <div className="flex items-start space-x-4 p-4 rounded-xl bg-[#1A1F2E]/60 border border-[#2B3548]">
            <div className="flex-shrink-0 w-8 h-8 rounded-full bg-amber-500/20 border border-amber-500/40 text-amber-400 flex items-center justify-center font-bold text-sm">
              4
            </div>
            <div className="space-y-1">
              <h3 className="font-semibold text-slate-100 flex items-center space-x-2">
                <span>Последовательная оптимизация разделов</span>
                <Wifi className="w-4 h-4 text-cyan-400" />
              </h3>
              <div className="text-slate-400 text-xs space-y-1 mt-1">
                <p>• <strong className="text-slate-200">Сеть и пинг:</strong> Сделайте замер пинга, выберите Cloudflare 1.1.1.1 и отключите алгоритм Нейгла (TCPNoDelay).</p>
                <p>• <strong className="text-slate-200">Буст всех игр:</strong> Включите авто-буст при старте cs2.exe и защиту от перегрева для ноутбуков.</p>
                <p>• <strong className="text-slate-200">Конфиг CS2:</strong> Выберите пресет <code className="text-amber-400">autoexec.cfg</code> и сохраните его в папку игры.</p>
              </div>
            </div>
          </div>

          {/* Step 5 */}
          <div className="flex items-start space-x-4 p-4 rounded-xl bg-[#1A1F2E]/60 border border-[#2B3548]">
            <div className="flex-shrink-0 w-8 h-8 rounded-full bg-emerald-500/20 border border-emerald-500/40 text-emerald-400 flex items-center justify-center font-bold text-sm">
              5
            </div>
            <div className="space-y-1">
              <h3 className="font-semibold text-slate-100 flex items-center space-x-2">
                <span>Запуск CS2 и игра без лагов</span>
                <Gamepad2 className="w-4 h-4 text-emerald-400" />
              </h3>
              <p className="text-slate-400 text-xs leading-relaxed">
                Запустите CS2. Программа автоматически обнаружит процесс, активирует максимальную производительность процессора, очистит кэш ОЗУ (Standby List) и заблокирует фоновые обновления Windows Update во время матча (Anti-Lag Guard).
              </p>
            </div>
          </div>

        </div>

        {/* Footer */}
        <div className="px-6 py-4 border-t border-[#222736] bg-[#0B0D12] flex justify-end">
          <button
            onClick={onClose}
            className="px-6 py-2.5 bg-gradient-to-r from-amber-500 to-amber-600 hover:from-amber-600 hover:to-amber-700 text-slate-950 font-semibold rounded-xl transition shadow-lg shadow-amber-500/20 flex items-center space-x-2 text-sm"
          >
            <CheckCircle2 className="w-4 h-4" />
            <span>Всё понятно, приступить</span>
          </button>
        </div>

      </div>
    </div>
  );
};
