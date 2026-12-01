import "jsr:@supabase/functions-js/edge-runtime.d.ts";

// Weekly community post for Discord: a poll, a discussion prompt, or a thread, picked from the
// queue and pool in community_prompts (see migration 0151 for the rules). Managed from the desktop
// Community Console; posted by pg_cron every Tuesday at 23:00 UTC.
//
// Follows the arcade-digest shape: service_role gate in-function on top of verify_jwt, PREVIEW by
// default so posting has to be asked for, a DRY-RUN when the bot token or channel is missing, and
// a Discord failure returned as 502 rather than thrown.
//
// Ops (?op=):
//   preview   default. What a run at ?at= (or now) would post, plus the Discord payload. No writes.
//   check     wiring: is the token set, is the channel set, can the bot see the channel.
//   post      the scheduled run (cron). Honors settings.enabled and skip_next.
//   post_now  the console's "Post now": ?id= posts that item, without ?id= posts the current pick.
//             Ignores enabled/skip, because a person pressed the button.
//   collect   refresh vote counts for recent polls.
//   end       ?post= ends that poll early on Discord and ends its in-app alert.
//
// NO MENTIONS, ever: allowed_mentions {parse: []} on every message, so an @everyone typed into a
// prompt by mistake is inert text.

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SERVICE_KEY  = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;
const BOT_TOKEN    = Deno.env.get("DISCORD_BOT_TOKEN") || "";
const DISCORD      = "https://discord.com/api/v10";
const TAG          = "[community-prompt]";

// Polls older than this are not re-read by collect: Discord's longest poll is 32 days.
const COLLECT_WINDOW_DAYS = 40;

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status, headers: { "Content-Type": "application/json" },
  });
}

function jwtClaims(token: string): any {
  try {
    const p = token.split(".")[1];
    return JSON.parse(atob(p.replace(/-/g, "+").replace(/_/g, "/")));
  } catch { return null; }
}

async function rest(path: string, init?: RequestInit): Promise<Response> {
  return fetch(`${SUPABASE_URL}/rest/v1/${path}`, {
    ...init,
    headers: {
      apikey: SERVICE_KEY,
      Authorization: `Bearer ${SERVICE_KEY}`,
      "Content-Type": "application/json",
      ...(init?.headers || {}),
    },
  });
}

async function restRows(path: string): Promise<any[] | null> {
  try {
    const r = await rest(path);
    if (!r.ok) {
      console.error(`${TAG} GET ${path} ${r.status}: ${(await r.text()).slice(0, 300)}`);
      return null;
    }
    return await r.json();
  } catch (e) {
    console.error(`${TAG} GET ${path} threw: ${e}`);
    return null;
  }
}

async function rpc(fn: string, args: unknown): Promise<{ ok: boolean; data: any; detail?: string }> {
  try {
    const r = await rest(`rpc/${fn}`, { method: "POST", body: JSON.stringify(args ?? {}) });
    const text = await r.text();
    if (!r.ok) {
      console.error(`${TAG} ${fn} failed ${r.status}: ${text.slice(0, 300)}`);
      return { ok: false, data: null, detail: text.slice(0, 300) };
    }
    return { ok: true, data: text ? JSON.parse(text) : null };
  } catch (e) {
    console.error(`${TAG} ${fn} threw: ${e}`);
    return { ok: false, data: null, detail: String(e).slice(0, 300) };
  }
}

async function discord(method: string, path: string, body?: unknown):
    Promise<{ ok: boolean; status: number | string; data: any; detail?: string }> {
  try {
    const r = await fetch(`${DISCORD}${path}`, {
      method,
      headers: { Authorization: `Bot ${BOT_TOKEN}`, "Content-Type": "application/json" },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    const text = await r.text();
    if (!r.ok) {
      console.error(`${TAG} Discord ${method} ${path} ${r.status}: ${text.slice(0, 300)}`);
      return { ok: false, status: r.status, data: null, detail: text.slice(0, 300) };
    }
    return { ok: true, status: r.status, data: text ? JSON.parse(text) : null };
  } catch (e) {
    console.error(`${TAG} Discord ${method} ${path} threw: ${e}`);
    return { ok: false, status: "unreachable", data: null, detail: String(e).slice(0, 300) };
  }
}

async function getSettings(): Promise<any | null> {
  const rows = await restRows("community_prompt_settings?id=eq.true&select=*");
  return rows?.[0] ?? null;
}

// The Discord message for an item. Polls are native Discord polls; everything else is plain text.
function buildMessage(p: any): any {
  if (p.kind === "poll") {
    const msg: any = {
      poll: {
        question: { text: String(p.body).trim() },
        answers: (p.poll_answers ?? []).map((t: string) => ({ poll_media: { text: String(t).trim() } })),
        duration: p.poll_hours ?? 144,
        allow_multiselect: !!p.poll_multiselect,
        layout_type: 1,
      },
      allowed_mentions: { parse: [] },
    };
    if (p.intro && String(p.intro).trim()) msg.content = String(p.intro).trim();
    return msg;
  }
  return { content: String(p.body).trim(), allowed_mentions: { parse: [] } };
}

async function postItem(p: any, settings: any, trigger: "schedule" | "manual"): Promise<Response> {
  const channelId = settings?.channel_id || "";
  const message = buildMessage(p);

  if (!BOT_TOKEN || !channelId) {
    console.log(`${TAG} DRY-RUN (${!BOT_TOKEN ? "no bot token" : "no channel set"}): ${JSON.stringify(message).slice(0, 500)}`);
    return json({ ok: true, posted: false, dryRun: true,
                  reason: !BOT_TOKEN ? "DISCORD_BOT_TOKEN not set" : "no channel set in the console",
                  prompt: p, message });
  }

  const sent = await discord("POST", `/channels/${channelId}/messages`, message);
  if (!sent.ok) {
    // 403 with code 50013 is a missing permission. For a poll that is usually Send Polls.
    return json({ error: "discord post failed", status: sent.status, detail: sent.detail }, 502);
  }
  const msg = sent.data;

  // A thread is opened on the message just sent. If that fails the message is still out there,
  // so the post is recorded anyway and the failure is reported, not hidden.
  let threadId: string | null = null;
  let threadWarning: string | undefined;
  if (p.kind === "thread") {
    const t = await discord("POST", `/channels/${channelId}/messages/${msg.id}/threads`, {
      name: String(p.thread_name || p.body).trim().slice(0, 100),
      auto_archive_duration: 10080,
    });
    if (t.ok) threadId = t.data?.id ?? null;
    else threadWarning = `message posted, thread not created (${t.status}): ${t.detail ?? ""}`.slice(0, 300);
  }

  const expires = msg.poll?.expiry ?? null;
  const rec = await rpc("community_prompt_record_post", {
    p_prompt_id: p.id,
    p_trigger: trigger,
    p_channel_id: channelId,
    p_message_id: msg.id,
    p_thread_id: threadId,
    p_poll_expires_at: expires,
  });
  if (!rec.ok) {
    // The message is live but unrecorded. Say so loudly: the item will look unposted and could be
    // picked again next week.
    return json({ ok: false, posted: true, recorded: false, messageId: msg.id,
                  error: "posted to Discord but could not record it", detail: rec.detail }, 500);
  }

  return json({ ok: true, posted: true, trigger, messageId: msg.id, channelId, threadId,
                pollExpiresAt: expires, ...rec.data, warning: threadWarning });
}

// Re-read recent polls and store their counts. Discord sends answer_counts only for answers that
// have votes, so every answer is listed with 0 first and the counts laid over it.
async function collect(onlyPostId?: string): Promise<any> {
  if (!BOT_TOKEN) return { ok: false, reason: "DISCORD_BOT_TOKEN not set" };
  const since = new Date(Date.now() - COLLECT_WINDOW_DAYS * 86400_000).toISOString();
  const filter = onlyPostId
    ? `id=eq.${encodeURIComponent(onlyPostId)}`
    : `kind=eq.poll&results_final=eq.false&posted_at=gte.${encodeURIComponent(since)}`;
  const posts = await restRows(`community_prompt_posts?${filter}&select=id,channel_id,message_id`);
  if (!posts) return { ok: false, reason: "could not read posts" };

  let updated = 0, finalized = 0, missing = 0, failed = 0;
  for (const post of posts) {
    const r = await discord("GET", `/channels/${post.channel_id}/messages/${post.message_id}`);
    let patch: any;
    if (r.ok && r.data?.poll) {
      const poll = r.data.poll;
      const counts = new Map<number, number>();
      for (const c of poll.results?.answer_counts ?? []) counts.set(c.id, c.count ?? 0);
      const answers = (poll.answers ?? []).map((a: any) => ({
        answer_id: a.answer_id,
        text: a.poll_media?.text ?? "",
        count: counts.get(a.answer_id) ?? 0,
      }));
      const fin = !!poll.results?.is_finalized;
      patch = { results: { is_finalized: fin, answers }, results_final: fin,
                results_checked_at: new Date().toISOString() };
      if (fin) finalized++;
    } else if (r.status === 404) {
      // The message was deleted in Discord. Nothing left to read; stop asking.
      patch = { results_final: true, results_checked_at: new Date().toISOString() };
      missing++;
    } else {
      failed++;
      continue;
    }
    const w = await rest(`community_prompt_posts?id=eq.${post.id}`, {
      method: "PATCH", body: JSON.stringify(patch), headers: { Prefer: "return=minimal" },
    });
    if (w.ok) updated++; else failed++;
  }
  return { ok: true, checked: posts.length, updated, finalized, missing, failed };
}

Deno.serve(async (req) => {
  const url = new URL(req.url);
  const op = url.searchParams.get("op") || "preview";

  const token = (req.headers.get("Authorization") || "").replace(/^Bearer\s+/i, "");
  if (jwtClaims(token)?.role !== "service_role") return json({ error: "forbidden" }, 403);

  if (op === "check") {
    const settings = await getSettings();
    const out: any = {
      ok: true,
      botToken: BOT_TOKEN ? "set" : "MISSING",
      channelId: settings?.channel_id ? "set" : "MISSING",
      enabled: !!settings?.enabled,
    };
    if (BOT_TOKEN && settings?.channel_id) {
      const r = await discord("GET", `/channels/${settings.channel_id}`);
      out.discordStatus = r.status;
      if (r.ok) {
        out.channel = { id: r.data.id, name: r.data.name, guildId: r.data.guild_id, type: r.data.type };
        // A 200 proves the token works and the bot can SEE the channel. It does not prove Send
        // Messages, Send Polls or Create Public Threads, which cannot be tested without posting.
        out.note = "bot can see this channel; Send Messages / Send Polls / Create Public Threads are not provable without posting";
      } else {
        out.detail = r.detail;
      }
    }
    return json(out);
  }

  if (op === "collect") return json(await collect());

  if (op === "end") {
    const postId = url.searchParams.get("post") || "";
    if (!postId) return json({ error: "?post= required" }, 400);
    if (!BOT_TOKEN) return json({ error: "DISCORD_BOT_TOKEN not set" }, 400);
    const rows = await restRows(`community_prompt_posts?id=eq.${encodeURIComponent(postId)}&select=*`);
    const post = rows?.[0];
    if (!post) return json({ error: "post not found" }, 404);
    if (post.kind !== "poll") return json({ error: "not a poll" }, 400);
    const r = await discord("POST", `/channels/${post.channel_id}/polls/${post.message_id}/expire`);
    // A 400 here usually means the poll has already ended; either way, mark it ended locally.
    if (!r.ok && r.status !== 400) {
      return json({ error: "discord could not end the poll", status: r.status, detail: r.detail }, 502);
    }
    const m = await rpc("community_prompt_mark_ended", { p_post_id: postId });
    if (!m.ok) return json({ error: "ended on Discord but not recorded", detail: m.detail }, 500);
    const c = await collect(postId);
    return json({ ok: true, ended: true, discordStatus: r.status, collect: c });
  }

  if (op === "preview") {
    const at = url.searchParams.get("at");
    const pick = await rpc("community_prompt_pick", at ? { p_at: at } : {});
    if (!pick.ok) return json({ error: "pick failed", detail: pick.detail }, 500);
    const prompt = pick.data?.prompt;
    return json({ ok: true, preview: true, pick: pick.data, message: prompt ? buildMessage(prompt) : null });
  }

  if (op === "post_now") {
    const settings = await getSettings();
    if (!settings) return json({ error: "could not read settings" }, 500);
    const id = url.searchParams.get("id");
    let prompt: any = null;
    if (id) {
      const rows = await restRows(`community_prompts?id=eq.${encodeURIComponent(id)}&select=*`);
      prompt = rows?.[0] ?? null;
      if (!prompt) return json({ error: "item not found" }, 404);
    } else {
      const pick = await rpc("community_prompt_pick", {});
      if (!pick.ok) return json({ error: "pick failed", detail: pick.detail }, 500);
      prompt = pick.data?.prompt ?? null;
      if (!prompt) return json({ ok: true, posted: false, reason: "nothing is eligible right now" });
    }
    return await postItem(prompt, settings, "manual");
  }

  if (op === "post") {
    // Counts first, so last week's poll has its final numbers in the console by the time a new
    // one goes out. A failure here never blocks the post.
    const collected = await collect().catch((e) => ({ ok: false, reason: String(e) }));

    const settings = await getSettings();
    if (!settings) return json({ error: "could not read settings" }, 500);
    if (!settings.enabled) {
      return json({ ok: true, posted: false, reason: "scheduled posting is off", collected });
    }

    const skip = await rpc("community_prompt_consume_skip", {});
    if (!skip.ok) return json({ error: "could not read skip flag", detail: skip.detail }, 500);
    if (skip.data === true) {
      return json({ ok: true, posted: false, reason: "skipped this week from the console", collected });
    }

    const pick = await rpc("community_prompt_pick", {});
    if (!pick.ok) return json({ error: "pick failed", detail: pick.detail }, 500);
    const prompt = pick.data?.prompt;
    if (!prompt) {
      return json({ ok: true, posted: false, reason: "nothing eligible this week", pick: pick.data, collected });
    }
    return await postItem(prompt, settings, "schedule");
  }

  return json({ error: `unknown op '${op}'` }, 400);
});
