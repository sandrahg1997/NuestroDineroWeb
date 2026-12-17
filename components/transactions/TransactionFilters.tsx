"use client";

import { DEFAULT_SORT, type TransactionSort } from "@/lib/transaction-sort";
import type { Category, TransactionType } from "@/lib/types";
import { detectPreset, NO_CATEGORY, presetRange, PRESET_LABELS, type DatePreset } from "@/lib/saved-filters";
import { dateKey } from "@/lib/utils";
import DateInput from "../DateInput";

export type Filters = {
  type: "all" | TransactionType;
  category: string;
  /** Categoría que se deja fuera. */
  exclude: string;
  dateFrom: string;
  dateTo: string;
  amountMin: string;
  amountMax: string;
  sort: TransactionSort;
};

export type PeriodOption = { id: string; name: string; start_date: string; end_date: string };

export const NO_FILTERS: Filters = {
  type: "all",
  category: "",
  exclude: "",
  dateFrom: "",
  dateTo: "",
  amountMin: "",
  amountMax: "",
  sort: DEFAULT_SORT,
};

export function activeFilterCount(f: Filters) {
  return [
    f.type !== "all",
    !!f.category,
    !!f.exclude,
    !!(f.dateFrom || f.dateTo),
    !!(f.amountMin || f.amountMax),
  ].filter(Boolean).length;
}

export default function TransactionFilters({
  open,
  filters,
  onChange,
  categories,
  periods,
}: {
  open: boolean;
  filters: Filters;
  onChange: (change: Partial<Filters>) => void;
  categories: Category[];
  periods: PeriodOption[];
}) {
  // Hay nombres repetidos entre gastos e ingresos («Otros»): se distinguen.
  const label = (c: Category) =>
    categories.some((x) => x.id !== c.id && x.name === c.name)
      ? `${c.name} (${c.type === "expense" ? "gasto" : "ingreso"})`
      : c.name;
  // El periodo no es un filtro aparte: rellena Desde/Hasta y se reconoce por ellas.
  const selectedPeriod = periods.find((p) => p.start_date === filters.dateFrom && p.end_date === filters.dateTo);
  const today = dateKey();
  const preset = selectedPeriod ? null : detectPreset(filters.dateFrom, filters.dateTo, today);
  const periodValue =
    selectedPeriod?.id ?? (preset ? `preset:${preset}` : filters.dateFrom || filters.dateTo ? "custom" : "");

  return (
    <div id="transaction-filters" className={`transaction-toolbar ${open ? "open" : ""}`} style={{ marginBottom: 16 }}>
      <div className="field">
        <label htmlFor="tf-type">Tipo</label>
        <select
          id="tf-type"
          className="select"
          value={filters.type}
          onChange={(e) => onChange({ type: e.target.value as Filters["type"] })}
        >
          <option value="all">Todos</option>
          <option value="expense">Gastos</option>
          <option value="income">Ingresos</option>
        </select>
      </div>
      <div className="field">
        <label htmlFor="tf-category">Categoría</label>
        <select
          id="tf-category"
          className="select"
          value={filters.category}
          onChange={(e) => {
            const category = e.target.value;
            // Pedir y excluir la misma dejaría la lista vacía.
            onChange(category && category === filters.exclude ? { category, exclude: "" } : { category });
          }}
        >
          <option value="">Todas las categorías</option>
          <option value={NO_CATEGORY}>Sin categoría</option>
          {categories.map((c) => (
            <option key={c.id} value={c.id}>
              {label(c)}
            </option>
          ))}
        </select>
      </div>
      <div className="field">
        <label htmlFor="tf-exclude">Excluir categoría</label>
        <select
          id="tf-exclude"
          className="select"
          value={filters.exclude}
          onChange={(e) => {
            const exclude = e.target.value;
            onChange(exclude && exclude === filters.category ? { exclude, category: "" } : { exclude });
          }}
        >
          <option value="">Ninguna</option>
          <option value={NO_CATEGORY}>Sin categoría</option>
          {categories.map((c) => (
            <option key={c.id} value={c.id}>
              {label(c)}
            </option>
          ))}
        </select>
      </div>
      <div className="field">
        <label htmlFor="tf-period">Periodo</label>
        <select
          id="tf-period"
          className="select"
          value={periodValue}
          onChange={(e) => {
            const value = e.target.value;
            if (value.startsWith("preset:")) {
              const r = presetRange(value.slice(7) as DatePreset, today);
              return onChange({ dateFrom: r.from, dateTo: r.to });
            }
            const p = periods.find((x) => x.id === value);
            onChange({ dateFrom: p?.start_date ?? "", dateTo: p?.end_date ?? "" });
          }}
        >
          <option value="">Cualquier fecha</option>
          <optgroup label="Rápidos">
            {(Object.keys(PRESET_LABELS) as DatePreset[]).map((k) => (
              <option key={k} value={`preset:${k}`}>
                {PRESET_LABELS[k]}
              </option>
            ))}
          </optgroup>
          {periods.length > 0 && (
            <optgroup label="Periodos">
              {periods.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </optgroup>
          )}
          {periodValue === "custom" && (
            <option value="custom" disabled>
              Fechas personalizadas
            </option>
          )}
        </select>
      </div>
      <div className="field">
        <label htmlFor="tf-from">Desde</label>
        <DateInput
          id="tf-from"
          max={filters.dateTo || undefined}
          rangeFrom={filters.dateFrom}
          rangeTo={filters.dateTo}
          value={filters.dateFrom}
          onChange={(v) => onChange({ dateFrom: v })}
        />
      </div>
      <div className="field">
        <label htmlFor="tf-to">Hasta</label>
        <DateInput
          id="tf-to"
          min={filters.dateFrom || undefined}
          rangeFrom={filters.dateFrom}
          rangeTo={filters.dateTo}
          value={filters.dateTo}
          onChange={(v) => onChange({ dateTo: v })}
        />
      </div>
      <div className="field">
        <label htmlFor="tf-min">Importe desde (€)</label>
        <input
          id="tf-min"
          className="input"
          inputMode="decimal"
          placeholder="0"
          value={filters.amountMin}
          onChange={(e) => onChange({ amountMin: e.target.value.replace(/[^\d.,]/g, "") })}
        />
      </div>
      <div className="field">
        <label htmlFor="tf-max">Importe hasta (€)</label>
        <input
          id="tf-max"
          className="input"
          inputMode="decimal"
          placeholder="Sin límite"
          value={filters.amountMax}
          onChange={(e) => onChange({ amountMax: e.target.value.replace(/[^\d.,]/g, "") })}
        />
      </div>
      <div className="field">
        <label htmlFor="tf-sort">Ordenar por</label>
        <select
          id="tf-sort"
          className="select"
          value={filters.sort}
          onChange={(e) => onChange({ sort: e.target.value as Filters["sort"] })}
        >
          <option value="date_desc">Más recientes</option>
          <option value="date_asc">Más antiguos</option>
          <option value="amount_desc">Mayor importe</option>
          <option value="amount_asc">Menor importe</option>
          <option value="concept_asc">Concepto (A-Z)</option>
          <option value="concept_desc">Concepto (Z-A)</option>
          <option value="category_asc">Categoría (A-Z)</option>
          <option value="category_desc">Categoría (Z-A)</option>
          <option value="type_asc">Gastos primero</option>
          <option value="type_desc">Ingresos primero</option>
        </select>
      </div>
      {activeFilterCount(filters) > 0 && (
        <button
          type="button"
          className="btn btn-ghost"
          style={{ alignSelf: "end" }}
          onClick={() =>
            onChange({
              type: "all",
              category: "",
              exclude: "",
              dateFrom: "",
              dateTo: "",
              amountMin: "",
              amountMax: "",
            })
          }
        >
          Limpiar filtros
        </button>
      )}
    </div>
  );
}
