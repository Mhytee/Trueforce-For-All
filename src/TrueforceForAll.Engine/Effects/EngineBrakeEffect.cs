// Engine brake: the staccato bark of a truck's compression-release brake (a
// "jake brake"). With the brake switched on and the throttle closed, the
// engine opens its exhaust valves at the top of each compression stroke and
// dumps the squeezed air: one hard crack per cylinder, at the same rate the
// engine would fire, and much harsher than firing. Fuel is cut while it works,
// so the bark takes over from the firing pulse: the effect sits in the
// road-feel ducking tier, which dims Engine pulse underneath it.
//
// Driven by TelemetryFrame.EngineBrakeActive (Euro Truck Simulator 2 and
// American Truck Simulator, the SDK's motor-brake flag); inert everywhere
// else. The rhythm comes from the active engine's firing pattern through
// LayoutSource, so a Scania V8 barks with a V8 lope and an inline-6 with an
// even rattle, and a per-truck engine override changes both voices at once.
//
// Each crack is a short decaying burst: a tone at BarkFreq for the body, plus
// low-passed noise for the air blast (Rasp sets the mix). The decay is
// clamped to under half the gap between cracks, so a high-rpm V8 stays a
// rattle instead of smearing into a hum. A DC blocker keeps the one-sided
// attack of each crack from turning into a steady pull on the rim.

using System;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin.Effects
{
    public sealed class EngineBrakeEffect : TelemetryEffect
    {
        public override string Name => "Engine brake";

        /// <summary>Peak amplitude of one crack at full braking rpm. Cracks are
        /// short, so this sits above the sustained voices: measured at 1400
        /// rpm the bark's RMS lands just over a coasting Engine pulse after
        /// the ducker's default 0.6 depth, so the brake takes over the engine
        /// note rather than whispering under it.</summary>
        public float PeakAmp { get; set; } = 0.55f;

        /// <summary>Tone inside each crack (Hz): the pitch of the bark.</summary>
        public float BarkFreq { get; set; } = 90f;

        /// <summary>How much of each crack is air blast (noise) rather than
        /// tone, 0..1. Higher reads rougher and more like exhaust.</summary>
        public float Rasp { get; set; } = 0.35f;

        /// <summary>The engine layout the bark follows. The plugin points this
        /// at Engine pulse's effective layout, so both voices always agree on
        /// the engine. Null falls back to an even-fire six.</summary>
        public Func<EngineLayout> LayoutSource { get; set; }

        // Below this the brake has nothing to work with: real compression
        // brakes drop out a little above idle (trucks idle near 600 rpm). The
        // bark fades in over the next FadeRpm and gains weight up to
        // FullRpm, where an engine brake does its strongest work.
        private const double CutoutRpm = 850.0;
        private const double FadeRpm   = 250.0;
        private const double FullRpm   = 2000.0;
        // A foot on the throttle cancels the engine brake, as on a real truck.
        private const double ThrottleCancel = 0.08;

        private const double SampleRate = 4000.0;
        private const double DecayMs    = 7.0;     // crack decay at low rpm
        private const float  AttackMs   = 40f;     // brake coming on
        private const float  ReleaseMs  = 90f;     // brake letting go
        private const float  Jitter     = 0.12f;   // crack-to-crack loudness spread
        private const double DcPole     = 0.995;   // ~3 Hz DC blocker at 4 kHz

        // Phase 6 contract: an engine-mode voice above the ambience it
        // replaces, in the band its cracks actually occupy.
        public override EffectClass PriorityClass => EffectClass.Transient;
        public override void GetCurrentBand(out double loHz, out double hiHz)
        {
            double fire = _cyclesPerSec * Math.Max(1, _pulses?.Pos.Length ?? 6);
            loHz = Math.Max(15.0, Math.Min(fire * 0.8, BarkFreq * 0.6));
            hiHz = Math.Min(400.0, Math.Max(BarkFreq * 2.0, fire * 2.0));
        }

        // Pulse positions over one 720° cycle, sorted, swapped as one object so
        // the render thread never sees a half-built pattern.
        private sealed class Pulses
        {
            public double[] Pos;
            public double[] Amp;
        }
        private volatile Pulses _pulses;
        private EngineLayout? _pulsesLayout;

        // Telemetry -> render.
        private double _cyclesPerSec;       // engine cycles (two revolutions) per second
        private float  _targetLevel;        // 0..1, set in OnTelemetry / TestUpdate

        // Render state.
        private float  _level;              // smoothed toward _targetLevel
        private double _cyclePhase;         // [0, 1) through the 720° cycle
        private int    _crackAge = -1;      // samples since the last crack, -1 = none
        private double _crackEnv;           // current crack envelope
        private float  _noiseLp;
        private double _dcX1, _dcY1;
        private uint   _rng = 0x9E3779B9u;

        /// <summary>Cracks fired since construction. Tests read it to check the
        /// bark rate follows the engine's firing rate.</summary>
        internal long CracksFired;

        public override bool IsActive
            => IsTesting || (Enabled && (_targetLevel > 0f || _level > 0.001f));

        /// <summary>The smoothed brake level: what the ducker dims Engine pulse by.</summary>
        public override double ActivityLevel => _level;

        public override void SeedNoise(int seed) => _rng = (uint)seed | 1u;

        public override void OnTelemetry(TelemetryFrame f)
        {
            if (IsSyntheticTest) return;
            RefreshPattern();

            double rpm = f.Rpms;
            bool on = f.EngineBrakeActive == true
                      && f.Throttle01 < ThrottleCancel
                      && !double.IsNaN(rpm) && !double.IsInfinity(rpm)
                      && rpm > CutoutRpm && rpm < 20000
                      && _pulses != null;
            if (!on)
            {
                _targetLevel = 0f;
                return;
            }
            _cyclesPerSec = rpm / 120.0;
            _targetLevel = Strength(rpm);
        }

        /// <summary>0..1 braking weight at this rpm: fades in just above the
        /// cutout, then gains toward full at FullRpm.</summary>
        private static float Strength(double rpm)
        {
            double fade = Math.Min(1.0, Math.Max(0.0, (rpm - CutoutRpm) / FadeRpm));
            double rise = Math.Min(1.0, Math.Max(0.0, (rpm - (CutoutRpm + FadeRpm)) / (FullRpm - CutoutRpm - FadeRpm)));
            return (float)(fade * (0.6 + 0.4 * rise));
        }

        /// <summary>Rebuild the crack positions when the engine layout changes.
        /// An electric drivetrain has no compression to release: no pattern,
        /// so the effect stays silent.</summary>
        private void RefreshPattern()
        {
            EngineLayout layout = EngineLayout.Auto;
            try { if (LayoutSource != null) layout = LayoutSource(); }
            catch { layout = EngineLayout.Auto; }
            if (_pulsesLayout == layout && (_pulses != null || layout == EngineLayout.Electric)) return;
            _pulsesLayout = layout;

            if (layout == EngineLayout.Electric) { _pulses = null; return; }
            // A user-typed custom pattern lives on Engine pulse; the bark keeps
            // to the even six rather than guess at it.
            var pattern = FiringPatternDb.ResolveLayout(layout == EngineLayout.Custom ? EngineLayout.Auto : layout);
            int n = pattern?.Pulses ?? 0;
            if (n < 1)
            {
                pattern = FiringPatternDb.ResolveLayout(EngineLayout.Auto);
                n = pattern.Pulses;
            }
            var pos = new double[n];
            var amp = new double[n];
            for (int i = 0; i < n; i++)
            {
                double p = pattern.Positions[i];
                p -= Math.Floor(p);                 // keep inside [0, 1)
                pos[i] = p;
                amp[i] = pattern.Amplitudes != null && i < pattern.Amplitudes.Length
                    ? pattern.Amplitudes[i] : 1.0;
            }
            Array.Sort(pos, amp);
            _pulses = new Pulses { Pos = pos, Amp = amp };
        }

        public override void RenderAdd(float[] buffer, int count)
        {
            if (!Enabled && !IsTesting) { _level = 0f; return; }

            var pulses = _pulses;
            float target = _targetLevel;
            if (pulses == null || (target <= 0f && _level <= 0.0005f && _crackAge < 0))
            {
                if (target <= 0f) _level = 0f;
                return;
            }

            double step = _cyclesPerSec / SampleRate;
            if (!(step > 0) || step > 0.05) step = 0;   // NaN, stopped, or garbage

            int n = pulses.Pos.Length;
            // Decay: never longer than ~45% of the gap between cracks.
            double gapSamples = step > 0 ? 1.0 / (step * n) : double.MaxValue;
            double tauSamples = Math.Min(DecayMs * SampleRate / 1000.0, 0.45 * gapSamples);
            if (tauSamples < 1.0) tauSamples = 1.0;
            double decayPerSample = Math.Exp(-1.0 / tauSamples);

            float levelUp   = (float)(1.0 - Math.Exp(-1000.0 / (AttackMs  * SampleRate)));
            float levelDown = (float)(1.0 - Math.Exp(-1000.0 / (ReleaseMs * SampleRate)));
            double toneStep = 2.0 * Math.PI * Math.Max(10.0, BarkFreq) / SampleRate;
            float rasp = Math.Min(1f, Math.Max(0f, Rasp));
            const float NoiseLpAlpha = 0.38f;       // one-pole at ~300 Hz
            float outScale = PeakAmp * Gain * DuckMultiplier;

            double env = _crackAge >= 0 ? _crackEnv : 0.0;
            double phase = _cyclePhase;
            for (int i = 0; i < count; i++)
            {
                _level += (target - _level) * (target > _level ? levelUp : levelDown);

                // Advance through the cycle; a crack fires on every pulse
                // position crossed (wrap included).
                double prev = phase;
                phase += step;
                bool wrapped = phase >= 1.0;
                if (wrapped) phase -= 1.0;
                if (step > 0)
                {
                    for (int p = 0; p < n; p++)
                    {
                        double at = pulses.Pos[p];
                        bool crossed = wrapped ? (at > prev || at <= phase) : (at > prev && at <= phase);
                        if (!crossed) continue;
                        float j = 1f + Jitter * (NextNoise() * 0.5f);
                        env = pulses.Amp[p] * j;
                        _crackAge = 0;
                        CracksFired++;
                    }
                }

                double x = 0.0;
                if (_crackAge >= 0)
                {
                    _noiseLp += NoiseLpAlpha * (NextNoise() - _noiseLp);
                    // cos starts the crack at its peak: the hard edge is the crack.
                    double tone = Math.Cos(toneStep * _crackAge);
                    x = env * ((1.0 - rasp) * tone + rasp * 1.6 * _noiseLp);
                    env *= decayPerSample;
                    _crackAge++;
                    if (env < 1e-4) _crackAge = -1;
                }

                // DC blocker, then level and gain.
                double y = x - _dcX1 + DcPole * _dcY1;
                _dcX1 = x; _dcY1 = y;
                buffer[i] += (float)(y * _level) * outScale;
            }
            _cyclePhase = phase;
            _crackEnv = env;
            if (target <= 0f && _level < 0.0005f) { _level = 0f; }
        }

        /// <summary>Uniform noise in [-1, 1] (xorshift32).</summary>
        private float NextNoise()
        {
            uint r = _rng;
            r ^= r << 13; r ^= r >> 17; r ^= r << 5;
            _rng = r;
            return (r / (float)uint.MaxValue) * 2f - 1f;
        }

        // Synthetic test: a loaded truck rolling down a grade with the brake
        // on, rpm sagging from 1900 to 1200 as it holds the speed, then the
        // driver touching the throttle and the bark cutting out.
        private const int TestMs = 3000;

        public override int TestPlay()
        {
            RefreshPattern();
            StartTest(TestMs);
            TestUpdate(0.0);
            return TestMs;
        }

        public override void TestUpdate(double phase01)
        {
            if (_pulses == null) RefreshPattern();
            if (_pulses == null) { _targetLevel = 0f; return; }   // electric engine selected
            double rpm = 1900.0 - 700.0 * Math.Min(1.0, phase01 / 0.85);
            _cyclesPerSec = rpm / 120.0;
            _targetLevel = phase01 < 0.85 ? Strength(rpm) : 0f;
        }

        public override void OnTelemetryStall()
        {
            _targetLevel = 0f;
        }

        public override void Reset()
        {
            _targetLevel = 0f;
            _level = 0f;
            _crackAge = -1;
            _crackEnv = 0;
            _cyclePhase = 0;
            _noiseLp = 0f;
            _dcX1 = 0; _dcY1 = 0;
            _pulsesLayout = null;   // re-read the (possibly new) car's engine
        }
    }
}
