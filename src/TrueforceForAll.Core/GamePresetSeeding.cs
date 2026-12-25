// When a game that has no default preset gets one of its own.
//
// A game with no built-in and no user default is given a preset seeded from
// the baseline, so it starts from known effect settings and its edits land in
// a preset of its own. Games that bring Trueforce of their own were left out
// of that from v0.1.19 on, when the plugin simply stood aside there. It no
// longer always does: the player can pick Normal in such a game, and then
// nothing had been loaded, so the effects ran on whatever the last game left
// behind (Forza's tuning after Forza, a tractor's after Farming Simulator) and
// the first Save made a preset out of those leftovers (2026-12-25, found from
// the usage analytics).
//
// The rule now: a native-Trueforce game gets its preset the moment the plugin
// is in Normal there, on game start or on a switch to Normal mid-session. In
// Lightsync only no effect plays, so nothing is seeded and the preset list
// does not fill with games nobody tunes (owner's call).

namespace TrueforceForAll.Core
{
    public static class GamePresetSeeding
    {
        /// <summary>On first sight of a game, whatever the mode: every game
        /// without a default, except the ones with Trueforce of their own.</summary>
        public static bool SeedOnSight(bool hasDefault, bool nativeTrueforce)
            => !hasDefault && !nativeTrueforce;

        /// <summary>Once the plugin is in Normal for the game: the ones
        /// <see cref="SeedOnSight"/> left out.</summary>
        public static bool SeedForNormal(bool hasDefault, bool nativeTrueforce, bool modeIsNormal)
            => !hasDefault && nativeTrueforce && modeIsNormal;
    }
}
