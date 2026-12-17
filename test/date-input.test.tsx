// @vitest-environment jsdom
import { useState } from "react";
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import DateInput from "@/components/DateInput";

beforeAll(() => {
  // jsdom no trae matchMedia: pantalla ancha (desplegable, no hoja).
  window.matchMedia = ((q: string) => ({
    matches: false,
    media: q,
    addEventListener() {},
    removeEventListener() {},
  })) as never;
});
afterEach(cleanup);

function Harness(props: Partial<React.ComponentProps<typeof DateInput>> & { initial?: string }) {
  const [v, setV] = useState(props.initial ?? "2026-12-17");
  return (
    <>
      <DateInput id="d" {...props} value={v} onChange={setV} />
      <output data-testid="out">{v}</output>
    </>
  );
}
const out = () => screen.getByTestId("out").textContent;
const open = () => fireEvent.click(document.getElementById("d")!);
const day = (iso: string) => document.querySelector<HTMLButtonElement>(`[data-date="${iso}"]`)!;

describe("DateInput", () => {
  it("muestra la fecha formateada y abre el mes de la fecha elegida", () => {
    render(<Harness />);
    expect(screen.getByText("17 dic 2026")).toBeTruthy();
    open();
    expect(screen.getByText("Diciembre 2026")).toBeTruthy();
  });

  it("elegir un día cambia el valor y cierra el calendario", () => {
    render(<Harness />);
    open();
    fireEvent.click(day("2026-12-05"));
    expect(out()).toBe("2026-12-05");
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("las flechas cruzan de mes y Escape cierra", () => {
    render(<Harness initial="2026-12-31" />);
    open();
    day("2026-12-31").focus();
    fireEvent.keyDown(day("2026-12-31"), { key: "ArrowRight" });
    expect(screen.getByText("Enero 2027")).toBeTruthy();
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("los días fuera de min/max no se pueden elegir", () => {
    render(<Harness min="2026-12-10" max="2026-12-20" />);
    open();
    expect(day("2026-12-09").disabled).toBe(true);
    expect(day("2026-12-21").disabled).toBe(true);
    expect(day("2026-12-15").disabled).toBe(false);
  });

  it("«Borrar» solo aparece si no es obligatorio y deja el valor vacío", () => {
    const { unmount } = render(<Harness required />);
    open();
    expect(screen.queryByText("Borrar")).toBeNull();
    unmount();
    render(<Harness />);
    open();
    fireEvent.click(screen.getByText("Borrar"));
    expect(out()).toBe("");
  });

  it("«Ayer» solo está con quick y elige el día anterior a hoy", () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date(2026, 11, 17, 12));
    const { unmount } = render(<Harness />);
    open();
    expect(screen.queryByText("Ayer")).toBeNull();
    unmount();
    render(<Harness quick />);
    open();
    fireEvent.click(screen.getByText("Ayer"));
    expect(out()).toBe("2026-12-16");
    vi.useRealTimers();
  });

  it("marca el tramo entre rangeFrom y rangeTo", () => {
    render(<Harness rangeFrom="2026-12-10" rangeTo="2026-12-12" />);
    open();
    expect(day("2026-12-11").className).toContain("in-range");
    expect(day("2026-12-13").className).not.toContain("in-range");
  });
});
