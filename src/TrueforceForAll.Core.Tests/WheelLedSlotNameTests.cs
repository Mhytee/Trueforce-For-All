using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // The names of the wheel's five LIGHTSYNC slots, as the base's own menu
    // shows them: what a pattern name becomes on the way to the wheel, and
    // whether a slot already carries it.
    public class WheelLedSlotNameTests
    {
        [Fact]
        public void NameIsCutToWhatTheWheelKeeps()
        {
            Assert.Equal(9, WheelLedChannel.SlotNameMaxLength);
            Assert.Equal("Deep Wate", WheelLedChannel.SlotNameFor("Deep Water"));
            Assert.Equal("Heat", WheelLedChannel.SlotNameFor("  Heat  "));
            Assert.Equal("Caf?", WheelLedChannel.SlotNameFor("Caf\u00e9"));
            Assert.Equal(string.Empty, WheelLedChannel.SlotNameFor(null));
        }

        [Fact]
        public void ACutJustAfterASpaceLeavesNoSpaceOnTheEnd()
        {
            // "Magenta Sweep" cut at nine is "Magenta S"; "Magentas Sweep" is
            // "Magentas " before the trim.
            Assert.Equal("Magenta S", WheelLedChannel.SlotNameFor("Magenta Sweep"));
            Assert.Equal("Magentas", WheelLedChannel.SlotNameFor("Magentas Sweep"));
        }

        [Theory]
        [InlineData("HEAT", "Heat")]                 // the wheel keeps upper case
        [InlineData("Heat", "Heat")]
        [InlineData("DEEP WATE", "Deep Water")]      // compared after the cut
        [InlineData("MAGENTAS", "Magentas Sweep")]   // the cut's edge space is gone on both sides
        [InlineData(" SUNSET ", "Sunset")]
        public void ASlotAlreadyCarryingTheNameMatches(string onWheel, string wanted)
        {
            Assert.True(WheelLedChannel.SlotNameMatches(onWheel, wanted));
        }

        [Theory]
        [InlineData("CUSTOM 1", "Heat")]
        [InlineData("HEA", "Heat")]
        [InlineData("", "Heat")]
        [InlineData(null, "Heat")]                   // unreadable is not known to be right
        public void ADifferentOrUnreadableNameDoesNot(string onWheel, string wanted)
        {
            Assert.False(WheelLedChannel.SlotNameMatches(onWheel, wanted));
        }
    }
}
