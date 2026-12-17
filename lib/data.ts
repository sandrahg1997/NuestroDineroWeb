import { createClient } from "@/lib/supabase/server";
import type { Period } from "@/lib/types";

// Forma del JSON que devuelve el RPC get_session_bootstrap.
type SessionBootstrap = { households?: HouseholdOption[]; hide_amounts?: boolean; active_period?: Period | null };

export type HouseholdOption = {
  household_id: string;
  name: string;
  member_count: number;
  is_active: boolean;
  partner_email: string | null;
};

const EMPTY = {
  householdId: null,
  households: [] as HouseholdOption[],
  activePeriod: null as Period | null,
  hideAmounts: false,
};

export async function getSessionContext() {
  const supabase = await createClient();
  // Usuario y bootstrap (hogares + preferencias + periodo activo) en paralelo:
  // el RPC ya se autentica con el JWT y sin sesión devuelve vacío.
  const [
    {
      data: { user },
    },
    { data: boot, error },
  ] = await Promise.all([supabase.auth.getUser(), supabase.rpc("get_session_bootstrap")]);
  if (!user) return { supabase, user: null, ...EMPTY };

  let households: HouseholdOption[] = [];
  let hideAmounts = false;
  let activePeriod: Period | null = null;

  if (!error && boot) {
    const b = boot as SessionBootstrap;
    households = b.households ?? [];
    hideAmounts = Boolean(b.hide_amounts);
    activePeriod = b.active_period ?? null;
  } else {
    // Fallback si la BD aún no tiene la función get_session_bootstrap.
    const [{ data: householdsData }, { data: prefs }] = await Promise.all([
      supabase.rpc("get_my_households"),
      supabase.from("user_preferences").select("hide_amounts").eq("user_id", user.id).maybeSingle(),
    ]);
    households = (householdsData ?? []) as HouseholdOption[];
    hideAmounts = prefs?.hide_amounts ?? false;
    const activeId = households.find((h) => h.is_active)?.household_id ?? households[0]?.household_id ?? null;
    if (activeId) {
      const { data: householdRow } = await supabase
        .from("households")
        .select(
          "active_period:periods!households_active_period_id_fkey(id,household_id,name,start_date,end_date,created_at)"
        )
        .eq("id", activeId)
        .maybeSingle();
      activePeriod = (householdRow?.active_period as unknown as Period | null) ?? null;
    }
  }

  const active = households.find((h) => h.is_active) ?? households[0] ?? null;
  const householdId = active?.household_id ?? null;

  if (householdId) {
    // Materializa los recurrentes vencidos al abrir la app. La función SQL se
    // autolimita (una vez cada 15 min por hogar), así que aquí es un no-op barato
    // la mayoría de las veces.
    try {
      await supabase.rpc("process_due_recurring", { p_household_id: householdId });
    } catch {
      // no bloquear el render si el RPC falla
    }
  }

  return { supabase, user, householdId, households, activePeriod, hideAmounts };
}

// Si una consulta esencial falla, se corta con un error (la pantalla de «Reintentar»)
// en vez de pintar la página vacía: unas categorías o movimientos que «desaparecen»
// por un fallo de red parecen datos perdidos y llevan a duplicar cosas.
export function failIf(...errors: ({ message: string } | null | undefined)[]) {
  const error = errors.find(Boolean);
  if (error) throw new Error(`No se pudieron cargar los datos: ${error.message}`);
}
