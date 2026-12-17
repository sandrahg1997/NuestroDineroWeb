// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

// Supabase simulado: registra confirmaciones (rpc) y descartes (delete).
const rpcCalls: { name: string; args: Record<string, unknown> }[] = [];
const deleted: string[] = [];

vi.mock("@/lib/supabase/client", () => ({
  createClient: () => ({
    rpc: (name: string, args: Record<string, unknown>) => {
      rpcCalls.push({ name, args });
      return Promise.resolve({ data: "tx1", error: null });
    },
    from: () => ({
      delete: () => ({
        eq: (_c: string, id: string) => {
          deleted.push(id);
          return Promise.resolve({ error: null });
        },
      }),
      upsert: () => Promise.resolve({ error: null }),
    }),
  }),
}));
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: () => {} }) }));
vi.mock("@/lib/utils", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/utils")>()),
  notifyPartnerActivity: () => {},
}));

const { ToastProvider } = await import("@/components/Toast");
const { default: PendingManager } = await import("@/components/PendingManager");

const pending = {
  id: "p1",
  user_id: "u1",
  merchant: "Mercadona",
  amount: 12.5,
  type: "expense" as const,
  date: "2026-12-17",
  card: "",
  possible_duplicate: false,
  created_at: "2026-12-17T10:00:00Z",
};
const categories = [{ id: "c1", household_id: "h1", name: "Super", icon: "🛒", type: "expense" as const }];

function setup() {
  return render(
    <ToastProvider>
      <PendingManager
        householdId="h1"
        userId="u1"
        partnerName="Pareja"
        initial={[pending] as never}
        failures={[]}
        categories={categories as never}
        rules={[{ merchant_pattern: "mercadona", category_id: "c1" }]}
      />
    </ToastProvider>
  );
}
// Cada tarjeta tiene el botón en la barra de deslizar y en la propia tarjeta; vale cualquiera.
const click = (name: string) => fireEvent.click(screen.getAllByText(name)[0]);

beforeEach(() => {
  rpcCalls.length = 0;
  deleted.length = 0;
  vi.useFakeTimers();
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("PendingManager: confirmar y descartar con «Deshacer»", () => {
  it("confirmar quita el pago de la lista pero no guarda hasta pasar el plazo", async () => {
    setup();
    click("Confirmar");
    expect(screen.queryByText("Gasto con Apple Pay")).toBeNull();
    expect(rpcCalls).toHaveLength(0);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(5100);
    });
    expect(rpcCalls).toHaveLength(1);
    expect(rpcCalls[0].name).toBe("confirm_pending_transaction");
    expect(rpcCalls[0].args).toMatchObject({ p_id: "p1", p_merchant: "Mercadona", p_category_id: "c1" });
  });

  it("«Deshacer» devuelve el pago a la lista y no guarda nada", async () => {
    setup();
    click("Confirmar");
    fireEvent.click(screen.getByText("Deshacer"));
    expect(screen.getAllByText("Gasto con Apple Pay").length).toBeGreaterThan(0);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(6000);
    });
    expect(rpcCalls).toHaveLength(0);
  });

  it("descartar solo borra el pendiente pasado el plazo, y se puede deshacer", async () => {
    setup();
    click("Descartar");
    expect(deleted).toHaveLength(0);
    fireEvent.click(screen.getByText("Deshacer"));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(6000);
    });
    expect(deleted).toHaveLength(0);

    click("Descartar");
    await act(async () => {
      await vi.advanceTimersByTimeAsync(5100);
    });
    expect(deleted).toEqual(["p1"]);
  });

  it("manda el concepto y la nota escritos al confirmar", async () => {
    setup();
    fireEvent.change(screen.getByLabelText("Concepto (opcional)"), { target: { value: "Compra semanal" } });
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "con vales" } });
    click("Confirmar");
    await act(async () => {
      await vi.advanceTimersByTimeAsync(5100);
    });
    expect(rpcCalls[0].args).toMatchObject({ p_concept: "Compra semanal", p_note: "con vales" });
  });
});
