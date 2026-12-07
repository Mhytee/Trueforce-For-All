-- 0153: telemetry_ping gains p_health, today's health facts, so the two questions
-- the 2026-12-06 analysis could not answer become measurable:
--
--   * Why is a new install never seen again after its first day? Of genuinely new
--     0.5.0 installs at least two weeks old, 40% were not seen again within two
--     weeks, and the G923 loses far more on day one than the RS50 (47% vs 27% not
--     back within a week). Nothing told us whether those people ever had a working
--     wheel stream, a game sending data, or a haptic reaching the wheel.
--   * Why do 17% of weekly actives stay on 0.4.x? The only update prompt is a
--     button in the plugin's own panel. Nothing told us whether their update check
--     succeeded or whether they ever open the panel.
--
-- THE FACTS (client: Core/UsageHealth.cs). Booleans, sent only when true:
--   stream  the haptic stream to the wheel was running
--   game    a game's process was detected
--   data    that game was sending telemetry to SimHub
--   fx      the wheel received a non-silent haptic sample
--   panel   the plugin's settings panel was on screen
-- and two short enums:
--   tap     FFB tap state: notinstalled | simhubnotadmin | needsadmin |
--           nowheelfound | error | tapping
--   upd     update check: failed | current | available
-- Nothing else is stored: _telemetry_health_clean drops any other key or value,
-- so a forged or future payload cannot put free text in the table.
--
-- WHY THE MERGE. The daily ping fires two minutes after SimHub starts, too early
-- to say anything about a first session, so the client also sends a short
-- health-only report each time the day's facts change (a handful a day at most,
-- since every fact only moves one way within a day). Those reports land on the
-- same (anon_id, day) row and are MERGED, never overwritten: flags OR together,
-- tap keeps 'tapping' once seen, upd keeps the highest of failed < current <
-- available. A health-only report passes null for everything else, which the
-- existing coalesces already leave alone.
--
-- ADDITIVE AND ORDER-SENSITIVE. Every existing parameter, filter and receipt key
-- is unchanged; the receipt gains 'health' (true when stored), which older clients
-- ignore. Adding a parameter changes the signature, so the old one is dropped and
-- the new one created, as 0135 did. Old clients call by name without p_health and
-- hit the default. This MUST be applied before any build that sends p_health is
-- released: PostgREST resolves by parameter names, and a ping naming p_health
-- against the old function matches nothing and fails outright.

alter table public.telemetry add column if not exists health jsonb;

comment on column public.telemetry.health is
  'Today''s health facts (0153): stream/game/data/fx/panel true flags, tap and upd enums. Merged across the day''s reports.';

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
                         and v #>> '{}' in ('failed', 'current', 'available'))),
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
  end
$function$;

-- Helpers are called only from inside the SECURITY DEFINER ping. Supabase's
-- default ACL grants EXECUTE to anon at creation and "revoke from public" does not
-- remove it, so both are named.
revoke all on function public._telemetry_health_clean(jsonb) from public, anon, authenticated;
revoke all on function public._telemetry_health_merge(jsonb, jsonb) from public, anon, authenticated;

drop function if exists public.telemetry_ping(text, text, text, text, jsonb, jsonb, jsonb, text, text, text);

CREATE OR REPLACE FUNCTION public.telemetry_ping(p_anon_id text, p_plugin_version text DEFAULT NULL::text, p_wheel text DEFAULT NULL::text, p_game text DEFAULT NULL::text, p_settings jsonb DEFAULT NULL::jsonb, p_games jsonb DEFAULT NULL::jsonb, p_game_presets jsonb DEFAULT NULL::jsonb, p_ui_lang text DEFAULT NULL::text, p_fmt_lang text DEFAULT NULL::text, p_first_version text DEFAULT NULL::text, p_health jsonb DEFAULT NULL::jsonb)
 RETURNS jsonb
 LANGUAGE plpgsql
 SECURITY DEFINER
 SET search_path TO 'public'
AS $function$
declare
  v_id       text    := left(coalesce(nullif(trim(p_anon_id), ''), ''), 64);
  v_settings boolean := false;
  v_games    jsonb   := '[]'::jsonb;
  v_presets  jsonb   := '[]'::jsonb;
  -- Language codes: exactly two lowercase ASCII letters or nothing. The
  -- client already lowercases and strips the region; this is the server's
  -- own gate against anything else, and it stores null rather than raising.
  v_ui       text    := case when p_ui_lang  ~ '^[a-z]{2}$' then p_ui_lang  end;
  v_fmt      text    := case when p_fmt_lang ~ '^[a-z]{2}$' then p_fmt_lang end;
  -- The install's first-seen version. Three client shapes, all short and all
  -- version-ish: "0.4.1", "<=0.4.0", "pre-0.4.1". Anything else is stored as
  -- null rather than raising, and it is length-clamped like every other text
  -- parameter here.
  v_first    text    := case when p_first_version ~ '^(<=|pre-)?[0-9]{1,3}(\.[0-9]{1,4}){0,3}$'
                             then left(p_first_version, 24) end;
  -- Today's health facts (0153): whitelisted keys and values only, null when
  -- nothing valid is left. Never raises, like every other filter here.
  v_health   jsonb   := public._telemetry_health_clean(p_health);
begin
  if v_id = '' then
    return jsonb_build_object('ok', false, 'settings', false,
                              'games', v_games, 'presets', v_presets);
  end if;

  if p_settings is not null and pg_column_size(p_settings) > 8192 then
    p_settings := null;          -- too large to store; the receipt says so
  end if;
  v_settings := p_settings is not null;

  insert into public.telemetry as t
      (anon_id, day, plugin_version, wheel, game, settings, ui_lang, fmt_lang, first_version, health)
  values (v_id, current_date,
          left(p_plugin_version, 32), left(p_wheel, 60), left(p_game, 60), p_settings,
          v_ui, v_fmt, v_first, v_health)
  on conflict (anon_id, day) do update
    set plugin_version = excluded.plugin_version,
        wheel          = excluded.wheel,
        game           = coalesce(excluded.game, t.game),
        settings       = coalesce(excluded.settings, t.settings),
        ui_lang        = coalesce(excluded.ui_lang, t.ui_lang),
        fmt_lang       = coalesce(excluded.fmt_lang, t.fmt_lang),
        -- Never overwritten once known: it describes the install's origin, so a
        -- later ping that somehow omits it must not erase it.
        first_version  = coalesce(t.first_version, excluded.first_version),
        -- The union of everything reported today: a health-only report later in
        -- the day can add facts but never erase one.
        health         = public._telemetry_health_merge(t.health, excluded.health),
        updated_at     = now();

  -- {g: <string>, d: yyyy-MM-dd}. ISO-only, parsed through the non-throwing
  -- helper so an impossible-but-ISO date cannot abort the ping. Valid rows are
  -- selected BEFORE the limit, so junk cannot crowd them out. `k` carries the
  -- caller's untruncated key so the receipt matches what the client queued.
  if p_games is not null and jsonb_typeof(p_games) = 'array'
     and jsonb_array_length(p_games) <= 400 then
    with accepted as (
      select g, d, k from (
        select left(trim(e->>'g'), 60) as g,
               public._telemetry_safe_date(e->>'d') as d,
               (e->>'g') || '|' || (e->>'d') as k
        from jsonb_array_elements(p_games) e
        where jsonb_typeof(e->'g') = 'string'
          and length(trim(e->>'g')) > 0
          and e->>'d' ~ '^\d{4}-\d{2}-\d{2}$'
      ) parsed
      where parsed.d is not null
        and parsed.d between current_date - 60 and current_date
      limit 200
    ), ins as (
      insert into public.telemetry_game_days (anon_id, game, day)
      select v_id, g, d from accepted
      on conflict (anon_id, game, day) do nothing
    )
    select coalesce(jsonb_agg(distinct k), '[]'::jsonb) into v_games from accepted;
  end if;

  -- {g: <string>, p: <object>}. De-duplicated first: two entries for one game
  -- would make ON CONFLICT DO UPDATE touch the same row twice and abort the
  -- whole ping. The cap admits only NEW games; a game already stored can always
  -- be refreshed, so an install past the cap does not go permanently stale.
  if p_game_presets is not null and jsonb_typeof(p_game_presets) = 'array'
     and jsonb_array_length(p_game_presets) <= 20 then
    with parsed as (
      select left(trim(e->>'g'), 60) as g, e->'p' as p, e->>'g' as k
      from jsonb_array_elements(p_game_presets) e
      where jsonb_typeof(e->'g') = 'string'
        and length(trim(e->>'g')) > 0
        and jsonb_typeof(e->'p') = 'object'
        and pg_column_size(e->'p') <= 8192
    ), capped as (
      select g, p, k from (
        select distinct on (g) g, p, k from parsed order by g
      ) deduped
      limit 10
    ), accepted as (
      select c.g, c.p, c.k from capped c
      where exists (select 1 from public.telemetry_game_settings gs
                     where gs.anon_id = v_id and gs.game = c.g)
         or (select count(*) from public.telemetry_game_settings gs
              where gs.anon_id = v_id) < 50
    ), ins as (
      insert into public.telemetry_game_settings as s (anon_id, game, preset, updated_at)
      select v_id, g, p, now() from accepted
      on conflict (anon_id, game) do update
        set preset = excluded.preset, updated_at = now()
    )
    select coalesce(jsonb_agg(k), '[]'::jsonb) into v_presets from accepted;
  end if;

  return jsonb_build_object('ok', true, 'settings', v_settings,
                            'games', v_games, 'presets', v_presets,
                            'health', v_health is not null);
end;
$function$;


revoke all on function public.telemetry_ping(text, text, text, text, jsonb, jsonb, jsonb, text, text, text, jsonb) from public;
grant execute on function public.telemetry_ping(text, text, text, text, jsonb, jsonb, jsonb, text, text, text, jsonb) to anon, authenticated;
