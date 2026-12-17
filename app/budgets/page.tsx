import AppShell from "@/components/AppShell";
import PageHeader from "@/components/PageHeader";
import BudgetManager from "@/components/BudgetManager";
import { failIf, getSessionContext } from "@/lib/data";
import { redirect } from "next/navigation";

export default async function Page() {
  const { supabase, user, householdId, households, activePeriod, hideAmounts } = await getSessionContext();
  if (!user) redirect("/login");
  if (!householdId) redirect("/settings");
  if (!activePeriod) redirect("/periods");

  const [{ data: b, error: bError }, { data: c, error: cError }, { data: t, error: tError }] = await Promise.all([
    supabase
      .from("budgets")
      .select("*,category:categories(*)")
      .eq("household_id", householdId)
      .eq("period_id", activePeriod.id),
    supabase.from("categories").select("*").eq("household_id", householdId),
    supabase
      .from("transactions")
      .select("category_id,amount")
      .eq("household_id", householdId)
      .eq("type", "expense")
      .gte("date", activePeriod.start_date)
      .lte("date", activePeriod.end_date),
  ]);

  failIf(bError, cError, tError);

  const spending: Record<string, number> = {};
  for (const x of t ?? [])
    if (x.category_id) spending[x.category_id] = (spending[x.category_id] ?? 0) + Number(x.amount);

  return (
    <AppShell households={households} hideAmounts={hideAmounts}>
      <PageHeader
        title="Presupuestos"
        subtitle={`Control del periodo, general y por categoría · ${activePeriod.name}`}
      />
      <BudgetManager
        householdId={householdId}
        periodId={activePeriod.id}
        periodLabel={activePeriod.name}
        initial={b ?? []}
        categories={c ?? []}
        spending={spending}
      />
    </AppShell>
  );
}
