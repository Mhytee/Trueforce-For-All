// Today's health facts for the anonymous usage ping (see Core's UsageHealth for
// what each one means and why they exist).
//
// Why a report of its own rather than riding the daily ping alone: the daily
// ping fires two minutes after SimHub starts and then not again until the next
// UTC day. An install that is only ever seen on one day, the exact case these
// facts exist to explain, would report only its first two minutes, before
// anyone has launched a game. So the state is sampled every few seconds, and a
// short report goes out whenever it changes. Every fact only moves one way
// within a day, so a day produces a handful of reports at most, plus one per
// event lighting count band climbed (seven bands each, three counts, and at
// least 30 s between reports).
//
// Same gates as the daily ping (ShareUsageStats on, the plugin not switched
// Off), same anonymous transport, same server function. Nothing here is
// persisted: a restart on the same day starts from nothing and the server keeps
// the union of what it was told.

using System;
using System.Threading;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        private readonly UsageHealth _usageHealth = new UsageHealth();
        private readonly object _usageHealthLock = new object();
        private System.Threading.Timer _usageHealthTimer;
        // "day|json" the server confirmed it stored.
        private string _usageHealthReported;
        private DateTime _usageHealthLastSendUtc = DateTime.MinValue;

        // Latches the hot paths set and the sampler consumes. Consumed rather than
        // read, so a latch set yesterday cannot count toward today.
        private volatile bool _usageFxSeen;
        private volatile bool _usagePanelSeen;

        // Below this a sample is the silence floor or rounding, not something a
        // hand could feel. EngineLoop zeroes anything under 3e-4 already.
        private const float UsageFxThreshold = 0.002f;
        private static readonly TimeSpan UsageHealthSample  = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan UsageHealthMinGap  = TimeSpan.FromSeconds(30);

        private void StartUsageHealth()
        {
            try
            {
                _usageHealthTimer = new System.Threading.Timer(
                    _ => SampleUsageHealth(), null, UsageHealthSample, UsageHealthSample);
            }
            catch { /* never fatal to boot */ }
        }

        private void StopUsageHealth()
        {
            try { _usageHealthTimer?.Dispose(); } catch { }
            _usageHealthTimer = null;
        }

        /// <summary>Called by the settings panel each time it becomes visible.</summary>
        internal void NoteUsagePanelShown() => _usagePanelSeen = true;

        /// <summary>Hot path (the sample sink). Only runs until the first
        /// non-silent sample of the sampling interval, then the latch short-circuits it.</summary>
        private void NoteUsageFx(float[] samples, int count)
        {
            if (samples == null) return;
            int n = Math.Min(count, samples.Length);
            for (int i = 0; i < n; i++)
            {
                float v = samples[i];
                if (v > UsageFxThreshold || v < -UsageFxThreshold) { _usageFxSeen = true; return; }
            }
        }

        /// <summary>The update check's latest result as a wire value, or null when
        /// no check has finished yet.</summary>
        private string UsageUpdateResult()
        {
            var u = _updateChecker;
            if (u == null) return null;
            if (!string.IsNullOrEmpty(u.LastError)) return UsageHealth.UpdFailed;
            if (u.IsUpdateAvailable) return UsageHealth.UpdAvailable;
            var all = u.AllReleases;
            return all != null && all.Count > 0 ? UsageHealth.UpdCurrent : null;
        }

        /// <summary>The current health JSON for the daily ping, or null when
        /// nothing has happened today. Also returns the "day|json" key the
        /// receipt commits.</summary>
        private string UsageHealthForPing(out string key)
        {
            key = null;
            lock (_usageHealthLock)
            {
                string json = _usageHealth.ToJson();
                if (_usageHealth.Day == null || json == "{}") return null;
                key = _usageHealth.Day + "|" + json;
                return json;
            }
        }

        private void CommitUsageHealth(string key, TelemetryReceipt receipt)
        {
            if (key == null || receipt == null || !receipt.HealthStored) return;
            lock (_usageHealthLock) _usageHealthReported = key;
        }

        private void SampleUsageHealth()
        {
            try
            {
                if (_shuttingDown || Settings == null || _telemetryClient == null) return;
                if (!Settings.ShareUsageStats) return;
                if (StoredMasterMode == TrueforceMasterMode.Off) return;

                bool fx = _usageFxSeen;    if (fx)    _usageFxSeen = false;
                bool panel = _usagePanelSeen; if (panel) _usagePanelSeen = false;
                string tap = null;
                var t = _ffbTap;
                if (t != null) tap = t.StatusState.ToString();

                string key, json;
                DateTime now = DateTime.UtcNow;
                lock (_usageHealthLock)
                {
                    _usageHealth.Observe(UsageDayKey(now),
                        stream: StreamStatusOk,
                        game:   !string.IsNullOrEmpty(_usageGameName),
                        data:   !string.IsNullOrEmpty(_currentGameName),
                        fx:     fx,
                        panel:  panel,
                        tap:    tap,
                        upd:    UsageUpdateResult(),
                        evSaves:    Interlocked.Read(ref _evWrites[EvCountSaves]),
                        evSwitches: Interlocked.Read(ref _evWrites[EvCountSwitch]),
                        evHolds:    Interlocked.Read(ref _evWrites[EvCountHold]));
                    json = _usageHealth.ToJson();
                    if (json == "{}") return;
                    key = _usageHealth.Day + "|" + json;
                    if (string.Equals(key, _usageHealthReported, StringComparison.Ordinal)) return;
                    // A short gap between reports, so the burst of flips at a game's
                    // start becomes one report. A send that never got a receipt is
                    // simply retried after the gap.
                    if (now - _usageHealthLastSendUtc < UsageHealthMinGap) return;
                    _usageHealthLastSendUtc = now;
                }

                EnsureAnalyticsAnonId();
                string anonId = (Settings.AnalyticsAnonId ?? "").Trim();
                if (anonId.Length == 0) return;
                SimHub.Logging.Current.Info("[TF4ALL] Usage health: " + json);
                string sentKey = key;
                // Health only: no game, no snapshot, no game-days, no presets. The
                // server keeps those as they are (it coalesces nulls) and merges the
                // health facts into today's row.
                _telemetryClient.SendPing(anonId, CurrentVersionString(),
                    Settings.LastUsedWheel, null, null, null, null,
                    UsageLanguage.UiLang(), UsageLanguage.FmtLang(),
                    (Settings.FirstInstalledVersion ?? "").Trim(),
                    healthJson: json,
                    onSent: receipt => CommitUsageHealth(sentKey, receipt));
            }
            catch { /* the sampler must never disturb anything */ }
        }
    }
}
