"use client";
import { useMemo, useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { Check, ChevronDown, LoaderCircle, RotateCcw, Trash2, TriangleAlert } from "lucide-react";
import { createClient } from "@/lib/supabase/client";
import {
  computeInterest,
  type InterestCycle,
  type InterestMovement,
  type InterestPayment,
  type InvestmentSettings,
} from "@/lib/interest";
import { parseAmount } from "@/lib/recurring";
import type { Category } from "@/lib/types";
import { notifyPartnerActivity } from "@/lib/utils";
import Money from "./Money";
import MoneyInput from "./MoneyInput";
import { useToast } from "./Toast";

const day = (value: string, year = false) =>
  new Date(`${value}T12:00:00`).toLocaleDateString("es-ES", {
    day: "numeric",
    month: "short",
    ...(year ? { year: "numeric" } : {}),
  });
const range = (c: InterestCycle) => `${day(c.start)} – ${day(c.end, true)}`;
// El interés de un día suele ser de céntimos: se enseña con cuatro decimales.
const precise = new Intl.NumberFormat("es-ES", {
  style: "currency",
  currency: "EUR",
  minimumFractionDigits: 4,
  maximumFractionDigits: 4,
});
const Daily = ({ value }: { value: number }) => <span className="amount-value">{precise.format(value)}</span>;

function DraftForm({
  draft,
  categories,
  defaultCategory,
  busy,
  onAccept,
  onDiscard,
}: {
  draft: InterestCycle;
  categories: Category[];
  defaultCategory: string;
  busy: boolean;
  onAccept: (values: { amount: number; date: string; category: string }) => void;
  onDiscard: () => void;
}) {
  const { toast } = useToast();
  const [amount, setAmount] = useState(draft.net.toFixed(2).replace(".", ","));
  const [date, setDate] = useState(draft.paymentDate);
  const [category, setCategory] = useState(defaultCategory);
  return (
    <form
      className="card interest-draft"
      onSubmit={(e) => {
        e.preventDefault();
        const value = parseAmount(amount);
        if (!(value > 0)) return toast("Escribe un importe válido mayor que 0.", "error");
        onAccept({ amount: value, date, category });
      }}
    >
      <span className="pill pill-warn">Borrador</span>
      <h2>Pago del {day(draft.paymentDate, true)}</h2>
      <p className="subtitle">
        Del {day(draft.start)} al {day(draft.end, true)} · bruto <Money value={draft.gross} /> − retención{" "}
        <Money value={draft.retention} /> ={" "}
        <strong>
          <Money value={draft.net} />
        </strong>
      </p>
      <div className="form-grid">
        <div className="field">
          <label htmlFor="interest-amount">Importe que te ha pagado el banco</label>
          <MoneyInput id="interest-amount" value={amount} onChange={setAmount} required />
        </div>
        <div className="field">
          <label htmlFor="interest-date">Fecha del ingreso</label>
          <input
            id="interest-date"
            className="input"
            type="date"
            value={date}
            onChange={(e) => setDate(e.target.value)}
            required
          />
        </div>
        <div className="field">
          <label htmlFor="interest-category">Categoría</label>
          <select
            id="interest-category"
            className="select"
            value={category}
            onChange={(e) => setCategory(e.target.value)}
          >
            <option value="">Sin categoría</option>
            {categories.map((c) => (
              <option value={c.id} key={c.id}>
                {c.icon} {c.name}
              </option>
            ))}
          </select>
        </div>
      </div>
      <div className="toolbar" style={{ justifyContent: "flex-end", marginTop: 16 }}>
        <button type="button" className="btn btn-soft" onClick={onDiscard} disabled={busy}>
          <Trash2 size={16} />
          Descartar
        </button>
        <button type="submit" className="btn btn-primary" disabled={busy}>
          {busy ? <LoaderCircle size={16} className="spin" /> : <Check size={16} />}
          Aceptar ingreso
        </button>
      </div>
    </form>
  );
}

export default function InterestManager({
  householdId,
  settings,
  movements,
  payments,
  categories,
  today,
}: {
  householdId: string;
  settings: InvestmentSettings;
  movements: InterestMovement[];
  payments: InterestPayment[];
  categories: Category[];
  today: string;
}) {
  const { toast, confirm } = useToast();
  const router = useRouter();
  const [saving, setSaving] = useState(false);
  const [refreshing, startRefresh] = useTransition();
  const busy = saving || refreshing;
  const summary = useMemo(
    () => computeInterest({ movements, payments, settings, today }),
    [movements, payments, settings, today]
  );
  const { cycles, drafts, current } = summary;
  // Abierto por defecto solo el ciclo en curso.
  const [open, setOpen] = useState<Record<string, boolean>>({});
  const isOpen = (c: InterestCycle) => open[c.month] ?? c.status === "open";
  const [oldest, ...later] = drafts;

  async function run(action: () => PromiseLike<{ error: { code?: string; message: string } | null }>) {
    setSaving(true);
    const { error } = await action();
    if (error) toast(error.message, "error");
    setSaving(false);
    startRefresh(() => router.refresh());
    return !error;
  }

  async function accept(draft: InterestCycle, values: { amount: number; date: string; category: string }) {
    let created: string | null = null;
    const ok = await run(async () => {
      const result = await createClient().rpc("accept_interest_payment", {
        p_household_id: householdId,
        p_month: draft.month,
        p_period_start: draft.start,
        p_period_end: draft.end,
        p_estimated: draft.net,
        p_amount: values.amount,
        p_date: values.date,
        p_category_id: values.category || null,
        p_concept: `Remuneración del ${day(draft.start)} al ${day(draft.end)}`,
      });
      created = result.data ?? null;
      return result;
    });
    if (!ok) return;
    if (created) notifyPartnerActivity(created);
    toast("Ingreso añadido a Movimientos", "success");
  }

  async function discard(list: InterestCycle[]) {
    const message =
      list.length === 1
        ? `¿Descartar el pago del ${day(list[0].paymentDate, true)}? No se creará ningún ingreso. Podrás recuperarlo en la tabla.`
        : `¿Descartar ${list.length} borradores anteriores y dejar solo el último? No se creará ningún ingreso. Podrás recuperarlos en la tabla.`;
    if (!(await confirm(message, { confirmLabel: "Descartar", danger: true }))) return;
    const s = createClient();
    await run(async () => {
      // Quita primero las filas huérfanas (ingreso borrado) sin tocar pagos aceptados.
      const removed = await s
        .from("interest_payments")
        .delete()
        .eq("household_id", householdId)
        .in(
          "month",
          list.map((c) => c.month)
        )
        .is("transaction_id", null);
      if (removed.error) return removed;
      return s.from("interest_payments").upsert(
        list.map((c) => ({
          household_id: householdId,
          month: c.month,
          status: "discarded" as const,
          period_start: c.start,
          period_end: c.end,
          estimated_amount: c.net,
        })),
        // Si otra persona lo acaba de aceptar, se respeta.
        { onConflict: "household_id,month", ignoreDuplicates: true }
      );
    });
  }

  const restore = (c: InterestCycle) =>
    run(() =>
      createClient()
        .from("interest_payments")
        .delete()
        .eq("household_id", householdId)
        .eq("month", c.month)
        .eq("status", "discarded")
    );

  if (!summary.today)
    return (
      <div className="card">
        <h2>Todavía no hay nada que calcular</h2>
        <p className="subtitle">Añade en Movimientos el dinero que hay en la cuenta y empezará a generar intereses.</p>
      </div>
    );

  return (
    <>
      <section className="card recurring-summary interest-summary">
        <div>
          <p className="metric-label">Hoy generas (estimado)</p>
          <p className="recurring-summary-value income">
            <Daily value={summary.today.net} />
          </p>
        </div>
        <div>
          <p className="metric-label">Saldo de hoy</p>
          <p className="recurring-summary-value">
            <Money value={summary.today.balance} />
          </p>
        </div>
        <div>
          <p className="metric-label">Acumulado</p>
          <p className="recurring-summary-value income">
            <Money value={current?.net ?? 0} />
          </p>
        </div>
      </section>
      <p className="subtitle recurring-note">
        {current ? `Próximo pago: ${day(current.paymentDate, true)}. ` : ""}
        {Number(settings.rate) > 0
          ? `${settings.rate_type.toUpperCase()} ${Number(settings.rate).toLocaleString("es-ES")} % · retención ${Number(settings.retention).toLocaleString("es-ES")} %. Las cifras son netas y estimadas.`
          : "El interés está al 0 %: ponlo en Ajustes."}
      </p>

      {oldest && (
        <section aria-label="Borradores pendientes">
          <DraftForm
            // Si cambian los movimientos, el formulario parte de la nueva estimación.
            key={`${oldest.month}-${oldest.net}`}
            draft={oldest}
            categories={categories}
            defaultCategory={categories.some((c) => c.id === settings.category_id) ? settings.category_id! : ""}
            busy={busy}
            onAccept={(values) => accept(oldest, values)}
            onDiscard={() => discard([oldest])}
          />
          {later.length > 0 && (
            <div className="card interest-queue">
              <p className="subtitle">
                {later.length === 1 ? "Después de este queda 1 más" : `Después de este quedan ${later.length} más`}. Se
                aceptan en orden, empezando por el más antiguo.
              </p>
              <ul>
                {later.map((d) => (
                  <li key={d.month}>
                    <span>
                      Pago del {day(d.paymentDate, true)} · <Money value={d.net} />
                    </span>
                    <button type="button" className="btn btn-ghost" onClick={() => discard([d])} disabled={busy}>
                      Descartar
                    </button>
                  </li>
                ))}
              </ul>
              <button
                type="button"
                className="btn btn-soft"
                onClick={() => discard(drafts.slice(0, -1))}
                disabled={busy}
              >
                Descartar todos los anteriores
              </button>
            </div>
          )}
        </section>
      )}

      {cycles.map((c) => (
        <section className="card interest-cycle" key={c.month}>
          <button
            type="button"
            className="interest-cycle-head"
            aria-expanded={isOpen(c)}
            onClick={() => setOpen((o) => ({ ...o, [c.month]: !isOpen(c) }))}
          >
            <span>
              <strong>{c.status === "open" ? "Ciclo en curso" : `Pago del ${day(c.paymentDate, true)}`}</strong>
              <small>{range(c.status === "open" ? { ...c, end: today } : c)}</small>
            </span>
            <span className="interest-cycle-total">
              <strong>
                <Money value={c.paidAmount ?? c.net} />
              </strong>
              <small>
                {
                  {
                    open: "acumulado",
                    pending: "por aceptar",
                    empty: "sin intereses",
                    accepted: "cobrado",
                    discarded: "descartado",
                  }[c.status]
                }
              </small>
            </span>
            <ChevronDown size={18} aria-hidden="true" />
          </button>
          {c.changedTo !== undefined && (
            <p className="interest-warning">
              <TriangleAlert size={15} aria-hidden="true" />
              <span>
                Han cambiado los datos de estos días: ahora saldrían <Money value={c.changedTo} /> y al aceptarlo se
                estimaron <Money value={Number(c.payment!.estimated_amount)} />. El ingreso no se ha modificado.
              </span>
            </p>
          )}
          {c.status === "discarded" && (
            <button type="button" className="btn btn-ghost" onClick={() => restore(c)} disabled={busy}>
              <RotateCcw size={15} />
              Recuperar
            </button>
          )}
          {isOpen(c) && (
            <div className="table-wrap">
              <table className="interest-table">
                <thead>
                  <tr>
                    <th>Fecha</th>
                    <th>Saldo al final del día</th>
                    <th>Interés bruto</th>
                    <th>Retención</th>
                    <th>Interés neto</th>
                  </tr>
                </thead>
                <tbody>
                  {[...c.days].reverse().map((d) => (
                    <tr key={d.date} className={d.date === today ? "is-today" : undefined}>
                      <td>{d.date === today ? "Hoy" : day(d.date)}</td>
                      <td>
                        <Money value={d.balance} />
                      </td>
                      <td>
                        <Daily value={d.gross} />
                      </td>
                      <td>
                        <Daily value={d.retention} />
                      </td>
                      <td>
                        <strong>
                          <Daily value={d.net} />
                        </strong>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      ))}
    </>
  );
}
