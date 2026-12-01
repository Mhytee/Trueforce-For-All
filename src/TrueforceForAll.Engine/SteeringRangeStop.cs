using System;

namespace TrueforceForAll.Core
{
    /// <summary>The stop at the edge of a wheel's rotation range, on a wheel
    /// that does not hold its own stop while our stream runs (the G923; see
    /// WheelRotationRange). Logitech's own SDK draws a G923's end stops the
    /// same way, as torque in the stream. Whoever set the range (the plugin,
    /// G HUB, a game through Logitech's SDK) does not matter: the edge is
    /// found from the axis, and the range in degrees only sizes the ramp.
    ///
    /// The input is the wheel's OWN axis. Once the range is set the wheel
    /// rescales its axis to it, so the axis reads 1 at the limit, and it stays
    /// pinned at 1 however far past the limit the rim is pushed. That is why
    /// this differs from IRacingSoftLock, whose band sits mostly beyond the
    /// limit: a band past 1 could never be reached here. This one builds over
    /// the last few degrees INSIDE the limit and is fully on at it, so a
    /// pinned axis holds the wall at full strength rather than reading as
    /// "just touching".
    ///
    /// The blend that consumes it is the soft lock's (cancel force opposing
    /// the steer, then lerp toward target by amount), so this returns the same
    /// pair.</summary>
    public static class SteeringRangeStop
    {
        /// <summary>Width of the ramp, in degrees of wheel angle before the
        /// limit. Narrow enough to read as a stop, wide enough that the wall
        /// does not arrive as a single step.</summary>
        public const float BandDeg = 6f;
        /// <summary>The ramp never covers more than this share of each side, so
        /// a narrow range still steers freely through most of its travel.</summary>
        public const float MaxBandShare = 0.2f;
        /// <summary>Weight of the axis-speed term in the target.</summary>
        public const float SpeedFactor = 0.5f;
        /// <summary>The ramp's share of each side when the range is not known
        /// (set in G HUB on a wheel that cannot report it): BandDeg at 360
        /// degrees lock to lock, the narrow end of what people pick.</summary>
        public const float UnknownRangeBandShare = BandDeg / 180f;

        /// <summary>Compute the blend inputs. axis is the wheel's position,
        /// -1..1 across the set range (1 = the right-hand limit). axisSpeed is
        /// d(axis)/dt per second. halfRangeDeg is half the set range, the
        /// travel each side of center, or 0 when nobody knows it (the ramp is
        /// then UnknownRangeBandShare of the axis). strength is the force at
        /// the wall as a share of full scale, 0..1.
        ///
        /// target carries the sign of axis; the caller maps that into its
        /// force space. The speed term firms the wall while the rim is still
        /// moving into it and softens it on the way back out, which is what
        /// keeps it from bouncing. Pinned at the limit the axis does not move,
        /// so the wall settles on strength alone.</summary>
        public static void Compute(float axis, float axisSpeed, float halfRangeDeg, float strength,
                                   out float amount, out float target)
        {
            amount = 0f;
            target = 0f;
            if (float.IsNaN(axis) || float.IsInfinity(axis)) return;

            float band = halfRangeDeg > 1f ? BandDeg / halfRangeDeg : UnknownRangeBandShare;
            if (band > MaxBandShare) band = MaxBandShare;
            float mag = Math.Abs(axis);
            amount = IRacingSoftLock.InvLerpSat(mag, 1f - band, 1f);
            if (amount <= 0f) { amount = 0f; return; }

            if (float.IsNaN(strength) || strength < 0f) strength = 0f;
            else if (strength > 1f) strength = 1f;
            if (float.IsNaN(axisSpeed) || float.IsInfinity(axisSpeed)) axisSpeed = 0f;
            float t = Math.Sign(axis) * strength + axisSpeed * SpeedFactor;
            // Never let the speed term flip the wall into a push outward.
            if (Math.Sign(t) != Math.Sign(axis)) t = 0f;
            if (t > 1f) t = 1f; else if (t < -1f) t = -1f;
            target = t;
        }
    }
}
