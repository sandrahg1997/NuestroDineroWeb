import { describe, expect, it } from "vitest";
import { addDays, dateLabel, inRange, isoDate, monthCells, parseDate, shiftMonth } from "@/lib/calendar";

describe("parseDate", () => {
  it("lee fechas válidas con el mes de 0 a 11", () => {
    expect(parseDate("2026-12-17")).toEqual({ y: 2026, m: 11, d: 17 });
  });
  it("rechaza formatos raros y fechas inexistentes", () => {
    expect(parseDate("")).toBeNull();
    expect(parseDate("17/12/2026")).toBeNull();
    expect(parseDate("2026-02-30")).toBeNull();
    expect(parseDate("2026-13-01")).toBeNull();
  });
  it("acepta el 29 de febrero solo en bisiesto", () => {
    expect(parseDate("2028-02-29")).not.toBeNull();
    expect(parseDate("2027-02-29")).toBeNull();
  });
});

describe("addDays", () => {
  it("cruza meses y años", () => {
    expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
    expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
    expect(addDays("2026-12-17", -7)).toBe("2026-12-10");
  });
  it("devuelve el texto tal cual si no es una fecha", () => {
    expect(addDays("", 1)).toBe("");
  });
});

describe("monthCells", () => {
  it("empieza en lunes: diciembre de 2026 empieza en martes (1 hueco)", () => {
    const cells = monthCells(2026, 11);
    expect(cells.slice(0, 2)).toEqual([null, 1]);
    expect(cells).toHaveLength(1 + 31);
  });
  it("un mes que empieza en domingo lleva 6 huecos (febrero de 2026)", () => {
    const cells = monthCells(2026, 1);
    expect(cells.filter((c) => c === null)).toHaveLength(6);
    expect(cells.filter((c) => c !== null)).toHaveLength(28);
  });
  it("un mes que empieza en lunes no lleva huecos (junio de 2026)", () => {
    expect(monthCells(2026, 5)[0]).toBe(1);
  });
});

describe("shiftMonth", () => {
  it("cambia de año al pasar de diciembre a enero y al revés", () => {
    expect(shiftMonth({ y: 2026, m: 11 }, 1)).toEqual({ y: 2027, m: 0 });
    expect(shiftMonth({ y: 2026, m: 0 }, -1)).toEqual({ y: 2025, m: 11 });
  });
});

describe("inRange", () => {
  it("respeta mínimo y máximo, incluyéndolos", () => {
    expect(inRange("2026-05-10", "2026-05-10", "2026-05-20")).toBe(true);
    expect(inRange("2026-05-09", "2026-05-10")).toBe(false);
    expect(inRange("2026-05-21", undefined, "2026-05-20")).toBe(false);
    expect(inRange("2026-05-15")).toBe(true);
  });
});

describe("formato", () => {
  it("isoDate rellena con ceros", () => {
    expect(isoDate(2026, 0, 5)).toBe("2026-01-05");
  });
  it("dateLabel abrevia el mes", () => {
    expect(dateLabel("2026-12-17")).toBe("17 dic 2026");
    expect(dateLabel("")).toBe("");
  });
});
