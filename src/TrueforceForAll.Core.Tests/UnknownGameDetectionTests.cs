using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // Offering a game SimHub does not know as a custom game: which program in
    // front counts as the game, and what name to suggest for it.
    public class UnknownGameDetectionTests
    {
        // ---- the watch ----
        // The hand-counted sequences below use a 5-sample, 3-force watch so the
        // counts stay readable; the plugin's defaults have their own tests.

        private static UnknownGameWatch Small() => new UnknownGameWatch(5, 3);

        private static bool Feed(UnknownGameWatch w, uint pid, int n, bool force, short start = 1000)
        {
            bool fired = false;
            for (int i = 0; i < n; i++)
                if (w.Observe(pid, force, force ? (short?)(start + i * 37) : null)) fired = true;
            return fired;
        }

        [Fact]
        public void Defaults_AreTwoSecondsAtFourHertz()
        {
            var w = new UnknownGameWatch();
            Assert.Equal(8, w.SamplesToOffer);
            Assert.Equal(4, w.MinForceSamples);
        }

        [Fact]
        public void GameDrivingTheWheel_BecomesACandidate_OnTheLastSample()
        {
            var w = new UnknownGameWatch();
            for (int i = 0; i < w.SamplesToOffer - 1; i++)
                Assert.False(w.Observe(42, true, (short)(1000 + i * 50)));
            Assert.True(w.Observe(42, true, 2000));
        }

        [Fact]
        public void Candidate_FiresOnce()
        {
            var w = Small();
            Assert.True(Feed(w, 42, w.SamplesToOffer, true));
            Assert.False(Feed(w, 42, 20, true));
        }

        [Fact]
        public void NoForce_NeverACandidate()
        {
            // A program in front of a wheel nothing is driving.
            var w = new UnknownGameWatch();
            Assert.False(Feed(w, 42, 60, false));
        }

        [Fact]
        public void ConstantValue_NeverACandidate()
        {
            // A heartbeat repeats one value; a game being driven does not.
            var w = new UnknownGameWatch();
            bool fired = false;
            for (int i = 0; i < 60; i++)
                if (w.Observe(42, true, 32767)) fired = true;
            Assert.False(fired);
        }

        [Fact]
        public void ParkedSpells_DoNotRestartTheCount()
        {
            // The driver stops resending an unchanged force at a standstill, so
            // samples without fresh force are normal in a game being driven.
            var w = Small();
            Assert.False(w.Observe(42, true, 100));
            Assert.False(w.Observe(42, false, null));
            Assert.False(w.Observe(42, false, null));
            Assert.False(w.Observe(42, true, 300));
            Assert.True(w.Observe(42, true, 500));
        }

        [Fact]
        public void NothingUsableInFront_PausesWithoutRestarting()
        {
            // Alt-tabbing to SimHub (reported as pid 0) must not cost the game
            // its progress.
            var w = Small();
            Feed(w, 42, 3, true);
            Assert.False(w.Observe(0, true, 999));
            Assert.Equal(42u, w.Pid);
            Assert.False(w.Observe(42, true, 1500));
            Assert.True(w.Observe(42, true, 1600));
        }

        [Fact]
        public void AnotherProgramInFront_StartsTheCountOver()
        {
            var w = Small();
            Feed(w, 42, 4, true);
            Assert.False(Feed(w, 77, 4, true));
            Assert.Equal(77u, w.Pid);
            Assert.True(w.Observe(77, true, 4000));
        }

        [Fact]
        public void Reset_ReArms()
        {
            var w = Small();
            Assert.True(Feed(w, 42, 5, true));
            w.Reset();
            Assert.Equal(0u, w.Pid);
            Assert.True(Feed(w, 42, 5, true));
        }

        // ---- menu effects ----

        [Fact]
        public void MenuSpring_LoadedWhileInFront_IsACandidate_WithNoForceAtAll()
        {
            // The game reaches its menu and loads a centering spring: no scalar
            // force ever, but the effect was downloaded while it was in front
            // and is still playing.
            var w = new UnknownGameWatch();
            Assert.False(w.Observe(42, false, null, effectActivity: true, effectPlaying: true));
            for (int i = 1; i < w.SamplesToOffer - 1; i++)
                Assert.False(w.Observe(42, false, null, effectActivity: false, effectPlaying: true));
            Assert.True(w.Observe(42, false, null, effectActivity: false, effectPlaying: true));
        }

        [Fact]
        public void EffectPlaying_ButNotLoadedWhileInFront_IsNotACandidate()
        {
            // A spring left playing from before this program came to the front
            // says nothing about this program.
            var w = new UnknownGameWatch();
            bool fired = false;
            for (int i = 0; i < 40; i++)
                if (w.Observe(42, false, null, effectActivity: false, effectPlaying: true)) fired = true;
            Assert.False(fired);
        }

        [Fact]
        public void EffectLoaded_ThenStopped_IsNotACandidate()
        {
            var w = new UnknownGameWatch();
            Assert.False(w.Observe(42, false, null, effectActivity: true, effectPlaying: true));
            bool fired = false;
            for (int i = 0; i < 40; i++)
                if (w.Observe(42, false, null, effectActivity: false, effectPlaying: false)) fired = true;
            Assert.False(fired);
        }

        [Fact]
        public void EffectLoaded_UnderAnotherProgram_IsNotCredited()
        {
            // The download happened while a different program was in front.
            var w = new UnknownGameWatch();
            Assert.False(w.Observe(7, false, null, effectActivity: true, effectPlaying: true));
            bool fired = false;
            for (int i = 0; i < 40; i++)
                if (w.Observe(42, false, null, effectActivity: false, effectPlaying: true)) fired = true;
            Assert.False(fired);
        }

        [Fact]
        public void EffectLoaded_StillWaitsForTheFullWindow()
        {
            var w = new UnknownGameWatch();
            for (int i = 0; i < w.SamplesToOffer - 1; i++)
                Assert.False(w.Observe(42, false, null, effectActivity: true, effectPlaying: true));
            Assert.True(w.Observe(42, false, null, effectActivity: true, effectPlaying: true));
        }

        // ---- programs that are never the game ----

        [Theory]
        [InlineData("SimHubWPF")]
        [InlineData("explorer")]
        [InlineData("chrome")]
        [InlineData("LGHUB")]
        [InlineData("steamwebhelper")]
        [InlineData("")]
        [InlineData(null)]
        public void NeverTheGame(string name) => Assert.True(UnknownGameNaming.IsNeverTheGame(name));

        [Theory]
        [InlineData("drift racing online")]
        [InlineData("NASCAR 25")]
        [InlineData("acs")]
        public void OrdinaryProgram_CanBeTheGame(string name) => Assert.False(UnknownGameNaming.IsNeverTheGame(name));

        // ---- naming ----

        [Fact]
        public void Pick_PrefersSteamsName()
            => Assert.Equal("CarX Drift Racing Online",
                UnknownGameNaming.Pick("CarX Drift Racing Online", "Drift Racing Online", "Unity", "Drift", "drift racing online"));

        [Fact]
        public void Pick_SkipsStockEngineStrings()
            => Assert.Equal("My Racer",
                UnknownGameNaming.Pick(null, "UnrealEngine", "BootstrapPackagedGame", "My Racer", "MyRacer-Win64-Shipping"));

        [Fact]
        public void Pick_FallsBackToTheProgram_WithoutItsBuildSuffix()
            => Assert.Equal("MyRacer", UnknownGameNaming.Pick(null, "", null, "  ", "MyRacer-Win64-Shipping"));

        [Fact]
        public void Pick_ProgramUnderscoresBecomeSpaces()
            => Assert.Equal("Rally Game", UnknownGameNaming.Pick(null, null, null, null, "Rally_Game"));

        [Fact]
        public void Pick_MultiGameHost_IsNamedAfterItself_NotTheGameInIt()
            // A profile named after the first Lindbergh title would come up for
            // every game BudgieLoader runs.
            => Assert.Equal("TeknoParrot (BudgieLoader)",
                UnknownGameNaming.Pick(null, "BudgieLoader", null, "Initial D Arcade Stage 4", "BudgieLoader"));

        [Theory]
        [InlineData("BudgieLoader_x64", "TeknoParrot (BudgieLoader)")]
        [InlineData("PCSX2-QT", "PCSX2")]
        [InlineData("rpcs3", "RPCS3")]
        [InlineData("drift racing online", null)]
        [InlineData("InitialD8_GLW_RE_SBZZ_dumped_", null)]
        [InlineData(null, null)]
        public void MultiGameHostName(string process, string expected)
            => Assert.Equal(expected, UnknownGameNaming.MultiGameHostName(process));

        [Fact]
        public void Pick_ArcadeDump_FallsBackToATidyProgramName()
            => Assert.Equal("InitialD8 GLW RE SBZZ dumped",
                UnknownGameNaming.Pick(null, null, null, null, "InitialD8_GLW_RE_SBZZ_dumped_"));

        [Theory]
        [InlineData("CarX\u2122 Drift Racing", "CarX Drift Racing")]
        [InlineData("  Foo (TM)  Bar  ", "Foo Bar")]
        [InlineData("\"Quoted Name\"", "Quoted Name")]
        [InlineData("Microsoft\u00AE Windows\u00AE Operating System", "Microsoft Windows Operating System")]
        public void Clean_TidiesNames(string raw, string expected) => Assert.Equal(expected, UnknownGameNaming.Clean(raw));

        [Fact]
        public void Clean_CapsLength() => Assert.Equal(80, UnknownGameNaming.Clean(new string('a', 200)).Length);

        [Theory]
        [InlineData("Unity", false)]
        [InlineData("Microsoft\u00AE Windows\u00AE Operating System", false)]
        [InlineData("12345", false)]
        [InlineData("X", false)]
        [InlineData("F1", true)]
        [InlineData("BeamNG.drive", true)]
        [InlineData("appid_270150", false)]
        [InlineData("AppID_431960", false)]
        [InlineData("appid", true)]
        public void IsUsable(string name, bool expected) => Assert.Equal(expected, UnknownGameNaming.IsUsable(name));

        [Fact]
        public void Pick_SteamPlaceholder_FallsThroughToTheProgramsOwnName()
            // A manifest that still carries Steam's "appid_N" placeholder.
            => Assert.Equal("Running With Rifles",
                UnknownGameNaming.Pick("appid_270150", "Running With Rifles", null, null, "rwr_game"));

        // ---- Steam ----

        [Fact]
        public void SteamPath_SplitsLibraryAndInstallFolder()
        {
            Assert.True(UnknownGameNaming.TrySplitSteamPath(
                @"D:\SteamLibrary\steamapps\common\CarX Drift Racing Online\drift racing online.exe",
                out var lib, out var dir));
            Assert.Equal(@"D:\SteamLibrary", lib);
            Assert.Equal("CarX Drift Racing Online", dir);
        }

        [Fact]
        public void SteamPath_NestedExe_UsesTheTopFolder()
        {
            Assert.True(UnknownGameNaming.TrySplitSteamPath(
                @"C:\Program Files (x86)\Steam\SteamApps\Common\Some Game\Binaries\Win64\Game-Win64-Shipping.exe",
                out var lib, out var dir));
            Assert.Equal(@"C:\Program Files (x86)\Steam", lib);
            Assert.Equal("Some Game", dir);
        }

        [Theory]
        [InlineData(@"C:\Games\Other\game.exe")]
        [InlineData(@"D:\SteamLibrary\steamapps\common\game.exe")]
        [InlineData("")]
        [InlineData(null)]
        public void SteamPath_OutsideALibrary_IsNotSplit(string path)
            => Assert.False(UnknownGameNaming.TrySplitSteamPath(path, out _, out _));

        private const string Manifest =
            "\"AppState\"\n{\n\t\"appid\"\t\t\"635260\"\n\t\"Universe\"\t\t\"1\"\n" +
            "\t\"name\"\t\t\"CarX Drift Racing Online\"\n\t\"StateFlags\"\t\t\"4\"\n" +
            "\t\"installdir\"\t\t\"CarX Drift Racing Online\"\n}\n";

        [Fact]
        public void Acf_ReadsNameAndInstallDir()
        {
            Assert.Equal("CarX Drift Racing Online", UnknownGameNaming.ReadAcfValue(Manifest, "name"));
            Assert.Equal("CarX Drift Racing Online", UnknownGameNaming.ReadAcfValue(Manifest, "installdir"));
            Assert.Null(UnknownGameNaming.ReadAcfValue(Manifest, "missing"));
        }

        [Fact]
        public void Acf_UnescapesQuotesAndBackslashes()
            => Assert.Equal("Say \"Hi\" \\o/",
                UnknownGameNaming.ReadAcfValue("\"name\"\t\t\"Say \\\"Hi\\\" \\\\o/\"", "name"));
    }
}
