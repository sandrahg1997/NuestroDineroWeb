"use client";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { Percent } from "lucide-react";
import { createClient } from "@/lib/supabase/client";
import type { InvestmentSettings } from "@/lib/interest";
import type { Category } from "@/lib/types";
import { INVESTMENT_CHANGED } from "@/lib/utils";
import { useToast } from "./Toast";

const text = (value: number | string | undefined, fallback: string) =>
  value === undefined ? fallback : String(Number(value)).replace(".", ",");
const percent = (value: string) => {
  const n = Number(value.trim().replace(",", "."));
  return value.trim() && Number.isFinite(n) && n >= 0 && n <= 100 ? n : null;
};

// Ajustes › ¿Es cuenta remunerada? La configuración es del espacio, no de cada persona.
export default function InvestmentSettingsCard({
  householdId,
  initial,
  categories,
  unavailable = false,
}: {
  householdId: string;
  initial: InvestmentSettings | null;
  /** Solo categorías de ingreso. */
  categories: Category[];
  unavailable?: boolean;
}) {
  const { toast } = useToast();
  const router = useRouter();
  const [form, setForm] = useState({
    is_investment: initial?.is_investment ?? false,
    payment_day: initial?.payment_day ?? 1,
    rate_type: initial?.rate_type ?? ("tin" as const),
    rate: text(initial?.rate, ""),
    retention: text(initial?.retention, "19"),
    category_id: initial?.category_id ?? "",
  });
  const [saving, setSaving] = useState(false);

  async function save(next: typeof form) {
    const rate = percent(next.rate);
    const retention = percent(next.retention);
    if (next.is_investment) {
      if (!rate) return toast("Escribe el porcentaje de interés anual, mayor que 0.", "error");
      if (retention === null) return toast("La retención debe estar entre 0 y 100.", "error");
    }
    setSaving(true);
    const { error } = await createClient()
      .from("investment_settings")
      .upsert(
        {
          household_id: householdId,
          is_investment: next.is_investment,
          payment_day: next.payment_day,
          rate_type: next.rate_type,
          rate: rate ?? 0,
          retention: retention ?? 19,
          category_id: categories.some((c) => c.id === next.category_id) ? next.category_id : null,
          updated_at: new Date().toISOString(),
        },
        { onConflict: "household_id" }
      );
    setSaving(false);
    if (error) return toast(error.message, "error");
    toast(next.is_investment ? "Cuenta remunerada guardada" : "Cuenta remunerada desactivada", "success");
    // El menú se entera sin esperar a cambiar de pantalla.
    window.dispatchEvent(new Event(INVESTMENT_CHANGED));
    router.refresh();
  }

  function toggle(checked: boolean) {
    const next = { ...form, is_investment: checked };
    setForm(next);
    // Al desactivar se guarda al momento; al activar, cuando se rellenen los datos.
    if (!checked && initial?.is_investment) save(next);
  }

  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault();
        save(form);
      }}
    >
      <h2>
        <Percent size={20} /> ¿Es cuenta remunerada?
      </h2>
      {unavailable ? (
        <p className="subtitle">
          Falta aplicar la migración <code>2026-12-01-investment-account.sql</code> en Supabase (SQL Editor).
        </p>
      ) : (
        <>
          <p className="subtitle">
            Calcula cada día el interés que genera el dinero de este espacio y te prepara un borrador en cada pago.
          </p>
          <label className="notify-option">
            <input
              type="checkbox"
              checked={form.is_investment}
              disabled={saving}
              onChange={(e) => toggle(e.target.checked)}
            />
            <span>
              <strong>Sí, esta cuenta genera intereses</strong>
              <small>Al añadir movimientos saldrá «Ingreso» marcado y verás «Remuneración» en el menú.</small>
            </span>
          </label>
          {form.is_investment && (
            <>
              <div className="form-grid" style={{ marginTop: 12 }}>
                <div className="field">
                  <label htmlFor="investment-day">Día de pago</label>
                  <select
                    id="investment-day"
                    className="select"
                    value={form.payment_day}
                    onChange={(e) => setForm({ ...form, payment_day: Number(e.target.value) })}
                  >
                    {Array.from({ length: 31 }, (_, i) => i + 1).map((d) => (
                      <option value={d} key={d}>
                        {d}
                      </option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label htmlFor="investment-type">Tipo de interés</label>
                  <select
                    id="investment-type"
                    className="select"
                    value={form.rate_type}
                    onChange={(e) => setForm({ ...form, rate_type: e.target.value as "tin" | "tae" })}
                  >
                    <option value="tin">TIN</option>
                    <option value="tae">TAE</option>
                  </select>
                </div>
                <div className="field">
                  <label htmlFor="investment-rate">{form.rate_type.toUpperCase()} anual (%)</label>
                  <input
                    id="investment-rate"
                    className="input"
                    inputMode="decimal"
                    placeholder="2,25"
                    value={form.rate}
                    onChange={(e) => setForm({ ...form, rate: e.target.value })}
                  />
                </div>
                <div className="field">
                  <label htmlFor="investment-retention">Retención (%)</label>
                  <input
                    id="investment-retention"
                    className="input"
                    inputMode="decimal"
                    value={form.retention}
                    onChange={(e) => setForm({ ...form, retention: e.target.value })}
                  />
                </div>
                <div className="field" style={{ gridColumn: "1 / -1" }}>
                  <label htmlFor="investment-category">Categoría del ingreso</label>
                  <select
                    id="investment-category"
                    className="select"
                    value={form.category_id}
                    onChange={(e) => setForm({ ...form, category_id: e.target.value })}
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
              <p className="subtitle" style={{ marginTop: 10 }}>
                El interés se calcula desde el primer movimiento. Si cambias el porcentaje, se recalcula también el
                pasado.
              </p>
              <button type="submit" className="btn btn-primary" style={{ marginTop: 6 }} disabled={saving}>
                {saving ? "Guardando…" : "Guardar"}
              </button>
            </>
          )}
        </>
      )}
    </form>
  );
}
