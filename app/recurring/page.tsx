import AppShell from "@/components/AppShell";
import PageHeader from "@/components/PageHeader";
import RecurringManager from "@/components/RecurringManager";
import { failIf, getSessionContext } from "@/lib/data";
import { redirect } from "next/navigation";
export default async function Page() {
  const { supabase, user, householdId, households, hideAmounts } = await getSessionContext();
  if (!user) redirect("/login");
  if (!householdId) redirect("/settings");
  const [{ data: r, error: rError }, { data: c, error: cError }] = await Promise.all([
    supabase
      .from("recurring_transactions")
      .select("*,category:categories(*)")
      .eq("household_id", householdId)
      .order("next_date"),
    supabase.from("categories").select("*").eq("household_id", householdId).order("name"),
  ]);
  failIf(rError, cError);
  return (
    <AppShell households={households} hideAmounts={hideAmounts}>
      <PageHeader
        title="Movimientos recurrentes"
        subtitle="Hipoteca, nómina, suscripciones y otros movimientos automáticos."
      />
      <RecurringManager householdId={householdId} initial={r ?? []} categories={c ?? []} />
    </AppShell>
  );
}
