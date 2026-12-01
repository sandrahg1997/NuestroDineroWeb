"use client";
import { useEffect, useState } from "react";
import { createClient } from "@/lib/supabase/client";
import type { Category, TransactionType } from "@/lib/types";
import { LoaderCircle, Plus, Trash2 } from "lucide-react";
import { useToast } from "./Toast";
const icons = ["🛒", "🍽️", "🏠", "🚗", "🎮", "🩺", "👕", "✈️", "🔁", "💼", "💰", "↩️", "✨", "📦"];
export default function CategoryManager({ householdId, initial }: { householdId: string; initial: Category[] }) {
  const { toast, confirm } = useToast();
  const [rows, setRows] = useState(initial);
  // Datos nuevos del servidor (tiempo real o tirar para recargar): sustituyen a los locales.
  useEffect(() => setRows(initial), [initial]);
  const [name, setName] = useState("");
  const [type, setType] = useState<TransactionType>("expense");
  const [icon, setIcon] = useState("📦");
  const [saving, setSaving] = useState(false);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  async function add(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    const s = createClient();
    const { data, error } = await s
      .from("categories")
      .insert({ household_id: householdId, name: name.trim(), type, icon, is_default: false })
      .select()
      .single();
    if (error) {
      toast(error.message, "error");
      setSaving(false);
      return;
    }
    setRows([...rows, data]);
    setName("");
    setSaving(false);
  }
  async function remove(c: Category) {
    if (
      !(await confirm(
        `¿Eliminar ${c.name}? Sus movimientos y recurrentes se conservan, pero quedarán sin categoría. También se borrarán sus presupuestos y las reglas de comercios que la usen, y los retos ligados a ella dejarán de filtrar por categoría.`,
        { confirmLabel: "Eliminar", danger: true }
      ))
    )
      return;
    setDeletingId(c.id);
    const s = createClient();
    const { error } = await s.from("categories").delete().eq("id", c.id);
    if (error) toast(error.message, "error");
    else setRows(rows.filter((x) => x.id !== c.id));
    setDeletingId(null);
  }
  return (
    <div className="category-page-grid">
      <form className="card" onSubmit={add}>
        <h2>Nueva categoría</h2>
        <div className="field">
          <label htmlFor="categorymanager-nombre">Nombre</label>
          <input
            id="categorymanager-nombre"
            className="input"
            value={name}
            onChange={(e) => setName(e.target.value)}
            required
          />
        </div>
        <div className="field" style={{ marginTop: 12 }}>
          <label htmlFor="categorymanager-tipo">Tipo</label>
          <select
            id="categorymanager-tipo"
            className="select"
            value={type}
            onChange={(e) => setType(e.target.value as TransactionType)}
          >
            <option value="expense">Gasto</option>
            <option value="income">Ingreso</option>
          </select>
        </div>
        <div className="field" style={{ marginTop: 12 }}>
          <label id="categorymanager-icono">Icono</label>
          <div className="chip-row" role="group" aria-labelledby="categorymanager-icono">
            {icons.map((i) => (
              <button
                type="button"
                key={i}
                className={`chip ${icon === i ? "active" : ""}`}
                aria-pressed={icon === i}
                onClick={() => setIcon(i)}
              >
                {i}
              </button>
            ))}
          </div>
        </div>
        <button type="submit" className="btn btn-primary" style={{ marginTop: 18 }} disabled={saving}>
          <Plus size={16} />
          {saving ? "Creando…" : "Crear"}
        </button>
      </form>
      <div className="card">
        <h2>Tus categorías</h2>
        <div className="grid">
          {rows.map((c) => (
            <div
              key={c.id}
              style={{
                display: "flex",
                justifyContent: "space-between",
                alignItems: "center",
                borderBottom: "1px solid var(--line)",
                padding: "11px 0",
              }}
            >
              <div>
                <strong>
                  {c.icon} {c.name}
                </strong>
                <div className="subtitle">
                  {c.type === "expense" ? "Gasto" : "Ingreso"}
                  {c.is_default ? " · Inicial" : " · Personalizada"}
                </div>
              </div>
              <button
                aria-label={`Eliminar categoría ${c.name}`}
                type="button"
                className="btn btn-ghost expense"
                onClick={() => remove(c)}
                disabled={deletingId === c.id}
              >
                {deletingId === c.id ? <LoaderCircle size={16} className="spin" /> : <Trash2 size={16} />}
              </button>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
