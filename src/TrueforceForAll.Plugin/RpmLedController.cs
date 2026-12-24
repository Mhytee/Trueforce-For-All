// Owns the WheelLedChannel and decides when/what to push to the rim LEDs.
//
// Two gates feed OnFrame (both computed in TrueforcePlugin.DataUpdate):
//   * Mode B: rev lights whenever Telemetry Based FFB is armed and the FFB
//     tap PROVES the game's own FFB quiet (fail-closed). User-toggleable via
//     TrueforceSettings.ModeBRevLightsEnabled (default on) for games that
//     drive the wheel's lights natively.
//   A second, iRacing-specific gate rode an external FFB handoff that has
//   been removed; native iRacing telemetry FFB will bring its own.
//
// The HID++ channel open is a probe (enumerate + getFeature with timeouts) so
// it can take a beat; it runs once on a background task, never on SimHub's
// DataUpdate thread. Live updates are bucket-quantized and rate-limited so we
// only hit the wheel when the visible bar actually changes.

using System;
using System.Threading;
using System.Threading.Tasks;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public sealed class RpmLedController : IDisposable
    {
        private readonly Action<string> _log;
        private readonly WheelLedChannel _channel;

        /// <summary>The underlying HID++ channel, for read-only diagnostics that
        /// need to question the wheel directly (the slot-feature probe).</summary>
        public WheelLedChannel Channel => _channel;

        private int _openState;        // 0=idle 1=opening 2=open-ok 3=open-failed
        private int _openFails;        // completed failed open attempts (auto path only)
        private long _nextOpenRetryMs; // no automatic re-probe before this
        private const int OpenRetryCooldownMs = 30_000;
        private const int OpenMaxAttempts = 5;
        private int _lastBucket = -1;  // last LED count pushed (0..10), -1 = none
        private bool _lastRedline;

        /// <summary>When the current redline burst began, so the flash can be
        /// ANCHORED to it rather than to the wall clock. Zero means not at
        /// redline.</summary>
        private long _redlineStartMs;
        private long _lastPushTicks;
        /// <summary>Who currently owns the strip. One token instead of a pair of
        /// booleans that had to be read together: every guard used to spell out
        /// its own combination of them, and each time one was wrong it showed up
        /// as a separate bug (a pattern pick refused mid-preview, a preview
        /// dropped mid-pick). Priority runs None, then Preview, then Test.</summary>
        private volatile int _owner;      // OwnerNone / OwnerPreview / OwnerTest
        private volatile bool _testing;   // mirrors _owner != OwnerNone for the status poll
        private volatile string _testStatus = "";
        /// <summary>Bumped by every preview so a running one can tell it has been
        /// superseded and stand down.</summary>
        private volatile int _previewGen;
        private const int OwnerNone = 0, OwnerPreview = 1, OwnerTest = 2;

        /// <summary>The Test sweep is a hardware check the user asked for and is
        /// watching, so it keeps the strip until it ends. A preview exists only
        /// to show a pick, so it gives way to the next one.</summary>
        private bool TestOwnsLeds => _owner == OwnerTest;

        /// <summary>Bumped by every deliberate lighting action so a pending
        /// auto-off knows it has been superseded and stands down.</summary>
        private volatile int _holdGen;

        /// <summary>Bumped by each test sweep and by AbandonWheel, so a running
        /// test can be told to stop. Its loops used to ride _channel.IsReady alone,
        /// which nothing clears, so nothing could interrupt an ~11 second sweep.</summary>
        private volatile int _testGen;

        private void TakeStrip(int owner) { _owner = owner; _testing = owner != OwnerNone; }
        private void DropStrip()          { _owner = OwnerNone; _testing = false; }

        // Don't pound the wheel: at most ~50 Hz, and only when the visible
        // state changed. A full rev sweep is ~10 discrete steps so this is
        // plenty smooth while keeping HID++ traffic minimal.
        private const long MinPushIntervalMs = 20;

        public RpmLedController(Action<string> log)
        {
            _log = log ?? (_ => { });
            _channel = new WheelLedChannel(_log);
        }

        public bool IsReady => _channel.IsReady;
        public bool IsTesting => _testing;

        /// <summary>True while the gate is open and frames are being pushed,
        /// i.e. the live bar itself will render a pattern change and a
        /// preview sweep would only interrupt it.</summary>
        public bool IsDriving => _lastBucket != -1 && _channel.IsReady;

        /// <summary>The live bar is actually LIT, so a preview would fight
        /// something the user can see.
        ///
        /// Not the same question as IsDriving, which only means a level has been
        /// pushed at least once since the gate opened. Sitting in a car at idle
        /// pushes level 0, so IsDriving is true while the strip is dark, and
        /// gating the preview on it meant switching pattern in the pits gave a
        /// flicker and then nothing: the write repainted, the live bar reasserted
        /// zero, and the user never saw what they picked.</summary>
        public bool LiveBarIsLit => _lastBucket > 0 && _channel.IsReady;
        // The open state used to append WheelLedChannel.ResolvedInfo, i.e. the
        // HID++ feature index and the device path. That is log material, not
        // panel material, and the log already carries the same string from the
        // open itself ("[RPM-LED] resolved ..."). Same change as the OLED
        // status one section down the tab.
        public string Status =>
            _testing          ? _testStatus
          : _openState == 2 ? "open"
          : _openState == 3 ? "channel not found (see log)"
          : _openState == 1 ? "opening…"
          : "idle";

        /// <summary>Called every telemetry frame. <paramref name="gateOpen"/>
        /// is the iRacing + setting-enabled gate. Off-gate releases the LEDs
        /// once (so a stale bar doesn't linger) and does nothing else.</summary>
        /// <summary>Optional per-car fill curve. Given the raw revs and this
        /// wheel's step count, returns the level to light, or null to say nothing
        /// about this frame. Set by the plugin when the active car has published
        /// rev-light data and the user has turned that on; null the rest of the
        /// time, which leaves every existing behaviour untouched.
        ///
        /// Takes revs rather than the percentage because the whole point is the
        /// car's own switch-on RPMs: a percentage has already been flattened
        /// through somebody else's rev-band model and cannot be un-flattened.</summary>
        public Func<double, int, int?> LevelCurve { get; set; }

        /// <summary>Half-period of the redline flash in milliseconds, i.e. how
        /// long the bar stays on before it goes off. 185 ms (about 2.7 Hz) is the
        /// default and matches iRacing's shift blink.
        ///
        /// Set from the active car's own published blink rate when it has one, so
        /// a car that flashes fast flashes fast here. Unlike the pulse rate this
        /// is an exact match for the published figure: it IS the redline blink.</summary>
        public int RedlineBlinkHalfMs { get; set; } = 185;

        /// <summary>Whether the redline FLASHES at all.
        ///
        /// A third state, and it has to be: the published data distinguishes
        /// "blinks every N ms" from "does not blink", and 470 of its 717 cars are
        /// the second. Folding that into the rate meant zero read as "no rate
        /// given, use the default", so a car the data explicitly says holds
        /// steady flashed at iRacing's 2.7 Hz. A Formula Vee whose real dash does
        /// not flash flashed on the rim.
        ///
        /// True for anything we have no data about, which keeps every uncovered
        /// car exactly as it was.</summary>
        public bool RedlineBlinks { get; set; } = true;

        /// <summary>The level most recently computed, whether or not it reached
        /// the wheel. The dash mirror reads this: it wants what the strip WOULD
        /// show, including in games where nothing is written to the hardware.</summary>
        public int LastLevel { get; private set; }

        /// <summary>How many levels <see cref="LastLevel"/> is counted in: the
        /// wheel's own strip length once the channel has resolved one, else the
        /// family default of ten. Published beside the level so a mirror scales
        /// to the same bar we do rather than assuming ten and drawing a G923's
        /// full strip as a half-full one.</summary>
        public int MirrorSteps => _channel.StripLength;
        public byte RevFeatureIndex => _channel.RevFeatureIndex;
        /// <summary>Level writes WE have put on the wire, for telling our own
        /// traffic apart from a game's when reading the tap's count.</summary>
        public long LevelWritesIssued => _channel.LevelWritesIssued;

        /// <summary>Hold the level pushes off the wire for a moment, without
        /// stopping the level being computed.
        ///
        /// Event lighting rewrites the showing slot from its own worker, and that
        /// write holds the channel for about 13 ms. A level push arriving in that
        /// window would block the telemetry thread on the channel's lock for the
        /// rest of it. Skipping the push costs nothing: the write leaves the
        /// strip at the current level, and the next frame pushes whatever
        /// changed in between.</summary>
        public volatile bool SuspendPushes;

        public void OnFrame(double rpmPercent, double rpms, double maxRpm, bool redline, bool gateOpen)
        {
            if (_testing) return;   // test sweep owns the LEDs while it runs

            // Decide the level FIRST, before any of the gates below, because the
            // dash mirror wants what the strip WOULD show and none of those gates
            // are about what it should read. They are about whether we may touch
            // the wheel.
            int level = ComputeLevel(rpmPercent, redline, rpms, _channel.StripLength);
            LastLevel = level;

            if (!gateOpen) { ReleaseStrip(); return; }

            if (!EnsureOpening()) return;
            if (!_channel.IsReady) return;

            if (SuspendPushes) return;
            // The flash, not the raw flag: across a limiter cut the flash keeps
            // running (ComputeLevel), and its edges there are flash edges.
            Commit(level, _inFlash, force: false, NowMs());
        }

        /// <summary>Drive the bar from something that is not the revs, given as
        /// a fraction: same write path, same pattern, a different number.
        /// <paramref name="level01"/> is 0..1 and is scaled to this wheel's own
        /// strip (ten steps on a G PRO or RS50, five on a G923).
        ///
        /// This is the audio meter's entry point. A sweep already knows the step
        /// it wants and uses <see cref="OnAmbientLevel"/> directly.</summary>
        public void OnAmbientFrame(double level01, bool gateOpen)
        {
            if (double.IsNaN(level01)) level01 = 0;
            int steps = _channel.StripLength;
            OnAmbientLevel((int)Math.Floor(level01 * steps + 0.5), gateOpen);
        }

        /// <summary>Drive the bar from something that is not the revs, given in
        /// whole levels.
        ///
        /// None of these signals has a redline, so the flash is off here, and
        /// the rev ramp's hysteresis latch is dropped: that latch exists to stop
        /// telemetry jitter flickering the bar around one boundary, and applying
        /// it to a signal that is SUPPOSED to move every frame would only make
        /// it sticky. The push-rate limit in Commit still holds the wire traffic
        /// down.</summary>
        public void OnAmbientLevel(int level, bool gateOpen)
        {
            if (_testing) return;   // test sweep owns the LEDs while it runs

            // Same order as OnFrame: the level is decided before any gate,
            // because the dash mirror wants what the strip WOULD show.
            int steps = _channel.StripLength;
            if (level < 0) level = 0; else if (level > steps) level = steps;
            LastLevel = level;
            // Neither latch belongs to this signal. Clearing them also means
            // handing the bar back to the revs starts from the revs, rather
            // than from wherever the meter happened to leave the ramp.
            _hystLevel = -1;
            _redlineStartMs = 0;
            _inFlash = false;

            if (!gateOpen) { ReleaseStrip(); return; }

            if (!EnsureOpening()) return;
            if (!_channel.IsReady) return;

            if (SuspendPushes) return;
            Commit(level, redline: false, force: false, nowMs: NowMs());
        }

        /// <summary>Release the wheel when the gate closes (game switch, pause,
        /// Mode B disarm). Clear() also STOPS the keepalive thread, so we stop
        /// writing entirely and whatever drives this game's LEDs natively (or
        /// SimHub) has the wheel to itself. Fires on any prior drive, not just
        /// level > 0: leaving during the redline flash's off-phase (last level
        /// 0) must still stop the keepalive, else it keeps resending 0 and
        /// fights the native writer. Once cleared (_lastBucket = -1) this
        /// no-ops.</summary>
        private void ReleaseStrip()
        {
            if (_lastBucket != -1 && _channel.IsReady)
            {
                try { _channel.Clear(); } catch { }
            }
            _lastBucket = -1;
        }

        private int _hystLevel = -1;

        /// <summary>What the bar should read right now, in whole levels. No
        /// hardware, no rate limit, no write: only the latch the hysteresis
        /// needs.
        ///
        /// Split out of the old Push so the dash mirror can have the number in
        /// the frames where we are not allowed to touch the wheel. It used to be
        /// a by-product of the write, which meant every early return in OnFrame
        /// froze the mirror at whatever had last reached the wheel: a closed
        /// gate held the on-screen strip lit at the level it had when the game
        /// took its lights back, and a wheel whose channel never opened left it
        /// dark for the session.
        ///
        /// Trust rpmPercent as-is. The SimHub source already computes the
        /// sim-matched rev-band fill AND owns the fallback chain (shift
        /// band -> displayed% -> rpm/max). 0 is a LEGITIMATE value here
        /// (below shift-light onset = lights off); the old "pct<=0 ->
        /// rpm/maxRpm" fallback clobbered that, lighting ~1 LED at idle
        /// and looping at low revs. Do not second-guess the source.</summary>
        private int ComputeLevel(double pct, bool redline, double rpms, int steps)
        {
            long nowMs = NowMs();
            if (redline)
            {
                // Peak. Cars whose real dash holds the bar solid do that here
                // too; the rest blink at their own rate where they publish one,
                // else iRacing's ~2.7 Hz.
                _inFlash = true;
                if (!RedlineBlinks) { _redlineStartMs = 0; return steps; }

                // Anchored to the START of this redline burst, not to the wall
                // clock. Phase is not a detail here: at the right RATE but a free
                // running clock, the wheel and the sim's own dash are as likely
                // to be opposite as together, and half a period out reads as the
                // wheel flashing while the car is dark.
                //
                // The first phase is DARK, which looks backwards written down.
                // Coming up on redline the bar is already fully lit by the rev
                // ramp, so the first thing that CHANGES on the sim's dash at the
                // redline is it going out. Starting our own burst lit repeats a
                // state the driver is already looking at and puts us half a
                // period behind for the rest of the burst (owner, 2026-08-24:
                // "when one is off, the other is on").
                if (_redlineStartMs == 0) _redlineStartMs = nowMs;
                _lastRedlineFrameMs = nowMs;
                _lastRedlineRpm = rpms;
                return FlashLevel(nowMs, steps);
            }
            else
            {
                // Out of redline: the next burst starts its own phase. Unless
                // this is a limiter cut: the flag drops for a frame or two at
                // every cut (12 to 51 ms in a recorded Forza drive) while the
                // bar still reads full. Starting the flash over at each cut
                // meant a car held on its limiter never reached a lit state,
                // and with the flash edges written at once (they used to wait
                // out the pacing) each cut became a full-bar blink at the cut
                // rate, up to 50 level writes a second. So while the revs stay
                // near the redline, a gap shorter than the event color's own
                // release keeps the flash running in its phase; both ends
                // treat a bounce the same way. A real exit (an upshift, a lift)
                // drops the revs further and releases once they do.
                //
                // Near the redline in REVS, not "the bar still reads full": with
                // a narrow shift band one LED can be under 100 rpm, so a cut
                // dropped the bar a step and the flash restarted at the cut
                // rate anyway (owner, AC Supra, 2026-12-20: fast when bouncing
                // off the limiter, the normal flash just below it). The full
                // bar still counts for a source with no rpm.
                long gapStart = _redlineStartMs;
                _redlineStartMs = 0;
                _inFlash = false;

                // Per-car curve first when one is set. It already returns whole
                // levels derived from the car's own switch-on points, so the
                // fractional hysteresis below does not apply; a threshold is a
                // hard edge, and Commit's push-rate limit still absorbs jitter
                // around one. Any failure falls through to the ramp rather than
                // dropping the frame.
                int? curved = null;
                var curve = LevelCurve;
                if (curve != null && !double.IsNaN(rpms))
                {
                    try { curved = curve(rpms, steps); }
                    catch { curved = null; }
                }
                int lvl;
                if (curved.HasValue)
                {
                    lvl = curved.Value;
                    if (lvl < 0) lvl = 0; else if (lvl > steps) lvl = steps;
                    _hystLevel = lvl;
                }
                else
                {
                    double scaled = pct * steps;
                    lvl = (int)Math.Floor(scaled + 0.5);
                    if (lvl < 0) lvl = 0;
                    else if (lvl > steps) lvl = steps;
                    // Hysteresis: need ~0.55 LED past the boundary to change, so a
                    // steady RPM with telemetry jitter doesn't flicker the bar
                    // (the mid-RPM flashing the user saw).
                    if (_hystLevel >= 0)
                    {
                        if (lvl > _hystLevel && scaled < _hystLevel + 0.55) lvl = _hystLevel;
                        else if (lvl < _hystLevel && scaled > _hystLevel - 0.55) lvl = _hystLevel;
                    }
                    _hystLevel = lvl;
                }

                if (gapStart != 0 && RedlineBlinks
                    && nowMs - _lastRedlineFrameMs < EventLookRules.RedlineReleaseMs
                    && (lvl >= steps || IsLimiterDip(rpms)))
                {
                    _redlineStartMs = gapStart;     // the cut: same burst, same phase
                    _inFlash = true;
                    return FlashLevel(nowMs, steps);
                }
                return lvl;
            }
        }

        /// <summary>When the last frame at the redline came in, for telling a
        /// limiter cut from leaving the redline.</summary>
        private long _lastRedlineFrameMs;

        /// <summary>The revs on the last frame at the redline. NaN when the
        /// source gives none.</summary>
        private double _lastRedlineRpm = double.NaN;

        /// <summary>The revs are still within a limiter cut's dip of the last
        /// redline frame (<see cref="EventLookRules.LimiterCutMinRatio"/>, the
        /// figure the redline color uses too). An upshift drops them further,
        /// so the flash still ends within a frame or two of the shift.</summary>
        private bool IsLimiterDip(double rpms)
            => !double.IsNaN(rpms) && !double.IsNaN(_lastRedlineRpm) && _lastRedlineRpm > 0
               && rpms >= _lastRedlineRpm * EventLookRules.LimiterCutMinRatio;

        /// <summary>The level ComputeLevel last returned is the flash's (at the
        /// redline, or across a limiter cut), not the rev ramp's.</summary>
        private bool _inFlash;

        /// <summary>The flash's level now: dark first, then lit, a state each
        /// half period, anchored to the start of the burst.</summary>
        private int FlashLevel(long nowMs, int steps)
        {
            long half = RedlineBlinkHalfMs > 0 ? RedlineBlinkHalfMs : 185L;
            bool on = (((nowMs - _redlineStartMs) / half) & 1L) == 1L;
            return on ? steps : 0;
        }

        /// <summary>Write a level to the wheel, subject to the change and rate
        /// gates. Every LIVE level reaches the wire through here, from the ramp
        /// and the per-car curve alike; the test and preview sweeps drive the
        /// channel directly because they own the strip while they run.
        ///
        /// Deliberately does NOT record LastLevel: the mirror is what the strip
        /// should read, and these gates drop frames (unchanged level, rate limit)
        /// without changing that. OnFrame records it before calling in.</summary>
        private void Commit(int target, bool redline, bool force, long nowMs)
        {
            bool changed = target != _lastBucket || redline != _lastRedline;
            if (!force && !changed) return;
            // The edge OUT of the flash (_lastRedline) is exempt as well as the
            // ones into and during it: a shift landing within the interval of a
            // flash edge used to drop this push, so the bar held the flash's
            // last level, full or dark, until the next change (2026-12-24 audit).
            if (!force && (nowMs - _lastPushTicks) < MinPushIntervalMs && !redline && !_lastRedline) return;

            // The flash's own edges, into it, during it and out of it, do not
            // wait on the level writer's pacing: its going dark is the cue a
            // driver shifts on (owner, 2026-12-10: as responsive as possible).
            try { _channel.SetLevel(target, urgent: redline || _lastRedline); }
            catch (Exception ex) { _log($"[RPM-LED] push error: {ex.Message}"); }

            _lastBucket = target;
            _lastRedline = redline;
            _lastPushTicks = nowMs;
        }

        /// <summary>Kick a background open if we haven't yet. Returns true once
        /// an open attempt has completed successfully. A failed attempt is
        /// retried on a cooldown a few times before latching for the session,
        /// mirroring OledDashController: losing the HID++ pipe to another
        /// talker at startup is not proof the wheel lacks the feature.</summary>
        private bool EnsureOpening()
        {
            int prev = Interlocked.CompareExchange(ref _openState, 1, 0);
            if (prev == 3
                && _openFails < OpenMaxAttempts
                && NowMs() >= _nextOpenRetryMs
                && Interlocked.CompareExchange(ref _openState, 1, 3) == 3)
                prev = 0;   // claimed the retry slot: kick a fresh probe below
            if (prev == 0)
            {
                Task.Run(() =>
                {
                    bool ok = false;
                    try { ok = _channel.OpenAndResolve(); }
                    catch (Exception ex) { _log($"[RPM-LED] open threw: {ex.Message}"); }
                    if (ok) _openFails = 0;
                    else
                    {
                        _openFails++;
                        _nextOpenRetryMs = NowMs() + OpenRetryCooldownMs;
                        if (_openFails < OpenMaxAttempts)
                            _log($"[RPM-LED] open attempt {_openFails} failed; retrying in "
                                 + $"{OpenRetryCooldownMs / 1000} s");
                        else
                            _log($"[RPM-LED] open failed {_openFails} times; giving up for this session.");
                    }
                    Interlocked.Exchange(ref _openState, ok ? 2 : 3);
                });
                return false;
            }
            // Opened once, and dead since: the wheel was switched off or
            // unplugged, and the first failed write marked the channel not
            // ready. Nothing used to open it again, so the rev lights stayed
            // dark and event lighting could not put the wheel back until a
            // pattern pick or a SimHub restart (owner, 2026-12-07).
            if (prev == 2 && !_channel.IsReady)
            {
                // The new connection comes up with nothing lit and unarmed, so
                // the next level has to be sent even if it is the one that was
                // showing when the wheel went: left as it was, a bar sitting at
                // a steady level (parked, a steady redline) stayed dark after
                // the reconnect until the revs moved.
                _lastBucket = -1;
                ReconnectIfLost();
                return false;
            }
            return prev == 2;
        }

        private int _reconnectBusy;      // 0/1: one reconnect attempt at a time
        private long _nextReconnectMs;   // not before this
        private bool _lostLogged;
        private const int ReconnectEveryMs = 3000;

        /// <summary>After the wheel went away (power, cable) while the channel
        /// was open, look for it every few seconds and open it again once it is
        /// back. True while the channel is up. Asks the bus first, which costs
        /// nothing and logs nothing, so a wheel left off for an hour leaves one
        /// line in the log, not one every three seconds. A channel that never
        /// opened is the ordinary open's business, not this.</summary>
        public bool ReconnectIfLost()
        {
            if (_channel.IsReady) return true;
            if (Volatile.Read(ref _openState) != 2) return false;
            long now = NowMs();
            if (now < Interlocked.Read(ref _nextReconnectMs)) return false;
            if (Interlocked.CompareExchange(ref _reconnectBusy, 1, 0) != 0) return false;
            Interlocked.Exchange(ref _nextReconnectMs, now + ReconnectEveryMs);
            Task.Run(() =>
            {
                try
                {
                    if (!_lostLogged)
                    {
                        _lostLogged = true;
                        _log("[RPM-LED] lost the wheel's light connection (switched off or unplugged?); "
                             + $"looking for it every {ReconnectEveryMs / 1000} s");
                    }
                    if (!WheelLedChannel.WheelOnBus()) return;
                    if (_channel.OpenAndResolve())
                    {
                        _lostLogged = false;
                        _log("[RPM-LED] the wheel's light connection is back");
                    }
                }
                catch (Exception ex) { _log($"[RPM-LED] reconnect failed: {ex.Message}"); }
                finally { Interlocked.Exchange(ref _reconnectBusy, 0); }
            });
            return false;
        }

        private static long NowMs() => DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;

        /// <summary>Simulated rev + shift sweep for the settings "Test" button.
        /// Forces the channel open regardless of game (so the user can verify
        /// hardware with nothing running) and drives the bar directly. Returns
        /// the total duration in ms (0 if the channel can't be opened).</summary>
        public int RunTest()
        {
            if (TestOwnsLeds) return 0;
            // A preview is only showing a pick, so the Test button takes the
            // strip off it. Cancelling first also stops the superseded sweep
            // clearing _testing out from under the test.
            CancelPreview();

            // Rev-level sweep using the real (captured) G PRO protocol: walk
            // the level 0..10..0 a couple of times, then a brief redline hold.
            // Colors / direction come from the wheel's own profile (the user
            // set outside-in); we only drive how many LEDs.
            const int stepMs   = 220;   // a touch slower than the ~156 ms keepalive
            const int redlineMs = 1500;
            // Exact once the channel is open; an upper bound before that
            // (StripLength is only known post-open, and a G923 sweeps 5
            // steps, not 10). The UI stops polling off RpmLedIsTesting, so
            // overestimating only pads its fallback timer.
            int stepsGuess = _channel.IsReady ? _channel.StripLength : WheelLedChannel.LedCount;
            int total = (2 * (2 * stepsGuess + 1)) * stepMs + redlineMs + 400;

            // Mark testing BEFORE returning so the UI's status-poll timer sees the
            // test immediately (it self-stops ~1 s after RpmLedIsTesting clears).
            TakeStrip(OwnerTest);
            // A generation, so the sweep can be told to stop. Without one its loops
            // rode _channel.IsReady alone, which nothing clears, and a master-mode
            // switch made mid-test left it writing levels for the rest of its ~11 s
            // into a mode that had just promised to stop touching the wheel.
            int testGen = Interlocked.Increment(ref _testGen);
            Task.Run(() =>
            {
                bool opened = _channel.IsReady;
                try
                {
                    // Open here, not on the caller's (UI) thread: OpenAndResolve can
                    // block up to ~3 s on a wheel that doesn't answer. Failure
                    // surfaces via _testStatus, which the panel is already polling.
                    if (!opened)
                    {
                        bool ok;
                        try { ok = _channel.OpenAndResolve(); }
                        catch (Exception ex) { _log($"[RPM-LED] test open threw: {ex.Message}"); ok = false; }
                        NoteManualOpen(ok);
                        opened = ok;
                    }
                    if (!opened)
                    {
                        _testStatus = Loc.T("RevLights_CouldNotOpenLED");
                        _log("[RPM-LED] Test: could not open the LED channel. " +
                             "Check the log above for which interfaces were probed.");
                        return;
                    }

                    // The wheel's own step count (10 G PRO/RS50, 5 G923),
                    // known once the channel resolved.
                    int steps = _channel.StripLength;
                    for (int cycle = 0; cycle < 2 && _channel.IsReady && _testGen == testGen; cycle++)
                    {
                        for (int lvl = 0; lvl <= steps && _channel.IsReady && _testGen == testGen; lvl++)
                        {
                            _testStatus = Loc.F("RevLights_RevSweepLevel_Fmt", lvl, steps);
                            _channel.SetLevel(lvl);
                            Thread.Sleep(stepMs);
                        }
                        for (int lvl = steps - 1; lvl >= 0 && _channel.IsReady && _testGen == testGen; lvl--)
                        {
                            _testStatus = Loc.F("RevLights_RevSweepLevel_Fmt", lvl, steps);
                            _channel.SetLevel(lvl);
                            Thread.Sleep(stepMs);
                        }
                    }
                    if (_channel.IsReady && _testGen == testGen)
                    {
                        _testStatus = Loc.T("RevLights_RedlineAllLEDs");
                        _log($"[RPM-LED] Test: redline hold (level {steps})");
                        _channel.SetLevel(steps);
                        Thread.Sleep(redlineMs);
                    }
                }
                catch (Exception ex) { _log($"[RPM-LED] test error: {ex.Message}"); }
                finally
                {
                    // Only tidy up / claim "finished" when we actually opened;
                    // the open-failure path keeps its own status message.
                    // Superseded (AbandonWheel bumped the generation) means someone
                    // else already turned the strip off and owns it now, so touching
                    // the wheel or the owner token here would undo their work.
                    if (opened && _testGen == testGen)
                    {
                        try { _channel.TurnOff(); } catch { }
                        _lastBucket = -1;
                        _testStatus = Loc.T("RevLights_TestFinishedLEDsOff");
                        _log("[RPM-LED] Test: finished, LEDs off (level 0).");
                    }
                    if (_testGen == testGen) DropStrip();
                }
            });
            return total;
        }

        /// <summary>The wheel's pattern selection as last read or written
        /// (0 = not seen yet). What both settings pickers display.</summary>
        public int KnownSelection => _channel.KnownSelection;

        /// <summary>Kick the background open (which reads the wheel's
        /// selection as part of resolving) without waiting for the gate or a
        /// button. Idempotent: EnsureOpening's own state machine handles
        /// already-open / opening / retry-cooldown / latched.</summary>
        public void OpenInBackground() => EnsureOpening();

        /// <summary>Set the wheel's pattern selection now, opening the
        /// channel first if nothing has yet (so a pick works cold, like the
        /// preview). Blocking (a cold open can take seconds); callers run it
        /// off the UI thread. Caller decides the pipe is safe.</summary>
        public bool SelectPatternNow(int effect)
        {
            // Never mid-TEST. A preview is a different matter: picking down a
            // list is exactly when previews run, so refusing here meant the
            // cycle binding silently dropped presses until the sweep ended.
            // The pick is NOT cancelled into the preview, it lands through the
            // channel's live switch path and shows up mid-sweep.
            if (TestOwnsLeds) return false;
            if (!_channel.IsReady && !OpenForPick()) return false;
            if (_channel.SelectPatternNow(effect)) return true;
            // The write found the connection dead: the wheel was switched off
            // and on again since the last one, and with the bar not being
            // driven (a menu, a pause) nothing had noticed. The channel kept
            // the pick staged, so opening again applies it. This used to fail
            // the same way at every press until something drove the bar.
            if (_channel.IsReady || !OpenForPick()) return false;
            return _channel.KnownSelection == effect || _channel.SelectPatternNow(effect);
        }

        private bool OpenForPick()
        {
            bool ok;
            try { ok = _channel.OpenAndResolve(); }
            catch (Exception ex) { _log($"[RPM-LED] pattern-select open threw: {ex.Message}"); ok = false; }
            NoteManualOpen(ok);
            return ok;
        }

        /// <summary>Record an open made outside EnsureOpening (a pick, the Test
        /// button, a preview). One that fails on a channel that had opened
        /// before leaves it "open, lost", which the reconnect keeps trying for
        /// as long as it takes. Marking it failed handed it to the startup
        /// retries instead, and those give up after five tries: a pick made
        /// while the wheel was switched off cost the rev lights for the rest
        /// of the session.</summary>
        private void NoteManualOpen(bool ok)
        {
            if (ok) Interlocked.Exchange(ref _openState, 2);
            else if (Volatile.Read(ref _openState) != 2) Interlocked.Exchange(ref _openState, 3);
        }

        /// <summary>A car with a remembered pattern just became active:
        /// stage it (the next arm applies it regardless), and land it now
        /// when the caller says the pipe is writable and the channel is up.</summary>
        public void ApplyRemembered(int effect, bool canWriteNow)
        {
            try
            {
                _channel.StagePattern(effect);
                if (canWriteNow && _channel.IsReady && !_testing)
                    _channel.SelectPatternNow(effect);
            }
            catch (Exception ex) { _log($"[RPM-LED] remembered-pattern apply failed: {ex.Message}"); }
        }

        /// <summary>Remember a pick for the next arm (unsafe-to-write-now
        /// path; the log explains at the call site).</summary>
        public void StagePattern(int effect)
        {
            try { _channel.StagePattern(effect); } catch { }
        }

        /// <summary>One rev cycle (0 -> full -> 0) so a pattern pick shows on
        /// the wheel the moment it is made. The CALLER decides it is safe to
        /// write (no game telemetry arriving); this only keeps itself off the
        /// Test button's toes via the same _testing latch. The arm applies
        /// the stored pattern override and the closing TurnOff restores the
        /// wheel's own selection, so the preview leaves no trace. A pick made
        /// while a preview is still sweeping applies live mid-sweep through
        /// the channel's own switch path, so no re-entry is needed.</summary>
        /// <summary>Stand down any running preview WITHOUT blanking the strip.
        /// For callers that are about to drive the LEDs themselves (a slot
        /// write): the preview's level loop would otherwise keep stepping and
        /// stomp the level the write just set. Deliberately does not TurnOff,
        /// because the caller wants what it is about to write to be visible.
        /// Harmless when no preview is running.</summary>
        public void CancelPreview()
        {
            if (_owner != OwnerPreview) return;
            System.Threading.Interlocked.Increment(ref _previewGen);
            DropStrip();
            _testStatus = "";
        }

        /// <param name="endLevel">How many LEDs to leave lit when the sweep
        /// finishes, or -1 to turn the strip off. Parked, a pick that ends dark
        /// shows the user nothing, which is the whole reason they pressed.</param>
        /// <param name="holdMs">How long to leave the strip lit after the sweep
        /// before putting it out, or 0 to leave it lit indefinitely.</param>
        public int PreviewPattern(int endLevel = -1, int holdMs = 0)
        {
            const int stepMs = 180;   // just above the channel's 160 ms change floor

            // The Test sweep keeps the strip; a preview does not.
            if (TestOwnsLeds) return 0;

            // A new preview INTERRUPTS the one running. Clicking down a list of
            // patterns is the normal way to use this, and dropping the request
            // because the previous sweep had not finished meant you watched the
            // OLD pattern play while the new one was already selected. Each run
            // takes a generation number and stops as soon as it is superseded.
            int gen = System.Threading.Interlocked.Increment(ref _previewGen);
            TakeStrip(OwnerPreview);
            Task.Run(() =>
            {
                bool opened = _channel.IsReady;
                try
                {
                    if (!opened)
                    {
                        bool ok;
                        try { ok = _channel.OpenAndResolve(); }
                        catch (Exception ex) { _log($"[RPM-LED] preview open threw: {ex.Message}"); ok = false; }
                        NoteManualOpen(ok);
                        opened = ok;
                    }
                    if (!opened)
                    {
                        _testStatus = Loc.T("RevLights_CouldNotOpenLED");
                        return;
                    }

                    // Fill and stop. The preview used to rise, fall all the
                    // way back to dark, and only then settle on the finished
                    // pattern: three animations to say one thing, and long
                    // enough to sit through (owner, 2026-09-03). The rise
                    // shows the fill direction, which is the only reason to
                    // animate it, and the hold after it shows the colours.
                    int steps = _channel.StripLength;
                    for (int lvl = 0; lvl <= steps && _channel.IsReady && _previewGen == gen; lvl++)
                    {
                        _testStatus = Loc.F("RevLights_PatternPreviewLevel_Fmt", lvl, steps);
                        _channel.SetLevel(lvl);
                        Thread.Sleep(stepMs);
                    }
                }
                catch (Exception ex) { _log($"[RPM-LED] preview error: {ex.Message}"); }
                finally
                {
                    // Only the CURRENT run tidies up. A superseded one must not
                    // blank the strip or drop the testing flag, or it would put
                    // the lights out from under the preview that replaced it.
                    if (_previewGen == gen)
                    {
                        if (opened)
                        {
                            // Settle where the caller asked. A pick made from the
                            // settings tab wants the bar left LIT so the colors
                            // can be looked at; the Test button wants the wheel
                            // handed back dark.
                            try
                            {
                                if (endLevel >= 0) _channel.SetLevel(Math.Min(endLevel, _channel.StripLength));
                                else _channel.TurnOff();
                            }
                            catch { }
                            _lastBucket = -1;
                            _testStatus = "";
                        }
                        DropStrip();
                        // Armed AFTER the owner is dropped, so the auto-off can
                        // see that nothing else has taken the strip.
                        if (endLevel >= 0) ArmAutoOff(holdMs);
                    }
                }
            });

            int stepsGuess = _channel.IsReady ? _channel.StripLength : WheelLedChannel.LedCount;
            // One rise, not a rise and a fall: the reported duration has to
            // match what the strip actually does or the caller's status text
            // and hold timing describe an animation that already finished.
            return (stepsGuess + 1) * stepMs + 300;
        }

        /// <summary>Light the strip for a deliberate action and start the clock on
        /// putting it out again.
        ///
        /// Re-arming is the whole point: keep working and it stays lit, stop and it
        /// goes out by itself a few seconds later. A parked wheel holding a full
        /// bar indefinitely is wrong, but going dark while someone is choosing
        /// colors is worse.</summary>
        public void HoldLit(int level, int holdMs)
        {
            if (TestOwnsLeds) return;
            // LIT, not merely "a game is loaded". At idle the strip is dark and
            // there is nothing to fight, and refusing here meant editing a
            // color in the pits showed the user nothing.
            if (LiveBarIsLit) return;
            if (!_channel.IsReady) return;
            try { _channel.SetLevel(Math.Max(0, Math.Min(level, _channel.StripLength))); } catch { }
            ArmAutoOff(holdMs);
        }

        /// <summary>Put the strip out after a quiet period, in one write.
        ///
        /// This used to walk the levels back down at 70 ms a step, which on a ten
        /// step rim drained for the better part of a second. That is the same fall
        /// animation the preview dropped on 2026-09-03, just moved to the end: it
        /// says nothing the rise has not already said, and it reads as the wheel
        /// hesitating rather than finishing. Off means off (owner, 2026-09-08).
        ///
        /// Brightness is still never touched. It is the user's own setting and
        /// dimming it here would leave their wheel changed.</summary>
        private void ArmAutoOff(int holdMs)
        {
            if (holdMs <= 0) return;
            int gen = System.Threading.Interlocked.Increment(ref _holdGen);
            Task.Run(() =>
            {
                try
                {
                    Thread.Sleep(holdMs);
                    // Anything at all happened since: another pick, an edit, the
                    // Test button, or a game started driving the bar. One check
                    // is enough now that the turn-off is a single write; the
                    // per-step re-checks existed only to abort mid-drain.
                    if (_holdGen != gen || _owner != OwnerNone) return;
                    if (LiveBarIsLit || !_channel.IsReady) return;

                    _channel.TurnOff();
                    _lastBucket = -1;
                }
                catch (Exception ex) { _log($"[RPM-LED] auto-off error: {ex.Message}"); }
            });
        }

        /// <summary>Hold the strip for a bench test (FLASHTEST at the desk) and
        /// light it to <paramref name="level"/>. Takes the same owner token as the
        /// Test sweep, so live frames, the ambient modes, previews and a pending
        /// auto-off all stand aside until <see cref="ReleaseStripFromBench"/>.
        ///
        /// Needed because with no game the last level is never released: no
        /// frame arrives to close the gate, so IsDriving stays true and the strip
        /// keeps whatever it last showed. The test used to trust that and leave
        /// the strip alone, and ran with only the two outer LEDs of an outside-in
        /// layout lit (rig, 2026-11-29).</summary>
        public bool TakeStripForBench(int level)
        {
            if (TestOwnsLeds || !_channel.IsReady) return false;
            System.Threading.Interlocked.Increment(ref _previewGen);
            System.Threading.Interlocked.Increment(ref _holdGen);
            TakeStrip(OwnerTest);
            // No status text: the bench is a dev tool that reports through its
            // own access-code line, and a string here would be one more to
            // translate for nobody.
            _testStatus = "";
            try { _channel.SetLevel(Math.Max(0, Math.Min(level, _channel.StripLength))); } catch { }
            return true;
        }

        /// <summary>Give the strip back after <see cref="TakeStripForBench"/> and
        /// put it out. The next live frame or ambient level starts from nothing,
        /// rather than from the level the bench held.</summary>
        public void ReleaseStripFromBench()
        {
            if (_owner != OwnerTest) return;
            DropStrip();
            _testStatus = "";
            try { if (_channel.IsReady) _channel.TurnOff(); } catch { }
            _lastBucket = -1;
            _hystLevel = -1;
        }

        /// <summary>Explicitly turn the rim LEDs off now. Called when the
        /// user unchecks the feature or disables the plugin, since no further
        /// telemetry frames will arrive to trigger the gate-off path.</summary>
        public void ForceOff()
        {
            if (_testing) return;
            try { if (_channel.IsReady) _channel.TurnOff(); } catch { }
            _lastBucket = -1;
        }

        /// <summary>Give the strip up completely and stop everything already in
        /// flight: a running preview sweep, a test sweep, a lit hold, and a pending
        /// auto-off.
        ///
        /// ForceOff is not enough on its own. It stands down when _testing is set,
        /// which is exactly the case while a sweep owns the strip, so a mode switch
        /// made mid-preview left that sweep writing levels for seconds afterwards
        /// and its auto-off firing up to eight seconds later, into a mode that
        /// had promised to stop touching the wheel. Bumping both generations is what
        /// makes the already-queued work notice.</summary>
        public void AbandonWheel()
        {
            System.Threading.Interlocked.Increment(ref _previewGen);
            System.Threading.Interlocked.Increment(ref _holdGen);
            System.Threading.Interlocked.Increment(ref _testGen);
            DropStrip();
            _testStatus = "";
            try { if (_channel.IsReady) _channel.TurnOff(); } catch { }
            _lastBucket = -1;
        }

        public void Dispose()
        {
            try { _channel.Dispose(); } catch { }
        }
    }
}
