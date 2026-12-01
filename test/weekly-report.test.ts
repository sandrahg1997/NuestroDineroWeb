import { describe, it, expect } from "vitest";
import { buildWeeklyReport } from "@/lib/weekly-report";

const base = {
  householdName: "Casa",
  weekExpense: 312.4,
  previousWeekExpense: 355,
  topCategory: { name: "Supermercado", value: 120 },
  budget: { spent: 640, amount: 1000 },
  hideAmounts: false,
};

describe("buildWeeklyReport", () => {
  it("resume gasto, tendencia, categoría y presupuesto", () => {
    const r = buildWeeklyReport(base)!;
    expect(r.title).toBe("Vuestra semana · Casa");
    expect(r.body).toContain("312");
    expect(r.body).toContain("−12 % que la anterior");
    expect(r.body).toContain("Supermercado");
    expect(r.body).toContain("al 64 %");
  });

  it("sin importes si la persona los tiene ocultos", () => {
    const r = buildWeeklyReport({ ...base, hideAmounts: true })!;
    expect(r.body).not.toMatch(/\d+\s?€/);
    expect(r.body).toContain("−12 %");
  });

  it("no manda nada si no hay gastos", () => {
    expect(buildWeeklyReport({ ...base, weekExpense: 0, previousWeekExpense: 0 })).toBeNull();
  });
});
