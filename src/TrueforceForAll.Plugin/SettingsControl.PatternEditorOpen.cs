// The Pattern Editor's way in (owner, 2026-11-30): Edit and New beside the
// pattern picker. The editor used to sit on the LIGHTSYNC & OLED tab as a
// closed section for everyone. Now it is off the page until one of the two
// buttons asks for it, in Simple and Advanced alike, and closing its header
// puts it away again. The buttons keep it findable, which a move to Advanced
// would not have; whether it belongs there is a question for the usage counts
// (TrueforcePlugin.AddPatternUsage), which did not exist before this.
//
// Nothing here is persisted: every session starts with the editor put away.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace TrueforceForAll.Plugin
{
    public partial class SettingsControl
    {
        // The editor has been asked for and not closed since.
        private bool _patternEditorOpen;

        /// <summary>Both buttons mean PATTERNS. The editor's list can hold
        /// something else (the event lighting looks), and the code that owns
        /// that list implements this to put it back on patterns. With no
        /// implementation the call compiles away.</summary>
        partial void ShowPatternsInEditorList();

        /// <summary>The editor exists only on the LIGHTSYNC tab, for a wheel
        /// whose strip can be programmed. The picker row also shows on the FFB
        /// tab (tab locked, or a wheel that cannot), where there is no editor
        /// for the buttons to open.</summary>
        private bool PatternEditorAvailable
            => _lightsyncTabShown == true && _plugin?.WheelHasSelectableLightPattern == true;

        /// <summary>Show the two buttons where the editor exists, and the
        /// editor itself only while it is open. Cheap: runs from the picker's
        /// refresh.</summary>
        private void SyncPatternEditorDoor()
        {
            bool can = PatternEditorAvailable;
            var door = can ? Visibility.Visible : Visibility.Collapsed;
            if (RevLightEditPatternBtn != null) RevLightEditPatternBtn.Visibility = door;
            if (RevLightNewPatternBtn != null) RevLightNewPatternBtn.Visibility = door;
            if (PatternMakerExpander != null)
                PatternMakerExpander.Visibility = can && _patternEditorOpen ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool OpenPatternEditor()
        {
            if (PatternMakerExpander == null || !PatternEditorAvailable) return false;
            try { EnsurePatternUi(); }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error("[TF4ALL] pattern UI init failed: " + ex.Message);
                return false;
            }
            _patternEditorOpen = true;
            PatternMakerExpander.Visibility = Visibility.Visible;
            PatternMakerExpander.IsExpanded = true;
            ShowPatternsInEditorList();
            // Deferred until the section has laid out, or there is nothing to
            // scroll to yet (the JumpToForzaTelemetrySetup pattern).
            Dispatcher.BeginInvoke(new Action(() => PatternMakerExpander.BringIntoView()),
                DispatcherPriority.Background);
            return true;
        }

        /// <summary>Open the editor on the pattern the picker is showing. One
        /// of the library's opens as itself. One of the wheel's four sweeps
        /// cannot be changed, so it opens as a copy of the user's own that
        /// fills the same way (owner, 2026-12-06; OpenCopyOfSweep). It used to
        /// open on the sweep's blank read-only stand-in, two clicks from
        /// writing that to the wheel. The car's own colors have no row, so the
        /// editor opens where it last was.</summary>
        private void RevLightEditPattern_Click(object sender, RoutedEventArgs e)
        {
            if (!OpenPatternEditor() || PatternList == null) return;
            object tag = (RevLightEffectCombo?.SelectedItem as ComboBoxItem)?.Tag;
            if (tag is int sweepEffect && sweepEffect >= 1 && sweepEffect <= 4)
            {
                OpenCopyOfSweep(sweepEffect - 1);
                return;
            }
            foreach (var o in PatternList.Items)
            {
                if (!(o is ListBoxItem item) || !(item.Tag is PatternRow row)) continue;
                bool match = tag is string id
                    && row.Kind == "library" && row.Pattern != null && row.Pattern.Id == id;
                if (!match) continue;
                if (!ReferenceEquals(PatternList.SelectedItem, item))
                {
                    // Loading the editor is all this needs. The selection
                    // handler would also write the pattern to the wheel, and
                    // the wheel is already showing it: that is why the picker
                    // has it selected.
                    bool was = _patternUiLoading;
                    _patternUiLoading = true;
                    try { PatternList.SelectedItem = item; }
                    finally { _patternUiLoading = was; }
                    LoadSelectedPattern();
                }
                // Not item.BringIntoView(): on the first open the list has
                // not laid out, so the item has no container yet.
                PatternList.ScrollIntoView(item);
                return;
            }
        }

        private void RevLightNewPattern_Click(object sender, RoutedEventArgs e)
        {
            if (!OpenPatternEditor()) return;
            PatternNew_Click(sender, e);
        }

        /// <summary>Closing the header puts the editor away. Collapsed bubbles,
        /// so one from a section inside the editor must not close it.</summary>
        private void PatternMakerExpander_Collapsed(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, PatternMakerExpander)) return;
            // An editor that is put away is always on patterns. Left on looks
            // it kept changing how Color Trim behaves from off the page, with
            // no list in sight to say why.
            ShowPatternsInEditorList();
            _patternEditorOpen = false;
            PatternMakerExpander.Visibility = Visibility.Collapsed;
        }

        /// <summary>The library was replaced underneath the editor (a restore,
        /// a cloud pull, signing in or out). InvalidatePatternUi has dropped
        /// the editor's store, and an editor left open would go on showing the
        /// old library's patterns, with every button throwing on the missing
        /// store. Put it away instead: Edit and New are the only way back in,
        /// and both rebuild it against the new library first.</summary>
        private void PutPatternEditorAwayAfterReload()
        {
            _editing = null;
            _slotScratch = null;
            if (PatternMakerExpander != null && PatternMakerExpander.IsExpanded)
                PatternMakerExpander.IsExpanded = false;     // runs the Collapsed handler above
            else
                ShowPatternsInEditorList();
            _patternEditorOpen = false;
            SyncPatternEditorDoor();
        }
    }
}
