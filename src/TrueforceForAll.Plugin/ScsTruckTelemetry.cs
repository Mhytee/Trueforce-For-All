// Reads the SCS truck games' own telemetry (Euro Truck Simulator 2 and
// American Truck Simulator) out of the raw sample SimHub hands every plugin.
//
// SimHub's SCS reader (ETS2Reader.ETS2ManagerV2; ATSManagerV2 inherits it)
// maps only the racing-shaped fields into GameData. Everything truck-specific
// stays in the raw object: ETS2Reader.TelemetryEx, whose public Telemetry
// field is the RenCloud SCSSdkClient's SCSTelemetry. ([ExposeName("")] on that
// field is why SimHub's property tree shows it flattened, as
// GameRawData.TruckValues..., while the object itself nests it.)
//
// What we take from it:
//   - Truck identity: TruckValues.ConstantsValues.Id / Brand / Name. SimHub
//     reports no car for these games at all (see TrueforcePlugin.ScsTrucks.cs).
//   - Engine brake: TruckValues.CurrentValues.MotorValues.BrakeValues.MotorBrake.
//   - Trailer coupling: TrailerValues[i].Attached.
//   - Lift axles: Lift[] (0 = down, 1 = up) on the truck's and every trailer's
//     wheels, the axles the air suspension raises off the road.
//
// Reflection because those types live in SimHub's reader assembly, which this
// plugin does not reference. Members are resolved once per raw type and every
// read is guarded: a layout change in SimHub's reader costs us the truck
// signals, never a frame.

using System;
using System.Diagnostics;
using System.Reflection;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin
{
    internal static class ScsTruckTelemetry
    {
        private const BindingFlags PubI = BindingFlags.Public | BindingFlags.Instance;

        // Member cache. Every caller runs on SimHub's data thread.
        private static Type _rawTypeSeen;
        private static FieldInfo _telemetry;          // TelemetryEx.Telemetry (field)
        private static PropertyInfo _truckValues;     // SCSTelemetry.TruckValues
        private static PropertyInfo _trailerValues;   // SCSTelemetry.TrailerValues (Trailer[])
        private static PropertyInfo _constants;       // Truck.ConstantsValues
        private static PropertyInfo _id, _brand, _name;
        private static PropertyInfo _current;         // Truck.CurrentValues
        private static PropertyInfo _motor;           // Current.MotorValues
        private static PropertyInfo _brakes;          // Motor.BrakeValues
        private static PropertyInfo _motorBrake;      // Brakes.MotorBrake
        private static PropertyInfo _truckWheels;     // Current.WheelsValues
        private static PropertyInfo _truckLift;       // (truck) Wheels.Lift
        private static PropertyInfo _trailerAttached; // Trailer.Attached
        private static PropertyInfo _trailerWheels;   // Trailer.Wheelvalues (sic)
        private static PropertyInfo _trailerLift;     // (trailer) Wheels.Lift

        /// <summary>The SCSTelemetry object inside SimHub's raw sample, or null.</summary>
        private static object TelemetryOf(object raw)
        {
            if (raw == null) return null;
            var t = raw.GetType();
            if (!ReferenceEquals(t, _rawTypeSeen))
            {
                _rawTypeSeen = t;
                _telemetry = t.GetField("Telemetry", PubI);
                var st = _telemetry?.FieldType;
                _truckValues   = st?.GetProperty("TruckValues", PubI);
                _trailerValues = st?.GetProperty("TrailerValues", PubI);

                var truckT = _truckValues?.PropertyType;
                _constants = truckT?.GetProperty("ConstantsValues", PubI);
                var ct = _constants?.PropertyType;
                _id    = ct?.GetProperty("Id", PubI);
                _brand = ct?.GetProperty("Brand", PubI);
                _name  = ct?.GetProperty("Name", PubI);

                _current = truckT?.GetProperty("CurrentValues", PubI);
                var cur = _current?.PropertyType;
                _motor       = cur?.GetProperty("MotorValues", PubI);
                _brakes      = _motor?.PropertyType.GetProperty("BrakeValues", PubI);
                _motorBrake  = _brakes?.PropertyType.GetProperty("MotorBrake", PubI);
                _truckWheels = cur?.GetProperty("WheelsValues", PubI);
                _truckLift   = _truckWheels?.PropertyType.GetProperty("Lift", PubI);

                var trailerT = _trailerValues?.PropertyType.GetElementType();
                _trailerAttached = trailerT?.GetProperty("Attached", PubI);
                _trailerWheels   = trailerT?.GetProperty("Wheelvalues", PubI)
                                ?? trailerT?.GetProperty("WheelValues", PubI);
                _trailerLift     = _trailerWheels?.PropertyType.GetProperty("Lift", PubI);
            }
            return _telemetry?.GetValue(raw);
        }

        private static object Get(PropertyInfo p, object o)
            => p == null || o == null ? null : p.GetValue(o);

        /// <summary>The truck's SDK id (raw, "vehicle." prefix and all), brand
        /// and model name. False when there is no truck (menus) or the layout
        /// is not the one we know.</summary>
        public static bool TryReadIdentity(object raw, out string id, out string brand, out string name)
        {
            id = brand = name = null;
            try
            {
                var constants = Get(_constants, Get(_truckValues, TelemetryOf(raw)));
                if (constants == null || _id == null) return false;
                id    = Get(_id, constants) as string;
                brand = Get(_brand, constants) as string;
                name  = Get(_name, constants) as string;
                return !string.IsNullOrWhiteSpace(id);
            }
            catch { return false; }
        }

        /// <summary>One frame's truck signals. Null members were unreadable.</summary>
        public struct Signals
        {
            public bool? MotorBrake;
            public int?  AttachedTrailers;
            /// <summary>Lift of every wheel the truck and its attached trailers
            /// report, truck first, written into the caller's buffer.</summary>
            public int   LiftCount;
        }

        /// <summary>Read the per-frame truck signals. <paramref name="lift"/>
        /// is grown as needed and reused, so steady state allocates nothing
        /// beyond what SimHub's own arrays cost.</summary>
        public static Signals Read(object raw, ref float[] lift)
        {
            var s = new Signals();
            try
            {
                object tel = TelemetryOf(raw);
                if (tel == null) return s;
                object current = Get(_current, Get(_truckValues, tel));

                object brakes = Get(_brakes, Get(_motor, current));
                if (brakes != null && _motorBrake != null && _motorBrake.GetValue(brakes) is bool mb)
                    s.MotorBrake = mb;

                int n = 0;
                if (Get(_truckLift, Get(_truckWheels, current)) is float[] tl)
                    n = Append(ref lift, n, tl);

                if (Get(_trailerValues, tel) is Array trailers && _trailerAttached != null)
                {
                    int attached = 0;
                    foreach (object tr in trailers)
                    {
                        if (tr == null || !(_trailerAttached.GetValue(tr) is bool a) || !a) continue;
                        attached++;
                        if (Get(_trailerLift, Get(_trailerWheels, tr)) is float[] trl)
                            n = Append(ref lift, n, trl);
                    }
                    s.AttachedTrailers = attached;
                }
                s.LiftCount = n;
            }
            catch { /* a reader layout change: report what we have */ }
            return s;
        }

        private static int Append(ref float[] buf, int at, float[] src)
        {
            if (buf == null || buf.Length < at + src.Length)
            {
                var grown = new float[Math.Max(16, (at + src.Length) * 2)];
                if (buf != null) Array.Copy(buf, grown, at);
                buf = grown;
            }
            Array.Copy(src, 0, buf, at, src.Length);
            return at + src.Length;
        }
    }

    /// <summary>Turns the truck signals into TelemetryFrame fields, with the
    /// edge state that needs: coupling counters and lift-axle motion. One
    /// instance per SimHub source; data thread only.</summary>
    internal sealed class ScsTruckFrameFiller
    {
        // A lift axle travelling updates its lift value every frame; holding
        // "moving" this long after the last change bridges a repeated frame
        // without making the settle thud noticeably late.
        private const double MovingHoldMs = 80.0;
        private const float  LiftEpsilon  = 0.001f;

        private float[] _lift, _prevLift;
        private int     _prevLiftCount = -1;
        private long    _prevTicks;
        private long    _lastLiftChangeTicks;
        private bool    _lastMotionDown = true;   // the settle weight: lowering lands the full thud
        private float   _liftSpeed;

        private int? _prevAttached;
        private int  _coupled, _uncoupled;

        private bool _loggedEngineBrake, _loggedLift;

        public void Reset()
        {
            _prevLiftCount = -1;
            _prevAttached = null;
            _lastLiftChangeTicks = 0;
            _liftSpeed = 0f;
            _loggedEngineBrake = _loggedLift = false;
        }

        public void Fill(object raw, ref TelemetryFrame f, string gameName)
        {
            var s = ScsTruckTelemetry.Read(raw, ref _lift);
            long now = Stopwatch.GetTimestamp();
            double dtSec = _prevTicks != 0 ? (now - _prevTicks) / (double)Stopwatch.Frequency : 0.0;
            _prevTicks = now;

            // ---- Engine brake ----
            f.EngineBrakeActive = s.MotorBrake;
            if (s.MotorBrake == true && !_loggedEngineBrake)
            {
                _loggedEngineBrake = true;
                Log(gameName + " engine brake reported on (rpm " + f.Rpms.ToString("F0")
                    + ", throttle " + f.Throttle01.ToString("F2") + ")");
            }

            // ---- Trailer coupling ----
            if (s.AttachedTrailers is int att)
            {
                if (_prevAttached.HasValue && att != _prevAttached.Value)
                {
                    if (att > _prevAttached.Value) _coupled++; else _uncoupled++;
                    Log(gameName + " trailer " + (att > _prevAttached.Value ? "coupled" : "uncoupled")
                        + " (attached " + att + ")");
                }
                _prevAttached = att;
            }

            // ---- Lift axles ----
            int n = s.LiftCount;
            bool comparable = n > 0 && n == _prevLiftCount && _prevLift != null && dtSec > 0;
            float maxRate = 0f;
            if (comparable)
            {
                for (int i = 0; i < n; i++)
                {
                    float d = _lift[i] - _prevLift[i];
                    float ad = d < 0 ? -d : d;
                    if (ad <= LiftEpsilon) continue;
                    _lastLiftChangeTicks = now;
                    _lastMotionDown = d < 0;
                    float rate = (float)(ad / Math.Max(0.001, dtSec));
                    if (rate > maxRate) maxRate = rate;
                }
            }
            if (n > 0)
            {
                if (_prevLift == null || _prevLift.Length < n) _prevLift = new float[_lift.Length];
                Array.Copy(_lift, _prevLift, n);
            }
            _prevLiftCount = n;   // a changed wheel count (trailer, truck) reseeds silently

            bool moving = _lastLiftChangeTicks != 0
                && (now - _lastLiftChangeTicks) * 1000.0 / Stopwatch.Frequency < MovingHoldMs;
            if (maxRate > 0f) _liftSpeed = maxRate;
            else if (!moving) _liftSpeed = 0f;
            if (moving && !_loggedLift)
            {
                _loggedLift = true;
                Log(gameName + " lift axle moving (" + (_lastMotionDown ? "lowering" : "raising")
                    + ", " + _liftSpeed.ToString("F2") + " travel/s)");
            }

            // Implement thud's inputs. Working = the last motion was a
            // lowering, so an axle touching down lands the full thud and one
            // lifting clear lands the lighter release.
            f.ImplementWorking   = _lastMotionDown;
            f.ImplementMoving    = moving;
            f.ImplementSpeed     = _liftSpeed;
            f.ImplementLandEvent = _coupled;
            f.ImplementEvent     = _uncoupled;
        }

        private static void Log(string msg)
        {
            try { SimHub.Logging.Current.Info("[TF4ALL] " + msg); } catch { }
        }
    }
}
