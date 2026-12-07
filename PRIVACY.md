# Privacy Policy

**Trueforce For All** (the SimHub plugin). Effective 2026-12-06.

## The short version

Community features are on by default and need no account: the plugin
fetches crowd-sourced car data and shares back the values you tune, without
your name. Anonymous usage statistics are also on by default. Each has its
own switch in Settings. Signing in is optional and needs only an email
address. Your game telemetry never leaves your PC.

## Who runs this

Trueforce For All is developed and operated by **Mhytee**, an individual,
who is the data controller for the online features.
Privacy questions and requests: **mhytee@gmail.com**.

## What runs by default

The welcome screen says so on first use. By default the plugin:

- fetches community car data for the car you are driving (the request
  carries only the game and car id);
- fetches rev-light data for that car from the Lovely Sim Racing dataset, a
  public repository on GitHub (again only the game and car id);
- submits car data you tune (see Community car data);
- fills the leaderboards in Initial D: Arcade Stage 8 Infinity while that
  game runs (see Arcade leaderboards);
- fetches the in-app message of the day and checks GitHub for updates;
- reports anonymous usage statistics (see Anonymous usage statistics).

The "Enable community features (online)" switch in Settings stops most of
this. The update check and the usage statistics have their own switches.
Your presets stay on your PC, and your game telemetry drives the wheel in
real time and is never uploaded.

## What each online feature collects

### Signing in

- **Email address.** Used to sign you in (a one-time code, no password) and
  for messages about your account or the service, such as backup expiry
  warnings. Sent through Resend, our email provider.
- **Sessions.** Each signed-in device stores a session with its IP address,
  user agent, Windows device name, wheel model, plugin version, and
  last-active time. You can see and revoke them under Account settings.
- **Device code.** Each session also records a one-way code derived from
  your Windows installation ID and Windows username, to make ban evasion
  harder. It cannot be reversed into your username. A ban covers every
  device code the banned account used, which can affect other accounts on
  the same Windows user account.

### Community presets, packs, and custom engines

- Anything you **share** is published to signed-in users with your
  **username**, the content, its name and description, and the plugin
  version that uploaded it.
- **Votes** are stored against your account and shown to others only as
  totals. **Downloads** are recorded per account, since only people who
  downloaded something can vote on it.
- Uploads, votes, and submissions also store a **hashed form of your IP
  address** for abuse investigation. The hash is a stable fingerprint, so
  treat it as pseudonymous rather than anonymous.

### Community car data (car facts)

On by default, no account needed. When you set or correct a car fact
(engine layout, redline, car name), the value is submitted so other
drivers' wheels behave correctly. "Share my car data with the community" in
Settings turns this off. Others see only anonymous totals.

- **Signed in**: stored with your account id for de-duplication and
  achievements, and anonymized if you delete the account.
- **Not signed in**: stored with a random id the plugin generates and a
  hashed IP. Nothing links it to you, so data export and account deletion
  cannot reach it.

### Arcade leaderboards (Initial D: Arcade Stage 8 Infinity)

Under "Arcade leaderboards" in Settings, and off when community features are
off.

**Filling the game's boards** is on by default and needs no account. The
plugin downloads community times and TeknoParrot's public high-score board
and shows them in the game. That board is cached on this PC, so the public
names on it are stored locally. Records in your own save are read to rank
them, never uploaded.

**Sending your times** needs you signed in, is on by default once you are,
and the first time shows a notice with a button to turn it off. Each Time
Attack run you drive with the plugin running sends the course and
direction, the car and its tuning level, your times, the plugin version,
and your account id and username. Your username appears on other players'
boards and in a weekly summary on the community Discord, which never links
it to a Discord account. Deleting your account deletes your times; record
events that mention you stay, without your name.

### Cloud backup (supporters)

Your settings file is stored in a private slot only your account can read.
It is not end-to-end encrypted, so the operator and Supabase can
technically access it. If supporter status lapses, the backup is kept for 2
years, with warning emails before removal, then deleted. Deleting your
account deletes it within about a day.

### Linking Discord

Stores your Discord user id and username, to grant matching roles in the
community server and, if the bot is configured, add you to it. Unlink any
time from the Account tab.

### Linking Patreon

Stores your Patreon user id and name to verify supporter status.
Separately, the supporters wall lists active patrons by first name and last
initial (for example "Caleb P."). Email to be taken off it.

### Reporting content

A report, with any note you add, goes to a private Discord moderation
channel without your identity. The report is stored on your account,
included in your data export, and deleted with your account. Moderation
actions on your content leave a notice you can see and appeal in the
plugin.

### Update checks

The plugin asks GitHub for the latest release, and downloads installers
from GitHub when you choose to update. GitHub sees the request like any web
request (your IP address, and a user agent with the plugin version). No
account information is sent. Configurable, and can be turned off, in
Settings.

### Anonymous usage statistics

On by default and anonymous. "Share anonymous usage statistics" in Settings
turns it off, and off means nothing is sent. A report contains:

- a random id the plugin creates, not derived from your hardware or
  identity and separate from the car-data id;
- the plugin version, and the version this copy first ran;
- your wheel model, the games you play, and your settings;
- which features you use and how much;
- whether the plugin worked that day: whether the wheel connected, a game
  sent data, effects played, force feedback capture worked, the update
  check succeeded, and the plugin's page was opened;
- the languages of your Windows display and regional format as two-letter
  codes such as "en" or "de", with no region.

It never contains your name, email, account, or anything you type, and
your IP address is not stored with it. The full report is sent at most once
a day, plus a short one when the checks above change.

Why: to see how many people use the plugin, which features and settings
matter, which languages to translate it into, and what goes wrong for
people who stop using it. The lawful basis for EU and UK users is
legitimate interest.

## Who processes the data

| Service | Role |
|---|---|
| Supabase | Hosts the database, sign-in, file storage, and server functions (traffic fronted by Cloudflare). Keeps request and sign-in logs for a limited period. |
| Resend | Delivers sign-in codes and account emails. Keeps delivery logs per its own policy. |
| Discord | Receives role grants and moderation-channel messages. |
| Patreon | Confirms supporter status when you link, and provides the patron list for the supporters wall. |
| GitHub | Serves update checks, downloads, the Lovely Sim Racing dataset, and this repository. |
| TeknoParrot | Serves the public Initial D: Arcade Stage 8 Infinity high-score page. Sees the request like any web request; no account information is sent. |

There is no advertising, no third-party analytics, and no sale or sharing
of data beyond the services listed above.

## How long data is kept

| Data | Kept |
|---|---|
| Account (email, profile, links, entitlements) | Until you delete the account |
| Sessions and device metadata | Until sign-out, expiry, revoke, or account deletion |
| Shared presets, packs, engines | Until you delete them; they survive account deletion but lose your name |
| Votes and car facts | Signed-in ones anonymized on account deletion (attribution replaced, hashed IP redacted); signed-out car facts are unattributed from the start |
| Hashed IPs on your content | While the content exists; redacted on account deletion |
| Cloud backup | While supported, plus 2 years after supporter status lapses; deleted on account deletion |
| Arcade lap times | Until you delete the account; leaderboard events naming you survive but lose your name |
| Device ban records | For the ban duration; permanent bans persist |
| Anonymous usage statistics | Kept as anonymous statistics; not covered by data export or account deletion, since nothing links them to an account |
| Platform logs (Supabase, Resend) | A limited period, per those providers |

## Your controls

All in the plugin's Account tab:

- **Export my data**: a JSON file with your email, profile, uploads, votes,
  submissions, arcade lap times, download history, sessions (including
  their device codes), linked accounts, supporter status, reports you have
  filed, and any moderation notices.
- **Delete account**: removes the account, email, sessions, links, download
  history, cloud backup, and arcade lap times. Presets you shared stay
  published without your name; copies people already downloaded keep the
  name they had. Your votes and car facts are anonymized and their hashed
  IPs redacted.
- **Session list**: revoke any device, or sign out everywhere else.
- **Unlink** Discord or Patreon at any time.

Anything else (including supporters wall removal or questions about a ban
record): email **mhytee@gmail.com**.

If you are in the EU/UK: the lawful bases are consent (signing in and each
account feature), contract (operating the account you asked for), and
legitimate interest (anti-abuse, the default community car-data exchange,
and the anonymous usage statistics, none of which involve account data).
You also have the right to complain to your local data protection
authority.

## Children

The online features are not directed at children under 16.

## Changes

This policy lives in the project repository, so its full history is
public. Each installer update refreshes the copy of this file in the
install folder, and changes to the legal text re-show the notice pages on
the next update.
