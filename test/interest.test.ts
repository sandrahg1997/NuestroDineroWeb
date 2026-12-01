import { describe, it, expect } from "vitest";
import {
  addDays,
  computeInterest,
  dailyRate,
  paymentDate,
  type InterestMovement,
  type InterestPayment,
  type InvestmentSettings,
} from "@/lib/interest";

const settings = (over: Partial<InvestmentSettings> = {}): InvestmentSettings => ({
  is_investment: true,
  payment_day: 2,
  rate_type: "tin",
  rate: 3.65, // 0,01 % al día: 1 € diario por cada 10.000 €
  retention: 0,
  category_id: null,
  ...over,
});
const mov = (id: string, date: string, amount: number, type: "income" | "expense" = "income"): InterestMovement => ({
  id,
  date,
  amount,
  type,
});
const paid = (over: Partial<InterestPayment> = {}): InterestPayment => ({
  month: "2026-11-01",
  status: "accepted",
  period_start: "2026-10-02",
  period_end: "2026-11-01",
  estimated_amount: 31,
  transaction_id: "i1",
  ...over,
});
const run = (movements: InterestMovement[], today: string, payments: InterestPayment[] = [], s = settings()) =>
  computeInterest({ movements, payments, settings: s, today });

const base = [mov("t1", "2026-10-02", 10_000)];

describe("fechas y tipos", () => {
  it("usa el último día si el mes no llega", () => {
    expect(paymentDate("2026-02-01", 31)).toBe("2026-02-28");
    expect(paymentDate("2028-02-01", 30)).toBe("2028-02-29");
    expect(paymentDate("2026-04-01", 31)).toBe("2026-04-30");
    expect(paymentDate("2026-05-01", 2)).toBe("2026-05-02");
    expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
  });
  it("la TAE y su TIN equivalente dan lo mismo", () => {
    const tin = 2;
    const tae = (Math.pow(1 + tin / 100 / 12, 12) - 1) * 100;
    expect(dailyRate({ rate_type: "tae", rate: tae })).toBeCloseTo(dailyRate({ rate_type: "tin", rate: tin }), 12);
    expect(dailyRate({ rate_type: "tin", rate: 3.65 })).toBeCloseTo(0.0001, 12);
  });
});

describe("computeInterest", () => {
  it("con día 2, el borrador del 2 suma del 2 del mes anterior al 1", () => {
    const r = run(base, "2026-12-02", [paid()]);
    expect(r.drafts).toHaveLength(1);
    expect(r.drafts[0]).toMatchObject({
      month: "2026-12-01",
      paymentDate: "2026-12-02",
      start: "2026-11-02",
      end: "2026-12-01",
      net: 30,
    });
    expect(r.current).toMatchObject({ start: "2026-12-02", paymentDate: "2027-01-02", net: 1 });
    expect(r.today).toMatchObject({ date: "2026-12-02", balance: 10_000 });
    expect(r.today?.net).toBeCloseTo(1, 10);
  });

  it("la víspera del pago todavía no hay borrador", () => {
    const r = run(base, "2026-11-01");
    expect(r.drafts).toHaveLength(0);
    expect(r.current).toMatchObject({ start: "2026-10-02", end: "2026-11-01", net: 31 });
  });

  it("genera un borrador por cada pago pasado, sin sumar al saldo lo no aceptado", () => {
    const r = run(base, "2026-12-05");
    expect(r.drafts.map((d) => [d.month, d.net])).toEqual([
      ["2026-11-01", 31],
      ["2026-12-01", 30],
    ]);
    expect(r.today?.balance).toBe(10_000);
  });

  it("usa el saldo al final de cada día y no remunera en negativo", () => {
    const r = run(
      [
        mov("a", "2026-12-02", 10_000),
        mov("b", "2026-12-03", 20_000, "expense"),
        mov("c", "2026-12-04", 30_000),
        mov("futuro", "2026-12-20", 5000),
      ],
      "2026-12-04"
    );
    expect(r.current?.days.map((d) => [d.balance, Math.round(d.net * 1e6) / 1e6])).toEqual([
      [10_000, 1],
      [-10_000, 0],
      [20_000, 2],
    ]);
  });

  it("descuenta la retención", () => {
    const r = run(base, "2026-11-02", [], settings({ retention: 19 }));
    expect(r.drafts[0]).toMatchObject({ gross: 31, retention: 5.89, net: 25.11 });
  });

  it("redondea solo el total", () => {
    const r = run([mov("a", "2026-10-02", 33)], "2026-11-02"); // 0,0033 € al día
    expect(r.drafts[0].net).toBe(0.1);
  });

  it("si no llega a un céntimo no hay borrador", () => {
    const r = run([mov("a", "2026-10-02", 1)], "2026-11-02");
    expect(r.drafts).toHaveLength(0);
    expect(r.cycles.map((c) => c.status)).toEqual(["open", "empty"]);
  });

  it("el ingreso aceptado genera interés a partir de su fecha", () => {
    const r = run([...base, mov("i1", "2026-11-02", 31)], "2026-12-02", [paid()]);
    expect(r.drafts[0].net).toBeCloseTo(30.09, 2);
    const done = r.cycles.find((c) => c.status === "accepted");
    expect(done).toMatchObject({ paidAmount: 31 });
    expect(done?.changedTo).toBeUndefined();
  });

  it("avisa si cambian los movimientos de un ciclo ya cobrado, sin tocarlo", () => {
    const r = run([...base, mov("x", "2026-10-02", 10_000), mov("i1", "2026-11-02", 31)], "2026-11-03", [paid()]);
    expect(r.cycles.find((c) => c.status === "accepted")).toMatchObject({ paidAmount: 31, changedTo: 62 });
  });

  it("no avisa porque el ingreso se fechara dentro de su propio ciclo", () => {
    const r = run([...base, mov("i1", "2026-11-01", 31)], "2026-11-03", [paid()]);
    expect(r.cycles.find((c) => c.status === "accepted")?.changedTo).toBeUndefined();
  });

  it("si se borra el ingreso aceptado, vuelve el borrador", () => {
    const r = run(base, "2026-11-03", [paid({ transaction_id: null })]);
    expect(r.drafts.map((d) => d.month)).toEqual(["2026-11-01"]);
  });

  it("un descartado no vuelve a salir", () => {
    const r = run(base, "2026-11-03", [paid({ status: "discarded", transaction_id: null })]);
    expect(r.drafts).toHaveLength(0);
    expect(r.cycles.map((c) => c.status)).toEqual(["open", "discarded"]);
  });

  it("cambiar el día de pago no duplica meses resueltos ni deja días sueltos", () => {
    const r = run(base, "2026-12-15", [paid()], settings({ payment_day: 10 }));
    expect(r.drafts.map((d) => [d.month, d.start, d.end])).toEqual([["2026-12-01", "2026-11-02", "2026-12-09"]]);
  });

  it("nunca cuenta dos veces un día ya resuelto, aunque se adelante o atrase el día", () => {
    for (const payment_day of [1, 2, 10, 28]) {
      const r = run(base, "2027-02-15", [paid()], settings({ payment_day }));
      const days = r.cycles.flatMap((c) => c.days.map((d) => d.date));
      expect(new Set(days).size).toBe(days.length);
      // Y no queda ningún día sin asignar.
      expect(days.length).toBe(137); // del 2 oct 2026 al 15 feb 2027
    }
  });

  it("atrasar el día justo después de cobrar mantiene el ciclo en curso", () => {
    const december = paid({ month: "2026-12-01", period_start: "2026-11-02", period_end: "2026-12-01" });
    const r = run(base, "2026-12-05", [paid(), december], settings({ payment_day: 20 }));
    expect(r.drafts).toHaveLength(0);
    expect(r.current).toMatchObject({ start: "2026-12-02", paymentDate: "2027-01-20", net: 4 });
  });

  it("añadir un movimiento anterior crea los meses que faltaban", () => {
    const r = run([...base, mov("viejo", "2026-09-15", 10_000)], "2026-11-03", [paid()]);
    expect(r.drafts.map((d) => [d.month, d.start, d.end])).toEqual([["2026-10-01", "2026-09-15", "2026-10-01"]]);
  });

  it("sin movimientos no hay nada", () => {
    expect(run([], "2026-12-01")).toEqual({ cycles: [], drafts: [], today: null, current: null });
  });
});
