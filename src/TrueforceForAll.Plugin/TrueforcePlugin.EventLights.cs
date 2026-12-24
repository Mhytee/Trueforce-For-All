// Event lighting: the redline, the pit limiter and flags in their own colors.
//
// The wheel's live bar only takes a count of LEDs lit; the colors live in the
// selected LIGHTSYNC slot. So an event color reaches the wheel one of two
// ways, depending on what the wheel is showing:
//
//   One of the user's own slots. The slot is rewritten when the event starts
//     and its rev colors are written back when it ends (owner's design,
//     2026-11-29: it touches one slot). FLASHTEST measured a rewrite at about
//     13 ms on a G PRO with every one read back right and no disturbance to a
//     held force, and SLOTSAVETEST found no pause in the wheel's replies
//     around any pattern of rewrites.
//
//   One of the four built-in sweeps. A sweep's colors are firmware and there
//     is nothing to rewrite, so one custom slot is lent to event lighting: the
//     event's picture is written into it and the wheel is switched to it for
//     the event, then back to the sweep. The slot is written again only when
//     the picture changes, so most events cost a switch and no slot write.
//     The loan is an ordinary one (BorrowSlot / RestoreSlot, the same backup
//     file the pattern library uses), which is what keeps the user's colors
//     safe across a crash and keeps the editor from mistaking the event's
//     picture for a pattern of theirs. It is given back when driving stops,
//     when the wheel moves onto one of the user's own slots, and at exit.
//
// Which look an event gets (EventLookRules.Resolve; each event on its own):
//   car matching ON:  the user's entry for this car, then the car's published
//                     data (lovely-car-data's redline color), then the showing
//                     pattern's link, then the default look, then nothing.
//   car matching OFF: the showing pattern's link, the default look, nothing.
// "Nothing" is exactly the behavior before this file existed. A car whose
// data holds a color without blinking stays steady; with matching on, the
// blink timing is the car's even when the color is the user's. A sweep is not
// a pattern of ours and carries no link.
//
// Nothing here has a switch of its own. The car's own rungs are part of
// matching the wheel to the car, so they are in force whenever car matching is
// on (owner, 2026-11-29). The user's rungs are the pickers themselves: left
// as they ship (the pattern's own colors at the redline, Off on the pit
// limiter) they ask for nothing and nothing is written.
//
// Flags are separate from all of that (owner, 2026-11-29): each of the four
// has its own setting, and none needs the redline and pit limiter looks to be
// in use. See EventFlagRules for which flags and what they look like.
//
// Writes are kept down on purpose, because how many the wheel's slot memory
// can take is not known:
//   * nothing is written unless the event's picture differs from what the
//     slot holds (a car with no redline color costs no writes at all);
//   * (until 2026-12-10 the redline also had to hold for most of a blink
//     before its color went on, to spare a write on a tap of the limiter.
//     That made the color late and left a well-timed shift without it, and
//     the owner wants the flash as responsive as it can be, so the wait is
//     now only what lets the flash's dark level out first: see
//     EventLookRules.RedlineDwellMs.)
//   * a look that swaps two frames is held to 250 ms a frame;
//   * every write and every switch is counted, and the counts are logged.
//
// Threads. The telemetry thread decides what the strip should show and never
// waits on the wheel: it hands the wanted picture to a worker, which does the
// slot reads, writes and switches. While the worker talks to the wheel, the
// level pushes are held off (RpmLedController.SuspendPushes) so the telemetry
// thread cannot block on the channel's lock. Anything else that writes a slot
// (a pattern pick, a car load, a restore) tells this file before and after
// through EventLightsNoteSlotWrite, so a stale picture is never written back
// over it and an event color is never captured as somebody's original.
//
// If frames stop arriving (the game is paused or closed with an event still
// up) the worker notices within a couple of seconds and takes the event color
// off by itself; nothing waits for a frame that may never come.
//
// The hold-off. The wheel commits a slot change to permanent memory only once
// slot writes have stopped for 16 to 27 s (measured by cutting its power; the
// figures are in EventLookRules). Left alone, that means a save in every lull
// between events. So once this session has changed anything, the worker sends
// the slot the colors it already holds every eight seconds for as long as the
// drive goes on, and the wheel never sees a quiet long enough to save. When
// driving stops, so does that, and the wheel saves once, by which time what
// it holds is the user's own colors. One save per stint instead of one per
// lull (owner, 2026-11-29: "build the hold-off").
//
// The dash mirror follows too (owner, 2026-11-29): the same decision that
// picks the wheel's picture is handed to the dash as colors. That half needs
// nothing from the wheel, so it also runs in games where the wheel's lights
// are not ours to write, the way the dash's rev bar already does.
//
// Limits, deliberate for now:
//   * The per-car entry is local. Sharing it through the community car data
//     comes later.
//   * G PRO and RS50 only. A G923 strip has one fixed look and no color
//     slots, so there is nothing to change on it (owner: not in scope).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        /// <summary>One picture for the slot, already in the wheel's own color
        /// space. Compared by reference: a resolution that has not changed
        /// keeps its frame objects, which is what stops a needless rewrite.</summary>
        private sealed class EvFrame
        {
            public byte[] Wire;
            public byte[] Intent;    // the same picture as chosen on screen, for the dash
            public int Counter;      // which write counter a write of this frame lands in
        }

        /// <summary>A look as resolved for the car and pattern in front of us.</summary>
        private sealed class EvLook
        {
            public string Key;
            public EvFrame[] Frames;     // one or two; none = flash the bar in the pattern's own colors
            public int BlinkMs;
            public EventLookSource Source;
            public string Name;
        }

        private const int EvCountRedline = 0, EvCountPit = 1, EvCountFlag = 2, EvCountBack = 3, EvCountSwitch = 4,
                          EvCountHold = 5, EvCountSaves = 6;

        /// <summary>No frame for this long and the event is over as far as the
        /// wheel is concerned: the game was paused or closed with it still up.</summary>
        private const int EvTickStaleMs = 1500;
        /// <summary>No frame for this long and the slot lent for a sweep goes
        /// back. Longer than a pause to look at a menu, so a short stop does
        /// not cost a write to give it back and another to take it again.</summary>
        private const int EvStageIdleMs = 10000;
        /// <summary>After the loan could not be opened, how long before it is
        /// tried again. Each try reads the backup file.</summary>
        private const int EvStageRetryMs = 30000;

        // ---- telemetry thread only ----
        private bool _evEngaged;
        private long _evResolveAtMs;
        private EvLook _evRedlineLook, _evPitLook;
        private bool _evBlinkOverridden;
        private long _evRedlineOnSince, _evRedlineOffSince, _evRedlineActiveSince;
        private bool _evRedlineActive;
        /// <summary>The revs on the last frame at the redline; NaN when unknown.</summary>
        private double _evRedlineRpm = double.NaN;
        private long _evPitOnSince, _evPitOffSince, _evPitActiveSince;
        private bool _evPitActive;
        private readonly PitParkHold _evPitPark = new PitParkHold();
        private EventFlag _evFlagSeen, _evFlagUp;
        private long _evFlagSince, _evFlagUntil;
        private readonly EvFrame[] _evFlagFrames = new EvFrame[5];
        private string _evFlagTrimKey;
        private long _evCountLogAtMs;
        private long _evCountLogged;
        private bool _evResolveWarned;
        private EvFrame _evDashShown;                      // what the dash was last handed; null = the rev colors

        // ---- shared ----
        /// <summary>What the car's own data says about its redline blink: null
        /// when it says nothing, 0 when it holds steady. Written by
        /// PublishCarBlinkRate.</summary>
        private int? _carBlinkPublished;
        /// <summary>Flags SimHub reports for the running game, as an
        /// <see cref="EventFlag"/> mask. Written from DataUpdate.</summary>
        private volatile int _evFlagsNow;
        private volatile EvFrame _evWant;                  // null = the rev colors
        private long _evTickMs;                            // when the telemetry thread last ran the tick
        private long _evWheelTickMs;                       // the same, counting only ticks where the wheel was ours to write
        private readonly long[] _evWrites = new long[7];
        /// <summary>The hold-off, on unless a dev code turns it off for a
        /// session (EVHOLD), which is how it can be compared against lulls.</summary>
        private volatile bool _evHoldOffOn = true;
        /// <summary>The slot lent to event lighting while the wheel is on a
        /// built-in sweep, or -1. Read by the code that hands borrowed slots
        /// back, so it leaves this one to us.</summary>
        private volatile int _evStageSlot = -1;
        /// <summary>The sweep the wheel is to return to when the event ends.</summary>
        private volatile int _evStageHome;
        /// <summary>True from just before the wheel is switched onto the lent
        /// slot until just after it is switched back. While it is, the wheel's
        /// selection is ours, not the user's choice.</summary>
        private volatile bool _evStageShowing;

        // ---- worker, under _evGate ----
        private readonly object _evGate = new object();
        private EvFrame _evOnWheel;                        // null = the rev colors
        private int _evSlot = -1;                          // rewrite route: the slot holding an event color
        private WheelLedChannel.WheelLedSlot _evRev;       // what that slot held before the event
        private byte[] _evWheelBytes;                      // what that slot holds now, as far as we know
        private byte[] _evStageBytes;                      // what the lent slot holds, as far as we know
        private byte _evStageDir;
        // The hold-off: the slot that holds an event picture of ours (-1 when
        // none does: a slot given its own colors back is not held, 2026-12-07);
        // when we last sent the wheel anything it would save; and whether it is
        // holding a change of ours it has not saved yet.
        private int _evHoldSlot = -1;
        private long _evTouchMs;
        private bool _evUnsaved;
        private long _evStageRetryAtMs;
        private bool _evStageWarned;
        private int _evSelfThread;                         // the thread doing our own borrow or restore
        private EvJournal _evJournal;
        private Thread _evWorker;
        private readonly AutoResetEvent _evSignal = new AutoResetEvent(false);
        private volatile bool _evStop;
        private bool _evReadWarned;

        // ---- from the 2026-12-06 audit ----
        /// <summary>End has run on this instance: no event color may be put on
        /// and no worker may start. Set once, by EventLightsShutdown; a plugin
        /// restart is a new instance.</summary>
        private volatile bool _evClosed;
        /// <summary>Guards starting the worker, apart from _evGate, which a
        /// preview holds for seconds.</summary>
        private readonly object _evWorkerStartLock = new object();
        /// <summary>Another writer is in the middle of a slot write; the worker
        /// stands still until it is done (EventLightsBeginSlotWrite).</summary>
        private readonly EventSlotHandOff _evHandOff = new EventSlotHandOff();
        /// <summary>Threads waiting for _evGate to write a slot of their own. A
        /// preview gives way to them.</summary>
        private int _evGateWaiters;
        /// <summary>Bumped to stop the preview playing (EventLightsEndPreview).</summary>
        private int _evPreviewGen;
        /// <summary>Previews asked for and not finished.</summary>
        private int _evPreviewBusy;
        /// <summary>Stands in _evOnWheel when a slot write of an event picture
        /// was not acknowledged, or a preview could not put the colors back:
        /// the slot may hold an event picture, and which one is not known. It
        /// is never a wanted frame, so the next pass writes the picture again,
        /// and the end of the event writes the slot's own colors back.</summary>
        private static readonly EvFrame EvUnknown = new EvFrame();
        // Spacing for writing a slot's own colors back after a failure.
        private long _evBackRetryAtMs;
        private int _evBackFails;
        // The same for an event's picture that could not be written or
        // switched to (EventWriteRetryRules).
        private long _evWriteRetryAtMs;
        private int _evWriteFails;
        /// <summary>When the worker should run again without being signalled,
        /// because a retry falls due then. 0 = nothing scheduled, and it wakes
        /// on its one second poll. Without this a retry due in a tenth of a
        /// second waited out the whole poll, which is how a redline color
        /// stayed on the bar for over a second after one missed answer from
        /// the wheel (an RS50 tester, 2026-12-10).</summary>
        private long _evWakeAtMs;
        /// <summary>After giving the lent slot back failed: not again before this.</summary>
        private long _evStageReleaseRetryAtMs;
        // The channel open last seen by the worker, to notice the wheel coming
        // back after it went away.
        private WheelLedChannel _evOpenSeenCh;
        private int _evOpenSeen;
        /// <summary>A note left by a session that died with an event color on
        /// the wheel could not be acted on at launch. Until it is, nothing new
        /// goes on the wheel and the note is not deleted at exit. Starts true:
        /// until the launch check has looked, an event written early (SimHub
        /// restarted with a game already running) could read the old event
        /// color as the slot's own and replace the note with it.</summary>
        private volatile bool _evRecoverPending = true;
        private bool _evRecoverLogged;
        private long _evRecoverRetryAtMs;
        /// <summary>When the worker last asked the wheel which pattern it is on.</summary>
        private long _evLiveReadMs = long.MinValue / 2;

        private static long EvNowMs() => Stopwatch.GetTimestamp() * 1000L / Stopwatch.Frequency;

        private static void EvLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [EVENTLIGHT] " + m);

        // =====================================================================
        // Telemetry thread
        // =====================================================================

        /// <summary>Which flags the user has asked to see.</summary>
        private static EventFlag EvFlagMask(TrueforceSettings s)
        {
            if (s == null) return EventFlag.None;
            var m = EventFlag.None;
            if (s.EventLightFlagYellow) m |= EventFlag.Yellow;
            if (s.EventLightFlagWhite) m |= EventFlag.White;
            if (s.EventLightFlagMeatball) m |= EventFlag.Meatball;
            if (s.EventLightFlagCheckered) m |= EventFlag.Checkered;
            return m;
        }

        /// <summary>What the USER has the wheel on. The same as the wheel's
        /// selection except while an event look is up over a sweep: then the
        /// wheel is on the lent slot, which nobody chose, and the answer is
        /// the sweep it will go back to. The pickers, the dash and the cycle
        /// ask this rather than the channel, so none of them follows an event
        /// onto a slot and back.</summary>
        internal int EventHomeSelection(int selection)
            => _evStageShowing && selection == 5 + _evStageSlot ? _evStageHome : selection;

        /// <summary>Whether the slot on loan is lent to event lighting, as
        /// opposed to holding a library pattern or a car's colors.</summary>
        public bool EventLightsHoldLoan => _evStageSlot >= 0;

        /// <summary>Once per frame, before the level is pushed. Decides what
        /// the strip should show for the events in progress and hands any
        /// change to the worker.
        ///
        /// <paramref name="ownsLevel"/> is true when the event sets the level
        /// itself (a pit limiter or a flag lights the whole bar whatever the
        /// revs are doing). At the redline it stays false: the level is the
        /// controller's own flash, and only the colors are ours.</summary>
        /// <param name="barFree">The bar is showing revs, not an ambient mode.
        /// False stands everything down, the dash included.</param>
        /// <param name="wheelOurs">The wheel's lights are ours to write right
        /// now. False still decides the picture, for the dash, and leaves the
        /// wheel alone.</param>
        private void EventLightsTick(TelemetryFrame frame, bool redline, bool barFree, bool wheelOurs,
                                     out bool ownsLevel, out int level)
        {
            ownsLevel = false; level = 0;
            var s = Settings;
            var leds = _rpmLeds;
            var ch = leds?.Channel;
            // The user's own looks, the car's own color, and flags are three
            // separate reasons to be here, and any one is enough.
            // The user's own looks have no switch: a default, a link or a car
            // entry left unset asks for nothing. They are only looked for where
            // the pattern library exists at all, since reading it builds it.
            bool looksOn = s != null && s.LightsyncTabUnlocked;
            bool carOn = s != null && LovelyLightingEnabled;
            EventFlag flagMask = EvFlagMask(s);
            // A picture is ten LEDs, so this is for the wheels that have ten
            // and can change their colors. The dash mirrors the same strip.
            // Never after End: a source with its own thread (AC, Forza, Farming
            // Simulator, the arcade readers) keeps sending frames until its
            // Dispose, and a late one used to start a new worker that put the
            // event color back while SimHub closed (audit, 2026-12-06).
            bool enabled = !_evClosed && (looksOn || carOn || flagMask != EventFlag.None) && barFree
                        && leds != null && ch != null && !leds.IsTesting
                        && WheelHasSelectableLightPattern
                        && leds.MirrorSteps == WheelLedChannel.LedCount;
            if (!enabled) { EventLightsStandDown(); return; }
            wheelOurs = wheelOurs && ch.IsReady;

            _evEngaged = true;
            long now = EvNowMs();
            Interlocked.Exchange(ref _evTickMs, now);
            if (wheelOurs) Interlocked.Exchange(ref _evWheelTickMs, now);
            int sel = EventHomeSelection(leds.KnownSelection);
            bool customShowing = sel >= 5 && sel <= 9;
            bool sweepShowing = sel >= 1 && sel <= 4;

            if (now >= Interlocked.Read(ref _evResolveAtMs))
            {
                Interlocked.Exchange(ref _evResolveAtMs, now + 250);
                try { EventLightsResolve(s, looksOn, carOn, customShowing ? sel - 5 : -1); _evResolveWarned = false; }
                catch (Exception ex)
                {
                    // The library is edited from the settings window while this
                    // reads it, so a read can land mid-edit. Keep what was
                    // resolved last and try again on the next pass.
                    if (!_evResolveWarned)
                    {
                        _evResolveWarned = true;
                        EvLog("look resolve retried: " + ex.Message);
                    }
                }
            }

            bool pitOn = (frame.PitLimiterActive ?? 0) > 0;
            EvHold(pitOn, now, EventLookRules.PitDwellMs, EventLookRules.PitDwellMs,
                   ref _evPitOnSince, ref _evPitOffSince, ref _evPitActive, ref _evPitActiveSince);

            int dwell = EventLookRules.RedlineDwellMs(leds.RedlineBlinks, leds.RedlineBlinkHalfMs);
            // The release rides out a limiter cut, a dip of a few percent. A
            // shift drops the revs further: the color ends on that frame, or it
            // showed on the one or two LEDs lit after the upshift (owner,
            // 2026-12-20). The flash reads a cut by the same rule.
            if (redline) _evRedlineRpm = frame.Rpms;
            int redlineRelease = !redline && EventLookRules.RevsLeftRedline(frame.Rpms, _evRedlineRpm)
                ? 0 : EventLookRules.RedlineReleaseMs;
            EvHold(redline, now, dwell, redlineRelease,
                   ref _evRedlineOnSince, ref _evRedlineOffSince, ref _evRedlineActive, ref _evRedlineActiveSince,
                   bridgeGaps: true);

            // A flag is shown briefly when it comes OUT, not for as long as it
            // flies: a full-course yellow can last minutes.
            var flags = (EventFlag)_evFlagsNow & flagMask;
            var rising = flags & ~_evFlagSeen;
            _evFlagSeen = flags;
            if (rising != EventFlag.None)
            {
                _evFlagUp = EventFlagRules.First(rising);
                _evFlagSince = now;
                _evFlagUntil = now + EventFlagRules.ShowMs;
            }
            if (_evFlagUp != EventFlag.None && (now >= _evFlagUntil || (flagMask & _evFlagUp) == 0))
                _evFlagUp = EventFlag.None;

            // Decided whatever the wheel is showing and whoever may write it:
            // the dash draws this even when the wheel cannot.
            EvFrame want = null;
            {
                int steps = WheelLedChannel.LedCount;
                var pit = _evPitLook;
                var rl = _evRedlineLook;
                int f; bool lit;
                if (!_evPitActive) _evPitPark.Reset();
                if (_evPitActive && pit != null)
                {
                    EventLookRules.FrameAt(pit.Frames.Length > 1, pit.BlinkMs, now - _evPitActiveSince, out f, out lit);
                    // Parked in the pits with the limiter on for a while: hold
                    // still rather than rewrite the slot three times a second
                    // (owner, 2026-12-08). Moving again resumes the swap.
                    _evPitPark.Step(now, frame.SpeedKmh, f, lit, out f, out lit);
                    // No frames: the pattern's own colors, flashed. Nothing
                    // is asked of the slot, only of the level.
                    if (pit.Frames.Length > 0) want = pit.Frames[f];
                    ownsLevel = true; level = lit ? steps : 0;
                }
                else if (_evFlagUp != EventFlag.None)
                {
                    EventLookRules.FrameAt(EventFlagRules.TwoFrames(_evFlagUp), EventFlagRules.StateMs,
                                           now - _evFlagSince, out f, out lit);
                    want = EvFlagFrameFor(_evFlagUp, f);
                    if (want != null) { ownsLevel = true; level = lit ? steps : 0; }
                }
                else if (_evRedlineActive && rl != null)
                {
                    f = 0;
                    if (rl.Frames.Length > 1)
                        EventLookRules.FrameAt(true, rl.BlinkMs, now - _evRedlineActiveSince, out f, out lit);
                    want = rl.Frames[f];
                }
            }

            if (!ReferenceEquals(want, _evDashShown))
            {
                _evDashShown = want;
                PublishDashEventColors(want?.Intent);
            }

            // The wheel gets it only while its lights are ours to write and it
            // has said which pattern it is on.
            EvFrame wheelWant = wheelOurs && (customShowing || sweepShowing) ? want : null;
            if (!ReferenceEquals(wheelWant, _evWant))
            {
                _evWant = wheelWant;
                EnsureEventWorker();
                _evSignal.Set();
            }

            EventLightsLogCounts(now, false);
        }

        /// <summary>The feature is off, the lights are not ours to write, or a
        /// test owns the strip: ask for the rev colors back and forget every
        /// timer. One field read when there is nothing to undo.</summary>
        private void EventLightsStandDown()
        {
            if (!_evEngaged) return;
            _evEngaged = false;
            _evRedlineOnSince = _evRedlineOffSince = 0; _evRedlineActive = false; _evRedlineRpm = double.NaN;
            _evPitOnSince = _evPitOffSince = 0; _evPitActive = false; _evPitPark.Reset();
            _evFlagUp = EventFlag.None; _evFlagSeen = EventFlag.None;
            _evRedlineLook = null; _evPitLook = null;
            Interlocked.Exchange(ref _evResolveAtMs, 0);
            if (_evBlinkOverridden) EvRestoreCarBlink();
            if (_evDashShown != null)
            {
                _evDashShown = null;
                PublishDashEventColors(null);
            }
            if (_evWant != null)
            {
                _evWant = null;
                _evSignal.Set();
            }
        }

        /// <summary>On after holding for <paramref name="dwellMs"/>, off after
        /// being gone for <paramref name="releaseMs"/>. The rule itself is
        /// EventLookRules.Hold.</summary>
        private static void EvHold(bool on, long now, int dwellMs, int releaseMs,
                                   ref long onSince, ref long offSince, ref bool active, ref long activeSince,
                                   bool bridgeGaps = false)
            => EventLookRules.Hold(on, now, dwellMs, releaseMs,
                                   ref onSince, ref offSince, ref active, ref activeSince, bridgeGaps);

        /// <summary>Work out the look for each event from the car, the showing
        /// pattern and the library. Cheap, and run four times a second rather
        /// than on change, so no path that edits any of its inputs has to
        /// remember to call it.</summary>
        /// <param name="looksOn">The user's own looks are in use: the link on
        /// the showing pattern and the default look.</param>
        /// <param name="carOn">Car matching is on: the car's own color and the
        /// user's entry for the car.</param>
        private void EventLightsResolve(TrueforceSettings s, bool looksOn, bool carOn, int showingSlot)
        {
            var leds = _rpmLeds;
            if (!looksOn && !carOn)
            {
                // Only flags are in use: the redline and the pit limiter keep
                // exactly what they had before this file existed.
                _evRedlineLook = null; _evPitLook = null;
                if (_evBlinkOverridden) EvRestoreCarBlink();
                return;
            }

            var lib = LightPatterns;
            bool matching = s.LovelyCarDataEnabled;
            string carKey = (!string.IsNullOrEmpty(_activeGame) && !string.IsNullOrEmpty(_activeCarId))
                ? _activeGame + "/" + _activeCarId : null;
            var showing = EvShowingPattern(lib, showingSlot);
            float tr, tg, tb; EffectiveLedTrim(out tr, out tg, out tb);

            _evRedlineLook = EvResolveOne(LightLook.KindRedline, lib, s, looksOn, matching, carKey, showing, tr, tg, tb, _evRedlineLook);
            _evPitLook     = EvResolveOne(LightLook.KindPit,     lib, s, looksOn, matching, carKey, showing, tr, tg, tb, _evPitLook);

            // Blink timing at the redline. With matching on and a car that says
            // how it blinks (or that it does not), the car's timing stands even
            // when the color is the user's (owner, 2026-11-29); that is what
            // PublishCarBlinkRate already set. Otherwise the look brings its own.
            var rl = _evRedlineLook;
            if (leds == null) return;
            if (rl != null && rl.Frames.Length > 1)
            {
                // Two frames trade places; the bar itself stays lit.
                leds.RedlineBlinks = false;
                _evBlinkOverridden = true;
            }
            else if (rl != null && !(matching && _carBlinkPublished.HasValue))
            {
                leds.RedlineBlinks = rl.BlinkMs > 0;
                leds.RedlineBlinkHalfMs = rl.BlinkMs > 0 ? rl.BlinkMs : 185;
                _evBlinkOverridden = true;
            }
            else if (_evBlinkOverridden) EvRestoreCarBlink();
        }

        /// <summary>Put the redline blink back to what the car's data (or the
        /// built-in rate) says. The LED half of PublishCarBlinkRate.</summary>
        private void EvRestoreCarBlink()
        {
            _evBlinkOverridden = false;
            var leds = _rpmLeds;
            if (leds == null) return;
            int? p = _carBlinkPublished;
            leds.RedlineBlinks = !p.HasValue || p.Value > 0;
            leds.RedlineBlinkHalfMs = (p ?? 0) > 0 ? p.Value : 185;
        }

        /// <summary>The library pattern the wheel is showing, or null when it is
        /// showing something that is not one (a sweep, a car's own colors, a
        /// borrowed edit). Only a pattern can carry a link.</summary>
        private LightPattern EvShowingPattern(LightPatternLibrary lib, int slot)
        {
            if (slot < 0 || lib?.Patterns == null) return null;
            if (_borrowedSlotCache == slot)
            {
                if (!LibraryPatternShowing) return null;
                string id = lib.CurrentId;
                return lib.Patterns.FirstOrDefault(p => p != null && p.Id == id);
            }
            // Until the one-time import of the wheel's own slots has run, the
            // library's top five are not what the slots hold, so no pattern
            // lives in a slot yet and none of their links apply.
            if (!lib.ImportedFromWheel) return null;
            return lib.Patterns.FirstOrDefault(p => p != null && p.Slot == slot);
        }

        /// <param name="looksOn">False leaves out the user's own rungs (the
        /// pattern link and the default look), so only what is known about the
        /// car can supply a look.</param>
        private EvLook EvResolveOne(string kind, LightPatternLibrary lib, TrueforceSettings s, bool looksOn,
                                    bool matching, string carKey, LightPattern showing, float tr, float tg, float tb,
                                    EvLook existing)
        {
            bool isRedline = kind == LightLook.KindRedline;

            // Each rung holds an id that is a look, one of the two "not a look"
            // answers, or nothing. Anything but nothing ends the search there.
            LightLook perCar = null, link = null, def = null;
            EventPick perCarPick = EventPick.None, linkPick = EventPick.None, defPick = EventPick.None;
            if (matching && carKey != null)
            {
                var dict = isRedline ? s.CarRedlineLook : s.CarPitLook;
                string id;
                if (dict != null && dict.TryGetValue(carKey, out id)) perCarPick = EvPick(lib, id, kind, out perCar);
            }
            if (looksOn && showing != null)
                linkPick = EvPick(lib, isRedline ? showing.RedlineLookId : showing.PitLookId, kind, out link);
            if (looksOn)
                defPick = EvPick(lib, isRedline ? lib.DefaultRedlineLookId : lib.DefaultPitLookId, kind, out def);

            // The published data has a color for the red line and nothing for
            // the pit limiter. A transparent entry is not a look: the car keeps
            // its own colors there, so it counts as no match.
            LovelyColor? carColor = null;
            if (isRedline && matching && LovelyLightingEnabled)
            {
                var c = _lovelyCar?.RedlineColor;
                if (c.HasValue && !c.Value.IsGap) carColor = c;
            }

            var src = EventLookRules.Resolve(matching, perCarPick != EventPick.None, carColor.HasValue,
                                             linkPick != EventPick.None, defPick != EventPick.None);
            if (src == EventLookSource.None) return null;

            string hex1, hex2 = null, name, id2;
            int blink; bool exempt = false;
            if (src == EventLookSource.CarData)
            {
                var c = carColor.Value;
                hex1 = LightLook.SolidHex(c.R, c.G, c.B);
                blink = _carBlinkPublished ?? 0;
                name = "car data " + c;
                id2 = "car";
            }
            else
            {
                var pick = src == EventLookSource.PerCar ? perCarPick
                         : src == EventLookSource.PatternLink ? linkPick : defPick;
                // "Off", and the pattern's own colors at the redline, are both
                // exactly what the bar does with no look at all.
                if (pick == EventPick.Off) return null;
                if (pick == EventPick.OwnColors)
                {
                    if (isRedline) return null;
                    string ownKey = kind + "|" + src + "|own";
                    if (existing != null && existing.Key == ownKey) return existing;
                    EvLog($"pit limiter look: the pattern's own colors, flashed ({src})");
                    return new EvLook
                    {
                        Key = ownKey, Frames = new EvFrame[0], BlinkMs = EventLookRules.OwnFlashMs,
                        Source = src, Name = null,
                    };
                }
                var look = src == EventLookSource.PerCar ? perCar
                         : src == EventLookSource.PatternLink ? link : def;
                hex1 = look.RgbHex; hex2 = look.HasSecondFrame ? look.RgbHex2 : null;
                blink = look.BlinkMs; exempt = look.TrimExempt;
                name = look.Name; id2 = look.Id;
            }

            string key = kind + "|" + src + "|" + id2 + "|" + hex1 + "|" + hex2 + "|" + blink + "|" + exempt
                       + "|" + tr.ToString("R") + "," + tg.ToString("R") + "," + tb.ToString("R");
            if (existing != null && existing.Key == key) return existing;

            int counter = isRedline ? EvCountRedline : EvCountPit;
            var f1 = EvMakeFrame(hex1, exempt, tr, tg, tb, counter);
            if (f1 == null) return null;
            var f2 = hex2 == null ? null : EvMakeFrame(hex2, exempt, tr, tg, tb, counter);
            var resolved = new EvLook
            {
                Key = key, BlinkMs = blink, Source = src, Name = name,
                Frames = f2 == null ? new[] { f1 } : new[] { f1, f2 },
            };
            EvLog($"{(isRedline ? "redline" : "pit limiter")} look: {name} ({src})");
            return resolved;
        }

        /// <summary>What an id on one rung means, and the look when it is one.</summary>
        private static EventPick EvPick(LightPatternLibrary lib, string id, string kind, out LightLook look)
        {
            look = EvFindLook(lib, id, kind);
            return EventLookRules.Classify(id, kind, look != null);
        }

        private static LightLook EvFindLook(LightPatternLibrary lib, string id, string kind)
        {
            var l = LightPatternStore.FindLook(lib, id);
            return l != null && string.Equals(l.Kind, kind, StringComparison.OrdinalIgnoreCase) ? l : null;
        }

        /// <summary>Looks hold sRGB intent like patterns do, so they take the
        /// same LED color trim on the way to the wheel.</summary>
        private static EvFrame EvMakeFrame(string hex, bool exempt, float tr, float tg, float tb, int counter)
            => EvMakeFrame(LightSlotBackupStore.FromHex(hex), exempt, tr, tg, tb, counter);

        private static EvFrame EvMakeFrame(byte[] rgb, bool exempt, float tr, float tg, float tb, int counter)
        {
            if (rgb == null || rgb.Length < WheelLedChannel.LedCount * 3) return null;
            if (rgb.Length > WheelLedChannel.LedCount * 3)
                rgb = rgb.Take(WheelLedChannel.LedCount * 3).ToArray();
            return new EvFrame
            {
                Wire = exempt ? rgb : LedColorGain.Apply(rgb, tr, tg, tb),
                Intent = rgb,
                Counter = counter,
            };
        }

        /// <summary>A flag's frame, built once per LED trim and kept, so the
        /// same object comes back every frame and nothing is rewritten.</summary>
        private EvFrame EvFlagFrameFor(EventFlag flag, int frame)
        {
            float tr, tg, tb; EffectiveLedTrim(out tr, out tg, out tb);
            string trimKey = tr.ToString("R") + "," + tg.ToString("R") + "," + tb.ToString("R");
            if (trimKey != _evFlagTrimKey)
            {
                _evFlagTrimKey = trimKey;
                Array.Clear(_evFlagFrames, 0, _evFlagFrames.Length);
            }
            int i = flag == EventFlag.Yellow ? 0 : flag == EventFlag.White ? 1 : flag == EventFlag.Meatball ? 2
                  : (frame & 1) == 0 ? 3 : 4;
            if (_evFlagFrames[i] == null)
                _evFlagFrames[i] = EvMakeFrame(EventFlagRules.Picture(flag, frame), false, tr, tg, tb, EvCountFlag);
            return _evFlagFrames[i];
        }

        /// <summary>From DataUpdate: the flags SimHub reads from the game. Taken
        /// there rather than from our own telemetry frame because SimHub reads
        /// flags for every sim it supports, whichever source feeds our effects.</summary>
        private void EventLightsNoteFlags(GameReaderCommon.StatusDataBase d)
        {
            if (d == null) { _evFlagsNow = 0; return; }
            var m = EventFlag.None;
            if (d.Flag_Yellow != 0) m |= EventFlag.Yellow;
            if (d.Flag_White != 0) m |= EventFlag.White;
            if (d.Flag_Orange != 0) m |= EventFlag.Meatball;
            if (d.Flag_Checkered != 0) m |= EventFlag.Checkered;
            _evFlagsNow = (int)m;
        }

        private void EventLightsLogCounts(long now, bool force)
        {
            if (!force && now < _evCountLogAtMs) return;
            _evCountLogAtMs = now + 300_000;
            long r = Interlocked.Read(ref _evWrites[EvCountRedline]), p = Interlocked.Read(ref _evWrites[EvCountPit]),
                 f = Interlocked.Read(ref _evWrites[EvCountFlag]), b = Interlocked.Read(ref _evWrites[EvCountBack]),
                 sw = Interlocked.Read(ref _evWrites[EvCountSwitch]);
            long hold = Interlocked.Read(ref _evWrites[EvCountHold]), saves = Interlocked.Read(ref _evWrites[EvCountSaves]);
            long total = r + p + f + b;
            if (total + sw + saves == _evCountLogged) return;
            _evCountLogged = total + sw + saves;
            long late = _rpmLeds?.Channel?.QuietSelectUnacked ?? 0;
            long readBack = _rpmLeds?.Channel?.UploadsReadBack ?? 0;
            EvLog($"slot writes this session: {total} (redline {r}, pit limiter {p}, flags {f}, rev colors put back {b}); "
                + $"pattern switches over a built-in sweep: {sw}; hold-off refreshes: {hold}; "
                + $"saves to the wheel's permanent memory, estimated from the quiet gaps: {saves}; "
                + $"slot selects the wheel confirmed too late (they landed anyway): {late}; "
                + $"color uploads the wheel did not confirm in time, checked by reading the slot back: {readBack}");
        }

        // =====================================================================
        // Worker
        // =====================================================================

        private void EnsureEventWorker()
        {
            if (_evWorker != null || _evClosed) return;
            lock (_evWorkerStartLock)
            {
                if (_evWorker != null || _evClosed) return;
                _evStop = false;
                _evWorker = new Thread(() =>
                {
                    while (!_evStop)
                    {
                        _evSignal.WaitOne(EvWorkerWaitMs());
                        if (_evStop) break;
                        try { EventLightsApply(false); }
                        catch (Exception ex)
                        {
                            SimHub.Logging.Current.Warn("[TF4ALL] [EVENTLIGHT] apply failed: " + ex.Message);
                        }
                    }
                })
                { IsBackground = true, Name = "TF4ALL event lights" };
                _evWorker.Start();
            }
        }

        /// <summary>Ask the worker to run again at <paramref name="whenMs"/> at
        /// the latest, for a retry that falls due then. The earliest asked for
        /// wins. A pass that finds its retry not yet due asks again, so the
        /// wake is never lost to a signal that came first.</summary>
        private void EvWakeAt(long whenMs)
        {
            while (true)
            {
                long cur = Interlocked.Read(ref _evWakeAtMs);
                if (cur != 0 && cur <= whenMs) return;
                if (Interlocked.CompareExchange(ref _evWakeAtMs, whenMs, cur) == cur) return;
            }
        }

        /// <summary>How long the worker sleeps when nothing signals it: until
        /// the next retry is due, or the one second poll.</summary>
        private int EvWorkerWaitMs()
        {
            long at = Interlocked.Exchange(ref _evWakeAtMs, 0);
            if (at == 0) return 1000;
            return (int)Math.Max(1, Math.Min(1000, at - EvNowMs()));
        }

        /// <summary>An event's picture could not be put on the wheel. Try
        /// again soon, then less soon: each failed attempt holds the level
        /// writes while it waits on the wheel. Caller holds _evGate.</summary>
        private void EvWriteFailed()
        {
            long now = EvNowMs();
            // Failures in a row means close together. An event can end with a
            // failure still counted (nothing of ours left on the wheel, so no
            // success ever clears it), and a single miss minutes later would
            // then wait a second instead of 60 ms. Not cleared when the event
            // ends: a limiter bouncing on a wheel that is not answering would
            // start the short step over at every bounce.
            if (_evWriteRetryAtMs != 0 && now - _evWriteRetryAtMs > EventWriteRetryRules.ForgetAfterMs)
                _evWriteFails = 0;
            _evWriteFails = Math.Min(_evWriteFails + 1, EventWriteRetryRules.MaxFails);
            _evWriteRetryAtMs = now + EventWriteRetryRules.RetryMs(_evWriteFails);
            EvWakeAt(_evWriteRetryAtMs);
        }

        private void EvWriteOk() { _evWriteFails = 0; _evWriteRetryAtMs = 0; }

        /// <summary>Wait, briefly, for the level writer to send the level it
        /// has been given: a moment for the telemetry thread to hand over this
        /// frame's level, then until it is on the wire, 25 ms at most (an
        /// urgent level goes out within 20). Caller holds _evGate, which the
        /// telemetry thread never takes, so nothing it needs is held.</summary>
        private static void EvLetFlashEdgeOut(WheelLedChannel ch)
        {
            Thread.Sleep(2);
            var sw = Stopwatch.StartNew();
            while (ch.LevelPending && sw.ElapsedMilliseconds < 25) Thread.Sleep(1);
        }

        /// <summary>True while a failed event write is waiting out its
        /// spacing; the worker is asked back for when it ends.</summary>
        private bool EvWriteWaiting(long now)
        {
            if (now >= _evWriteRetryAtMs) return false;
            EvWakeAt(_evWriteRetryAtMs);
            return true;
        }

        /// <summary>Bring the wheel into line with what the telemetry thread
        /// wants. The only place an event color is put on or taken off. Runs on
        /// every change and once a second besides, which is what notices that
        /// frames have stopped or that the wheel was moved from its own menu.</summary>
        /// <param name="closing">The plugin is shutting down: take everything
        /// off and give the lent slot back now, whatever the timers say.</param>
        private void EventLightsApply(bool closing)
        {
            EventLightsApplyCore(closing);
            var leds = _rpmLeds;
            var ch = leds?.Channel;
            if (ch == null || !ch.IsReady) return;
            lock (_evGate) EvHoldOffPass(leds, ch, closing);
        }

        /// <summary>We just sent the wheel something it will save once things
        /// go quiet: a slot write or a pattern switch. Caller holds _evGate.</summary>
        private void EvTouched()
        {
            _evTouchMs = EvNowMs();
            _evUnsaved = true;
        }

        /// <summary>Once a pass: keep the wheel from saving while the drive
        /// goes on, and notice when it has been left quiet long enough to have
        /// saved. Does nothing until this session has changed something.
        /// Caller holds _evGate.</summary>
        private void EvHoldOffPass(RpmLedController leds, WheelLedChannel ch, bool closing)
        {
            if (!_evUnsaved) return;
            long now = EvNowMs();
            // Another writer is mid-write, and its own select steps hold the
            // save off as well as ours would.
            if (!closing && _evHandOff.WriterActive(now)) return;
            long quiet = now - _evTouchMs;
            bool driving = !closing && now - Interlocked.Read(ref _evWheelTickMs) < EvTickStaleMs;

            // Measured with the power plug (SLOTHOLDTEST, owner's G PRO,
            // 2026-11-29, one run each):
            //   - the slot's colors sent again on their own, 37 times over
            //     five minutes: the wheel saved anyway;
            //   - the pattern the wheel is on selected again every 8 s, with
            //     no slot write: the slot's colors were NOT saved, on one of
            //     the user's own patterns and over a built-in sweep alike.
            // So the hold-off is the re-select. It changes nothing on the
            // rim, needs no lit LED, and never moves the wheel.
            //
            // What it does not hold off is the save of the SELECTION: after a
            // switch to a sweep and 71 s of re-selects, the wheel came back on
            // the sweep. Over a sweep each event switches away and back, so
            // the wheel still saves which pattern it is on from time to time.
            // What it saves is the sweep it was already on.
            //
            // Only while a slot holds an event picture: on the user's own
            // pattern, for the length of the event; over a sweep, while the
            // lent slot holds one, which is until the loan goes back. Once a
            // slot has its own colors back the wheel is left to save them
            // (owner, 2026-12-07). Whether a re-select of the pattern already
            // showing is itself saved could not be seen (SAVEPROBE), and over
            // a whole drive that would be a save every 8 s.
            if (driving && _evHoldOffOn && _evHoldSlot >= 0)
            {
                if (quiet < EventLookRules.HoldOffMs) return;
                bool ok;
                leds.SuspendPushes = true;
                try { ok = ch.ReassertSelection(); }
                finally { leds.SuspendPushes = false; }
                if (ok)
                {
                    _evTouchMs = now;
                    Interlocked.Increment(ref _evWrites[EvCountHold]);
                    return;
                }
                // Not acknowledged: nothing held the save off this time, so the
                // quiet keeps counting below.
            }

            // Nothing is holding it off. After the quiet the wheel was measured
            // to need, the change has been saved.
            if (quiet >= EventLookRules.SaveQuietHiMs)
            {
                _evUnsaved = false;
                Interlocked.Increment(ref _evWrites[EvCountSaves]);
            }
        }

        private void EventLightsApplyCore(bool closing)
        {
            var leds = _rpmLeds;
            var ch = leds?.Channel;
            if (ch == null) return;
            if (!ch.IsReady)
            {
                // The wheel went away (power, cable) with something of ours on
                // it: an event picture, a lent slot, the wheel on that slot. Look
                // for it, so it is put right as soon as it is back, with no game
                // frames needed to reopen the channel and no SimHub restart
                // (owner, 2026-12-07). Under the rule every one-shot write obeys.
                if (!closing && EvOwesWheel() && MasterMode != TrueforceMasterMode.Off
                    && OneShotLevelWritesAllowed)
                    leds.ReconnectIfLost();
                return;
            }

            lock (_evGate)
            {
                long now = EvNowMs();
                // Another writer is in the middle of a slot write (BorrowSlot,
                // RestoreSlot). Acting now could put an event picture into the
                // slot it is about to back up, or over what it just wrote
                // (audit, 2026-12-06). It wakes the worker when it is done.
                if (!closing && _evHandOff.WriterActive(now)) return;
                EvNoteChannelOpen(ch);
                // A session that died with an event color on the wheel left a
                // note the launch could not act on (the wheel was off, the plugin
                // Off, a read failed). Until it is settled nothing new goes on:
                // the slot it names may still hold that color, and a new event
                // would read it as the slot's own.
                if (_evRecoverPending)
                {
                    if (closing) return;
                    if (now >= _evRecoverRetryAtMs)
                    {
                        _evRecoverRetryAtMs = now + EvStageRetryMs;
                        EventLightsRecoverAfterCrash();
                    }
                    if (_evRecoverPending) return;
                }

                long lastTick = Interlocked.Read(ref _evTickMs);
                bool live = !closing && !_evClosed && now - lastTick < EvTickStaleMs;
                var want = live ? _evWant : null;
                // Starting or ending an event moves the wheel, so ask the wheel
                // where it is rather than trusting what we last wrote: a pattern
                // picked on the base's own menu is not otherwise seen, and was
                // switched back (audit, 2026-12-06). Not for the frames in
                // between, which only rewrite the slot already showing.
                // At most once a second, so an event that is wanted but cannot
                // start yet (a loan in its retry wait, a slot that will not read)
                // does not ask on every pass.
                // Not at all while the pass is only waiting out a retry, since
                // it will not move the wheel then.
                bool ours = _evStageShowing || _evOnWheel != null;
                // A redline picture about to go on: let the flash's own level
                // out first. The worker is signalled before the telemetry
                // thread hands over the frame's level (the redline can come
                // back after a short lift on the very frame the flash starts
                // over dark), and from here it holds the channel for its reads
                // and the write, so the bar would stay lit at the redline for
                // all of that.
                if (want != null && !ours && want.Counter == EvCountRedline)
                    EvLetFlashEdgeOut(ch);
                int sel = ch.KnownSelection;
                bool waiting = ours ? now < _evBackRetryAtMs
                                    : now < _evStageRetryAtMs || now < _evStageReleaseRetryAtMs;
                if ((want != null) != ours && !waiting && now - _evLiveReadMs >= 1000)
                {
                    _evLiveReadMs = now;
                    sel = EvLiveSelection(ch);
                }

                if (_evStageShowing)
                {
                    // An event look is up in the lent slot, over a sweep.
                    if (sel != 5 + _evStageSlot)
                    {
                        // The wheel was moved while it was up (its own menu, a
                        // pick, the cycle). Where it went is the user's choice.
                        _evStageShowing = false; _evOnWheel = null;
                    }
                    else if (want == null)
                    {
                        if (!EvSwitch(leds, ch, _evStageHome))
                        {
                            // Tried again shortly, not on the one second poll.
                            EvWakeAt(EvNowMs() + EventWriteRetryRules.RetryMs(1));
                            return;
                        }
                        _evStageShowing = false; _evOnWheel = null;
                        EvWriteOk();
                        sel = ch.KnownSelection;
                    }
                    else
                    {
                        // Another frame of the same event, or another event.
                        if (!ReferenceEquals(want, _evOnWheel) && !EvWriteWaiting(now))
                        {
                            if (EvStageWrite(leds, ch, _evStageDir, want)) { _evOnWheel = want; EvWriteOk(); }
                            else EvWriteFailed();
                        }
                        return;
                    }
                }
                else if (_evOnWheel != null)
                {
                    // An event color is sitting in one of the user's own slots.
                    if (sel != 5 + _evSlot)
                    {
                        // The wheel moved to another pattern meanwhile. Give the
                        // slot its colors back, and since a slot write selects
                        // the slot, select what the wheel had moved to. Nothing
                        // new starts until the colors are back: what the slot
                        // held and the restore note cover one slot at a time, and
                        // forgetting a failed write-back left the event color in
                        // the user's slot for good (audit, 2026-12-06).
                        if (!EvPutBack(leds, ch, sel, live, closing)) return;
                        if (sel >= 1 && sel <= 9) ch.SelectPatternNow(sel, quiet: true);
                        EvForget();
                    }
                    else if (want == null)
                    {
                        // The event is over: the rev colors go back.
                        if (!EvPutBack(leds, ch, sel, live, closing)) return;
                        EvForget();
                    }
                    else
                    {
                        if (!ReferenceEquals(want, _evOnWheel) && !EvWriteWaiting(now))
                        {
                            if (EvWrite(leds, ch, _evSlot, _evRev.DirectionWire, want.Wire, want.Counter))
                            { _evOnWheel = want; EvWriteOk(); }
                            else EvWriteFailed();
                        }
                        return;
                    }
                }

                // Nothing of ours is showing.
                if (want == null || sel < 1 || sel > 9)
                {
                    EvStageHousekeep(leds, ch, sel, live, now - lastTick, closing);
                    return;
                }

                if (sel >= 5)
                {
                    // One of the user's own slots. A slot still lent from a spell
                    // on a sweep has no job now, and may be this very slot.
                    if (_evStageSlot >= 0)
                    {
                        // Not given back means it is still lent, and may be this
                        // very slot with an event picture in it: not to be read.
                        if (now < _evStageReleaseRetryAtMs || !EvStageRelease(leds, ch, sel)) return;
                        if (ch.KnownSelection != sel) return;
                    }
                    int slot = sel - 5;
                    // A read that just failed is spaced like a write that did.
                    if (EvWriteWaiting(now)) return;
                    WheelLedChannel.WheelLedSlot rev;
                    // One reply window: the flash waits behind this read, and
                    // one that goes unanswered is tried again in a moment. It
                    // used to wait two windows and then for the one second
                    // poll, by which time the redline was over.
                    if (!ch.TryReadSlot(slot, out rev, quiet: true, replyWindows: 1) || rev?.Rgb == null
                        || rev.Rgb.Length < WheelLedChannel.LedCount * 3)
                    {
                        if (!_evReadWarned)
                        {
                            _evReadWarned = true;
                            EvLog($"CUSTOM {slot + 1} could not be read, so no event color was written.");
                        }
                        EvWriteFailed();
                        return;     // never write over a slot whose colors we could not capture
                    }
                    _evReadWarned = false;
                    _evRev = rev; _evSlot = slot; _evWheelBytes = rev.Rgb;
                    if (!EvWrite(leds, ch, slot, rev.DirectionWire, want.Wire, want.Counter))
                    {
                        // Not acknowledged, which does not mean it did not land.
                        // Keep what the slot held, so the slot is never read
                        // again as its own colors while an event picture may be
                        // in it. The picture is tried again in a moment (not on
                        // the one second poll, which a redline rarely outlasts);
                        // the end of the event writes the colors back.
                        _evOnWheel = EvUnknown;
                        EvWriteFailed();
                        return;
                    }
                    _evOnWheel = want;
                    EvWriteOk();
                    return;
                }

                EvStageShow(leds, ch, sel, want, now);
            }
        }

        private void EvForget()
        {
            _evOnWheel = null; _evRev = null; _evSlot = -1; _evWheelBytes = null;
            _evBackFails = 0; _evBackRetryAtMs = 0;
            EvWriteOk();
        }

        /// <summary>Where the wheel is, asked of the wheel, or the last known
        /// selection when it does not answer.</summary>
        private static int EvLiveSelection(WheelLedChannel ch)
        {
            int live = ch.ReadSelection();
            return live >= 0 ? live : ch.KnownSelection;
        }

        /// <summary>Write the slot's own colors back over an event picture. The
        /// debt is kept until a write is acknowledged, and the attempts are
        /// spaced (EventPutBackRules) rather than made on every pass. Caller
        /// holds _evGate.</summary>
        /// <param name="force">Try now, whatever the spacing says: the plugin
        /// is closing and this is the last pass.</param>
        private bool EvPutBack(RpmLedController leds, WheelLedChannel ch, int sel, bool live, bool force)
        {
            long now = EvNowMs();
            if (!force && now < _evBackRetryAtMs)
            {
                EvWakeAt(_evBackRetryAtMs);     // back when it is due, not a poll later
                return false;
            }
            if (EvWrite(leds, ch, _evSlot, _evRev.DirectionWire, _evRev.Rgb, EvCountBack))
            {
                if (_evBackFails > 0) EvLog($"CUSTOM {_evSlot + 1} has its own colors back.");
                _evBackFails = 0; _evBackRetryAtMs = 0;
                return true;
            }
            if (_evBackFails == 0) EvLog($"CUSTOM {_evSlot + 1} could not be given its own colors back; trying again.");
            bool away = sel != 5 + _evSlot;
            // What the slot holds is no longer known (the write may have
            // landed), so an event that starts while this waits writes its
            // picture again instead of trusting that the old one is still up.
            _evOnWheel = EvUnknown;
            _evBackFails = Math.Min(_evBackFails + 1, EventPutBackRules.MaxFails);
            _evBackRetryAtMs = EvNowMs() + EventPutBackRules.RetryMs(_evBackFails, away && live);
            EvWakeAt(_evBackRetryAtMs);
            // The write's first step selects the slot, acknowledged or not. If
            // the wheel had been moved to another pattern, put it back there.
            if (away) EvSelectBack(leds, ch, sel, 5 + _evSlot);
            return false;
        }

        /// <summary>After a slot write that was not acknowledged: its first
        /// step selects the slot, so the wheel may be on it whatever the
        /// channel believes. Put it on <paramref name="target"/>, unless it
        /// has been moved somewhere else again meanwhile. Caller holds _evGate.</summary>
        private void EvSelectBack(RpmLedController leds, WheelLedChannel ch, int target, int slotEffect)
        {
            if (target < 1 || target > 9 || target == slotEffect) return;
            int c = ch.KnownSelection;
            if (c != target && c != slotEffect) return;
            bool ok;
            leds.SuspendPushes = true;
            try { ok = ch.SelectPatternNow(target, quiet: true, evenIfKnown: true); }
            finally { leds.SuspendPushes = false; }
            if (ok && _evUnsaved) _evTouchMs = EvNowMs();     // a select step, so it holds the save off too
        }

        /// <summary>The wheel went away and came back since the last pass (a
        /// power cut, a replug). A slot change it had not saved is gone, so
        /// nothing is known any more about what the slots hold: the next
        /// event writes its picture instead of only switching to it.</summary>
        private void EvNoteChannelOpen(WheelLedChannel ch)
        {
            int n = ch.OpenCount;
            if (ReferenceEquals(ch, _evOpenSeenCh) && n == _evOpenSeen) return;
            bool again = _evOpenSeenCh != null;
            _evOpenSeenCh = ch; _evOpenSeen = n;
            if (!again) return;
            _evStageBytes = null;
            _evWheelBytes = null;
            // A picture of ours that was up when the wheel went is not on it
            // any more: it was never saved, so the slot came back with its own
            // colors. Unknown, not gone, so the slot still counts as ours and
            // the picture is written again while the event lasts. A steady
            // look used to stay off until the event ended.
            if (_evOnWheel != null) _evOnWheel = EvUnknown;
        }

        /// <summary>Whether something of event lighting's is, or may be, on the
        /// wheel: a picture in one of the user's slots, a slot lent over a
        /// sweep, or a crash note not yet settled.</summary>
        private bool EvOwesWheel()
            => _evOnWheel != null || _evStageShowing || _evStageSlot >= 0 || _evRecoverPending;

        /// <summary>Write a picture into one of the user's own slots, unless the
        /// slot already holds exactly that. Caller holds _evGate.</summary>
        // Which event the picture in the user's slot belongs to (an EvCount
        // value), or EvCountBack once the slot's own colors are back. _evGate.
        private int _evUpCounter = EvCountBack;

        private bool EvWrite(RpmLedController leds, WheelLedChannel ch, int slot, byte direction,
                             byte[] rgb, int counter)
        {
            if (_evWheelBytes != null && _evWheelBytes.Length == rgb.Length && _evWheelBytes.SequenceEqual(rgb))
                return true;

            // Before the wheel is touched: enough on disk to put the slot right
            // at the next launch if this session dies with an event color on it.
            if (counter != EvCountBack && _evRev != null) EvJournalNote(slot, direction, _evRev.Rgb, rgb);

            // Level 0 for a dark strip only around the redline flash (the color
            // going on, and the slot's own colors going back after it), where
            // the strip lights again within a blink: that is what DARKWRITETEST
            // proved. A pit limiter switched off while parked, or a flag ending
            // on a dark bar, leaves the strip dark, the case the step 2 note in
            // TryWriteSlot is about, so those keep the one-LED write
            // (2026-12-24 audit).
            bool flashWrite = counter == EvCountRedline
                           || (counter == EvCountBack && _evUpCounter == EvCountRedline);
            // The colors going back after a redline: the flash ends on this
            // same frame, and the worker is signalled before the telemetry
            // thread hands over the frame's level. Writing first committed the
            // slot at the flash's last level, so the bar held full or dark for
            // a few frames after an upshift. Let the level out first, as for
            // the redline color going on.
            if (counter == EvCountBack && _evUpCounter == EvCountRedline) EvLetFlashEdgeOut(ch);

            bool ok;
            leds.SuspendPushes = true;
            try
            {
                ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                { Slot = (byte)slot, DirectionWire = direction, Rgb = rgb }, -1, quiet: true,
                    dark: flashWrite ? WheelLedChannel.DarkWriteDefault : WheelLedChannel.DarkSlotWrite.Floor);
            }
            finally { leds.SuspendPushes = false; }

            if (ok) _evUpCounter = counter;
            if (ok)
            {
                _evWheelBytes = rgb;
                Interlocked.Increment(ref _evWrites[counter]);
                // An event picture keeps the hold-off going, so the wheel never
                // saves it. The slot's own colors put back end it: from then the
                // wheel may save them once things go quiet, and they are the
                // colors it already holds. Holding off for the rest of the drive
                // instead could cost a save every 8 s if the wheel writes a
                // selection that did not change, which nothing on the PC can
                // see (SAVEPROBE, owner's G PRO, 2026-12-07).
                if (counter == EvCountBack) { if (_evHoldSlot == slot) _evHoldSlot = -1; }
                else _evHoldSlot = slot;
                EvTouched();
            }
            // Not acknowledged is not the same as not landed: what the slot
            // holds is no longer known, so the next write is a real one.
            else _evWheelBytes = null;
            return ok;
        }

        /// <summary>Switch the wheel to another effect without a slot write.</summary>
        private bool EvSwitch(RpmLedController leds, WheelLedChannel ch, int effect)
        {
            bool ok;
            leds.SuspendPushes = true;
            try { ok = ch.SelectPatternNow(effect, quiet: true); }
            finally { leds.SuspendPushes = false; }
            if (ok)
            {
                Interlocked.Increment(ref _evWrites[EvCountSwitch]);
                EvTouched();        // a switch is saved by the same rule as a slot write
            }
            return ok;
        }

        // ---------------------------------------------------------------------
        // The lent slot (the wheel is on a built-in sweep)
        // ---------------------------------------------------------------------

        /// <summary>The wheel is on sweep <paramref name="home"/> and an event
        /// wants <paramref name="want"/> shown. Caller holds _evGate.</summary>
        private void EvStageShow(RpmLedController leds, WheelLedChannel ch, int home, EvFrame want, long now)
        {
            // The lent slot fills the way the sweep does, so a part-lit bar
            // (a pit limiter look that flashes, a flag) lights the same LEDs.
            byte dir = BuiltinEffectDirectionWire(home);

            if (_evStageSlot < 0)
            {
                if (now < _evStageRetryAtMs) return;
                if (!EvStageOpen(leds, ch, home, dir, want)) { _evStageRetryAtMs = now + EvStageRetryMs; return; }
                _evOnWheel = want;      // the borrow wrote the picture and the wheel is on the slot
                return;
            }

            // A write or a switch that just failed is spaced, and the worker is
            // asked back for when the spacing ends.
            if (EvWriteWaiting(now)) return;

            if (_evStageHome != home)
            {
                _evStageHome = home;
                EvJournalStage(_evStageSlot, home);
            }
            _evStageShowing = true;     // before the wheel moves, so nobody reads the move as the user's
            bool same = _evStageDir == dir && _evStageBytes != null && _evStageBytes.SequenceEqual(want.Wire);
            bool ok = same ? EvSwitch(leds, ch, 5 + _evStageSlot) : EvStageWrite(leds, ch, dir, want);
            if (ok) { _evOnWheel = want; EvWriteOk(); }
            else
            {
                _evStageShowing = false;
                // The write's first step selected the lent slot, acknowledged or
                // not. Left there, the next read would take it for the user's
                // choice and the sweep would be lost.
                EvSelectBack(leds, ch, home, 5 + _evStageSlot);
                EvWriteFailed();
            }
        }

        /// <summary>Take a slot on loan for event lighting and put the event's
        /// picture in it. Through BorrowSlot, so the slot's own colors are on
        /// disk before the wheel is touched and go back at the next launch if
        /// this session dies.</summary>
        private bool EvStageOpen(RpmLedController leds, WheelLedChannel ch, int home, byte dir, EvFrame want)
        {
            // A loan that is not ours is open: an edit in progress, or a session
            // that died holding a slot. Its backup is the only copy of the
            // user's colors, so nothing of ours goes near that slot.
            if (HeldBorrowedSlot() >= 0)
            {
                if (!_evStageWarned)
                {
                    _evStageWarned = true;
                    EvLog("a light slot is already on loan, so event colors wait until it is given back.");
                }
                return false;
            }
            int slot = StageSlot();
            if (slot == NoStageSlot)
            {
                if (!_evStageWarned)
                {
                    _evStageWarned = true;
                    EvLog("the wheel's slots could not be read, so there is no slot to lend to event colors yet.");
                }
                return false;
            }

            _evStageHome = home;
            _evStageSlot = slot;
            EvJournalStage(slot, home);
            _evStageShowing = true;

            string msg = null;
            bool ok;
            _evSelfThread = Thread.CurrentThread.ManagedThreadId;
            leds.SuspendPushes = true;
            try
            {
                ok = BorrowSlot(new WheelLedChannel.WheelLedSlot
                { Slot = (byte)slot, DirectionWire = dir, Rgb = want.Wire }, out msg, rawColors: true);
                // A backup that was saved for a write that then failed would
                // read as somebody's open loan for the rest of the session.
                if (!ok && HeldBorrowedSlot() == slot) { string m2; RestoreSlot(slot, out m2); }
            }
            finally { leds.SuspendPushes = false; _evSelfThread = 0; }

            if (!ok)
            {
                _evStageShowing = false;
                _evStageSlot = -1;
                EvJournalStage(-1, 0);
                // The failed write, or the restore after it, selected the slot.
                EvSelectBack(leds, ch, home, 5 + slot);
                if (!_evStageWarned)
                {
                    _evStageWarned = true;
                    EvLog("could not lend a slot to event colors: " + (msg ?? "no detail"));
                }
                return false;
            }

            _evStageWarned = false;
            _evStageBytes = want.Wire; _evStageDir = dir;
            Interlocked.Increment(ref _evWrites[want.Counter]);
            _evHoldSlot = slot;
            EvTouched();
            EvLog($"CUSTOM {slot + 1} is lent to event colors while the wheel is on built-in sweep {home}. "
                + "Its own colors are backed up and go back when driving stops.");
            return true;
        }

        /// <summary>Write a picture into the lent slot, which also puts the
        /// wheel on it. The loan is already open, so this is a plain write.</summary>
        private bool EvStageWrite(RpmLedController leds, WheelLedChannel ch, byte dir, EvFrame want)
        {
            bool ok;
            leds.SuspendPushes = true;
            try
            {
                // Level 0 on a dark strip for the redline only (see EvWrite).
                ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                { Slot = (byte)_evStageSlot, DirectionWire = dir, Rgb = want.Wire }, -1, quiet: true,
                    dark: want.Counter == EvCountRedline ? WheelLedChannel.DarkWriteDefault
                                                         : WheelLedChannel.DarkSlotWrite.Floor);
            }
            finally { leds.SuspendPushes = false; }
            if (ok)
            {
                _evStageBytes = want.Wire; _evStageDir = dir;
                Interlocked.Increment(ref _evWrites[want.Counter]);
                _evHoldSlot = _evStageSlot;
                EvTouched();
            }
            else _evStageBytes = null;      // what the lent slot holds is no longer known
            return ok;
        }

        /// <summary>Give the lent slot back, then leave the wheel on
        /// <paramref name="stay"/> (a restore selects the slot it writes).
        /// False when it is still lent: the restore was not confirmed and the
        /// backup still holds the slot's own colors. It is tried again after
        /// <see cref="EvStageRetryMs"/>, and RestoreOwedSlots gives it back at
        /// exit if it never goes. Until then it stays ours, so nothing reads it
        /// as the user's and the per-frame give-back elsewhere leaves it alone
        /// (audit, 2026-12-06: forgetting it set that off on every frame).</summary>
        private bool EvStageRelease(RpmLedController leds, WheelLedChannel ch, int stay)
        {
            int slot = _evStageSlot;
            if (slot < 0) return true;
            string msg = null;
            bool ok, over;
            _evSelfThread = Thread.CurrentThread.ManagedThreadId;
            leds.SuspendPushes = true;
            try
            {
                ok = RestoreSlot(slot, out msg);
                // Not restored here, but no loan left either: settled elsewhere.
                over = ok || HeldBorrowedSlot() != slot;
                if (over && stay >= 1 && stay <= 9 && ch.KnownSelection != stay) ch.SelectPatternNow(stay, quiet: true);
            }
            finally { leds.SuspendPushes = false; _evSelfThread = 0; }

            if (!over)
            {
                _evStageReleaseRetryAtMs = EvNowMs() + EvStageRetryMs;
                EvSelectBack(leds, ch, stay, 5 + slot);
                EvLog($"giving CUSTOM {slot + 1} back was not confirmed ({msg ?? "no detail"}); it is still backed "
                    + "up, is tried again in 30 s, and goes back at exit.");
                return false;
            }
            _evStageReleaseRetryAtMs = 0;

            if (_evStageShowing) { _evStageShowing = false; _evOnWheel = null; }
            _evStageSlot = -1; _evStageBytes = null;
            // The slot is the user's again and holds their colors: nothing of
            // ours is left to send, and that restore should be saved.
            if (_evHoldSlot == slot) _evHoldSlot = -1;
            EvTouched();
            EvJournalStage(-1, 0);
            EvLog(ok ? $"gave CUSTOM {slot + 1} back."
                     : $"CUSTOM {slot + 1} had already been given back.");
            return true;
        }

        /// <summary>No event is showing. Decide whether the lent slot still has
        /// a job. Caller holds _evGate.</summary>
        private void EvStageHousekeep(RpmLedController leds, WheelLedChannel ch, int sel, bool live,
                                      long sinceTickMs, bool closing)
        {
            if (_evStageSlot < 0) return;
            // After a give-back that failed, not on every pass.
            bool mayTry = closing || EvNowMs() >= _evStageReleaseRetryAtMs;
            if (sel >= 5 && sel <= 9)
            {
                // The wheel is on one of the user's own slots, where an event
                // rewrites the slot instead. If it is the lent slot itself, its
                // own colors have to be back in it before anyone looks.
                if (mayTry) EvStageRelease(leds, ch, sel);
                return;
            }
            if (sel >= 1 && sel <= 4 && sel != _evStageHome)
            {
                _evStageHome = sel;                 // moved to another sweep
                EvJournalStage(_evStageSlot, sel);
            }
            // Driving has stopped. Only while the lights are ours to write: a
            // restore is three exchanges on the pipe a game's own force shares.
            if (mayTry && (closing || (!live && sinceTickMs >= EvStageIdleMs && PreviewSweepAllowed)))
            {
                // Asked of the wheel: in the idle seconds before this the user
                // may have picked another pattern on the base.
                // A CUSTOM pattern picked there is kept too; only an answer of
                // nothing at all falls back to the sweep the loan was made over.
                if (!closing) sel = EvLiveSelection(ch);
                EvStageRelease(leds, ch, sel >= 1 && sel <= 9 ? sel : _evStageHome);
            }
        }

        // ---------------------------------------------------------------------
        // Other writers
        // ---------------------------------------------------------------------

        /// <summary>Another writer (BorrowSlot, RestoreSlot) is about to write
        /// <paramref name="slot"/>. Until <see cref="EventLightsEndSlotWrite"/>
        /// the worker stands still, so it cannot put an event picture into the
        /// slot between that writer's steps: before it backs the slot up as the
        /// user's own colors, or over what it has just written (audit,
        /// 2026-12-06). A preview playing is stopped first.
        ///
        /// False, with nothing to end, on the engine's own thread (its own
        /// borrow and give-back).</summary>
        /// <param name="note">Settle what the engine believes about the slot
        /// now (BorrowSlot, which may read the slot next). False leaves that to
        /// <see cref="EventLightsNoteSlotWrite"/> just before the write
        /// (RestoreSlot, which may yet decide not to write).</param>
        /// <param name="homeSelection">The pattern the user has the wheel on, as
        /// the pickers see it: over a sweep with an event up, the sweep, not
        /// the lent slot. Taken before anything moves, for putting the wheel
        /// back after a give-back.</param>
        internal bool EventLightsBeginSlotWrite(int slot, bool note, bool aboutToRead,
                                               out bool fitToRead, out int homeSelection)
        {
            fitToRead = true; homeSelection = 0;
            if (_evSelfThread == Thread.CurrentThread.ManagedThreadId) return false;
            EventLightsEndPreview(wait: false);
            Interlocked.Increment(ref _evGateWaiters);
            bool waiting = true;
            try
            {
                lock (_evGate)
                {
                    Interlocked.Decrement(ref _evGateWaiters);
                    waiting = false;
                    homeSelection = EventHomeSelection(_rpmLeds?.Channel?.KnownSelection ?? 0);
                    if (note) fitToRead = EvNoteSlotLocked(slot, aboutToRead);
                    // Last, so a throw above leaves nothing begun that no one
                    // would end. The worker cannot run before it: we hold the gate.
                    _evHandOff.Begin(EvNowMs());
                }
            }
            finally { if (waiting) Interlocked.Decrement(ref _evGateWaiters); }
            return true;
        }

        /// <summary>The writer that began is done. Wakes the worker to look again.</summary>
        internal void EventLightsEndSlotWrite()
        {
            _evHandOff.End();
            _evSignal.Set();
        }

        /// <summary>For RestoreSlot, when it was not the engine's own: the
        /// restore's write selected the slot, so put the wheel back on the
        /// pattern it was on before (<paramref name="back"/>, taken by
        /// <see cref="EventLightsBeginSlotWrite"/>). A slot lent for an event
        /// over a sweep, given back by another path (the plugin switched Off,
        /// car matching switched off), left the wheel on that CUSTOM slot, and
        /// a wheel the user had dialed away from a borrowed slot was pulled
        /// back onto it (audit, 2026-12-06). Nothing is sent when the write did
        /// not move the wheel, or when the user was on that slot anyway.</summary>
        internal void EventLightsSelectBackAfterRestore(int slot, int back)
        {
            var ch = _rpmLeds?.Channel;
            if (ch == null || !ch.IsReady) return;
            if (back < 1 || back > 9 || back == 5 + slot) return;
            if (ch.KnownSelection != 5 + slot) return;
            if (!ch.SelectPatternNow(back, quiet: true))
                EvLog($"CUSTOM {slot + 1} was given back, but the wheel could not be put back on effect {back}.");
        }

        /// <summary>Stop a preview that is playing. It puts the slot's own
        /// colors back and gives the strip up within about one frame.</summary>
        /// <param name="wait">Return only once it has.</param>
        internal void EventLightsEndPreview(bool wait)
        {
            if (Volatile.Read(ref _evPreviewBusy) == 0) return;
            if (_evSelfThread == Thread.CurrentThread.ManagedThreadId) return;
            Interlocked.Increment(ref _evPreviewGen);
            if (wait) lock (_evGate) { }
        }

        /// <summary>Whether <paramref name="slot"/> may hold an event picture
        /// right now rather than its own colors: an event or a preview has
        /// written it, or it is lent to event colors (its own colors are then
        /// in the slot backup). For a reader that would keep what it finds as
        /// the slot's colors. Errs on yes when it cannot tell at once.</summary>
        internal bool EventLightsSlotMayHoldEventPicture(int slot)
        {
            if (_evStageSlot == slot) return true;
            if (Volatile.Read(ref _evPreviewBusy) > 0) return true;
            if (!Monitor.TryEnter(_evGate, 50)) return true;
            try { return _evOnWheel != null && !_evStageShowing && _evSlot == slot; }
            finally { Monitor.Exit(_evGate); }
        }

        /// <summary>Something else is about to write, or has just written, this
        /// slot (a pattern pick, a car load, a restore). Whatever we believed
        /// about it is void: forget it, so nothing stale is written back over
        /// the new colors, and let the worker look again.</summary>
        /// <param name="aboutToRead">The caller may be about to read the slot
        /// and keep what it finds as the user's original. If an event color is
        /// sitting in it, the rev colors go back first, or the event color
        /// would be what is kept.</param>
        /// <returns>False only when <paramref name="aboutToRead"/> was asked
        /// and the rev colors could not be put back: the slot still holds an
        /// event color and must not be read as anybody's original.</returns>
        internal bool EventLightsNoteSlotWrite(int slot, bool aboutToRead = false)
        {
            if (_evSelfThread == Thread.CurrentThread.ManagedThreadId) return true;   // our own borrow or restore
            // No shortcut for "never engaged" any more: a preview run before
            // any driving leaves state here too (audit, 2026-12-06).
            bool fit;
            lock (_evGate) fit = EvNoteSlotLocked(slot, aboutToRead);
            if (fit) _evSignal.Set();
            return fit;
        }

        /// <summary>The body of <see cref="EventLightsNoteSlotWrite"/>. Caller
        /// holds _evGate.</summary>
        private bool EvNoteSlotLocked(int slot, bool aboutToRead)
        {
            {
                // Whatever we would have sent this slot again is out of date,
                // and what the other writer puts there should be saved.
                if (_evHoldSlot == slot) _evHoldSlot = -1;
                if (_evOnWheel != null && !_evStageShowing && _evSlot == slot)
                {
                    if (aboutToRead)
                    {
                        var leds = _rpmLeds;
                        var ch = leds?.Channel;
                        // Kept, not forgotten, when this fails: the worker
                        // still knows what the slot is owed and tries again.
                        if (ch == null || !ch.IsReady || _evRev == null
                            || !EvWrite(leds, ch, _evSlot, _evRev.DirectionWire, _evRev.Rgb, EvCountBack))
                            return false;
                    }
                    EvForget();
                }
                if (_evStageSlot == slot)
                {
                    // The slot lent to us is being taken for something else or
                    // given back by another path. Either way the loan is no
                    // longer ours to manage; the backup file still stands
                    // behind the user's colors.
                    if (_evStageShowing) { _evStageShowing = false; _evOnWheel = null; }
                    _evStageSlot = -1; _evStageBytes = null;
                    EvJournalStage(-1, 0);
                }
            }
            return true;
        }

        // =====================================================================
        // Crash safety
        // =====================================================================

        private sealed class EvJournal
        {
            public string WheelId;
            // An event color written into one of the user's own slots.
            public int Slot = -1;
            public byte DirectionWire;
            public string RevHex;
            public List<string> EventHexes = new List<string>();
            // A slot lent for a sweep. Its colors are in the slot backup file;
            // this only remembers which sweep the wheel belongs on.
            public int StageSlot = -1;
            public int StageHome;
        }

        private static string EvJournalPath => Path.Combine(
            TfPaths.CommonRoot, "TrueforceForAll-Library", "lightsync-event-restore.json");

        private void EvJournalSave(EvJournal j)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(EvJournalPath));
            File.WriteAllText(EvJournalPath, JsonConvert.SerializeObject(j));
            _evJournal = j;
        }

        /// <summary>Keep on disk what the slot held before the event and which
        /// pictures we put over it. Written only when one of those is new, so
        /// a session normally costs a handful of small file writes rather than
        /// one per event.</summary>
        private void EvJournalNote(int slot, byte direction, byte[] revRgb, byte[] eventRgb)
        {
            try
            {
                string revHex = LightSlotBackupStore.ToHex(revRgb);
                string evHex = LightSlotBackupStore.ToHex(eventRgb);
                var j = _evJournal;
                bool same = j != null && j.Slot == slot && j.DirectionWire == direction && j.RevHex == revHex;
                if (same && j.EventHexes.Contains(evHex)) return;
                if (!same)
                {
                    var fresh = new EvJournal { WheelId = SlotWheelId, Slot = slot, DirectionWire = direction, RevHex = revHex };
                    if (j != null) { fresh.StageSlot = j.StageSlot; fresh.StageHome = j.StageHome; }
                    j = fresh;
                }
                j.EventHexes.Add(evHex);
                EvJournalSave(j);
            }
            catch (Exception ex)
            {
                EvLog("restore note not saved: " + ex.Message);
            }
        }

        /// <summary>Note which sweep the wheel belongs on while a slot is lent
        /// (slot -1 clears it). After a crash the slot backup puts the slot's
        /// colors back, which leaves the wheel sitting on that slot; this is
        /// what says where it should be instead.</summary>
        private void EvJournalStage(int slot, int home)
        {
            try
            {
                var j = _evJournal;
                if (j == null)
                {
                    if (slot < 0) return;
                    j = new EvJournal { WheelId = SlotWheelId };
                }
                if (j.StageSlot == slot && j.StageHome == home) return;
                j.StageSlot = slot; j.StageHome = home;
                EvJournalSave(j);
            }
            catch (Exception ex)
            {
                EvLog("restore note not saved: " + ex.Message);
            }
        }

        /// <summary>At launch, after the borrowed slots have been given back: a
        /// session that died with an event color on the wheel left a note
        /// behind. If one of the user's slots still holds one of the pictures
        /// that note lists, put its own colors back; anything else in the slot
        /// is somebody's deliberate change and is left alone. If a slot was
        /// lent for a sweep, put the wheel back on that sweep.
        ///
        /// When it cannot act yet (the plugin Off, the wheel not detected or
        /// not reachable, a read or write that failed) the note is kept and
        /// the worker tries again every 30 s. Until then no event color goes
        /// on, the note is not overwritten by this session's own, and a clean
        /// exit does not delete it. It used to be tried once at launch and then
        /// lost (audit, 2026-12-06).</summary>
        private void EventLightsRecoverAfterCrash()
        {
            // Under the gate: the launch task and the worker's retry can both
            // call this, and neither may run beside an event write.
            bool settled;
            lock (_evGate) settled = EvRecoverCore();
            if (!settled && !_evRecoverLogged)
            {
                _evRecoverLogged = true;
                EvLog("a note from a session that did not close cleanly is kept until the wheel can be checked; "
                    + "event colors wait until then.");
            }
            _evRecoverPending = !settled;
        }

        /// <summary>True when nothing is left for later: the note was acted on,
        /// there was none, or it belongs to another wheel.</summary>
        private bool EvRecoverCore()
        {
            try
            {
                string path = EvJournalPath;
                if (!File.Exists(path)) return true;
                if (MasterMode == TrueforceMasterMode.Off) return false;          // off means off; the note keeps
                var j = JsonConvert.DeserializeObject<EvJournal>(File.ReadAllText(path), SafeJson.Settings);
                if (j == null) { File.Delete(path); return true; }
                if (!string.Equals(j.WheelId, SlotWheelId, StringComparison.OrdinalIgnoreCase))
                    // Not detected yet: try again once it is. Another wheel: its
                    // note is left for when that wheel is back.
                    return WheelStatusState == WheelStatusKind.Detected;

                bool rewrite = j.EventHexes != null && !string.IsNullOrEmpty(j.RevHex)
                            && j.Slot >= 0 && j.Slot < WheelLedChannel.CustomSlotCount;
                bool stage = j.StageSlot >= 0 && j.StageSlot < WheelLedChannel.CustomSlotCount
                          && j.StageHome >= 1 && j.StageHome <= 4;
                if (!rewrite && !stage) { File.Delete(path); return true; }

                var ch = _rpmLeds?.Channel;
                if (ch == null || !EnsureLedChannelOpen()) return false;

                if (rewrite)
                {
                    WheelLedChannel.WheelLedSlot have;
                    if (!ch.TryReadSlot(j.Slot, out have) || have?.Rgb == null) return false;   // tried again later

                    string haveHex = LightSlotBackupStore.ToHex(have.Rgb);
                    if (!string.Equals(haveHex, j.RevHex, StringComparison.OrdinalIgnoreCase)
                        && j.EventHexes.Any(h => string.Equals(h, haveHex, StringComparison.OrdinalIgnoreCase)))
                    {
                        int sel = ch.KnownSelection;
                        bool ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                        {
                            Slot = (byte)j.Slot, DirectionWire = j.DirectionWire,
                            Rgb = LightSlotBackupStore.FromHex(j.RevHex),
                        }, 0);
                        if (!ok) return false;
                        if (sel >= 1 && sel <= 9 && sel != 5 + j.Slot) ch.SelectPatternNow(sel);
                        EvLog($"CUSTOM {j.Slot + 1} was left holding an event color by a session "
                            + "that did not close cleanly; its own colors are back.");
                    }
                }

                // The slot's colors came back through the slot backup, just
                // before this ran. That restore selects the slot, and so did
                // the event if it was up when the session died.
                if (stage && ch.KnownSelection == 5 + j.StageSlot && ch.SelectPatternNow(j.StageHome))
                    EvLog($"the wheel is back on built-in sweep {j.StageHome}, where it was before a session "
                        + "that did not close cleanly lent a slot to event colors.");

                File.Delete(path);
                return true;
            }
            catch (Exception ex)
            {
                // A note that cannot be read is no use to anyone, so it does not
                // hold event lighting up; it stays on disk for the log's sake.
                EvLog("launch check failed: " + ex.Message);
                return true;
            }
        }

        /// <summary>On exit, while the channel is still up: stop the worker,
        /// take any event color off, give the lent slot back, and clear the
        /// note the launch check reads.</summary>
        private void EventLightsShutdown()
        {
            try
            {
                // Closed first, under the lock that starts the worker, so no
                // late frame can start another one once this has looked.
                Thread t;
                lock (_evWorkerStartLock)
                {
                    _evClosed = true;
                    _evStop = true;
                    t = _evWorker;
                }
                // A preview holding the gate would make the Join below wait out
                // its full time; stopped first, it lets go within a frame.
                EventLightsEndPreview(wait: false);
                _evWant = null;
                _evSignal.Set();
                if (t != null) { try { t.Join(500); } catch { } }
                _evWorker = null;
                EventLightsApply(true);
                lock (_evGate)
                {
                    // Clean only with nothing of ours left on the wheel, no
                    // write-back still owed (_evOnWheel is kept until it is
                    // paid), and no earlier session's note waiting to be acted on.
                    if (_evOnWheel == null && _evStageSlot < 0 && !_evRecoverPending)
                    {
                        try { if (File.Exists(EvJournalPath)) File.Delete(EvJournalPath); } catch { }
                        _evJournal = null;
                    }
                }
                EventLightsLogCounts(0, true);
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] [EVENTLIGHT] shutdown: " + ex.Message);
            }
        }

        // =====================================================================
        // For the settings panel
        // =====================================================================

        /// <summary>Make an edit to the looks, the links or the per-car entries
        /// take effect on the next frame rather than within a quarter second.</summary>
        public void EventLightsInvalidate() => Interlocked.Exchange(ref _evResolveAtMs, 0);

        /// <summary>The look id the user entered for the active car, or null.</summary>
        public string CarEventLookId(string kind)
        {
            var s = Settings;
            if (s == null || string.IsNullOrEmpty(_activeGame) || string.IsNullOrEmpty(_activeCarId)) return null;
            var dict = kind == LightLook.KindRedline ? s.CarRedlineLook : s.CarPitLook;
            string id;
            return dict != null && dict.TryGetValue(_activeGame + "/" + _activeCarId, out id) ? id : null;
        }

        /// <summary>Set or clear (null) the active car's entry. False with no
        /// car to attach it to.</summary>
        public bool SetCarEventLook(string kind, string lookId)
        {
            var s = Settings;
            if (s == null || string.IsNullOrEmpty(_activeGame) || string.IsNullOrEmpty(_activeCarId)) return false;
            string key = _activeGame + "/" + _activeCarId;
            bool redline = kind == LightLook.KindRedline;
            var dict = redline ? s.CarRedlineLook : s.CarPitLook;
            if (dict == null)
            {
                dict = new Dictionary<string, string>();
                if (redline) s.CarRedlineLook = dict; else s.CarPitLook = dict;
            }
            if (string.IsNullOrEmpty(lookId)) dict.Remove(key); else dict[key] = lookId;
            PersistSettings();
            EventLightsInvalidate();
            return true;
        }

        /// <summary>Which look is in force for an event right now and where it
        /// came from, for the panel to say out loud. Null name means none.</summary>
        public void DescribeEventLook(string kind, out string name, out EventLookSource source)
        {
            var l = kind == LightLook.KindRedline ? _evRedlineLook : _evPitLook;
            name = l?.Name; source = l?.Source ?? EventLookSource.None;
        }

        /// <summary>Whether the look in force for this event is "the pattern's
        /// own colors, flashed", which has no name of its own for
        /// <see cref="DescribeEventLook"/> to give.</summary>
        public bool EventLookIsOwnFlash(string kind)
        {
            var l = kind == LightLook.KindRedline ? _evRedlineLook : _evPitLook;
            return l != null && l.Frames.Length == 0;
        }

        /// <summary>Why a preview could not run.</summary>
        public enum EventPreviewRefusal { None, Off, NoWheel, Unreachable, NotFree, NoSelection, NoLook }

        /// <summary>Play a look on the wheel for three seconds, through the same
        /// writes an event uses, then put everything back. For the editor: a
        /// look cannot otherwise be seen without driving to the event.</summary>
        public EventPreviewRefusal PreviewEventLook(string lookId)
        {
            var look = LightPatternStore.FindLook(LightPatterns, lookId);
            if (look == null) return EventPreviewRefusal.NoLook;
            float tr, tg, tb; EffectiveLedTrim(out tr, out tg, out tb);
            var f1 = EvMakeFrame(look.RgbHex, look.TrimExempt, tr, tg, tb, EvCountBack);
            var f2 = look.HasSecondFrame ? EvMakeFrame(look.RgbHex2, look.TrimExempt, tr, tg, tb, EvCountBack) : null;
            if (f1 == null) return EventPreviewRefusal.NoLook;
            return EvPreview(new EvPreviewPart { F1 = f1, F2 = f2, Blink = look.BlinkMs });
        }

        /// <summary>The same for a flag, exactly as it shows when it comes out.</summary>
        public EventPreviewRefusal PreviewEventFlag(EventFlag flag) => PreviewEventFlags(flag);

        /// <summary>Several flags, one after another in the order they are
        /// listed on the panel, in a single preview.</summary>
        public EventPreviewRefusal PreviewEventFlags(EventFlag flags)
        {
            float tr, tg, tb; EffectiveLedTrim(out tr, out tg, out tb);
            var parts = new List<EvPreviewPart>();
            foreach (var flag in new[] { EventFlag.Yellow, EventFlag.White, EventFlag.Meatball, EventFlag.Checkered })
            {
                if ((flags & flag) == 0) continue;
                var f1 = EvMakeFrame(EventFlagRules.Picture(flag, 0), false, tr, tg, tb, EvCountBack);
                if (f1 == null) continue;
                parts.Add(new EvPreviewPart
                {
                    F1 = f1,
                    F2 = EventFlagRules.TwoFrames(flag)
                        ? EvMakeFrame(EventFlagRules.Picture(flag, 1), false, tr, tg, tb, EvCountBack) : null,
                    Blink = EventFlagRules.StateMs,
                });
            }
            if (parts.Count == 0) return EventPreviewRefusal.NoLook;
            return EvPreview(parts.ToArray());
        }

        /// <summary>One thing to play in a preview: a picture, an optional
        /// second one, and how long each state lasts.</summary>
        private sealed class EvPreviewPart { public EvFrame F1, F2; public int Blink; }

        /// <summary>Same safety as the bench tests: only with no game, or with
        /// the rev lights ours to write; the strip is held for the duration.
        /// Over one of the user's own slots it rewrites that slot and writes
        /// its colors back; over a sweep it lends a slot the way an event
        /// does, and gives it straight back.</summary>
        private EventPreviewRefusal EvPreview(params EvPreviewPart[] parts)
        {
            if (parts == null || parts.Length == 0 || parts[0]?.F1 == null) return EventPreviewRefusal.NoLook;
            if (MasterMode == TrueforceMasterMode.Off) return EventPreviewRefusal.Off;
            var leds = _rpmLeds;
            var ch = leds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern) return EventPreviewRefusal.NoWheel;
            if (!PreviewSweepAllowed) return EventPreviewRefusal.NotFree;
            if (!EnsureLedChannelOpen()) return EventPreviewRefusal.Unreachable;
            int sel0 = ch.KnownSelection;
            if (sel0 < 1 || sel0 > 9) return EventPreviewRefusal.NoSelection;
            if (_evClosed) return EventPreviewRefusal.Off;

            // This preview replaces any still playing, and anything else that
            // needs the wheel stops it (EventLightsEndPreview). It used to hold
            // the gate for its whole run, so a pattern click meanwhile froze the
            // SimHub window for up to ten seconds (audit, 2026-12-06).
            int my = Interlocked.Increment(ref _evPreviewGen);
            Interlocked.Increment(ref _evPreviewBusy);
            Func<bool> go = () => Volatile.Read(ref _evPreviewGen) == my
                               && Volatile.Read(ref _evGateWaiters) == 0
                               && !_evClosed && MasterMode != TrueforceMasterMode.Off;
            try
            {
                System.Threading.Tasks.Task.Run(() => { try { EvPreviewRun(leds, ch, parts, go); }
                                                        finally { Interlocked.Decrement(ref _evPreviewBusy); } });
            }
            catch
            {
                Interlocked.Decrement(ref _evPreviewBusy);
                throw;
            }
            return EventPreviewRefusal.None;
        }

        private void EvPreviewRun(RpmLedController leds, WheelLedChannel ch, EvPreviewPart[] parts, Func<bool> go)
        {
            var first = parts[0].F1;
            {
                try
                {
                    lock (_evGate)
                    {
                        // A real event is showing, a write-back is still owed, a
                        // note from a crashed session is waiting, or another
                        // writer is at work: leave the wheel be.
                        if (!go() || _evOnWheel != null || _evStageShowing || _evRecoverPending
                            || _evHandOff.WriterActive(EvNowMs())) return;
                        // Asked of the wheel: the base's own menu may have moved it.
                        int sel = EvLiveSelection(ch);
                        if (sel < 1 || sel > 9) return;
                        // On the lent slot itself with no event up: it holds an
                        // event picture, not the user's colors, and is about to
                        // be given back.
                        if (sel == 5 + _evStageSlot) return;
                        int steps = ch.StripLength;
                        bool sweep = sel <= 4;
                        byte dir;
                        int slot = -1;
                        WheelLedChannel.WheelLedSlot rev = null;
                        bool lentHere = false, wrote = false;
                        // A bench test or another preview owns the strip.
                        if (!leds.TakeStripForBench(steps)) return;
                        bool strip = true;
                        try
                        {
                            if (sweep)
                            {
                                dir = BuiltinEffectDirectionWire(sel);
                                if (_evStageSlot < 0)
                                {
                                    if (!EvStageOpen(leds, ch, sel, dir, first)) return;
                                    lentHere = true;
                                }
                                else
                                {
                                    _evStageHome = sel;
                                    _evStageShowing = true;
                                    if (!EvStageWrite(leds, ch, dir, first))
                                    {
                                        _evStageShowing = false;
                                        EvSelectBack(leds, ch, sel, 5 + _evStageSlot);
                                        return;
                                    }
                                }
                                slot = _evStageSlot;
                            }
                            else
                            {
                                slot = sel - 5;
                                if (!ch.TryReadSlot(slot, out rev) || rev?.Rgb == null) return;
                                dir = rev.DirectionWire;
                                foreach (var part in parts)
                                {
                                    EvJournalNote(slot, dir, rev.Rgb, part.F1.Wire);
                                    if (part.F2 != null) EvJournalNote(slot, dir, rev.Rgb, part.F2.Wire);
                                }
                            }

                            for (int p = 0; p < parts.Length && go(); p++)
                            {
                                var f1 = parts[p].F1; var f2 = parts[p].F2; int blink = parts[p].Blink;
                                // Long enough to see it repeat: at least eight
                                // states, between three and six seconds. Several
                                // in a row (the flags) get a shorter turn each.
                                int stateMs = f2 != null ? EventLookRules.SwapMs(blink) : blink;
                                int runMs = parts.Length > 1 ? Math.Max(2400, Math.Min(4000, stateMs * 8))
                                                             : Math.Max(3000, Math.Min(6000, stateMs * 8));
                                int writes = 0, failed = 0, toggles = 0;
                                var sw = Stopwatch.StartNew();
                                // Over a sweep the very first picture is already
                                // in the lent slot: opening the loan wrote it.
                                int shown = sweep && p == 0 ? 0 : -1; bool wasLit = true;
                                bool stopped = false;
                                while (sw.ElapsedMilliseconds < runMs)
                                {
                                    if (!go()) { stopped = true; break; }
                                    int f; bool lit;
                                    EventLookRules.FrameAt(f2 != null, blink, sw.ElapsedMilliseconds, out f, out lit);
                                    if (f != shown)
                                    {
                                        var frame = f == 1 ? f2 : f1;
                                        wrote = true;
                                        bool ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                                        { Slot = (byte)slot, DirectionWire = dir, Rgb = frame.Wire },
                                            lit ? steps : 0, quiet: true);
                                        writes++; if (!ok) failed++;
                                        if (sweep) _evStageBytes = ok ? frame.Wire : null;
                                        shown = f;
                                    }
                                    if (lit != wasLit) { ch.SetLevel(lit ? steps : 0); wasLit = lit; toggles++; }
                                    Thread.Sleep(10);
                                }
                                // The writes themselves are kept out of the log, so
                                // this line is the only record of what a preview did.
                                EvLog($"preview{(parts.Length > 1 ? " " + (p + 1) + " of " + parts.Length : "")}: "
                                    + $"{(f2 != null ? "two pictures" : stateMs > 0 ? "one picture, flashing" : "one picture, steady")}, "
                                    + $"{stateMs} ms a state, {sw.ElapsedMilliseconds / 1000.0:0.0} s"
                                    + $"{(stopped ? " (stopped early: something else needed the wheel)" : "")}, "
                                    + $"over {(sweep ? "built-in sweep " + sel : "CUSTOM " + (slot + 1))}: "
                                    + $"{writes} picture changes written ({failed} failed), {toggles} on/off changes.");
                            }
                        }
                        finally
                        {
                            if (sweep)
                            {
                                if (_evStageShowing)
                                {
                                    // Sent even when believed there already: if every
                                    // write failed, the belief never moved but the
                                    // wheel may have.
                                    if (!ch.SelectPatternNow(sel, quiet: true, evenIfKnown: true))
                                        EvSelectBack(leds, ch, sel, 5 + _evStageSlot);
                                    _evStageShowing = false;
                                }
                                if (lentHere) EvStageRelease(leds, ch, sel);
                            }
                            else if (rev != null && wrote && !ch.TryWriteSlot(rev, 0, quiet: true))
                            {
                                // The slot may still hold a picture of the preview.
                                // The debt goes to the worker, which writes the
                                // colors back on its spaced retries; until then
                                // nothing reads the slot as its own, and the
                                // restore note written above is kept at exit.
                                // It used to be dropped here (audit, 2026-12-06).
                                _evRev = rev; _evSlot = slot; _evWheelBytes = null; _evOnWheel = EvUnknown;
                                _evBackFails = 1;
                                _evBackRetryAtMs = EvNowMs() + EventPutBackRules.RetryMs(1, false);
                                EvLog($"preview: CUSTOM {slot + 1} could not be given its own colors back; trying again.");
                                EnsureEventWorker();
                                _evSignal.Set();
                            }
                            if (strip) leds.ReleaseStripFromBench();
                        }
                    }
                }
                catch (Exception ex)
                {
                    EvLog("preview failed: " + ex.Message);
                }
            }
        }

        /// <summary>DEV (EVHOLD): turn the hold-off off or back on for this
        /// session, so a drive with it can be compared against one without.
        /// Returns the new state.</summary>
        public bool ToggleEventLightHoldOff()
        {
            _evHoldOffOn = !_evHoldOffOn;
            EvLog("hold-off " + (_evHoldOffOn ? "on" : "OFF for this session (dev code)"));
            return _evHoldOffOn;
        }

        /// <summary>True while the engine is running (a setting on, in a game,
        /// a wheel to follow). Only then has it resolved anything to describe.</summary>
        public bool EventLightsEngaged => _evEngaged;

        /// <summary>Whether there is a car to attach a per-car entry to.</summary>
        public bool HasActiveCarForLights
            => !string.IsNullOrEmpty(_activeGame) && !string.IsNullOrEmpty(_activeCarId);

        /// <summary>The key a per-car entry is filed under, or null with no
        /// car. For the panel to notice that the car has changed.</summary>
        public string ActiveCarKeyForLights
            => HasActiveCarForLights ? _activeGame + "/" + _activeCarId : null;

        /// <summary>Slot writes event lighting has made this session. Switches
        /// between a sweep and the lent slot are not slot writes and are not
        /// in this figure; the log has them.</summary>
        public long EventLightWritesThisSession =>
            Interlocked.Read(ref _evWrites[EvCountRedline]) + Interlocked.Read(ref _evWrites[EvCountPit])
          + Interlocked.Read(ref _evWrites[EvCountFlag]) + Interlocked.Read(ref _evWrites[EvCountBack]);
    }
}
