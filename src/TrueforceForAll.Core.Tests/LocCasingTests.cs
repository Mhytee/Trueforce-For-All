// Capitals for display, asserted letter by letter.
//
// Turkish has two i letters and each has its own capital: i with a dotted
// capital (U+0130), and a dotless small letter (U+0131) with I. The invariant
// rules get both wrong, and the result is a line of capitals with a lowercase
// letter left in it. Every other language must come out exactly as the
// invariant rules give it, because that is what shipped before this existed.
using TrueforceForAll.Plugin.Localization;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class LocCasingTests
    {
        [Theory]
        // "direksiyon" (steering wheel): both i letters take the dotted capital.
        [InlineData("tr", "direksiyon", "D\u0130REKS\u0130YON")]
        // "isik" with dotless letters (light): the dotless ones become plain I.
        [InlineData("tr", "\u0131\u015f\u0131k", "I\u015eIK")]
        // The dash's own label, the one the invariant rules mangled.
        [InlineData("tr", "Lastik s\u0131cakl\u0131klar\u0131", "LAST\u0130K SICAKLIKLARI")]
        // A region or a script on the tag changes nothing, and neither does its case.
        [InlineData("tr-TR", "ileri", "\u0130LER\u0130")]
        [InlineData("TR", "ileri", "\u0130LER\u0130")]
        [InlineData("az", "ileri", "\u0130LER\u0130")]
        [InlineData("az-Latn-AZ", "ileri", "\u0130LER\u0130")]
        // Capitals that are already right stay as they are.
        [InlineData("tr", "\u0130LER\u0130 I\u015eIK", "\u0130LER\u0130 I\u015eIK")]
        // The letters outside the pair follow the usual rules.
        [InlineData("tr", "\u00e7\u011f\u00f6\u015f\u00fc abc 123", "\u00c7\u011e\u00d6\u015e\u00dc ABC 123")]
        public void TurkishAndAzerbaijaniPairTheirOwnLetters(string tag, string text, string expected)
        {
            Assert.Equal(expected, LocCasing.Upper(text, tag));
        }

        [Theory]
        [InlineData("en")]
        [InlineData("de")]
        [InlineData("es")]
        [InlineData("pl")]
        [InlineData("pt")]
        [InlineData("ru")]
        [InlineData("ja")]
        [InlineData("ko")]
        [InlineData("zh")]
        [InlineData("trk")]      // not Turkish: only the language part "tr" counts
        [InlineData("xx")]
        [InlineData("")]
        [InlineData(null)]
        public void EveryOtherLanguageKeepsTheInvariantRules(string tag)
        {
            foreach (string text in new[]
            {
                "direksiyon", "Lastik s\u0131cakl\u0131klar\u0131", "Stra\u00dfe \u00fcber", "\u017c\u00f3\u0142\u0107",
                "\u043f\u0440\u0438\u0432\u0435\u0442", "preset 12", "\u0130stanbul",
            })
                Assert.Equal(text.ToUpperInvariant(), LocCasing.Upper(text, tag));
        }

        [Theory]
        [InlineData("tr")]
        [InlineData("en")]
        [InlineData(null)]
        public void NothingInGivesAnEmptyStringOut(string tag)
        {
            Assert.Equal("", LocCasing.Upper(null, tag));
            Assert.Equal("", LocCasing.Upper("", tag));
        }

        [Fact]
        public void TheDoorOnLocUsesTheInvariantRulesBeforeALanguageIsLoaded()
        {
            // No store in a test: the active language is unknown, so nothing
            // may be treated as Turkish.
            if (Loc.Instance == null)
                Assert.Equal("DIREKSIYON", Loc.Upper("direksiyon"));
        }
    }
}
