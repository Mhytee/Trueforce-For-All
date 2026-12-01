-- 0152: starter content for the community posts (0151). EVERY ROW IS A DRAFT (enabled = false):
-- nothing here can post until the owner reads it in the Community Console and ticks Approved.
-- Idempotent by label, so re-running never duplicates, and an edited row is never overwritten.

insert into public.community_prompts
    (placement, kind, label, body, poll_answers, poll_multiselect, poll_hours, thread_name,
     cooldown_days, announce_in_app, enabled, notes)
select v.*
  from (values
    -- ---- polls (pool) -----------------------------------------------------------------------
    ('pool'::text, 'poll'::text, 'Where people found us'::text,
     'Where did you first hear about Trueforce For All?'::text,
     array['GitHub', 'Nexus Mods', 'GTPlanet', 'OverTake', 'YouTube', 'Reddit',
           'A search engine', 'A friend or another Discord', 'Somewhere else']::text[],
     false, 144, null::text, 180, false, false,
     'Runs about twice a year so the answers show which channels bring people in. Pin it for the first week.'::text),

    ('pool', 'poll', 'Game this month',
     'What are you mostly driving this month?',
     array['Assetto Corsa', 'Assetto Corsa EVO', 'Assetto Corsa Competizione', 'iRacing',
           'Le Mans Ultimate', 'RaceRoom', 'Forza Horizon', 'Forza Motorsport', 'ETS2 or ATS',
           'Something else'],
     true, 144, null, 56, false, false,
     'Multiple answers allowed.'),

    ('pool', 'poll', 'Keep one effect',
     'If you could keep only one effect, which would it be?',
     array['Engine pulse', 'Rev limiter', 'Gear shift', 'Road bumps', 'Curb thump',
           'Lockup judder', 'ABS click', 'Traction loss', 'Axle slip', 'Collision'],
     false, 144, null, 120, false, false, null),

    ('pool', 'poll', 'Time with TF4ALL',
     'How long have you been using Trueforce For All?',
     array['Under a month', '1 to 3 months', '3 to 6 months', 'Since the early days'],
     false, 144, null, 180, false, false, null),

    ('pool', 'poll', 'Preset sharing',
     'Have you shared a preset to the community library?',
     array['Yes', 'Not yet, but I plan to', 'No, I keep mine to myself', 'I did not know I could'],
     false, 144, null, 120, false, false, null),

    -- ---- discussion prompts (pool) -----------------------------------------------------------
    ('pool', 'prompt', 'Rig nudge',
     'Have not shown off your setup yet? Post a photo of your rig in the rig showcase channel. Full cockpit or a wheel clamped to a desk, it all counts.',
     null, false, 144, null, 60, false, false,
     'Replace "the rig showcase channel" with <#channel-id> so Discord turns it into a link.'),

    ('pool', 'prompt', 'Best combo',
     'Which car and game feels best through the wheel right now? Share the combo, and if your preset is in the community library, say which one.',
     null, false, 144, null, 60, false, false, null),

    ('pool', 'prompt', 'Biggest setting change',
     'Which setting change made the biggest difference to how your wheel feels? Tell us the setting and what it changed.',
     null, false, 144, null, 90, false, false, null),

    ('pool', 'prompt', 'First time feeling it',
     'What did you feel through the wheel for the first time with TF4ALL? A curb, a gear change, the engine settling at idle?',
     null, false, 144, null, 120, false, false, null),

    ('pool', 'prompt', 'Next game',
     'Which game should get more attention next, and what feels missing in it today?',
     null, false, 144, null, 90, false, false, null),

    -- ---- threads (pool) ----------------------------------------------------------------------
    ('pool', 'thread', 'Feature wishlist',
     'Feature wishlist time. Post one idea per message in the thread, and add a thumbs up to the ideas you want too, so the popular ones stand out.',
     null, false, 144, 'Feature wishlist', 42, false, false, null),

    ('pool', 'thread', 'Bug check',
     'Bug check: is anything acting up lately? A buzz that should not be there, an effect that went quiet, a game that stopped responding. Post the game, your wheel, and what you felt in the thread.',
     null, false, 144, 'Bug check', 42, false, false, null),

    -- ---- one-offs (queue) --------------------------------------------------------------------
    ('queue', 'prompt', 'Wheel roles are live',
     'New: wheel roles. Pick yours under Channels & Roles, so when a build needs testing on a specific wheel, the right people get the ping.',
     null, false, 144, null, 90, false, false,
     'One-off. Good for the first or second week.'),

    ('queue', 'poll', 'Steering rotation feedback',
     'How is the new per-car steering rotation working for you?',
     array['Works great', 'Works, but needs tuning', 'Did not work on my wheel', 'Have not tried it yet'],
     false, 144, null, 90, true, false,
     'Set Not before to about a week after 0.5.1 ships. Has the in-app alert on, since plugin users outside the Discord are the ones to hear from.')
  ) as v(placement, kind, label, body, poll_answers, poll_multiselect, poll_hours, thread_name,
         cooldown_days, announce_in_app, enabled, notes)
 where not exists (select 1 from public.community_prompts p where p.label = v.label);
