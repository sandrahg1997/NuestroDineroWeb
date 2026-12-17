-- Confirmar un pendiente con nota, en una sola operación.
-- p_note es opcional: si no se envía (versión antigua de la app) la nota queda
-- como «Apple Pay»; si se envía, «Apple Pay · <nota>».
-- Se borra la firma antigua para que no haya dos funciones con el mismo nombre
-- y la llamada de 6 parámetros siga funcionando sin ambigüedad.
drop function if exists public.confirm_pending_transaction(uuid,text,text,numeric,date,uuid);

create or replace function public.confirm_pending_transaction(
  p_id uuid, p_concept text, p_merchant text, p_amount numeric, p_date date, p_category_id uuid,
  p_note text default null
) returns uuid language plpgsql security definer set search_path=public as $$
declare pt pending_transactions%rowtype; new_id uuid;
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 select * into pt from pending_transactions where id=p_id for update;
 if not found then raise exception 'Este pendiente ya no existe'; end if;
 if not is_household_member(pt.household_id) then raise exception 'Sin permiso'; end if;
 if p_amount is null or p_amount<=0 then raise exception 'Importe no válido'; end if;
 if p_category_id is not null and not exists(
   select 1 from categories where id=p_category_id and household_id=pt.household_id and type=pt.type
 ) then raise exception 'Categoría no válida'; end if;
 insert into transactions(household_id,user_id,concept,merchant,amount,date,category_id,type,note)
 values(pt.household_id, coalesce(pt.user_id, auth.uid()),
   coalesce(nullif(trim(p_concept),''), nullif(trim(p_merchant),''), 'Compra'),
   coalesce(trim(p_merchant),''), p_amount, p_date, p_category_id, pt.type,
   case when nullif(trim(coalesce(p_note,'')),'') is null then 'Apple Pay'
        else 'Apple Pay · ' || left(trim(p_note), 500) end)
 returning id into new_id;
 delete from pending_transactions where id=p_id;
 return new_id;
end $$;
grant execute on function public.confirm_pending_transaction(uuid,text,text,numeric,date,uuid,text) to authenticated;
