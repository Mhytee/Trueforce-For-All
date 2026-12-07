// The installer copies everything in builtins/ into the install's factory
// folder, and the built-in preset scan (BuiltinPresetStore.LoadGamePresets)
// reads every *.json at the top level of that folder as a game preset, so a
// flat preset pack loads.
//
// From 0.3.0 to 0.5.0 the two engine tables sat at the top level of builtins/.
// The plugin reads them from inside its own DLL and never from disk, but the
// installer shipped the files anyway, and each one was listed as a built-in
// game preset: "iracing-engine-layouts" and "raceroom-engine-layouts".
//
// So the top level of builtins/ holds the two defaults maps and nothing else.
// Reference data that is not a preset belongs in the plugin project, embedded
// (see EngineData and EngineSeedJson).

using System;
using System.IO;
using System.Linq;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class BuiltinsFolderLayoutTests
    {
        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "src", "Directory.Build.props")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            throw new InvalidOperationException("Repo root not found above " + AppContext.BaseDirectory);
        }

        [Fact]
        public void TopLevelOfBuiltinsHoldsOnlyTheDefaultsMaps()
        {
            string builtins = Path.Combine(RepoRoot(), "builtins");
            Assert.True(Directory.Exists(builtins), "builtins folder not found at " + builtins);

            string[] found = Directory.GetFiles(builtins, "*.json", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            string[] strays = found
                .Where(n => !string.Equals(n, "car-defaults.json", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(n, "game-defaults.json", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            Assert.True(strays.Length == 0,
                "builtins/ has JSON at its top level that is not a defaults map: "
                + string.Join(", ", strays)
                + ". The installer ships it into the factory folder, where it is listed as a"
                + " built-in game preset. A preset goes in builtins/games/. Reference data goes"
                + " in the plugin project as an embedded resource.");
        }

        [Fact]
        public void TheEngineTablesAreEmbeddedFromThePluginProject()
        {
            string data = Path.Combine(RepoRoot(), "src", "TrueforceForAll.Plugin", "EngineData");
            Assert.True(File.Exists(Path.Combine(data, "iracing-engine-layouts.json")),
                "iracing-engine-layouts.json is missing from " + data);
            Assert.True(File.Exists(Path.Combine(data, "raceroom-engine-layouts.json")),
                "raceroom-engine-layouts.json is missing from " + data);
        }
    }
}
