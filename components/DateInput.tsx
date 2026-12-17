"use client";

import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { CalendarDays, ChevronLeft, ChevronRight } from "lucide-react";

type Props = {
  value: string; // YYYY-MM-DD o ""
  onChange: (value: string) => void;
  id?: string;
  required?: boolean;
  disabled?: boolean;
  min?: string;
  max?: string;
};

const MONTHS = [
  "Enero",
  "Febrero",
  "Marzo",
  "Abril",
  "Mayo",
  "Junio",
  "Julio",
  "Agosto",
  "Septiembre",
  "Octubre",
  "Noviembre",
  "Diciembre",
];
const WEEKDAYS = ["L", "M", "X", "J", "V", "S", "D"];

const pad = (n: number) => String(n).padStart(2, "0");
const iso = (y: number, m: number, d: number) => `${y}-${pad(m + 1)}-${pad(d)}`;
const parse = (s: string) => {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(s);
  return m ? { y: +m[1], m: +m[2] - 1, d: +m[3] } : null;
};
const todayIso = () => {
  const n = new Date();
  return iso(n.getFullYear(), n.getMonth(), n.getDate());
};
const label = (s: string) => {
  const p = parse(s);
  return p ? `${p.d} ${MONTHS[p.m].slice(0, 3).toLowerCase()} ${p.y}` : "";
};

// Selector de fecha propio: calendario en desplegable, semana desde el lunes.
export default function DateInput({ value, onChange, id, required, disabled, min, max }: Props) {
  const sel = parse(value);
  const now = new Date();
  const [open, setOpen] = useState(false);
  const [view, setView] = useState({ y: sel?.y ?? now.getFullYear(), m: sel?.m ?? now.getMonth() });
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);
  const btnRef = useRef<HTMLButtonElement>(null);
  const popRef = useRef<HTMLDivElement>(null);

  function toggle() {
    if (!open) {
      const p = parse(value);
      if (p) setView({ y: p.y, m: p.m });
    }
    setOpen(!open);
  }

  useLayoutEffect(() => {
    if (!open || !btnRef.current) return;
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
  }, [open, view]);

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

  function shift(delta: number) {
    setView((v) => {
      const d = new Date(v.y, v.m + delta, 1);
      return { y: d.getFullYear(), m: d.getMonth() };
    });
  }

  function pick(v: string) {
    onChange(v);
    setOpen(false);
    btnRef.current?.focus();
  }

  const first = new Date(view.y, view.m, 1);
  const offset = (first.getDay() + 6) % 7;
  const daysInMonth = new Date(view.y, view.m + 1, 0).getDate();
  const cells: (number | null)[] = [
    ...Array<null>(offset).fill(null),
    ...Array.from({ length: daysInMonth }, (_, i) => i + 1),
  ];
  const today = todayIso();
  const outOfRange = (v: string) => (min ? v < min : false) || (max ? v > max : false);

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
        <span>{value ? label(value) : "Elegir fecha"}</span>
      </button>
      {required && (
        <input className="date-required" tabIndex={-1} aria-hidden="true" required value={value} onChange={() => {}} />
      )}
      {open &&
        createPortal(
          <div
            ref={popRef}
            className="datepicker"
            role="dialog"
            aria-label="Calendario"
            style={{ top: pos?.top ?? -9999, left: pos?.left ?? -9999 }}
          >
            <div className="dp-head">
              <button type="button" className="dp-nav" aria-label="Mes anterior" onClick={() => shift(-1)}>
                <ChevronLeft size={18} />
              </button>
              <strong>
                {MONTHS[view.m]} {view.y}
              </strong>
              <button type="button" className="dp-nav" aria-label="Mes siguiente" onClick={() => shift(1)}>
                <ChevronRight size={18} />
              </button>
            </div>
            <div className="dp-grid dp-weekdays">
              {WEEKDAYS.map((w) => (
                <span key={w}>{w}</span>
              ))}
            </div>
            <div className="dp-grid">
              {cells.map((d, i) => {
                if (d === null) return <span key={`e${i}`} />;
                const v = iso(view.y, view.m, d);
                return (
                  <button
                    key={v}
                    type="button"
                    className={`dp-day${v === value ? " selected" : ""}${v === today ? " today" : ""}`}
                    disabled={outOfRange(v)}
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
              <button type="button" className="dp-link" disabled={outOfRange(today)} onClick={() => pick(today)}>
                Hoy
              </button>
            </div>
          </div>,
          document.body
        )}
    </>
  );
}
