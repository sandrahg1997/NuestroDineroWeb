// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import CategoryManager from "@/components/CategoryManager";
import { ToastProvider } from "@/components/Toast";
import type { Category } from "@/lib/types";

const calls: unknown[][] = [];
let rpcResult: { data: unknown; error: { code?: string; message: string } | null };
let updateResult: { data: unknown; error: { code?: string; message: string } | null };

vi.mock("@/lib/supabase/client", () => ({
  createClient: () => ({
    rpc: (name: string, args: unknown) => {
      calls.push(["rpc", name, args]);
      return Promise.resolve(rpcResult);
    },
    from: () => ({
      delete: () => ({
        eq: (_: string, id: string) => {
          calls.push(["delete", id]);
          return Promise.resolve({ error: null });
        },
      }),
      update: (values: unknown) => ({
        eq: (_: string, id: string) => ({
          select: () => ({
            single: () => {
              calls.push(["update", id, values]);
              return Promise.resolve(updateResult);
            },
          }),
        }),
      }),
    }),
  }),
}));

const category = (id: string, name: string, type: "expense" | "income" = "expense"): Category => ({
  id,
  household_id: "h1",
  name,
  icon: "📦",
  type,
  is_default: true,
});

const setup = () =>
  render(
    <ToastProvider>
      <CategoryManager
        householdId="h1"
        initial={[category("c1", "Ocio"), category("c2", "Viajes"), category("c3", "Nómina", "income")]}
      />
    </ToastProvider>
  );

const click = (name: string) => fireEvent.click(screen.getByRole("button", { name }));
const submit = () => act(async () => void fireEvent.submit(screen.getByRole("dialog")));

beforeEach(() => {
  calls.length = 0;
  rpcResult = { data: 3, error: null };
  updateResult = { data: category("c1", "Planes"), error: null };
});
afterEach(cleanup);

describe("CategoryManager", () => {
  it("edita el nombre y el icono", async () => {
    setup();
    click("Editar categoría Ocio");
    fireEvent.change(screen.getByLabelText("Nombre de la categoría"), { target: { value: "  Planes " } });
    await submit();
    expect(calls).toEqual([["update", "c1", { name: "Planes", icon: "📦" }]]);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.getByRole("button", { name: "Editar categoría Planes" })).toBeTruthy();
  });

  it("explica que el nombre está repetido y deja el formulario abierto", async () => {
    updateResult = { data: null, error: { code: "23505", message: "duplicate key" } };
    setup();
    click("Editar categoría Ocio");
    await submit();
    expect(screen.getByRole("alert").textContent).toContain("Ya tienes una categoría con ese nombre.");
    expect(screen.getByRole("dialog")).toBeTruthy();
  });

  it("sin destino, borra sin más", async () => {
    setup();
    click("Eliminar categoría Ocio");
    await submit();
    expect(calls).toEqual([["delete", "c1"]]);
    expect(screen.queryByRole("button", { name: "Eliminar categoría Ocio" })).toBeNull();
  });

  it("solo ofrece como destino otras categorías del mismo tipo y mueve a la elegida", async () => {
    setup();
    click("Eliminar categoría Ocio");
    const select = screen.getByLabelText("Pasar sus movimientos a") as HTMLSelectElement;
    expect([...select.options].map((o) => o.value)).toEqual(["", "c2"]);
    fireEvent.change(select, { target: { value: "c2" } });
    await submit();
    expect(calls).toEqual([["rpc", "delete_category", { p_category_id: "c1", p_move_to: "c2" }]]);
    expect(screen.getByText("Categoría eliminada. 3 movimientos pasados a Viajes.")).toBeTruthy();
  });

  it("si falta la migración, avisa y no quita la categoría", async () => {
    rpcResult = { data: null, error: { code: "PGRST202", message: "not found" } };
    setup();
    click("Eliminar categoría Ocio");
    fireEvent.change(screen.getByLabelText("Pasar sus movimientos a"), { target: { value: "c2" } });
    await submit();
    expect(screen.getByRole("alert").textContent).toContain("2026-12-01-category-edit-move.sql");
    expect(screen.getByRole("button", { name: "Eliminar categoría Ocio" })).toBeTruthy();
  });
});
