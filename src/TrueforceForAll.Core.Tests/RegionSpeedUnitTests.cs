// The speed unit a fresh install's wheel screen starts on, decided from the
// Windows region. Only the rule is tested here; the two Windows calls behind
// FromWindows are exercised for "does not throw" and nothing more, because
// their answer is whatever this machine is set to.

using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class RegionSpeedUnitTests
    {
        [Theory]
        [InlineData("en-US", "US")]
        [InlineData("en-GB", "GB")]
        [InlineData("en-US", "GB")]
        [InlineData("es-PR", "PR")]
        [InlineData("en-US", null)]   // Windows older than 10 1709: no country call
        [InlineData(null, "US")]
        [InlineData("en-us", "us")]
        public void MilesWhenEverythingReadableSaysMiles(string locale, string geo)
        {
            Assert.True(RegionSpeedUnit.UsesMph(locale, geo));
        }

        [Theory]
        [InlineData("de-DE", "DE")]
        [InlineData("en-US", "DE")]   // English (United States) format kept, country Germany
        [InlineData("de-DE", "US")]
        [InlineData("en-AU", "AU")]
        [InlineData("en-CA", "CA")]
        [InlineData("en-IE", "IE")]
        [InlineData("pt-BR", "BR")]
        [InlineData("sr-Latn-RS", "RS")]
        [InlineData("ca-ES-valencia", "ES")]
        [InlineData("zh-Hans-CN", null)]
        [InlineData(null, "JP")]
        [InlineData("es-419", "MX")]  // format has no country, the country setting decides
        public void KilometresOtherwise(string locale, string geo)
        {
            Assert.False(RegionSpeedUnit.UsesMph(locale, geo));
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("", "")]
        [InlineData("en", null)]      // no country in the tag
        [InlineData("es-419", "419")] // a region that is not a country, twice
        [InlineData("en-001", "XX")]  // Windows' "unknown country"
        [InlineData("garbage", "12")]
        public void UnknownWhenNothingNamesACountry(string locale, string geo)
        {
            Assert.Null(RegionSpeedUnit.UsesMph(locale, geo));
        }

        [Theory]
        [InlineData("en-GB", "GB")]
        [InlineData("sr-Latn-RS", "RS")]
        [InlineData("ca-ES-valencia", "ES")]
        [InlineData("en_US", "US")]
        [InlineData("en", null)]
        [InlineData("es-419", null)]
        public void RegionIsTheFirstTwoLetterPartAfterTheLanguage(string locale, string expected)
        {
            Assert.Equal(expected, RegionSpeedUnit.RegionOfLocale(locale));
        }

        [Fact]
        public void ReadingWindowsNeverThrows()
        {
            var ex = Record.Exception(() => RegionSpeedUnit.FromWindows());
            Assert.Null(ex);
        }
    }
}
