"use client";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Check, CheckCheck, CreditCard, LoaderCircle, TriangleAlert, X } from "lucide-react";
import { createClient } from "@/lib/supabase/client";
import type { Category, TransactionType } from "@/lib/types";
import { aliasKey } from "@/lib/merchant";
import { suggestCategoryId } from "@/lib/receipt";
import { notifyPartnerActivity, parseMoney } from "@/lib/utils";
import { useToast } from "./Toast";
import MoneyInput from "./MoneyInput";
import SwipeRow from "./transactions/SwipeRow";
import DateInput from "./DateInput";

export type PendingRow = {
  id: string;
  user_id: string | null;
  merchant: string;
  amount: number;
  type: TransactionType;
  date: string;
  card: string;
  // Nombre tal y como lo mandó Apple Pay (vacío si la migración de nombres no está aplicada).
  raw_merchant?: string;
  possible_duplicate: boolean;
  created_at: string;
};
export type FailureRow = { id: string; reason: string; raw: string; created_at: string };
type Rule = { merchant_pattern: string; category_id: string };
// Tiempo para pulsar «Deshacer» antes de confirmar o descartar de verdad.
const UNDO_MS = 5000;
type HeldAction = { kind: "confirm" | "discard"; row: PendingRow; edit: Edit; timer: ReturnType<typeof setTimeout> };
type Edit = {
  merchant: string;
  amount: string;
  date: string;
  categoryId: string;
  auto: boolean;
  note: string;
  concept: string;
};

const fmtAmount = (n: number) => n.toFixed(2).replace(".", ",");
const when = (iso: string) => new Date(iso).toLocaleString("es-ES", { dateStyle: "short", timeStyle: "short" });
const parseEdit = (e: Edit) => parseMoney(e.amount);
const isValid = (e: Edit) => Number.isFinite(parseEdit(e)) && parseEdit(e) > 0 && Boolean(e.date);
// "Guardar siempre sin preguntar" solo tiene sentido con un comercio reconocible y categoría.
const canAuto = (row: PendingRow, e: Edit) =>
  row.type === "expense" && e.merchant.trim().length >= 3 && Boolean(e.categoryId);

function PendingItem({
  row,
  edit,
  payer,
  categories,
  busy,
  open,
  onOpenChange,
  onChange,
  onConfirm,
  onDiscard,
}: {
  row: PendingRow;
  edit: Edit;
  payer: string;
  categories: Category[];
  busy: boolean;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onChange: (patch: Partial<Edit>) => void;
  onConfirm: () => void;
  onDiscard: () => void;
}) {
  const id = `pending-${row.id}`;
  const list = categories.filter((c) => c.type === row.type);
  const valid = isValid(edit);

  return (
    <div className="pending-swipe">
      <SwipeRow
        open={open}
        onOpenChange={onOpenChange}
        disabled={busy}
        actions={
          <>
            <button type="button" className="swipe-action confirm" onClick={onConfirm} disabled={!valid || busy}>
              <Check size={18} /> Confirmar
            </button>
            <button type="button" className="swipe-action delete" onClick={onDiscard} disabled={busy}>
              <X size={18} /> Descartar
            </button>
          </>
        }
      >
        <div className="card pending-card">
          <div className="pending-head">
            <span className={`recent-icon ${row.type === "expense" ? "expense" : "income"}`}>
              <CreditCard size={19} />
            </span>
            <div className="recent-main">
              <strong>{row.type === "expense" ? "Gasto con Apple Pay" : "Devolución"}</strong>
              <span>
                {payer} · {row.card ? `${row.card} · ` : ""}
                {when(row.created_at)}
              </span>
            </div>
          </div>
          {row.possible_duplicate && (
            <p className="pending-warning" role="note">
              <TriangleAlert size={15} /> Ya hay un movimiento parecido (mismo importe, esos días y mismo comercio).
              Puede que ya lo hayas apuntado: si es así, descártalo.
            </p>
          )}
          <div className="form-grid" style={{ marginTop: 12 }}>
            <div className="field">
              <label htmlFor={`${id}-merchant`}>Comercio</label>
              <input
                id={`${id}-merchant`}
                className="input"
                value={edit.merchant}
                onChange={(e) => onChange({ merchant: e.target.value })}
                placeholder="Sin nombre"
              />
            </div>
            <div className="field">
              <label htmlFor={`${id}-amount`}>Importe</label>
              <MoneyInput id={`${id}-amount`} value={edit.amount} onChange={(amount) => onChange({ amount })} />
            </div>
            <div className="field">
              <label htmlFor={`${id}-date`}>Fecha</label>
              <DateInput quick id={`${id}-date`} value={edit.date} onChange={(v) => onChange({ date: v })} />
            </div>
            <div className="field">
              <label htmlFor={`${id}-category`}>Categoría</label>
              <select
                id={`${id}-category`}
                className="select"
                value={edit.categoryId}
                onChange={(e) => onChange({ categoryId: e.target.value })}
              >
                <option value="">Sin categoría</option>
                {list.map((c) => (
                  <option value={c.id} key={c.id}>
                    {c.icon} {c.name}
                  </option>
                ))}
              </select>
            </div>
          </div>
          <div className="field" style={{ marginTop: 12 }}>
            <label htmlFor={`${id}-concept`}>Concepto (opcional)</label>
            <input
              id={`${id}-concept`}
              className="input"
              value={edit.concept}
              onChange={(e) => onChange({ concept: e.target.value })}
              placeholder={edit.merchant.trim() || "Igual que el comercio"}
            />
          </div>
          <div className="field" style={{ marginTop: 12 }}>
            <label htmlFor={`${id}-note`}>Nota (opcional)</label>
            <input
              id={`${id}-note`}
              className="input"
              value={edit.note}
              onChange={(e) => onChange({ note: e.target.value })}
              placeholder="Observaciones sobre este pago"
            />
          </div>
          {canAuto(row, edit) && (
            <label className="pending-auto">
              <input type="checkbox" checked={edit.auto} onChange={(e) => onChange({ auto: e.target.checked })} />
              <span>Guardar siempre los pagos de «{edit.merchant.trim()}» sin preguntar (con esta categoría)</span>
            </label>
          )}
          <div className="toolbar" style={{ marginTop: 14, justifyContent: "flex-end" }}>
            <button type="button" className="btn btn-ghost" onClick={onDiscard} disabled={busy}>
              <X size={16} /> Descartar
            </button>
            <button type="button" className="btn btn-primary" disabled={busy || !valid} onClick={onConfirm}>
              {busy ? <LoaderCircle size={16} className="spin" /> : <Check size={16} />} Confirmar
            </button>
          </div>
        </div>
      </SwipeRow>
    </div>
  );
}

export default function PendingManager({
  householdId,
  userId,
  partnerName,
  initial,
  failures: initialFailures,
  categories,
  rules,
}: {
  householdId: string;
  userId: string;
  partnerName: string;
  initial: PendingRow[];
  failures: FailureRow[];
  categories: Category[];
  rules: Rule[];
}) {
  const { toast, confirm } = useToast();
  const router = useRouter();
  const [rows, setRows] = useState(initial);
  const [failures, setFailures] = useState(initialFailures);
  const [edits, setEdits] = useState<Record<string, Edit>>({});
  const [busyIds, setBusyIds] = useState<Set<string>>(new Set());
  const [bulk, setBulk] = useState(false);
  const [openId, setOpenId] = useState<string | null>(null);
  // Confirmados o descartados que aún se pueden deshacer: se quitan de la lista al
  // momento, pero no se tocan en la base de datos hasta que pasa el plazo.
  const held = useRef(new Map<string, HeldAction>());
  // Datos nuevos del servidor (tiempo real o tirar para recargar): sustituyen a los locales.
  useEffect(() => setRows(initial.filter((r) => !held.current.has(r.id))), [initial]);
  useEffect(() => setFailures(initialFailures), [initialFailures]);

  const defaultEdit = (row: PendingRow): Edit => ({
    merchant: row.merchant,
    amount: fmtAmount(Number(row.amount)),
    date: row.date,
    categoryId: suggestCategoryId(row.merchant, categories, rules, row.type),
    auto: false,
    note: "",
    concept: "",
  });
  const editOf = (row: PendingRow) => edits[row.id] ?? defaultEdit(row);
  const change = (row: PendingRow, patch: Partial<Edit>) =>
    setEdits((current) => {
      const base = current[row.id] ?? defaultEdit(row);
      const next = { ...base, ...patch };
      // Mientras no hayas elegido tú una categoría, se sigue ajustando al comercio.
      if (patch.merchant !== undefined && !base.categoryId)
        next.categoryId = suggestCategoryId(patch.merchant, categories, rules, row.type);
      if (!canAuto(row, next)) next.auto = false;
      return { ...current, [row.id]: next };
    });
  const setBusy = (ids: string[], on: boolean) =>
    setBusyIds((current) => {
      const next = new Set(current);
      for (const id of ids) {
        if (on) next.add(id);
        else next.delete(id);
      }
      return next;
    });

  // Los que ya traen categoría, un importe válido y no parecen repetidos.
  const ready = useMemo(
    () =>
      rows.filter((row) => {
        const e = edits[row.id] ?? {
          merchant: row.merchant,
          amount: fmtAmount(Number(row.amount)),
          date: row.date,
          categoryId: suggestCategoryId(row.merchant, categories, rules, row.type),
          auto: false,
          note: "",
          concept: "",
        };
        return Boolean(e.categoryId) && isValid(e) && !row.possible_duplicate;
      }),
    [rows, edits, categories, rules]
  );

  // Confirma uno; devuelve el mensaje de error, o null si salió bien. Los fallos que no
  // impiden guardar el movimiento (recordar nombre, categoría o nota) se añaden a `warnings`.
  // No refresca ni avisa: lo hace quien llama.
  async function confirmRow(row: PendingRow, e: Edit, warnings: string[]): Promise<string | null> {
    const s = createClient();
    const merchant = e.merchant.trim();
    const note = e.note.trim();
    const args = {
      p_id: row.id,
      p_concept: e.concept.trim() || merchant,
      p_merchant: merchant,
      p_amount: parseEdit(e),
      p_date: e.date,
      p_category_id: e.categoryId || null,
    };
    let { data: txId, error } = await s.rpc("confirm_pending_transaction", { ...args, p_note: note || null });
    // Sin la migración de notas, la función no admite p_note: se confirma sin ella y se añade después.
    if (error && note && /p_note|schema cache|could not find/i.test(error.message)) {
      ({ data: txId, error } = await s.rpc("confirm_pending_transaction", args));
      if (!error && txId) {
        const { error: noteError } = await s
          .from("transactions")
          .update({ note: `Apple Pay · ${note}` })
          .eq("id", txId);
        if (noteError) warnings.push("no se pudo guardar la nota");
      }
    }
    if (error) return error.message;
    if (txId && row.user_id === userId) notifyPartnerActivity(txId);
    // Si le has cambiado el nombre al comercio, se recuerda para los próximos pagos.
    if (row.raw_merchant && merchant && merchant !== row.merchant) {
      const key = aliasKey(row.raw_merchant);
      if (key) {
        const { error: aliasError } = await s
          .from("merchant_aliases")
          .upsert({ household_id: householdId, key, name: merchant }, { onConflict: "household_id,key" });
        if (aliasError) warnings.push("no se pudo recordar el nombre del comercio");
      }
    }
    // Aprende la categoría elegida para este comercio, igual que el escáner de tickets.
    if (merchant && e.categoryId && row.type === "expense") {
      const { error: ruleError } = await s.from("merchant_category_rules").upsert(
        {
          household_id: householdId,
          merchant_pattern: merchant.toLowerCase(),
          category_id: e.categoryId,
          // Solo se enciende; apagarlo se hace en Ajustes.
          ...(e.auto && canAuto(row, e) ? { auto_confirm: true } : {}),
        },
        { onConflict: "household_id,merchant_pattern" }
      );
      if (ruleError) warnings.push("no se pudo recordar la categoría de este comercio");
    }
    return null;
  }

  // Vuelve a poner en la lista un pago retenido (deshacer o fallo al guardarlo).
  const restore = useCallback((row: PendingRow) => {
    setRows((current) =>
      current.some((r) => r.id === row.id)
        ? current
        : [...current, row].sort((x, y) => y.created_at.localeCompare(x.created_at))
    );
  }, []);

  // Pasado el plazo, se hace de verdad: confirmar crea el movimiento; descartar borra el pendiente.
  const commitHeld = useCallback(
    async (id: string) => {
      const item = held.current.get(id);
      if (!item) return;
      held.current.delete(id);
      clearTimeout(item.timer);
      if (item.kind === "discard") {
        const { error } = await createClient().from("pending_transactions").delete().eq("id", id);
        if (error) {
          restore(item.row);
          toast(`No se pudo descartar: ${error.message}`, "error");
        }
        router.refresh();
        return;
      }
      const warnings: string[] = [];
      const message = await confirmRow(item.row, item.edit, warnings);
      if (message) {
        // Si ya lo confirmó la otra persona, el refresco lo quita; si no, vuelve a la lista.
        restore(item.row);
        toast(message, "error");
      } else if (warnings.length) toast(`Guardado, pero ${warnings.join(" y ")}`, "error");
      router.refresh();
    },
    // confirmRow cambia en cada render pero solo usa datos que no cambian en esta pantalla.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [restore, router, toast]
  );

  // Si se sale de la pantalla con algo retenido, se hace ya en vez de perderlo. Cerrar la
  // pestaña no lo pierde: el pago sigue en Pendientes y se puede volver a revisar.
  // Se usa siempre la última versión de commitHeld sin volver a montar el efecto: si no,
  // cualquier cambio de identidad de router o toast lo dispararía antes de tiempo.
  const commitRef = useRef(commitHeld);
  useEffect(() => {
    commitRef.current = commitHeld;
  }, [commitHeld]);
  useEffect(() => {
    const pending = held.current;
    const flush = () => {
      for (const id of [...pending.keys()]) commitRef.current(id);
    };
    window.addEventListener("pagehide", flush);
    return () => {
      window.removeEventListener("pagehide", flush);
      flush();
    };
  }, []);

  function undoHeld(id: string) {
    const item = held.current.get(id);
    if (!item) return;
    clearTimeout(item.timer);
    held.current.delete(id);
    restore(item.row);
  }

  // Se quita de la lista al momento y se puede deshacer unos segundos.
  function hold(row: PendingRow, kind: HeldAction["kind"]) {
    setOpenId(null);
    const name = (kind === "confirm" ? editOf(row).merchant : row.merchant).trim() || "Pago";
    held.current.set(row.id, {
      kind,
      row,
      edit: editOf(row),
      timer: setTimeout(() => commitHeld(row.id), UNDO_MS),
    });
    setRows((current) => current.filter((r) => r.id !== row.id));
    toast(kind === "confirm" ? `«${name}» confirmado` : `«${name}» descartado`, "info", {
      duration: UNDO_MS,
      action: { label: "Deshacer", onClick: () => undoHeld(row.id) },
    });
  }

  const confirmOne = (row: PendingRow) => hold(row, "confirm");

  async function confirmAll() {
    const targets = ready;
    if (!targets.length) return;
    const ok = await confirm(
      `¿Confirmar ${targets.length} ${targets.length === 1 ? "pago" : "pagos"} con su categoría?`,
      { confirmLabel: "Confirmar todos" }
    );
    if (!ok) return;
    setBulk(true);
    setBusy(
      targets.map((r) => r.id),
      true
    );
    const done: string[] = [];
    let lastError = "";
    const warnings: string[] = [];
    // En serie: son pocos y así cada fallo se atribuye al pago que lo causó.
    for (const row of targets) {
      const message = await confirmRow(row, editOf(row), warnings);
      if (message) lastError = message;
      else done.push(row.id);
    }
    setBusy(
      targets.map((r) => r.id),
      false
    );
    setBulk(false);
    setRows((current) => current.filter((r) => !done.includes(r.id)));
    if (done.length)
      toast(`${done.length} ${done.length === 1 ? "movimiento guardado" : "movimientos guardados"}`, "success");
    if (warnings.length) toast(`Guardados, pero ${[...new Set(warnings)].join(" y ")}`, "error");
    if (lastError) toast(`${targets.length - done.length} no se pudieron guardar: ${lastError}`, "error");
    router.refresh();
  }

  const discard = (row: PendingRow) => hold(row, "discard");

  async function dismissFailure(f: FailureRow) {
    const { error } = await createClient().from("ingest_failures").delete().eq("id", f.id);
    if (error) return toast(error.message, "error");
    setFailures((current) => current.filter((x) => x.id !== f.id));
    router.refresh();
  }

  const payerName = (row: PendingRow) => (row.user_id === userId ? "Tú" : partnerName);

  return (
    <>
      {failures.length > 0 && (
        <section className="card pending-failures" aria-label="Pagos que no se pudieron leer">
          <h2>
            <TriangleAlert size={19} />{" "}
            {failures.length === 1 ? "Un pago no se pudo leer" : `${failures.length} pagos no se pudieron leer`}
          </h2>
          <p className="subtitle">
            Llegaron desde el atajo pero sin un importe válido. Añádelos a mano para no perderlos.
          </p>
          <ul className="failure-list">
            {failures.map((f) => (
              <li key={f.id}>
                <div>
                  <strong>{f.reason || "No se pudo leer"}</strong>
                  <span className="subtitle" style={{ display: "block", fontSize: 12 }}>
                    {when(f.created_at)}
                  </span>
                  {f.raw && <code className="failure-raw">{f.raw}</code>}
                </div>
                <div className="toolbar" style={{ justifyContent: "flex-end" }}>
                  <Link href="/transactions?new=expense" className="btn btn-soft">
                    Añadir a mano
                  </Link>
                  <button type="button" className="btn btn-ghost" onClick={() => dismissFailure(f)}>
                    <X size={16} /> Descartar
                  </button>
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}

      {!rows.length ? (
        <div className="card" style={{ textAlign: "center", padding: 32 }}>
          <CreditCard size={36} />
          <h2>No hay nada pendiente</h2>
          <p className="subtitle">
            Cuando pagues con Apple Pay, el gasto aparecerá aquí para confirmarlo. Si aún no lo has activado,
            configúralo en{" "}
            <a href="/settings" style={{ textDecoration: "underline" }}>
              Ajustes
            </a>
            .
          </p>
        </div>
      ) : (
        <>
          {rows.length > 1 && (
            <div className="pending-bar">
              <span className="subtitle">
                {ready.length > 0
                  ? `${ready.length} de ${rows.length} listos para confirmar (con categoría y sin posible duplicado).`
                  : "Elige categoría para poder confirmarlos de golpe."}
              </span>
              <button type="button" className="btn btn-primary" onClick={confirmAll} disabled={!ready.length || bulk}>
                {bulk ? <LoaderCircle size={16} className="spin" /> : <CheckCheck size={16} />}
                Confirmar {ready.length > 0 ? ready.length : ""} listos
              </button>
            </div>
          )}
          <div
            className="grid"
            style={{ gridTemplateColumns: "repeat(auto-fit,minmax(320px,1fr))", alignItems: "start" }}
          >
            {rows.map((row) => (
              <PendingItem
                key={row.id}
                row={row}
                edit={editOf(row)}
                payer={payerName(row)}
                categories={categories}
                busy={busyIds.has(row.id)}
                open={openId === row.id}
                onOpenChange={(o) => setOpenId(o ? row.id : null)}
                onChange={(patch) => change(row, patch)}
                onConfirm={() => confirmOne(row)}
                onDiscard={() => discard(row)}
              />
            ))}
          </div>
        </>
      )}
    </>
  );
}
