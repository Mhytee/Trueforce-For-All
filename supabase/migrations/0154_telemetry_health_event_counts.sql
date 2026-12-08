-- 0154: the health facts gain three event lighting counts, so we learn how often
-- real drivers make the wheel save.
--
-- WHY. Event lighting puts colors on the rev lights by writing the wheel's
-- LIGHTSYNC slots, and the wheel saves a slot or a pattern switch to its
-- permanent storage some seconds later (power-pull tests, owner's G PRO,
-- 2026-11-29 to 2026-12-07). How many rewrites that storage takes is unknown, and
-- so is whether the wheel writes a value that did not change: the PC cannot see
-- a save happen (SAVEPROBE, 2026-12-07). The plugin estimates its own saves from
-- the measured timings; these counts say what real use produces.
--
-- THE KEYS (client: Core/UsageHealth.cs). Each a band, counted since SimHub
-- started or since the UTC day began, whichever is later:
--   evsave    slot saves, estimated from the quiet gaps after event colors
--   evswitch  pattern switches over a built-in sweep (each event switches to a
--             lent slot and back)
--   evhold    hold-off re-selects of the pattern already showing (the one item
--             whose cost to the storage is unknown)
-- Bands, lowest first: 1-2, 3-10, 11-30, 31-100, 101-300, 301-1000, 1001+.
-- Absent means zero.
--
-- MERGE. A client restarted during the day starts counting again, so two reports
-- for one day can disagree; the higher band is kept, and a value reads "the
-- busiest SimHub run of that day", not a daily sum.
--
-- ADDITIVE. telemetry_ping is unchanged; only the two helpers it calls are
-- replaced, so every client keeps working whether this is applied or not. Until
-- it is, _telemetry_health_clean drops the three keys like any unknown key.

create or replace function public._telemetry_count_band_rank(v text)
returns integer
language sql
immutable
set search_path to 'public'
as $function$
  select case v
           when '1-2'      then 1
           when '3-10'     then 2
           when '11-30'    then 3
           when '31-100'   then 4
           when '101-300'  then 5
           when '301-1000' then 6
           when '1001+'    then 7
           else 0
         end
$function$;

create or replace function public._telemetry_health_clean(p jsonb)
returns jsonb
language sql
immutable
set search_path to 'public'
as $function$
  select case when p is null or jsonb_typeof(p) <> 'object' then null
              else nullif(
                (select coalesce(jsonb_object_agg(k, v), '{}'::jsonb)
                   from jsonb_each(p) as e(k, v)
                  where (k in ('stream', 'game', 'data', 'fx', 'panel') and v = 'true'::jsonb)
                     or (k = 'tap' and jsonb_typeof(v) = 'string'
                         and v #>> '{}' in ('notinstalled', 'simhubnotadmin', 'needsadmin',
                                            'nowheelfound', 'error', 'tapping'))
                     or (k = 'upd' and jsonb_typeof(v) = 'string'
                         and v #>> '{}' in ('failed', 'current', 'available'))
                     or (k in ('evsave', 'evswitch', 'evhold') and jsonb_typeof(v) = 'string'
                         and public._telemetry_count_band_rank(v #>> '{}') > 0)),
                '{}'::jsonb)
         end
$function$;

create or replace function public._telemetry_health_merge(a jsonb, b jsonb)
returns jsonb
language sql
immutable
set search_path to 'public'
as $function$
  select case
    when a is null then b
    when b is null then a
    else
      -- Flags: the union. A key present in either is true (clean only keeps trues).
      (a || b)
      -- Tap: once 'tapping' was seen today, it stays.
      || case when a->>'tap' = 'tapping' then jsonb_build_object('tap', 'tapping')
              else '{}'::jsonb end
      -- Update result: the highest rank either side saw.
      || case when (a ? 'upd') and (b ? 'upd') then
                jsonb_build_object('upd',
                  case when 'available' in (a->>'upd', b->>'upd') then 'available'
                       when 'current'   in (a->>'upd', b->>'upd') then 'current'
                       else 'failed' end)
              else '{}'::jsonb end
      -- Event lighting counts (0154): the higher band either side saw.
      || (select coalesce(jsonb_object_agg(k,
                   case when public._telemetry_count_band_rank(a->>k)
                             >= public._telemetry_count_band_rank(b->>k)
                        then a->k else b->k end), '{}'::jsonb)
            from unnest(array['evsave', 'evswitch', 'evhold']) as k
           where (a ? k) and (b ? k))
  end
$function$;

-- Called only from inside the SECURITY DEFINER ping. Supabase's default ACL grants
-- EXECUTE to anon at creation and "revoke from public" does not remove it, so all
-- three roles are named.
revoke all on function public._telemetry_count_band_rank(text) from public, anon, authenticated;
revoke all on function public._telemetry_health_clean(jsonb) from public, anon, authenticated;
revoke all on function public._telemetry_health_merge(jsonb, jsonb) from public, anon, authenticated;

comment on column public.telemetry.health is
  'Today''s health facts (0153): stream/game/data/fx/panel true flags, tap and upd enums; event lighting count bands evsave/evswitch/evhold (0154). Merged across the day''s reports.';
