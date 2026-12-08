// Steering rotation: the wheel's own lock-to-lock range, set from the panel
// and remembered per game or car when asked, and the stop at its edge where
// the wheel will not hold one itself.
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
// option). Its direction is unconfirmed on a real G923, so the NOSTOP access
// code turns it off (SteeringRangeStopOff). It is drawn at the wheel's full
// travel too, where the mechanical stop already is: skipping it there was
// tried (2026-12-06) and taken back out, because every way of knowing the
// range "for sure" (the USB capture, the wheel's own answer, the plugin's last
// write) can be stale without anything saying so, and a wrong skip leaves a
// rotation narrowed in G HUB with no stop at all, the case this exists for.
//
// Rules this file keeps:
//   * The panel is a control for the wheel (owner, 2026-12-01). Moving the
//     slider sets the wheel, and keeps it for the game while "Remember for
//     this game" is ticked, which it is by default (owner, 2026-12-04);
//     unticked, the set is one-time. "Remember for this car" is separate and
//     wins over the game's. A remembered rotation is set each time its game
//     starts (or its car is driven). With nothing remembered the wheel is
//     left exactly as it is, so a rotation set on the base or in G HUB stays
//     in charge, and nobody who never moves the slider is touched. Nothing is
//     ever put back.
//   * "The game" is the profile SimHub is set to, running or not (owner,
//     2026-12-06). Its rotation is set when the profile is selected or
//     SimHub starts on it, and again when the game's process starts. "The
//     car" is the one last driven, held through pauses and menus, and a car
//     counts as driven only once the game names it live: never a car preset
//     being edited, a car picked in the car picker, or an id a source goes
//     on holding after the game stopped (Forza's last ordinal, the Farming
//     Simulator pipe). Editing a preset must not move the wheel.
//   * A remembered rotation stays asked for until a write lands. A write
//     that fails is retried every few seconds and the panel says so.
//   * A wheel that drops off and comes back is at its own range, so its
//     remembered rotation is set again. Noticed through the stream's fault
//     in Normal mode; otherwise through the settings channel going silent
//     (G PRO, RS50) or, for a PlayStation G923, which cannot be read, the
//     wheel reappearing on the bus.
//   * Narrowing waits until the rim is inside the new range by a small
//     margin (owner, 2026-12-04: not until it is centered and still): a
//     range that lands with the rim past its edge snaps the wheel (mescon's
//     warning, measured on the direct-drive wheels). Widening never snaps it.
//     Whether a write narrows is judged against what the wheel is at NOW:
//     its own answer on a HID++ wheel, read on the worker right before the
//     write; on a PlayStation G923, what was seen on the bus or set on this
//     connection, else its full travel. Never against what the plugin set
//     in an earlier session, which the wheel's menu or G HUB may have
//     widened since.
//   * While a game is running, every change, wider too, waits until the rim
//     is near center (owner, 2026-12-08). The wheel reports its position as a
//     share of its range, so a change moves that number at once while the rim
//     stands still, and the game turns the car by the difference: a 270 that
//     landed with the rim at 122 degrees jerked the wheel in Assetto Corsa.
//     The plugin's own motion readers are told the jump is not motion
//     (NoteAxisRescale), or the rendered damper answers it with a kick.
//   * The rotation the plugin last set on each wheel is remembered on this
//     PC (SteeringRangeLastSetByWheel), because it stays on the wheel across
//     sessions and a PlayStation G923 cannot report it.
//   * Only the panel changes a remembered rotation (owner, 2026-12-01). A
//     change made on the wheel or in G HUB is never saved on its own: an
//     onboard profile switch also changes the range, and it is not a choice
//     about this game. The panel shows the change and offers a Remember
//     button. On the G PRO and RS50 the plugin hears it through a passive
//     receiver on the 0x8138 announcements (which never times out), with a
//     read every 20 s for changes the wheel does not announce; on a G923, the
//     USB tap sees G HUB's write.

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
        private volatile string _rangeGame;            // the game the range belongs to (sticky over pauses)
        private volatile string _rangeCarId;           // the car last driven in it (sticky over pauses and menus)
        private long _rangeGameGoneSinceTicks;
        private bool _rangeGameRunning;                // the game's process is up
        private long _rangeNotRunningSinceTicks;
        private volatile bool _rangeReassert;          // a new session or car: write even if unchanged
        private int _rangeReassertGen;                 // bumped whenever _rangeReassert is raised
        private volatile int _rangeWaitingForRimDeg;   // a narrowing held until the rim is inside it, 0 = none
        private volatile bool _rangeWaitingBlind;      // ...and nothing says where the rim is
        private volatile bool _rangeWriteFailing;      // the last write did not reach the wheel
        private volatile bool _rangeOnWheelThisSession; // _rangeOnWheelDeg was written (or confirmed) on this connection
        private long _rangeDeferLogTicks;
        private bool _rangeOpenFailedLogged;
        private int _rangeAskDeg;                      // the panel's one-time set, 0 = none (UI thread writes)
        private volatile bool _rangeClosing;           // End() is closing the channels: open nothing
        private int _rangeReadFails;                   // reads in a row that got no answer
        private long _rangeReadbackHoldTicks;          // the panel's read-back stands down until then
        private volatile string _carNamedLiveId;       // the car the game last named live (DataUpdate), never a pick or a held id
        private volatile bool _rangeChannelLost;       // a channel that had answered went silent: ask for the rotation again
        private bool _rangeReadAnswered;               // a read answered on the open channel (worker, under the busy flag)
        private int _rangeHeardBeforeLoss;             // what that channel last heard before it went silent (worker)
        private volatile int _rangeLossGen = -1;       // the re-assert raised for that silence
        private volatile bool _rangeEditHold;          // a car preset edit is starting or ending
        private volatile bool _rangeWheelLost;         // a wheel whose stream faulted is back: start over
        private volatile bool _rangeFaultSeen;         // the stream faulted; the wheel is not back yet
        private long _lastSteerMovedTicks;             // when the game's steering last changed (not just arrived)
        private int _rangeFailCount;                   // writes in a row that did not reach the wheel
        private string _rangeCarCandidate;             // a new active car, seen on one tick so far
        private WheelSteeringReader _rangeRimReader;   // the rim, for a narrowing, where no reader runs
        private int _rangeRimReaderBusy;
        private long _rangeNextPresenceTicks;          // next look for a PlayStation G923 on the bus
        private volatile int _rangePresence = -1;      // that wheel on the bus: 1 here, 0 gone, -1 not looked
        private volatile bool _rangeBusChanged;        // a device came or went: look now
        private bool _rangeBusWatchTried;              // subscribed to HidSharp's device-change event (tick)
        private object _rangeBusHandler;               // that handler; object, so the field never needs the event's type

        // Following the wheel (G PRO, RS50): hearing a change made outside
        // the plugin, so the panel can show it. Nothing is saved from here.
        private volatile bool _rangeSyncArmed;         // a remembered rotation is on the wheel: follow it
        private long _rangeNextListenTicks;            // next try at starting the listener
        private long _rangeNextQueryTicks;
        private int _rangeHeardDeg;                    // a change heard, waiting to hold
        private long _rangeHeardSinceTicks;
        private bool _rangeListenFailLogged;

        // The drawn stop, read by the FFB thread. Whether this wheel needs us
        // to draw it, and half of what the plugin set on it (0 = nothing).
        private volatile bool _rangeDrawStop;
        private volatile float _rangeStopHalfDeg;
        private volatile bool _rangeStopOff;           // the NOSTOP access code
        private long _rangeStopLastCallTicks;
        private long _rangeStopRampStartTicks;
        private float _rangeStopFade = 1f;             // 0..1 while the stop fades in (FFB thread)
        private volatile bool _rangeStopFadeAsked;     // a range write just landed: fade the stop in
        private bool _rangeStopOnKeepalive;
        private int _rangeStopLoggedDeg = -1;
        private float _rangeStopLastAxis;
        private long _rangeStopLastReportTicks;
        private float _rangeStopSpeed;
        private bool _rangeStopSignLogged;
        private long _axisRescaleUntilTicks;           // a range write is moving the axis under a still rim (NoteAxisRescale)

        private static readonly long RangeDebounceTicks   = Stopwatch.Frequency * 2 / 5;   // 400 ms
        // How long the motion readers take the axis as still around a range
        // write: through the write itself (cut short once it returns), then
        // long enough after it for the wheel's next reports to carry the new
        // range.
        private static readonly long AxisRescaleWriteTicks = Stopwatch.Frequency;           // 1 s, until the write returns
        private static readonly long AxisRescaleAfterTicks = Stopwatch.Frequency * 3 / 20;  // 150 ms after it
        private static readonly long RangeRetryTicks      = Stopwatch.Frequency * 3;
        private static readonly long RangeGameGraceTicks  = Stopwatch.Frequency * 5;
        private static readonly long RangeStopRampTicks   = Stopwatch.Frequency * 3 / 10;  // 300 ms
        private static readonly long RangeSettleTicks     = Stopwatch.Frequency;           // a heard change must hold 1 s
        private static readonly long RangeQueryTicks      = Stopwatch.Frequency * 20;      // ask, for changes not announced
        private static readonly long RangePresenceTicks   = Stopwatch.Frequency * 5;       // look for a wheel that cannot be asked

        /// <summary>Stored as a game's rotation when its "Remember for this
        /// game" box is unticked: that box is ticked by default (owner,
        /// 2026-12-04), so a game with no entry remembers what the slider
        /// sets there, and this marks the one that should not.</summary>
        private const int SteeringRangeGameNotRemembered = -1;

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
        /// <summary>The game the panel's range applies to: the one SimHub is
        /// set to (owner, 2026-12-06: the profile, running or not), held
        /// through a pause. Never the game of a car preset being edited
        /// offline, which pins _activeGame to that car's game.</summary>
        public string SteeringRangeGame
        {
            get
            {
                string g = _rangeGame;
                if (g != null) return g;
                return IsOfflineEditingCar ? null : _activeGame;
            }
        }

        /// <summary>The car the panel's range applies to: the one last driven
        /// in this game, held through a pause or a menu (where the game stops
        /// naming it). Never a car only picked for editing.</summary>
        public string SteeringRangeCarId => _rangeCarId;

        /// <summary>True when the last write did not reach the wheel (it is
        /// retried every few seconds), for the panel's status line.</summary>
        public bool SteeringRangeWriteFailing => _rangeWriteFailing;

        /// <summary>True while a write is on its way to the wheel: a one-time
        /// set, or the remembered rotation not yet (or not again) written.</summary>
        public bool SteeringRangeWritePending
        {
            get
            {
                if (MasterMode == TrueforceMasterMode.Off) return false;
                if (SteeringRangeAskDeg > 0) return true;
                int want = WantedSteeringRangeDeg(SteeringRangeGame);
                return want > 0 && (want != _rangeOnWheelDeg || _rangeReassert);
            }
        }

        /// <summary>The range the narrowing check assumes the wheel is at
        /// (WheelRotationRange.NarrowingBaseDeg): the wheel's own word on a
        /// HID++ wheel, else what was seen on the bus or set on this
        /// connection, else its full travel. Never a range carried over from
        /// an earlier session.</summary>
        private int RangeGateBaseDeg(int targetDeg)
        {
            int max = SteeringRangeMaxDeg;
            if (WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString) == WheelRotationRange.Transport.Hidpp)
                return WheelRotationRange.NarrowingBaseDeg(_rangeHidpp?.LastKnownRangeDeg ?? 0, 0, max);
            // The plugin's own earlier write is not trusted when the same
            // rotation is being sent AGAIN (a remembered rotation re-asserted,
            // or the panel's pick pressed again): sending it again is for the
            // case where something changed the wheel since, unseen.
            int set = _rangeOnWheelThisSession && !_rangeReassert ? _rangeOnWheelDeg : 0;
            if (set == targetDeg) set = 0;
            return WheelRotationRange.NarrowingBaseDeg(_ffbTap?.ObservedRotationRangeDeg ?? 0, set, max);
        }

        /// <summary>The range the wheel is at now, when anything has told us:
        /// what was last seen or heard from the wheel, else what the plugin
        /// set. 0 when nobody knows (a PlayStation G923 the plugin never set,
        /// with no range write seen on the USB bus).</summary>
        public int SteeringRangeKnownDeg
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
                return _rangeOnWheelDeg;
            }
        }

        /// <summary>The range the wheel is at now, as best we know it, else its
        /// full travel (where every wheel powers up), for the gauge and the
        /// dash. 0 with no supported wheel.</summary>
        public int SteeringRangeCurrentDeg
        {
            get
            {
                if (!SteeringRangeSupported) return 0;
                int known = SteeringRangeKnownDeg;
                return known > 0 ? known : SteeringRangeMaxDeg;
            }
        }

        // ---- The game's own rotation -----------------------------------------
        //
        // Games like Assetto Corsa, iRacing and RaceRoom keep their own number
        // for the wheel's rotation and scale the car's steering and their soft
        // lock by it, so the wheel set here without the game told the same
        // number puts the car's lock in the wrong place on the rim (owner,
        // 2026-12-08). The rotation is set on the wheel; the game's setting is
        // supposed to match it. The panel says so, and where the plugin can
        // read the game's number, says when the two differ.

        /// <summary>How the panel's game learns the wheel's rotation (None for
        /// a game that spreads the car's lock over whatever the wheel turns).</summary>
        public WheelRotationRange.GameRotationSource SteeringRangeGameSource =>
            WheelRotationRange.GameOwnRotation(SteeringRangeGame);

        /// <summary>True when the plugin has a say in the wheel's rotation
        /// here: a rotation remembered for this game or car, or one it set
        /// since the wheel connected.</summary>
        public bool SteeringRangeSetByPluginHere =>
            SteeringRangeRememberedHere > 0 || (_rangeOnWheelThisSession && _rangeOnWheelDeg > 0);

        /// <summary>The rotation the panel's game was told, where the plugin
        /// can read it, else 0: Assetto Corsa's controls.ini, and RaceRoom's
        /// Manual setting while its reader runs (Auto sets the wheel to each
        /// car itself). UI thread.</summary>
        public int SteeringRangeGameSettingDeg
        {
            get
            {
                string g = SteeringRangeGame;
                if (string.Equals(g, "AssettoCorsa", StringComparison.Ordinal)) return AcSteerLockDeg();
                if (IsR3EGame(g))
                {
                    long t = System.Threading.Interlocked.Read(ref _r3eSessionTicks);
                    if (t == 0 || Stopwatch.GetTimestamp() - t > Stopwatch.Frequency * 5) return 0;
                    int deg = _r3eWheelRotationSettingDeg;
                    return deg >= 180 ? deg : 0;
                }
                return 0;
            }
        }

        private long _acLockCheckedTicks;
        private DateTime _acLockFileTime;
        private int _acLockDeg;

        /// <summary>Assetto Corsa's LOCK from Documents\Assetto Corsa\cfg\
        /// controls.ini (WheelRotationRange.TryParseAcSteerLock), 0 when it
        /// says nothing about the wheel. The file's time is looked at no more
        /// than every 2 s and the file read only when it changed: the panel
        /// asks four times a second while it is open. UI thread.</summary>
        private int AcSteerLockDeg()
        {
            long now = Stopwatch.GetTimestamp();
            if (_acLockCheckedTicks != 0 && now - _acLockCheckedTicks < Stopwatch.Frequency * 2) return _acLockDeg;
            _acLockCheckedTicks = now;
            try
            {
                string path = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Assetto Corsa", "cfg", "controls.ini");
                var fi = new System.IO.FileInfo(path);
                if (!fi.Exists) { _acLockDeg = 0; _acLockFileTime = default(DateTime); return 0; }
                if (fi.LastWriteTimeUtc == _acLockFileTime) return _acLockDeg;
                string text;
                using (var fs = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read,
                                                         System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                using (var rd = new System.IO.StreamReader(fs))
                    text = rd.ReadToEnd();
                _acLockFileTime = fi.LastWriteTimeUtc;
                _acLockDeg = WheelRotationRange.TryParseAcSteerLock(text, out int deg) ? deg : 0;
            }
            catch { _acLockDeg = 0; }
            return _acLockDeg;
        }

        /// <summary>The panel's one-time set still waiting to reach the wheel
        /// (debounce, or a narrowing waiting for the rim), 0 when none.</summary>
        public int SteeringRangeAskDeg => System.Threading.Volatile.Read(ref _rangeAskDeg);

        /// <summary>The panel's slider: set the wheel to this once, as soon as
        /// it is safe. Saves nothing; the panel saves a remembered rotation
        /// itself. A game starting with its own remembered rotation replaces
        /// a set still waiting.</summary>
        public void SetSteeringRangeNow(int degrees)
        {
            int deg = degrees > 0 ? WheelRotationRange.Clamp(degrees, _hidWheelPid, _hidWheelProductString) : 0;
            System.Threading.Volatile.Write(ref _rangeAskDeg, deg);
            // Someone is at the panel: try at the usual debounce, not at the
            // end of a wait left by earlier failures (which a new failure
            // simply starts again).
            if (deg > 0) System.Threading.Interlocked.Exchange(ref _rangeNextTryTicks, 0);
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
        /// written), at most every 3 s, so the panel shows a range set on the
        /// wheel's own menu. For the panel while the section is on screen;
        /// the PlayStation G923 has no read-back and is skipped.</summary>
        public void RequestSteeringRangeReadback()
        {
            // While the plugin follows the wheel, its listener and its own
            // reads cover this. Off touches nothing, a read included.
            if (_shuttingDown || _rangeClosing || !SteeringRangeSupported || _rangeSyncArmed) return;
            if (MasterMode == TrueforceMasterMode.Off) return;
            if (WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString) != WheelRotationRange.Transport.Hidpp) return;
            long now = Stopwatch.GetTimestamp();
            if (now - _rangeLastReadbackTicks < Stopwatch.Frequency * 3) return;
            if (now < System.Threading.Interlocked.Read(ref _rangeReadbackHoldTicks)) return;
            if (System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) != 0) return;
            _rangeLastReadbackTicks = now;
            Task.Run(() =>
            {
                try
                {
                    var ch = EnsureRangeHidppChannel();
                    // A channel that will not open costs an enumeration and a
                    // probe each try: for a number on a panel, try again in
                    // half a minute, not every 3 s.
                    if (ch == null)
                        System.Threading.Interlocked.Exchange(ref _rangeReadbackHoldTicks,
                            Stopwatch.GetTimestamp() + Stopwatch.Frequency * 30);
                    else { ReadRangeOnWorker(ch); FollowWheelRange(); }
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _rangeBusy, 0); }
            });
        }

        /// <summary>Worker, under the busy flag. Ask the wheel its range; -1
        /// when it does not answer. Two silent reads in a row mean the handle
        /// is dead (the wheel was unplugged and plugged back in, which leaves
        /// the wheel's identity the same and the channel open on nothing), so
        /// the channel is dropped and the next use opens a fresh one.</summary>
        private int ReadRangeOnWorker(WheelLedChannel ch, bool drain = false)
        {
            int deg = ch.TryReadRotationRange(drain);
            if (deg > 0) { _rangeReadFails = 0; _rangeReadAnswered = true; return deg; }
            if (++_rangeReadFails >= 2)
            {
                // A channel that had answered went silent: the wheel dropped
                // off. A power cycle keeps its identity, and in LIGHTSYNC only
                // mode there is no stream to fault, so nothing else notices;
                // it comes back at its own range, and the tick asks for the
                // remembered rotation again. Not for a channel that never
                // answered: that wheel cannot be read, and asking again would
                // write each time the 20 s follow read gave up.
                if (_rangeReadAnswered)
                {
                    // Kept before the drop forgets it: a wheel that answers
                    // again at this same range never reset (WriteSteeringRange).
                    _rangeHeardBeforeLoss = _rangeWheelReportsDeg;
                    _rangeChannelLost = true;
                }
                DropRangeChannels();
            }
            return deg;
        }

        /// <summary>Worker, under the busy flag. Close the settings channels
        /// after a write or read that went nowhere, so the next one reopens
        /// them. What the wheel last reported goes with the connection.</summary>
        private void DropRangeChannels()
        {
            _rangeReadFails = 0;
            _rangeReadAnswered = false;
            var ch = _rangeHidpp; _rangeHidpp = null;
            try { ch?.Dispose(); } catch { }
            var f8 = _rangeF8; _rangeF8 = null;
            try { f8?.Dispose(); } catch { }
            _rangeWheelReportsDeg = 0;
            // A wheel that was unplugged came back at its own range, not ours.
            _rangeOnWheelThisSession = false;
        }

        /// <summary>The settings-only HID++ channel, opened on first use and
        /// kept. Null when it will not open (logged once per episode). A new
        /// connection starts with no idea of the range, so the first thing it
        /// hears is learned, never taken for a change made on the wheel.</summary>
        private WheelLedChannel EnsureRangeHidppChannel()
        {
            var ch = _rangeHidpp;
            if (_rangeClosing) return null;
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
            // End() may have closed everything while this one was opening.
            if (_rangeClosing) { try { ch.Dispose(); } catch { } return null; }
            _rangeReadFails = 0;
            _rangeHidpp = ch;
            return ch;
        }

        // ---- Settings ----------------------------------------------------------

        /// <summary>Null with no game or car, and for the placeholder id SimHub
        /// invents for a game that names no car ("DC__" plus its own startup
        /// time: Farming Simulator without the mod, custom games). It differs
        /// every session, so a rotation kept under it would never be found
        /// again.</summary>
        private static string SteeringRangeCarKey(string game, string carId) =>
            string.IsNullOrEmpty(game) || string.IsNullOrEmpty(carId) || IsSimHubPlaceholderCarId(carId)
                ? null : game + "|" + carId;

        /// <summary>The game's range in degrees, 0 when it has none.</summary>
        public int GetSteeringRangeForGame(string game)
        {
            var d = Settings?.SteeringRangeByGame;
            if (d == null || string.IsNullOrEmpty(game)) return 0;
            return d.TryGetValue(game, out int v) && v > 0 ? v : 0;
        }

        /// <summary>True while the game's "Remember for this game" box is
        /// ticked: it has a remembered rotation, or none yet and the box was
        /// never unticked (ticked by default).</summary>
        public bool SteeringRangeRemembersGame(string game)
        {
            var d = Settings?.SteeringRangeByGame;
            if (string.IsNullOrEmpty(game)) return false;
            return d == null || !d.TryGetValue(game, out int v) || v != SteeringRangeGameNotRemembered;
        }

        /// <summary>Remember the game's range. remember false unticks the
        /// game's box: what it had is dropped, and the slider's sets there are
        /// one-time; the wheel is left as it is. Saves unless persist is false
        /// (a slider drag, which the panel saves once it settles). False when
        /// there was nowhere to keep it.</summary>
        public bool SetSteeringRangeForGame(string game, int degrees, bool remember = true, bool persist = true)
        {
            var s = Settings;
            if (s == null || string.IsNullOrEmpty(game)) return false;
            // Under the serialize lock: a save from a worker walks these
            // dictionaries.
            lock (_carFactsLock)
            {
                if (s.SteeringRangeByGame == null) s.SteeringRangeByGame = new Dictionary<string, int>();
                if (!remember) s.SteeringRangeByGame[game] = SteeringRangeGameNotRemembered;
                else if (degrees > 0) s.SteeringRangeByGame[game] = degrees;
                else s.SteeringRangeByGame.Remove(game);
            }
            if (persist) PersistSettings();
            return true;
        }

        /// <summary>The active car's own range, 0 when none is remembered.</summary>
        public int GetSteeringRangeForActiveCar()
        {
            var d = Settings?.SteeringRangeByCar;
            string key = SteeringRangeCarKey(SteeringRangeGame, _rangeCarId);
            if (d == null || key == null) return 0;
            return d.TryGetValue(key, out int v) && v > 0 ? v : 0;
        }

        /// <summary>True when a car is known, so a per-car range can be kept.</summary>
        public bool SteeringRangeHasCar => SteeringRangeCarKey(SteeringRangeGame, _rangeCarId) != null;

        /// <summary>True while the car's "Remember for this car" box is
        /// ticked: it has an entry, which holds 0 until there is a rotation
        /// to keep (the box was ticked while nobody knew what the wheel was
        /// at; the next slider move or Remember press fills it in).</summary>
        public bool SteeringRangeRemembersCar
        {
            get
            {
                var d = Settings?.SteeringRangeByCar;
                string key = SteeringRangeCarKey(SteeringRangeGame, _rangeCarId);
                return d != null && key != null && d.ContainsKey(key);
            }
        }

        /// <summary>Remember the active car's range, which needs no game entry
        /// and wins over the game's. remember false unticks the car's box and
        /// forgets it; remember true with 0 degrees ticks it with nothing to
        /// keep yet. Same contract as SetSteeringRangeForGame.</summary>
        public bool SetSteeringRangeForActiveCar(int degrees, bool remember = true, bool persist = true)
        {
            var s = Settings;
            string key = SteeringRangeCarKey(SteeringRangeGame, _rangeCarId);
            if (s == null || key == null) return false;
            lock (_carFactsLock)
            {
                if (s.SteeringRangeByCar == null) s.SteeringRangeByCar = new Dictionary<string, int>();
                if (!remember) s.SteeringRangeByCar.Remove(key);
                else s.SteeringRangeByCar[key] = degrees > 0 ? degrees : 0;
            }
            if (persist) PersistSettings();
            return true;
        }

        /// <summary>The rotation a Remember box keeps when it is ticked with
        /// nothing remembered here: a set still on its way, else the angle
        /// the wheel is known to be at, else 0 (nothing to keep yet). Never
        /// the slider's placeholder: with the wheel's angle unknown the
        /// slider rests at full travel, and keeping that would write it to
        /// the wheel of someone who only ticked a box.</summary>
        public int SteeringRangeAngleToKeep
        {
            get
            {
                // A set on its way first: it is what the user just chose, and
                // the wheel's old angle would override it once kept.
                int ask = SteeringRangeAskDeg;
                if (ask > 0) return ask;
                int known = SteeringRangeKnownDeg;
                if (known >= SteeringRangeMinDeg && known <= SteeringRangeMaxDeg)
                    return WheelRotationRange.Clamp(known, _hidWheelPid, _hidWheelProductString);
                return 0;
            }
        }

        /// <summary>What the wheel should be at in this game, already clamped
        /// to it, or 0 (leave it as it is): the car's remembered rotation, else
        /// the game's (WheelRotationRange.RememberTargetFor).</summary>
        private int WantedSteeringRangeDeg(string game)
        {
            if (string.IsNullOrEmpty(game) || MasterMode == TrueforceMasterMode.Off) return 0;
            var s = Settings;
            if (s == null) return 0;
            int deg = 0;
            string carKey = SteeringRangeCarKey(game, _rangeCarId);
            if (carKey == null || s.SteeringRangeByCar == null
                || !s.SteeringRangeByCar.TryGetValue(carKey, out deg) || deg <= 0)
            {
                deg = 0;
                if (s.SteeringRangeByGame != null && s.SteeringRangeByGame.TryGetValue(game, out int g)) deg = g;
            }
            return deg > 0 ? WheelRotationRange.Clamp(deg, _hidWheelPid, _hidWheelProductString) : 0;
        }

        /// <summary>The rotation remembered for the panel's game and car,
        /// clamped to the wheel; 0 = nothing remembered, the wheel is left as
        /// it is.</summary>
        public int SteeringRangeRememberedHere => WantedSteeringRangeDeg(SteeringRangeGame);

        /// <summary>The angle the panel's Remember button offers to keep, 0
        /// for no button: the angle the wheel is at, when that is not what is
        /// remembered where the panel would save it (the car's when it has
        /// one, else the game's while its box is ticked). This is how a
        /// rotation set on the wheel, by an onboard profile, in G HUB or by a
        /// game is kept in one click, since only the panel changes what is
        /// remembered. None while the plugin's own write is on its way, or
        /// when the wheel's angle is not known.</summary>
        public int SteeringRangeOfferDeg
        {
            get
            {
                string game = SteeringRangeGame;
                var s = Settings;
                if (s == null || string.IsNullOrEmpty(game) || MasterMode == TrueforceMasterMode.Off) return 0;
                if (SteeringRangeAskDeg > 0 || _rangeWaitingForRimDeg > 0) return 0;
                int want = WantedSteeringRangeDeg(game);
                if (want > 0 && (_rangeOnWheelDeg != want || _rangeReassert)) return 0;
                int known = SteeringRangeKnownDeg;
                if (known < SteeringRangeMinDeg || known > SteeringRangeMaxDeg) return 0;
                known = WheelRotationRange.Clamp(known, _hidWheelPid, _hidWheelProductString);
                // Against what is remembered AS THIS WHEEL TAKES IT: a 1080 kept
                // on a G PRO is 900 on a G923, and offering to "remember 900"
                // there forever would overwrite a number that travels.
                int kept;
                switch (WheelRotationRange.RememberTargetFor(SteeringRangeRemembersGame(game), SteeringRangeRemembersCar))
                {
                    case WheelRotationRange.RememberTarget.Car:  kept = GetSteeringRangeForActiveCar(); break;
                    case WheelRotationRange.RememberTarget.Game: kept = GetSteeringRangeForGame(game); break;
                    default: return 0;
                }
                if (kept > 0) kept = WheelRotationRange.Clamp(kept, _hidWheelPid, _hidWheelProductString);
                return known != kept ? known : 0;
            }
        }

        /// <summary>The panel's Remember button: keep the rotation the wheel is
        /// at now as the car's when the car has one, else the game's (while its
        /// box is ticked). Nothing is written to the wheel; it is already
        /// there. False when there is nothing to save it into, or no usable
        /// value.</summary>
        public bool RememberSteeringRangeOnWheel()
        {
            var s = Settings;
            string game = SteeringRangeGame;
            int heard = SteeringRangeKnownDeg;
            if (s == null || string.IsNullOrEmpty(game) || heard < SteeringRangeMinDeg || heard > SteeringRangeMaxDeg)
                return false;
            int deg = WheelRotationRange.Clamp(heard, _hidWheelPid, _hidWheelProductString);
            string carKey = SteeringRangeCarKey(game, _rangeCarId);
            bool gameOn = SteeringRangeRemembersGame(game);
            string where;
            lock (_carFactsLock)
            {
                // The car's box ticked, with or without a number in it yet.
                bool carEntry = carKey != null && s.SteeringRangeByCar != null
                                && s.SteeringRangeByCar.ContainsKey(carKey);
                if (s.SteeringRangeByGame == null) s.SteeringRangeByGame = new Dictionary<string, int>();
                switch (WheelRotationRange.RememberTargetFor(gameOn, carEntry))
                {
                    case WheelRotationRange.RememberTarget.Car:
                        s.SteeringRangeByCar[carKey] = deg; where = "this car's rotation in " + game; break;
                    case WheelRotationRange.RememberTarget.Game:
                        s.SteeringRangeByGame[game] = deg; where = game + "'s rotation"; break;
                    default:
                        return false;
                }
                RememberRangeOnWheel(deg);
            }
            NoteRangeOnWheel(deg, remember: false);
            PersistSettings();
            SimHub.Logging.Current.Info(
                $"[TF4ALL] Steering rotation: remembered {deg} degrees, set outside the plugin, as {where}.");
            return true;
        }

        // ---- The tick ------------------------------------------------------------

        /// <summary>From DataUpdate. Cheap: a few compares a tick, and any wheel
        /// I/O happens on a worker.</summary>
        private void SteeringRangeTick()
        {
            if (_shuttingDown || _rangeClosing) return;
            long now = Stopwatch.GetTimestamp();
            _rangeStopOff = Settings?.SteeringRangeStopOff == true;

            // A different wheel (or none): start from what we last set on THAT
            // wheel, if anything.
            string wheelKey = _hidWheelPid == 0 ? null : _hidWheelPid.ToString("X4") + "|" + (_hidWheelProductString ?? "");
            // The same wheel back after its stream died (unplugged and plugged
            // back in, or taken and given back): its identity never changed,
            // but it came back at its own range, and every handle to it is
            // dead. Raised when it is BACK (TryBringUpDevice), not when it
            // left: starting over while it is away only queues a write at a
            // wheel that is not there.
            bool lost = _rangeWheelLost;
            if (lost || !string.Equals(wheelKey, _rangeWheelKey, StringComparison.Ordinal))
            {
                // Let a write in flight finish before its channel is disposed.
                if (System.Threading.Volatile.Read(ref _rangeBusy) != 0) return;
                if (_rangeWheelKey != null)
                    SimHub.Logging.Current.Info(lost
                        ? "[TF4ALL] Steering rotation: the wheel dropped off and came back; starting over."
                        : "[TF4ALL] Steering rotation: the wheel changed; starting over.");
                _rangeWheelLost = false;
                _rangeWheelKey = wheelKey;
                ResetSteeringRangeState();
            }
            if (wheelKey == null || !SteeringRangeSupported) return;

            // The game: the one SimHub is set to, running or not (owner,
            // 2026-12-06), held through the moments it names none. NOT while a
            // car preset is edited offline: that pins _activeGame and
            // _activeCarId to the car being edited, and following the pin
            // wrote that car's rotation to the wheel of someone only editing
            // a preset, and left it there.
            bool editing = IsOfflineEditingCar || _rangeEditHold;
            if (!editing && !string.IsNullOrEmpty(_activeGame))
            {
                if (!string.Equals(_activeGame, _rangeGame, StringComparison.Ordinal))
                {
                    _rangeGame = _activeGame;
                    _rangeCarId = null;      // the last game's car is not this game's
                    _carNamedLiveId = null;
                    RaiseRangeReassert();    // a new session: whoever touched the wheel since, ours wins
                    // A set made for the last game, still waiting for the rim,
                    // is not a set for this one.
                    System.Threading.Volatile.Write(ref _rangeAskDeg, 0);
                }
                _rangeGameGoneSinceTicks = 0;
            }
            else if (!editing && _rangeGame != null)
            {
                bool processUp = !string.IsNullOrEmpty(_usageGameName);
                if (processUp) _rangeGameGoneSinceTicks = 0;
                else if (_rangeGameGoneSinceTicks == 0) _rangeGameGoneSinceTicks = now;
                else if (now - _rangeGameGoneSinceTicks > RangeGameGraceTicks)
                {
                    _rangeGame = null;
                    _rangeCarId = null;
                    _carNamedLiveId = null;
                    _rangeGameGoneSinceTicks = 0;
                }
            }

            // The game itself starting, with SimHub already open on its
            // profile: the profile did not change, so nothing above saw it,
            // and "set again each time the game starts" would be false. A
            // start is the game's PROCESS appearing after it was gone a while.
            // Not GameRunning: on a title whose process SimHub cannot see,
            // that drops in menus and pauses, and a pause is not a start (it
            // would undo a rotation changed on the wheel mid-session). Such a
            // title gets its rotation when its profile is selected, as before.
            bool running = _gameProcessDetected;
            if (running != _rangeGameRunning)
            {
                if (!running) _rangeNotRunningSinceTicks = now;
                else if (now - _rangeNotRunningSinceTicks > RangeGameGraceTicks)
                {
                    // The car driven in the last run is not being driven now;
                    // the game's own rotation applies until it names one live
                    // again (Forza and the Farming Simulator pipe go on holding
                    // the last run's car, and Forza keeps it as the active one).
                    _rangeCarId = null;
                    _carNamedLiveId = null;
                    RaiseRangeReassert();
                }
                _rangeGameRunning = running;
            }

            // The car: the one being driven, held while the game names none (a
            // pause, a menu), since dropping to the game's rotation there and
            // back on resume would move the wheel twice for nothing. A car
            // only picked in the car picker is not being driven. Its own
            // remembered rotation is set again each time it is driven.
            if (!editing)
            {
                // Driven means the game named it live (DataUpdate's car
                // tracking keeps _carNamedLiveId). The active car alone is not
                // enough: the car picker pins it, and a source that goes on
                // holding the last run's car re-pins it over a pick (marking
                // the picked car instead let a held car through once a second
                // pick moved the mark off it).
                // A new car counts on its second tick in a row: a pick set from
                // the UI thread and a car the game names again a frame later
                // can cross for one tick, and one tick must not move the wheel.
                string car = _activeCarId;
                if (!string.IsNullOrEmpty(car) && !IsSimHubPlaceholderCarId(car)
                    && !string.Equals(car, _rangeCarId, StringComparison.Ordinal)
                    && string.Equals(car, _carNamedLiveId, StringComparison.Ordinal))
                {
                    if (string.Equals(car, _rangeCarCandidate, StringComparison.Ordinal))
                    {
                        _rangeCarCandidate = null;
                        _rangeCarId = car;
                        if (GetSteeringRangeForActiveCar() > 0) RaiseRangeReassert();
                    }
                    else _rangeCarCandidate = car;
                }
                else _rangeCarCandidate = null;
            }

            // A channel that had answered went silent and was dropped
            // (ReadRangeOnWorker). If the wheel comes back, it is at its own
            // range: asked again here, the rotation is written once the wheel
            // answers (the worker reads first and sends nothing when the wheel
            // is already there). While it is away, the tries fail and back off
            // like any failed write, and the panel says so.
            // The rim reader goes too: it was reading the wheel that went quiet,
            // and a reader healed onto a new handle keeps its last position.
            // The write may skip when the wheel answers at the range it had
            // (WriteSteeringRange), but only for a re-assert the silence alone
            // raised: one still waiting from a game, car or restart must land.
            if (_rangeChannelLost)
            {
                _rangeChannelLost = false;
                bool onlyLoss = !_rangeReassert || _rangeLossGen == _rangeReassertGen;
                RaiseRangeReassert();
                _rangeLossGen = onlyLoss ? _rangeReassertGen : -1;
                ReleaseRangeRimReader();
            }

            // The remembered rotation (0 = leave the wheel as it is; nothing is
            // ever put back), and the panel's one-time set. A game starting
            // with its own remembered rotation replaces a set still waiting;
            // otherwise the panel's latest set goes out even when it matches
            // what the plugin last wrote, since the wheel may have moved since.
            int want = WantedSteeringRangeDeg(_rangeGame);
            ScheduleRangeListen(now, want);
            ScheduleRangePresence(now, want);
            int ask = System.Threading.Volatile.Read(ref _rangeAskDeg);
            if (ask > 0 && (MasterMode == TrueforceMasterMode.Off || (_rangeReassert && want > 0)))
            {
                System.Threading.Interlocked.CompareExchange(ref _rangeAskDeg, 0, ask);
                ask = 0;
            }
            // Nothing remembered here: nothing to set again. Left raised, it
            // fired later as a write nobody asked for (the Remember button,
            // which keeps an angle the wheel is already at). Off is different:
            // nothing is wanted there only while it lasts.
            if (want <= 0 && MasterMode != TrueforceMasterMode.Off) _rangeReassert = false;
            bool needWrite = ask > 0 || (want > 0 && (want != _rangeOnWheelDeg || _rangeReassert));
            if (!needWrite)
            {
                _rangePendingDeg = -1;
                _rangeWaitingForRimDeg = 0;
                _rangeWaitingBlind = false;
                _rangeWriteFailing = false;
                ReleaseRangeRimReader();
                return;
            }
            if (ask > 0) want = ask;

            // Debounce: a slider being dragged must not write every step.
            if (want != _rangePendingDeg) { _rangePendingDeg = want; _rangePendingSinceTicks = now; return; }
            if (now - _rangePendingSinceTicks < RangeDebounceTicks) return;
            if (now < System.Threading.Interlocked.Read(ref _rangeNextTryTicks)) return;
            if (System.Threading.Volatile.Read(ref _rangeBusy) != 0) return;

            // Narrowing waits for the rim. On a HID++ wheel that has not said
            // what it is at on this connection, the worker asks it first and
            // decides there: the wheel may already be at the target, and the
            // answer costs one read.
            int target = want;
            bool hidpp = WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString) == WheelRotationRange.Transport.Hidpp;
            bool wheelSaid = !hidpp || (_rangeHidpp?.LastKnownRangeDeg ?? 0) > 0;
            // A HID++ wheel's base here is its own word; a PlayStation G923's
            // is a guess (it cannot be read), so a game waits for center even
            // when the guess says nothing would change.
            if (wheelSaid && !RimAllowsRange(target, RangeGateBaseDeg(target), hidpp, now)) return;

            if (System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) != 0) return;
            int gen = _rangeReassertGen;
            Task.Run(() =>
            {
                try { WriteSteeringRange(target, ask > 0, gen); }
                catch (Exception ex)
                {
                    _rangeWriteFailing = true;
                    HoldRangeRetry();
                    SimHub.Logging.Current.Warn("[TF4ALL] Steering rotation write failed: " + ex.Message);
                }
                finally
                {
                    // Space writes half a second apart, without shortening the
                    // longer wait a failure asked for.
                    long soon = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
                    if (System.Threading.Interlocked.Read(ref _rangeNextTryTicks) < soon)
                        System.Threading.Interlocked.Exchange(ref _rangeNextTryTicks, soon);
                    System.Threading.Interlocked.Exchange(ref _rangeBusy, 0);
                }
            });
        }

        /// <summary>Ask for the remembered rotation to be written even though
        /// the plugin thinks it is already on the wheel. It stays asked until
        /// a write lands: a write that fails is tried again.</summary>
        private void RaiseRangeReassert()
        {
            _rangeReassertGen++;
            _rangeReassert = true;
            _rangeSyncArmed = false;   // nothing heard before that write is the user's change
        }

        /// <summary>Wait before the next try: a few seconds at first, half a
        /// minute once it has failed five times running (each try on a wheel
        /// that is not there enumerates HID and logs).</summary>
        private void HoldRangeRetry()
        {
            long wait = System.Threading.Interlocked.Increment(ref _rangeFailCount) > 5
                ? Stopwatch.Frequency * 30 : RangeRetryTicks;
            System.Threading.Interlocked.Exchange(ref _rangeNextTryTicks, Stopwatch.GetTimestamp() + wait);
        }

        /// <summary>True when the range can be written with the rim where it
        /// is. With no game running: always for a widening; for a narrowing,
        /// once the rim is inside the new edge (WheelRotationRange.
        /// CanNarrowWithRimAt). With a game running: any change, wider too,
        /// once the rim is near center (CanChangeInGameWithRimAt), because the
        /// game turns the car by however far the axis moves. False sets the
        /// waiting state the panel shows. currentDeg is the range the wheel is
        /// at, or the widest it could be; currentExact says it is the wheel's
        /// own word, so a write to that same range moves nothing. Tick or
        /// worker.</summary>
        private bool RimAllowsRange(int targetDeg, int currentDeg, bool currentExact, long now)
        {
            // Any process SimHub sees as a game, or a game sending data.
            bool inGame = !string.IsNullOrEmpty(_usageGameName);
            bool narrowing = targetDeg < currentDeg;
            bool needsRim = inGame ? !(currentExact && targetDeg == currentDeg) : narrowing;
            if (!needsRim) { _rangeWaitingForRimDeg = 0; _rangeWaitingBlind = false; return true; }
            float rim = RimDegForNarrowing(currentDeg, now);
            bool allowed = inGame
                ? WheelRotationRange.CanChangeInGameWithRimAt(rim)
                  && (!narrowing || WheelRotationRange.CanNarrowWithRimAt(rim, targetDeg))
                : WheelRotationRange.CanNarrowWithRimAt(rim, targetDeg);
            if (allowed)
            {
                _rangeWaitingForRimDeg = 0;
                _rangeWaitingBlind = false;
                return true;
            }
            _rangeWaitingBlind = float.IsNaN(rim);
            _rangeWaitingForRimDeg = targetDeg;
            if (_rangeWaitingBlind) EnsureRangeRimReader();
            if (now - _rangeDeferLogTicks > Stopwatch.Frequency * 30)
            {
                _rangeDeferLogTicks = now;
                SimHub.Logging.Current.Info(_rangeWaitingBlind
                    ? $"[TF4ALL] Steering rotation: changing the wheel to {targetDeg} degrees waits for the rim to move; nothing has said where it is."
                    : inGame
                    ? $"[TF4ALL] Steering rotation: a game is running, so changing the wheel to {targetDeg} degrees waits for the rim to be within {WheelRotationRange.InGameCenterDeg:0} degrees of center."
                    : $"[TF4ALL] Steering rotation: waiting for the rim to be inside {targetDeg} degrees before narrowing the wheel to it.");
            }
            return false;
        }

        /// <summary>The wheel's range is about to change, or just did: for a
        /// moment the position it reports jumps while the rim does not move
        /// (the same angle is a different share of a different range). Every
        /// velocity the plugin derives from the axis or the game's steering
        /// takes a change in this window as the reference moving, keeping the
        /// velocity the rim had (DirectInputWheel.RebaseUntil,
        /// WheelMotionEstimator.Rebase, AxisRescaling), instead of reading the
        /// jump as a flick that the rendered damper answers with a kick.
        /// Called before the bytes leave, with a window covering the write,
        /// and again once it returns, which shortens the window to a moment
        /// after it. Worker thread.</summary>
        private void NoteAxisRescale(bool writeReturned)
        {
            long until = Stopwatch.GetTimestamp() + (writeReturned ? AxisRescaleAfterTicks : AxisRescaleWriteTicks);
            System.Threading.Interlocked.Exchange(ref _axisRescaleUntilTicks, until);
            try { _wheelMotion?.RebaseUntil(until); } catch { }
        }

        /// <summary>True while a range write may be moving the axis under the
        /// rim (NoteAxisRescale). A velocity estimate takes a change in
        /// position at <paramref name="ticks"/> (Stopwatch.GetTimestamp) as the
        /// reference moving, not as motion. Any thread.</summary>
        private bool AxisRescaling(long ticks) =>
            ticks < System.Threading.Interlocked.Read(ref _axisRescaleUntilTicks);

        /// <summary>Where the rim is, in degrees from center, for the narrowing
        /// check (WheelRotationRange.CanNarrowWithRimAt): the wheel's own axis,
        /// which spans the range it has NOW, else the game's steering, but
        /// only while that is MOVING and the game is being driven (a replay's
        /// or a cutscene's car steers by itself). A game's steering that is merely fresh
        /// can be a number the game is holding: Forza sends 0 through a pause
        /// and the countdown, and a title that lost the wheel keeps its last
        /// value, and a narrowing judged from that would land with the rim
        /// anywhere. NaN when nothing says, which never narrows: the write
        /// then waits for the rim itself to report.</summary>
        private float RimDegForNarrowing(int currentDeg, long now)
        {
            float steer;
            var sr = _steeringReader ?? _rangeRimReader;
            if (sr != null && sr.IsRunning && sr.LastUpdateTicks != 0) steer = sr.SteerNorm;
            else
            {
                // The value first, then its stamps: the writer zeroes the
                // moved stamp before it stores a jump, so a jump that lands
                // between the reads is refused, not trusted.
                float game = _lastSteerNorm;
                // Paused, in a menu or a replay: a value that moves there is
                // not the rim (the stationary spring refuses it the same way).
                var src = _telemetrySource;
                bool notDriving = _gameNotDrivingState
                    || (src != null && src.HasAuthoritativeSessionState && !src.IsSessionActive);
                if (!notDriving
                    && now - System.Threading.Interlocked.Read(ref _lastSteerTicks) <= SteerMaxAgeTicks
                    && now - System.Threading.Interlocked.Read(ref _lastSteerMovedTicks) <= SteerMaxAgeTicks)
                    steer = game;
                else return float.NaN;
            }
            return steer * currentDeg * 0.5f;
        }

        /// <summary>A reader for the rim while a narrowing waits and nothing
        /// else is reading it (Lightsync only mode runs no steering reader and
        /// no telemetry, so a narrower rotation could never land there).
        /// Started off the tick, and closed again once nothing is waiting.</summary>
        private void EnsureRangeRimReader()
        {
            if (_steeringReader != null || _rangeRimReader != null || _rangeClosing) return;
            if (_hidWheelVid == 0 && _hidWheelPid == 0) return;
            if (System.Threading.Interlocked.CompareExchange(ref _rangeRimReaderBusy, 1, 0) != 0) return;
            ushort vid = _hidWheelVid, pid = _hidWheelPid;
            Task.Run(() =>
            {
                try
                {
                    var r = new WheelSteeringReader(vid, pid)
                    {
                        Logger = msg => SimHub.Logging.Current.Info($"[TF4ALL] {msg}"),
                    };
                    r.Start();
                    if (_rangeClosing || _steeringReader != null) { try { r.Dispose(); } catch { } }
                    else _rangeRimReader = r;
                }
                catch (Exception ex)
                {
                    SimHub.Logging.Current.Info("[TF4ALL] Steering rotation: could not read the rim for a narrowing: " + ex.Message);
                }
                finally { System.Threading.Interlocked.Exchange(ref _rangeRimReaderBusy, 0); }
            });
        }

        private void ReleaseRangeRimReader()
        {
            var r = _rangeRimReader;
            if (r == null) return;
            if (System.Threading.Interlocked.CompareExchange(ref _rangeRimReaderBusy, 1, 0) != 0) return;
            _rangeRimReader = null;
            Task.Run(() =>
            {
                try { r.Dispose(); } catch { }
                finally { System.Threading.Interlocked.Exchange(ref _rangeRimReaderBusy, 0); }
            });
        }

        /// <summary>A rotation held until the rim is where it can land (inside
        /// a narrower one; near center while a game runs), for the panel's
        /// status line; 0 when none is waiting.</summary>
        public int SteeringRangeWaitingForRimDeg => _rangeWaitingForRimDeg;

        /// <summary>True when that wait has no idea where the rim is (no reader
        /// has heard from the wheel yet, and no game is steering): it lands
        /// once the rim moves.</summary>
        public bool SteeringRangeWaitingBlind => _rangeWaitingBlind;

        /// <summary>Write the range (worker thread). On a HID++ wheel the first
        /// write of a session logs what the wheel was at before it. fromPanel:
        /// the panel's one-time set, cleared once it lands unless the slider
        /// has moved on since.</summary>
        private void WriteSteeringRange(int degrees, bool fromPanel, int reassertGen)
        {
            if (_rangeClosing) return;
            var transport = WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString);
            int took;
            bool alreadyThere = false;
            if (transport == WheelRotationRange.Transport.ClassicF8)
            {
                var f8 = _rangeF8 ?? (_rangeF8 = new LegacyLedF8Channel(m => SimHub.Logging.Current.Info(m)));
                if (!f8.Open()) { NoteRangeOpenFailure(); RangeWriteFailed(); return; }
                // Opening can take a moment: look at the rim again, right
                // before the write.
                if (!RimAllowsRange(degrees, RangeGateBaseDeg(degrees), false, Stopwatch.GetTimestamp())) return;
                // No read-back exists on this wheel: a true return means the
                // write left the PC.
                // The stop's fade is asked for BEFORE the bytes leave: the
                // axis rescales as soon as the wheel takes them.
                _rangeStopFadeAsked = true;
                NoteAxisRescale(writeReturned: false);
                took = f8.SendRotationRange(degrees) ? degrees : -1;
                NoteAxisRescale(writeReturned: true);
            }
            else
            {
                var ch = EnsureRangeHidppChannel();
                if (ch == null) { RangeWriteFailed(); return; }
                // What the wheel is at NOW, from the wheel: what the plugin
                // set in an earlier session proves nothing (the range may
                // have been widened on the wheel's menu or in G HUB since),
                // and a narrowing judged against a stale number goes out with
                // the rim past the new edge. Unread, assume its full travel.
                // Drained first: an older reply left queued would answer for
                // this read, and the gate and "already there" below trust it.
                int before = ReadRangeOnWorker(ch, drain: true);
                if (before > 0) FollowWheelRange();
                if (!_rangeBeforeLogged)
                {
                    _rangeBeforeLogged = true;
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] Steering rotation: the wheel was at {(before > 0 ? before + " degrees" : "an unreadable range")} before the plugin changed it.");
                }
                if (_rangeHidpp == null) { RangeWriteFailed(); return; }   // two silent reads: dropped
                // Asked again only because the channel went silent, and the
                // wheel answers at the range it reported before: it never
                // reset (two reads lost while it stayed plugged in), so what
                // is on it stays, a change made on its menu included. A wheel
                // back from a power cycle at another range is set as usual.
                if (!fromPanel && reassertGen == _rangeLossGen && before > 0 && before == _rangeHeardBeforeLoss)
                {
                    _rangeHeardBeforeLoss = 0;
                    _rangeWriteFailing = false;
                    System.Threading.Interlocked.Exchange(ref _rangeFailCount, 0);
                    if (reassertGen == _rangeReassertGen) _rangeReassert = false;
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] Steering rotation: the wheel answers again at {before} degrees, as before it went quiet; nothing to set.");
                    try { SteeringRangeApplied?.Invoke(); } catch { }
                    return;
                }
                // The channel's first open and that read take time, so the rim
                // is looked at here, not where the tick decided.
                if (!RimAllowsRange(degrees, before > 0 ? before : SteeringRangeMaxDeg, before > 0, Stopwatch.GetTimestamp())) return;
                // Already there: nothing to send.
                alreadyThere = before == degrees;
                if (alreadyThere) took = degrees;
                else
                {
                    _rangeStopFadeAsked = true;   // before the bytes leave, as above
                    NoteAxisRescale(writeReturned: false);
                    took = ch.TryWriteRotationRange(degrees);
                    NoteAxisRescale(writeReturned: true);
                }
                if (took > 0) _rangeWheelReportsDeg = took;
            }

            if (took <= 0)
            {
                // A handle left open on a wheel that was unplugged and plugged
                // back in fails every write: drop it, so the retry opens a new one.
                DropRangeChannels();
                RangeWriteFailed();
                return;
            }
            _rangeOpenFailedLogged = false;
            _rangeWriteFailing = false;
            System.Threading.Interlocked.Exchange(ref _rangeFailCount, 0);
            _rangeOnWheelThisSession = true;
            if (fromPanel) System.Threading.Interlocked.CompareExchange(ref _rangeAskDeg, 0, degrees);
            // The remembered rotation has landed: stop asking for it, unless a
            // new session or car asked again while this write was on its way.
            // A one-time set does not stand in for it.
            else if (reassertGen == _rangeReassertGen) _rangeReassert = false;
            NoteRangeOnWheel(degrees, remember: true);
            string note = took != degrees
                ? $" The wheel reports {took} degrees: a direct-drive wheel on one of its onboard profiles can keep that profile's own range."
                : "";
            string game = _rangeGame;
            SimHub.Logging.Current.Info(
                $"[TF4ALL] Steering rotation: {(alreadyThere ? "the wheel was already at" : "set the wheel to")} {degrees} degrees"
                + (fromPanel ? " from the panel" : " remembered for " + (game ?? "this game"))
                + (!SteeringRangeDrawsStop ? ", the wheel holding its own stop."
                   : _rangeStopOff ? ", with the plugin's stop turned off (NOSTOP)."
                   : ", with the plugin drawing the stop.")
                + note);
            try { SteeringRangeApplied?.Invoke(); } catch { }
        }

        /// <summary>The write did not reach the wheel: say so on the panel, and
        /// try again in a few seconds (the remembered rotation stays asked
        /// for until it lands).</summary>
        private void RangeWriteFailed()
        {
            _rangeWriteFailing = true;
            HoldRangeRetry();
            try { SteeringRangeApplied?.Invoke(); } catch { }
        }

        /// <summary>Record the range now on the wheel: for the tick, the gauge,
        /// the G923's drawn stop and (remember) the next session.</summary>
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

        // ---- Following the wheel (G PRO, RS50) ---------------------------------------

        /// <summary>From the tick. Once a remembered rotation is on a wheel
        /// that announces its range, keep its listener running (it hears a
        /// change the moment the wheel announces it, at no cost while the
        /// wheel is quiet) and ask the wheel every 20 s, mescon's cadence (an
        /// onboard profile switch, or a game's own SDK, can change the range
        /// without a word). A change counts once it has held for a second (a
        /// knob being turned announces every 10 degree step); the panel then
        /// shows it and offers to remember it. Nothing runs for a game with
        /// nothing remembered (the panel's own read covers it while open), or
        /// before the remembered rotation has been written.</summary>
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
                    if (query) ReadRangeOnWorker(ch);
                    if (settle) FollowWheelRange();
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _rangeBusy, 0); }
            });
        }

        /// <summary>From the tick. A PlayStation G923 cannot be asked its
        /// range, and outside Normal mode there is no stream to fault, so
        /// nothing noticed it being switched off and on: it came back at its
        /// own range (after the switch back to PC mode, by the plugin or by G
        /// HUB, which may set a range of its own) while the plugin went on
        /// taking it for the remembered one. While the plugin has a rotation
        /// on such a wheel, or wants one, look for the wheel on the bus: at
        /// once when Windows reports a device coming or going (a short absence
        /// must not fall between two looks), and every 5 s besides (one HID
        /// enumeration, as the wheel rediscovery does). Once it is back after
        /// being gone, start over. Normal mode has the stream's fault for that
        /// (TryBringUpDevice).</summary>
        private void ScheduleRangePresence(long now, int want)
        {
            bool normal = MasterMode == TrueforceMasterMode.Normal;
            if (normal || (want <= 0 && _rangeOnWheelDeg <= 0)
                || WheelRotationRange.TransportFor(_hidWheelPid, _hidWheelProductString) != WheelRotationRange.Transport.ClassicF8)
            {
                // Normal mode watches through the stream's fault, and a stream
                // that never ran while the wheel was away cannot fault. A wheel
                // last seen gone is handed over: started over now if it is
                // already up again, else when its bring-up succeeds.
                if (normal && _rangePresence == 0)
                {
                    if (_device != null) _rangeWheelLost = true;
                    else _rangeFaultSeen = true;
                }
                _rangePresence = -1;
                return;
            }
            EnsureRangeBusWatch();
            if (!_rangeBusChanged && now < _rangeNextPresenceTicks) return;
            if (System.Threading.Interlocked.CompareExchange(ref _rangeBusy, 1, 0) != 0) return;
            _rangeBusChanged = false;
            _rangeNextPresenceTicks = now + RangePresenceTicks;
            int pid = _hidWheelPid;
            Task.Run(() =>
            {
                try
                {
                    bool here = false;
                    foreach (var unused in HidSharp.DeviceList.Local.GetHidDevices(WheelDiscovery.LogitechVid, pid))
                    {
                        here = true;
                        break;
                    }
                    int was = _rangePresence;
                    _rangePresence = here ? 1 : 0;
                    // Back after being gone, or here with a fault noted in
                    // Normal mode and no bring-up since (the mode changed
                    // first, and no bring-up runs outside Normal).
                    if (here && (was == 0 || _rangeFaultSeen))
                    {
                        // The tick starts over, and logs it, once nothing is in
                        // flight. That fault is this same return: nothing is
                        // left to start over for.
                        _rangeFaultSeen = false;
                        _rangeWheelLost = true;
                    }
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _rangeBusy, 0); }
            });
        }

        /// <summary>Subscribe once to HidSharp's device-change event, for the
        /// presence look; only a wheel that needs the look pays for it. The
        /// handler runs on HidSharp's thread and only raises a flag. Should
        /// the HidSharp SimHub loads lack the event, the 5 s look remains.</summary>
        private void EnsureRangeBusWatch()
        {
            if (_rangeBusWatchTried) return;
            _rangeBusWatchTried = true;
            try { SubscribeRangeBusWatch(); }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info(
                    "[TF4ALL] Steering rotation: no device-change events (" + ex.Message + "); looking for the wheel every 5 s.");
            }
        }

        // Kept apart, and never inlined, so that a HidSharp without the event
        // fails only these calls (caught above), never the class around them.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void SubscribeRangeBusWatch()
        {
            EventHandler<HidSharp.DeviceListChangedEventArgs> h = (s, e) => _rangeBusChanged = true;
            HidSharp.DeviceList.Local.Changed += h;
            _rangeBusHandler = h;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void UnsubscribeRangeBusWatch()
        {
            var h = _rangeBusHandler as EventHandler<HidSharp.DeviceListChangedEventArgs>;
            _rangeBusHandler = null;
            if (h != null) HidSharp.DeviceList.Local.Changed -= h;
        }

        /// <summary>Worker, under the busy flag (so never mid-write). Take what
        /// the wheel last told us; a change from a value already known is a
        /// change made outside the plugin (its menu, an onboard profile, G HUB
        /// or a game), logged and shown, never saved. The first value on a
        /// connection is only learned.</summary>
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
                int kept = _rangeSyncArmed ? WantedSteeringRangeDeg(_rangeGame) : 0;
                SimHub.Logging.Current.Info(
                    $"[TF4ALL] Steering rotation: the wheel went from {was} to {heard} degrees outside the plugin."
                    + (kept > 0 ? $" {kept} stays remembered; the panel offers to remember {heard} instead." : ""));
            }
            try { SteeringRangeApplied?.Invoke(); } catch { }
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
            _rangeWaitingForRimDeg = 0;
            _rangeWaitingBlind = false;
            _rangeWriteFailing = false;
            System.Threading.Interlocked.Exchange(ref _rangeFailCount, 0);
            // A wait left over from failures against the wheel that was away
            // (up to half a minute) must not hold back the wheel that is here.
            System.Threading.Interlocked.Exchange(ref _rangeNextTryTicks, 0);
            _rangeReadFails = 0;
            _rangeReadAnswered = false;
            _rangeChannelLost = false;   // starting over asks again anyway
            _rangeHeardBeforeLoss = 0;
            // What follows is carried over from an earlier session: good for
            // the panel and the stop's ramp, not for deciding what is safe.
            _rangeOnWheelThisSession = false;
            System.Threading.Volatile.Write(ref _rangeAskDeg, 0);   // the panel's set was for the last wheel
            RaiseRangeReassert();
            ReleaseRangeRimReader();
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
            // First, so a tick or a panel read arriving now opens nothing new
            // behind the close.
            _rangeClosing = true;
            for (int i = 0; i < 10 && System.Threading.Volatile.Read(ref _rangeBusy) != 0; i++)
                System.Threading.Thread.Sleep(50);
            var ch = _rangeHidpp; _rangeHidpp = null;
            try { ch?.Dispose(); } catch { }
            var f8 = _rangeF8; _rangeF8 = null;
            try { f8?.Dispose(); } catch { }
            var rim = _rangeRimReader; _rangeRimReader = null;
            try { rim?.Dispose(); } catch { }
            try { UnsubscribeRangeBusWatch(); } catch { }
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
            // The NOSTOP access code: the stop's direction has not been
            // confirmed on a real G923 yet, and a stop that pushed the wrong
            // way would hold the rim against the lock with nothing else to
            // turn it off but Off mode.
            if (_rangeStopOff) return false;
            // The takeover routes author in their own sign space and carry the
            // sim's own lock; never draw a second wall there.
            if (_forceMode == ForceModeIRacing) return false;
            // Always full strength: a rotation limit is a stop, not a setting
            // (owner, 2026-12-05). If it bounces at the edge on a G923, tune
            // it here, once, for everyone.
            const float strength = 1f;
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
                // A change while a range write moves the axis (NoteAxisRescale)
                // moves the reference only.
                if (_rangeStopLastReportTicks != 0 && dt > 0 && dt < 0.1
                    && !(axis != _rangeStopLastAxis && AxisRescaling(rep)))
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
            // Coming back from a release (a pause, a menu, focus elsewhere: the
            // stream sends no stop there) with the rim already at or past the
            // edge would step from nothing to full force in one packet, and so
            // would a narrower range landing with the rim outside it (the
            // write is gated on the rim, but a PlayStation G923 cannot say
            // what it is at). Bring the stop in over a third of a second in
            // both cases. A rim arriving at the edge while the stop is running
            // gets the wall at once, as before. The fade is handed to the
            // blend (ApplySoftLock) and not folded into the amount, which the
            // keepalive decision there must see as the rim calls for it.
            if (_rangeStopFadeAsked) { _rangeStopFadeAsked = false; _rangeStopRampStartTicks = now; }
            float fade = 1f;
            if (amount > 0f)
            {
                if (now - _rangeStopLastCallTicks > Stopwatch.Frequency / 10) _rangeStopRampStartTicks = now;
                long since = now - _rangeStopRampStartTicks;
                if (_rangeStopRampStartTicks != 0 && since < RangeStopRampTicks)
                    fade = since / (float)RangeStopRampTicks;
                else _rangeStopRampStartTicks = 0;
            }
            _rangeStopFade = fade;
            _rangeStopLastCallTicks = now;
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
