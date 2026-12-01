-- OurMoney · Ejecutar completo en Supabase > SQL Editor
create extension if not exists pgcrypto;

create type public.transaction_type as enum ('expense','income');
create type public.recurrence_frequency as enum ('weekly','monthly','yearly');

create table public.households (
  id uuid primary key default gen_random_uuid(),
  name text not null default 'Nuestro hogar',
  invite_code text not null unique default upper(substr(encode(gen_random_bytes(6),'hex'),1,8)),
  owner_id uuid not null references auth.users(id) on delete cascade,
  active_period_id uuid,
  created_at timestamptz not null default now()
);
create table public.household_members (
  household_id uuid not null references public.households(id) on delete cascade,
  user_id uuid not null references auth.users(id) on delete cascade,
  role text not null default 'member' check(role in ('owner','member')),
  created_at timestamptz not null default now(),
  primary key(household_id,user_id)
);
create table public.user_preferences (
  user_id uuid primary key references auth.users(id) on delete cascade,
  active_household_id uuid references public.households(id) on delete set null,
  hide_amounts boolean not null default false,
  created_at timestamptz not null default now()
);
create table public.periods (
  id uuid primary key default gen_random_uuid(),
  household_id uuid not null references public.households(id) on delete cascade,
  name text not null,
  start_date date not null,
  end_date date not null,
  created_at timestamptz not null default now(),
  check(end_date>=start_date)
);
create index periods_household on public.periods(household_id,start_date desc);
alter table public.households add constraint households_active_period_id_fkey foreign key(active_period_id) references public.periods(id) on delete set null;
create table public.categories (
  id uuid primary key default gen_random_uuid(), household_id uuid not null references public.households(id) on delete cascade,
  name text not null, icon text not null default '📦', type transaction_type not null, is_default boolean not null default false,
  created_at timestamptz not null default now(), unique(household_id,type,name)
);
create table public.transactions (
  id uuid primary key default gen_random_uuid(), household_id uuid not null references public.households(id) on delete cascade,
  user_id uuid references auth.users(id) on delete set null, concept text not null, amount numeric(12,2) not null check(amount>0),
  date date not null default current_date, category_id uuid references public.categories(id) on delete set null,
  type transaction_type not null, note text not null default '', merchant text not null default '', receipt_text text not null default '',
  recurring_id uuid, created_at timestamptz not null default now()
);
create table public.recurring_transactions (
  id uuid primary key default gen_random_uuid(), household_id uuid not null references public.households(id) on delete cascade,
  concept text not null, amount numeric(12,2) not null check(amount>0), category_id uuid references public.categories(id) on delete set null,
  type transaction_type not null, note text not null default '', frequency recurrence_frequency not null default 'monthly',
  next_date date not null default current_date, end_date date, is_active boolean not null default true, created_at timestamptz not null default now()
);
alter table public.transactions add constraint transactions_recurring_fk foreign key(recurring_id) references public.recurring_transactions(id) on delete set null;
create unique index transactions_no_duplicate_recurrence on public.transactions(recurring_id,date) where recurring_id is not null;
create table public.budgets (
  id uuid primary key default gen_random_uuid(), household_id uuid not null references public.households(id) on delete cascade,
  category_id uuid references public.categories(id) on delete cascade, amount numeric(12,2) not null check(amount>0),
  period_id uuid not null references public.periods(id) on delete cascade,
  created_at timestamptz not null default now()
);
create unique index budgets_unique_general on public.budgets(household_id,period_id) where category_id is null;
create unique index budgets_unique_category on public.budgets(household_id,category_id,period_id) where category_id is not null;
create table public.merchant_category_rules (
  id uuid primary key default gen_random_uuid(), household_id uuid not null references public.households(id) on delete cascade,
  merchant_pattern text not null, category_id uuid not null references public.categories(id) on delete cascade,
  created_at timestamptz not null default now(), unique(household_id,merchant_pattern)
);

create or replace function public.is_household_member(p_household uuid)
returns boolean language sql stable security definer set search_path=public as $$
  select exists(select 1 from public.household_members where household_id=p_household and user_id=auth.uid());
$$;

alter table public.households enable row level security;
alter table public.household_members enable row level security;
alter table public.user_preferences enable row level security;
alter table public.periods enable row level security;
alter table public.categories enable row level security;
alter table public.transactions enable row level security;
alter table public.recurring_transactions enable row level security;
alter table public.budgets enable row level security;
alter table public.merchant_category_rules enable row level security;

create policy "members read households" on public.households for select using(public.is_household_member(id));
create policy "members update households" on public.households for update using(public.is_household_member(id));
create policy "members read memberships" on public.household_members for select using(public.is_household_member(household_id));
create policy "user reads own preferences" on public.user_preferences for select using(user_id=auth.uid());
create policy "household periods" on public.periods for all using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));
create policy "household categories" on public.categories for all using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));
create policy "household transactions" on public.transactions for all using(public.is_household_member(household_id)) with check(public.is_household_member(household_id) and user_id=auth.uid());
create policy "household recurring" on public.recurring_transactions for all using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));
create policy "household budgets" on public.budgets for all using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));
create policy "household merchant rules" on public.merchant_category_rules for all using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));

create or replace function public.seed_categories(p_household uuid) returns void language plpgsql security definer set search_path=public as $$
begin
 insert into categories(household_id,name,icon,type,is_default) values
 (p_household,'Supermercado','🛒','expense',true),(p_household,'Restaurantes','🍽️','expense',true),(p_household,'Vivienda','🏠','expense',true),
 (p_household,'Transporte','🚗','expense',true),(p_household,'Ocio','🎮','expense',true),(p_household,'Salud','🩺','expense',true),
 (p_household,'Ropa','👕','expense',true),(p_household,'Viajes','✈️','expense',true),(p_household,'Suscripciones','🔁','expense',true),
 (p_household,'Otros','📦','expense',true),(p_household,'Nómina','💼','income',true),(p_household,'Alquiler','🏠','income',true),
 (p_household,'Devolución','↩️','income',true),(p_household,'Extraordinario','✨','income',true),(p_household,'Otros','💰','income',true)
 on conflict do nothing;
end $$;

create or replace function public.create_initial_period(p_household uuid) returns uuid language plpgsql security definer set search_path=public as $$
declare p uuid;
begin
 insert into periods(household_id,name,start_date,end_date)
 values(p_household, initcap(to_char(date_trunc('month',current_date),'TMMonth YYYY')), date_trunc('month',current_date)::date, (date_trunc('month',current_date)+interval '1 month'-interval '1 day')::date)
 returning id into p;
 update households set active_period_id=p where id=p_household;
 return p;
end $$;

create or replace function public.handle_new_user() returns trigger language plpgsql security definer set search_path=public as $$
declare h uuid;
begin
 insert into households(name,owner_id) values(coalesce(new.raw_user_meta_data->>'display_name','Nuestro hogar'),new.id) returning id into h;
 insert into household_members(household_id,user_id,role) values(h,new.id,'owner');
 perform seed_categories(h);
 perform create_initial_period(h);
 insert into user_preferences(user_id,active_household_id) values(new.id,h);
 return new;
end $$;
drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created after insert on auth.users for each row execute procedure public.handle_new_user();

create or replace function public.join_household(p_invite_code text) returns uuid language plpgsql security definer set search_path=public as $$
declare target uuid;
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 select id into target from households where invite_code=upper(trim(p_invite_code));
 if target is null then raise exception 'Código no válido'; end if;
 insert into household_members(household_id,user_id,role) values(target,auth.uid(),'member') on conflict(household_id,user_id) do nothing;
 insert into user_preferences(user_id,active_household_id) values(auth.uid(),target)
   on conflict(user_id) do update set active_household_id=excluded.active_household_id;
 return target;
end $$;
grant execute on function public.join_household(text) to authenticated;

create or replace function public.create_personal_household(p_name text default 'Mi espacio personal') returns uuid language plpgsql security definer set search_path=public as $$
declare h uuid;
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 insert into households(name,owner_id) values(p_name,auth.uid()) returning id into h;
 insert into household_members(household_id,user_id,role) values(h,auth.uid(),'owner');
 perform seed_categories(h);
 perform create_initial_period(h);
 insert into user_preferences(user_id,active_household_id) values(auth.uid(),h)
   on conflict(user_id) do update set active_household_id=excluded.active_household_id;
 return h;
end $$;
grant execute on function public.create_personal_household(text) to authenticated;

create or replace function public.set_active_household(p_household_id uuid) returns void language plpgsql security definer set search_path=public as $$
begin
 if not exists(select 1 from household_members where household_id=p_household_id and user_id=auth.uid()) then
   raise exception 'No perteneces a ese espacio';
 end if;
 insert into user_preferences(user_id,active_household_id) values(auth.uid(),p_household_id)
   on conflict(user_id) do update set active_household_id=excluded.active_household_id;
end $$;
grant execute on function public.set_active_household(uuid) to authenticated;

create or replace function public.delete_household(p_household_id uuid) returns void language plpgsql security definer set search_path=public as $$
declare is_owner boolean; space_count integer;
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 select exists(select 1 from household_members where household_id=p_household_id and user_id=auth.uid() and role='owner') into is_owner;
 if not is_owner then raise exception 'Solo la persona propietaria puede eliminar este espacio'; end if;
 select count(*) into space_count from household_members where user_id=auth.uid();
 if space_count<=1 then raise exception 'No puedes eliminar tu único espacio'; end if;
 delete from households where id=p_household_id;
end $$;
grant execute on function public.delete_household(uuid) to authenticated;

create or replace function public.set_hide_amounts(p_hidden boolean) returns void language plpgsql security definer set search_path=public as $$
begin
 if auth.uid() is null then raise exception 'No autenticado'; end if;
 insert into user_preferences(user_id,hide_amounts) values(auth.uid(),p_hidden)
   on conflict(user_id) do update set hide_amounts=excluded.hide_amounts;
end $$;
grant execute on function public.set_hide_amounts(boolean) to authenticated;

create or replace function public.get_my_households()
returns table(household_id uuid, name text, member_count bigint, is_active boolean, partner_email text)
language plpgsql stable security definer set search_path=public as $$
declare active_id uuid;
begin
 select active_household_id into active_id from user_preferences where user_id=auth.uid();
 return query
  select h.id, h.name,
    (select count(*) from household_members m where m.household_id=h.id),
    h.id = coalesce(active_id,(select hm0.household_id from household_members hm0 where hm0.user_id=auth.uid() order by hm0.created_at limit 1)),
    (select u.email::text from household_members m2 join auth.users u on u.id=m2.user_id where m2.household_id=h.id and m2.user_id<>auth.uid() limit 1)
  from households h
  join household_members hm on hm.household_id=h.id and hm.user_id=auth.uid()
  order by hm.created_at;
end $$;
grant execute on function public.get_my_households() to authenticated;

-- Procesa los recurrentes vencidos de UN hogar (lo llama la app al abrirla, con
-- la sesión del usuario). El `guard` evita que una next_date muy antigua genere
-- miles de filas de golpe.
create or replace function public.process_due_recurring(p_household_id uuid) returns integer language plpgsql security definer set search_path=public as $$
declare r recurring_transactions%rowtype; generated integer:=0; d date; guard integer;
begin
 if not is_household_member(p_household_id) then raise exception 'Sin permiso'; end if;
 for r in select * from recurring_transactions where household_id=p_household_id and is_active and next_date<=current_date for update loop
   d:=r.next_date; guard:=0;
   while d<=current_date and (r.end_date is null or d<=r.end_date) and guard<600 loop
     insert into transactions(household_id,user_id,concept,amount,date,category_id,type,note,recurring_id)
     values(r.household_id,auth.uid(),r.concept,r.amount,d,r.category_id,r.type,r.note,r.id)
     on conflict do nothing;
     generated:=generated+1;
     d:=case r.frequency when 'weekly' then d+7 when 'monthly' then (d+interval '1 month')::date else (d+interval '1 year')::date end;
     guard:=guard+1;
   end loop;
   update recurring_transactions set next_date=d, is_active=(r.end_date is null or d<=r.end_date) where id=r.id;
 end loop;
 return generated;
end $$;
grant execute on function public.process_due_recurring(uuid) to authenticated;

-- Procesa los recurrentes vencidos de TODOS los hogares. La ejecuta el cron de
-- Vercel (/api/cron/recurring) con la service_role key, sin auth.uid(): por eso
-- el movimiento generado se atribuye a la persona propietaria del hogar.
create or replace function public.process_all_due_recurring() returns integer language plpgsql security definer set search_path=public as $$
declare r record; generated integer:=0; d date; guard integer;
begin
 for r in
   select rt.*, h.owner_id as household_owner_id
   from recurring_transactions rt
   join households h on h.id=rt.household_id
   where rt.is_active and rt.next_date<=current_date
   for update of rt
 loop
   d:=r.next_date; guard:=0;
   while d<=current_date and (r.end_date is null or d<=r.end_date) and guard<600 loop
     insert into transactions(household_id,user_id,concept,amount,date,category_id,type,note,recurring_id)
     values(r.household_id,r.household_owner_id,r.concept,r.amount,d,r.category_id,r.type,r.note,r.id)
     on conflict do nothing;
     generated:=generated+1;
     d:=case r.frequency when 'weekly' then d+7 when 'monthly' then (d+interval '1 month')::date else (d+interval '1 year')::date end;
     guard:=guard+1;
   end loop;
   update recurring_transactions set next_date=d, is_active=(r.end_date is null or d<=r.end_date) where id=r.id;
 end loop;
 return generated;
end $$;
revoke all on function public.process_all_due_recurring() from public, anon, authenticated;
grant execute on function public.process_all_due_recurring() to service_role;

create index transactions_household_date on transactions(household_id,date desc);
create index categories_household on categories(household_id,type);
create index recurring_due on recurring_transactions(household_id,next_date) where is_active;

-- Gastos pendientes de confirmar (Apple Pay vía Atajos de iOS). Ver
-- supabase/migrations/2026-11-23-pending-ingest.sql, que es idempotente.
create table public.ingest_tokens (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references auth.users(id) on delete cascade,
  household_id uuid not null references public.households(id) on delete cascade,
  token_hash text not null unique,
  label text not null default 'iPhone',
  last_used_at timestamptz,
  created_at timestamptz not null default now()
);
create index ingest_tokens_user on public.ingest_tokens(user_id);
create table public.pending_transactions (
  id uuid primary key default gen_random_uuid(),
  household_id uuid not null references public.households(id) on delete cascade,
  user_id uuid references auth.users(id) on delete set null,
  merchant text not null default '',
  amount numeric(12,2) not null check(amount>0),
  type transaction_type not null default 'expense',
  date date not null default current_date,
  card text not null default '',
  raw_amount text not null default '',
  possible_duplicate boolean not null default false,
  created_at timestamptz not null default now()
);
create index pending_household on public.pending_transactions(household_id, created_at desc);
alter table public.ingest_tokens enable row level security;
alter table public.pending_transactions enable row level security;
create policy "own ingest tokens" on public.ingest_tokens for all
  using(user_id=auth.uid()) with check(user_id=auth.uid() and public.is_household_member(household_id));
create policy "household pending read" on public.pending_transactions for select using(public.is_household_member(household_id));
create policy "household pending update" on public.pending_transactions for update
  using(public.is_household_member(household_id)) with check(public.is_household_member(household_id));
create policy "household pending delete" on public.pending_transactions for delete using(public.is_household_member(household_id));
-- Las funciones confirm_pending_transaction y el trigger de tiempo real están en la migración.

-- Mejoras de Pendientes: ver supabase/migrations/2026-11-24-pending-improvements.sql
-- (merchant_category_rules.auto_confirm y la tabla ingest_failures).

-- Editar categorías y mover sus movimientos al borrarlas. Ver
-- supabase/migrations/2026-12-01-category-edit-move.sql.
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

-- Cuenta remunerada. Ver supabase/migrations/2026-12-01-investment-account.sql.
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
