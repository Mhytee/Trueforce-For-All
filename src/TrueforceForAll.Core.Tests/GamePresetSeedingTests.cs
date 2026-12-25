using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    /// <summary>When a game with no default preset gets one of its own. A game
    /// with Trueforce of its own used to get none at all, so in Normal there
    /// the effects ran on whatever the last game left behind.</summary>
    public class GamePresetSeedingTests
    {
        [Fact]
        public void AnOrdinaryGameGetsItsPresetOnSight()
        {
            Assert.True(GamePresetSeeding.SeedOnSight(hasDefault: false, nativeTrueforce: false));
        }

        [Fact]
        public void AGameWithItsOwnTrueforceGetsNoneOnSight()
        {
            // Lightsync only is where it starts, and no effect plays there.
            Assert.False(GamePresetSeeding.SeedOnSight(hasDefault: false, nativeTrueforce: true));
        }

        [Fact]
        public void ItGetsOneOnceThePluginIsInNormalThere()
        {
            Assert.True(GamePresetSeeding.SeedForNormal(hasDefault: false, nativeTrueforce: true, modeIsNormal: true));
            Assert.False(GamePresetSeeding.SeedForNormal(hasDefault: false, nativeTrueforce: true, modeIsNormal: false));
        }

        [Fact]
        public void AGameThatHasADefaultIsNeverSeededAgain()
        {
            // The player's own preset, or a built-in bound to the game.
            Assert.False(GamePresetSeeding.SeedOnSight(hasDefault: true, nativeTrueforce: false));
            Assert.False(GamePresetSeeding.SeedForNormal(hasDefault: true, nativeTrueforce: true, modeIsNormal: true));
        }

        [Fact]
        public void TheNormalRuleLeavesOrdinaryGamesToTheOnSightRule()
        {
            // One rule seeds each game, never both.
            Assert.False(GamePresetSeeding.SeedForNormal(hasDefault: false, nativeTrueforce: false, modeIsNormal: true));
        }
    }
}
