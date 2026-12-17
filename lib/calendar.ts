// Lógica pura del selector de fecha (DateInput): sin React ni zonas horarias.

export const MONTHS = [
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

const pad = (n: number) => String(n).padStart(2, "0");

export function isoDate(y: number, m: number, d: number) {
  return `${y}-${pad(m + 1)}-${pad(d)}`;
}

// "2026-12-17" → { y: 2026, m: 11, d: 17 } (m va de 0 a 11). Rechaza fechas que no existen.
export function parseDate(s: string) {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(s);
  if (!m) return null;
  const y = +m[1];
  const mo = +m[2] - 1;
  const d = +m[3];
  const check = new Date(y, mo, d);
  if (check.getFullYear() !== y || check.getMonth() !== mo || check.getDate() !== d) return null;
  return { y, m: mo, d };
}

export function addDays(s: string, days: number) {
  const p = parseDate(s);
  if (!p) return s;
  const d = new Date(p.y, p.m, p.d + days);
  return isoDate(d.getFullYear(), d.getMonth(), d.getDate());
}

// Casillas del mes con la semana empezando en lunes: huecos (null) y días 1..n.
export function monthCells(y: number, m: number): (number | null)[] {
  const offset = (new Date(y, m, 1).getDay() + 6) % 7;
  const days = new Date(y, m + 1, 0).getDate();
  return [...Array<null>(offset).fill(null), ...Array.from({ length: days }, (_, i) => i + 1)];
}

export function shiftMonth(view: { y: number; m: number }, delta: number) {
  const d = new Date(view.y, view.m + delta, 1);
  return { y: d.getFullYear(), m: d.getMonth() };
}

export function inRange(v: string, min?: string, max?: string) {
  return !((min && v < min) || (max && v > max));
}

// Texto del botón: "17 dic 2026".
export function dateLabel(s: string) {
  const p = parseDate(s);
  return p ? `${p.d} ${MONTHS[p.m].slice(0, 3).toLowerCase()} ${p.y}` : "";
}
