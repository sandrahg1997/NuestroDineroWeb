import AppShell from "@/components/AppShell";
import PageHeader from "@/components/PageHeader";
import ScanReceipt from "@/components/ScanReceipt";
import { failIf, getSessionContext } from "@/lib/data";
import { redirect } from "next/navigation";
export default async function Page() {
  const { supabase, user, householdId, households, hideAmounts } = await getSessionContext();
  if (!user) redirect("/login");
  if (!householdId) redirect("/settings");
  const [{ data, error }, { data: rules }] = await Promise.all([
    supabase.from("categories").select("*").eq("household_id", householdId),
    supabase.from("merchant_category_rules").select("merchant_pattern,category_id").eq("household_id", householdId),
  ]);
  failIf(error);
  return (
    <AppShell households={households} hideAmounts={hideAmounts}>
      <PageHeader title="Escanear ticket" subtitle="OCR en el navegador, con revisión manual antes de guardar." />
      <ScanReceipt householdId={householdId} userId={user.id} categories={data ?? []} rules={rules ?? []} />
    </AppShell>
  );
}
