using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class UsageHealthTests
    {
        private const string Day1 = "2026-12-06";
        private const string Day2 = "2026-12-07";

        private static bool Obs(UsageHealth h, string day = Day1, bool stream = false, bool game = false,
            bool data = false, bool fx = false, bool panel = false, string tap = null, string upd = null)
            => h.Observe(day, stream, game, data, fx, panel, tap, upd);

        [Fact]
        public void NothingHappenedIsAnEmptyObject()
        {
            var h = new UsageHealth();
            Obs(h);
            Assert.Equal("{}", h.ToJson());
        }

        [Fact]
        public void FlagsOnlyEverTurnOnWithinADay()
        {
            var h = new UsageHealth();
            Assert.True(Obs(h, stream: true, fx: true));
            Assert.False(Obs(h));                       // nothing new, nothing lost
            Assert.Equal("{\"stream\":true,\"fx\":true}", h.ToJson());
        }

        [Fact]
        public void KeyOrderIsFixed()
        {
            var h = new UsageHealth();
            Obs(h, panel: true, tap: "Tapping", upd: UsageHealth.UpdCurrent, data: true, game: true, fx: true, stream: true);
            Assert.Equal(
                "{\"stream\":true,\"game\":true,\"data\":true,\"fx\":true,\"panel\":true,\"tap\":\"tapping\",\"upd\":\"current\"}",
                h.ToJson());
        }

        [Fact]
        public void ANewDayStartsFromNothing()
        {
            var h = new UsageHealth();
            Obs(h, stream: true, upd: UsageHealth.UpdAvailable);
            Assert.True(Obs(h, day: Day2));
            Assert.Equal("{}", h.ToJson());
            Assert.Equal(Day2, h.Day);
        }

        [Theory]
        [InlineData(UsageHealth.UpdFailed,    UsageHealth.UpdCurrent,   "current")]
        [InlineData(UsageHealth.UpdCurrent,   UsageHealth.UpdFailed,    "current")]
        [InlineData(UsageHealth.UpdAvailable, UsageHealth.UpdCurrent,   "available")]
        [InlineData(UsageHealth.UpdFailed,    UsageHealth.UpdAvailable, "available")]
        [InlineData(UsageHealth.UpdCurrent,   null,                     "current")]
        public void UpdateResultOnlyClimbs(string first, string second, string expected)
        {
            var h = new UsageHealth();
            Obs(h, upd: first);
            Obs(h, upd: second);
            Assert.Equal(expected, h.Upd);
        }

        [Fact]
        public void UnknownUpdateValueIsIgnored()
        {
            var h = new UsageHealth();
            Obs(h, upd: "maybe");
            Assert.Null(h.Upd);
        }

        [Fact]
        public void TapStaysTappingOnceItCaptured()
        {
            var h = new UsageHealth();
            Obs(h, tap: "NeedsAdmin");
            Assert.Equal("needsadmin", h.Tap);
            Obs(h, tap: "Tapping");
            Obs(h, tap: "Error");
            Assert.Equal("tapping", h.Tap);
        }

        [Fact]
        public void TapFailuresReportTheLatest()
        {
            var h = new UsageHealth();
            Obs(h, tap: "NotInstalled");
            Obs(h, tap: "Error");
            Assert.Equal("error", h.Tap);
        }

        [Theory]
        [InlineData("Stopped")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("SomethingNew")]
        public void TapStatesTheServerWouldRefuseAreNotReported(string kind)
        {
            var h = new UsageHealth();
            Obs(h, tap: kind);
            Assert.Null(h.Tap);
            Assert.Equal("{}", h.ToJson());
        }

        [Fact]
        public void EveryTapKindTheTapCanReportMapsOrIsDropped()
        {
            // Every TapStatusKind except Stopped must have a wire value, or a
            // real failure state would silently vanish from the report.
            foreach (var kind in System.Enum.GetNames(typeof(UsbPcapFfbTap.TapStatusKind)))
            {
                string wire = UsageHealth.NormalizeTap(kind);
                if (kind == "Stopped") Assert.Null(wire);
                else Assert.NotNull(wire);
            }
        }

        [Fact]
        public void EmptyDayIsIgnored()
        {
            var h = new UsageHealth();
            Assert.False(h.Observe(null, true, true, true, true, true, "Tapping", "current"));
            Assert.Null(h.Day);
        }
    }
}
