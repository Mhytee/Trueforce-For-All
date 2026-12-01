// Steering rotation: the wheel's own lock-to-lock range, set per game (and
// optionally per car), and the stop at its edge where the wheel will not hold
// one itself.
//
// Why on the wheel and not in software: a game spreads the car's full
// steering across the wheel's whole axis, so a wheel at 360 degrees reaches
// the car's full lock at 180 each way, with no setting needed in the game.
// That is the point for Forza, which has no rotation setting of its own (a
// PlayStation G923 owner's request, 2026-11-28). A software wall on a 900
// degree axis would stop the rim but leave the car at 40% of its lock.
//
// Who draws the stop: the G PRO and RS50 keep their own while our stream runs;
// the G923 does not, so the plugin draws it there (SteeringRangeStop, applied
// through the soft lock's blend). See WheelRotationRange for the protocol and
// the evidence. It is drawn wherever the rotation ends, whoever set it (owner,
// 2026-11-29: a G923 owner's G HUB rotation lost its stop under TF4ALL, which
// is what started this): the wheel pins its axis at the edge, so the edge is
// known without the degrees. Always on for the G923 (owner, 2026-11-29: the
// stop is what a rotation limit is expected to do, so this is a fix, not an
// option).
//
// Rules this file keeps:
//   * G HUB's model (owner, 2026-11-29): a game's rotation is set when the
//     game starts (or its entry changes) and is never put back. A game with
//     no entry gets the "Other games" rotation, or, with none set, the wheel
//     is left exactly as it is. Nothing is written for anyone who has not
//     asked for a rotation.
//   * Narrowing waits until the rim is inside the new range and still: a
//     range that lands with the rim past its edge snaps the wheel (mescon's
//     warning, measured on the direct-drive wheels). Widening is always safe.
//   * The rotation the plugin last set on each wheel is remembered on this
//     PC (SteeringRangeLastSetByWheel), because it stays on the wheel across
//     sessions and a PlayStation G923 cannot report it.
//   * Two-way on the G PRO and RS50 (owner, 2026-11-29): once a game's
//     rotation is on the wheel, a change made on the wheel itself (its menu,
//     an onboard profile switch) is saved into the setting that supplied the
//     rotation, so the next session writes the user's latest choice instead
//     of undoing it. Listening is passive (a receiver on the 0x8138
//     announcements, which never times out), with a read every 20 s for
//     changes the wheel does not announce, and a change is saved once it has
//     held for a second (rig, 2026-11-29: the knob announces every 10 degree
//     step). Nothing is saved while the plugin leaves the wheel alone, and a
//     game's start still sets the game's rotation.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        /// <summary>Raised (on a worker thread) after the plugin wrote the
        /// wheel's range or read it back, so an open settings panel can refresh
        /// its status line and gauge.</summary>
        public event Action SteeringRangeApplied;

        private WheelLedChannel _rangeHidpp;           // settings-only HID++ channel
        private LegacyLedF8Channel _rangeF8;           // PlayStation G923
        private string _rangeWheelKey;                 // the wheel the state below belongs to
        private volatile int _rangeOnWheelDeg;         // what WE set and the wheel took; 0 = untouched
        private bool _rangeBeforeLogged;               // logged what the wheel was at before our first write
        private volatile int _rangeWheelReportsDeg;    // what the wheel last told us (HID++ wheels), 0 = unknown
        private int _rangeBusy;                        // a background write in flight
        private long _rangeNextTryTicks;
        private int _rangePendingDeg = -1;             // debounce: the value being waited on
        private long _rangePendingSinceTicks;
        private string _rangeGame;                     // the game the range belongs to (sticky over pauses)
        private long _rangeGameGoneSinceTicks;
        private bool _rangeReassert;                   // a new game session: write even if unchanged
        private float _rangeLastSteer = float.NaN;     // stillness check
        private long _rangeLastSteerTicks;
        private long _rangeDeferLogTicks;
        private bool _rangeOpenFailedLogged;

        // Two-way sync (G PRO, RS50).
        private volatile bool _rangeSyncArmed;         // this session's rotation is on the wheel: follow it
        private long _rangeNextListenTicks;            // next try at starting the listener
        private long _rangeNextQueryTicks;
        private int _rangeHeardDeg;                    // a change heard, waiting to hold
        private long _rangeHeardSinceTicks;
        private bool _rangeListenFailLogged;
        private int _rangeAdoptCount;                  // bumps when a change on the wheel was saved

        // The drawn stop, read by the FFB thread. Whether this wheel needs us
        // to draw it, and half of what the plugin set on it (0 = nothing).
        private volatile bool _rangeDrawStop;
        private volatile float _rangeStopHalfDeg;
        private int _rangeStopLoggedDeg = -1;
        private float _rangeStopLastAxis;
        private long _rangeStopLastReportTicks;
        private float _rangeStopSpeed;
        private bool _rangeStopSignLogged;

        private static readonly long RangeDebounceTicks   = Stopwatch.Frequency * 2 / 5;   // 400 ms
        private static readonly long RangeRetryTicks      = Stopwatch.Frequency * 3;
        private static readonly long RangeGameGraceTicks  = Stopwatch.Frequency * 5;
        private static readonly long RangeStillWindow     = Stopwatch.Frequency / 10;      // 100 ms
        private static readonly long RangeSettleTicks     = Stopwatch.Frequency;           // a heard change must hold 1 s
        private static readonly long RangeQueryTicks      = Stopwatch.Frequency * 20;      // ask, for changes not announced
        private const float RangeStillDeg = 1.5f;      // movement allowed over the window
        private const float RangeInsideMarginDeg = 20f; // the rim must be this far inside the new edge

        // ---- What the wheel can do -------------------------------------------

        public int SteeringRangeMaxDeg => WheelRotationRange.MaxDegrees(_hidWheelPid, _hidWheelProductString);
        public int SteeringRangeMinDeg => WheelRotationRange.MinDegrees(_hidWheelPid, _hidWheelProductString);
        public bool SteeringRangeSupported =>
            WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString) != WheelRotationRange.Transport.None;
        /// <summary>True when the plugin draws the stop (a G923), so the panel
        /// shows the stop's strength.</summary>
        public bool SteeringRangeDrawsStop =>
            SteeringRangeSupported && !WheelRotationRange.HoldsOwnStopWhileStreaming(_hidWheelPid, _hidWheelProductString);
        /// <summary>What the plugin set on the wheel and the wheel took, or 0
        /// when the plugin has not changed it.</summary>
        public int SteeringRangeOnWheelDeg => _rangeOnWheelDeg;
        /// <summary>What the wheel itself last reported, or 0 when it cannot
        /// say (the PlayStation G923 has no read-back).</summary>
        public int SteeringRangeWheelReportsDeg => _rangeWheelReportsDeg;
        /// <summary>True on a wheel whose own menu sets the range (G PRO,
        /// RS50): a change made there during a game is saved here.</summary>
        public bool SteeringRangeFollowsWheelMenu => WheelRotationRange.FollowsWheelMenu(_hidWheelPid, _hidWheelProductString);
        /// <summary>Bumps each time a change made on the wheel was saved, so an
        /// open panel knows to show the new value.</summary>
        public int SteeringRangeAdoptCount => System.Threading.Volatile.Read(ref _rangeAdoptCount);
        /// <summary>The game the panel's range applies to: the live one, held
        /// through a pause.</summary>
        public string SteeringRangeGame => !string.IsNullOrEmpty(_activeGame) ? _activeGame : _rangeGame;

        /// <summary>The range the wheel is at now, as best we know it: what the
        /// wheel last reported, else ours when we set one, else its full
        /// travel (where every wheel powers up). 0 with no supported wheel.</summary>
        public int SteeringRangeCurrentDeg
        {
            get
            {
                if (!SteeringRangeSupported) return 0;
                // On a G923, the last range write seen on the USB bus is the
                // newest word there is (G HUB's on a profile switch, or ours),
                // and the only one on the PlayStation edition.
                if (SteeringRangeDrawsStop)
                {
                    int seen = _ffbTap?.ObservedRotationRangeDeg ?? 0;
                    if (seen > 0 && seen <= SteeringRangeMaxDeg) return seen;
                }
                // The wheel's latest word, live while a knob is being turned
                // (the settled value lags it by the second a change must hold).
                int live = _rangeHidpp?.LastKnownRangeDeg ?? 0;
                if (live > 0) return live;
                int reports = _rangeWheelReportsDeg;
                if (reports > 0) return reports;
                int ours = _rangeOnWheelDeg;
                return ours > 0 ? ours : SteeringRangeMaxDeg;
            }
        }

        /// <summary>Where the rim is, in degrees from center, right positive,
        /// from the wheel's own axis (which spans the range the wheel is at).
        /// NaN when the steering reader is not running.</summary>
        public float SteeringRangeRimAngleDeg
        {
            get
            {
                var sr = _steeringReader;
                if (sr == null || !sr.IsRunning || sr.LastUpdateTicks == 0) return float.NaN;
                float n = sr.SteerNorm;
                if (n > 1f) n = 1f; else if (n < -1f) n = -1f;
                return n * SteeringRangeCurrentDeg * 0.5f;
            }
        }

        private long _rangeLastReadbackTicks;

        /// <summary>Ask a HID++ wheel what range it is at (a read; nothing is
        /// written), at most every 3 s, so the panel's gauge shows a range set
        /// on the wheel's own menu. For the panel while the section is open;
        /// the PlayStation G923 has no read-back and is skipped.</summary>
        public void RequestSteeringRangeReadback()
        {
            // While sync runs, its listener and its own reads cover this, and
            // they wait for a change to hold before saving it.
            if (_shuttingDown || !SteeringRangeSupported || _rangeSyncArmed) return;
            if (WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString) != WheelRotationRange.Transport.Hidpp) return;
            long now = Stopwatch.GetTimestamp();
            if (now - _rangeLastReadbackTicks < Stopwatch.Frequency * 3) return;
            if (System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) != 0) return;
            _rangeLastReadbackTicks = now;
            Task.Run(() =>
            {
                try
                {
                    var ch = EnsureRangeHidppChannel();
                    if (ch != null) { ch.TryReadRotationRange(); FollowWheelRange(); }
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _rangeBusy, 0); }
            });
        }

        /// <summary>The settings-only HID++ channel, opened on first use and
        /// kept. Null when it will not open (logged once per episode). A new
        /// connection starts with no idea of the range, so the first thing it
        /// hears is learned, never taken for a change made on the wheel.</summary>
        private WheelLedChannel EnsureRangeHidppChannel()
        {
            var ch = _rangeHidpp;
            if (ch != null && ch.HasRotationRange) return ch;
            try { ch?.Dispose(); } catch { }
            _rangeHidpp = null;
            _rangeWheelReportsDeg = 0;
            ch = new WheelLedChannel(m => SimHub.Logging.Current.Info(m), settingsOnly: true);
            if (!ch.OpenAndResolve() || !ch.HasRotationRange)
            {
                try { ch.Dispose(); } catch { }
                NoteRangeOpenFailure();
                return null;
            }
            _rangeHidpp = ch;
            return ch;
        }

        // ---- Settings ----------------------------------------------------------

        private static string SteeringRangeCarKey(string game, string carId) =>
            string.IsNullOrEmpty(game) || string.IsNullOrEmpty(carId) ? null : game + "|" + carId;

        /// <summary>The game's range in degrees, 0 when it has none.</summary>
        public int GetSteeringRangeForGame(string game)
        {
            var d = Settings?.SteeringRangeByGame;
            if (d == null || string.IsNullOrEmpty(game)) return 0;
            return d.TryGetValue(game, out int v) && v > 0 ? v : 0;
        }

        /// <summary>Set the game's range; 0 clears it, after which the game gets
        /// the "Other games" rotation, or the wheel stays as it is. Persists.</summary>
        public void SetSteeringRangeForGame(string game, int degrees)
        {
            var s = Settings;
            if (s == null || string.IsNullOrEmpty(game)) return;
            // Under the serialize lock: a change on the wheel is saved from a
            // worker (AdoptWheelRange), and the save walks these dictionaries.
            lock (_carFactsLock)
            {
                if (s.SteeringRangeByGame == null) s.SteeringRangeByGame = new Dictionary<string, int>();
                if (degrees > 0) s.SteeringRangeByGame[game] = degrees;
                else s.SteeringRangeByGame.Remove(game);
            }
            PersistSettings();
        }

        /// <summary>The active car's own range, 0 when it follows the game.</summary>
        public int GetSteeringRangeForActiveCar()
        {
            var d = Settings?.SteeringRangeByCar;
            string key = SteeringRangeCarKey(SteeringRangeGame, _activeCarId);
            if (d == null || key == null) return 0;
            return d.TryGetValue(key, out int v) && v > 0 ? v : 0;
        }

        /// <summary>True when a car is known, so a per-car range can be kept.</summary>
        public bool SteeringRangeHasCar => SteeringRangeCarKey(SteeringRangeGame, _activeCarId) != null;

        public void SetSteeringRangeForActiveCar(int degrees)
        {
            var s = Settings;
            string key = SteeringRangeCarKey(SteeringRangeGame, _activeCarId);
            if (s == null || key == null) return;
            lock (_carFactsLock)
            {
                if (s.SteeringRangeByCar == null) s.SteeringRangeByCar = new Dictionary<string, int>();
                if (degrees > 0) s.SteeringRangeByCar[key] = degrees;
                else s.SteeringRangeByCar.Remove(key);
            }
            PersistSettings();
        }

        /// <summary>The rotation for every game without its own, 0 when such
        /// games leave the wheel as it is.</summary>
        public int GetSteeringRangeOtherGames() => Math.Max(0, Settings?.SteeringRangeOtherGames ?? 0);

        public void SetSteeringRangeOtherGames(int degrees)
        {
            var s = Settings;
            if (s == null) return;
            s.SteeringRangeOtherGames = Math.Max(0, degrees);
            PersistSettings();
        }

        /// <summary>What the wheel should be at in this game, already clamped
        /// to it, or 0 (leave it as it is). The game's entry is its switch:
        /// with one, the car's own value wins over the game's; with none, the
        /// "Other games" rotation applies, and a car's own value is kept but
        /// not used.</summary>
        private int WantedSteeringRangeDeg(string game)
        {
            if (string.IsNullOrEmpty(game) || MasterMode == TrueforceMasterMode.Off) return 0;
            var s = Settings;
            if (s == null) return 0;
            int deg;
            if (s.SteeringRangeByGame != null
                && s.SteeringRangeByGame.TryGetValue(game, out deg) && deg > 0)
            {
                string carKey = SteeringRangeCarKey(game, _activeCarId);
                if (carKey != null && s.SteeringRangeByCar != null
                    && s.SteeringRangeByCar.TryGetValue(carKey, out int car) && car > 0)
                    deg = car;
            }
            else deg = s.SteeringRangeOtherGames;
            return deg > 0 ? WheelRotationRange.Clamp(deg, _hidWheelPid, _hidWheelProductString) : 0;
        }

        /// <summary>The rotation the panel's game should get (its own, its car's,
        /// or "Other games"), clamped to the wheel; 0 = left as it is.</summary>
        public int SteeringRangeWantedForActiveGame() => WantedSteeringRangeDeg(SteeringRangeGame);

        /// <summary>True when the game's rotation comes from "Other games".</summary>
        public bool SteeringRangeGameUsesOtherGames(string game) =>
            !string.IsNullOrEmpty(game) && GetSteeringRangeForGame(game) <= 0 && GetSteeringRangeOtherGames() > 0;

        // ---- The tick ------------------------------------------------------------

        /// <summary>From DataUpdate. Cheap: a few compares a tick, and any wheel
        /// I/O happens on a worker.</summary>
        private void SteeringRangeTick()
        {
            if (_shuttingDown) return;
            long now = Stopwatch.GetTimestamp();

            // A different wheel (or none): start from what we last set on THAT
            // wheel, if anything.
            string wheelKey = _hidWheelPid == 0 ? null : _hidWheelPid.ToString("X4") + "|" + (_hidWheelProductString ?? "");
            if (!string.Equals(wheelKey, _rangeWheelKey, StringComparison.Ordinal))
            {
                // Let a write in flight finish before its channel is disposed.
                if (System.Threading.Volatile.Read(ref _rangeBusy) != 0) return;
                if (_rangeWheelKey != null)
                    SimHub.Logging.Current.Info("[TF4ALL] Steering rotation: the wheel changed; starting over.");
                _rangeWheelKey = wheelKey;
                ResetSteeringRangeState();
            }
            if (wheelKey == null || !SteeringRangeSupported) return;

            // The game, held through pauses: _activeGame is nulled while a game
            // is paused, and a pause must not read as a new session (which
            // rewrites the wheel).
            if (!string.IsNullOrEmpty(_activeGame))
            {
                if (!string.Equals(_activeGame, _rangeGame, StringComparison.Ordinal))
                {
                    _rangeGame = _activeGame;
                    _rangeReassert = true;   // a new session: whoever touched the wheel since, ours wins
                    _rangeSyncArmed = false; // and nothing heard before that write is the user's change
                }
                _rangeGameGoneSinceTicks = 0;
            }
            else if (_rangeGame != null)
            {
                bool processUp = !string.IsNullOrEmpty(_usageGameName);
                if (processUp) _rangeGameGoneSinceTicks = 0;
                else if (_rangeGameGoneSinceTicks == 0) _rangeGameGoneSinceTicks = now;
                else if (now - _rangeGameGoneSinceTicks > RangeGameGraceTicks)
                {
                    _rangeGame = null;
                    _rangeGameGoneSinceTicks = 0;
                }
            }

            // 0 = leave the wheel as it is. Nothing is ever put back.
            int want = WantedSteeringRangeDeg(_rangeGame);
            ScheduleRangeListen(now, want);
            bool needWrite = want > 0 && (want != _rangeOnWheelDeg || _rangeReassert);
            if (!needWrite) { _rangePendingDeg = -1; return; }

            // Debounce: a slider being dragged must not write every step.
            if (want != _rangePendingDeg) { _rangePendingDeg = want; _rangePendingSinceTicks = now; return; }
            if (now - _rangePendingSinceTicks < RangeDebounceTicks) return;
            if (now < _rangeNextTryTicks) return;
            if (System.Threading.Volatile.Read(ref _rangeBusy) != 0) return;

            // The range the rim's axis spans now: the wheel's word first.
            int current = _rangeWheelReportsDeg > 0 ? _rangeWheelReportsDeg
                        : (_rangeOnWheelDeg > 0 ? _rangeOnWheelDeg : SteeringRangeMaxDeg);
            int target = want;
            if (target < current && !RimInsideAndStill(current, target, now))
            {
                if (now - _rangeDeferLogTicks > Stopwatch.Frequency * 30)
                {
                    _rangeDeferLogTicks = now;
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] Steering rotation: waiting for the wheel to be centered and still before narrowing it to {target} degrees.");
                }
                return;
            }

            if (System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) != 0) return;
            _rangeReassert = false;
            Task.Run(() =>
            {
                try { WriteSteeringRange(target); }
                catch (Exception ex) { SimHub.Logging.Current.Warn("[TF4ALL] Steering rotation write failed: " + ex.Message); }
                finally
                {
                    _rangeNextTryTicks = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
                    System.Threading.Interlocked.Exchange(ref _rangeBusy, 0);
                }
            });
        }

        /// <summary>True when the rim sits well inside the narrower range and
        /// has not moved for a moment, so the new edge cannot land on it. Uses
        /// the wheel's own axis (normalised to the range it has NOW), and falls
        /// back to the game's steering when the reader is not running.</summary>
        private bool RimInsideAndStill(int currentDeg, int targetDeg, long now)
        {
            float steer;
            var sr = _steeringReader;
            if (sr != null && sr.IsRunning && sr.LastUpdateTicks != 0) steer = sr.SteerNorm;
            else if (now - System.Threading.Interlocked.Read(ref _lastSteerTicks) <= SteerMaxAgeTicks) steer = _lastSteerNorm;
            else return false;   // no idea where the rim is: do not narrow onto it
            if (float.IsNaN(steer)) return false;

            float angle = Math.Abs(steer) * currentDeg * 0.5f;
            float limit = Math.Min(targetDeg * 0.5f - RangeInsideMarginDeg, 30f);
            bool inside = angle <= Math.Max(limit, 5f);

            // Stillness: the position must hold over the window. The first
            // sample starts the window; a held-still wheel sends no reports,
            // which reads as still, which it is.
            bool still = false;
            if (float.IsNaN(_rangeLastSteer) || Math.Abs(steer - _rangeLastSteer) * currentDeg * 0.5f > RangeStillDeg)
            {
                _rangeLastSteer = steer;
                _rangeLastSteerTicks = now;
            }
            else still = now - _rangeLastSteerTicks >= RangeStillWindow;
            return inside && still;
        }

        /// <summary>Write the range (worker thread). On a HID++ wheel the first
        /// write of a session logs what the wheel was at before it.</summary>
        private void WriteSteeringRange(int degrees)
        {
            var transport = WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString);
            int took;
            if (transport == WheelRotationRange.Transport.ClassicF8)
            {
                var f8 = _rangeF8 ?? (_rangeF8 = new LegacyLedF8Channel(m => SimHub.Logging.Current.Info(m)));
                if (!f8.Open()) { NoteRangeOpenFailure(); _rangeNextTryTicks = Stopwatch.GetTimestamp() + RangeRetryTicks; return; }
                // No read-back exists on this wheel: a true return means the
                // write left the PC.
                took = f8.SendRotationRange(degrees) ? degrees : -1;
            }
            else
            {
                var ch = EnsureRangeHidppChannel();
                if (ch == null) { _rangeNextTryTicks = Stopwatch.GetTimestamp() + RangeRetryTicks; return; }
                if (!_rangeBeforeLogged)
                {
                    _rangeBeforeLogged = true;
                    int before = ch.TryReadRotationRange();
                    if (before > 0) _rangeWheelReportsDeg = before;
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] Steering rotation: the wheel was at {(before > 0 ? before + " degrees" : "an unreadable range")} before the plugin changed it.");
                }
                took = ch.TryWriteRotationRange(degrees);
                if (took > 0) _rangeWheelReportsDeg = took;
            }

            if (took <= 0)
            {
                _rangeNextTryTicks = Stopwatch.GetTimestamp() + RangeRetryTicks;
                return;
            }
            _rangeOpenFailedLogged = false;
            NoteRangeOnWheel(degrees, remember: true);
            string note = took != degrees
                ? $" The wheel reports {took} degrees: a direct-drive wheel on one of its onboard profiles can keep that profile's own range."
                : "";
            string game = _rangeGame;
            SimHub.Logging.Current.Info(
                $"[TF4ALL] Steering rotation: set the wheel to {degrees} degrees for {game}"
                + (SteeringRangeGameUsesOtherGames(game) ? " (the rotation for other games)" : "")
                + (SteeringRangeDrawsStop ? ", with the plugin drawing the stop." : ", the wheel holding its own stop.")
                + note);
            try { SteeringRangeApplied?.Invoke(); } catch { }
        }

        /// <summary>Record the range now on the wheel: for the tick, the gauge,
        /// the G923's drawn stop and (remember) the next session. The stop is
        /// drawn only below the wheel's full travel, where its own mechanical
        /// stop already sits at the axis end.</summary>
        private void NoteRangeOnWheel(int degrees, bool remember)
        {
            _rangeOnWheelDeg = degrees;
            _rangeDrawStop = SteeringRangeDrawsStop;
            _rangeStopHalfDeg = degrees > 0 ? degrees * 0.5f : 0f;
            _rangeStopSignLogged = false;
            if (remember && RememberRangeOnWheel(degrees)) PersistSettings();
        }

        /// <summary>Store the range as the one on this wheel (for the next
        /// session). True when that changed what was stored.</summary>
        private bool RememberRangeOnWheel(int degrees)
        {
            var s = Settings;
            string key = _rangeWheelKey;
            if (s == null || key == null) return false;
            lock (_carFactsLock)
            {
                if (s.SteeringRangeLastSetByWheel == null) s.SteeringRangeLastSetByWheel = new Dictionary<string, int>();
                if (s.SteeringRangeLastSetByWheel.TryGetValue(key, out int was) && was == degrees) return false;
                s.SteeringRangeLastSetByWheel[key] = degrees;
                return true;
            }
        }

        // ---- Two-way sync (G PRO, RS50) ----------------------------------------------

        /// <summary>From the tick. Once this session's rotation is on a wheel
        /// that announces its range, keep its listener running (it hears a
        /// change the moment the wheel announces it, at no cost while the
        /// wheel is quiet) and ask the wheel every 20 s, mescon's cadence (an
        /// onboard profile switch, or a game's own SDK, can change the range
        /// without a word). A change is saved once it has held for a second:
        /// a knob being turned announces every 10 degree step, and each save
        /// writes the whole settings file. Nothing runs for a game the plugin
        /// leaves alone, or before the game's own rotation has been written:
        /// a change seen then is the game start's to settle, not the user's.</summary>
        private void ScheduleRangeListen(long now, int want)
        {
            var ch = _rangeHidpp;
            bool armed = want > 0 && !_rangeReassert && _rangeGame != null
                         && ch != null && ch.AnnouncesRotationRange;
            _rangeSyncArmed = armed;
            if (!armed)
            {
                _rangeHeardDeg = 0;
                // Off the tick: stopping takes the channel's I/O lock, which a
                // read may be holding.
                if (ch != null && ch.IsListeningForRange
                    && System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) == 0)
                {
                    Task.Run(() =>
                    {
                        try { ch.StopRangeListener(); }
                        catch { }
                        finally { System.Threading.Interlocked.Exchange(ref _rangeBusy, 0); }
                    });
                }
                return;
            }

            bool start = !ch.IsListeningForRange && now >= _rangeNextListenTicks;
            bool query = now >= _rangeNextQueryTicks;
            bool settle = false;
            int heard = ch.LastKnownRangeDeg;
            if (heard > 0 && heard != _rangeWheelReportsDeg)
            {
                if (heard != _rangeHeardDeg) { _rangeHeardDeg = heard; _rangeHeardSinceTicks = now; }
                else settle = now - _rangeHeardSinceTicks >= RangeSettleTicks;
            }
            if (!start && !query && !settle) return;
            if (System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) != 0) return;
            if (start) _rangeNextListenTicks = now + RangeRetryTicks;
            if (query) _rangeNextQueryTicks = now + RangeQueryTicks;
            Task.Run(() =>
            {
                try
                {
                    if (start && !ch.StartRangeListener() && !_rangeListenFailLogged)
                    {
                        _rangeListenFailLogged = true;
                        SimHub.Logging.Current.Info(
                            "[TF4ALL] Steering rotation: could not listen for changes made on the wheel; asking it every 20 s instead.");
                    }
                    if (query) ch.TryReadRotationRange();
                    if (settle) FollowWheelRange();
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _rangeBusy, 0); }
            });
        }

        /// <summary>Worker, under the busy flag (so never mid-write). Take what
        /// the wheel last told us; a change from a value already known is a
        /// change made outside the plugin, saved when sync is armed. The first
        /// value on a connection is only learned.</summary>
        private void FollowWheelRange()
        {
            var ch = _rangeHidpp;
            if (ch == null) return;
            int heard = ch.LastKnownRangeDeg;
            int was = _rangeWheelReportsDeg;
            if (heard <= 0 || heard == was) return;
            _rangeWheelReportsDeg = heard;
            if (was > 0)
            {
                if (_rangeSyncArmed) AdoptWheelRange(heard, was);
                else SimHub.Logging.Current.Info(
                    $"[TF4ALL] Steering rotation: the wheel went from {was} to {heard} degrees outside the plugin. No rotation is being kept for this game, so nothing is saved.");
            }
            try { SteeringRangeApplied?.Invoke(); } catch { }
        }

        /// <summary>Save a rotation set on the wheel itself into the setting
        /// that supplied the one it replaced (the car's, the game's, or "Other
        /// games"), so the plugin agrees with the wheel and the next session
        /// writes the user's choice. A value outside what the panel offers (a
        /// 90 degree wheel, the classic sign of a range written by mistake) is
        /// logged and left out.</summary>
        private void AdoptWheelRange(int heard, int was)
        {
            var s = Settings;
            string game = _rangeGame;
            if (s == null || string.IsNullOrEmpty(game)) return;
            int min = SteeringRangeMinDeg, max = SteeringRangeMaxDeg;
            if (heard < min || heard > max)
            {
                SimHub.Logging.Current.Info(
                    $"[TF4ALL] Steering rotation: the wheel went from {was} to {heard} degrees, outside the {min} to {max} the plugin offers; not saved.");
                return;
            }
            int deg = WheelRotationRange.Clamp(heard, _hidWheelPid, _hidWheelProductString);
            string carKey = SteeringRangeCarKey(game, _activeCarId);
            string where;
            lock (_carFactsLock)
            {
                bool gameEntry = s.SteeringRangeByGame != null
                                 && s.SteeringRangeByGame.TryGetValue(game, out int g) && g > 0;
                bool carEntry = carKey != null && s.SteeringRangeByCar != null
                                && s.SteeringRangeByCar.TryGetValue(carKey, out int c) && c > 0;
                switch (WheelRotationRange.SyncTargetFor(gameEntry, carEntry, s.SteeringRangeOtherGames))
                {
                    case WheelRotationRange.SyncTarget.Car:
                        s.SteeringRangeByCar[carKey] = deg; where = "this car's rotation in " + game; break;
                    case WheelRotationRange.SyncTarget.Game:
                        s.SteeringRangeByGame[game] = deg; where = game + "'s rotation"; break;
                    case WheelRotationRange.SyncTarget.OtherGames:
                        s.SteeringRangeOtherGames = deg; where = "the rotation for other games"; break;
                    default:
                        return;
                }
                RememberRangeOnWheel(deg);
            }
            NoteRangeOnWheel(deg, remember: false);
            System.Threading.Interlocked.Increment(ref _rangeAdoptCount);
            PersistSettings();
            SimHub.Logging.Current.Info(
                $"[TF4ALL] Steering rotation: set to {heard} degrees on the wheel itself (it was {was}); saved as {where}.");
        }

        private void NoteRangeOpenFailure()
        {
            if (_rangeOpenFailedLogged) return;
            _rangeOpenFailedLogged = true;
            SimHub.Logging.Current.Warn(
                "[TF4ALL] Steering rotation: could not open the wheel's settings channel; retrying every few seconds.");
        }

        private void ResetSteeringRangeState()
        {
            _rangeBeforeLogged = false;
            _rangeWheelReportsDeg = 0;
            _rangePendingDeg = -1;
            _rangeReassert = true;
            _rangeSyncArmed = false;
            _rangeNextListenTicks = _rangeNextQueryTicks = 0;
            _rangeHeardDeg = 0;
            _rangeListenFailLogged = false;
            // What the plugin last set on this wheel is still on it: nothing is
            // ever put back. Clamped in case the wheel now reports a narrower
            // maximum (a G PRO switched into G923 mode).
            int last = 0;
            var d = Settings?.SteeringRangeLastSetByWheel;
            if (_rangeWheelKey != null && d != null && d.TryGetValue(_rangeWheelKey, out int v))
                last = WheelRotationRange.Clamp(v, _hidWheelPid, _hidWheelProductString);
            NoteRangeOnWheel(last, remember: false);
            var ch = _rangeHidpp; _rangeHidpp = null;
            try { ch?.Dispose(); } catch { }
            var f8 = _rangeF8; _rangeF8 = null;
            try { f8?.Dispose(); } catch { }
        }

        /// <summary>From End(): let a write in flight finish, then close the
        /// channels. Nothing is put back: the rotation is the user's setting.</summary>
        private void CloseSteeringRangeChannels()
        {
            for (int i = 0; i < 10 && System.Threading.Volatile.Read(ref _rangeBusy) != 0; i++)
                System.Threading.Thread.Sleep(50);
            var ch = _rangeHidpp; _rangeHidpp = null;
            try { ch?.Dispose(); } catch { }
            var f8 = _rangeF8; _rangeF8 = null;
            try { f8?.Dispose(); } catch { }
        }

        // ---- The drawn stop (FFB thread) -------------------------------------------

        /// <summary>The G923's range as far as anything has shown us, for the
        /// stop's ramp: the last range write seen on the USB bus (G HUB's, a
        /// game's or ours), else what the wheel reported (the Xbox edition
        /// can), else what the plugin set. 0 = unknown, which still gets a
        /// stop: the axis pins at the edge whatever the degrees. FFB thread.</summary>
        private int StopRangeDeg(out string source)
        {
            int seen = _ffbTap?.ObservedRotationRangeDeg ?? 0;
            if (seen > 0) { source = "seen on USB"; return seen; }
            int rep = _rangeWheelReportsDeg;
            if (rep > 0) { source = "the wheel reports it"; return rep; }
            float half = _rangeStopHalfDeg;
            if (half > 0f) { source = "set by the plugin"; return (int)(half * 2f + 0.5f); }
            source = "not known";
            return 0;
        }

        /// <summary>The stop's blend inputs, for a G923 at the edge of its
        /// rotation, whoever set it. Same sign space as the stationary spring
        /// and the classic spring evaluator (before the device's
        /// FfbInvertSign): with the default inversion on, a rim right of center
        /// is pulled back by a POSITIVE value. The device then applies the
        /// inversion, so when a preset turns it off the stop is pre-flipped
        /// here to stay a stop. False on a wheel that holds its own.</summary>
        private bool TryComputeSteeringRangeStop(out float amount, out float target, out float steer)
        {
            amount = target = steer = 0f;
            if (!_rangeDrawStop) return false;
            // The takeover routes author in their own sign space and carry the
            // sim's own lock; never draw a second wall there.
            if (_forceMode == ForceModeIRacing) return false;
            var s = Settings;
            float strength = s?.SteeringRangeStopStrength ?? 1f;
            if (strength <= 0f) return false;
            var sr = _steeringReader;
            if (sr == null || !sr.IsRunning || sr.LastUpdateTicks == 0) return false;

            float axis = sr.SteerNorm;
            if (axis > 1f) axis = 1f; else if (axis < -1f) axis = -1f;

            // Axis speed from the reader's own reports. A still rim sends none,
            // so a stale report decays the speed rather than holding it.
            long rep = sr.LastUpdateTicks;
            long now = Stopwatch.GetTimestamp();
            if (rep != _rangeStopLastReportTicks)
            {
                double dt = (rep - _rangeStopLastReportTicks) / (double)Stopwatch.Frequency;
                if (_rangeStopLastReportTicks != 0 && dt > 0 && dt < 0.1)
                {
                    float inst = (float)((axis - _rangeStopLastAxis) / dt);
                    _rangeStopSpeed += 0.3f * (inst - _rangeStopSpeed);
                }
                _rangeStopLastAxis = axis;
                _rangeStopLastReportTicks = rep;
            }
            else if (now - rep > Stopwatch.Frequency / 20)
                _rangeStopSpeed *= 0.9f;

            int deg = StopRangeDeg(out string source);
            SteeringRangeStop.Compute(axis, _rangeStopSpeed, deg * 0.5f, strength, out amount, out target);
            if (amount <= 0f) return true;

            // The inversion the device will ACTUALLY apply: the arcade sources
            // skip it (FfbBypassInvert), and a stop that ignored that would push
            // outward on a cabinet.
            var dv = _device;
            bool inverts = dv == null || (dv.FfbInvertSign && !dv.FfbBypassInvert && !dv.FfbBypassTapCorrections);
            float flip = inverts ? 1f : -1f;
            target *= flip;
            steer = axis * flip;
            // Once per range: where the stop engaged, against what range, and
            // the sign, which a G923 owner's log has to confirm.
            if (!_rangeStopSignLogged || deg != _rangeStopLoggedDeg)
            {
                _rangeStopSignLogged = true;
                _rangeStopLoggedDeg = deg;
                SimHub.Logging.Current.Info(
                    $"[TF4ALL] Steering rotation stop engaged: rim at {axis:F3} of the axis, range "
                    + (deg > 0 ? deg + " degrees (" + source + ")" : "not known (full travel, or set outside the plugin and not seen)")
                    + $", stop target {target:F2} (invert {(flip > 0 ? "on" : "off")}). If the wheel is thrown OUTWARD here, the sign is wrong.");
            }
            return true;
        }
    }
}
