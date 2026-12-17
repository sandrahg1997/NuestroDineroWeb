import type { Frequency } from "./types";
import { parseAmount } from "./ingest";

export const eur = new Intl.NumberFormat("es-ES", { style: "currency", currency: "EUR" });

// Para sumar frecuencias distintas hace falta un equivalente mensual: la
// semanal se multiplica por 52/12 y la anual se divide entre 12.
export const MONTHLY_FACTOR: Record<Frequency, number> = { weekly: 52 / 12, monthly: 1, yearly: 1 / 12 };
export function monthlyEquivalent(amount: number, frequency: Frequency) {
  return amount * MONTHLY_FACTOR[frequency];
}
export function monthKey(date = new Date()) {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-01`;
}
export function dateKey(date = new Date()) {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
}
export function relativeDayLabel(value: string) {
  if (value === dateKey()) return "Hoy";
  const yesterday = new Date();
  yesterday.setDate(yesterday.getDate() - 1);
  if (value === dateKey(yesterday)) return "Ayer";
  return new Date(`${value}T12:00:00`).toLocaleDateString("es-ES", { day: "numeric", month: "short" });
}
// Columnas del listado de Movimientos. Deja fuera receipt_text (el texto OCR
// completo de cada ticket), que pesa mucho y la lista no usa.
export const TRANSACTION_LIST_FIELDS =
  "id,household_id,user_id,concept,amount,date,category_id,type,note,merchant,recurring_id,created_at,category:categories(*)";
export function cn(...classes: Array<string | false | null | undefined>) {
  return classes.filter(Boolean).join(" ");
}

// Tonos apagados a juego con la paleta ciruela + dorado.
const CATEGORY_PALETTE = ["#8a4aa8", "#c99a4b", "#c0587a", "#5f9e80", "#5b74a6", "#b07656", "#9486ad", "#4b8a90"];

// Color determinista por nombre de categoría: mismo color en el donut y en las listas de movimientos.
export function categoryColor(name: string) {
  let hash = 0;
  for (let i = 0; i < name.length; i++) hash = (hash * 31 + name.charCodeAt(i)) | 0;
  return CATEGORY_PALETTE[Math.abs(hash) % CATEGORY_PALETTE.length];
}

export function savingsTier(rate: number): { label: string; className: "good" | "neutral" | "warn" } {
  if (rate < 0) return { label: "Números rojos", className: "warn" };
  if (rate < 10) return { label: "Bajo", className: "neutral" };
  if (rate < 20) return { label: "En progreso", className: "neutral" };
  if (rate < 35) return { label: "Muy bien", className: "good" };
  return { label: "Excelente", className: "good" };
}

export function formatDateEs(value: string) {
  return new Date(`${value}T12:00:00`).toLocaleDateString("es-ES", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  });
}

export function monthLabel(key: string) {
  const label = new Date(`${key}-01T12:00:00`).toLocaleDateString("es-ES", { month: "short", year: "numeric" });
  return label.charAt(0).toUpperCase() + label.slice(1);
}

export function nextMonthKey(key: string) {
  let [y, m] = key.split("-").map(Number);
  m++;
  if (m > 12) {
    m = 1;
    y++;
  }
  return `${y}-${String(m).padStart(2, "0")}`;
}

export function prevMonthKey(key: string) {
  let [y, m] = key.split("-").map(Number);
  m--;
  if (m < 1) {
    m = 12;
    y--;
  }
  return `${y}-${String(m).padStart(2, "0")}`;
}

export function monthRange(startKey: string, endKey: string) {
  const months: string[] = [];
  let [y, m] = startKey.split("-").map(Number);
  const [ey, em] = endKey.split("-").map(Number);
  while (y < ey || (y === ey && m <= em)) {
    months.push(`${y}-${String(m).padStart(2, "0")}`);
    m++;
    if (m > 12) {
      m = 1;
      y++;
    }
  }
  return months;
}

export function transactionsHref(
  opts: { type?: "expense" | "income"; category?: string | null; from?: string; to?: string } = {}
) {
  const qs = new URLSearchParams();
  if (opts.type) qs.set("type", opts.type);
  if (opts.category) qs.set("category", opts.category);
  if (opts.from) qs.set("from", opts.from);
  if (opts.to) qs.set("to", opts.to);
  const query = qs.toString();
  return query ? `/transactions?${query}` : "/transactions";
}

export function defaultPeriodName(start: string, end: string) {
  const startDate = new Date(`${start}T12:00:00`);
  const endDate = new Date(`${end}T12:00:00`);
  const lastDayOfMonth = new Date(startDate.getFullYear(), startDate.getMonth() + 1, 0).getDate();
  const isFullCalendarMonth =
    startDate.getDate() === 1 &&
    endDate.getDate() === lastDayOfMonth &&
    endDate.getMonth() === startDate.getMonth() &&
    endDate.getFullYear() === startDate.getFullYear();
  if (isFullCalendarMonth) {
    const label = startDate.toLocaleDateString("es-ES", { month: "long", year: "numeric" });
    return label.charAt(0).toUpperCase() + label.slice(1);
  }
  return `${formatDateEs(start)} – ${formatDateEs(end)}`;
}

// Avisa a la pareja de un movimiento recién creado (push). No bloquea ni falla:
// `keepalive` deja que la petición termine aunque se navegue a otra página.
export function notifyPartnerActivity(transactionId: string) {
  fetch("/api/push/activity", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ transactionId }),
    keepalive: true,
  }).catch(() => {});
}

// El concepto es opcional al escribir, pero se guarda siempre con algo para que
// ninguna lista quede sin nombre: lo escrito, el primer sustituto que no esté
// vacío (comercio, categoría…) o el tipo de movimiento.
export function conceptOrDefault(concept: string, type: "expense" | "income", ...fallbacks: (string | undefined)[]) {
  const first = [concept, ...fallbacks].map((v) => v?.trim()).find(Boolean);
  return first ?? (type === "income" ? "Ingreso" : "Gasto");
}

// Evento del navegador: se ha cambiado «¿Es cuenta remunerada?» en este espacio.
export const INVESTMENT_CHANGED = "ourmoney:investment-changed";

// Importe tecleado en español → número. «1.200» son mil doscientos (no 1,2), «12,5» y
// «12.50» son doce y pico, y «1.234,56» tiene miles y decimales. Vacío → 0; si no es un
// número → NaN (los formularios ya comprueban que sea mayor que cero).
export function parseMoney(text: string): number {
  if (!text.trim()) return 0;
  const n = parseAmount(text);
  return n === null ? NaN : n;
}
