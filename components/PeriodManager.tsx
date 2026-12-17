"use client";

import { createClient } from "@/lib/supabase/client";
import Money from "@/components/Money";
import type { Period } from "@/lib/types";
import { defaultPeriodName, formatDateEs } from "@/lib/utils";
import { overlappingPeriods, overlapWarning } from "@/lib/periods";
import { fetchAll } from "@/lib/fetch-all";
import { CalendarRange, LoaderCircle, Pencil, Plus, Star, Trash2, TriangleAlert, X } from "lucide-react";
import Link from "next/link";
import { useEffect, useState } from "react";
import { useToast } from "./Toast";
import DateInput from "./DateInput";

type PeriodRow = Period & { expense: number; income: number };
type EditDraft = { name: string; start: string; end: string };

async function fetchSummary(householdId: string, start: string, end: string) {
  const s = createClient();
  const { data } = await fetchAll((from, to) =>
    s
      .from("transactions")
      .select("type,amount")
      .eq("household_id", householdId)
      .gte("date", start)
      .lte("date", end)
      .order("id")
      .range(from, to)
  );
  const rows = data ?? [];
  const expense = rows.filter((r) => r.type === "expense").reduce((t, r) => t + Number(r.amount), 0);
  const income = rows.filter((r) => r.type === "income").reduce((t, r) => t + Number(r.amount), 0);
  return { expense, income };
}

export default function PeriodManager({
  householdId,
  initial,
  activePeriodId,
}: {
  householdId: string;
  initial: PeriodRow[];
  activePeriodId: string | null;
}) {
  const { toast, confirm } = useToast();
  const [rows, setRows] = useState(initial);
  // Datos nuevos del servidor (tiempo real o tirar para recargar): sustituyen a los locales.
  useEffect(() => setRows(initial), [initial]);
  const [activeId, setActiveId] = useState(activePeriodId);
  const [name, setName] = useState("");
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const [creating, setCreating] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [draft, setDraft] = useState<EditDraft>({ name: "", start: "", end: "" });
  const [savingEdit, setSavingEdit] = useState(false);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [settingActiveId, setSettingActiveId] = useState<string | null>(null);

  // Fechas al revés: error. Solape con otros periodos: se avisa y se pide confirmación.
  async function checkRange(from: string, to: string, excludeId?: string) {
    if (to < from) {
      toast("La fecha «Hasta» no puede ser anterior a «Desde».", "error");
      return false;
    }
    const warning = overlapWarning(overlappingPeriods(from, to, rows, excludeId));
    return !warning || confirm(`${warning} ¿Guardar igualmente?`, { confirmLabel: "Guardar igualmente" });
  }

  async function createPeriod(e: React.FormEvent) {
    e.preventDefault();
    if (!start || !end) return;
    if (!(await checkRange(start, end))) return;
    setCreating(true);
    const s = createClient();
    const label = name.trim() || defaultPeriodName(start, end);
    const { data, error } = await s
      .from("periods")
      .insert({ household_id: householdId, name: label, start_date: start, end_date: end })
      .select()
      .single();
    if (error) {
      toast(error.message, "error");
      setCreating(false);
      return;
    }
    const summary = await fetchSummary(householdId, start, end);
    setRows((prev) =>
      [{ ...(data as Period), ...summary }, ...prev].sort((a, b) => b.start_date.localeCompare(a.start_date))
    );
    setName("");
    setStart("");
    setEnd("");
    setCreating(false);
  }

  function startEdit(p: PeriodRow) {
    setEditingId(p.id);
    setDraft({ name: p.name, start: p.start_date, end: p.end_date });
  }

  async function saveEdit(id: string) {
    if (!draft.start || !draft.end) return;
    if (!(await checkRange(draft.start, draft.end, id))) return;
    setSavingEdit(true);
    const s = createClient();
    const { data, error } = await s
      .from("periods")
      .update({
        name: draft.name.trim() || defaultPeriodName(draft.start, draft.end),
        start_date: draft.start,
        end_date: draft.end,
      })
      .eq("id", id)
      .select()
      .single();
    if (error) {
      toast(error.message, "error");
      setSavingEdit(false);
      return;
    }
    const summary = await fetchSummary(householdId, draft.start, draft.end);
    setRows((prev) =>
      prev
        .map((r) => (r.id === id ? { ...(data as Period), ...summary } : r))
        .sort((a, b) => b.start_date.localeCompare(a.start_date))
    );
    setEditingId(null);
    setSavingEdit(false);
  }

  async function setActive(id: string) {
    setSettingActiveId(id);
    const s = createClient();
    const { error } = await s.from("households").update({ active_period_id: id }).eq("id", householdId);
    if (error) toast(error.message, "error");
    else setActiveId(id);
    setSettingActiveId(null);
  }

  async function removePeriod(id: string) {
    if (
      !(await confirm(
        "¿Eliminar este periodo? Los movimientos que caían dentro no se borran, solo dejan de verse agrupados en él.",
        { confirmLabel: "Eliminar", danger: true }
      ))
    )
      return;
    setDeletingId(id);
    const s = createClient();
    const { error } = await s.from("periods").delete().eq("id", id);
    if (error) {
      toast(error.message, "error");
      setDeletingId(null);
      return;
    }
    const remaining = rows.filter((r) => r.id !== id);
    setRows(remaining);
    if (activeId === id) {
      const fallback = remaining[0]?.id ?? null;
      const { error: activeError } = await s
        .from("households")
        .update({ active_period_id: fallback })
        .eq("id", householdId);
      if (activeError) toast(`El periodo se borró, pero no se pudo cambiar el activo: ${activeError.message}`, "error");
      setActiveId(fallback);
    }
    setDeletingId(null);
  }

  return (
    <>
      <form className="card" onSubmit={createPeriod} style={{ marginBottom: 18 }}>
        <h2>
          <CalendarRange size={20} /> Nuevo periodo
        </h2>
        <p className="subtitle">
          Da igual la duración: pueden ser meses naturales, de nómina a nómina, o lo que necesites. Lo ideal es que no
          se solapen, para que cada movimiento cuente en un solo periodo.
        </p>
        <div className="form-grid" style={{ marginTop: 14 }}>
          <div className="field">
            <label htmlFor="periodmanager-nombre-opcional">Nombre (opcional)</label>
            <input
              id="periodmanager-nombre-opcional"
              className="input"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Se genera automáticamente"
            />
          </div>
          <div className="field">
            <label htmlFor="periodmanager-desde">Desde</label>
            <DateInput
              id="periodmanager-desde"
              max={end || undefined}
              rangeFrom={start}
              rangeTo={end}
              value={start}
              onChange={(v) => setStart(v)}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="periodmanager-hasta">Hasta</label>
            <DateInput
              id="periodmanager-hasta"
              min={start || undefined}
              rangeFrom={start}
              rangeTo={end}
              value={end}
              onChange={(v) => setEnd(v)}
              required
            />
          </div>
        </div>
        <RangeWarning from={start} to={end} periods={rows} />
        <button type="submit" className="btn btn-primary" style={{ marginTop: 16 }} disabled={creating}>
          {creating ? <LoaderCircle size={16} className="spin" /> : <Plus size={16} />}
          {creating ? "Creando…" : "Crear periodo"}
        </button>
      </form>

      <div className="grid">
        {rows.map((p) => {
          const isActive = p.id === activeId;
          const isEditing = editingId === p.id;
          const balance = p.income - p.expense;
          const overlaps = overlappingPeriods(p.start_date, p.end_date, rows, p.id);
          return (
            <div className="card" key={p.id}>
              {isEditing ? (
                <>
                  <div className="form-grid">
                    <div className="field">
                      <label htmlFor="periodmanager-nombre">Nombre</label>
                      <input
                        id="periodmanager-nombre"
                        className="input"
                        value={draft.name}
                        onChange={(e) => setDraft({ ...draft, name: e.target.value })}
                      />
                    </div>
                    <div className="field">
                      <label htmlFor="periodmanager-desde-2">Desde</label>
                      <DateInput
                        id="periodmanager-desde-2"
                        max={draft.end || undefined}
                        rangeFrom={draft.start}
                        rangeTo={draft.end}
                        value={draft.start}
                        onChange={(v) => setDraft({ ...draft, start: v })}
                      />
                    </div>
                    <div className="field">
                      <label htmlFor="periodmanager-hasta-2">Hasta</label>
                      <DateInput
                        id="periodmanager-hasta-2"
                        min={draft.start || undefined}
                        rangeFrom={draft.start}
                        rangeTo={draft.end}
                        value={draft.end}
                        onChange={(v) => setDraft({ ...draft, end: v })}
                      />
                    </div>
                  </div>
                  <RangeWarning from={draft.start} to={draft.end} periods={rows} excludeId={p.id} />
                  <div className="toolbar" style={{ marginTop: 14, justifyContent: "flex-start" }}>
                    <button
                      type="button"
                      className="btn btn-primary"
                      onClick={() => saveEdit(p.id)}
                      disabled={savingEdit}
                    >
                      {savingEdit ? "Guardando…" : "Guardar"}
                    </button>
                    <button type="button" className="btn btn-ghost" onClick={() => setEditingId(null)}>
                      <X size={16} />
                      Cancelar
                    </button>
                  </div>
                </>
              ) : (
                <>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start" }}>
                    <div>
                      <div className="chip-row" style={{ marginBottom: 4 }}>
                        <strong>{p.name}</strong>
                        {isActive && <span className="pill">Activo</span>}
                        {overlaps.length > 0 && (
                          <span className="pill pill-warn" title={overlapWarning(overlaps) ?? undefined}>
                            <TriangleAlert size={12} /> Se solapa
                          </span>
                        )}
                      </div>
                      <div className="subtitle">
                        {formatDateEs(p.start_date)} – {formatDateEs(p.end_date)}
                      </div>
                    </div>
                    <div className="chip-row">
                      <button
                        aria-label={`Editar ${p.name}`}
                        type="button"
                        className="btn btn-ghost"
                        onClick={() => startEdit(p)}
                      >
                        <Pencil size={16} />
                      </button>
                      <button
                        aria-label={`Eliminar ${p.name}`}
                        type="button"
                        className="btn btn-ghost expense"
                        onClick={() => removePeriod(p.id)}
                        disabled={deletingId === p.id}
                      >
                        {deletingId === p.id ? <LoaderCircle size={16} className="spin" /> : <Trash2 size={16} />}
                      </button>
                    </div>
                  </div>
                  <div className="toolbar" style={{ marginTop: 14, justifyContent: "space-between" }}>
                    <div className="subtitle">
                      <span className="income" style={{ fontWeight: 750 }}>
                        <Money value={p.income} />
                      </span>{" "}
                      ingresos ·{" "}
                      <span className="expense" style={{ fontWeight: 750 }}>
                        <Money value={p.expense} />
                      </span>{" "}
                      gastos · balance <Money value={balance} />
                    </div>
                  </div>
                  <div className="toolbar" style={{ marginTop: 14, justifyContent: "flex-start" }}>
                    <Link href={`/transactions?period=${p.id}`} className="btn btn-soft">
                      Ver movimientos
                    </Link>
                    <Link href={`/periods/${p.id}`} className="btn btn-ghost">
                      Ver resumen
                    </Link>
                    <Link href={`/report?period=${p.id}`} className="btn btn-ghost">
                      Informe
                    </Link>
                    {!isActive && (
                      <button
                        type="button"
                        className="btn btn-ghost"
                        onClick={() => setActive(p.id)}
                        disabled={settingActiveId === p.id}
                      >
                        {settingActiveId === p.id ? <LoaderCircle size={16} className="spin" /> : <Star size={16} />}
                        Marcar como activo
                      </button>
                    )}
                  </div>
                </>
              )}
            </div>
          );
        })}
        {!rows.length && (
          <div className="card empty">
            <span className="empty-icon">
              <CalendarRange size={22} />
            </span>
            <strong>Sin periodos todavía</strong>
            <p>
              Crea tu primer periodo con el formulario de arriba: un mes natural, de nómina a nómina, o lo que
              necesites.
            </p>
          </div>
        )}
      </div>
    </>
  );
}

function RangeWarning({
  from,
  to,
  periods,
  excludeId,
}: {
  from: string;
  to: string;
  periods: Period[];
  excludeId?: string;
}) {
  const message =
    from && to && to < from
      ? "La fecha «Hasta» es anterior a «Desde»."
      : overlapWarning(overlappingPeriods(from, to, periods, excludeId));
  if (!message) return null;
  return (
    <p className="period-warning" role="status">
      <TriangleAlert size={15} />
      {message}
    </p>
  );
}
