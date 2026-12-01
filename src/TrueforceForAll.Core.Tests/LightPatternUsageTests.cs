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
