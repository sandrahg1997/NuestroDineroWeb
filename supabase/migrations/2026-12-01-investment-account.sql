-- OurMoney · Cuenta remunerada
-- Ejecutar completo en Supabase > SQL Editor, DESPUÉS de
-- 2026-12-01-category-edit-move.sql. Es idempotente.
--
-- * investment_settings: configuración de cada espacio (una fila como mucho).
-- * La tabla diaria y los borradores NO se guardan: la app los calcula a partir de
--   los movimientos cada vez que se abre. interest_payments solo guarda los pagos
--   ya resueltos (aceptados o descartados), uno por espacio y mes.
-- * accept_interest_payment: crea el ingreso y marca el mes en la misma
--   transacción, así que dos personas a la vez no lo duplican.

create table if not exists public.investment_settings (
  household_id uuid primary key references public.households(id) on delete cascade,
  is_investment boolean not null default false,
  payment_day smallint not null default 1 check(payment_day between 1 and 31),
  rate_type text not null default 'tin' check(rate_type in ('tin','tae')),
  rate numeric(7,4) not null default 0 check(rate>=0 and rate<=100),
  retention numeric(5,2) not null default 19 check(retention>=0 and retention<=100),
  category_id uuid references public.categories(id) on delete set null,
  updated_at timestamptz not null default now()
);

create table if not exists public.interest_payments (
  id uuid primary key default gen_random_uuid(),
  household_id uuid not null references public.households(id) on delete cascade,
  month date not null check(extract(day from month)=1),
  status text not null check(status in ('accepted','discarded')),
  period_start date not null,
  period_end date not null,
  estimated_amount numeric(12,2) not null default 0,
  -- Si se borra el ingreso, el mes vuelve a quedar pendiente.
  transaction_id uuid references public.transactions(id) on delete set null,
  created_by uuid references auth.users(id) on delete set null,
  created_at timestamptz not null default now(),
  unique(household_id,month),
  check(period_end>=period_start)
);
create index if not exists interest_payments_transaction on public.interest_payments(transaction_id);

alter table public.investment_settings enable row level security;
alter table public.interest_payments enable row level security;
drop policy if exists "household investment settings" on public.investment_settings;
create policy "household investment settings" on public.investment_settings for all
  using(public.is_household_member(household_id))
  with check(
    public.is_household_member(household_id)
    and (category_id is null or exists(
      select 1 from public.categories c
      where c.id=category_id and c.household_id=investment_settings.household_id and c.type='income'
    ))
  );
drop policy if exists "household interest payments" on public.interest_payments;
create policy "household interest payments" on public.interest_payments for all
  using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));

create or replace function public.accept_interest_payment(
  p_household_id uuid, p_month date, p_period_start date, p_period_end date, p_estimated numeric,
  p_amount numeric, p_date date, p_category_id uuid, p_concept text
) returns uuid language plpgsql security definer set search_path=public as $$
declare pay interest_payments%rowtype; new_id uuid;
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 if not is_household_member(p_household_id) then raise exception 'Sin permiso'; end if;
 if not exists(select 1 from investment_settings where household_id=p_household_id and is_investment) then
   raise exception 'La cuenta remunerada no está activada';
 end if;
 if p_amount is null or p_amount<=0 then raise exception 'Importe no válido'; end if;
 if p_date is null then raise exception 'Fecha no válida'; end if;
 if p_category_id is not null and not exists(
   select 1 from categories where id=p_category_id and household_id=p_household_id and type='income'
 ) then raise exception 'Categoría no válida'; end if;
 -- Reserva (o bloquea) la fila del mes: una segunda petición espera aquí.
 insert into interest_payments(household_id,month,status,period_start,period_end,estimated_amount)
   values(p_household_id,p_month,'accepted',p_period_start,p_period_end,p_estimated)
   on conflict(household_id,month) do update set household_id=excluded.household_id
   returning * into pay;
 if pay.status='accepted' and pay.transaction_id is not null then
   raise exception 'Este pago ya está aceptado';
 end if;
 insert into transactions(household_id,user_id,concept,amount,date,category_id,type)
   values(p_household_id,auth.uid(),coalesce(nullif(trim(p_concept),''),'Remuneración'),p_amount,p_date,p_category_id,'income')
   returning id into new_id;
 update interest_payments set status='accepted', period_start=p_period_start, period_end=p_period_end,
   estimated_amount=p_estimated, transaction_id=new_id, created_by=auth.uid()
   where id=pay.id;
 return new_id;
end $$;
revoke all on function public.accept_interest_payment(uuid,date,date,date,numeric,numeric,date,uuid,text) from public, anon;
grant execute on function public.accept_interest_payment(uuid,date,date,date,numeric,numeric,date,uuid,text) to authenticated;

-- Al mover los movimientos de una categoría, la configuración la sigue.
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
   update investment_settings set category_id=dst.id
     where category_id=src.id and household_id=src.household_id;
 end if;
 delete from categories where id=src.id;
 return moved;
end $$;

-- Tiempo real (solo si ya existe la función de 2026-10-30-realtime.sql).
do $$
begin
  if exists (
    select 1 from pg_proc p join pg_namespace n on n.oid = p.pronamespace
    where n.nspname = 'public' and p.proname = 'broadcast_household_change'
  ) then
    drop trigger if exists broadcast_change on public.investment_settings;
    create trigger broadcast_change after insert or update or delete on public.investment_settings
      for each row execute function public.broadcast_household_change();
    drop trigger if exists broadcast_change on public.interest_payments;
    create trigger broadcast_change after insert or update or delete on public.interest_payments
      for each row execute function public.broadcast_household_change();
  end if;
end $$;
