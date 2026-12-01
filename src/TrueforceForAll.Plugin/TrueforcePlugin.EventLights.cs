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
//   * the redline must hold for most of a blink before its color goes on, so
//     a tap of the limiter on the way to an upshift writes nothing;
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
        private long _evPitOnSince, _evPitOffSince, _evPitActiveSince;
        private bool _evPitActive;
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
        // The hold-off: the slot that holds colors of ours (-1 when none
        // does); when we last sent the wheel anything it would save; and
        // whether it is holding a change of ours it has not saved yet.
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
            bool enabled = (looksOn || carOn || flagMask != EventFlag.None) && barFree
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
            EvHold(redline, now, dwell, EventLookRules.RedlineReleaseMs,
                   ref _evRedlineOnSince, ref _evRedlineOffSince, ref _evRedlineActive, ref _evRedlineActiveSince);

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
                if (_evPitActive && pit != null)
                {
                    EventLookRules.FrameAt(pit.Frames.Length > 1, pit.BlinkMs, now - _evPitActiveSince, out f, out lit);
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
            _evRedlineOnSince = _evRedlineOffSince = 0; _evRedlineActive = false;
            _evPitOnSince = _evPitOffSince = 0; _evPitActive = false;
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
        /// being gone for <paramref name="releaseMs"/>.</summary>
        private static void EvHold(bool on, long now, int dwellMs, int releaseMs,
                                   ref long onSince, ref long offSince, ref bool active, ref long activeSince)
        {
            if (on)
            {
                offSince = 0;
                if (onSince == 0) onSince = now;
                if (!active && now - onSince >= dwellMs) { active = true; activeSince = now; }
            }
            else
            {
                onSince = 0;
                if (!active) return;
                if (offSince == 0) offSince = now;
                if (now - offSince >= releaseMs) active = false;
            }
        }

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
            EvLog($"slot writes this session: {total} (redline {r}, pit limiter {p}, flags {f}, rev colors put back {b}); "
                + $"pattern switches over a built-in sweep: {sw}; hold-off refreshes: {hold}; "
                + $"saves to the wheel's permanent memory, estimated from the quiet gaps: {saves}");
        }

        // =====================================================================
        // Worker
        // =====================================================================

        private void EnsureEventWorker()
        {
            if (_evWorker != null) return;
            lock (_evGate)
            {
                if (_evWorker != null) return;
                _evStop = false;
                _evWorker = new Thread(() =>
                {
                    while (!_evStop)
                    {
                        _evSignal.WaitOne(1000);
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
            if (ch == null || !ch.IsReady) return;

            lock (_evGate)
            {
                long now = EvNowMs();
                long lastTick = Interlocked.Read(ref _evTickMs);
                bool live = !closing && now - lastTick < EvTickStaleMs;
                var want = live ? _evWant : null;
                int sel = ch.KnownSelection;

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
                        if (!EvSwitch(leds, ch, _evStageHome)) return;      // tried again on the next pass
                        _evStageShowing = false; _evOnWheel = null;
                        sel = ch.KnownSelection;
                    }
                    else
                    {
                        // Another frame of the same event, or another event.
                        if (!ReferenceEquals(want, _evOnWheel) && EvStageWrite(leds, ch, _evStageDir, want))
                            _evOnWheel = want;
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
                        // the slot, select what the wheel had moved to.
                        EvWrite(leds, ch, _evSlot, _evRev.DirectionWire, _evRev.Rgb, EvCountBack);
                        if (sel >= 1 && sel <= 9) ch.SelectPatternNow(sel, quiet: true);
                        EvForget();
                    }
                    else if (want == null)
                    {
                        // The event is over: the rev colors go back.
                        if (!EvWrite(leds, ch, _evSlot, _evRev.DirectionWire, _evRev.Rgb, EvCountBack)) return;
                        EvForget();
                    }
                    else
                    {
                        if (!ReferenceEquals(want, _evOnWheel)
                            && EvWrite(leds, ch, _evSlot, _evRev.DirectionWire, want.Wire, want.Counter))
                            _evOnWheel = want;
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
                        EvStageRelease(leds, ch, sel);
                        if (ch.KnownSelection != sel) return;
                    }
                    int slot = sel - 5;
                    WheelLedChannel.WheelLedSlot rev;
                    if (!ch.TryReadSlot(slot, out rev, quiet: true) || rev?.Rgb == null
                        || rev.Rgb.Length < WheelLedChannel.LedCount * 3)
                    {
                        if (!_evReadWarned)
                        {
                            _evReadWarned = true;
                            EvLog($"CUSTOM {slot + 1} could not be read, so no event color was written.");
                        }
                        return;     // never write over a slot whose colors we could not capture
                    }
                    _evReadWarned = false;
                    _evRev = rev; _evSlot = slot; _evWheelBytes = rev.Rgb;
                    if (!EvWrite(leds, ch, slot, rev.DirectionWire, want.Wire, want.Counter)) { EvForget(); return; }
                    _evOnWheel = want;
                    return;
                }

                EvStageShow(leds, ch, sel, want, now);
            }
        }

        private void EvForget()
        {
            _evOnWheel = null; _evRev = null; _evSlot = -1; _evWheelBytes = null;
        }

        /// <summary>Write a picture into one of the user's own slots, unless the
        /// slot already holds exactly that. Caller holds _evGate.</summary>
        private bool EvWrite(RpmLedController leds, WheelLedChannel ch, int slot, byte direction,
                             byte[] rgb, int counter)
        {
            if (_evWheelBytes != null && _evWheelBytes.Length == rgb.Length && _evWheelBytes.SequenceEqual(rgb))
                return true;

            // Before the wheel is touched: enough on disk to put the slot right
            // at the next launch if this session dies with an event color on it.
            if (counter != EvCountBack && _evRev != null) EvJournalNote(slot, direction, _evRev.Rgb, rgb);

            bool ok;
            leds.SuspendPushes = true;
            try
            {
                ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                { Slot = (byte)slot, DirectionWire = direction, Rgb = rgb }, -1, quiet: true);
            }
            finally { leds.SuspendPushes = false; }

            if (ok)
            {
                _evWheelBytes = rgb;
                Interlocked.Increment(ref _evWrites[counter]);
                _evHoldSlot = slot;
                EvTouched();
            }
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

            if (_evStageHome != home)
            {
                _evStageHome = home;
                EvJournalStage(_evStageSlot, home);
            }
            _evStageShowing = true;     // before the wheel moves, so nobody reads the move as the user's
            bool same = _evStageDir == dir && _evStageBytes != null && _evStageBytes.SequenceEqual(want.Wire);
            bool ok = same ? EvSwitch(leds, ch, 5 + _evStageSlot) : EvStageWrite(leds, ch, dir, want);
            if (ok) _evOnWheel = want; else _evStageShowing = false;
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
                ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                { Slot = (byte)_evStageSlot, DirectionWire = dir, Rgb = want.Wire }, -1, quiet: true);
            }
            finally { leds.SuspendPushes = false; }
            if (ok)
            {
                _evStageBytes = want.Wire; _evStageDir = dir;
                Interlocked.Increment(ref _evWrites[want.Counter]);
                _evHoldSlot = _evStageSlot;
                EvTouched();
            }
            return ok;
        }

        /// <summary>Give the lent slot back, then leave the wheel on
        /// <paramref name="stay"/> (a restore selects the slot it writes).</summary>
        private void EvStageRelease(RpmLedController leds, WheelLedChannel ch, int stay)
        {
            int slot = _evStageSlot;
            if (slot < 0) return;
            string msg = null;
            bool ok;
            _evSelfThread = Thread.CurrentThread.ManagedThreadId;
            leds.SuspendPushes = true;
            try
            {
                ok = RestoreSlot(slot, out msg);
                if (stay >= 1 && stay <= 9 && ch.KnownSelection != stay) ch.SelectPatternNow(stay, quiet: true);
            }
            finally { leds.SuspendPushes = false; _evSelfThread = 0; }

            if (_evStageShowing) { _evStageShowing = false; _evOnWheel = null; }
            _evStageSlot = -1; _evStageBytes = null;
            // The slot is the user's again and holds their colors: nothing of
            // ours is left to send, and that restore should be saved.
            if (_evHoldSlot == slot) _evHoldSlot = -1;
            EvTouched();
            EvJournalStage(-1, 0);
            EvLog(ok ? $"gave CUSTOM {slot + 1} back."
                     : $"giving CUSTOM {slot + 1} back was not confirmed ({msg ?? "no detail"}); "
                       + "it is still backed up and goes back at exit.");
        }

        /// <summary>No event is showing. Decide whether the lent slot still has
        /// a job. Caller holds _evGate.</summary>
        private void EvStageHousekeep(RpmLedController leds, WheelLedChannel ch, int sel, bool live,
                                      long sinceTickMs, bool closing)
        {
            if (_evStageSlot < 0) return;
            if (sel >= 5 && sel <= 9)
            {
                // The wheel is on one of the user's own slots, where an event
                // rewrites the slot instead. If it is the lent slot itself, its
                // own colors have to be back in it before anyone looks.
                EvStageRelease(leds, ch, sel);
                return;
            }
            if (sel >= 1 && sel <= 4 && sel != _evStageHome)
            {
                _evStageHome = sel;                 // moved to another sweep
                EvJournalStage(_evStageSlot, sel);
            }
            // Driving has stopped. Only while the lights are ours to write: a
            // restore is three exchanges on the pipe a game's own force shares.
            if (closing || (!live && sinceTickMs >= EvStageIdleMs && PreviewSweepAllowed))
                EvStageRelease(leds, ch, sel >= 1 && sel <= 4 ? sel : _evStageHome);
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
            if (_evWorker == null) return true;     // never engaged: one field read
            if (_evSelfThread == Thread.CurrentThread.ManagedThreadId) return true;   // our own borrow or restore
            lock (_evGate)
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
            _evSignal.Set();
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
        /// lent for a sweep, put the wheel back on that sweep.</summary>
        private void EventLightsRecoverAfterCrash()
        {
            try
            {
                string path = EvJournalPath;
                if (!File.Exists(path)) return;
                if (MasterMode == TrueforceMasterMode.Off) return;          // off means off; the note keeps
                var j = JsonConvert.DeserializeObject<EvJournal>(File.ReadAllText(path), SafeJson.Settings);
                if (j == null) { File.Delete(path); return; }
                if (!string.Equals(j.WheelId, SlotWheelId, StringComparison.OrdinalIgnoreCase)) return;

                bool rewrite = j.EventHexes != null && !string.IsNullOrEmpty(j.RevHex)
                            && j.Slot >= 0 && j.Slot < WheelLedChannel.CustomSlotCount;
                bool stage = j.StageSlot >= 0 && j.StageSlot < WheelLedChannel.CustomSlotCount
                          && j.StageHome >= 1 && j.StageHome <= 4;
                if (!rewrite && !stage) { File.Delete(path); return; }

                var ch = _rpmLeds?.Channel;
                if (ch == null || !EnsureLedChannelOpen()) return;

                if (rewrite)
                {
                    WheelLedChannel.WheelLedSlot have;
                    if (!ch.TryReadSlot(j.Slot, out have) || have?.Rgb == null) return;   // try again next launch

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
                        if (!ok) return;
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
            }
            catch (Exception ex)
            {
                EvLog("launch check failed: " + ex.Message);
            }
        }

        /// <summary>On exit, while the channel is still up: stop the worker,
        /// take any event color off, give the lent slot back, and clear the
        /// note the launch check reads.</summary>
        private void EventLightsShutdown()
        {
            try
            {
                _evWant = null;
                _evStop = true;
                _evSignal.Set();
                var t = _evWorker;
                if (t != null) { try { t.Join(500); } catch { } }
                _evWorker = null;       // a plugin restart in the same process starts a fresh one
                EventLightsApply(true);
                bool clean;
                lock (_evGate) clean = _evOnWheel == null && _evStageSlot < 0;
                if (clean)
                {
                    try { if (File.Exists(EvJournalPath)) File.Delete(EvJournalPath); } catch { }
                    _evJournal = null;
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
            var first = parts[0].F1;
            if (MasterMode == TrueforceMasterMode.Off) return EventPreviewRefusal.Off;
            var leds = _rpmLeds;
            var ch = leds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern) return EventPreviewRefusal.NoWheel;
            if (!PreviewSweepAllowed) return EventPreviewRefusal.NotFree;
            if (!EnsureLedChannelOpen()) return EventPreviewRefusal.Unreachable;
            int sel0 = ch.KnownSelection;
            if (sel0 < 1 || sel0 > 9) return EventPreviewRefusal.NoSelection;

            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    lock (_evGate)
                    {
                        if (_evOnWheel != null || _evStageShowing) return;      // a real event is showing: leave it be
                        int sel = ch.KnownSelection;
                        if (sel < 1 || sel > 9) return;
                        int steps = ch.StripLength;
                        bool sweep = sel <= 4;
                        byte dir;
                        int slot;
                        WheelLedChannel.WheelLedSlot rev = null;
                        bool lentHere = false;
                        bool strip = leds.TakeStripForBench(steps);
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
                                    if (!EvStageWrite(leds, ch, dir, first)) { _evStageShowing = false; return; }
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

                            for (int p = 0; p < parts.Length; p++)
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
                                while (sw.ElapsedMilliseconds < runMs)
                                {
                                    int f; bool lit;
                                    EventLookRules.FrameAt(f2 != null, blink, sw.ElapsedMilliseconds, out f, out lit);
                                    if (f != shown)
                                    {
                                        var frame = f == 1 ? f2 : f1;
                                        bool ok = ch.TryWriteSlot(new WheelLedChannel.WheelLedSlot
                                        { Slot = (byte)slot, DirectionWire = dir, Rgb = frame.Wire },
                                            lit ? steps : 0, quiet: true);
                                        writes++; if (!ok) failed++;
                                        if (sweep) _evStageBytes = frame.Wire;
                                        shown = f;
                                    }
                                    if (lit != wasLit) { ch.SetLevel(lit ? steps : 0); wasLit = lit; toggles++; }
                                    Thread.Sleep(10);
                                }
                                // The writes themselves are kept out of the log, so
                                // this line is the only record of what a preview did.
                                EvLog($"preview{(parts.Length > 1 ? " " + (p + 1) + " of " + parts.Length : "")}: "
                                    + $"{(f2 != null ? "two pictures" : stateMs > 0 ? "one picture, flashing" : "one picture, steady")}, "
                                    + $"{stateMs} ms a state, {runMs / 1000.0:0.0} s, over {(sweep ? "built-in sweep " + sel : "CUSTOM " + (slot + 1))}: "
                                    + $"{writes} picture changes written ({failed} failed), {toggles} on/off changes.");
                            }
                        }
                        finally
                        {
                            if (sweep)
                            {
                                if (_evStageShowing)
                                {
                                    ch.SelectPatternNow(sel, quiet: true);
                                    _evStageShowing = false;
                                }
                                if (lentHere) EvStageRelease(leds, ch, sel);
                            }
                            else if (rev != null) ch.TryWriteSlot(rev, 0, quiet: true);
                            if (strip) leds.ReleaseStripFromBench();
                        }
                    }
                }
                catch (Exception ex)
                {
                    EvLog("preview failed: " + ex.Message);
                }
            });
            return EventPreviewRefusal.None;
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
