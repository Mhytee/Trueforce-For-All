// SLOTSAVETEST: does the wheel save every slot rewrite to its permanent
// memory, or only the last one once writes stop? It matters for event
// lighting, which rewrites the showing slot as a redline flash or a pit
// limiter starts and ends (owner, 2026-11-29). The owner confirmed our slot
// writes survive a power cycle, so they DO reach permanent memory; what is
// unknown is how often.
//
// The method, all automated, at the desk with no game: read the slot back to
// back for a few seconds with nothing happening, to learn the wheel's normal
// reply time. Then rewrite it three ways and keep reading between and after
// the writes:
//
//   single   one write, then 8 s of reads (three times)
//   burst    ten rewrites back to back, then 8 s of reads (twice)
//   paced    3 s of rewrites at the 250 ms pit-limiter floor, reading in the
//            gaps, then 8 s of reads (twice)
//
// A save that makes the wheel pause shows up as a reply far slower than the
// quiet baseline. When it lands tells the story: one slow reply some fixed
// time after a single write, and ONE after a whole burst, means the wheel
// waits for writes to stop and saves once. Slow replies scattered through a
// burst or a paced run mean it saves as it goes.
//
// What it cannot see: a save that does not pause the wheel's replies (some
// chips save in the background), or one that happens only at power-off. Then
// nothing shows, and the report says that is inconclusive rather than good
// news.
//
// Safety as FLASHTEST: desk only, the slot is backed up through BorrowSlot
// before the first write and put back after, the strip is held by the test.
//
// SLOTPOWERTEST, further down, asks the same question the direct way: write,
// cut the wheel's power, and see what it remembers when it comes back. It
// needs the owner's hand on the power plug, a few times; everything else is
// automatic.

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
        private const int SaveTestBaselineMs = 4000;
        private const int SaveTestListenMs   = 8000;
        private const int SaveTestBurst      = 10;
        private const int SaveTestPacedMs    = 3000;
        private const int SaveTestPaceMs     = 250;

        private struct SaveSample
        {
            public double SinceWriteMs;   // since the last write (or since the burst / paced run ended)
            public double LatencyMs;      // how long this read took to answer
            public bool Failed;
            public bool DuringWrites;     // taken between writes of a paced run
        }

        private sealed class SaveTrial
        {
            public string Kind;
            public int Writes;
            public double LastWriteMs;
            public readonly List<SaveSample> Samples = new List<SaveSample>();
        }

        private static void SaveLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [SLOTSAVETEST] " + m);

        /// <summary>Start SLOTSAVETEST. Same contract as StartFlashTest: null
        /// once running, else why not; progress through status, the report
        /// through finished (always shown as a dialog: this test is desk only).</summary>
        public string StartSlotSaveTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running. It is a desk measurement, and a game's own "
                     + "traffic on the wheel would blur it";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 5 || home > 9)
                return "pick one of your own patterns first (a custom slot or a library pattern). "
                     + "A built-in sweep has no colors to rewrite";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunSlotSaveTest(home, status, finished); }
                catch (Exception ex)
                {
                    SaveLog("failed: " + ex);
                    try { finished?.Invoke("The test failed: " + ex.Message + ". See SimHub.txt.", "SLOTSAVETEST failed: " + ex.Message, true); } catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL slot save test" };
            t.Start();
            return null;
        }

        private void RunSlotSaveTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("SLOTSAVETEST: " + m); } catch { } };
            var ch = _rpmLeds.Channel;
            int target = home - 5;
            Func<bool> stillDesk = () => ch.IsReady && MasterMode != TrueforceMasterMode.Off && NothingIsPlaying;

            // The bytes to put back, and whether the slot was already on loan.
            WheelLedChannel.WheelLedSlot own;
            if (!ch.TryReadSlot(target, out own) || own?.Rgb == null)
            {
                finished?.Invoke($"Nothing was written: could not read CUSTOM {target + 1}.",
                                 "SLOTSAVETEST stopped before writing anything.", true);
                return;
            }
            bool loanWasOpen;
            {
                var store = SlotBackups;
                var map = store.Load();
                if (store.LastLoadCorrupt)
                {
                    finished?.Invoke("Nothing was written: the slot backup file could not be read.",
                                     "SLOTSAVETEST stopped before writing anything.", true);
                    return;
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

            bool benchStrip = _rpmLeds.TakeStripForBench(ch.StripLength);
            var trials = new List<SaveTrial>();
            var baseline = new List<double>();
            int baselineFailed = 0;
            bool loanOpened = false, onBlue = false, stopped = false;
            string putBack = null;
            try
            {
                // Quiet baseline: nothing written, so any slow reply here is
                // ordinary noise (Windows scheduling, the bar's keepalive).
                say("measuring the wheel's normal reply time (4 s, nothing written).");
                var swb = Stopwatch.StartNew();
                while (swb.ElapsedMilliseconds < SaveTestBaselineMs)
                {
                    var sw = Stopwatch.StartNew();
                    WheelLedChannel.WheelLedSlot x;
                    bool ok = ch.TryReadSlot(target, out x, quiet: true);
                    baseline.Add(sw.Elapsed.TotalMilliseconds);
                    if (!ok) baselineFailed++;
                }

                // Single writes. The first goes through the borrow, which
                // commits the backup before the wheel is touched.
                for (int i = 0; i < 3 && !stopped; i++)
                {
                    if (!stillDesk()) { stopped = true; break; }
                    var tr = new SaveTrial { Kind = "single", Writes = 1 };
                    bool toBlue = !onBlue;
                    say($"single write {i + 1} of 3, then listening 8 s.");
                    var sww = Stopwatch.StartNew();
                    bool ok;
                    if (i == 0)
                    {
                        string m;
                        ok = BorrowSlot(blue, out m, rawColors: true);
                        if (!ok)
                        {
                            stopped = true;
                            putBack = "The first write did not land (" + (m ?? "no detail") + "), so nothing was written.";
                            break;
                        }
                        loanOpened = !loanWasOpen;
                    }
                    else ok = ch.TryWriteSlot(toBlue ? blue : own, -1, quiet: true);
                    tr.LastWriteMs = sww.Elapsed.TotalMilliseconds;
                    if (ok) onBlue = toBlue;
                    Listen(ch, target, tr, SaveTestListenMs, false);
                    trials.Add(tr);
                }

                // Bursts: ten rewrites back to back, then listen.
                for (int i = 0; i < 2 && !stopped; i++)
                {
                    if (!stillDesk()) { stopped = true; break; }
                    var tr = new SaveTrial { Kind = "burst", Writes = SaveTestBurst };
                    say($"burst {i + 1} of 2 ({SaveTestBurst} rewrites back to back), then listening 8 s.");
                    var sww = Stopwatch.StartNew();
                    for (int n = 0; n < SaveTestBurst; n++)
                    {
                        bool toBlue = !onBlue;
                        if (ch.TryWriteSlot(toBlue ? blue : own, -1, quiet: true)) onBlue = toBlue;
                    }
                    tr.LastWriteMs = sww.Elapsed.TotalMilliseconds;
                    Listen(ch, target, tr, SaveTestListenMs, false);
                    trials.Add(tr);
                }

                // Paced: rewrites at the pit-limiter floor, reading in the gaps,
                // then listen.
                for (int i = 0; i < 2 && !stopped; i++)
                {
                    if (!stillDesk()) { stopped = true; break; }
                    var tr = new SaveTrial { Kind = "paced" };
                    say($"paced run {i + 1} of 2 (a rewrite every {SaveTestPaceMs} ms for 3 s), then listening 8 s.");
                    var run = Stopwatch.StartNew();
                    while (run.ElapsedMilliseconds < SaveTestPacedMs)
                    {
                        bool toBlue = !onBlue;
                        if (ch.TryWriteSlot(toBlue ? blue : own, -1, quiet: true)) onBlue = toBlue;
                        tr.Writes++;
                        // Read through the gap until the next write is due.
                        Listen(ch, target, tr, SaveTestPaceMs, true);
                    }
                    Listen(ch, target, tr, SaveTestListenMs, false);
                    trials.Add(tr);
                }
            }
            finally
            {
                if (putBack == null)
                {
                    if (!stillDesk())
                        putBack = loanOpened
                            ? $"A game started, so CUSTOM {target + 1} was left as it was; its own colors are in the backup "
                              + $"and go back at shutdown, or type SLOTRESTORE{target + 1} with no game running."
                            : $"A game started, so CUSTOM {target + 1} was left as it was until the plugin next writes it.";
                    else
                    {
                        bool ok = true; string m = null;
                        if (loanOpened) ok = RestoreSlot(target, out m);
                        else if (onBlue) ok = ch.TryWriteSlot(own);
                        putBack = ok ? "Put back as it was."
                                     : "Putting it back did not fully confirm" + (m != null ? " (" + m + ")" : "")
                                       + $". Check the LIGHTSYNC tab, and SLOTRESTORE{target + 1} if CUSTOM {target + 1} looks wrong.";
                    }
                }
                if (benchStrip) _rpmLeds.ReleaseStripFromBench();
            }

            string summary;
            string report = BuildSaveReport(target, baseline, baselineFailed, trials, stopped, putBack, out summary);
            foreach (var line in report.Split('\n')) SaveLog(line.TrimEnd('\r'));
            finished?.Invoke(report, summary, true);
        }

        /// <summary>Read the slot back to back for <paramref name="ms"/>,
        /// recording each reply's time and when it came relative to the last
        /// write.</summary>
        private static void Listen(WheelLedChannel ch, int slot, SaveTrial tr, int ms, bool duringWrites)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                double at = sw.Elapsed.TotalMilliseconds;
                var r = Stopwatch.StartNew();
                WheelLedChannel.WheelLedSlot x;
                bool ok = ch.TryReadSlot(slot, out x, quiet: true);
                tr.Samples.Add(new SaveSample
                {
                    SinceWriteMs = at,
                    LatencyMs = r.Elapsed.TotalMilliseconds,
                    Failed = !ok,
                    DuringWrites = duringWrites,
                });
            }
        }

        private string BuildSaveReport(int target, List<double> baseline, int baselineFailed,
                                       List<SaveTrial> trials, bool stopped, string putBack, out string summary)
        {
            var sb = new StringBuilder();
            double baseMed = Median(baseline);
            double baseMax = baseline.Count > 0 ? baseline.Max() : 0;
            // A slow reply is one well outside anything the quiet wheel did.
            double slowMs = Math.Max(10.0, Math.Max(baseMax * 1.5, baseMed * 3.0));

            sb.Append($"Slot save test on CUSTOM {target + 1}, at the desk.\n");
            sb.Append($"Quiet baseline: {baseline.Count} reads, median {baseMed:0.0} ms, slowest {baseMax:0.0} ms"
                      + (baselineFailed > 0 ? $", {baselineFailed} failed" : "")
                      + $". A reply over {slowMs:0} ms counts as slow.\n");

            int slowAll = 0, slowInRuns = 0;
            var singleDelays = new List<double>();
            var burstSlowCounts = new List<int>();
            foreach (var tr in trials)
            {
                var slow = tr.Samples.Where(s => s.Failed || s.LatencyMs > slowMs).ToList();
                foreach (var s in slow)
                    SaveLog($"{tr.Kind} ({tr.Writes} writes): slow reply {s.LatencyMs:0.0} ms{(s.Failed ? " (no reply)" : "")} "
                            + $"at +{s.SinceWriteMs:0} ms{(s.DuringWrites ? " between writes" : " after the last write")}");
                slowAll += slow.Count;
                int during = slow.Count(s => s.DuringWrites);
                slowInRuns += during;
                string what = tr.Kind == "single" ? "one write"
                            : tr.Kind == "burst" ? $"a burst of {tr.Writes} back to back"
                            : $"{tr.Writes} rewrites, one every {SaveTestPaceMs} ms";
                sb.Append($"\nAfter {what}: {tr.Samples.Count} reads, ");
                if (slow.Count == 0) sb.Append("no slow replies.");
                else
                {
                    sb.Append($"{slow.Count} slow: ");
                    sb.Append(string.Join(", ", slow.Take(8).Select(s =>
                        $"{s.LatencyMs:0} ms{(s.Failed ? " (no reply)" : "")} at +{s.SinceWriteMs:0} ms"
                        + (s.DuringWrites ? " between writes" : ""))));
                    if (slow.Count > 8) sb.Append($", and {slow.Count - 8} more");
                    sb.Append('.');
                }
                sb.Append('\n');
                if (tr.Kind == "single") singleDelays.AddRange(slow.Where(s => !s.DuringWrites).Select(s => s.SinceWriteMs));
                if (tr.Kind == "burst") burstSlowCounts.Add(slow.Count);
            }

            // What it adds up to.
            sb.Append('\n');
            string verdict;
            if (stopped && trials.Count == 0)
                verdict = "Stopped before any trial ran.";
            else if (slowAll == 0)
                verdict = "No save pause showed anywhere. Either the wheel saves without pausing its replies, or only "
                        + "at power-off. That is inconclusive rather than good news, but nothing here points to a cost per rewrite.";
            else if (burstSlowCounts.Count > 0 && burstSlowCounts.All(c => c <= 2) && slowInRuns <= 1
                     && singleDelays.Count > 0)
                verdict = $"The wheel looks like it saves once, about {Median(singleDelays):0} ms after writes stop, and "
                        + "folds a burst into one save. A redline flash or a pit limiter animation would then cost one save "
                        + "when it ends, not one per rewrite.";
            else if (slowInRuns > 2 || burstSlowCounts.Any(c => c > 2))
                verdict = "Slow replies came during and after runs of rewrites, not once at the end. The wheel may be saving "
                        + "as it goes, which is the case worth designing around (fewer rewrites, or asking Logitech for the endurance).";
            else
                verdict = "A few slow replies, without a clear pattern. Worth running again to see whether they repeat.";
            sb.Append(verdict).Append('\n');
            if (stopped) sb.Append("Stopped early: a game started or the wheel went away.\n");
            if (putBack != null) sb.Append(putBack).Append('\n');
            sb.Append("Every slow reply is in SimHub.txt under [SLOTSAVETEST].");

            summary = "SLOTSAVETEST done. " + verdict;
            return sb.ToString();
        }

        // =====================================================================
        // FEATPROBE: which HID++ features does the wheel have?
        // =====================================================================

        /// <summary>Start FEATPROBE: ask the wheel which HID++ features it has
        /// (WheelLedChannel.ProbeFeatureList). Read-only, but it is some
        /// thousands of questions over half a minute on the channel a game's
        /// force shares, so it is a desk test. Same contract as the others.</summary>
        public string StartFeatureProbe(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null) return "no supported wheel was detected";
            if (!NothingIsPlaying) return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try
                {
                    string report = ch.ProbeFeatureList(m => { try { status?.Invoke("FEATPROBE: " + m); } catch { } });
                    finished?.Invoke(report, "FEATPROBE done. The list is in the dialog and in SimHub.txt.", true);
                }
                catch (Exception ex)
                {
                    try { finished?.Invoke("The probe failed: " + ex.Message, "FEATPROBE failed: " + ex.Message, true); } catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL feature probe" };
            t.Start();
            return null;
        }

        // =====================================================================
        // SLOTPOWERTEST: what does the wheel remember after its power is cut?
        // =====================================================================
        //
        // SLOTSAVETEST could only look for a pause in the wheel's replies, and
        // found none. This one looks at the only thing that settles it: what is
        // in the slot after the wheel has lost power (owner, 2026-11-29: "we
        // would need to figure out the save logic and timing on our own").
        //
        // FIRST RUN, owner's G PRO, 2026-11-29: sixteen writes over 8 s, none
        // saved; one write then 6 s and 16 s of quiet, not saved; one write
        // then 61 s of quiet, SAVED. So the wheel does not save a slot write
        // when it arrives. It saves later, somewhere between 16 and 61 s on.
        // (That run's pattern switch was only left 6 s, which the same delay
        // makes meaningless.) What it could not say is WHAT starts the save,
        // and that decides what event colors cost:
        //
        //   a quiet gap   the wheel saves once writes have stopped for a while.
        //                 Then color changes that keep coming never save at
        //                 all, and a session costs a save per lull.
        //   a clock       the wheel saves every so often while something has
        //                 changed. Then steady color changes cost a save per
        //                 period, whatever we do.
        //
        // So this run is built around that question:
        //
        //   Round 1, rolling, 100 s. A new numbered color twice a second for
        //     longer than the longest quiet that was needed to save. If the
        //     wheel comes back with its ORIGINAL colors it waits for a quiet
        //     gap. If it comes back with one of the numbered colors it saves
        //     on a clock, and the number says when it last did.
        //   Rounds 2 and 3, quiet. One write, then a wait, then the pull:
        //     38 s, then 27 or 50 s depending on the answer, which narrows
        //     the delay from "16 to 61 s" to a window of about 11 s.
        //   Round 4, switch. A change of pattern with no slot write, left for
        //     70 s this time. Says whether the SELECTION is saved too, which
        //     is what the built-in sweep route does at every event.
        //
        // The test sends nothing of its own while it waits: the pull is noticed
        // through the level keepalive the bar already sends once a second, so
        // an "idle" wait is as idle as the wheel ever is with the plugin up.
        //
        // What it cannot tell apart: "saved at once" and "saved as the power
        // dropped" both leave the last write in the slot.
        //
        // Risk, said plainly at the start: power cut during a save could leave
        // that slot holding garbage. The slot's own colors are on disk before
        // the first write and are written back at the end.

        private const int PowerTestRollMs       = 500;
        private const int PowerTestPullWaitMs   = 180000;   // how long a round waits for the pull
        private const int PowerTestReturnWaitMs = 240000;   // how long for the wheel to come back
        private const int PowerTestRollS        = 100;      // round 1: longer than any quiet that was needed to save
        private const int PowerTestQuietLoS     = 16;       // the first run's longest quiet that did NOT save
        private const int PowerTestQuietHiS     = 61;       // and its quiet that did
        private const int PowerTestSwitchWaitS  = 70;       // past the save delay, or the round says nothing
        private const byte PowerTestSignature   = 0x5A;

        private static readonly byte[][] PowerTestPalette =
        {
            new byte[] { 0xFF, 0x00, 0x00 }, new byte[] { 0x00, 0xFF, 0x00 }, new byte[] { 0x00, 0x00, 0xFF },
            new byte[] { 0xFF, 0xFF, 0x00 }, new byte[] { 0xFF, 0x00, 0xFF }, new byte[] { 0x00, 0xFF, 0xFF },
        };

        private static void PowerLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [SLOTPOWERTEST] " + m);

        /// <summary>The colors for write number <paramref name="k"/>: the
        /// number itself in the first LED, and a color that changes with every
        /// write in the other nine, so the rim visibly ticks over.</summary>
        internal static byte[] PowerTestMarker(int k)
        {
            var rgb = new byte[WheelLedChannel.LedCount * 3];
            rgb[0] = (byte)(k & 0xFF); rgb[1] = (byte)((k >> 8) & 0xFF); rgb[2] = PowerTestSignature;
            var c = PowerTestPalette[k % PowerTestPalette.Length];
            for (int i = 1; i < WheelLedChannel.LedCount; i++)
            {
                rgb[i * 3] = c[0]; rgb[i * 3 + 1] = c[1]; rgb[i * 3 + 2] = c[2];
            }
            return rgb;
        }

        /// <summary>The write number a slot's colors carry, or -1 when they are
        /// not one of this test's markers.</summary>
        internal static int PowerTestDecode(byte[] rgb)
        {
            if (rgb == null || rgb.Length < WheelLedChannel.LedCount * 3) return -1;
            if (rgb[2] != PowerTestSignature) return -1;
            int k = rgb[0] | (rgb[1] << 8);
            var want = PowerTestMarker(k);
            for (int i = 0; i < want.Length; i++) if (rgb[i] != want[i]) return -1;
            return k;
        }

        /// <summary>Start SLOTPOWERTEST. Same contract as the other two.</summary>
        public string StartSlotPowerTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 5 || home > 9)
                return "pick one of your own patterns first (a custom slot or a library pattern). "
                     + "The test writes into the slot the wheel is showing";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunSlotPowerTest(home, status, finished); }
                catch (Exception ex)
                {
                    PowerLog("failed: " + ex);
                    try
                    {
                        finished?.Invoke("The test failed: " + ex.Message + $". If CUSTOM {home - 4} looks wrong, type "
                                         + $"SLOTRESTORE{home - 4}. See SimHub.txt.", "SLOTPOWERTEST failed: " + ex.Message, true);
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL slot power test" };
            t.Start();
            return null;
        }

        /// <summary>Wait for the wheel to lose power. Sends nothing: the bar's
        /// own once-a-second keepalive fails when the wheel is gone and marks
        /// the channel dead. Returns how long after <paramref name="since"/>
        /// that was noticed, or -1 if it never was. The true moment is up to a
        /// second earlier than the figure.</summary>
        private double PowerTestWaitForPull(Stopwatch since, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                var c = _rpmLeds?.Channel;
                if (c == null || !c.IsReady) return since.Elapsed.TotalMilliseconds;
                Thread.Sleep(50);
            }
            return -1;
        }

        /// <summary>Wait for the wheel to come back and answer a slot read
        /// twice the same, a couple of seconds apart, so a wheel still starting
        /// up is not read half-ready. Null if it never came back.</summary>
        private WheelLedChannel.WheelLedSlot PowerTestWaitForReturn(int slot, Action<string> say, string round)
        {
            var sw = Stopwatch.StartNew();
            WheelLedChannel.WheelLedSlot first = null;
            while (sw.ElapsedMilliseconds < PowerTestReturnWaitMs)
            {
                Thread.Sleep(2000);
                say(round + ": power is off. Plug it back in and keep your hands off the rim while it starts up.");
                var c = _rpmLeds?.Channel;
                if (c == null) continue;
                // A channel that still believes it is open is holding handles to
                // a device that went away: drop them so the next open looks again.
                if (c.IsReady)
                {
                    WheelLedChannel.WheelLedSlot probe;
                    if (!c.TryReadSlot(slot, out probe)) { try { c.Dispose(); } catch { } continue; }
                }
                if (!EnsureLedChannelOpen()) continue;
                WheelLedChannel.WheelLedSlot got;
                if (!c.TryReadSlot(slot, out got) || got?.Rgb == null) { first = null; continue; }
                if (first != null && first.Rgb.SequenceEqual(got.Rgb)) return got;
                first = got;
            }
            return null;
        }

        /// <summary>Light the bar again after the wheel has come back, so the
        /// colors being written can be seen and the keepalive that notices the
        /// next pull is running.</summary>
        private void PowerTestRelight()
        {
            var c = _rpmLeds?.Channel;
            if (c == null || !c.IsReady) return;
            if (!_rpmLeds.TakeStripForBench(c.StripLength))
            {
                try { c.SetLevel(c.StripLength); } catch { }
            }
        }

        private void RunSlotPowerTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("SLOTPOWERTEST: " + m); } catch { } };
            int target = home - 5;
            var ch = _rpmLeds.Channel;
            var lines = new List<string>();
            Action<string> note = m => { lines.Add(m); PowerLog(m); };
            string verdictTrigger = null, verdictDelay = null, verdictSwitch = null, stoppedWhy = null;

            WheelLedChannel.WheelLedSlot own;
            if (!ch.TryReadSlot(target, out own) || own?.Rgb == null)
            {
                finished?.Invoke($"Nothing was written: could not read CUSTOM {target + 1}.",
                                 "SLOTPOWERTEST stopped before writing anything.", true);
                return;
            }
            bool loanWasOpen;
            {
                var store = SlotBackups;
                var map = store.Load();
                if (store.LastLoadCorrupt)
                {
                    finished?.Invoke("Nothing was written: the slot backup file could not be read.",
                                     "SLOTPOWERTEST stopped before writing anything.", true);
                    return;
                }
                string key;
                var entry = LightSlotBackupStore.Find(map, SlotWheelId, target, out key);
                loanWasOpen = entry != null && !entry.Restored;
            }

            PowerTestRelight();
            int k = 0;                       // the number of the last write sent
            var clock = Stopwatch.StartNew();
            var ackAt = new Dictionary<int, double>();
            bool loanOpened = false;
            Func<bool> write = () =>
            {
                k++;
                var slot = new WheelLedChannel.WheelLedSlot
                { Slot = (byte)target, DirectionWire = own.DirectionWire, Rgb = PowerTestMarker(k) };
                bool ok;
                if (!loanOpened && !loanWasOpen)
                {
                    string m;
                    ok = BorrowSlot(slot, out m, rawColors: true);      // the backup is on disk before the wheel is touched
                    if (ok) loanOpened = true;
                }
                else
                {
                    var c = _rpmLeds?.Channel;
                    ok = c != null && c.IsReady && c.TryWriteSlot(slot, -1, quiet: true);
                }
                if (ok) ackAt[k] = clock.Elapsed.TotalMilliseconds; else k--;
                return ok;
            };

            // One write, a wait with nothing more written, the pull, and what
            // the wheel then remembers. Null when the round could not finish.
            Func<int, string, bool?> quietRound = (waitS, round) =>
            {
                PowerTestRelight();
                if (!write()) { stoppedWhy = "A write did not land after the wheel came back."; return null; }
                int mine = k;
                var idle = Stopwatch.StartNew();
                while (idle.ElapsedMilliseconds < waitS * 1000)
                {
                    var c0 = _rpmLeds?.Channel;
                    if (c0 == null || !c0.IsReady) break;        // pulled early: still a data point
                    say($"{round}: one write is in. Leave everything alone. Pull the power in "
                        + $"{Math.Max(0, waitS - (int)(idle.ElapsedMilliseconds / 1000))} s.");
                    Thread.Sleep(200);
                }
                say($"{round}: PULL THE POWER NOW, count to five, plug it back in.");
                double pulled = PowerTestWaitForPull(idle, PowerTestPullWaitMs);
                if (pulled < 0) { stoppedWhy = $"No power pull was seen in the {waitS} s quiet round."; return null; }
                var b2 = PowerTestWaitForReturn(target, say, round);
                if (b2 == null) { stoppedWhy = "The wheel did not come back within four minutes."; return null; }
                bool survived = PowerTestDecode(b2.Rgb) == mine;
                note($"{round}: one write, then {pulled / 1000.0:0.0} s with no more writes before the power went "
                   + $"(give or take a second): {(survived ? "SAVED" : "not saved")}.");
                return survived;
            };

            try
            {
                // ---------------- round 1: writes that never stop ----------------
                if (!write())
                {
                    stoppedWhy = "The first write did not land, so nothing was tested.";
                }
                else
                {
                    var roll = Stopwatch.StartNew();
                    double lostAt = -1;
                    while (roll.ElapsedMilliseconds < PowerTestPullWaitMs)
                    {
                        int left = PowerTestRollS - (int)(roll.ElapsedMilliseconds / 1000);
                        say(left > 0
                            ? $"Round 1 of 4: the lights change color twice a second. Leave it running. Pull the power in {left} s."
                            : "Round 1 of 4: PULL THE POWER NOW, count to five, plug it back in. Hands off the rim while it restarts.");
                        Thread.Sleep(PowerTestRollMs);
                        if (write()) continue;
                        // One miss can be a hiccup; two in a row is the plug.
                        Thread.Sleep(100);
                        if (write()) continue;
                        lostAt = clock.Elapsed.TotalMilliseconds;
                        break;
                    }
                    if (lostAt < 0)
                    {
                        stoppedWhy = "No power pull was seen in round 1, so the test stopped there.";
                    }
                    else
                    {
                        int last = k;
                        double ranS = ackAt[last] / 1000.0;
                        var back = PowerTestWaitForReturn(target, say, "Round 1 of 4");
                        if (back == null)
                        {
                            stoppedWhy = "The wheel did not come back within four minutes after round 1.";
                        }
                        else
                        {
                            int kept = PowerTestDecode(back.Rgb);
                            bool original = kept < 0 && back.Rgb.Take(own.Rgb.Length).SequenceEqual(own.Rgb);
                            if (original)
                            {
                                note($"Round 1 (rolling, {last} writes over {ranS:0} s): the wheel came back with its ORIGINAL "
                                   + "colors. Nothing was saved while the writes kept coming.");
                                verdictTrigger = ranS >= PowerTestQuietHiS
                                    ? $"The wheel waits for a QUIET GAP. {ranS:0} s of color changes, longer than the quiet that "
                                      + "saves, and it saved none of them. So event colors that keep coming never reach permanent "
                                      + "memory at all; the wheel saves once per lull, and what it saves then is your own colors."
                                    : $"Nothing was saved in {ranS:0} s of writes, but the power went before {PowerTestQuietHiS} s, "
                                      + "so this does not yet tell a quiet-gap wheel from one that saves on a clock.";
                            }
                            else if (kept > 0 && ackAt.ContainsKey(kept))
                            {
                                double age = (ackAt[last] - ackAt[kept]) / 1000.0;
                                double at = ackAt[kept] / 1000.0;
                                note($"Round 1 (rolling, {last} writes over {ranS:0} s): the wheel kept write {kept}, made {at:0.0} s "
                                   + $"into the run and {age:0.0} s before the power went.");
                                verdictTrigger = kept >= last - 1
                                    ? "The wheel kept the LAST write this time, which the first run did not. That needs another look "
                                      + "before anything is concluded."
                                    : $"The wheel saves on a CLOCK: it saved in the middle of non-stop writes, {at:0} s in. So while "
                                      + "event colors keep changing, it saves about that often whatever we do, and sometimes what it "
                                      + "saves will be an event color.";
                            }
                            else
                            {
                                note("Round 1: the wheel came back with colors that are neither a test write nor the original: "
                                   + LightSlotBackupStore.ToHex(back.Rgb));
                                verdictTrigger = "Round 1 could not be read: the slot held something unexpected after the power cut.";
                            }

                            // ---------------- rounds 2 and 3: how long a quiet gap has to be ----------------
                            int lo = PowerTestQuietLoS, hi = PowerTestQuietHiS;
                            for (int r = 2; r <= 3 && stoppedWhy == null; r++)
                            {
                                int waitS = (lo + hi) / 2;
                                bool? saved = quietRound(waitS, $"Round {r} of 4");
                                if (saved == null) break;
                                if (saved.Value) hi = waitS; else lo = waitS;
                            }
                            verdictDelay = $"Left alone, a write is saved between about {lo} and {hi} s after it was made.";

                            // ---------------- round 4: is a pattern switch saved? ----------------
                            if (stoppedWhy == null)
                            {
                                var c1 = _rpmLeds?.Channel;
                                PowerTestRelight();
                                int was = c1 != null ? c1.EffectAtOpen : -1;
                                int to = was == 1 ? 2 : 1;      // a built-in sweep the wheel was not on
                                if (c1 == null || was < 1 || !c1.SelectPatternNow(to, quiet: true))
                                {
                                    note("Round 4 skipped: the wheel did not say which pattern it remembered, or would not switch.");
                                }
                                else
                                {
                                    var held = Stopwatch.StartNew();
                                    string round = "Round 4 of 4";
                                    while (held.ElapsedMilliseconds < PowerTestSwitchWaitS * 1000)
                                    {
                                        var c0 = _rpmLeds?.Channel;
                                        if (c0 == null || !c0.IsReady) break;
                                        say($"{round}: the pattern was changed with no color write. Leave everything alone. Pull the "
                                            + $"power in {Math.Max(0, PowerTestSwitchWaitS - (int)(held.ElapsedMilliseconds / 1000))} s.");
                                        Thread.Sleep(200);
                                    }
                                    say($"{round}: PULL THE POWER NOW, count to five, plug it back in. This is the last one.");
                                    double pulled = PowerTestWaitForPull(held, PowerTestPullWaitMs);
                                    if (pulled < 0) stoppedWhy = "No power pull was seen in round 4.";
                                    else if (PowerTestWaitForReturn(target, say, round) == null)
                                        stoppedWhy = "The wheel did not come back within four minutes.";
                                    else
                                    {
                                        int now = _rpmLeds?.Channel?.EffectAtOpen ?? -1;
                                        note($"Round 4 (switch): the wheel remembered effect {was}; it was switched to {to} with no slot "
                                           + $"write, and {pulled / 1000.0:0.0} s later the power went. It came back on effect {now}.");
                                        bool longEnough = pulled / 1000.0 >= hi;
                                        verdictSwitch = now == to
                                            ? "A pattern switch IS saved, after about the same wait as a color write. So switching to a "
                                              + "lent slot over a built-in sweep is not free either: it follows the same rule."
                                            : now == was && longEnough
                                                ? $"A pattern switch was NOT saved {pulled / 1000.0:0} s after it was made, longer than a "
                                                  + "color write needs. Switching patterns for an event does not reach permanent memory."
                                                : now == was
                                                    ? "The switch was not saved, but the power went before a color write would have been "
                                                      + "either, so this says nothing yet."
                                                    : "The wheel came back on an effect that was neither the old nor the new one.";
                                    }
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                // Put everything back. If the wheel is not there, the loan stays
                // open and the slot is repaid at the next launch.
                string putBack;
                var c = _rpmLeds?.Channel;
                if (c == null || !EnsureLedChannelOpen())
                    putBack = loanOpened
                        ? $"The wheel was not reachable at the end, so CUSTOM {target + 1} still holds a test color. Its own "
                          + $"colors are backed up and go back when SimHub next starts, or type SLOTRESTORE{target + 1}."
                        : $"The wheel was not reachable at the end, so CUSTOM {target + 1} may still hold a test color.";
                else
                {
                    bool ok = true; string m = null;
                    if (loanOpened) ok = RestoreSlot(target, out m);
                    else if (k > 0) ok = c.TryWriteSlot(own);
                    ok &= c.SelectPatternNow(home);
                    putBack = ok ? $"CUSTOM {target + 1} and your pattern are back as they were. Leave the wheel powered for a "
                                   + "couple of minutes so that is saved too."
                                 : "Putting it back did not fully confirm" + (m != null ? " (" + m + ")" : "")
                                   + $". Check the LIGHTSYNC tab, and SLOTRESTORE{target + 1} if CUSTOM {target + 1} looks wrong.";
                }
                lines.Add(putBack);
                PowerLog(putBack);
                try { _rpmLeds?.ReleaseStripFromBench(); } catch { }
            }

            var sb = new StringBuilder();
            sb.Append($"Slot power test on CUSTOM {target + 1}: what the wheel remembers after its power is cut.\n\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            sb.Append('\n');
            if (verdictTrigger != null) sb.Append("What starts a save: ").Append(verdictTrigger).Append('\n');
            if (verdictDelay != null) sb.Append("How long it waits: ").Append(verdictDelay).Append('\n');
            if (verdictSwitch != null) sb.Append("Pattern switches: ").Append(verdictSwitch).Append('\n');
            if (stoppedWhy != null) sb.Append("Stopped early: ").Append(stoppedWhy).Append('\n');
            sb.Append("How long the wheel's memory lasts is not something this can measure. It says how often our color "
                    + "changes reach that memory, which is the half we control.");
            string summary = "SLOTPOWERTEST done. " + (verdictTrigger ?? stoppedWhy ?? "No result.");
            finished?.Invoke(sb.ToString(), summary, true);
        }

        // =====================================================================
        // SLOTHOLDTEST: does the hold-off really keep the wheel from saving?
        // =====================================================================
        //
        // SLOTPOWERTEST showed the wheel saves a slot change only after slot
        // writes have stopped for 16 to 27 s. The first version of this test
        // then showed (2026-11-29) that sending a slot the colors it already
        // holds does NOT restart that wait, 37 times over five minutes, while
        // writing it in full does. A full write is the colors plus a pattern
        // select, so what is left to ask is whether the select alone is the
        // part that counts. It is the lighter thing to send, and the only one
        // that could work while the wheel is on a built-in sweep, where a
        // full write would pull the wheel onto the slot.
        //
        //   Round 1, 70 s. One numbered color goes in, then every eight
        //     seconds the wheel is told to select the pattern it is already
        //     on. Original colors back after the pull means the select alone
        //     holds the save off.
        //   Round 2, only if round 1 held, 70 s. The built-in sweep route as
        //     event lighting drives it: a color into the slot, a switch to a
        //     built-in sweep, then that sweep selected again every eight
        //     seconds. Says whether both the slot's colors and the switch are
        //     held off.
        //
        // Watch the rim: a flicker every eight seconds would be a reason not
        // to use it even if it works.

        private const int HoldTestShortS = 70;

        private static void HoldLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [SLOTHOLDTEST] " + m);

        /// <summary>Start SLOTHOLDTEST. Same contract and conditions as SLOTPOWERTEST.</summary>
        public string StartSlotHoldTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 5 || home > 9)
                return "pick one of your own patterns first (a custom slot or a library pattern). "
                     + "The test writes into the slot the wheel is showing";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunSlotHoldTest(home, status, finished); }
                catch (Exception ex)
                {
                    HoldLog("failed: " + ex);
                    try
                    {
                        finished?.Invoke("The test failed: " + ex.Message + $". If CUSTOM {home - 4} looks wrong, type "
                                         + $"SLOTRESTORE{home - 4}. See SimHub.txt.", "SLOTHOLDTEST failed: " + ex.Message, true);
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL slot hold test" };
            t.Start();
            return null;
        }

        private void RunSlotHoldTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("SLOTHOLDTEST: " + m); } catch { } };
            int target = home - 5;
            var ch = _rpmLeds.Channel;
            var lines = new List<string>();
            Action<string> note = m => { lines.Add(m); HoldLog(m); };
            string verdictHold = null, verdictSwitch = null, stoppedWhy = null;

            WheelLedChannel.WheelLedSlot own;
            if (!ch.TryReadSlot(target, out own) || own?.Rgb == null)
            {
                finished?.Invoke($"Nothing was written: could not read CUSTOM {target + 1}.",
                                 "SLOTHOLDTEST stopped before writing anything.", true);
                return;
            }
            bool loanWasOpen;
            {
                var store = SlotBackups;
                var map = store.Load();
                if (store.LastLoadCorrupt)
                {
                    finished?.Invoke("Nothing was written: the slot backup file could not be read.",
                                     "SLOTHOLDTEST stopped before writing anything.", true);
                    return;
                }
                string key;
                var entry = LightSlotBackupStore.Find(map, SlotWheelId, target, out key);
                loanWasOpen = entry != null && !entry.Restored;
            }

            PowerTestRelight();
            int k = 0;
            bool loanOpened = false;
            // A full write of numbered colors, different from anything saved.
            Func<WheelLedChannel.WheelLedSlot> writeMarker = () =>
            {
                k++;
                var slot = new WheelLedChannel.WheelLedSlot
                { Slot = (byte)target, DirectionWire = own.DirectionWire, Rgb = PowerTestMarker(k) };
                bool ok;
                if (!loanOpened && !loanWasOpen)
                {
                    string m;
                    ok = BorrowSlot(slot, out m, rawColors: true);
                    if (ok) loanOpened = true;
                }
                else
                {
                    var c = _rpmLeds?.Channel;
                    ok = c != null && c.IsReady && c.TryWriteSlot(slot, -1, quiet: true);
                }
                return ok ? slot : null;
            };

            // Keep calling `refresh` every hold-off interval, count down to the
            // pull, and go on refreshing until the power actually goes. Returns
            // how long after the start that was, or -1 if it never did.
            int refreshes = 0;
            Func<Func<bool>, int, string, double> holdUntilPull = (refresh, waitS, round) =>
            {
                var sw = Stopwatch.StartNew();
                long lastRefresh = 0;
                int fails = 0;
                refreshes = 0;
                while (sw.ElapsedMilliseconds < waitS * 1000L + PowerTestPullWaitMs)
                {
                    var c0 = _rpmLeds?.Channel;
                    if (c0 == null || !c0.IsReady) return sw.Elapsed.TotalMilliseconds;
                    if (sw.ElapsedMilliseconds - lastRefresh >= EventLookRules.HoldOffMs)
                    {
                        lastRefresh = sw.ElapsedMilliseconds;
                        if (refresh()) { refreshes++; fails = 0; }
                        else if (++fails >= 2) return sw.Elapsed.TotalMilliseconds;
                    }
                    int left = waitS - (int)(sw.ElapsedMilliseconds / 1000);
                    say(left > 0
                        ? $"{round}: the pattern is selected again every 8 s. Watch the rim for a flicker. Pull the power in {left} s."
                        : $"{round}: PULL THE POWER NOW, count to five, plug it back in. Hands off the rim while it restarts.");
                    Thread.Sleep(200);
                }
                return -1;
            };

            try
            {
                // ---------------- round 1: the select alone, on your own pattern ----------------
                var marker = writeMarker();
                int mine = k;
                bool held = false;
                if (marker == null)
                {
                    stoppedWhy = "The first write did not land, so nothing was tested.";
                }
                else
                {
                    double pulled = holdUntilPull(() =>
                    {
                        var c = _rpmLeds?.Channel;
                        return c != null && c.IsReady && c.ReassertSelection();
                    }, HoldTestShortS, "Round 1");
                    int sent = refreshes;
                    WheelLedChannel.WheelLedSlot back = null;
                    if (pulled < 0) stoppedWhy = "No power pull was seen in round 1.";
                    else if ((back = PowerTestWaitForReturn(target, say, "Round 1")) == null)
                        stoppedWhy = "The wheel did not come back within four minutes.";
                    else
                    {
                        bool original = back.Rgb.Take(own.Rgb.Length).SequenceEqual(own.Rgb);
                        bool kept = PowerTestDecode(back.Rgb) == mine;
                        bool longEnough = pulled >= EventLookRules.SaveQuietHiMs * 2;
                        held = original && longEnough;
                        note($"Round 1: one write, then the pattern selected again {sent} times, 8 s apart, for "
                           + $"{pulled / 1000.0:0} s: the wheel came back with "
                           + (original ? "its ORIGINAL colors. The save was held off."
                              : kept ? "the TEST colors. The save was NOT held off."
                              : "something else: " + LightSlotBackupStore.ToHex(back.Rgb)));
                        verdictHold =
                            held ? "Selecting the pattern the wheel is already on holds the save off, with no slot write. "
                                   + "The hold-off can send that instead of a full rewrite."
                            : original ? "Nothing was saved, but the power went too soon for that to mean the save was held off."
                            : kept ? "Selecting the pattern again does NOT hold the save off. The hold-off stays a full rewrite, "
                                     + "which works on your own patterns only. Nothing is known to hold the save off over a "
                                     + "built-in sweep."
                            : "Round 1 could not be read: the slot held something unexpected after the power cut.";
                    }
                }

                // ---------------- round 2: the built-in sweep route ----------------
                if (stoppedWhy == null && held)
                {
                    PowerTestRelight();
                    var c1 = _rpmLeds?.Channel;
                    int was = c1 != null ? c1.EffectAtOpen : -1;
                    int to = was == 1 ? 2 : 1;
                    var m2 = was >= 1 ? writeMarker() : null;
                    int mine2 = k;
                    if (c1 == null || m2 == null || !c1.SelectPatternNow(to, quiet: true))
                    {
                        note("Round 2 skipped: the wheel did not say which pattern it remembered, or would not take the "
                           + "write or the switch.");
                    }
                    else
                    {
                        double p2 = holdUntilPull(() =>
                        {
                            var c = _rpmLeds?.Channel;
                            return c != null && c.IsReady && c.ReassertSelection();
                        }, HoldTestShortS, "Round 2 (last)");
                        int sent2 = refreshes;
                        WheelLedChannel.WheelLedSlot b2 = null;
                        if (p2 < 0) stoppedWhy = "No power pull was seen in round 2.";
                        else if ((b2 = PowerTestWaitForReturn(target, say, "Round 2")) == null)
                            stoppedWhy = "The wheel did not come back within four minutes.";
                        else
                        {
                            int now = _rpmLeds?.Channel?.EffectAtOpen ?? -1;
                            bool slotSaved = PowerTestDecode(b2.Rgb) == mine2;
                            bool slotOriginal = b2.Rgb.Take(own.Rgb.Length).SequenceEqual(own.Rgb);
                            bool longEnough2 = p2 >= EventLookRules.SaveQuietHiMs * 2;
                            note($"Round 2: one write into CUSTOM {target + 1}, a switch from effect {was} to built-in sweep {to}, "
                               + $"then that sweep selected again {sent2} times, 8 s apart, for {p2 / 1000.0:0} s: the wheel came "
                               + $"back on effect {now}, with the slot holding "
                               + (slotSaved ? "the TEST colors."
                                  : slotOriginal ? "its ORIGINAL colors."
                                  : "something else: " + LightSlotBackupStore.ToHex(b2.Rgb)));
                            verdictSwitch =
                                !longEnough2 ? "The power went too soon for round 2 to mean anything."
                                : slotOriginal && now == was
                                    ? "Over a built-in sweep, selecting the sweep again holds off both the borrowed slot's colors "
                                      + "and the pattern switch. One hold-off covers both routes."
                                : (slotSaved ? "the slot's colors were saved" : "the slot's colors were not saved")
                                  + (now == to ? ", the switch was saved" : now == was ? ", the switch was not saved"
                                                                                       : $", and the wheel came back on effect {now}")
                                  + ". Over a built-in sweep the re-select does not hold everything off.";
                        }
                    }
                }
            }
            finally
            {
                string putBack;
                var c = _rpmLeds?.Channel;
                if (c == null || !EnsureLedChannelOpen())
                    putBack = loanOpened
                        ? $"The wheel was not reachable at the end, so CUSTOM {target + 1} may still hold a test color. Its own "
                          + $"colors are backed up and go back when SimHub next starts, or type SLOTRESTORE{target + 1}."
                        : $"The wheel was not reachable at the end, so CUSTOM {target + 1} may still hold a test color.";
                else
                {
                    bool ok = true; string m = null;
                    if (loanOpened) ok = RestoreSlot(target, out m);
                    else if (k > 0) ok = c.TryWriteSlot(own);
                    ok &= c.SelectPatternNow(home);
                    putBack = ok ? $"CUSTOM {target + 1} and your pattern are back as they were. Leave the wheel powered for a "
                                   + "couple of minutes so that is saved too."
                                 : "Putting it back did not fully confirm" + (m != null ? " (" + m + ")" : "")
                                   + $". Check the LIGHTSYNC tab, and SLOTRESTORE{target + 1} if CUSTOM {target + 1} looks wrong.";
                }
                lines.Add(putBack);
                HoldLog(putBack);
                try { _rpmLeds?.ReleaseStripFromBench(); } catch { }
            }

            var sb = new StringBuilder();
            sb.Append($"Slot hold test on CUSTOM {target + 1}: does selecting the pattern the wheel is already on keep it from saving?\n\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            sb.Append('\n');
            if (verdictHold != null) sb.Append("The hold-off: ").Append(verdictHold).Append('\n');
            if (verdictSwitch != null) sb.Append("Built-in sweeps: ").Append(verdictSwitch).Append('\n');
            if (stoppedWhy != null) sb.Append("Stopped early: ").Append(stoppedWhy).Append('\n');
            sb.Append("Only you can say: did the lights flicker each time the pattern was selected again, every 8 s?");
            string summary = "SLOTHOLDTEST done. " + (verdictHold ?? stoppedWhy ?? "No result.");
            finished?.Invoke(sb.ToString(), summary, true);
        }

        // =====================================================================
        // SELSAVETEST: when does the wheel save WHICH PATTERN it is on?
        // =====================================================================
        //
        // SLOTHOLDTEST showed that selecting the showing pattern again keeps a
        // slot's colors from being saved, and that it does NOT keep a pattern
        // switch from being saved: after a switch and 71 s of re-selects the
        // wheel came back on the new pattern. So the selection is saved by a
        // rule of its own, and over a built-in sweep every event switches the
        // wheel to a slot and back. Three things that rule could be:
        //
        //   a lull:  saved only once switches have stopped for a while, the
        //            way slot writes are. Then a busy stint saves nothing.
        //   at once: saved at each switch, or within seconds of it.
        //   a clock: saved every so often while switches keep coming.
        //
        // One pull tells them apart. The wheel is left alone for 30 s so its
        // memory holds the pattern it is on, then switched through the
        // built-in sweeps every 8 s, with no slot write at all, until the
        // power goes. It comes back on where it started (a lull), on what it
        // was showing when the power went (at once), or on something it was
        // showing earlier (a clock, and how long ago says how fast).
        //
        // Nothing is written into any slot, so there is nothing to back up.

        private const int SelTestSettleS = 30;

        private static void SelLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [SELSAVETEST] " + m);

        /// <summary>Start SELSAVETEST. Same contract as SLOTHOLDTEST, but any
        /// showing pattern will do as long as no library pattern is on loan
        /// to a slot (giving that loan back mid-test is a slot write).</summary>
        public string StartSelectionSaveTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 1 || home > 9)
                return "the wheel has not said which pattern it is on. Pick a pattern on the LIGHTSYNC tab first";
            if (HeldBorrowedSlot() >= 0)
                return "a library pattern is on loan to one of the wheel's slots. Pick a built-in sweep or one of the "
                     + "five custom slots first";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunSelectionSaveTest(home, status, finished); }
                catch (Exception ex)
                {
                    SelLog("failed: " + ex);
                    try
                    {
                        finished?.Invoke("The test failed: " + ex.Message + ". No slot was written. If the wheel is on the "
                                         + "wrong pattern, pick yours again on the LIGHTSYNC tab. See SimHub.txt.",
                                         "SELSAVETEST failed: " + ex.Message, true);
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL selection save test" };
            t.Start();
            return null;
        }

        private void RunSelectionSaveTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("SELSAVETEST: " + m); } catch { } };
            var lines = new List<string>();
            Action<string> note = m => { lines.Add(m); SelLog(m); };
            string verdict = null, stoppedWhy = null;

            // The built-in sweeps other than the one the wheel is on. Sweeps
            // need no slot, so switching among them writes nothing.
            var cycle = new List<int>();
            for (int e = 1; e <= 4; e++) if (e != home) cycle.Add(e);
            var log = new List<KeyValuePair<long, int>>();   // ms after the first switch, effect

            try
            {
                PowerTestRelight();

                // Leave the wheel alone long enough that what it has in memory
                // is the pattern it is on now, whatever was picked before.
                for (int left = SelTestSettleS; left > 0 && stoppedWhy == null; left--)
                {
                    var c0 = _rpmLeds?.Channel;
                    if (c0 == null || !c0.IsReady) { stoppedWhy = "The wheel went away before the test began."; break; }
                    say($"leaving the wheel alone for {left} s first, so its memory holds the pattern it is on now.");
                    Thread.Sleep(1000);
                }

                double pulled = -1;
                if (stoppedWhy == null)
                {
                    var sw = Stopwatch.StartNew();
                    long lastSwitch = -EventLookRules.HoldOffMs;
                    int idx = 0, fails = 0;
                    while (sw.ElapsedMilliseconds < HoldTestShortS * 1000L + PowerTestPullWaitMs)
                    {
                        var c0 = _rpmLeds?.Channel;
                        if (c0 == null || !c0.IsReady) { pulled = sw.Elapsed.TotalMilliseconds; break; }
                        if (sw.ElapsedMilliseconds - lastSwitch >= EventLookRules.HoldOffMs)
                        {
                            lastSwitch = sw.ElapsedMilliseconds;
                            int to = cycle[idx % cycle.Count];
                            if (c0.SelectPatternNow(to, quiet: true))
                            {
                                log.Add(new KeyValuePair<long, int>(lastSwitch, to));
                                idx++; fails = 0;
                            }
                            else if (++fails >= 2) { pulled = sw.Elapsed.TotalMilliseconds; break; }
                        }
                        int left = HoldTestShortS - (int)(sw.ElapsedMilliseconds / 1000);
                        say(left > 0
                            ? $"the bar changes pattern every 8 s. That is the test. Pull the power in {left} s."
                            : "PULL THE POWER NOW, count to five, plug it back in. Hands off the rim while it restarts.");
                        Thread.Sleep(200);
                    }
                    if (pulled < 0) stoppedWhy = "No power pull was seen.";
                }

                if (stoppedWhy == null)
                {
                    if (PowerTestWaitForReturn(0, say, "Selection test") == null)
                        stoppedWhy = "The wheel did not come back within four minutes.";
                    else
                    {
                        int now = _rpmLeds?.Channel?.EffectAtOpen ?? -1;
                        string seq = string.Join(", ", log.Select(e => $"{e.Value} at {e.Key / 1000.0:0} s"));
                        note($"The wheel was on effect {home} and was left alone for {SelTestSettleS} s. Then {log.Count} "
                           + $"switches, 8 s apart, with no slot write: {seq}. The power was seen to go at {pulled / 1000.0:0} s.");
                        note($"The wheel came back on effect {now}.");

                        int last = log.Count > 0 ? log[log.Count - 1].Value : -1;
                        int prev = log.Count > 1 ? log[log.Count - 2].Value : -1;
                        // A switch sent in the second before the pull was noticed
                        // may never have reached the wheel.
                        bool lastUnsure = log.Count > 0 && pulled - log[log.Count - 1].Key < 1500;
                        int hit = log.FindLastIndex(e => e.Value == now);

                        if (log.Count < 4 || pulled < EventLookRules.SaveQuietHiMs * 2)
                            verdict = "The power went too soon for the result to mean anything.";
                        else if (now == home)
                            verdict = "None of the switches were saved. A pattern that keeps changing puts off its own save, "
                                    + "the way slot writes do. Over a built-in sweep, events that keep coming hold that save "
                                    + "off. A lull lets it through, and by then the wheel is back on the sweep it started on.";
                        else if (hit < 0)
                            verdict = $"The wheel came back on effect {now}, which is neither where it started nor anything the "
                                    + "test selected. None of the test's switches were saved, but the wheel's memory did not "
                                    + "hold the starting pattern, so run it once more before trusting that.";
                        else if (now == last || (lastUnsure && now == prev))
                        {
                            double ago = (pulled - log[hit].Key) / 1000.0;
                            verdict = $"The wheel came back on the pattern it was showing when the power went, selected {ago:0} s "
                                    + "before. A switch is saved within seconds, whether or not more switches follow. Over a "
                                    + "built-in sweep that could be as much as two saves for every event.";
                        }
                        else
                        {
                            long from = log[hit].Key;
                            double until = hit + 1 < log.Count ? log[hit + 1].Key : pulled;
                            verdict = $"The wheel came back on effect {now}, which it was showing from {from / 1000.0:0} s to "
                                    + $"{until / 1000.0:0} s, that is {(pulled - until) / 1000.0:0} to {(pulled - from) / 1000.0:0} s "
                                    + "before the power went. The switches after it were not saved. So the pattern is saved on "
                                    + "a clock of its own while switches keep coming: not at every switch, and not only in a lull.";
                        }
                    }
                }
            }
            finally
            {
                string putBack;
                var c = _rpmLeds?.Channel;
                if (c == null || !EnsureLedChannelOpen())
                    putBack = "The wheel was not reachable at the end, so it may be on a different pattern. No slot was "
                            + "written. Pick your pattern again on the LIGHTSYNC tab.";
                else
                    putBack = c.SelectPatternNow(home)
                        ? "Your pattern is selected again. No slot was written. Leave the wheel powered for a couple of "
                          + "minutes so that is saved."
                        : "Selecting your pattern again was not confirmed. No slot was written. Pick it again on the "
                          + "LIGHTSYNC tab.";
                lines.Add(putBack);
                SelLog(putBack);
                try { _rpmLeds?.ReleaseStripFromBench(); } catch { }
            }

            var sb = new StringBuilder();
            sb.Append("Selection save test: when does the wheel save which pattern it is on?\n\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            sb.Append('\n');
            if (verdict != null) sb.Append("Result: ").Append(verdict).Append('\n');
            if (stoppedWhy != null) sb.Append("Stopped early: ").Append(stoppedWhy).Append('\n');
            sb.Append("One pull is one sample. The time the power went is known to about a second.");
            string summary = "SELSAVETEST done. " + (verdict ?? stoppedWhy ?? "No result.");
            finished?.Invoke(sb.ToString(), summary, true);
        }

        // =====================================================================
        // SELDELAYTEST: how soon after a switch is the selection saved?
        // =====================================================================
        //
        // SELSAVETEST showed a pattern switch is saved within about seven
        // seconds even while more switches keep coming. What that costs over
        // a built-in sweep depends on how much sooner than that it happens:
        // an event there switches the wheel to a borrowed slot and back, and
        // a redline flash on an upshift is over in well under a second.
        //
        // Each round leaves the wheel alone for 30 s, counts down to a power
        // pull, and makes one switch a set time before the count reaches
        // zero. The wheel comes back on the new pattern (saved in that time)
        // or the old one (not yet). The first round uses 3 s; the second uses
        // 1 s if that saved and 5 s if it did not, so two pulls put the delay
        // in one of four bands.
        //
        // A hand on a power plug is not a stopwatch, so the time that counts
        // is measured: the bar's level is changed every 150 ms after the
        // switch, and the first of those writes to fail marks the moment the
        // wheel went. Nothing is written into any slot.

        private const int SelDelayLeadS = 8;

        private static void SelDelayLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [SELDELAYTEST] " + m);

        /// <summary>Start SELDELAYTEST. Same contract and conditions as SELSAVETEST.</summary>
        public string StartSelectionDelayTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 1 || home > 9)
                return "the wheel has not said which pattern it is on. Pick a pattern on the LIGHTSYNC tab first";
            if (HeldBorrowedSlot() >= 0)
                return "a library pattern is on loan to one of the wheel's slots. Pick a built-in sweep or one of the "
                     + "five custom slots first";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunSelectionDelayTest(home, status, finished); }
                catch (Exception ex)
                {
                    SelDelayLog("failed: " + ex);
                    try
                    {
                        finished?.Invoke("The test failed: " + ex.Message + ". No slot was written. If the wheel is on the "
                                         + "wrong pattern, pick yours again on the LIGHTSYNC tab. See SimHub.txt.",
                                         "SELDELAYTEST failed: " + ex.Message, true);
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL selection delay test" };
            t.Start();
            return null;
        }

        private void RunSelectionDelayTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("SELDELAYTEST: " + m); } catch { } };
            var lines = new List<string>();
            Action<string> note = m => { lines.Add(m); SelDelayLog(m); };
            string verdict = null, stoppedWhy = null;

            var others = new List<int>();
            for (int e = 1; e <= 4; e++) if (e != home) others.Add(e);

            // One round. Returns +1 saved, 0 not saved, -1 no answer (and says why).
            // `heldMs` is how long the switch had been in place when the wheel went.
            Func<int, int, int, string, Tuple<int, double>> round = (number, aimS, to, label) =>
            {
                var c = _rpmLeds?.Channel;
                if (c == null || !EnsureLedChannelOpen()) { stoppedWhy = "The wheel was not reachable."; return Tuple.Create(-1, 0.0); }
                PowerTestRelight();
                if (!c.SelectPatternNow(home, quiet: true)) { stoppedWhy = "The wheel would not go back to its pattern."; return Tuple.Create(-1, 0.0); }

                for (int left = SelTestSettleS; left > 0; left--)
                {
                    var c0 = _rpmLeds?.Channel;
                    if (c0 == null || !c0.IsReady) { stoppedWhy = "The wheel went away between rounds."; return Tuple.Create(-1, 0.0); }
                    say($"{label}: leaving the wheel alone for {left} s first. Get a hand on the power plug.");
                    Thread.Sleep(1000);
                }

                var sw = Stopwatch.StartNew();
                long switchAt = (SelDelayLeadS - aimS) * 1000L;
                double switchedMs = -1, goneMs = -1;
                long lastPoke = 0; bool alt = false;
                int steps = c.StripLength;
                while (sw.ElapsedMilliseconds < SelDelayLeadS * 1000L + PowerTestPullWaitMs)
                {
                    var c0 = _rpmLeds?.Channel;
                    if (c0 == null || !c0.IsReady) { goneMs = sw.Elapsed.TotalMilliseconds; break; }
                    long now = sw.ElapsedMilliseconds;
                    if (switchedMs < 0 && now >= switchAt)
                    {
                        if (!c0.SelectPatternNow(to, quiet: true)) { goneMs = sw.Elapsed.TotalMilliseconds; break; }
                        switchedMs = sw.Elapsed.TotalMilliseconds;
                    }
                    // A level that keeps changing is written every time, so the
                    // write that fails says when the wheel went to within the
                    // interval, instead of to within the one-second keepalive.
                    if (switchedMs >= 0 && now - lastPoke >= 150)
                    {
                        lastPoke = now; alt = !alt;
                        try { c0.SetLevel(alt ? steps : Math.Max(1, steps - 1)); } catch { }
                    }
                    double left = (SelDelayLeadS * 1000L - now) / 1000.0;
                    say(left > 0
                        ? $"{label}: pull the power when this reaches zero: {Math.Ceiling(left):0}. The bar changes pattern on the way. Pull at zero anyway."
                        : $"{label}: PULL THE POWER NOW, count to five, plug it back in. Hands off the rim while it restarts.");
                    Thread.Sleep(25);
                }
                if (goneMs < 0) { stoppedWhy = $"No power pull was seen in round {number}."; return Tuple.Create(-1, 0.0); }
                if (switchedMs < 0)
                {
                    note($"Round {number}: the power went before the switch was made, so the round says nothing.");
                    stoppedWhy = $"Round {number} was pulled too early.";
                    return Tuple.Create(-1, 0.0);
                }
                double held = goneMs - switchedMs;

                if (PowerTestWaitForReturn(0, say, label) == null)
                {
                    stoppedWhy = "The wheel did not come back within four minutes.";
                    return Tuple.Create(-1, held);
                }
                int back = _rpmLeds?.Channel?.EffectAtOpen ?? -1;
                string what = back == to ? "the NEW pattern. The switch was saved."
                            : back == home ? "its OLD pattern. The switch was not saved."
                            : $"effect {back}, which is neither.";
                note($"Round {number}: switched from effect {home} to {to}, and the wheel went {held / 1000.0:0.0} s later "
                   + $"(aimed for {aimS} s; the true figure is up to 0.3 s less). It came back on {what}");
                return Tuple.Create(back == to ? 1 : back == home ? 0 : -1, held);
            };

            try
            {
                var r1 = round(1, 3, others[0], "Round 1 of 2");
                if (stoppedWhy == null && r1.Item1 >= 0)
                {
                    bool saved3 = r1.Item1 == 1;
                    var r2 = round(2, saved3 ? 1 : 5, others[1], "Round 2 of 2");
                    if (stoppedWhy == null && r2.Item1 >= 0)
                    {
                        bool saved2 = r2.Item1 == 1;
                        string a = $"{r1.Item2 / 1000.0:0.0} s", b = $"{r2.Item2 / 1000.0:0.0} s";
                        verdict =
                            saved3 && saved2
                                ? $"A switch is saved within about {b}. Treat it as saved at once: over a built-in sweep, every "
                                  + "event that changes color is two saves of the selection, one for the switch to the "
                                  + "borrowed slot and one for the switch back."
                            : saved3
                                ? $"A switch is saved somewhere between {b} and {a} after it is made. Over a built-in sweep, a "
                                  + "quick redline flash on an upshift is over before that and costs nothing. An event that "
                                  + "lasts longer (holding the limiter, a flag, the pit lane) costs two saves."
                            : saved2
                                ? $"A switch is saved somewhere between {a} and {b} after it is made. Over a built-in sweep, a "
                                  + "redline flash and most of a three-second flag are over before that. A longer event (the pit "
                                  + "lane) costs two saves."
                                : $"A switch is not saved within {b}. SELSAVETEST saw one saved by about 7 s, so the delay is "
                                  + "between those. Over a built-in sweep, redline flashes and flags cost nothing; the pit lane "
                                  + "costs two saves.";
                    }
                    else if (stoppedWhy == null)
                        verdict = "Round 2 gave no clear answer. Round 1: a switch " + (saved3 ? "was" : "was not")
                                + $" saved within {r1.Item2 / 1000.0:0.0} s.";
                }
                else if (stoppedWhy == null)
                    verdict = "Round 1 gave no clear answer: the wheel came back on a pattern that was neither the old nor the new one.";
            }
            finally
            {
                string putBack;
                var c = _rpmLeds?.Channel;
                if (c == null || !EnsureLedChannelOpen())
                    putBack = "The wheel was not reachable at the end, so it may be on a different pattern. No slot was "
                            + "written. Pick your pattern again on the LIGHTSYNC tab.";
                else
                    putBack = c.SelectPatternNow(home)
                        ? "Your pattern is selected again. No slot was written. Leave the wheel powered for a minute so "
                          + "that is saved."
                        : "Selecting your pattern again was not confirmed. No slot was written. Pick it again on the "
                          + "LIGHTSYNC tab.";
                lines.Add(putBack);
                SelDelayLog(putBack);
                try { _rpmLeds?.ReleaseStripFromBench(); } catch { }
            }

            var sb = new StringBuilder();
            sb.Append("Selection delay test: how soon after a pattern switch does the wheel save it?\n\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            sb.Append('\n');
            if (verdict != null) sb.Append("Result: ").Append(verdict).Append('\n');
            if (stoppedWhy != null) sb.Append("Stopped early: ").Append(stoppedWhy).Append('\n');
            sb.Append("Each round is one sample. If the wheel saves on a clock of its own rather than a set time after a "
                    + "switch, two samples can disagree with a third.");
            string summary = "SELDELAYTEST done. " + (verdict ?? stoppedWhy ?? "No result.");
            finished?.Invoke(sb.ToString(), summary, true);
        }

        // =====================================================================
        // SAVEPROBE: can the wheel be seen saving, and does it save a pattern
        // selection that did not change?
        // =====================================================================
        //
        // A power pull only says what the wheel comes back with, and when the
        // value did not change that answer is the same, saved or not. Two things
        // turn on exactly that (owner, 2026-12-07): whether re-selecting the
        // pattern the wheel is already on, which the 8 s hold-off does while
        // driving, is saved every time; and whether a switch undone within a
        // second or two still ends in a save (every short event over a
        // built-in sweep is one).
        //
        // So this listens for the save itself. If writing its storage stalls the
        // wheel, a selection read sent at that moment is answered late, and the
        // 1 kHz Trueforce stream's writes back up. Reads go out every few ms and
        // the stream's packet count is sampled alongside. Control rounds make a
        // real switch between two built-in sweeps: a stall 2.5 to 7 s later (a
        // switch was measured to be saved 3.7 to 5.4 s after it is made) says the
        // stall is the save, and only then do the other rounds mean anything.
        // Rounds where nothing is done count the stalls that happen anyway.
        //
        // Desk only, about three minutes, no power pull, nothing written into
        // any slot. The bar is lit and changes pattern a few times.

        private const int ProbeWindowMs = 12000;
        private const int ProbeBaselineMs = 20000;
        private const int ProbeIgnoreFirstMs = 500;     // the action's own traffic
        private const int ProbeSaveFromMs = 2500;
        private const int ProbeSaveToMs = 7000;
        private const int ProbeBackGapMs = 1500;
        private const int ProbeReadGapMs = 8;

        private enum ProbeKind { Nothing, Switch, Same, Back }

        private sealed class ProbeWindow
        {
            public ProbeKind Kind;
            public string Label;
            public double At;                   // clock ms of the action
            public double Length;
            public double SaveTo;               // end of the save range, from the action
            // Results
            public double SlowestRead, SlowestReadAt = -1, LongestGap, LongestGapAt = -1;
            public int Unanswered;
            public double StallAt = -1;         // first stall past ProbeIgnoreFirstMs, ms from the action
            public string StallWhat;
            public bool StallInRange;
        }

        private static void ProbeLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [SAVEPROBE] " + m);

        /// <summary>Start SAVEPROBE. Same conditions as SELDELAYTEST, without the
        /// power pull.</summary>
        public string StartSaveProbe(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 1 || home > 9)
                return "the wheel has not said which pattern it is on. Pick a pattern on the LIGHTSYNC tab first";
            if (HeldBorrowedSlot() >= 0)
                return "a library pattern is on loan to one of the wheel's slots. Pick a built-in sweep or one of the "
                     + "five custom slots first";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunSaveProbe(home, status, finished); }
                catch (Exception ex)
                {
                    ProbeLog("failed: " + ex);
                    try
                    {
                        finished?.Invoke("The probe failed: " + ex.Message + ". No slot was written. If the wheel is on the "
                                         + "wrong pattern, pick yours again on the LIGHTSYNC tab. See SimHub.txt.",
                                         "SAVEPROBE failed: " + ex.Message, true);
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL save probe" };
            t.Start();
            return null;
        }

        private void RunSaveProbe(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("SAVEPROBE: " + m); } catch { } };
            var lines = new List<string>();
            Action<string> note = m => { lines.Add(m); ProbeLog(m); };
            string stoppedWhy = null;

            int a = home <= 4 ? home : 1;
            int b = a == 1 ? 2 : 1;
            int cur = home;

            var clock = Stopwatch.StartNew();
            var reads = new List<double[]>(40000);      // { sent at, reply ms or -1 }
            var stream = new List<long[]>(300000);       // { at (us), packets sent }
            var dev = _device;
            bool streamOn = dev != null;
            int stopStream = 0;
            Thread sampler = null;
            if (streamOn)
            {
                sampler = new Thread(() =>
                {
                    while (Volatile.Read(ref stopStream) == 0)
                    {
                        long us = clock.ElapsedTicks * 1000000 / Stopwatch.Frequency;
                        long n = dev.PacketsSent;
                        lock (stream) stream.Add(new[] { us, n });
                        Thread.Sleep(1);
                    }
                })
                { IsBackground = true, Name = "TF4ALL save probe stream", Priority = ThreadPriority.AboveNormal };
                sampler.Start();
            }

            Func<bool> stillDesk = () =>
            {
                var c = _rpmLeds?.Channel;
                return c != null && c.IsReady && MasterMode != TrueforceMasterMode.Off && NothingIsPlaying;
            };
            Func<int, bool> select = e =>
            {
                var c = _rpmLeds?.Channel;
                bool ok = c != null && c.IsReady && c.SelectPatternNow(e, quiet: true, evenIfKnown: true);
                if (ok) cur = e;
                return ok;
            };
            // Read until `until` on the clock, every few ms.
            Func<double, string, bool> listen = (until, what) =>
            {
                long lastSay = -1;
                while (clock.Elapsed.TotalMilliseconds < until)
                {
                    if (!stillDesk()) return false;
                    var c = _rpmLeds?.Channel;
                    double sentAt = clock.Elapsed.TotalMilliseconds;
                    double ms = c?.TimeSelectionRead() ?? -1;
                    reads.Add(new[] { sentAt, ms });
                    long left = (long)Math.Ceiling((until - clock.Elapsed.TotalMilliseconds) / 1000.0);
                    if (left != lastSay) { lastSay = left; say($"{what}, listening ({left} s left)."); }
                    Thread.Sleep(ProbeReadGapMs);
                }
                return true;
            };

            var windows = new List<ProbeWindow>();
            var plan = new[]
            {
                ProbeKind.Switch, ProbeKind.Same, ProbeKind.Nothing,
                ProbeKind.Switch, ProbeKind.Same, ProbeKind.Back,
                ProbeKind.Switch, ProbeKind.Same, ProbeKind.Back,
                ProbeKind.Nothing, ProbeKind.Back,
            };

            // The steps. Returns why they stopped early, or null.
            Func<string> steps = () =>
            {
                try { _rpmLeds?.TakeStripForBench(_rpmLeds.Channel.StripLength); } catch { }

                // Start from a built-in sweep, and let that switch's own save
                // happen before anything is measured.
                if (cur != a)
                {
                    if (!select(a)) return "The first switch was not confirmed.";
                    if (!listen(clock.Elapsed.TotalMilliseconds + ProbeWindowMs, "Getting ready")) return "Stopped while getting ready.";
                }
                else if (!listen(clock.Elapsed.TotalMilliseconds + 5000, "Getting ready")) return "Stopped while getting ready.";
                reads.Clear();

                var baseW = new ProbeWindow { Kind = ProbeKind.Nothing, Label = "Baseline, nothing done", At = clock.Elapsed.TotalMilliseconds, Length = ProbeBaselineMs, SaveTo = ProbeSaveToMs };
                windows.Add(baseW);
                if (!listen(baseW.At + baseW.Length, "Baseline")) return "Stopped during the baseline.";

                for (int i = 0; i < plan.Length; i++)
                {
                    var kind = plan[i];
                    int other = cur == a ? b : a;
                    var w = new ProbeWindow { Kind = kind, Length = ProbeWindowMs, SaveTo = ProbeSaveToMs };
                    string round = $"Round {i + 1} of {plan.Length}";
                    w.At = clock.Elapsed.TotalMilliseconds;
                    bool ok = true;
                    switch (kind)
                    {
                        case ProbeKind.Nothing:
                            w.Label = $"nothing done (on effect {cur})";
                            break;
                        case ProbeKind.Switch:
                            w.Label = $"switch {cur} to {other}";
                            ok = select(other);
                            break;
                        case ProbeKind.Same:
                            w.Label = $"re-select {cur}, the pattern it is on";
                            var chan = _rpmLeds?.Channel;
                            ok = chan != null && chan.IsReady && chan.ReassertSelection();
                            break;
                        case ProbeKind.Back:
                            int start = cur;
                            w.Label = $"switch {start} to {other}, back to {start} {ProbeBackGapMs / 1000.0:0.0} s later";
                            w.SaveTo = ProbeSaveToMs + ProbeBackGapMs;
                            ok = select(other);
                            if (ok && !listen(w.At + ProbeBackGapMs, round)) return $"Stopped in round {i + 1}.";
                            if (ok) ok = select(start);
                            break;
                    }
                    if (!ok) return $"Round {i + 1} ({w.Label}): the wheel did not confirm it.";
                    windows.Add(w);
                    if (!listen(w.At + w.Length, round)) return $"Stopped in round {i + 1}.";
                }
                return null;
            };

            try { stoppedWhy = steps(); }
            catch (Exception ex) { stoppedWhy = "The probe failed: " + ex.Message; ProbeLog("failed: " + ex); }
            finally
            {
                Volatile.Write(ref stopStream, 1);
                try { sampler?.Join(500); } catch { }
                string putBack;
                var c = _rpmLeds?.Channel;
                if (cur == home) putBack = "The wheel is on your pattern. No slot was written.";
                else if (c == null || !EnsureLedChannelOpen())
                    putBack = "The wheel was not reachable at the end, so it may be on a different pattern. No slot was "
                            + "written. Pick your pattern again on the LIGHTSYNC tab.";
                else
                    putBack = c.SelectPatternNow(home, quiet: true, evenIfKnown: true)
                        ? "Your pattern is selected again. No slot was written."
                        : "Selecting your pattern again was not confirmed. No slot was written. Pick it again on the "
                          + "LIGHTSYNC tab.";
                ProbeLog(putBack);
                try { _rpmLeds?.ReleaseStripFromBench(); } catch { }
                lines.Add(putBack);
            }

            // ---- analysis
            long[][] st;
            lock (stream) st = stream.ToArray();
            // Thresholds from the baseline: a stall is well past anything seen
            // there, and never under 8 ms.
            var baseWin = windows.Count > 0 ? windows[0] : null;
            Func<ProbeWindow, IEnumerable<double[]>> readsIn = w =>
                reads.Where(r => r[0] >= w.At && r[0] < w.At + w.Length);
            // Gaps in the stream: from one change of the packet count to the
            // next. Returned as { start ms, length ms }.
            Func<ProbeWindow, List<double[]>> gapsIn = w =>
            {
                var gaps = new List<double[]>();
                double from = w.At * 1000, to = (w.At + w.Length) * 1000;
                long lastN = -1; double lastChange = -1;
                foreach (var s in st)
                {
                    if (s[0] < from || s[0] >= to) continue;
                    if (lastN < 0) { lastN = s[1]; lastChange = s[0]; continue; }
                    if (s[1] != lastN)
                    {
                        gaps.Add(new[] { lastChange / 1000.0, (s[0] - lastChange) / 1000.0 });
                        lastN = s[1]; lastChange = s[0];
                    }
                }
                return gaps;
            };

            double readLimit = 8, gapLimit = 8;
            bool streamUsable = false;
            if (baseWin != null)
            {
                var br = readsIn(baseWin).Where(r => r[1] >= 0).Select(r => r[1]).OrderBy(x => x).ToList();
                if (br.Count > 0)
                {
                    double max = br[br.Count - 1];
                    double p99 = br[Math.Min(br.Count - 1, (int)(br.Count * 0.99))];
                    readLimit = Math.Max(8, Math.Max(max + 4, p99 * 2));
                    note($"Baseline: {br.Count} reads, typical {br[br.Count / 2]:0.0} ms, slowest {max:0.0} ms. "
                         + $"A read slower than {readLimit:0.0} ms counts as a stall.");
                }
                var bg = gapsIn(baseWin);
                if (streamOn && bg.Count > 1000)
                {
                    streamUsable = true;
                    double gmax = bg.Max(g => g[1]);
                    gapLimit = Math.Max(8, Math.Max(gmax + 4, gmax * 2));
                    note($"Baseline: the Trueforce stream's longest pause was {gmax:0.0} ms. A pause longer than "
                         + $"{gapLimit:0.0} ms counts as a stall.");
                }
                else note("The Trueforce stream was not running steadily, so only the reads are used.");
            }

            foreach (var w in windows)
            {
                if (ReferenceEquals(w, baseWin)) continue;
                foreach (var r in readsIn(w))
                {
                    double rel = r[0] - w.At;
                    if (r[1] < 0) w.Unanswered++;
                    double ms = r[1] < 0 ? 400 : r[1];
                    if (ms > w.SlowestRead) { w.SlowestRead = ms; w.SlowestReadAt = rel; }
                    if (rel >= ProbeIgnoreFirstMs && ms > readLimit && w.StallAt < 0)
                    {
                        w.StallAt = rel;
                        w.StallWhat = r[1] < 0 ? "a read went unanswered" : $"a read took {ms:0.0} ms";
                    }
                }
                if (streamUsable)
                    foreach (var g in gapsIn(w))
                    {
                        double rel = g[0] - w.At;
                        if (g[1] > w.LongestGap) { w.LongestGap = g[1]; w.LongestGapAt = rel; }
                        if (rel >= ProbeIgnoreFirstMs && g[1] > gapLimit && (w.StallAt < 0 || rel < w.StallAt))
                        {
                            w.StallAt = rel;
                            w.StallWhat = $"the stream paused {g[1]:0.0} ms";
                        }
                    }
                w.StallInRange = w.StallAt >= ProbeSaveFromMs && w.StallAt <= w.SaveTo;
            }

            int roundNo = 0;
            foreach (var w in windows)
            {
                if (ReferenceEquals(w, baseWin)) continue;
                roundNo++;
                string stall = w.StallAt < 0 ? "no stall"
                             : $"STALL at {w.StallAt / 1000.0:0.0} s ({w.StallWhat})"
                               + (w.StallInRange ? ", in the save range" : ", outside the save range");
                note($"Round {roundNo}, {w.Label}: {stall}. Slowest read {w.SlowestRead:0.0} ms at {w.SlowestReadAt / 1000.0:0.0} s"
                     + (w.Unanswered > 0 ? $", {w.Unanswered} unanswered" : "")
                     + (streamUsable ? $"; longest stream pause {w.LongestGap:0.0} ms at {w.LongestGapAt / 1000.0:0.0} s." : "."));
            }

            // ---- verdict
            Func<ProbeKind, int> hits = k => windows.Count(w => w.Kind == k && !ReferenceEquals(w, baseWin) && w.StallInRange);
            Func<ProbeKind, int> count = k => windows.Count(w => w.Kind == k && !ReferenceEquals(w, baseWin));
            int ctl = hits(ProbeKind.Switch), ctlN = count(ProbeKind.Switch);
            int noise = windows.Count(w => w.Kind == ProbeKind.Nothing && !ReferenceEquals(w, baseWin) && w.StallAt >= 0);
            int noiseN = count(ProbeKind.Nothing);
            int same = hits(ProbeKind.Same), sameN = count(ProbeKind.Same);
            int back = hits(ProbeKind.Back), backN = count(ProbeKind.Back);

            var verdict = new List<string>();
            if (stoppedWhy == null || ctlN > 0)
            {
                if (ctlN == 0 || ctl * 2 <= ctlN)
                {
                    verdict.Add($"A real switch was followed by a stall in the save range in {ctl} of {ctlN} rounds, so the "
                                + "wheel's save cannot be seen this way: it saves without pausing anything measured here, or "
                                + "the reads held the save off. Whether an unchanged selection is saved stays open; only "
                                + "Logitech can say.");
                }
                else
                {
                    verdict.Add($"A real switch was followed by a stall {ProbeSaveFromMs / 1000.0:0.0} to {ProbeSaveToMs / 1000.0:0.0} s "
                                + $"later in {ctl} of {ctlN} rounds, so a save shows as a stall."
                                + (noise > 0 ? $" Stalls also came with nothing done ({noise} of {noiseN} quiet rounds), so "
                                              + "read the rest with care." : $" None came with nothing done ({noiseN} quiet rounds)."));
                    if (sameN > 0)
                        verdict.Add(same == 0
                            ? $"Re-selecting the pattern the wheel is on was followed by no stall (0 of {sameN}): the wheel skips "
                              + "a selection that did not change, so the 8 s hold-off costs no saves."
                            : same * 2 > sameN
                                ? $"Re-selecting the pattern the wheel is on was followed by a stall ({same} of {sameN}): the "
                                  + "wheel saves it even though nothing changed, so the 8 s hold-off costs a save every 8 s of "
                                  + "driving."
                                : $"Re-selecting the pattern the wheel is on: {same} of {sameN} rounds stalled. Unclear.");
                    if (backN > 0)
                        verdict.Add(back == 0
                            ? $"A switch undone {ProbeBackGapMs / 1000.0:0.0} s later was followed by no stall (0 of {backN}): "
                              + "switching back cancels the save, so a short event over a built-in sweep costs none."
                            : back * 2 > backN
                                ? $"A switch undone {ProbeBackGapMs / 1000.0:0.0} s later was still followed by a stall ({back} of "
                                  + $"{backN}): switching back does not cancel the save, so every event over a built-in "
                                  + "sweep costs one, even a short one."
                                : $"A switch undone {ProbeBackGapMs / 1000.0:0.0} s later: {back} of {backN} rounds stalled. Unclear.");
                }
            }

            var sb = new StringBuilder();
            sb.Append("Save probe: can the wheel be seen saving, and does it save a selection that did not change?\n\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            sb.Append('\n');
            foreach (var v in verdict) sb.Append("Result: ").Append(v).Append('\n');
            if (stoppedWhy != null) sb.Append("Stopped early: ").Append(stoppedWhy).Append('\n');
            sb.Append($"A switch was measured to be saved 3.7 to 5.4 s after it is made; the save range here is "
                    + $"{ProbeSaveFromMs / 1000.0:0.0} to {ProbeSaveToMs / 1000.0:0.0} s ("
                    + $"{(ProbeSaveToMs + ProbeBackGapMs) / 1000.0:0.0} s for a switch and its undo). Three rounds of each.");
            string summary = "SAVEPROBE done. " + (verdict.Count > 0 ? verdict[verdict.Count - 1] : stoppedWhy ?? "No result.");
            finished?.Invoke(sb.ToString(), summary, true);
        }

        // =====================================================================
        // DARKWRITETEST: can a color write on a dark strip go without the one
        // LED it lights?
        // =====================================================================
        //
        // A slot write lights at least one LED while it runs (TryWriteSlot's
        // floor step). At the redline the color is written while the flash is
        // dark, so that LED ticks on for about 10 ms just after the bar goes
        // out, the moment a driver shifts on (review, 2026-12-11). Two ways
        // round it, neither proven: write at level 0 (an old note says the
        // colors then do not show, from a time the strip stayed dark after),
        // or take the wheel's brightness to 0 around the write and put it back
        // (owner, 2026-12-11: 0 is fully dark, and the wheel keeps it).
        //
        // The test plays the redline at the desk each way in turn: the bar lit,
        // then dark, the color written 30 ms into the dark, lit again at 185 ms,
        // dark, lit, the way the flash does it. The color alternates red and
        // blue at every write, so a flash that comes up in the color it had
        // before is plain to see, and the status line says which color each
        // flash should be. The owner watches for the tick and for the color;
        // the report has the timings and a read-back of every write.
        //
        // Desk only. The slot is backed up first through BorrowSlot and put
        // back after (the showing slot when it is one of the user's own
        // patterns, the lent one over a built-in sweep). The brightness round
        // reads the brightness before every write, never sets one it could not
        // put back, puts it back after every write and checks it at the end.

        private const int DarkTestCycles = 6;
        private const int DarkTestLitMs = 700;     // the bar lit before each redline
        private const int DarkTestLeadMs = 30;     // the color write this far into the dark
        private const int DarkTestHalfMs = 185;    // one flash state, as the shipped looks

        private static void DarkLog(string m) => SimHub.Logging.Current.Info("[TF4ALL] [DARKWRITETEST] " + m);

        private sealed class DarkRound
        {
            public WheelLedChannel.DarkSlotWrite Mode;
            public string Label, Watch, Skipped;
            public readonly List<double> WriteMs = new List<double>();
            public int Writes, Failures, ReadbackWrong, Late;
        }

        /// <summary>Start DARKWRITETEST. Same contract and conditions as
        /// SELDELAYTEST, without a power pull.</summary>
        public string StartDarkWriteTest(Action<string> status, Action<string, string, bool> finished)
        {
            if (MasterMode == TrueforceMasterMode.Off) return "the plugin is switched off";
            var ch = _rpmLeds?.Channel;
            if (ch == null || !WheelHasSelectableLightPattern)
                return "this needs a wheel with LIGHTSYNC custom slots (G PRO or RS50)";
            if (_fxTestMode != 0 || _autoTuner != null || _dampCalActiveZero)
                return "another bench test is using the wheel. Let it finish first";
            if (!NothingIsPlaying)
                return "run it with no game running";
            if (!EnsureLedChannelOpen()) return "could not reach the wheel";
            int home = ch.KnownSelection;
            if (home < 1 || home > 9)
                return "the wheel has not said which pattern it is on. Pick a pattern on the LIGHTSYNC tab first";
            if (HeldBorrowedSlot() >= 0)
                return "a library pattern is on loan to one of the wheel's slots. Pick a built-in sweep or one of the "
                     + "five custom slots first";
            if (Interlocked.CompareExchange(ref _flashTestRunning, 1, 0) != 0)
                return "a test is already running";

            var t = new Thread(() =>
            {
                try { RunDarkWriteTest(home, status, finished); }
                catch (Exception ex)
                {
                    DarkLog("failed: " + ex);
                    try
                    {
                        finished?.Invoke("The test failed: " + ex.Message + ". If the rev lights look dim or dark, set the "
                                         + "brightness again on the LIGHTSYNC tab; if a slot looks wrong, pick your pattern "
                                         + "again. See SimHub.txt.",
                                         "DARKWRITETEST failed: " + ex.Message, true);
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref _flashTestRunning, 0); }
            })
            { IsBackground = true, Name = "TF4ALL dark write test" };
            t.Start();
            return null;
        }

        private static void DarkSleepUntil(Stopwatch sw, long ms)
        {
            long left = ms - sw.ElapsedMilliseconds;
            if (left > 0) Thread.Sleep((int)left);
        }

        private void RunDarkWriteTest(int home, Action<string> status, Action<string, string, bool> finished)
        {
            Action<string> say = m => { try { status?.Invoke("DARKWRITETEST: " + m); } catch { } };
            var ch = _rpmLeds.Channel;
            int steps = ch.StripLength;
            string stoppedWhy = null;

            int target = home >= 5 ? home - 5 : StageSlot();
            if (target == NoStageSlot)
            {
                finished?.Invoke("Nothing was written: no slot could be read to lend to the test.",
                                 "DARKWRITETEST stopped before writing anything: no slot to lend.", true);
                return;
            }
            WheelLedChannel.WheelLedSlot own;
            if (!ch.TryReadSlot(target, out own) || own?.Rgb == null)
            {
                finished?.Invoke($"Nothing was written: CUSTOM {target + 1} could not be read.",
                                 "DARKWRITETEST stopped before writing anything: the slot could not be read.", true);
                return;
            }
            bool loanWasOpen;
            {
                var store = SlotBackups;
                var map = store.Load();
                if (store.LastLoadCorrupt)
                {
                    finished?.Invoke("Nothing was written: the slot backup file could not be read.",
                                     "DARKWRITETEST stopped before writing anything: backup file unreadable.", true);
                    return;
                }
                string key;
                var entry = LightSlotBackupStore.Find(map, SlotWheelId, target, out key);
                loanWasOpen = entry != null && !entry.Restored;
            }

            int brightBefore = ch.TryReadBrightnessPercent();
            DarkLog($"start: home effect {home}, CUSTOM {target + 1}, own colors {LightSlotBackupStore.ToHex(own.Rgb)} "
                    + $"direction {own.DirectionWire}, brightness {brightBefore}%");

            Func<byte, byte, byte, WheelLedChannel.WheelLedSlot> solid = (r, g, b) =>
            {
                var s = new WheelLedChannel.WheelLedSlot
                {
                    Slot = (byte)target, DirectionWire = own.DirectionWire, Rgb = new byte[WheelLedChannel.LedCount * 3],
                };
                for (int i = 0; i < WheelLedChannel.LedCount; i++) { s.Rgb[i * 3] = r; s.Rgb[i * 3 + 1] = g; s.Rgb[i * 3 + 2] = b; }
                return s;
            };
            var red = solid(0xFF, 0x00, 0x00);
            var blue = solid(0x00, 0x00, 0xFF);

            var rounds = new List<DarkRound>
            {
                new DarkRound
                {
                    Mode = WheelLedChannel.DarkSlotWrite.Floor, Label = "Round 1 of 3, the old way (one LED lit for the write)",
                    Watch = "Watch for one LED ticking on just after the bar goes dark.",
                },
                new DarkRound
                {
                    Mode = WheelLedChannel.DarkSlotWrite.LevelZero, Label = "Round 2 of 3, written at level 0 (as it is now)",
                    Watch = "Watch whether each flash comes up in the NEW color, and for any LED in the dark.",
                },
                new DarkRound
                {
                    Mode = WheelLedChannel.DarkSlotWrite.BrightnessMask, Label = "Round 3 of 3, brightness taken to 0",
                    Watch = "Watch for any LED in the dark, and whether each flash comes up in the new color.",
                },
            };

            if (!_rpmLeds.TakeStripForBench(steps))
            {
                finished?.Invoke("Nothing was written: the strip could not be taken for the test.",
                                 "DARKWRITETEST stopped before writing anything: the strip was busy.", true);
                return;
            }

            bool loanOpened = false, borrowed = false;
            string putBack = null;
            try
            {
                string borrowMsg;
                borrowed = BorrowSlot(red, out borrowMsg, rawColors: true);
                if (!borrowed)
                {
                    stoppedWhy = "the first write did not land (" + (borrowMsg ?? "no detail") + "). Nothing else was written, "
                               + "and the slot was given back.";
                }
                else
                {
                    loanOpened = !loanWasOpen;
                    var showing = red;
                    foreach (var r in rounds)
                    {
                        if (stoppedWhy != null) break;
                        if (r.Mode == WheelLedChannel.DarkSlotWrite.BrightnessMask && brightBefore <= 0)
                        {
                            r.Skipped = brightBefore < 0 ? "skipped: this wheel's brightness could not be read."
                                                         : "skipped: the brightness is already 0.";
                            continue;
                        }
                        for (int s = 3; s > 0; s--)
                        {
                            ch.SetLevel(steps);
                            say($"{r.Label} starts in {s} s. {r.Watch}");
                            Thread.Sleep(1000);
                        }
                        for (int i = 1; i <= DarkTestCycles; i++)
                        {
                            if (!ch.IsReady) { stoppedWhy = "the wheel went away."; break; }
                            var next = ReferenceEquals(showing, red) ? blue : red;
                            string name = ReferenceEquals(next, red) ? "red" : "blue";
                            say($"{r.Label}: redline {i} of {DarkTestCycles}. The flash should come up {name}. {r.Watch}");

                            ch.SetLevel(steps);
                            Thread.Sleep(DarkTestLitMs);
                            // The redline: dark at once, the color written a little
                            // into the dark, lit at the end of the first state.
                            var sw = Stopwatch.StartNew();
                            ch.SetLevel(0, urgent: true);
                            DarkSleepUntil(sw, DarkTestLeadMs);
                            double t0 = sw.Elapsed.TotalMilliseconds;
                            bool ok = ch.TryWriteSlot(next, 0, quiet: true, dark: r.Mode);
                            r.WriteMs.Add(sw.Elapsed.TotalMilliseconds - t0);
                            r.Writes++;
                            if (!ok) r.Failures++;
                            if (sw.ElapsedMilliseconds > DarkTestHalfMs) r.Late++;
                            DarkSleepUntil(sw, DarkTestHalfMs);
                            ch.SetLevel(steps, urgent: true);
                            DarkSleepUntil(sw, 2 * DarkTestHalfMs);
                            ch.SetLevel(0, urgent: true);
                            DarkSleepUntil(sw, 3 * DarkTestHalfMs);
                            ch.SetLevel(steps, urgent: true);
                            DarkSleepUntil(sw, 4 * DarkTestHalfMs);

                            // What the slot holds, outside the timing.
                            WheelLedChannel.WheelLedSlot back;
                            bool same = ch.TryReadSlot(target, out back, quiet: true) && back?.Rgb != null
                                        && back.Rgb.Length >= next.Rgb.Length
                                        && back.Rgb.Take(next.Rgb.Length).SequenceEqual(next.Rgb);
                            if (!same) r.ReadbackWrong++;
                            if (same || ok) showing = next;
                            DarkLog($"{r.Label}: write {i} ({name}) {r.WriteMs[r.WriteMs.Count - 1]:0.0} ms"
                                    + $"{(ok ? "" : " NOT CONFIRMED")}, read back {(same ? "right" : "WRONG")}"
                                    + $"{(sw.ElapsedMilliseconds > 4 * DarkTestHalfMs + 50 ? ", ran late" : "")}");
                        }
                        // The brightness goes back after every masked write; this
                        // is the belt to those braces.
                        if (ch.BrightnessOwed >= 0) ch.RestoreOwedBrightness();
                    }
                }
            }
            finally
            {
                // The brightness first: it is the user's own setting, and a rev
                // bar left at 0 looks like a dead wheel.
                if (ch.BrightnessOwed >= 0) ch.RestoreOwedBrightness();
                // A first write that failed can still have opened the loan (the
                // backup goes to disk first) and selected the slot: give it back
                // too, so the wheel is not left on a borrowed, often black slot.
                bool loanHeld = borrowed ? loanOpened : (!loanWasOpen && HeldBorrowedSlot() == target);
                if (borrowed || loanHeld)
                {
                    bool ok = true;
                    string m = null;
                    if (loanHeld) ok = RestoreSlot(target, out m);
                    else ok = ch.TryWriteSlot(own);
                    // A slot write selects the slot, so a sweep has to go home.
                    if (home <= 4) ok &= ch.SelectPatternNow(home, evenIfKnown: true);
                    putBack = ok
                        ? "The slot and the pattern were put back as they were."
                        : "Putting the slot back did not fully confirm" + (m != null ? " (" + m + ")" : "")
                          + $". Check the LIGHTSYNC tab, and SLOTRESTORE{target + 1} if CUSTOM {target + 1} looks wrong.";
                }
                // Again, now that putting the slot back may have opened the
                // connection afresh after the wheel dropped mid-round.
                if (ch.BrightnessOwed >= 0 && (ch.IsReady || EnsureLedChannelOpen())) ch.RestoreOwedBrightness();
                _rpmLeds.ReleaseStripFromBench();
            }

            int brightAfter = ch.TryReadBrightnessPercent();
            int owed = ch.BrightnessOwed;

            var sb = new StringBuilder();
            sb.Append("Dark write test: can the color be written on a dark strip without one LED ticking on?\n\n");
            sb.Append($"CUSTOM {target + 1}, {(home >= 5 ? "the pattern showing" : "lent over built-in sweep " + home)}. "
                    + $"Each round: {DarkTestCycles} redlines, the color written {DarkTestLeadMs} ms into the dark, "
                    + $"lit again at {DarkTestHalfMs} ms, red and blue taking turns.\n\n");
            foreach (var r in rounds)
            {
                sb.Append(r.Label).Append(": ");
                if (r.Skipped != null) { sb.Append(r.Skipped).Append('\n'); continue; }
                if (r.Writes == 0) { sb.Append("not run.\n"); continue; }
                var ms = r.WriteMs.OrderBy(x => x).ToList();
                sb.Append($"{r.Writes} writes, {ms[ms.Count / 2]:0} ms typical, {ms[ms.Count - 1]:0} ms longest; "
                        + $"{r.Failures} not confirmed; slot read back wrong {r.ReadbackWrong} times; "
                        + $"{r.Late} ran past the lit edge.\n");
            }
            sb.Append('\n');
            sb.Append($"Brightness: {brightBefore}% before, {brightAfter}% after"
                    + (owed >= 0 ? $". IT DID NOT GO BACK: set it again on the LIGHTSYNC tab (it was {brightBefore}%)." : ".")
                    + $" Masked writes: {ch.BrightnessMasks}.\n");
            if (putBack != null) sb.Append(putBack).Append('\n');
            if (stoppedWhy != null) sb.Append("Stopped early: ").Append(stoppedWhy).Append('\n');
            sb.Append("\nWhat to report: in each round, did one LED tick on in the dark, and did each flash come up in "
                    + "the new color (the status line said which)?");
            foreach (var line in sb.ToString().Split('\n')) DarkLog(line.TrimEnd('\r'));

            string summary = "DARKWRITETEST done. "
                + (owed >= 0 ? $"The brightness did not go back: set it again on the LIGHTSYNC tab (it was {brightBefore}%)."
                   : stoppedWhy != null ? "Stopped early: " + stoppedWhy
                   : "Which rounds showed a tick, and which showed the new color?");
            finished?.Invoke(sb.ToString(), summary, true);
        }

        /// <summary>DEV (DARKWRITE): how event lighting's slot writes handle a
        /// strip meant to be dark, for the rest of this SimHub run: the write at
        /// level 0 (the default), or one LED lit for the write (the old way,
        /// which every other slot write still uses). Returns the mode now in
        /// force.</summary>
        public WheelLedChannel.DarkSlotWrite ToggleDarkWrite()
        {
            var next = WheelLedChannel.DarkWriteDefault == WheelLedChannel.DarkSlotWrite.LevelZero
                ? WheelLedChannel.DarkSlotWrite.Floor : WheelLedChannel.DarkSlotWrite.LevelZero;
            WheelLedChannel.DarkWriteDefault = next;
            SimHub.Logging.Current.Info($"[TF4ALL] [DARKWRITE] slot writes on a dark strip: {next}");
            return next;
        }
    }
}
