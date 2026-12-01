// FLASHTEST: the on-wheel test for event lighting (a redline flash in its
// own color, a pit-limiter pattern, a flag). The wheel's live bar only takes
// a count of LEDs lit; the colors live in the selected LIGHTSYNC slot. So a
// color that appears for an event reaches the wheel one of three ways, and
// this test runs them under the same conditions so they can be compared
// (owner, 2026-11-29):
//
//   Rewrite (one slot)  rewrite the slot the wheel is showing: event colors
//                       in, then its own colors back. The owner's preference,
//                       because it touches one slot.
//   Switch (two slots)  keep the event colors in a second slot, written once,
//                       and switch the wheel between the two.
//   Switch (built-in sweep and one slot)
//                       the same, but the wheel's own look is one of the four
//                       built-in sweeps. A sweep has no colors to rewrite, so
//                       this is the only way an event color can show over one,
//                       and the pass says whether the wheel changes cleanly
//                       between a sweep and a slot. From one of the user's
//                       own patterns the test puts the wheel on sweep 1 for
//                       this pass and back afterwards; from a sweep, the
//                       second pass already is this one.
//
// One code runs everything, unattended: each method at holds of 1000, 300,
// 185, 100 and 0 ms (0 = back to back; published redline blinks run 100 to
// 500 ms a state), twelve changes per hold between the wheel's own look and
// all blue, a quiet second between holds. Every change is timed, and the
// force stream's own packet count is read around it: a change that holds up
// the stream shows as the stream falling behind, measured, with nobody at the
// wheel. What the wheel then does with the force is felt, not measured: at
// the desk the test holds a steady push on the rim for the whole run (the
// same route Telemetry FFB uses, with no game force on the pipe the lights
// share), and the owner feels for a blip.
//
// The report gives, per method and hold: median and slowest change, failures,
// and how far the force stream fell behind, plus one slot read's round trip
// as the yardstick (a rewrite is three round trips, a switch two; a rewrite
// far slower than that hints the wheel stores the slot before it answers).
//
// Safety:
//   * Refuses unless the lights are ours to write: nothing being played, or
//     the rev-lights gate open. Re-checked before every change; a closed gate
//     stops the run and leaves the put-back to the normal paths.
//   * Every slot is backed up through BorrowSlot before its first write, so a
//     crash mid-run is repaid at the next launch like any other loan. A loan
//     this run opened is closed with RestoreSlot (verified read-back); one
//     that was already open gets the bytes we read back, raw.
//   * The push runs on a lease the test thread renews: if the thread dies,
//     the push ends by itself within three seconds. It ramps in and out over
//     half a second, and never runs with a game going.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        private int _flashTestRunning;   // 1 while FLASHTEST runs

        private static readonly int[] FlashTestHoldsMs = { 1000, 300, 185, 100, 0 };
        private const int FlashTestChangesPerHold = 12;  // even: each hold starts and ends on the wheel's own look
        private const int FlashTestCountdownS     = 10;  // in a car only: time to get back in
        private const int FlashTestQuietMs        = 1000;
        private const int FlashTestTrailMs        = 25;  // stream window kept open after a change
        private const float FlashPushFraction     = 0.25f;
        private const double FlashPushRampSec     = 0.5;

        // Desk push. Start 0 = off.
        private long _flashPushStartTicks, _flashPushStopTicks, _flashPushLeaseTicks;
        private int _flashPushLsb;

        /// <summary>The push owns the stream, so the force pipeline's pause and
        /// focus releases stand aside the way they do for FXTEST. Without this
        /// the push never reached the wheel: with no game the always-attached
        /// SimHub fallback source reads "paused", and the release returned
        /// before the push was ever added (rig, 2026-11-29).</summary>
        private bool FlashPushOwnsStream => Interlocked.Read(ref _flashPushStartTicks) != 0;

        private sealed class FlashHoldResult
        {
            public int HoldMs;
            public readonly List<double> ChangeMs = new List<double>();
            public int Failures;
            public double WorstBehindMs;
            // Rewrite only: the slot read back after each change and compared
            // byte for byte with what was sent. Answers "did the wheel really
            // take every change" at speeds the eye cannot follow.
            public int Readbacks, ReadbackWrong;
        }

        private sealed class FlashMethodResult
        {
            public string Title;
            public string Short;     // the name used in the one-line summary
            public bool Switch;
            public int TargetSlot;
            public double ReadMs, SetupMs;
            public readonly List<FlashHoldResult> Holds = new List<FlashHoldResult>();
            public string Skipped, PutBack;
            public bool Aborted;
        }

        /// <summary>Start FLASHTEST. Returns null once the run has started, or
        /// why it could not. <paramref name="status"/> carries progress;
        /// <paramref name="finished"/> gets (full report, one-line summary,
        /// whether a dialog suits: true at the desk, false in a car, where a
        /// dialog would take focus from the game). Both are called from a
        /// background thread.</summary>
        public string StartFlashTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!PreviewSweepAllowed)
                return "the rev lights are not ours to write right now. In a game that needs "
                     + "Telemetry FFB on (the game's own force on the wheel would be cut); "
                     + "with no game running it always works";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";

            int home = ch.KnownSelection;
            if (home < 1 || home > 9)
                return "the wheel has not said which pattern it is showing yet. "
                     + "Pick one on the LIGHTSYNC tab first";

            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunFlashTest(home, status, finished); }
                catch (Exception ex)
                {
                    StopFlashPushNow();
                    SimHub.Logging.Current.Info("[TF4ALL] [FLASHTEST] failed: " + ex);
                    try { finished?.Invoke("The test failed: " + ex.Message + ". See SimHub.txt.", "FLASHTEST failed: " + ex.Message, false); } catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL flash test" };
            t.Start();
            return null;
        }

        private static void FlashLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [FLASHTEST] " + m);

        private void RunFlashTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("FLASHTEST: " + m); } catch { } };
            Action<string, string> finish = (report, summary) =>
            {
                FlashLog(summary);
                try { finished?.Invoke(report, summary, NothingIsPlaying); } catch { }
            };
            var ch = _rpmLeds?.Channel;
            Func<bool> gateOpen = () => ch != null && ch.IsReady
                                     && MasterMode != TrueforceMasterMode.Off
                                     && PreviewSweepAllowed;

            // At the desk (no game at all) it runs straight away. The countdown
            // is only for getting back into a car.
            bool atDesk = NothingIsPlaying;
            if (!atDesk)
            {
                for (int s = FlashTestCountdownS; s > 0; s--)
                {
                    say("starts in " + s + " s. Get back in the car (Telemetry FFB on, revs up so part of "
                        + "the bar is lit) and watch the rim, the base screen and the force. About a minute and a half.");
                    Thread.Sleep(1000);
                }
            }
            if (!gateOpen())
            {
                finish("Nothing was written: the rev lights were not ours to write when the test began "
                       + "(paused, or the game's own force on the wheel).",
                       "FLASHTEST stopped before writing anything: the rev lights were not ours to write.");
                return;
            }
            if (ch.KnownSelection != home)
            {
                finish("Nothing was written: the wheel changed pattern during the countdown.",
                       "FLASHTEST stopped before writing anything: the wheel changed pattern.");
                return;
            }

            // The strip has to be lit full or neither method shows. At the desk
            // the test takes the strip outright: with no game the controller's
            // last level is never released, so "is something driving the bar"
            // reads yes from a stale level (rig, 2026-11-29: only the two outer
            // LEDs lit). In a car the live bar is the real case and keeps its
            // level; only an undriven bar is lit for the run.
            bool benchStrip = atDesk && _rpmLeds.TakeStripForBench(ch.StripLength);
            bool litForTest = !benchStrip && !_rpmLeds.IsDriving;
            if (litForTest) ch.SetLevel(ch.StripLength);

            bool pushing = false;
            int pushSeenLsb = 0;   // what the force stream carried once the push settled
            double rate = 0;   // force-stream packets per ms, 0 = not measurable
            var results = new List<FlashMethodResult>();
            try
            {
                if (atDesk && StartFlashPush())
                {
                    pushing = true;
                    say("pushing the rim one way. Hold it against the push and feel for any blip.");
                    SleepRenewing(1500);   // ramp in and settle before anything is measured
                    // Check the push is really on the stream rather than trusting
                    // that it was asked for: the first run asked and nothing
                    // arrived, and only the owner's hands could tell.
                    pushSeenLsb = _device?.LastFfbTarget ?? 0;
                }

                // The stream's own pace over a quiet second is the reference
                // every change is measured against.
                rate = MeasureStreamRate(1000);
                FlashLog($"start: home effect {home}, at desk {atDesk}, push {pushing} ({_flashPushLsb} lsb asked, "
                         + $"{pushSeenLsb} on the stream), "
                         + $"stream {rate:0.000} packets/ms, strip held by the test {benchStrip}, "
                         + $"bar lit for the test {litForTest}, mode {MasterMode}, force mode {_forceMode}");

                bool aborted = false;
                if (home >= 5)
                {
                    var r = RunFlashMethod(false, home, rate, gateOpen, say);
                    results.Add(r);
                    aborted = r.Aborted;
                }
                else
                {
                    results.Add(new FlashMethodResult
                    {
                        Title = "Rewrite (one slot)",
                        Skipped = "skipped: the wheel is on a built-in sweep, which has no colors to rewrite. "
                                + "Pick one of your own patterns to test this method.",
                    });
                }
                if (!aborted)
                {
                    var r = RunFlashMethod(true, home, rate, gateOpen, say);
                    results.Add(r);
                    aborted = r.Aborted;
                }
                // Over a built-in sweep. From a sweep the pass above already
                // was that; from one of the user's own patterns it is run on
                // sweep 1, and the wheel goes back to the pattern after.
                if (!aborted && home >= 5)
                    results.Add(RunFlashMethod(true, home, rate, gateOpen, say, sweep: 1));
            }
            finally
            {
                if (pushing) StopFlashPush();
                if (benchStrip) _rpmLeds.ReleaseStripFromBench();
                else if (litForTest && ch.IsReady && !_rpmLeds.IsDriving) ch.Clear();
            }

            string summary;
            bool pushArrived = pushing && Math.Abs(pushSeenLsb) >= _flashPushLsb / 2;
            string report = BuildFlashReport(results, home, atDesk, pushing, pushArrived, pushSeenLsb, rate, out summary);
            foreach (var line in report.Split('\n')) FlashLog(line.TrimEnd('\r'));
            finish(report, summary);
        }

        /// <param name="sweep">For a switch only: 1-4 makes the wheel's own
        /// look that built-in sweep for this pass instead of what it is
        /// showing, and the wheel goes back to <paramref name="home"/> at
        /// the end. 0 = switch from what the wheel is showing.</param>
        private FlashMethodResult RunFlashMethod(bool switchSlots, int home, double rate,
                                                 Func<bool> gateOpen, Action<string> say, int sweep = 0)
        {
            var ch = _rpmLeds.Channel;
            // The wheel's own look for this pass: what blue alternates with.
            int own0 = switchSlots && sweep >= 1 && sweep <= 4 ? sweep : home;
            bool overSweep = switchSlots && own0 <= 4;
            var r = new FlashMethodResult
            {
                Switch = switchSlots,
                Title = overSweep ? "Switch (built-in sweep and one slot)"
                      : switchSlots ? "Switch (two slots)" : "Rewrite (one slot)",
                Short = overSweep ? "switch over a sweep" : switchSlots ? "switch" : "rewrite",
            };
            // The slot this method writes colors into: the showing one for a
            // rewrite; for a switch a second one (CUSTOM 5, or CUSTOM 4 when the
            // wheel is showing 5). Slots are 0-based here, effects 5-9.
            int target = switchSlots ? (home == 9 ? 3 : 4) : home - 5;
            r.TargetSlot = target;
            say(r.Title + ": getting ready.");

            // The yardstick, and the bytes to put back.
            var reads = new List<double>();
            WheelLedChannel.WheelLedSlot own = null;
            for (int i = 0; i < 3; i++)
            {
                RenewFlashPush();
                var swr = Stopwatch.StartNew();
                WheelLedChannel.WheelLedSlot cfg;
                bool okRead = ch.TryReadSlot(target, out cfg);
                swr.Stop();
                if (!okRead || cfg?.Rgb == null)
                {
                    r.Skipped = $"skipped: could not read CUSTOM {target + 1}. Nothing was written.";
                    return r;
                }
                own = cfg;
                reads.Add(swr.Elapsed.TotalMilliseconds);
            }
            r.ReadMs = Median(reads);

            bool loanWasOpen;
            {
                var store = SlotBackups;
                var map = store.Load();
                if (store.LastLoadCorrupt)
                {
                    r.Skipped = "skipped: the slot backup file could not be read. Nothing was written.";
                    return r;
                }
                string key;
                var entry = LightSlotBackupStore.Find(map, SlotWheelId, target, out key);
                loanWasOpen = entry != null && !entry.Restored;
            }

            var blue = new WheelLedChannel.WheelLedSlot
            {
                Slot = (byte)target,
                DirectionWire = own.DirectionWire,
                Rgb = new byte[WheelLedChannel.LedCount * 3],
            };
            for (int i = 0; i < WheelLedChannel.LedCount; i++) blue.Rgb[i * 3 + 2] = 0xFF;

            // First write through the normal borrow, which commits the backup to
            // disk before the wheel is touched. Timed on its own: it includes
            // that file work. For a switch it also selects the blue slot.
            if (!gateOpen()) { r.Aborted = true; r.Skipped = "skipped: the rev lights stopped being ours to write."; return r; }
            string borrowMsg;
            var swb = Stopwatch.StartNew();
            bool borrowed = BorrowSlot(blue, out borrowMsg, rawColors: true);
            swb.Stop();
            r.SetupMs = swb.Elapsed.TotalMilliseconds;
            if (!borrowed)
            {
                r.Skipped = "skipped: the first write did not land (" + (borrowMsg ?? "no detail") + "). Nothing else was written.";
                return r;
            }
            bool loanOpened = !loanWasOpen;
            FlashLog($"{r.Title}: CUSTOM {target + 1}, own colors {LightSlotBackupStore.ToHex(own.Rgb)} "
                     + $"direction {own.DirectionWire}, first write {r.SetupMs:0.0} ms, loan already open {loanWasOpen}");

            // Back to the wheel's own look before the timed holds (untimed).
            bool ok0 = switchSlots ? ch.SelectPatternNow(own0) : ch.TryWriteSlot(own);
            bool onBlue = !ok0;
            SleepRenewing(FlashTestQuietMs);

            foreach (int hold in FlashTestHoldsMs)
            {
                var h = new FlashHoldResult { HoldMs = hold };
                r.Holds.Add(h);
                for (int n = 1; n <= FlashTestChangesPerHold; n++)
                {
                    if (!gateOpen()) { r.Aborted = true; break; }
                    RenewFlashPush();
                    bool toBlue = n % 2 == 1;

                    var dev = _device;
                    long p0 = dev?.PacketsSent ?? 0;
                    var sw = Stopwatch.StartNew();
                    // quiet: the same calls event lighting makes, so the times
                    // are the ones it will see and the log is not filled.
                    bool ok = switchSlots
                        ? ch.SelectPatternNow(toBlue ? 5 + target : own0, quiet: true)
                        : ch.TryWriteSlot(toBlue ? blue : own, -1, quiet: true);
                    double changeMs = sw.Elapsed.TotalMilliseconds;
                    // Keep the window open a little past the change, so a stall
                    // that outlasts the call is still counted. Taken out of the
                    // hold, so back to back stays back to back.
                    int trail = Math.Min(FlashTestTrailMs, hold);
                    if (trail > 0) Thread.Sleep(trail);
                    double windowMs = sw.Elapsed.TotalMilliseconds;
                    long p1 = dev?.PacketsSent ?? 0;

                    h.ChangeMs.Add(changeMs);
                    if (ok) onBlue = toBlue; else h.Failures++;
                    double behind = 0;
                    if (rate > 0 && dev != null)
                    {
                        behind = (rate * windowMs - (p1 - p0)) / rate;
                        if (behind > h.WorstBehindMs) h.WorstBehindMs = behind;
                    }
                    // Rewrite: read the slot back and compare. Outside the timed
                    // window, so the change times stay comparable with a switch.
                    string readback = "";
                    if (!switchSlots && ok)
                    {
                        var want = toBlue ? blue : own;
                        WheelLedChannel.WheelLedSlot back;
                        bool same = ch.TryReadSlot(target, out back, quiet: true)
                                    && back?.Rgb != null
                                    && back.DirectionWire == want.DirectionWire
                                    && back.Rgb.Length >= want.Rgb.Length
                                    && back.Rgb.Take(want.Rgb.Length).SequenceEqual(want.Rgb);
                        h.Readbacks++;
                        if (!same) h.ReadbackWrong++;
                        readback = same ? ", read back right"
                                 : ", READ BACK WRONG (" + (back?.Rgb != null ? LightSlotBackupStore.ToHex(back.Rgb) : "no reply") + ")";
                    }
                    FlashLog($"{r.Title} hold {hold}: change {n} to {(toBlue ? "blue" : "own")} "
                             + $"{changeMs:0.0} ms{(ok ? "" : " FAILED")}, stream behind {behind:0.0} ms{readback}");
                    say($"{r.Title}, hold {hold} ms: change {n} of {FlashTestChangesPerHold}, last {changeMs:0} ms.");

                    if (hold - trail > 0) SleepRenewing(hold - trail);
                }
                if (r.Aborted) break;
                SleepRenewing(FlashTestQuietMs);
            }

            // Put everything back as it was found.
            if (!gateOpen())
            {
                r.PutBack = loanOpened
                    ? $"CUSTOM {target + 1} may still hold blue. Its own colors are in the backup and go back "
                      + $"at shutdown, or type SLOTRESTORE{target + 1} with no game running."
                    : $"CUSTOM {target + 1} may still hold blue until the plugin next writes it "
                      + "(a pattern pick, or the restore at shutdown).";
                if (own0 != home)
                    r.PutBack += " The wheel may be on a built-in sweep: pick your pattern again on the LIGHTSYNC tab.";
            }
            else
            {
                bool ok = true;
                string m = null;
                if (loanOpened) ok = RestoreSlot(target, out m);
                else if (switchSlots || onBlue) ok = ch.TryWriteSlot(own);
                // Writing a slot selects it, so a switch has to go home after.
                if (switchSlots) ok &= ch.SelectPatternNow(home);
                r.PutBack = ok
                    ? "Put back as it was."
                    : "Putting it back did not fully confirm" + (m != null ? " (" + m + ")" : "")
                      + $". Check the LIGHTSYNC tab, and SLOTRESTORE{target + 1} if CUSTOM {target + 1} looks wrong.";
            }
            return r;
        }

        private string BuildFlashReport(List<FlashMethodResult> results, int home, bool atDesk,
                                        bool pushing, bool pushArrived, int pushSeenLsb,
                                        double rate, out string summary)
        {
            var sb = new StringBuilder();
            string homeName = home >= 5 ? "CUSTOM " + (home - 4) : "built-in sweep " + home;
            bool sweepPass = results.Any(x => x.Short == "switch over a sweep" && x.Holds.Count > 0);
            sb.Append("Event lighting test from ").Append(homeName).Append(", ")
              .Append(!atDesk ? "in the car."
                      : pushArrived ? "at the desk with a steady push on the rim."
                      : pushing ? $"at the desk. THE PUSH DID NOT REACH THE FORCE STREAM (it carried {pushSeenLsb} "
                                  + $"of {_flashPushLsb} asked), so there was no force to check."
                      : "at the desk, without a push (the force stream was not running).")
              .Append('\n');
            var firstRead = results.FirstOrDefault(x => x.ReadMs > 0);
            if (firstRead != null)
                sb.Append($"One slot read takes {firstRead.ReadMs:0} ms. A rewrite is about three of those, a switch about two.\n");
            if (rate <= 0)
                sb.Append("The force stream could not be measured, so there is no 'behind' figure.\n");

            var fastest = new List<string>();
            foreach (var r in results)
            {
                sb.Append('\n').Append(r.Title);
                if (r.Switch) sb.Append($", blue kept in CUSTOM {r.TargetSlot + 1}");
                sb.Append(":\n");
                if (r.Skipped != null && r.Holds.Count == 0)
                {
                    sb.Append("  ").Append(r.Skipped).Append('\n');
                    continue;
                }
                sb.Append($"  first write, with the backup: {r.SetupMs:0} ms\n");
                foreach (var h in r.Holds)
                {
                    if (h.ChangeMs.Count == 0) continue;
                    sb.Append($"  hold {h.HoldMs} ms: median {Median(h.ChangeMs):0} ms, slowest {h.ChangeMs.Max():0} ms");
                    if (h.Failures > 0) sb.Append($", {h.Failures} FAILED");
                    if (rate > 0) sb.Append($", force stream at most {Math.Max(0, h.WorstBehindMs):0} ms behind");
                    if (h.Readbacks > 0)
                        sb.Append(h.ReadbackWrong == 0
                            ? $", read back right {h.Readbacks} of {h.Readbacks}"
                            : $", {h.ReadbackWrong} of {h.Readbacks} READ BACK WRONG");
                    sb.Append('\n');
                }
                var b2b = r.Holds.FirstOrDefault(x => x.HoldMs == 0 && x.ChangeMs.Count > 0);
                if (b2b != null)
                {
                    sb.Append($"  back to back: one change every {Median(b2b.ChangeMs):0} ms\n");
                    fastest.Add($"{r.Short} {Median(b2b.ChangeMs):0} ms");
                }
                if (r.Aborted) sb.Append("  stopped early: the rev lights stopped being ours to write (paused, or the game's own force came on).\n");
                if (r.PutBack != null) sb.Append("  ").Append(r.PutBack).Append('\n');
            }

            sb.Append('\n')
              .Append("Reading it: the force stream more than a few ms behind means a light change held up the force. ")
              .Append("Real redline blinks run 100 to 500 ms a state, so a method keeps up when its back to back time is well under 100 ms.\n")
              .Append("At hold 0 a change lands every 10 to 15 ms, faster than the eye can follow, so it looks like a blur even when every change lands. ")
              .Append("Judge the look at 100 ms and slower; 'read back right' says whether the wheel really took every rewrite.\n")
              .Append(sweepPass
                  ? "The pass over a built-in sweep is how a redline or flag color would show while a sweep is your pattern. "
                    + "Watch that one for a flicker or a moment of dark as the wheel goes between the sweep and blue.\n"
                  : "")
              .Append("Only you can say: did you feel a blip in the push, did the rim change cleanly, did the base screen react? ")
              .Append("Every change is timestamped in SimHub.txt under [FLASHTEST], so a blip can be matched to the change that caused it.");

            summary = "FLASHTEST done" + (fastest.Count > 0 ? ". Back to back: " + string.Join(", ", fastest) : "")
                    + (pushing && !pushArrived ? ". The push did not reach the wheel, so force was not checked" : "")
                    + ". Full report " + (atDesk ? "in the dialog and " : "") + "in SimHub.txt under [FLASHTEST].";
            return sb.ToString();
        }

        // ---- desk push ------------------------------------------------------

        /// <summary>Start the steady push, or false when there is no force
        /// stream to carry it. Strength is a fixed fraction of the wheel's
        /// range, corrected for the user's FFB scale so it feels the same on
        /// every setup (the same correction SPRINGTEST makes).</summary>
        private bool StartFlashPush()
        {
            var dev = _device;
            if (dev == null) return false;
            float scale = dev.FfbScale;
            if (scale < 0.05f) scale = 0.05f;
            _flashPushLsb = (int)Math.Min(32767f, FlashPushFraction * 32767f / scale);
            long now = Stopwatch.GetTimestamp();
            Interlocked.Exchange(ref _flashPushStopTicks, 0);
            Interlocked.Exchange(ref _flashPushLeaseTicks, now + 3 * Stopwatch.Frequency);
            dev.ForceActiveFor(3000);
            Interlocked.Exchange(ref _flashPushStartTicks, now);
            return true;
        }

        /// <summary>Keep the push alive. The lease is the fail-safe: stop
        /// renewing it and the push ends by itself.</summary>
        private void RenewFlashPush()
        {
            if (Interlocked.Read(ref _flashPushStartTicks) == 0) return;
            Interlocked.Exchange(ref _flashPushLeaseTicks, Stopwatch.GetTimestamp() + 3 * Stopwatch.Frequency);
            _device?.ForceActiveFor(3000);
        }

        /// <summary>Ramp the push out, then end it.</summary>
        private void StopFlashPush()
        {
            if (Interlocked.Read(ref _flashPushStartTicks) == 0) return;
            Interlocked.Exchange(ref _flashPushStopTicks, Stopwatch.GetTimestamp());
            SleepRenewing((int)(FlashPushRampSec * 1000) + 100);
            StopFlashPushNow();
        }

        private void StopFlashPushNow()
        {
            Interlocked.Exchange(ref _flashPushStartTicks, 0);
            Interlocked.Exchange(ref _flashPushStopTicks, 0);
        }

        /// <summary>Sleep in short steps, renewing the push lease throughout.</summary>
        private void SleepRenewing(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (true)
            {
                RenewFlashPush();
                int left = ms - (int)sw.ElapsedMilliseconds;
                if (left <= 0) return;
                Thread.Sleep(Math.Min(250, left));
            }
        }

        /// <summary>Force-stream packets per ms over a quiet interval, or 0 when
        /// the stream is not running well enough to measure against.</summary>
        private double MeasureStreamRate(int ms)
        {
            var dev = _device;
            if (dev == null) { SleepRenewing(ms); return 0; }
            long p0 = dev.PacketsSent;
            var sw = Stopwatch.StartNew();
            SleepRenewing(ms);
            double rate = (dev.PacketsSent - p0) / sw.Elapsed.TotalMilliseconds;
            return rate >= 0.2 ? rate : 0;
        }

        /// <summary>Called every force tick, right after MaybeReshapeFfb (so no
        /// armed force mode can replace it): adds the desk push while one is
        /// running. One atomic read when idle.</summary>
        private short? ApplyFlashTestPush(short? force)
        {
            long start = Interlocked.Read(ref _flashPushStartTicks);
            if (start == 0) return force;
            long now = Stopwatch.GetTimestamp();
            if (now > Interlocked.Read(ref _flashPushLeaseTicks))
            {
                Interlocked.CompareExchange(ref _flashPushStartTicks, 0, start);
                return force;
            }
            double freq = Stopwatch.Frequency;
            double k = (now - start) / freq / FlashPushRampSec;
            long stop = Interlocked.Read(ref _flashPushStopTicks);
            if (stop != 0)
            {
                double down = 1.0 - (now - stop) / freq / FlashPushRampSec;
                if (down <= 0)
                {
                    Interlocked.CompareExchange(ref _flashPushStartTicks, 0, start);
                    return force;
                }
                if (down < k) k = down;
            }
            if (k > 1) k = 1;
            int v = (force ?? 0) + (int)(k * _flashPushLsb);
            if (v > 32767) v = 32767; else if (v < -32768) v = -32768;
            return (short)v;
        }

        private static double Median(List<double> xs)
        {
            if (xs == null || xs.Count == 0) return 0;
            var s = xs.OrderBy(x => x).ToList();
            int n = s.Count;
            return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2.0;
        }
    }
}
