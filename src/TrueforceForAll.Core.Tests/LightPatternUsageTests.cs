// The two counts the usage snapshot carries about the Pattern Editor
// (LightPatternStore.CountUserEdits). They exist to answer one question, how
// many installs use the editor, so the thing these tests protect is a count
// that reads zero on an install nobody has touched.

using System.Collections.Generic;
using System.Linq;
using TrueforceForAll.Plugin;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class LightPatternUsageTests
    {
        private static List<LightPattern> Shipped()
        {
            var lib = new LightPatternLibrary();
            LightPatternStore.AddBuiltins(lib);
            return lib.Patterns;
        }

        [Fact]
        public void A_fresh_library_counts_nothing()
        {
            var patterns = Shipped();
            Assert.NotEmpty(patterns);
            LightPatternStore.CountUserEdits(patterns, out int made, out int changed);
            Assert.Equal(0, made);
            Assert.Equal(0, changed);
        }

        [Fact]
        public void A_pattern_the_user_made_is_counted_and_so_is_a_copy()
        {
            var lib = new LightPatternLibrary();
            LightPatternStore.AddBuiltins(lib);
            var first = lib.Patterns[0];
            LightPatternStore.Add(lib, "My pattern", 3, first.Rgb(), "user");
            LightPatternStore.Add(lib, first.Name + " copy", first.DirectionWire, first.Rgb(), "user");
            LightPatternStore.CountUserEdits(lib.Patterns, out int made, out int changed);
            Assert.Equal(2, made);
            Assert.Equal(0, changed);
        }

        [Fact]
        public void A_shipped_pattern_counts_as_changed_for_colors_direction_or_name()
        {
            var patterns = Shipped();
            Assert.True(patterns.Count >= 4);
            string hex = patterns[0].RgbHex;
            patterns[0].RgbHex = (hex[0] == '0' ? "1" : "0") + hex.Substring(1);
            patterns[1].DirectionWire = (byte)(patterns[1].DirectionWire == 3 ? 4 : 3);
            patterns[2].Name = "Renamed";
            LightPatternStore.CountUserEdits(patterns, out int made, out int changed);
            Assert.Equal(0, made);
            Assert.Equal(3, changed);
        }

        [Fact]
        public void Hex_case_is_not_an_edit()
        {
            var patterns = Shipped();
            patterns[0].RgbHex = patterns[0].RgbHex.ToLowerInvariant();
            LightPatternStore.CountUserEdits(patterns, out _, out int changed);
            Assert.Equal(0, changed);
        }

        [Fact]
        public void Patterns_taken_off_the_wheel_count_as_neither()
        {
            var patterns = Shipped();
            patterns.Add(new LightPattern
            {
                Id = "w", Name = "CUSTOM 1", Origin = "wheel",
                RgbHex = new string('0', patterns[0].RgbHex.Length),
            });
            patterns.Add(null);
            LightPatternStore.CountUserEdits(patterns, out int made, out int changed);
            Assert.Equal(0, made);
            Assert.Equal(0, changed);
        }

        // ---- copies of the wheel's built-in sweeps ----
        //
        // Edit on a sweep makes a copy before anything is touched, so one
        // press of Edit must not read as a pattern made.

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void An_untouched_sweep_copy_is_not_counted(byte wire)
        {
            var lib = new LightPatternLibrary();
            var copy = LightPatternStore.Add(lib, "Inside out copy", wire,
                LightPatternStore.SweepCopyRgb(wire), LightPatternStore.SweepCopyOrigin);
            Assert.True(LightPatternStore.IsUntouchedSweepCopy(copy));
            LightPatternStore.CountUserEdits(lib.Patterns, out int made, out int changed);
            Assert.Equal(0, made);
            Assert.Equal(0, changed);

            // A new name alone is still untouched.
            copy.Name = "Mine";
            LightPatternStore.CountUserEdits(lib.Patterns, out made, out changed);
            Assert.Equal(0, made);
        }

        [Fact]
        public void A_sweep_copy_with_a_color_changed_is_counted()
        {
            var lib = new LightPatternLibrary();
            var copy = LightPatternStore.Add(lib, "Left to right copy", 3,
                LightPatternStore.SweepCopyRgb(3), LightPatternStore.SweepCopyOrigin);
            var rgb = copy.Rgb();
            rgb[0] = (byte)(rgb[0] ^ 0x40);
            copy.RgbHex = LightSlotBackupStore.ToHex(rgb);
            Assert.False(LightPatternStore.IsUntouchedSweepCopy(copy));
            LightPatternStore.CountUserEdits(lib.Patterns, out int made, out _);
            Assert.Equal(1, made);
        }

        [Fact]
        public void A_sweep_copy_with_its_fill_direction_changed_is_counted()
        {
            var lib = new LightPatternLibrary();
            var copy = LightPatternStore.Add(lib, "Left to right copy", 3,
                LightPatternStore.SweepCopyRgb(3), LightPatternStore.SweepCopyOrigin);
            copy.DirectionWire = 4;   // the left to right ramp no longer fits
            LightPatternStore.CountUserEdits(lib.Patterns, out int made, out _);
            Assert.Equal(1, made);
        }

        [Fact]
        public void A_sweep_copy_starts_on_the_ramp_for_its_direction()
        {
            // Green first in the fill order, red last: the same stand-in the
            // dash draws for a sweep (LovelyLightMath.DefaultRampColors).
            var ltr = LightPatternStore.SweepCopyRgb(3);
            var rtl = LightPatternStore.SweepCopyRgb(4);
            Assert.Equal(30, ltr.Length);
            Assert.Equal(new byte[] { 0x00, 0xFF, 0x00 }, ltr.Take(3).ToArray());
            Assert.Equal(new byte[] { 0xFF, 0x00, 0x00 }, ltr.Skip(27).ToArray());
            Assert.Equal(new byte[] { 0xFF, 0x00, 0x00 }, rtl.Take(3).ToArray());
            Assert.Equal(new byte[] { 0x00, 0xFF, 0x00 }, rtl.Skip(27).ToArray());
        }

        [Fact]
        public void No_library_counts_nothing()
        {
            LightPatternStore.CountUserEdits(null, out int made, out int changed);
            Assert.Equal(0, made);
            Assert.Equal(0, changed);
            LightPatternStore.CountUserEdits(Enumerable.Empty<LightPattern>(), out made, out changed);
            Assert.Equal(0, made);
            Assert.Equal(0, changed);
        }
    }
}
