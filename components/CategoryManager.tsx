"use client";
import { useEffect, useRef, useState } from "react";
import { createClient } from "@/lib/supabase/client";
import type { Category, TransactionType } from "@/lib/types";
import { LoaderCircle, Pencil, Plus, Trash2, X } from "lucide-react";
import { trapFocus, useToast } from "./Toast";
const icons = ["🛒", "🍽️", "🏠", "🚗", "🎮", "🩺", "👕", "✈️", "🔁", "💼", "💰", "↩️", "✨", "📦"];
const DUPLICATE = "23505"; // Ya hay otra categoría con ese nombre y tipo.
const MISSING_FUNCTION = "PGRST202"; // Migración sin aplicar en Supabase.
const errorText = (error: { code?: string; message: string }) =>
  error.code === DUPLICATE ? "Ya tienes una categoría con ese nombre." : error.message;

function IconPicker({ labelId, value, onChange }: { labelId: string; value: string; onChange: (i: string) => void }) {
  // Una categoría restaurada o importada puede tener un icono que no está en la lista.
  const options = icons.includes(value) ? icons : [value, ...icons];
  return (
    <div className="chip-row" role="group" aria-labelledby={labelId}>
      {options.map((i) => (
        <button
          type="button"
          key={i}
          className={`chip ${value === i ? "active" : ""}`}
          aria-pressed={value === i}
          onClick={() => onChange(i)}
        >
          {i}
        </button>
      ))}
    </div>
  );
}

export default function CategoryManager({ householdId, initial }: { householdId: string; initial: Category[] }) {
  const { toast } = useToast();
  const [rows, setRows] = useState(initial);
  // Datos nuevos del servidor (tiempo real o tirar para recargar): sustituyen a los locales.
  useEffect(() => setRows(initial), [initial]);
  const [name, setName] = useState("");
  const [type, setType] = useState<TransactionType>("expense");
  const [icon, setIcon] = useState("📦");
  const [saving, setSaving] = useState(false);
  const [editing, setEditing] = useState<Category | null>(null);
  const [deleting, setDeleting] = useState<Category | null>(null);
  const [moveTo, setMoveTo] = useState("");
  const [working, setWorking] = useState(false);
  const modalRef = useRef<HTMLFormElement>(null);
  const modalOpen = editing !== null || deleting !== null;
  // Cerrar el modal con Escape.
  useEffect(() => {
    if (!modalOpen) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== "Escape") return;
      setEditing(null);
      setDeleting(null);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [modalOpen]);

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
      toast(errorText(error), "error");
      setSaving(false);
      return;
    }
    setRows([...rows, data]);
    setName("");
    setSaving(false);
  }
  async function saveEdit(e: React.FormEvent) {
    e.preventDefault();
    if (!editing) return;
    if (!editing.name.trim()) return toast("Ponle un nombre a la categoría.", "error");
    setWorking(true);
    const s = createClient();
    // El tipo no se cambia: sus movimientos ya son gastos o ingresos.
    const { data, error } = await s
      .from("categories")
      .update({ name: editing.name.trim(), icon: editing.icon })
      .eq("id", editing.id)
      .select()
      .single();
    if (error) toast(errorText(error), "error");
    else {
      setRows((prev) => prev.map((c) => (c.id === data.id ? data : c)));
      setEditing(null);
    }
    setWorking(false);
  }
  function askDelete(c: Category) {
    setMoveTo("");
    setDeleting(c);
  }
  async function remove(e: React.FormEvent) {
    e.preventDefault();
    if (!deleting) return;
    setWorking(true);
    const s = createClient();
    const target = rows.find((c) => c.id === moveTo);
    // Sin destino basta con borrar; para mover hace falta la función de Supabase.
    const { data, error } = target
      ? await s.rpc("delete_category", { p_category_id: deleting.id, p_move_to: target.id })
      : await s.from("categories").delete().eq("id", deleting.id);
    if (error) {
      toast(
        error.code === MISSING_FUNCTION
          ? "Para mover los movimientos falta aplicar la migración 2026-12-01-category-edit-move.sql en Supabase."
          : error.message,
        "error"
      );
    } else {
      setRows((prev) => prev.filter((x) => x.id !== deleting.id));
      setDeleting(null);
      if (target) {
        const moved = Number(data);
        toast(
          `Categoría eliminada. ${moved} movimiento${moved === 1 ? " pasado" : "s pasados"} a ${target.name}.`,
          "success"
        );
      }
    }
    setWorking(false);
  }
  const targets = deleting ? rows.filter((c) => c.type === deleting.type && c.id !== deleting.id) : [];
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
          <IconPicker labelId="categorymanager-icono" value={icon} onChange={setIcon} />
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
              <div className="toolbar" style={{ gap: 4, flexWrap: "nowrap" }}>
                <button
                  aria-label={`Editar categoría ${c.name}`}
                  type="button"
                  className="btn btn-ghost"
                  onClick={() => setEditing(c)}
                >
                  <Pencil size={16} />
                </button>
                <button
                  aria-label={`Eliminar categoría ${c.name}`}
                  type="button"
                  className="btn btn-ghost expense"
                  onClick={() => askDelete(c)}
                >
                  <Trash2 size={16} />
                </button>
              </div>
            </div>
          ))}
        </div>
      </div>
      {editing && (
        <div className="modal-backdrop">
          <form
            className="modal confirm-modal"
            ref={modalRef}
            onSubmit={saveEdit}
            onKeyDown={(e) => trapFocus(e, modalRef.current)}
            role="dialog"
            aria-modal="true"
            aria-labelledby="category-edit-title"
          >
            <div className="modal-head">
              <h2 id="category-edit-title">Editar categoría</h2>
              <button type="button" className="btn btn-ghost" aria-label="Cerrar" onClick={() => setEditing(null)}>
                <X />
              </button>
            </div>
            <div className="field">
              <label htmlFor="category-edit-name">Nombre de la categoría</label>
              <input
                id="category-edit-name"
                className="input"
                autoFocus
                value={editing.name}
                onChange={(e) => setEditing({ ...editing, name: e.target.value })}
                required
              />
            </div>
            <div className="field" style={{ marginTop: 12 }}>
              <label id="category-edit-icon">Icono</label>
              <IconPicker
                labelId="category-edit-icon"
                value={editing.icon}
                onChange={(i) => setEditing({ ...editing, icon: i })}
              />
            </div>
            <div className="toolbar" style={{ justifyContent: "flex-end", marginTop: 20 }}>
              <button type="button" className="btn btn-soft" onClick={() => setEditing(null)}>
                Cancelar
              </button>
              <button type="submit" className="btn btn-primary" disabled={working}>
                {working ? "Guardando…" : "Guardar"}
              </button>
            </div>
          </form>
        </div>
      )}
      {deleting && (
        <div className="modal-backdrop">
          <form
            className="modal confirm-modal"
            ref={modalRef}
            onSubmit={remove}
            onKeyDown={(e) => trapFocus(e, modalRef.current)}
            role="dialog"
            aria-modal="true"
            aria-labelledby="category-delete-title"
          >
            <div className="modal-head">
              <h2 id="category-delete-title">¿Eliminar {deleting.name}?</h2>
              <button type="button" className="btn btn-ghost" aria-label="Cerrar" onClick={() => setDeleting(null)}>
                <X />
              </button>
            </div>
            <div className="field">
              <label htmlFor="category-delete-target">Pasar sus movimientos a</label>
              <select
                id="category-delete-target"
                className="select"
                autoFocus
                value={moveTo}
                onChange={(e) => setMoveTo(e.target.value)}
              >
                <option value="">Dejarlos sin categoría</option>
                {targets.map((c) => (
                  <option value={c.id} key={c.id}>
                    {c.icon} {c.name}
                  </option>
                ))}
              </select>
            </div>
            <p className="subtitle" style={{ marginTop: 12 }}>
              {moveTo
                ? "También pasarán sus recurrentes y reglas de comercios. Sus presupuestos se borrarán."
                : "Sus movimientos y recurrentes se conservan sin categoría. Se borrarán sus presupuestos y las reglas de comercios que la usen."}
            </p>
            <div className="toolbar" style={{ justifyContent: "flex-end", marginTop: 20 }}>
              <button type="button" className="btn btn-soft" onClick={() => setDeleting(null)}>
                Cancelar
              </button>
              <button type="submit" className="btn btn-danger" disabled={working}>
                {working && <LoaderCircle size={16} className="spin" />}
                Eliminar
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
