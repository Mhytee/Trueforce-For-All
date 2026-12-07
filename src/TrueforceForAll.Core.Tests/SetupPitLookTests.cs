// One time setup's pit limiter switch (LightPatternStore.SetPitDefaultOn and
// PitDefaultOn). The rules it has to keep: on means White and blue stripes,
// off means the revs keep showing, and a second run of setup never undoes a
// look picked on the LIGHTSYNC tab.

using TrueforceForAll.Plugin;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class SetupPitLookTests
    {
        private static LightPatternLibrary Fresh()
        {
            var lib = new LightPatternLibrary();
            LightPatternStore.AddBuiltinLooks(lib);
            return lib;
        }

        [Fact]
        public void A_fresh_library_has_the_pit_limiter_off()
        {
            Assert.False(LightPatternStore.PitDefaultOn(Fresh()));
            Assert.False(LightPatternStore.PitDefaultOn(null));
        }

        [Fact]
        public void On_picks_the_white_and_blue_stripes()
        {
            var lib = Fresh();
            Assert.True(LightPatternStore.SetPitDefaultOn(lib, true));
            Assert.Equal(LightPatternStore.SetupPitLookId, lib.DefaultPitLookId);
            var look = LightPatternStore.FindLook(lib, lib.DefaultPitLookId);
            Assert.NotNull(look);
            Assert.Equal(LightLook.KindPit, look.Kind);
            Assert.True(LightPatternStore.PitDefaultOn(lib));
        }

        [Fact]
        public void Off_picks_nothing_and_says_whether_anything_changed()
        {
            var lib = Fresh();
            Assert.False(LightPatternStore.SetPitDefaultOn(lib, false));
            LightPatternStore.SetPitDefaultOn(lib, true);
            Assert.True(LightPatternStore.SetPitDefaultOn(lib, false));
            Assert.Null(lib.DefaultPitLookId);
            Assert.False(LightPatternStore.PitDefaultOn(lib));
        }

        [Fact]
        public void On_keeps_a_look_that_is_already_picked()
        {
            var lib = Fresh();
            lib.DefaultPitLookId = "pit-white";
            Assert.True(LightPatternStore.PitDefaultOn(lib));
            Assert.False(LightPatternStore.SetPitDefaultOn(lib, true));
            Assert.Equal("pit-white", lib.DefaultPitLookId);

            lib.DefaultPitLookId = LightLook.OwnColorsId;
            Assert.True(LightPatternStore.PitDefaultOn(lib));
            Assert.False(LightPatternStore.SetPitDefaultOn(lib, true));
            Assert.Equal(LightLook.OwnColorsId, lib.DefaultPitLookId);
        }

        [Fact]
        public void An_explicit_Off_or_a_deleted_look_reads_as_off_and_On_replaces_it()
        {
            var lib = Fresh();
            lib.DefaultPitLookId = LightLook.OffId;
            Assert.False(LightPatternStore.PitDefaultOn(lib));
            Assert.True(LightPatternStore.SetPitDefaultOn(lib, true));
            Assert.Equal(LightPatternStore.SetupPitLookId, lib.DefaultPitLookId);

            lib.DefaultPitLookId = "gone";
            Assert.False(LightPatternStore.PitDefaultOn(lib));
            // A redline look is not a pit limiter look.
            lib.DefaultPitLookId = "rl-blue";
            Assert.False(LightPatternStore.PitDefaultOn(lib));
        }

        [Fact]
        public void With_the_stripes_deleted_On_takes_another_pit_look_then_the_patterns_own_colors()
        {
            var lib = Fresh();
            Assert.True(LightPatternStore.RemoveLook(lib, LightPatternStore.SetupPitLookId));
            Assert.True(LightPatternStore.SetPitDefaultOn(lib, true));
            var look = LightPatternStore.FindLook(lib, lib.DefaultPitLookId);
            Assert.NotNull(look);
            Assert.Equal(LightLook.KindPit, look.Kind);

            foreach (var l in LightPatternStore.LooksOfKind(lib, LightLook.KindPit))
                LightPatternStore.RemoveLook(lib, l.Id);
            Assert.Null(lib.DefaultPitLookId);
            Assert.True(LightPatternStore.SetPitDefaultOn(lib, true));
            Assert.Equal(LightLook.OwnColorsId, lib.DefaultPitLookId);
        }
    }
}
