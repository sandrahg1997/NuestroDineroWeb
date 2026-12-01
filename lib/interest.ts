// Cuenta remunerada: interés diario sobre el saldo al final de cada día y pagos
// mensuales. Todo se calcula a partir de los movimientos; solo se guardan los
// pagos ya resueltos (aceptados o descartados). Funciones puras.

export type InvestmentSettings = {
  is_investment: boolean;
  payment_day: number;
  rate_type: "tin" | "tae";
  /** Porcentaje anual: 2 = 2 %. */
  rate: number | string;
  /** Porcentaje que retiene el banco sobre el interés bruto. */
  retention: number | string;
  category_id: string | null;
};

export type InterestPayment = {
  /** Primer día del mes del pago (AAAA-MM-01). */
  month: string;
  status: "accepted" | "discarded";
  period_start: string;
  period_end: string;
  estimated_amount: number | string;
  transaction_id: string | null;
};

export type InterestMovement = { id: string; date: string; type: "expense" | "income"; amount: number | string };

export type InterestDay = { date: string; balance: number; gross: number; retention: number; net: number };

// open: ciclo en curso · pending: borrador por aceptar · empty: no generó nada
export type CycleStatus = "open" | "pending" | "empty" | "accepted" | "discarded";

export type InterestCycle = {
  month: string;
  paymentDate: string;
  start: string;
  end: string;
  status: CycleStatus;
  /** Del más antiguo al más reciente. En el ciclo en curso llegan hasta hoy. */
  days: InterestDay[];
  gross: number;
  retention: number;
  net: number;
  payment?: InterestPayment;
  /** Importe del ingreso ya aceptado. */
  paidAmount?: number;
  /** En pagos aceptados: lo que saldría ahora, si ya no coincide con lo estimado. */
  changedTo?: number;
};

export type InterestSummary = {
  /** Del más reciente al más antiguo. */
  cycles: InterestCycle[];
  /** Borradores pendientes, del más antiguo al más reciente. */
  drafts: InterestCycle[];
  today: InterestDay | null;
  current: InterestCycle | null;
};

const cents = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

export function addDays(date: string, days: number) {
  const d = new Date(`${date}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

const nextMonth = (month: string) => {
  const d = new Date(`${month}T00:00:00Z`);
  d.setUTCMonth(d.getUTCMonth() + 1);
  return d.toISOString().slice(0, 10);
};

// Día de pago de un mes; si el mes no llega (p. ej. 31 en abril), el último.
export function paymentDate(month: string, day: number) {
  const last = Number(addDays(nextMonth(month), -1).slice(8, 10));
  return `${month.slice(0, 8)}${String(Math.min(day, last)).padStart(2, "0")}`;
}

// Interés de un día por cada euro. La TAE se pasa a su TIN equivalente con pago
// mensual, que es como la publican los bancos.
export function dailyRate(settings: Pick<InvestmentSettings, "rate_type" | "rate">) {
  const rate = Number(settings.rate) / 100;
  const tin = settings.rate_type === "tae" ? 12 * (Math.pow(1 + rate, 1 / 12) - 1) : rate;
  return tin / 365;
}

export function computeInterest(input: {
  movements: InterestMovement[];
  payments: InterestPayment[];
  settings: InvestmentSettings;
  today: string;
}): InterestSummary {
  const { settings, today } = input;
  // Los movimientos con fecha futura no cuentan hasta que llegue su día.
  const movements = input.movements.map((m) => ({ ...m, date: m.date.slice(0, 10) })).filter((m) => m.date <= today);
  if (!movements.length) return { cycles: [], drafts: [], today: null, current: null };

  const first = movements.reduce((min, m) => (m.date < min ? m.date : min), movements[0].date);
  // En céntimos para que sumar muchos movimientos no arrastre errores.
  const delta = new Map<string, number>();
  for (const m of movements) {
    const value = Math.round(Number(m.amount) * 100) * (m.type === "income" ? 1 : -1);
    delta.set(m.date, (delta.get(m.date) ?? 0) + value);
  }
  const balances = new Map<string, number>();
  for (let d = first, total = 0; d <= today; d = addDays(d, 1)) {
    total += delta.get(d) ?? 0;
    balances.set(d, total / 100);
  }

  const rate = dailyRate(settings);
  const retained = Number(settings.retention) / 100;
  const dayOf = (date: string, balance: number): InterestDay => {
    const gross = Math.max(balance, 0) * rate;
    const retention = gross * retained;
    return { date, balance, gross, retention, net: gross - retention };
  };
  const daysBetween = (start: string, end: string) => {
    const days: InterestDay[] = [];
    for (let d = start < first ? first : start; d <= end && d <= today; d = addDays(d, 1))
      days.push(dayOf(d, balances.get(d) ?? 0));
    return days;
  };
  // Se suma con todos los decimales y se redondea solo el total.
  const totals = (days: InterestDay[]) => {
    const gross = cents(days.reduce((t, d) => t + d.gross, 0));
    const net = cents(days.reduce((t, d) => t + d.net, 0));
    return { gross, net, retention: cents(gross - net) };
  };

  const byMonth = new Map(input.payments.map((p) => [p.month.slice(0, 10), p]));
  const byId = new Map(movements.map((m) => [m.id, m]));
  // Un aceptado sin movimiento es que se borró el ingreso: vuelve a estar pendiente.
  const isResolved = (p: InterestPayment) => p.status === "discarded" || !!p.transaction_id;
  const settled = input.payments.filter(isResolved);
  const cycles: InterestCycle[] = [];
  let current: InterestCycle | null = null;
  let cursor = first; // primer día todavía sin asignar a un pago
  // Hasta encontrar el ciclo en curso: como mucho, dos meses más allá de hoy o del
  // último pago guardado.
  const lastMonth = settled.reduce(
    (max, p) => (p.month.slice(0, 10) > max ? p.month.slice(0, 10) : max),
    `${today.slice(0, 7)}-01`
  );
  const limit = nextMonth(nextMonth(lastMonth));
  for (let month = `${first.slice(0, 7)}-01`; month <= limit && !current; month = nextMonth(month)) {
    const date = paymentDate(month, settings.payment_day);
    const payment = byMonth.get(month);
    const resolved = payment && isResolved(payment) ? payment : undefined;
    if (resolved) {
      // Conserva sus días aunque después cambie el día de pago. Si han aparecido
      // movimientos anteriores, se amplía hacia atrás.
      const start = cursor < resolved.period_start ? cursor : resolved.period_start;
      const days = daysBetween(start, resolved.period_end);
      const cycle: InterestCycle = {
        month,
        paymentDate: date,
        start,
        end: resolved.period_end,
        status: resolved.status,
        days,
        ...totals(days),
        payment: resolved,
      };
      if (resolved.status === "accepted") {
        const own = resolved.transaction_id ? byId.get(resolved.transaction_id) : undefined;
        if (own) cycle.paidAmount = Number(own.amount);
        // El propio ingreso no cuenta al comparar, aunque se fechara dentro del ciclo.
        const without = own
          ? days.map((d) => (d.date >= own.date ? dayOf(d.date, d.balance - Number(own.amount)) : d))
          : days;
        const now = totals(without).net;
        if (Math.abs(now - Number(resolved.estimated_amount)) >= 0.01) cycle.changedTo = now;
      }
      cycles.push(cycle);
      cursor = addDays(resolved.period_end, 1);
    } else {
      // Nunca pisa días de un pago posterior ya resuelto (p. ej. si ha cambiado el día).
      const end = settled
        .filter((p) => p.month.slice(0, 10) > month)
        .reduce((min, p) => (addDays(p.period_start, -1) < min ? addDays(p.period_start, -1) : min), addDays(date, -1));
      if (end >= cursor) {
        const days = daysBetween(cursor, end);
        const sum = totals(days);
        const status: CycleStatus = date > today ? "open" : sum.net >= 0.01 ? "pending" : "empty";
        const cycle: InterestCycle = { month, paymentDate: date, start: cursor, end, status, days, ...sum };
        cycles.push(cycle);
        if (status === "open") current = cycle;
        cursor = addDays(end, 1);
      }
    }
  }

  return {
    cycles: cycles.filter((c) => c.days.length).reverse(),
    drafts: cycles.filter((c) => c.status === "pending"),
    today: dayOf(today, balances.get(today) ?? 0),
    current,
  };
}
