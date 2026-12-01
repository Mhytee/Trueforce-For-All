using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // The rotation range is a write to hardware we do not own, so the bytes and
    // the per-wheel bounds are what we can guard: a wrong byte here either does
    // nothing or sets a range nobody asked for, and neither shows up in a build.
    public class WheelRotationRangeTests
    {
        private const ushort G923Ps = 0xC266, G923Xbox = 0xC26D, GProXbox = 0xC272, GProPs = 0xC268, Rs50 = 0xC276;

        [Fact]
        public void ClassicReport_IsF881LittleEndian()
        {
            // 360 = 0x0168: lo 0x68, hi 0x01. Report id 0 first, like F8 12.
            var r = WheelRotationRange.BuildClassicReport(360, 8);
            Assert.Equal(new byte[] { 0x00, 0xF8, 0x81, 0x68, 0x01, 0x00, 0x00, 0x00 }, r);
        }

        [Fact]
        public void ClassicReport_PadsToTheReportLength()
        {
            var r = WheelRotationRange.BuildClassicReport(900, 16);
            Assert.Equal(16, r.Length);
            Assert.Equal(0x84, r[3]);   // 900 = 0x0384
            Assert.Equal(0x03, r[4]);
            for (int i = 5; i < r.Length; i++) Assert.Equal(0, r[i]);
        }

        [Fact]
        public void ClassicReport_NeverShorterThanTheCommand()
        {
            Assert.Equal(8, WheelRotationRange.BuildClassicReport(540, 0).Length);
        }

        [Fact]
        public void HidppSet_IsBigEndianWithATrailingZero()
        {
            // mescon's capture of G HUB: 10 FF 18 2D 04 38 00 for 1080 degrees.
            var r = WheelRotationRange.BuildHidppSet(0x10, 0x18, 0x2D, 1080);
            Assert.Equal(new byte[] { 0x10, 0xFF, 0x18, 0x2D, 0x04, 0x38, 0x00 }, r);
        }

        [Fact]
        public void ParseDegrees_ReadsBigEndianParams()
        {
            var reply = new byte[] { 0x11, 0xFF, 0x18, 0x1C, 0x02, 0x1C, 0, 0 };
            Assert.Equal(540, WheelRotationRange.ParseDegrees(reply, reply.Length));
        }

        [Theory]
        [InlineData(0x00, 0x00)]   // 0: no range
        [InlineData(0x0B, 0xB8)]   // 3000: no Logitech wheel turns that far
        public void ParseDegrees_RejectsImplausibleValues(byte hi, byte lo)
        {
            var reply = new byte[] { 0x11, 0xFF, 0x18, 0x1C, hi, lo, 0, 0 };
            Assert.Equal(-1, WheelRotationRange.ParseDegrees(reply, reply.Length));
        }

        [Fact]
        public void ParseDegrees_RejectsAShortFrame()
        {
            Assert.Equal(-1, WheelRotationRange.ParseDegrees(new byte[] { 0x11, 0xFF, 0x18, 0x1C, 0x02 }, 5));
        }

        [Fact]
        public void MaxDegrees_PerWheel()
        {
            Assert.Equal(900, WheelRotationRange.MaxDegrees(G923Ps, ""));
            Assert.Equal(900, WheelRotationRange.MaxDegrees(G923Xbox, ""));
            Assert.Equal(1080, WheelRotationRange.MaxDegrees(GProXbox, "PRO Racing Wheel"));
            Assert.Equal(1080, WheelRotationRange.MaxDegrees(GProPs, null));
            Assert.Equal(2700, WheelRotationRange.MaxDegrees(Rs50, ""));
            // An RS50 in G PRO compatibility mode wears the G PRO's PID.
            Assert.Equal(2700, WheelRotationRange.MaxDegrees(GProXbox, "Logitech RS50 Base for PlayStation/PC"));
            Assert.Equal(0, WheelRotationRange.MaxDegrees(0xC24F, "G29"));
        }

        [Fact]
        public void Transport_PerWheel()
        {
            Assert.Equal(WheelRotationRange.Transport.ClassicF8, WheelRotationRange.TransportFor(G923Ps, ""));
            Assert.Equal(WheelRotationRange.Transport.Hidpp, WheelRotationRange.TransportFor(G923Xbox, ""));
            Assert.Equal(WheelRotationRange.Transport.Hidpp, WheelRotationRange.TransportFor(GProXbox, ""));
            Assert.Equal(WheelRotationRange.Transport.Hidpp, WheelRotationRange.TransportFor(Rs50, ""));
            // A G PRO on the PlayStation G923's PID keeps its HID++ layout.
            Assert.Equal(WheelRotationRange.Transport.Hidpp, WheelRotationRange.TransportFor(G923Ps, "PRO Racing Wheel"));
            Assert.Equal(WheelRotationRange.Transport.None, WheelRotationRange.TransportFor(0xC24F, ""));
        }

        [Fact]
        public void OnlyTheG923NeedsTheStopDrawn()
        {
            Assert.False(WheelRotationRange.HoldsOwnStopWhileStreaming(G923Ps, ""));
            Assert.False(WheelRotationRange.HoldsOwnStopWhileStreaming(G923Xbox, ""));
            Assert.True(WheelRotationRange.HoldsOwnStopWhileStreaming(GProXbox, ""));
            Assert.True(WheelRotationRange.HoldsOwnStopWhileStreaming(Rs50, ""));
            Assert.True(WheelRotationRange.HoldsOwnStopWhileStreaming(G923Xbox, "PRO Racing Wheel"));
        }

        [Fact]
        public void Clamp_KeepsInsideTheWheelAndOnTheDirectDriveGrid()
        {
            Assert.Equal(900, WheelRotationRange.Clamp(1080, G923Ps, ""));
            Assert.Equal(180, WheelRotationRange.Clamp(90, G923Ps, ""));
            Assert.Equal(365, WheelRotationRange.Clamp(365, G923Ps, ""));      // G923: any whole degree
            Assert.Equal(370, WheelRotationRange.Clamp(365, GProXbox, ""));    // 0x8138 works in 10s
            Assert.Equal(1080, WheelRotationRange.Clamp(2700, GProXbox, ""));
            Assert.Equal(0, WheelRotationRange.Clamp(0, G923Ps, ""));          // 0 stays "no range"
            Assert.Equal(0, WheelRotationRange.Clamp(540, 0xC24F, ""));        // not a wheel we set
        }

        [Fact]
        public void OnlyTheDirectDriveWheelsAreFollowed()
        {
            Assert.True(WheelRotationRange.FollowsWheelMenu(GProXbox, ""));
            Assert.True(WheelRotationRange.FollowsWheelMenu(GProPs, ""));
            Assert.True(WheelRotationRange.FollowsWheelMenu(Rs50, ""));
            Assert.True(WheelRotationRange.FollowsWheelMenu(G923Ps, "PRO Racing Wheel"));
            Assert.False(WheelRotationRange.FollowsWheelMenu(G923Ps, ""));     // no read-back at all
            Assert.False(WheelRotationRange.FollowsWheelMenu(G923Xbox, ""));   // no menu, no announcements
            Assert.False(WheelRotationRange.FollowsWheelMenu(0xC24F, ""));
        }

        [Theory]
        [InlineData(true,  true,  0,   WheelRotationRange.SyncTarget.Car)]
        [InlineData(true,  true,  540, WheelRotationRange.SyncTarget.Car)]
        [InlineData(true,  false, 540, WheelRotationRange.SyncTarget.Game)]
        [InlineData(false, true,  540, WheelRotationRange.SyncTarget.OtherGames)] // a car's value is unused without the game's entry
        [InlineData(false, false, 540, WheelRotationRange.SyncTarget.OtherGames)]
        [InlineData(false, true,  0,   WheelRotationRange.SyncTarget.None)]       // the plugin leaves this wheel alone
        [InlineData(false, false, 0,   WheelRotationRange.SyncTarget.None)]
        public void AWheelChangeIsSavedWhereTheRotationCameFrom(bool game, bool car, int other, WheelRotationRange.SyncTarget expected)
        {
            Assert.Equal(expected, WheelRotationRange.SyncTargetFor(game, car, other));
        }
    }

    // The stop drawn at the edge of a range we set on a G923. The axis reads 1
    // at the limit and stays pinned there, so the wall must be fully on AT 1.
    public class SteeringRangeStopTests
    {
        private const float Half = 180f;   // a 360 degree range
        private const float Band = SteeringRangeStop.BandDeg / Half;

        [Fact]
        public void NothingInsideTheBand()
        {
            SteeringRangeStop.Compute(1f - Band - 0.01f, 0f, Half, 1f, out var amount, out var target);
            Assert.Equal(0f, amount);
            Assert.Equal(0f, target);
        }

        [Fact]
        public void FullyOnAtThePinnedLimit()
        {
            SteeringRangeStop.Compute(1f, 0f, Half, 1f, out var amount, out var target);
            Assert.Equal(1f, amount);
            Assert.Equal(1f, target);
            SteeringRangeStop.Compute(-1f, 0f, Half, 0.6f, out amount, out target);
            Assert.Equal(1f, amount);
            Assert.Equal(-0.6f, target, 3);
        }

        [Fact]
        public void RampsAcrossTheBand()
        {
            SteeringRangeStop.Compute(1f - Band * 0.5f, 0f, Half, 1f, out var amount, out _);
            Assert.InRange(amount, 0.45f, 0.55f);
        }

        [Fact]
        public void MovingInFirmsItAndComingOutSoftensIt()
        {
            SteeringRangeStop.Compute(1f, 0f, Half, 0.5f, out _, out var still);
            SteeringRangeStop.Compute(1f, 0.4f, Half, 0.5f, out _, out var intoIt);
            SteeringRangeStop.Compute(1f, -0.4f, Half, 0.5f, out _, out var outOfIt);
            Assert.True(intoIt > still);
            Assert.True(outOfIt < still);
        }

        [Fact]
        public void SpeedNeverTurnsTheWallOutward()
        {
            SteeringRangeStop.Compute(1f, -10f, Half, 0.5f, out _, out var target);
            Assert.True(target >= 0f);
        }

        [Fact]
        public void BandIsCappedOnANarrowRange()
        {
            // 180 degrees lock to lock: 6 of 90 per side would be fine, but on
            // something absurd like 20 per side the band must not eat the travel.
            SteeringRangeStop.Compute(0.7f, 0f, 20f, 1f, out var amount, out _);
            Assert.Equal(0f, amount);
        }

        [Fact]
        public void BadInputsDoNothing()
        {
            SteeringRangeStop.Compute(float.NaN, 0f, Half, 1f, out var a1, out _);
            SteeringRangeStop.Compute(float.PositiveInfinity, 0f, 0f, 1f, out var a2, out _);
            Assert.Equal(0f, a1);
            Assert.Equal(0f, a2);
        }

        [Fact]
        public void AnUnknownRangeStillGetsAStopAtTheAxisEnd()
        {
            // A rotation set in G HUB on a PlayStation G923: nobody knows the
            // degrees, but the axis still pins at the edge, so the wall holds
            // there and ramps over a fixed share of the axis.
            SteeringRangeStop.Compute(1f, 0f, 0f, 1f, out var pinned, out var target);
            Assert.Equal(1f, pinned);
            Assert.Equal(1f, target);
            float share = SteeringRangeStop.UnknownRangeBandShare;
            SteeringRangeStop.Compute(1f - share * 0.5f, 0f, 0f, 1f, out var half, out _);
            Assert.InRange(half, 0.45f, 0.55f);
            SteeringRangeStop.Compute(1f - share - 0.01f, 0f, 0f, 1f, out var inside, out _);
            Assert.Equal(0f, inside);
        }
    }
}
