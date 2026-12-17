import AppShell from "@/components/AppShell";
import PageHeader from "@/components/PageHeader";
import TransactionManager from "@/components/TransactionManager";
import { failIf, getSessionContext } from "@/lib/data";
import { fetchAll } from "@/lib/fetch-all";
import { TRANSACTION_LIST_FIELDS } from "@/lib/utils";
import { redirect } from "next/navigation";
export default async function TransactionsPage() {
  const { supabase, user, householdId, households, hideAmounts } = await getSessionContext();
  if (!user) redirect("/login");
  if (!householdId) redirect("/settings");
  const [
    { data: transactions, error: txError },
    { data: categories, error: categoriesError },
    { data: rules },
    { data: periods, error: periodsError },
    { data: investment },
  ] = await Promise.all([
    fetchAll((from, to) =>
      supabase
        .from("transactions")
        .select(TRANSACTION_LIST_FIELDS)
        .eq("household_id", householdId)
        .order("date", { ascending: false })
        .order("created_at", { ascending: false })
        .order("id")
        .range(from, to)
    ),
    supabase.from("categories").select("*").eq("household_id", householdId).order("name"),
    supabase.from("merchant_category_rules").select("merchant_pattern,category_id").eq("household_id", householdId),
    supabase
      .from("periods")
      .select("id,name,start_date,end_date")
      .eq("household_id", householdId)
      .order("start_date", { ascending: false }),
    // Si la migración de cuenta remunerada no está aplicada, viene vacío.
    supabase.from("investment_settings").select("is_investment").eq("household_id", householdId).maybeSingle(),
  ]);
  failIf(txError, categoriesError, periodsError);
  return (
    <AppShell households={households} hideAmounts={hideAmounts}>
      <PageHeader title="Movimientos" subtitle="Busca, filtra, edita y elimina gastos e ingresos." />
      <TransactionManager
        householdId={householdId}
        userId={user.id}
        initial={transactions ?? []}
        initialCategories={categories ?? []}
        rules={rules ?? []}
        periods={periods ?? []}
        investment={Boolean(investment?.is_investment)}
      />
    </AppShell>
  );
}
