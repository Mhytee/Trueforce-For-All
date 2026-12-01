-- 0151: scheduled community posts for Discord (polls, discussion prompts, threads).
--
-- One post a week, Tuesday 23:00 UTC (6 pm US Eastern, 7 pm during daylight saving), into one
-- channel (#general), by the TF4ALL bot. The owner manages everything from the desktop
-- Community Console (a local tool kept outside this repo), which uses the service key.
--
-- Two kinds of item, told apart by `placement`:
--   queue  one-off, posts once, never before `not_before`. Oldest due item goes first.
--   pool   evergreen, repeats, but never within `cooldown_days` of its last post. A random pick
--          among the eligible ones, seeded by the run's date, so the console's preview of next
--          Tuesday is the same pick the cron makes on Tuesday (until something is edited).
--
-- Order of precedence for a run: the pinned item (settings.next_prompt_id), then the oldest due
-- queue item, then a pool pick. Polls do not overlap: while a poll is still open, the picker skips
-- poll items, so a week with a long poll running gets a discussion prompt or a thread instead, or
-- nothing at all when nothing else is eligible. A quiet week is fine; a bot that posts filler is
-- how a channel learns to ignore it.
--
-- Nothing posts until the owner turns it on: settings.enabled defaults to false and the channel id
-- starts empty, so the cron below can be scheduled the day this is applied and do nothing until the
-- console flips the switch.
--
-- In-app alerts: an item with announce_in_app = true also gets a MOTD row when it posts, shown
-- only to plugin users who have not linked Discord (audience non_discord) with the existing
-- "Join Discord" button (action link_discord, invite URL as the fallback for old clients), and it
-- ends when the poll closes. Most polls should not set it.
--
-- No anon or authenticated access to any of this. RLS on with no policies, grants revoked, and the
-- functions are service_role only. Idempotent.

-- ---------------------------------------------------------------------------------------------
-- answers helper: every poll answer 1..55 chars (Discord's limit). A check constraint cannot hold
-- a subquery, so the array walk lives in an immutable function.
create or replace function public._community_poll_answers_valid(p_answers text[])
returns boolean
language sql
immutable
set search_path = pg_catalog, pg_temp
as $$
    select p_answers is not null
       and cardinality(p_answers) between 2 and 10
       and not exists (
           select 1 from unnest(p_answers) a
            where a is null or length(btrim(a)) not between 1 and 55);
$$;

-- ---------------------------------------------------------------------------------------------
create table if not exists public.community_prompts (
    id               uuid primary key default gen_random_uuid(),
    placement        text not null default 'pool' check (placement in ('queue', 'pool')),
    kind             text not null default 'poll' check (kind in ('poll', 'prompt', 'thread')),
    -- Internal name for the console list. Never posted.
    label            text check (label is null or length(label) <= 80),
    -- Poll: the question (<= 300). Prompt/thread: the whole message (<= 2000).
    body             text not null check (length(btrim(body)) between 1 and 2000),
    -- Polls only: optional message text above the poll.
    intro            text check (intro is null or length(intro) <= 1500),
    poll_answers     text[],
    poll_multiselect boolean not null default false,
    -- 6 days by default, so a Tuesday poll closes Monday and never overlaps the next slot.
    -- Discord allows 1 hour to 32 days.
    poll_hours       int not null default 144 check (poll_hours between 1 and 768),
    -- Threads only: the bot posts the message and opens a thread on it with this title.
    thread_name      text check (thread_name is null or length(btrim(thread_name)) between 1 and 100),
    not_before       timestamptz,
    cooldown_days    int not null default 90 check (cooldown_days between 0 and 3650),
    announce_in_app  boolean not null default false,
    -- Null means the default "New poll in the Discord: <question>".
    motd_body        text check (motd_body is null or length(btrim(motd_body)) between 1 and 500),
    -- false = draft / paused. The seed ships every row false so nothing posts unapproved.
    enabled          boolean not null default true,
    last_posted_at   timestamptz,
    times_posted     int not null default 0,
    notes            text,
    created_at       timestamptz not null default now(),
    updated_at       timestamptz not null default now(),
    constraint community_prompts_poll_shape check (
        kind <> 'poll'
        or (length(btrim(body)) <= 300 and public._community_poll_answers_valid(poll_answers))),
    constraint community_prompts_thread_name_present check (
        kind <> 'thread' or thread_name is not null)
);

create table if not exists public.community_prompt_posts (
    id                 uuid primary key default gen_random_uuid(),
    prompt_id          uuid references public.community_prompts(id) on delete set null,
    -- Snapshots, so history still reads right after the item is edited or deleted.
    kind               text not null,
    body               text not null,
    poll_answers       text[],
    trigger            text not null check (trigger in ('schedule', 'manual')),
    posted_at          timestamptz not null default now(),
    channel_id         text not null,
    message_id         text not null,
    thread_id          text,
    poll_expires_at    timestamptz,
    ended_early        boolean not null default false,
    motd_id            uuid references public.motd(id) on delete set null,
    -- {"is_finalized": bool, "answers": [{"answer_id": 1, "text": "...", "count": 3}, ...]}
    results            jsonb,
    results_final      boolean not null default false,
    results_checked_at timestamptz
);
create index if not exists community_prompt_posts_posted_at_idx
    on public.community_prompt_posts (posted_at desc);
create index if not exists community_prompt_posts_open_poll_idx
    on public.community_prompt_posts (poll_expires_at)
    where kind = 'poll' and not ended_early;

-- One row. Channel and guild ids are not credentials (anyone in the server can read them), so they
-- live here where the console can set them, rather than in function secrets.
create table if not exists public.community_prompt_settings (
    id             boolean primary key default true check (id),
    enabled        boolean not null default false,
    channel_id     text check (channel_id is null or channel_id ~ '^[0-9]{17,20}$'),
    guild_id       text not null default '1513932714913566812' check (guild_id ~ '^[0-9]{17,20}$'),
    invite_url     text not null default 'https://discord.gg/y4bHsfDNF7' check (invite_url ~ '^https://'),
    next_prompt_id uuid references public.community_prompts(id) on delete set null,
    -- The next scheduled run posts nothing and clears this.
    skip_next      boolean not null default false,
    -- Bumped by "Reroll" in the console to change this week's pool pick.
    reroll_salt    int not null default 0,
    updated_at     timestamptz not null default now()
);
insert into public.community_prompt_settings (id) values (true) on conflict (id) do nothing;

-- ---------------------------------------------------------------------------------------------
create or replace function public._community_touch_updated_at()
returns trigger
language plpgsql
set search_path = pg_catalog, pg_temp
as $$
begin
    new.updated_at := now();
    return new;
end $$;

drop trigger if exists community_prompts_touch on public.community_prompts;
create trigger community_prompts_touch before update on public.community_prompts
    for each row execute function public._community_touch_updated_at();

drop trigger if exists community_prompt_settings_touch on public.community_prompt_settings;
create trigger community_prompt_settings_touch before update on public.community_prompt_settings
    for each row execute function public._community_touch_updated_at();

-- ---------------------------------------------------------------------------------------------
-- community_prompt_pick(p_at): what a run at p_at would post, without changing anything.
-- The console calls it with next Tuesday's run time for its preview; the cron's run calls it with
-- now(). Same function, same seed, same answer.
create or replace function public.community_prompt_pick(p_at timestamptz default now())
returns jsonb
language plpgsql
stable
security definer
set search_path = public, pg_temp
as $$
declare
    s           public.community_prompt_settings%rowtype;
    v_open      public.community_prompt_posts%rowtype;
    v_pick      public.community_prompts%rowtype;
    v_reason    text := 'none';
    v_seed      text;
    v_queue_due int;
    v_pool_ok   int;
begin
    select * into s from public.community_prompt_settings where id;

    select * into v_open
      from public.community_prompt_posts
     where kind = 'poll' and not ended_early and poll_expires_at > p_at
     order by poll_expires_at desc
     limit 1;

    v_seed := to_char(p_at at time zone 'UTC', 'YYYY-MM-DD') || ':' || coalesce(s.reroll_salt, 0);

    select count(*) into v_queue_due
      from public.community_prompts p
     where p.placement = 'queue' and p.enabled and p.last_posted_at is null
       and (p.not_before is null or p.not_before <= p_at)
       and (v_open.id is null or p.kind <> 'poll');

    select count(*) into v_pool_ok
      from public.community_prompts p
     where p.placement = 'pool' and p.enabled
       and (p.last_posted_at is null
            or p.last_posted_at <= p_at - make_interval(days => p.cooldown_days))
       and (v_open.id is null or p.kind <> 'poll');

    if s.next_prompt_id is not null then
        select * into v_pick from public.community_prompts
         where id = s.next_prompt_id and enabled;
        if found then v_reason := 'pinned'; end if;
    end if;

    if v_reason = 'none' then
        select * into v_pick
          from public.community_prompts p
         where p.placement = 'queue' and p.enabled and p.last_posted_at is null
           and (p.not_before is null or p.not_before <= p_at)
           and (v_open.id is null or p.kind <> 'poll')
         order by coalesce(p.not_before, p.created_at), p.created_at
         limit 1;
        if found then v_reason := 'queue'; end if;
    end if;

    if v_reason = 'none' then
        select * into v_pick
          from public.community_prompts p
         where p.placement = 'pool' and p.enabled
           and (p.last_posted_at is null
                or p.last_posted_at <= p_at - make_interval(days => p.cooldown_days))
           and (v_open.id is null or p.kind <> 'poll')
         order by md5(p.id::text || v_seed)
         limit 1;
        if found then v_reason := 'pool'; end if;
    end if;

    return jsonb_build_object(
        'at',            p_at,
        'enabled',       coalesce(s.enabled, false),
        'skip_next',     coalesce(s.skip_next, false),
        'channel_set',   s.channel_id is not null,
        'reason',        v_reason,
        'prompt',        case when v_reason = 'none' then null else to_jsonb(v_pick) end,
        'open_poll',     case when v_open.id is null then null else jsonb_build_object(
                             'post_id', v_open.id, 'body', v_open.body,
                             'expires_at', v_open.poll_expires_at) end,
        'queue_due',     v_queue_due,
        'pool_eligible', v_pool_ok);
end $$;

-- ---------------------------------------------------------------------------------------------
-- community_prompt_record_post: called by the edge function AFTER Discord accepted the message.
-- Writes history, stamps the item, clears the pin, and creates the in-app alert, in one
-- transaction, so a post is either fully recorded or not at all.
create or replace function public.community_prompt_record_post(
    p_prompt_id       uuid,
    p_trigger         text,
    p_channel_id      text,
    p_message_id      text,
    p_thread_id       text default null,
    p_poll_expires_at timestamptz default null)
returns jsonb
language plpgsql
security definer
set search_path = public, pg_temp
as $$
declare
    p         public.community_prompts%rowtype;
    s         public.community_prompt_settings%rowtype;
    v_post_id uuid;
    v_motd_id uuid;
    v_body    text;
begin
    select * into p from public.community_prompts where id = p_prompt_id for update;
    if not found then
        raise exception 'community prompt % not found', p_prompt_id;
    end if;
    select * into s from public.community_prompt_settings where id;

    if p.announce_in_app then
        v_body := coalesce(
            nullif(btrim(p.motd_body), ''),
            case when p.kind = 'poll' then 'New poll in the Discord: ' || btrim(p.body)
                 else 'New in the Discord: ' || btrim(coalesce(nullif(p.thread_name, ''), p.body)) end);
        insert into public.motd (kind, importance, category, body, link_url, link_label,
                                 starts_at, ends_at, action, audience, active)
        values ('scheduled', 'normal', 'community', left(v_body, 500), s.invite_url, 'Join Discord',
                now(), coalesce(p_poll_expires_at, now() + interval '6 days'),
                'link_discord', 'non_discord', true)
        returning id into v_motd_id;
    end if;

    insert into public.community_prompt_posts (prompt_id, kind, body, poll_answers, trigger,
                                               channel_id, message_id, thread_id,
                                               poll_expires_at, motd_id)
    values (p.id, p.kind, p.body, p.poll_answers, p_trigger,
            p_channel_id, p_message_id, p_thread_id, p_poll_expires_at, v_motd_id)
    returning id into v_post_id;

    update public.community_prompts
       set last_posted_at = now(), times_posted = times_posted + 1
     where id = p.id;

    update public.community_prompt_settings
       set next_prompt_id = null
     where id and next_prompt_id = p.id;

    return jsonb_build_object('post_id', v_post_id, 'motd_id', v_motd_id);
end $$;

-- Consumes a pending skip. Returns true when this run should stay quiet because of it.
create or replace function public.community_prompt_consume_skip()
returns boolean
language plpgsql
security definer
set search_path = public, pg_temp
as $$
declare
    v_skipped boolean;
begin
    update public.community_prompt_settings
       set skip_next = false
     where id and skip_next
    returning true into v_skipped;
    return coalesce(v_skipped, false);
end $$;

-- A poll ended early from the console: stop treating it as open, and end its in-app alert now.
create or replace function public.community_prompt_mark_ended(p_post_id uuid)
returns void
language plpgsql
security definer
set search_path = public, pg_temp
as $$
declare
    v_motd uuid;
begin
    update public.community_prompt_posts
       set ended_early = true,
           poll_expires_at = least(coalesce(poll_expires_at, now()), now())
     where id = p_post_id
    returning motd_id into v_motd;

    if v_motd is not null then
        update public.motd set ends_at = now(), updated_at = now()
         where id = v_motd and (ends_at is null or ends_at > now());
    end if;
end $$;

-- ---------------------------------------------------------------------------------------------
-- Access: service_role only.
alter table public.community_prompts         enable row level security;
alter table public.community_prompt_posts    enable row level security;
alter table public.community_prompt_settings enable row level security;

revoke all on table public.community_prompts         from anon, authenticated, public;
revoke all on table public.community_prompt_posts    from anon, authenticated, public;
revoke all on table public.community_prompt_settings from anon, authenticated, public;
grant select, insert, update, delete on table public.community_prompts         to service_role;
grant select, insert, update, delete on table public.community_prompt_posts    to service_role;
grant select, insert, update, delete on table public.community_prompt_settings to service_role;

revoke execute on function public._community_poll_answers_valid(text[])  from public, anon, authenticated;
revoke execute on function public.community_prompt_pick(timestamptz)      from public, anon, authenticated;
revoke execute on function public.community_prompt_record_post(uuid, text, text, text, text, timestamptz)
    from public, anon, authenticated;
revoke execute on function public.community_prompt_consume_skip()         from public, anon, authenticated;
revoke execute on function public.community_prompt_mark_ended(uuid)       from public, anon, authenticated;
grant execute on function public._community_poll_answers_valid(text[])  to service_role;
grant execute on function public.community_prompt_pick(timestamptz)      to service_role;
grant execute on function public.community_prompt_record_post(uuid, text, text, text, text, timestamptz)
    to service_role;
grant execute on function public.community_prompt_consume_skip()         to service_role;
grant execute on function public.community_prompt_mark_ended(uuid)       to service_role;

-- ---------------------------------------------------------------------------------------------
-- The weekly run. Tuesday 23:00 UTC. cron.schedule upserts by name, so re-running is safe.
-- ?op=post is required: the function defaults to preview (the arcade-digest rule), and the cron is
-- the one caller that means to post. timeout_milliseconds per 0114: pg_net's 5000 ms default would
-- record a timeout for a run that is merely waiting on Discord.
select cron.schedule('tf4all-community-prompt', '0 23 * * 2', $job$
  select net.http_post(
    url := 'https://dvttzzjbktelcikvyzmt.supabase.co/functions/v1/community-prompt?op=post',
    headers := jsonb_build_object(
      'Authorization', 'Bearer ' || (select decrypted_secret from vault.decrypted_secrets where name = 'service_role_key'),
      'Content-Type', 'application/json'),
    body := '{}'::jsonb,
    timeout_milliseconds := 30000);
$job$);
