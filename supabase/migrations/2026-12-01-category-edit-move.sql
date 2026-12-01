-- OurMoney · Editar categorías y mover sus movimientos al borrarlas
-- Ejecutar completo en Supabase > SQL Editor. Es idempotente.
--
-- * delete_category: borra una categoría y, si se indica otra del mismo tipo, le
--   pasa antes sus movimientos, recurrentes y reglas de comercios. Va en una
--   función porque RLS no deja modificar desde la app los movimientos que apuntó
--   otra persona sin cambiar quién los apuntó. Los presupuestos se borran.
-- * Los movimientos sin concepto propio se llaman como su categoría: al
--   renombrarla o moverlos, ese nombre se actualiza.

create or replace function public.delete_category(p_category_id uuid, p_move_to uuid default null)
returns integer language plpgsql security definer set search_path=public as $$
declare src categories%rowtype; dst categories%rowtype; moved integer:=0;
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 select * into src from categories where id=p_category_id for update;
 if not found then raise exception 'Esta categoría ya no existe'; end if;
 if not is_household_member(src.household_id) then raise exception 'Sin permiso'; end if;
 if p_move_to is not null then
   select * into dst from categories
     where id=p_move_to and id<>src.id and household_id=src.household_id and type=src.type for update;
   if not found then raise exception 'Categoría de destino no válida'; end if;
   update transactions set category_id=dst.id, concept=case when concept=src.name then dst.name else concept end
     where category_id=src.id and household_id=src.household_id;
   get diagnostics moved=row_count;
   update recurring_transactions set category_id=dst.id, concept=case when concept=src.name then dst.name else concept end
     where category_id=src.id and household_id=src.household_id;
   update merchant_category_rules set category_id=dst.id
     where category_id=src.id and household_id=src.household_id;
 end if;
 delete from categories where id=src.id;
 return moved;
end $$;
revoke all on function public.delete_category(uuid,uuid) from public, anon;
grant execute on function public.delete_category(uuid,uuid) to authenticated;

create or replace function public.sync_concept_on_category_rename() returns trigger
language plpgsql security definer set search_path=public as $$
begin
 update transactions set concept=new.name
   where category_id=new.id and household_id=new.household_id and concept=old.name;
 update recurring_transactions set concept=new.name
   where category_id=new.id and household_id=new.household_id and concept=old.name;
 return null;
end $$;

drop trigger if exists category_rename_concept on public.categories;
create trigger category_rename_concept after update of name on public.categories
  for each row when (old.name is distinct from new.name)
  execute function public.sync_concept_on_category_rename();
