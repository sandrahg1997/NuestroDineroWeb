import AppShell from "@/components/AppShell";
import PageHeader from "@/components/PageHeader";
import PeriodManager from "@/components/PeriodManager";
import { failIf, getSessionContext } from "@/lib/data";
import { fetchAll } from "@/lib/fetch-all";
import { redirect } from "next/navigation";

export default async function Page() {
  const { supabase, user, householdId, households, activePeriod, hideAmounts } = await getSessionContext();
  if (!user) redirect("/login");
  if (!householdId) redirect("/settings");

  const [{ data: periods, error: periodsError }, { data: tx, error: txError }] = await Promise.all([
    supabase.from("periods").select("*").eq("household_id", householdId).order("start_date", { ascending: false }),
    fetchAll((from, to) =>
      supabase
        .from("transactions")
        .select("type,amount,date")
        .eq("household_id", householdId)
        .order("id")
        .range(from, to)
    ),
  ]);

  failIf(periodsError, txError);
  const rows = periods ?? [];
  const transactions = tx ?? [];
  const withSummary = rows.map((p) => {
    const inRange = transactions.filter((t) => t.date >= p.start_date && t.date <= p.end_date);
    const expense = inRange.filter((t) => t.type === "expense").reduce((total, t) => total + Number(t.amount), 0);
    const income = inRange.filter((t) => t.type === "income").reduce((total, t) => total + Number(t.amount), 0);
    return { ...p, expense, income };
  });

  return (
    <AppShell households={households} hideAmounts={hideAmounts}>
      <PageHeader title="Periodos" subtitle="Crea, edita y consulta el histórico de periodos de vuestro espacio." />
      <PeriodManager householdId={householdId} initial={withSummary} activePeriodId={activePeriod?.id ?? null} />
    </AppShell>
  );
}
