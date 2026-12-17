"use client";

import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { CalendarDays, ChevronLeft, ChevronRight } from "lucide-react";
import { addDays, dateLabel, inRange, isoDate, MONTHS, monthCells, parseDate, shiftMonth } from "@/lib/calendar";
import { dateKey } from "@/lib/utils";

type Props = {
  value: string; // YYYY-MM-DD o ""
  onChange: (value: string) => void;
  id?: string;
  required?: boolean;
  disabled?: boolean;
  min?: string;
  max?: string;
  // Pinta el tramo entre estas dos fechas (para pares Desde/Hasta).
  rangeFrom?: string;
  rangeTo?: string;
  // Muestra «Ayer» junto a «Hoy», para apuntar gastos recientes.
  quick?: boolean;
};

const WEEKDAYS = ["L", "M", "X", "J", "V", "S", "D"];
const SHEET_QUERY = "(max-width: 600px)";

// Selector de fecha propio: calendario en desplegable (hoja inferior en móvil),
// semana desde el lunes y manejable con teclado.
export default function DateInput({
  value,
  onChange,
  id,
  required,
  disabled,
  min,
  max,
  rangeFrom,
  rangeTo,
  quick,
}: Props) {
  const sel = parseDate(value);
  const now = new Date();
  const [open, setOpen] = useState(false);
  const [sheet, setSheet] = useState(false);
  const [view, setView] = useState({ y: sel?.y ?? now.getFullYear(), m: sel?.m ?? now.getMonth() });
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);
  const btnRef = useRef<HTMLButtonElement>(null);
  const popRef = useRef<HTMLDivElement>(null);
  // Día que debe recibir el foco tras el siguiente render (navegación con teclado).
  const focusRef = useRef<string | null>(null);

  function toggle() {
    if (!open) {
      const p = parseDate(value);
      if (p) setView({ y: p.y, m: p.m });
      setSheet(window.matchMedia(SHEET_QUERY).matches);
    }
    setOpen(!open);
  }

  useLayoutEffect(() => {
    if (!open || sheet || !btnRef.current) return;
    const place = () => {
      const r = btnRef.current!.getBoundingClientRect();
      const w = Math.min(308, window.innerWidth - 16);
      const h = popRef.current?.offsetHeight ?? 340;
      const left = Math.max(8, Math.min(r.left, window.innerWidth - w - 8));
      const below = r.bottom + 6;
      const top = below + h > window.innerHeight - 8 && r.top - h - 6 > 8 ? r.top - h - 6 : below;
      setPos({ top, left });
    };
    place();
    window.addEventListener("resize", place);
    window.addEventListener("scroll", place, true);
    return () => {
      window.removeEventListener("resize", place);
      window.removeEventListener("scroll", place, true);
    };
  }, [open, sheet, view]);

  // Al abrir, el foco pasa al día elegido (o a hoy); con el teclado se mueve por días.
  useEffect(() => {
    if (!open) return;
    const want = focusRef.current;
    focusRef.current = null;
    const pop = popRef.current;
    if (!pop) return;
    const target =
      (want && pop.querySelector<HTMLElement>(`[data-date="${want}"]:not(:disabled)`)) ||
      pop.querySelector<HTMLElement>(".dp-day.selected, .dp-day.today, .dp-day:not(:disabled)");
    target?.focus({ preventScroll: true });
  }, [open, view]);

  function onGridKey(e: React.KeyboardEvent) {
    const cur = (document.activeElement as HTMLElement | null)?.dataset.date;
    if (!cur) return;
    const step: Record<string, number> = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 };
    if (!(e.key in step)) return;
    e.preventDefault();
    const next = addDays(cur, step[e.key]);
    const p = parseDate(next);
    if (!p) return;
    focusRef.current = next;
    if (p.y !== view.y || p.m !== view.m) setView({ y: p.y, m: p.m });
    else popRef.current?.querySelector<HTMLElement>(`[data-date="${next}"]:not(:disabled)`)?.focus();
  }

  // Tab no sale del calendario mientras está abierto.
  function onPopKey(e: React.KeyboardEvent) {
    if (e.key !== "Tab") return;
    const els = popRef.current?.querySelectorAll<HTMLElement>("button:not([disabled])");
    if (!els?.length) return;
    const first = els[0];
    const last = els[els.length - 1];
    if (e.shiftKey && document.activeElement === first) {
      e.preventDefault();
      last.focus();
    } else if (!e.shiftKey && document.activeElement === last) {
      e.preventDefault();
      first.focus();
    }
  }

  useEffect(() => {
    if (!open) return;
    const down = (e: MouseEvent | TouchEvent) => {
      const t = e.target as Node;
      if (popRef.current?.contains(t) || btnRef.current?.contains(t)) return;
      setOpen(false);
    };
    const key = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.stopPropagation();
        setOpen(false);
        btnRef.current?.focus();
      }
    };
    document.addEventListener("mousedown", down);
    document.addEventListener("touchstart", down);
    document.addEventListener("keydown", key, true);
    return () => {
      document.removeEventListener("mousedown", down);
      document.removeEventListener("touchstart", down);
      document.removeEventListener("keydown", key, true);
    };
  }, [open]);

  function pick(v: string) {
    onChange(v);
    setOpen(false);
    btnRef.current?.focus();
  }

  const cells = monthCells(view.y, view.m);
  const today = dateKey();
  const yesterday = addDays(today, -1);
  const ok = (v: string) => inRange(v, min, max);
  const hasRange = Boolean(rangeFrom && rangeTo && rangeFrom <= rangeTo);

  return (
    <>
      <button
        ref={btnRef}
        id={id}
        type="button"
        className={`input date-trigger${value ? "" : " empty"}`}
        disabled={disabled}
        aria-haspopup="dialog"
        aria-expanded={open}
        onClick={toggle}
      >
        <CalendarDays size={16} aria-hidden="true" />
        <span>{value ? dateLabel(value) : "Elegir fecha"}</span>
      </button>
      {required && (
        <input className="date-required" tabIndex={-1} aria-hidden="true" required value={value} onChange={() => {}} />
      )}
      {open &&
        createPortal(
          <>
            {sheet && <div className="dp-backdrop" aria-hidden="true" />}
            <div
              ref={popRef}
              className={`datepicker${sheet ? " dp-sheet" : ""}`}
              role="dialog"
              aria-label="Calendario"
              onKeyDown={onPopKey}
              style={sheet ? undefined : { top: pos?.top ?? -9999, left: pos?.left ?? -9999 }}
            >
              <div className="dp-head">
                <button
                  type="button"
                  className="dp-nav"
                  aria-label="Mes anterior"
                  onClick={() => setView(shiftMonth(view, -1))}
                >
                  <ChevronLeft size={18} />
                </button>
                <strong>
                  {MONTHS[view.m]} {view.y}
                </strong>
                <button
                  type="button"
                  className="dp-nav"
                  aria-label="Mes siguiente"
                  onClick={() => setView(shiftMonth(view, 1))}
                >
                  <ChevronRight size={18} />
                </button>
              </div>
              <div className="dp-grid dp-weekdays">
                {WEEKDAYS.map((w) => (
                  <span key={w}>{w}</span>
                ))}
              </div>
              <div className="dp-grid" onKeyDown={onGridKey}>
                {cells.map((d, i) => {
                  if (d === null) return <span key={`e${i}`} />;
                  const v = isoDate(view.y, view.m, d);
                  const inside = hasRange && v >= rangeFrom! && v <= rangeTo!;
                  return (
                    <button
                      key={v}
                      type="button"
                      data-date={v}
                      className={`dp-day${v === value ? " selected" : ""}${v === today ? " today" : ""}${
                        inside ? " in-range" : ""
                      }`}
                      disabled={!ok(v)}
                      onClick={() => pick(v)}
                    >
                      {d}
                    </button>
                  );
                })}
              </div>
              <div className="dp-foot">
                {!required ? (
                  <button type="button" className="dp-link" onClick={() => pick("")}>
                    Borrar
                  </button>
                ) : (
                  <span />
                )}
                <span className="dp-quick">
                  {quick && (
                    <button type="button" className="dp-link" disabled={!ok(yesterday)} onClick={() => pick(yesterday)}>
                      Ayer
                    </button>
                  )}
                  <button type="button" className="dp-link" disabled={!ok(today)} onClick={() => pick(today)}>
                    Hoy
                  </button>
                </span>
              </div>
            </div>
          </>,
          document.body
        )}
    </>
  );
}
