// Previsión de una cuenta remunerada: cuánto dinero habrá y cuánto generará,
// suponiendo que cada mes entra lo mismo que en el actual. Funciones puras.
import { recurringOccurrences } from "./forecast";
import {
  addDays,
  computeInterest,
  dailyRate,
  paymentDate,
  type InterestMovement,
  type InterestPayment,
  type InvestmentSettings,
} from "./interest";
import type { Frequency, TransactionType } from "./types";

export type ForecastSchedule = {
  type: TransactionType;
  amount: number | string;
  frequency: Frequency;
  next_date: string;
  end_date?: string | null;
};

export type InterestHorizon = {
  date: string;
  /** Dinero en la cuenta ese día, con los intereses cobrados hasta entonces. */
  balance: number;
  /** Ingresos y gastos que se esperan desde mañana. */
  income: number;
  expense: number;
  /** Intereses que se abonan hasta esa fecha, incluidos los borradores sin aceptar. */
  paid: number;
  /** Interés neto que se genera desde mañana hasta esa fecha. */
  earned: number;
};

export type InterestForecast = {
  balanceToday: number;
  /** Lo que se supone que entra cada mes. */
  monthly: number;
  /** De qué mes sale esa cifra: el anterior solo si este aún no tiene ingresos. */
  source: "current" | "previous";
  /** Interés neto de todos los días del periodo, pasados y estimados. */
  periodInterest: number;
  close: InterestHorizon;
  year: InterestHorizon;
};

const cents = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;
const monthStart = (date: string) => `${date.slice(0, 7)}-01`;
const shiftMonth = (month: string, by: number) => {
  const d = new Date(`${month}T00:00:00Z`);
  d.setUTCMonth(d.getUTCMonth() + by);
  return d.toISOString().slice(0, 10);
};

export function forecastInterest(input: {
  movements: InterestMovement[];
  recurring: ForecastSchedule[];
  payments: InterestPayment[];
  settings: InvestmentSettings;
  today: string;
  start: string;
  end: string;
}): InterestForecast | null {
  const { settings, today, start, end } = input;
  const movements = input.movements.map((m) => ({ ...m, date: m.date.slice(0, 10), amount: Number(m.amount) }));
  const summary = computeInterest({ movements, payments: input.payments, settings, today });
  if (!summary.today) return null;

  const tomorrow = addDays(today, 1);
  const yearDate = paymentDate(shiftMonth(monthStart(today), 12), Number(today.slice(8, 10)));
  const last = end > yearDate ? end : yearDate;
  const thisMonth = monthStart(today);
  const nextMonthStart = shiftMonth(thisMonth, 1);

  // Los intereses cobrados no son dinero que se vaya a aportar cada mes.
  const interestIds = new Set(input.payments.map((p) => p.transaction_id).filter(Boolean));
  const deposits = movements.filter((m) => m.type === "income" && !interestIds.has(m.id));
  const depositsIn = (month: string) =>
    deposits.filter((m) => monthStart(m.date) === month).map((m) => ({ date: m.date, amount: m.amount }));
  const scheduled = (type: TransactionType, to: string) =>
    input.recurring
      .filter((r) => r.type === type)
      .flatMap((r) => recurringOccurrences(r, tomorrow, to).map((date) => ({ date, amount: Number(r.amount) })));

  const stillToCome = scheduled("income", addDays(nextMonthStart, -1));
  let template = [...depositsIn(thisMonth), ...stillToCome];
  let source: InterestForecast["source"] = "current";
  const extra = new Map<string, { income: number; expense: number }>();
  const add = (date: string, type: TransactionType, amount: number) => {
    const day = extra.get(date) ?? { income: 0, expense: 0 };
    day[type] += amount;
    extra.set(date, day);
  };

  // Ya apuntados con fecha futura y recurrentes de gasto: se conocen de antemano.
  for (const m of movements) if (m.date > today) add(m.date, m.type, m.amount);
  for (const o of scheduled("expense", last)) add(o.date, "expense", o.amount);

  for (const o of stillToCome) add(o.date, "income", o.amount);
  if (!template.length) {
    const previous = depositsIn(shiftMonth(thisMonth, -1));
    if (previous.length) {
      template = previous;
      source = "previous";
      // Este mes también se espera lo que aún no ha llegado.
      for (const item of previous) {
        const date = paymentDate(thisMonth, Number(item.date.slice(8, 10)));
        if (date > today) add(date, "income", item.amount);
      }
    }
  }

  // Meses siguientes: lo mismo y en los mismos días, descontando lo ya apuntado.
  for (let month = nextMonthStart; month <= last; month = shiftMonth(month, 1)) {
    let covered = depositsIn(month).reduce((t, m) => t + m.amount, 0);
    for (const item of template) {
      const rest = Math.max(0, item.amount - covered);
      covered = Math.max(0, covered - item.amount);
      if (rest) add(paymentDate(month, Number(item.date.slice(8, 10))), "income", rest);
    }
  }

  const rate = dailyRate(settings) * (1 - Number(settings.retention) / 100);
  const settledMonths = new Set(
    input.payments.filter((p) => p.status === "discarded" || p.transaction_id).map((p) => p.month.slice(0, 10))
  );
  const drafts = summary.drafts.reduce((t, d) => t + d.net, 0);
  let balance = summary.today.balance + drafts;
  let accrued = summary.current?.days.reduce((t, d) => t + d.net, 0) ?? 0;
  const totals = { income: 0, expense: 0, paid: drafts, earned: 0 };
  let periodEarned = 0;
  const snapshot = (date: string): InterestHorizon => ({
    date,
    balance: cents(balance),
    income: cents(totals.income),
    expense: cents(totals.expense),
    paid: cents(totals.paid),
    earned: cents(totals.earned),
  });
  let close = snapshot(today);
  let year = close;

  for (let date = tomorrow; date <= last; date = addDays(date, 1)) {
    const day = extra.get(date);
    if (day) {
      balance += day.income - day.expense;
      totals.income += day.income;
      totals.expense += day.expense;
    }
    // El día de pago se abona lo generado hasta la víspera.
    const month = monthStart(date);
    if (date === paymentDate(month, settings.payment_day) && !settledMonths.has(month)) {
      const payment = cents(accrued);
      balance += payment;
      totals.paid += payment;
      accrued = 0;
    }
    const interest = Math.max(balance, 0) * rate;
    accrued += interest;
    totals.earned += interest;
    if (date >= start && date <= end) periodEarned += interest;
    if (date === end) close = snapshot(date);
    if (date === yearDate) year = snapshot(date);
  }

  const pastInPeriod = summary.cycles
    .filter((c) => c.status !== "discarded")
    .flatMap((c) => c.days)
    .filter((d) => d.date >= start && d.date <= end)
    .reduce((t, d) => t + d.net, 0);

  return {
    balanceToday: summary.today.balance,
    monthly: cents(template.reduce((t, i) => t + i.amount, 0)),
    source,
    periodInterest: cents(pastInPeriod + periodEarned),
    close,
    year,
  };
}
