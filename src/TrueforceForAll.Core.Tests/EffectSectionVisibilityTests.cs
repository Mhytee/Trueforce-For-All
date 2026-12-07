// Which effect sections the Effects tab shows for the active game is decided in
// ONE place in SettingsControl.RefreshFromPlugin: the per-game availability
// block, through its local ShowEffect.
//
// From 0.4.0 to 0.5.0 the ABS click, DRS and Pit limiter sections had a second
// writer further down the same method (the arcade-cabinet rule). Being later,
// it won on every refresh and put all three back on screen in Forza, Farming
// Simulator and the truck games, where no telemetry drives them. Nothing
// failed: the sections simply sat there, and about one new Forza install in
// five switched ABS click on and got silence.
//
// The panel is WPF and cannot be driven from here, so this pins the shape of
// the source instead: no direct Visibility assignment on a section ShowEffect
// owns.

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class EffectSectionVisibilityTests
    {
        private static string PluginDir()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "src", "Directory.Build.props")))
                    return Path.Combine(dir.FullName, "src", "TrueforceForAll.Plugin");
                dir = dir.Parent;
            }
            throw new InvalidOperationException("Repo root not found above " + AppContext.BaseDirectory);
        }

        private static string[] PanelSources() =>
            Directory.GetFiles(PluginDir(), "SettingsControl*.cs", SearchOption.TopDirectoryOnly);

        [Fact]
        public void SectionsShownThroughShowEffectHaveNoOtherVisibilityWriter()
        {
            string main = File.ReadAllText(Path.Combine(PluginDir(), "SettingsControl.xaml.cs"));
            var owned = Regex.Matches(main, @"\bShowEffect\(\s*(\w+Expander)\s*,")
                .Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();

            // The three that regressed must be among them, or the scan below proves nothing.
            Assert.Contains("AbsExpander", owned);
            Assert.Contains("DrsExpander", owned);
            Assert.Contains("PitLimiterExpander", owned);

            foreach (string file in PanelSources())
            {
                string text = File.ReadAllText(file);
                foreach (string name in owned)
                {
                    var direct = Regex.Matches(text, @"\b" + name + @"\s*\.\s*Visibility\s*=[^=]");
                    Assert.True(direct.Count == 0,
                        name + ".Visibility is assigned directly in " + Path.GetFileName(file)
                        + ". Its visibility belongs to the per-game availability block in"
                        + " RefreshFromPlugin: add the condition to its ShowEffect call instead.");
                }
            }
        }
    }
}
