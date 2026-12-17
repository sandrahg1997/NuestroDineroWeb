import { createClient } from "@/lib/supabase/server";
import { createAdminClient } from "@/lib/supabase/admin";
import { NextResponse } from "next/server";

export async function POST() {
  const supabase = await createClient();
  const {
    data: { user },
  } = await supabase.auth.getUser();
  if (!user) return NextResponse.json({ error: "No autenticado" }, { status: 401 });

  const admin = createAdminClient();

  // Antes de borrar al usuario, si es dueño de algún hogar compartido con más
  // gente, se cede la propiedad para que esa otra persona no pierda su hogar. Si la
  // cesión falla se corta aquí: seguir borraría el hogar entero (owner_id es en
  // cascada) junto con los datos de la otra persona.
  const { data: ownedHouseholds, error: ownedError } = await supabase
    .from("households")
    .select("id")
    .eq("owner_id", user.id);
  if (ownedError) return NextResponse.json({ error: ownedError.message }, { status: 500 });
  for (const household of ownedHouseholds ?? []) {
    const { data: otherMember } = await supabase
      .from("household_members")
      .select("user_id")
      .eq("household_id", household.id)
      .neq("user_id", user.id)
      .order("created_at", { ascending: true })
      .limit(1)
      .maybeSingle();
    if (!otherMember) continue;
    const { error: transferError } = await supabase
      .from("households")
      .update({ owner_id: otherMember.user_id })
      .eq("id", household.id);
    // Quien hereda también pasa a ser «owner» en la membresía (si no, nadie podría
    // eliminar el espacio ni gestionarlo). Esa tabla solo se modifica con la service_role.
    const { error: roleError } = transferError
      ? { error: null }
      : await admin
          .from("household_members")
          .update({ role: "owner" })
          .eq("household_id", household.id)
          .eq("user_id", otherMember.user_id);
    if (transferError || roleError)
      return NextResponse.json(
        { error: `No se pudo ceder el espacio a la otra persona: ${(transferError ?? roleError)!.message}` },
        { status: 500 }
      );
  }

  const { error } = await admin.auth.admin.deleteUser(user.id);
  if (error) return NextResponse.json({ error: error.message }, { status: 500 });

  await supabase.auth.signOut();
  return NextResponse.json({ ok: true });
}
