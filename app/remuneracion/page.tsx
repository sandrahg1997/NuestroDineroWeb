import AppShell from "@/components/AppShell";
import InterestManager from "@/components/InterestManager";
import PageHeader from "@/components/PageHeader";
import { getSessionContext } from "@/lib/data";
import { fetchAll } from "@/lib/fetch-all";
import type { InterestMovement, InterestPayment } from "@/lib/interest";
import { todayInSpain } from "@/lib/push";
import Link from "next/link";
import { redirect } from "next/navigation";

export default async function Page() {
  const { supabase, user, householdId, households, hideAmounts } = await getSessionContext();
  if (!user) redirect("/login");
  if (!householdId) redirect("/settings");
  const { data: settings, error } = await supabase
    .from("investment_settings")
    .select("*")
    .eq("household_id", householdId)
    .maybeSingle();

  const shell = (children: React.ReactNode) => (
    <AppShell households={households} hideAmounts={hideAmounts}>
      <PageHeader title="Remuneración" subtitle="Lo que genera cada día el dinero de esta cuenta." />
      {children}
    </AppShell>
  );

  if (error || !settings?.is_investment)
    return shell(
      <div className="card">
        <h2>{error ? "Aún no está activado" : "Esta cuenta no es remunerada"}</h2>
        <p className="subtitle">
          {error ? (
            <>
              Falta aplicar la migración <code>2026-12-01-investment-account.sql</code> en Supabase (SQL Editor). Si ya
              está aplicada, recarga la página.
            </>
          ) : (
            "Actívalo en Ajustes, en «¿Es cuenta remunerada?», para ver aquí los intereses de este espacio."
          )}
        </p>
        <Link href="/settings" className="btn btn-primary">
          Ir a Ajustes
        </Link>
      </div>
    );

  const [movements, payments, categories] = await Promise.all([
    fetchAll((from, to) =>
      supabase
        .from("transactions")
        .select("id,date,type,amount")
        .eq("household_id", householdId)
        .order("date")
        .order("id")
        .range(from, to)
    ),
    supabase.from("interest_payments").select("*").eq("household_id", householdId).order("month"),
    supabase.from("categories").select("*").eq("household_id", householdId).eq("type", "income").order("name"),
  ]);
  // Con datos a medias el cálculo saldría mal: mejor no enseñar nada.
  const failed = movements.error ?? payments.error;
  if (failed) throw new Error(failed.message);

  return shell(
    <InterestManager
      householdId={householdId}
      settings={settings}
      movements={(movements.data ?? []) as InterestMovement[]}
      payments={(payments.data ?? []) as InterestPayment[]}
      categories={categories.data ?? []}
      today={todayInSpain()}
    />
  );
}
