// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import InterestManager from "@/components/InterestManager";
import { ToastProvider } from "@/components/Toast";

const rpc = vi.fn();
const upsert = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: () => {} }) }));
vi.mock("@/lib/supabase/client", () => ({
  createClient: () => ({
    rpc: (...args: unknown[]) => {
      rpc(...args);
      return Promise.resolve({ data: "t-new", error: null });
    },
    from: () => ({
      delete: () => ({
        eq: () => ({ in: () => ({ is: () => Promise.resolve({ error: null }) }) }),
      }),
      upsert: (rows: unknown) => {
        upsert(rows);
        return Promise.resolve({ error: null });
      },
    }),
  }),
}));

const setup = () =>
  render(
    <ToastProvider>
      <InterestManager
        householdId="h1"
        settings={{
          is_investment: true,
          payment_day: 2,
          rate_type: "tin",
          rate: 3.65,
          retention: 0,
          category_id: "c1",
        }}
        movements={[{ id: "t1", date: "2026-10-02", type: "income", amount: 10000 }]}
        payments={[]}
        categories={[
          {
            id: "c1",
            household_id: "h1",
            name: "Intereses",
            icon: "💰",
            type: "income",
            is_default: false,
          },
        ]}
        today="2026-12-02"
      />
    </ToastProvider>
  );

beforeEach(() => {
  rpc.mockClear();
  upsert.mockClear();
  vi.stubGlobal("fetch", () => Promise.resolve());
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("InterestManager", () => {
  it("propone solo el borrador más antiguo y la tabla de hoy", () => {
    setup();
    expect(screen.getAllByRole("button", { name: "Aceptar ingreso" })).toHaveLength(1);
    expect(screen.getByRole("heading", { name: /Pago del 2 nov/ })).toBeTruthy();
    expect((screen.getByLabelText("Importe que te ha pagado el banco") as HTMLInputElement).value).toBe("31,00");
    expect((screen.getByLabelText("Categoría") as HTMLSelectElement).value).toBe("c1");
    expect(screen.getByRole("cell", { name: "Hoy" })).toBeTruthy();
  });

  it("acepta con el importe corregido", async () => {
    setup();
    fireEvent.change(screen.getByLabelText("Importe que te ha pagado el banco"), { target: { value: "30,50" } });
    await act(async () => void fireEvent.click(screen.getByRole("button", { name: "Aceptar ingreso" })));
    expect(rpc).toHaveBeenCalledWith(
      "accept_interest_payment",
      expect.objectContaining({
        p_month: "2026-11-01",
        p_period_start: "2026-10-02",
        p_period_end: "2026-11-01",
        p_estimated: 31,
        p_amount: 30.5,
        p_date: "2026-11-02",
        p_category_id: "c1",
      })
    );
  });

  it("descarta los anteriores y deja el último, tras confirmar", async () => {
    setup();
    fireEvent.click(screen.getByRole("button", { name: "Descartar todos los anteriores" }));
    expect(upsert).not.toHaveBeenCalled();
    const buttons = screen.getAllByRole("button", { name: "Descartar" });
    await act(async () => void fireEvent.click(buttons[buttons.length - 1])); // el del diálogo
    expect(upsert).toHaveBeenCalledWith([expect.objectContaining({ month: "2026-11-01", status: "discarded" })]);
  });
});
