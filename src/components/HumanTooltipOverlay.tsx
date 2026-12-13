import React, { useEffect, useRef, useState } from 'react';
import { HumanTooltipEntry, resolveHumanTooltip } from '../data/humanTooltips';
import { HelpCircle } from 'lucide-react';

interface TooltipState {
  entry: HumanTooltipEntry;
  anchorRect: DOMRect;
}

export const HumanTooltipOverlay: React.FC = () => {
  const [tooltip, setTooltip] = useState<TooltipState | null>(null);
  const [coords, setCoords] = useState<{ left: number; top: number; ready: boolean }>({
    left: 0,
    top: 0,
    ready: false,
  });

  const timerRef = useRef<number | null>(null);
  const activeTargetRef = useRef<HTMLElement | null>(null);
  const cardRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    // Only show hover tooltip clouds on mouse/fine pointer devices so touch taps aren't cluttered
    const supportsHover =
      typeof window !== 'undefined' &&
      window.matchMedia &&
      window.matchMedia('(hover: hover)').matches;
    if (!supportsHover) return;

    const clearTimer = () => {
      if (timerRef.current !== null) {
        window.clearTimeout(timerRef.current);
        timerRef.current = null;
      }
    };

    const hideTooltip = () => {
      clearTimer();
      activeTargetRef.current = null;
      setTooltip(null);
      setCoords({ left: 0, top: 0, ready: false });
    };

    const handleMouseOver = (e: MouseEvent) => {
      const raw = e.target as HTMLElement | null;
      if (!raw) return;

      const candidate = raw.closest(
        '[data-htip], [data-htip-title], button, a, select, label, input[type="range"], input[type="checkbox"], [role="switch"], [role="button"]'
      ) as HTMLElement | null;

      if (!candidate) {
        hideTooltip();
        return;
      }

      if (candidate === activeTargetRef.current) return;

      const entry = resolveHumanTooltip(candidate);
      if (!entry) {
        hideTooltip();
        return;
      }

      clearTimer();
      activeTargetRef.current = candidate;

      timerRef.current = window.setTimeout(() => {
        if (!document.contains(candidate)) return;
        const rect = candidate.getBoundingClientRect();
        setCoords((prev) => ({ ...prev, ready: false }));
        setTooltip({ entry, anchorRect: rect });
      }, 340);
    };

    const handleMouseOut = (e: MouseEvent) => {
      const target = activeTargetRef.current;
      if (!target) return;
      const related = e.relatedTarget as Node | null;
      if (!related || !target.contains(related)) {
        hideTooltip();
      }
    };

    document.addEventListener('mouseover', handleMouseOver, true);
    document.addEventListener('mouseout', handleMouseOut, true);
    window.addEventListener('scroll', hideTooltip, true);
    window.addEventListener('mousedown', hideTooltip, true);
    window.addEventListener('keydown', hideTooltip, true);

    return () => {
      clearTimer();
      document.removeEventListener('mouseover', handleMouseOver, true);
      document.removeEventListener('mouseout', handleMouseOut, true);
      window.removeEventListener('scroll', hideTooltip, true);
      window.removeEventListener('mousedown', hideTooltip, true);
      window.removeEventListener('keydown', hideTooltip, true);
    };
  }, []);

  // Smart viewport-safe positioning near hovered element
  useEffect(() => {
    if (!tooltip || !cardRef.current) return;
    const cardRect = cardRef.current.getBoundingClientRect();
    const { anchorRect } = tooltip;
    const margin = 12;
    const vw = window.innerWidth;
    const vh = window.innerHeight;

    let left = anchorRect.left + anchorRect.width / 2 - cardRect.width / 2;
    if (left < margin) left = margin;
    if (left + cardRect.width > vw - margin) {
      left = Math.max(margin, vw - margin - cardRect.width);
    }

    // Prefer below the element; flip above if bottom overflows
    let top = anchorRect.bottom + 8;
    if (top + cardRect.height > vh - margin) {
      const aboveTop = anchorRect.top - cardRect.height - 8;
      if (aboveTop >= margin) {
        top = aboveTop;
      } else {
        top = Math.max(margin, vh - margin - cardRect.height);
      }
    }

    setCoords({ left, top, ready: true });
  }, [tooltip]);

  if (!tooltip) return null;

  return (
    <div
      ref={cardRef}
      role="tooltip"
      style={{
        left: `${coords.left}px`,
        top: `${coords.top}px`,
      }}
      className={`fixed z-[9999] pointer-events-none max-w-[335px] rounded-xl bg-[#0B1325]/95 backdrop-blur-md border border-[#3B82F6]/70 px-3.5 py-2.5 shadow-2xl shadow-black/75 transition-opacity duration-200 ${
        coords.ready ? 'opacity-100' : 'opacity-0'
      }`}
    >
      <div className="flex items-start gap-2">
        <HelpCircle className="w-3.5 h-3.5 text-[#60A5FA] shrink-0 mt-0.5" />
        <div className="space-y-1 min-w-0">
          <div className="text-xs font-bold text-[#60A5FA] leading-snug">
            {tooltip.entry.title}
          </div>
          <p className="text-[11.5px] text-white/95 leading-relaxed whitespace-normal break-words">
            {tooltip.entry.desc}
          </p>
          {tooltip.entry.result && (
            <p className="text-[11px] font-semibold text-[#34D399] leading-snug pt-0.5">
              Что изменится: {tooltip.entry.result}
            </p>
          )}
        </div>
      </div>
    </div>
  );
};
