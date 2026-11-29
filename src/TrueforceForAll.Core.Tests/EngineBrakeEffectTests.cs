using System;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Effects;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // Engine brake (SCS truck games). Nobody on the team owns the games, so
    // these pin the behavior a player would otherwise be the first to find:
    // when it barks, when it must stay silent, and that the bark keeps the
    // engine's rhythm.
    public class EngineBrakeEffectTests
    {
        private const int OneSecond = 4000;   // the effect renders at 4 kHz

        private static TelemetryFrame Truck(double rpm, bool? brake, double throttle = 0.0) =>
            new TelemetryFrame { Rpms = rpm, MaxRpm = 2500, Throttle01 = throttle, SpeedKmh = 70, EngineBrakeActive = brake };

        private static float[] Render(EngineBrakeEffect fx, int samples)
        {
            var buf = new float[samples];
            int done = 0;
            while (done < samples)
            {
                int n = Math.Min(16, samples - done);   // engine-sized batches
                var part = new float[n];
                fx.RenderAdd(part, n);
                Array.Copy(part, 0, buf, done, n);
                done += n;
            }
            return buf;
        }

        private static double Rms(float[] b, int from = 0)
        {
            double s = 0; int n = 0;
            for (int i = from; i < b.Length; i++) { s += b[i] * (double)b[i]; n++; }
            return n == 0 ? 0 : Math.Sqrt(s / n);
        }

        private static EngineBrakeEffect Make(EngineLayout layout = EngineLayout.Auto)
        {
            var fx = new EngineBrakeEffect { LayoutSource = () => layout };
            fx.SeedNoise(1234);
            return fx;
        }

        [Fact]
        public void Silent_WithoutTheFlag()
        {
            var fx = Make();
            fx.OnTelemetry(Truck(1500, brake: null));
            Assert.Equal(0.0, Rms(Render(fx, OneSecond)), 6);
            fx.OnTelemetry(Truck(1500, brake: false));
            Assert.Equal(0.0, Rms(Render(fx, OneSecond)), 6);
            Assert.False(fx.IsActive);
        }

        [Fact]
        public void Barks_WithTheBrakeOnAndThrottleClosed()
        {
            var fx = Make();
            fx.OnTelemetry(Truck(1500, brake: true));
            var b = Render(fx, OneSecond);
            Assert.True(Rms(b, OneSecond / 2) > 0.02, "expected a clear bark");
            Assert.True(fx.ActivityLevel > 0.5, "the ducker should see it");
        }

        [Fact]
        public void Throttle_CancelsTheBark()
        {
            var fx = Make();
            fx.OnTelemetry(Truck(1500, brake: true));
            Render(fx, OneSecond);
            fx.OnTelemetry(Truck(1500, brake: true, throttle: 0.5));
            var b = Render(fx, OneSecond);
            // Released within a few time constants; the tail is silent.
            Assert.True(Rms(b, OneSecond / 2) < 1e-3);
        }

        [Fact]
        public void Silent_NearIdle()
        {
            var fx = Make();
            fx.OnTelemetry(Truck(650, brake: true));
            Assert.Equal(0.0, Rms(Render(fx, OneSecond)), 6);
        }

        [Fact]
        public void Silent_ForAnElectricDrivetrain()
        {
            var fx = Make(EngineLayout.Electric);
            fx.OnTelemetry(Truck(1500, brake: true));
            Assert.Equal(0.0, Rms(Render(fx, OneSecond)), 6);
        }

        [Theory]
        [InlineData(EngineLayout.Auto, 1500.0, 6)]          // even-fire six
        [InlineData(EngineLayout.Inline6, 1800.0, 6)]
        [InlineData(EngineLayout.V8CrossPlane, 1500.0, 8)]  // a Scania V8
        public void BarkRate_FollowsTheFiringRate(EngineLayout layout, double rpm, int cylinders)
        {
            var fx = Make(layout);
            fx.OnTelemetry(Truck(rpm, brake: true));
            Render(fx, OneSecond);                 // settle
            long before = fx.CracksFired;
            Render(fx, OneSecond);
            long cracks = fx.CracksFired - before;
            double expected = rpm / 120.0 * cylinders;   // one crack per cylinder per 720°
            Assert.InRange(cracks, expected - 2, expected + 2);
        }

        [Fact]
        public void Stall_DropsTheBark()
        {
            var fx = Make();
            fx.OnTelemetry(Truck(1500, brake: true));
            Render(fx, OneSecond);
            fx.OnTelemetryStall();
            var b = Render(fx, OneSecond);
            Assert.True(Rms(b, OneSecond / 2) < 1e-3);
        }
    }

    // Trailer coupling in the truck games lands the full Implement thud
    // through its own counter; uncoupling uses the light one.
    public class ImplementThudLandEventTests
    {
        private static TelemetryFrame Truck(int land, int light) => new TelemetryFrame
        {
            ImplementWorking = true, ImplementMoving = false, ImplementSpeed = 0f,
            ImplementLandEvent = land, ImplementEvent = light,
        };

        private static float Peak(ImplementThudEffect fx)
        {
            var buf = new float[2000];
            fx.RenderAdd(buf, buf.Length);
            float p = 0f;
            foreach (var v in buf) p = Math.Max(p, Math.Abs(v));
            return p;
        }

        [Fact]
        public void FirstSight_Seeds_WithoutAThud()
        {
            var fx = new ImplementThudEffect();
            fx.OnTelemetry(Truck(land: 3, light: 2));
            Assert.Equal(0f, Peak(fx));
        }

        [Fact]
        public void Coupling_LandsHarderThanUncoupling()
        {
            var couple = new ImplementThudEffect();
            couple.OnTelemetry(Truck(0, 0));
            couple.OnTelemetry(Truck(1, 0));
            float landPeak = Peak(couple);

            var uncouple = new ImplementThudEffect();
            uncouple.OnTelemetry(Truck(0, 0));
            uncouple.OnTelemetry(Truck(0, 1));
            float lightPeak = Peak(uncouple);

            Assert.True(landPeak > 0f, "coupling should thud");
            Assert.True(lightPeak > 0f, "uncoupling should thud");
            Assert.True(landPeak > lightPeak * 1.3f, "coupling is the full landing");
        }

        [Fact]
        public void CounterDecrease_ReseedsSilently()
        {
            var fx = new ImplementThudEffect();
            fx.OnTelemetry(Truck(5, 0));
            fx.OnTelemetry(Truck(0, 0));   // a game or plugin restart
            Assert.Equal(0f, Peak(fx));
        }
    }
}
