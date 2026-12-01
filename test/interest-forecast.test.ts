import { describe, it, expect } from "vitest";
import type { InterestPayment, InvestmentSettings } from "@/lib/interest";
import { forecastInterest } from "@/lib/interest-forecast";

// 36,5 % TIN y sin retención: 0,1 % al día.
const settings: InvestmentSettings = {
  is_investment: true,
  payment_day: 1,
  rate_type: "tin",
  rate: 36.5,
  retention: 0,
  category_id: null,
};
const income = (id: string, date: string, amount: number) => ({ id, date, amount, type: "income" as const });
const run = (over: Partial<Parameters<typeof forecastInterest>[0]> = {}) =>
  forecastInterest({
    movements: [income("a", "2026-01-10", 1000)],
    recurring: [],
    payments: [],
    settings,
    today: "2026-01-10",
    start: "2026-01-01",
    end: "2026-01-31",
    ...over,
  })!;

describe("forecastInterest", () => {
  it("sin movimientos no hay previsión", () => {
    expect(run({ movements: [] })).toBeNull();
  });

  it("genera el interés de cada día hasta el cierre", () => {
    const f = run();
    expect(f.close.balance).toBe(1000);
    expect(f.close.income).toBe(0);
    expect(f.close.earned).toBe(21); // del 11 al 31
    expect(f.periodInterest).toBe(22); // más el de hoy
  });

  it("abona el pago en su fecha y repite cada mes los ingresos de este", () => {
    const f = run({ end: "2026-02-01" });
    expect(f.monthly).toBe(1000);
    expect(f.close.paid).toBe(22); // del 10 al 31 de enero
    expect(f.close.income).toBe(0); // el de febrero llega el día 10
    expect(f.close.balance).toBe(1022);
    // Doce ingresos más: de febrero de 2026 a enero de 2027.
    expect(f.year.date).toBe("2027-01-10");
    expect(f.year.income).toBe(12000);
    expect(f.year.balance).toBeCloseTo(13000 + f.year.paid, 2);
  });

  it("cuenta los recurrentes de ingreso que faltan este mes", () => {
    const f = run({
      recurring: [{ type: "income", amount: 500, frequency: "monthly", next_date: "2026-01-28" }],
    });
    expect(f.monthly).toBe(1500);
    expect(f.close.income).toBe(500);
    // No se duplica el recurrente en los meses siguientes.
    expect(f.year.income).toBe(500 + 12 * 1500 - 500);
  });

  it("resta los gastos ya programados", () => {
    const f = run({
      recurring: [{ type: "expense", amount: 100, frequency: "monthly", next_date: "2026-01-20" }],
    });
    expect(f.close.expense).toBe(100);
    expect(f.close.balance).toBe(900);
  });

  it("los intereses cobrados no cuentan como aportación mensual", () => {
    const payments: InterestPayment[] = [
      {
        month: "2026-02-01",
        status: "accepted",
        period_start: "2026-01-10",
        period_end: "2026-01-31",
        estimated_amount: 22,
        transaction_id: "i",
      },
    ];
    const f = run({
      movements: [income("a", "2026-01-10", 1000), income("b", "2026-02-02", 200), income("i", "2026-02-01", 22)],
      payments,
      today: "2026-02-05",
      start: "2026-02-01",
      end: "2026-02-28",
    });
    expect(f.monthly).toBe(200);
  });

  it("si este mes aún no hay ingresos, usa los del anterior", () => {
    const f = run({ today: "2026-02-01", start: "2026-02-01", end: "2026-02-28" });
    expect(f.source).toBe("previous");
    expect(f.monthly).toBe(1000);
    expect(f.close.income).toBe(1000);
    // El borrador de enero, sin aceptar, ya cuenta como cobro.
    expect(f.close.paid).toBe(22);
    expect(f.close.balance).toBe(2022);
  });
});
