using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Effects;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // ABS Per tick mode and the games that do not report each pump. Per tick
    // clicks on each rising edge of the ABS flag, which is right for a game
    // that toggles the flag with the valve (Assetto Corsa). iRacing, through
    // SimHub, holds the flag on for the whole stop, which played one click and
    // then nothing. A flag held past HeldFlagMs now hands Per tick to the
    // Pulse rhythm until it drops (owner, 2026-11-29).
    public class AbsClickEffectTests
    {
        private const int SamplesPerMs = 4;   // the effect renders at 4 kHz

        // Drive the effect 1 ms at a time on a virtual clock: one frame, then
        // that millisecond's samples. flagAt(ms) is the game's ABS flag.
        private static float[] Drive(AbsClickEffect abs, int totalMs, Func<int, int> flagAt)
        {
            long now = 0;
            abs.Clock = () => now;
            var outSamples = new List<float>(totalMs * SamplesPerMs);
            var buf = new float[SamplesPerMs];
            for (int ms = 0; ms < totalMs; ms++)
            {
                now = ms * Stopwatch.Frequency / 1000;
                abs.OnTelemetry(new TelemetryFrame { AbsActive = flagAt(ms), SpeedKmh = 120 });
                Array.Clear(buf, 0, buf.Length);
                abs.RenderAdd(buf, buf.Length);
                outSamples.AddRange(buf);
            }
            return outSamples.ToArray();
        }

        private static float Peak(float[] s, int fromMs, int toMs)
        {
            float p = 0;
            for (int i = fromMs * SamplesPerMs; i < Math.Min(s.Length, toMs * SamplesPerMs); i++)
                p = Math.Max(p, Math.Abs(s[i]));
            return p;
        }

        private static AbsClickEffect PerTick() => new AbsClickEffect
        {
            Mode = AbsMode.PerTick, Enabled = true, Gain = 1f, ActiveAmp = 0.25f,
        };

        [Fact]
        public void PerTick_HeldFlag_ClicksThenPlaysThePulse()
        {
            // Held on for 800 ms, the iRacing shape.
            var abs = PerTick();
            float[] s = Drive(abs, 1000, ms => ms >= 10 && ms < 810 ? 1 : 0);

            // The click as ABS bites.
            Assert.True(Peak(s, 10, 45) > 0.05f, "no click when the flag switched on");
            // Then the pulse carries the rest of the stop: every pulse period
            // (12 Hz default, about 83 ms) from just past HeldFlagMs has sound.
            int from = 10 + AbsClickEffect.HeldFlagMs + 10;
            for (int t = from; t + 83 <= 810; t += 83)
                Assert.True(Peak(s, t, t + 83) > 0.05f, $"the pulse went quiet at {t} ms with the flag still held");
            // And it stops once the flag drops (after the 120 ms pulse hold).
            Assert.Equal(0f, Peak(s, 810 + 130, 1000));
        }

        [Fact]
        public void PerTick_ShortHold_StaysASingleClick()
        {
            // Held under HeldFlagMs: still one pump as far as anyone can tell.
            var abs = PerTick();
            float[] s = Drive(abs, 400, ms => ms >= 10 && ms < 10 + AbsClickEffect.HeldFlagMs - 30 ? 1 : 0);
            Assert.True(Peak(s, 10, 45) > 0.05f, "no click");
            Assert.Equal(0f, Peak(s, 60, 400));
        }

        [Fact]
        public void PerTick_FlagThatCyclesWithEachPump_NeverFallsBackToThePulse()
        {
            // Assetto Corsa's shape: on 30 ms, off 50 ms, for a second. Each
            // switch-on is one click (35 ms), and the gap after each click
            // stays silent, so no pulse train ever started.
            var abs = PerTick();
            float[] s = Drive(abs, 1100, ms => ms < 1000 && ms % 80 < 30 ? 1 : 0);
            for (int cycle = 0; cycle < 12; cycle++)
            {
                int start = cycle * 80;
                Assert.True(Peak(s, start, start + 35) > 0.05f, $"no click on pump {cycle + 1}");
                Assert.Equal(0f, Peak(s, start + 40, start + 79));
            }
        }

        [Fact]
        public void PulseMode_IsUnchanged_PlaysWhileTheFlagIsOn()
        {
            var abs = new AbsClickEffect { Mode = AbsMode.Pulse, Enabled = true, Gain = 1f };
            float[] s = Drive(abs, 700, ms => ms >= 10 && ms < 510 ? 1 : 0);
            for (int t = 10; t + 83 <= 510; t += 83)
                Assert.True(Peak(s, t, t + 83) > 0.05f, $"Pulse mode went quiet at {t} ms");
            Assert.Equal(0f, Peak(s, 510 + 130, 700));
        }
    }
}
