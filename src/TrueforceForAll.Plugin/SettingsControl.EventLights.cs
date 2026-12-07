// The "Redline, pit limiter and flag colors" section of the LIGHTSYNC tab, the
// two link pickers in the pattern editor, and the editing of looks inside the
// pattern editor.
//
// Its own partial class for the same reason the pattern editor is: the main
// file is past 17,000 lines. Everything here edits the same library instance
// the plugin reads (TrueforcePlugin.LightPatterns), saves through the plugin,
// and tells the engine to look again (EventLightsInvalidate), so an edit made
// here is on the wheel at the next event without a restart.
//
// Looks have no editor of their own (owner, 2026-11-29: a second editor under
// "More options" was too much, and a weaker copy of the first). The pattern
// editor's list can be switched to hold redline looks or pit limiter looks,
// and a look is then edited with the same strip, color picker, Fill all,
// Mirror, Reverse, Undo and Redo as a pattern. How that is done without
// teaching every handler about looks is under "looks in the pattern editor".

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public partial class SettingsControl
    {
        /// <summary>One entry in any of the look pickers. A null id is the
        /// "none of these" entry at the top of each.</summary>
        private sealed class LookItem
        {
            public string Id;
            public string Text;
            public override string ToString() => Text;
        }

        private bool _evUiLoading;
        private LightLook _evLook;              // the look in the editor
        private int _evSelFrame;                // which of its pictures the strip is editing

        // "Only for this car": the two pickers set the active car's entries
        // rather than the choice every car uses.
        private bool _evCarOnly;
        /// <summary>Ticked for this car, nothing picked yet. Not stored: a car
        /// with no entry of its own is simply not "only for this car".</summary>
        private bool _evCarOnlyPending;
        private string _evCarOnlyKey;

        private void EventLightsExpander_Expanded(object sender, RoutedEventArgs e) => RefreshEventLightsUi();

        // ---------------- the whole section ----------------

        /// <summary>Bring every control in the section into line with the
        /// settings and the library. Cheap, so it runs on every open and after
        /// every edit rather than tracking what changed.</summary>
        private void RefreshEventLightsUi()
        {
            if (_plugin?.Settings == null) return;
            var lib = _plugin.LightPatterns;
            var s = _plugin.Settings;

            _evUiLoading = true;
            try
            {
                if (EventFlagYellowCheck != null) EventFlagYellowCheck.IsChecked = s.EventLightFlagYellow;
                if (EventFlagWhiteCheck != null) EventFlagWhiteCheck.IsChecked = s.EventLightFlagWhite;
                if (EventFlagMeatballCheck != null) EventFlagMeatballCheck.IsChecked = s.EventLightFlagMeatball;
                if (EventFlagCheckeredCheck != null) EventFlagCheckeredCheck.IsChecked = s.EventLightFlagCheckered;

                // A car's own entry is data about the car, so the engine reads
                // it only while car matching is on. The tick shows only then.
                bool matching = _plugin.LovelyLightingEnabled;
                bool haveCar = _plugin.HasActiveCarForLights;
                string carKey = _plugin.ActiveCarKeyForLights;
                if (!string.Equals(carKey, _evCarOnlyKey, StringComparison.Ordinal))
                {
                    _evCarOnlyKey = carKey;
                    _evCarOnlyPending = false;
                }
                string carRedline = haveCar ? _plugin.CarEventLookId(LightLook.KindRedline) : null;
                string carPit = haveCar ? _plugin.CarEventLookId(LightLook.KindPit) : null;
                _evCarOnly = matching && haveCar && (carRedline != null || carPit != null || _evCarOnlyPending);
                // Once on for a car it stays on until unticked, even if both
                // pickers are put back to "same as every other car".
                if (_evCarOnly) _evCarOnlyPending = true;

                if (EventCarOnlyCheck != null)
                {
                    EventCarOnlyCheck.Visibility = matching ? Visibility.Visible : Visibility.Collapsed;
                    EventCarOnlyCheck.IsEnabled = haveCar;
                    EventCarOnlyCheck.IsChecked = _evCarOnly;
                }
                if (EventCarOnlyText != null)
                {
                    string t = !matching ? null
                             : !haveCar ? Loc.T("EventLights_ThisCarNoCar")
                             : _evCarOnly ? Loc.T("EventLights_OnlyCarOn") : null;
                    EventCarOnlyText.Text = t ?? string.Empty;
                    EventCarOnlyText.Visibility = t != null ? Visibility.Visible : Visibility.Collapsed;
                }

                if (_evCarOnly)
                {
                    // The car's own answer. The first entry stores nothing and
                    // hands the choice on to what every other car uses.
                    FillLookCombo(EventDefaultRedlineCombo, lib, LightLook.KindRedline,
                                  Loc.T("EventLights_CarNotSet"), carRedline,
                                  new LookItem { Id = LightLook.OwnColorsId, Text = Loc.T("EventLights_OwnRedline") });
                    FillLookCombo(EventDefaultPitCombo, lib, LightLook.KindPit,
                                  Loc.T("EventLights_CarNotSet"), carPit,
                                  new LookItem { Id = LightLook.OffId, Text = Loc.T("EventLights_NonePit") },
                                  new LookItem { Id = LightLook.OwnColorsId, Text = Loc.T("EventLights_OwnPit") });
                }
                else
                {
                    // With no look the redline already flashes in the pattern's
                    // own colors, so that is what its "none" entry says. The pit
                    // limiter does nothing without one, so its "none" is Off and
                    // the flash in the pattern's own colors is a choice of its own.
                    FillLookCombo(EventDefaultRedlineCombo, lib, LightLook.KindRedline,
                                  Loc.T("EventLights_NoneRedline"), lib.DefaultRedlineLookId);
                    FillLookCombo(EventDefaultPitCombo, lib, LightLook.KindPit,
                                  Loc.T("EventLights_NonePit"), lib.DefaultPitLookId,
                                  new LookItem { Id = LightLook.OwnColorsId, Text = Loc.T("EventLights_OwnPit") });
                }
                RefreshPatternLookLinks();
            }
            finally { _evUiLoading = false; }

            RefreshEventLightsStatus();
        }

        /// <param name="extras">Choices that are not looks (LightLook.OwnColorsId,
        /// LightLook.OffId), listed between the "none" entry and the looks.</param>
        private static void FillLookCombo(ComboBox combo, LightPatternLibrary lib, string kind,
                                          string noneText, string selectedId, params LookItem[] extras)
        {
            if (combo == null) return;
            combo.Items.Clear();
            combo.Items.Add(new LookItem { Id = null, Text = noneText });
            foreach (var x in extras) combo.Items.Add(x);
            foreach (var l in LightPatternStore.LooksOfKind(lib, kind))
                combo.Items.Add(new LookItem { Id = l.Id, Text = l.Name });
            combo.SelectedItem = combo.Items.Cast<LookItem>().FirstOrDefault(i => i.Id == selectedId)
                              ?? combo.Items[0];
        }

        /// <summary>What is in force right now, said out loud, because the order
        /// a look is chosen in has five rungs and nobody should have to work it
        /// out. Only while the engine is running: parked with no game it has
        /// resolved nothing and "nothing set" would be a lie.</summary>
        private void RefreshEventLightsStatus()
        {
            if (EventLightsStatusText == null || _plugin == null) return;
            if (!_plugin.EventLightsEngaged)
            {
                EventLightsStatusText.Text = string.Empty;
                EventLightsStatusText.Visibility = Visibility.Collapsed;
                return;
            }
            EventLightsStatusText.Visibility = Visibility.Visible;
            EventLightsStatusText.Text = Loc.F("EventLights_Status_Fmt",
                DescribeLook(LightLook.KindRedline), DescribeLook(LightLook.KindPit),
                _plugin.EventLightWritesThisSession);
        }

        private string DescribeLook(string kind)
        {
            string name; EventLookSource src;
            _plugin.DescribeEventLook(kind, out name, out src);
            if (_plugin.EventLookIsOwnFlash(kind)) name = Loc.T("EventLights_OwnPit");
            switch (src)
            {
                case EventLookSource.PerCar:      return Loc.F("EventLights_FromPerCar_Fmt", name);
                case EventLookSource.CarData:     return Loc.T("EventLights_FromCarData");
                case EventLookSource.PatternLink: return Loc.F("EventLights_FromLink_Fmt", name);
                case EventLookSource.Default:     return Loc.F("EventLights_FromDefault_Fmt", name);
                default:                          return Loc.T("EventLights_FromNone");
            }
        }

        private void SaveEventLooks()
        {
            _plugin.SaveLightPatterns();
            _plugin.EventLightsInvalidate();
        }

        // ---------------- switches and pickers ----------------

        /// <summary>Preview beside one of the two pickers: play whatever is
        /// picked there on the wheel. The choices that are not looks have
        /// nothing of their own to show.</summary>
        private void EventDefaultPreview_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin == null) return;
            bool redline = ((sender as FrameworkElement)?.Tag as string) == "redline";
            var combo = redline ? EventDefaultRedlineCombo : EventDefaultPitCombo;
            var lib = _plugin.LightPatterns;
            string id = (combo?.SelectedItem as LookItem)?.Id;
            // A car left on "same as every other car" plays what they use.
            if (_evCarOnly && id == null) id = redline ? lib.DefaultRedlineLookId : lib.DefaultPitLookId;
            string text = LightPatternStore.FindLook(lib, id) == null
                ? Loc.T("EventLights_PreviewNoLook")
                : PreviewRefusalText(_plugin.PreviewEventLook(id));
            if (EventLightsPickStatusText != null) EventLightsPickStatusText.Text = text;
        }

        /// <summary>Any of the four flag boxes. Each is its own setting, and
        /// none of them depends on the two rows above.
        ///
        /// Only the box that was ticked is written. All four used to be read
        /// back from the boxes on any one tick, so boxes that had fallen
        /// behind the settings (One time setup's switch sets all four from
        /// outside this section) put the old answers back for the other
        /// three.</summary>
        private void EventFlag_Changed(object sender, RoutedEventArgs e)
        {
            if (_evUiLoading || _suppressEvents || _plugin?.Settings == null) return;
            var s = _plugin.Settings;
            bool on = (sender as CheckBox)?.IsChecked == true;
            if (ReferenceEquals(sender, EventFlagYellowCheck)) s.EventLightFlagYellow = on;
            else if (ReferenceEquals(sender, EventFlagWhiteCheck)) s.EventLightFlagWhite = on;
            else if (ReferenceEquals(sender, EventFlagMeatballCheck)) s.EventLightFlagMeatball = on;
            else if (ReferenceEquals(sender, EventFlagCheckeredCheck)) s.EventLightFlagCheckered = on;
            else return;
            _plugin.PersistSettings();
        }

        /// <summary>Show the ticked flags on the wheel one after another, as
        /// they will appear, so nobody has to wait for a race to throw one.
        /// With none ticked it plays all four: seeing them is how someone
        /// decides which to tick.</summary>
        private void EventFlagsPreview_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin == null) return;
            EventFlag flags = EventFlag.None;
            if (EventFlagYellowCheck?.IsChecked == true) flags |= EventFlag.Yellow;
            if (EventFlagWhiteCheck?.IsChecked == true) flags |= EventFlag.White;
            if (EventFlagMeatballCheck?.IsChecked == true) flags |= EventFlag.Meatball;
            if (EventFlagCheckeredCheck?.IsChecked == true) flags |= EventFlag.Checkered;
            if (flags == EventFlag.None)
                flags = EventFlag.Yellow | EventFlag.White | EventFlag.Meatball | EventFlag.Checkered;
            var refusal = _plugin.PreviewEventFlags(flags);
            if (EventLightsPickStatusText != null)
                EventLightsPickStatusText.Text = refusal == TrueforcePlugin.EventPreviewRefusal.None
                    ? Loc.T("EventLights_PreviewingFlags")
                    : PreviewRefusalText(refusal);
        }

        /// <summary>What to say after asking for a preview. Each key is its
        /// own literal call: the key checker only follows a literal.</summary>
        private static string PreviewRefusalText(TrueforcePlugin.EventPreviewRefusal refusal)
        {
            switch (refusal)
            {
                case TrueforcePlugin.EventPreviewRefusal.None:        return Loc.T("EventLights_Previewing");
                case TrueforcePlugin.EventPreviewRefusal.Off:         return Loc.T("Plugin_PluginSwitchedOffSo");
                case TrueforcePlugin.EventPreviewRefusal.NoWheel:     return Loc.T("Plugin_NoSupportedWheelDetected");
                case TrueforcePlugin.EventPreviewRefusal.Unreachable: return Loc.T("Plugin_CouldNotReachWheel2");
                case TrueforcePlugin.EventPreviewRefusal.NotFree:     return Loc.T("EventLights_PreviewNotFree");
                case TrueforcePlugin.EventPreviewRefusal.NoSelection: return Loc.T("EventLights_PreviewNoSelection");
                default:                                              return string.Empty;
            }
        }

        /// <summary>Either of the two pickers. They set the choice every car
        /// uses, or the active car's own entry while "Only for this car" is
        /// ticked.</summary>
        private void EventDefaultLook_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_evUiLoading || _plugin == null) return;
            bool redline = ReferenceEquals(sender, EventDefaultRedlineCombo);
            var combo = redline ? EventDefaultRedlineCombo : EventDefaultPitCombo;
            string id = (combo?.SelectedItem as LookItem)?.Id;
            if (_evCarOnly)
            {
                _plugin.SetCarEventLook(redline ? LightLook.KindRedline : LightLook.KindPit, id);
            }
            else
            {
                var lib = _plugin.LightPatterns;
                if (redline) lib.DefaultRedlineLookId = id; else lib.DefaultPitLookId = id;
                SaveEventLooks();
            }
            RefreshEventLightsStatus();
        }

        /// <summary>"Only for this car". Ticking it points the two pickers at
        /// the car being driven and changes nothing until one of them is
        /// used. Unticking it removes the car's entries, so the car is back
        /// on what every other car uses.</summary>
        private void EventCarOnly_Changed(object sender, RoutedEventArgs e)
        {
            if (_evUiLoading || _plugin == null) return;
            bool on = EventCarOnlyCheck?.IsChecked == true;
            _evCarOnlyPending = on;
            if (!on)
            {
                _plugin.SetCarEventLook(LightLook.KindRedline, null);
                _plugin.SetCarEventLook(LightLook.KindPit, null);
            }
            RefreshEventLightsUi();
        }

        // ---------------- links on a pattern ----------------

        /// <summary>Point the two link pickers in the pattern editor at the
        /// pattern being edited. Called whenever that changes.</summary>
        internal void RefreshPatternLookLinks()
        {
            if (_plugin == null || PatternRedlineLookCombo == null || PatternPitLookCombo == null) return;
            var lib = _plugin.LightPatterns;
            bool was = _evUiLoading;
            _evUiLoading = true;
            try
            {
                // Only a pattern of ours can carry a link; a firmware sweep or a
                // scratch slot has nowhere to keep one.
                bool linkable = _editing != null && !EditingIsReadOnly
                             && lib.Patterns.Any(p => ReferenceEquals(p, _editing));
                // "My default" hands the choice on. The entries after it are
                // this pattern's own answer and stop there, so a pattern can
                // keep its own colors even when a default look is set.
                FillLookCombo(PatternRedlineLookCombo, lib, LightLook.KindRedline,
                              Loc.T("EventLights_PatternDefault"), linkable ? _editing.RedlineLookId : null,
                              new LookItem { Id = LightLook.OwnColorsId, Text = Loc.T("EventLights_PatternOwnRedline") });
                FillLookCombo(PatternPitLookCombo, lib, LightLook.KindPit,
                              Loc.T("EventLights_PatternDefault"), linkable ? _editing.PitLookId : null,
                              new LookItem { Id = LightLook.OffId, Text = Loc.T("EventLights_NonePit") },
                              new LookItem { Id = LightLook.OwnColorsId, Text = Loc.T("EventLights_PatternOwnPit") });
                PatternRedlineLookCombo.IsEnabled = linkable;
                PatternPitLookCombo.IsEnabled = linkable;
            }
            finally { _evUiLoading = was; }
        }

        private void PatternLookLink_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_evUiLoading || _patternUiLoading || _editing == null || _plugin == null || _lookMode != null) return;
            string id = ((sender as ComboBox)?.SelectedItem as LookItem)?.Id;
            if (ReferenceEquals(sender, PatternRedlineLookCombo)) _editing.RedlineLookId = id;
            else _editing.PitLookId = id;
            SaveEventLooks();
        }

        // ---------------- looks in the pattern editor ----------------
        //
        // The pattern editor works on one object, _editing, and every handler
        // in it ends by showing that object on the wheel. While the list holds
        // looks, _editing is a stand-in: a pattern that is never stored, whose
        // colors are the one picture of the look being edited. The handlers
        // edit it exactly as they edit a pattern, and the two places that
        // would put it on the wheel (ShowOnWheelThrottled, ShowOnWheelNow)
        // copy its colors into the look instead (CommitLookFrame). Nothing
        // else in the editor has to know what a look is.

        /// <summary>Null while the list holds patterns, otherwise the kind of
        /// look it holds (LightLook.KindRedline or KindPit).</summary>
        private string _lookMode;
        private LightPattern _lookScratch;
        /// <summary>What the editor was on when the list was switched to
        /// looks, so switching back lands on it again.</summary>
        private LightPattern _patternBeforeLooks;
        private Border[] _lookOtherCells;

        private bool EditingALook
            => _lookMode != null && _evLook != null && _lookScratch != null && ReferenceEquals(_editing, _lookScratch);

        /// <summary>Fill the picker above the list. Rebuilt on a language
        /// change, since the entries are resolved on the way in.</summary>
        private void BuildEditKindCombo()
        {
            if (PatternEditKindCombo == null) return;
            bool was = _evUiLoading;
            _evUiLoading = true;
            try
            {
                PatternEditKindCombo.Items.Clear();
                PatternEditKindCombo.Items.Add(Loc.T("Lightsync_PatternMakerYourPatterns"));
                PatternEditKindCombo.Items.Add(Loc.T("Lightsync_EditKindRedline"));
                PatternEditKindCombo.Items.Add(Loc.T("Lightsync_EditKindPit"));
                PatternEditKindCombo.SelectedIndex = _lookMode == LightLook.KindRedline ? 1
                                                   : _lookMode == LightLook.KindPit ? 2 : 0;
            }
            finally { _evUiLoading = was; }
        }

        private void PatternEditKind_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_evUiLoading || _plugin == null || PatternEditKindCombo == null) return;
            int i = PatternEditKindCombo.SelectedIndex;
            SetLookMode(i == 1 ? LightLook.KindRedline : i == 2 ? LightLook.KindPit : null);
        }

        // Edit and New beside the pattern picker open the editor and mean
        // patterns (SettingsControl.PatternEditorOpen.cs declares this), so a
        // list left on looks goes back to patterns first.
        partial void ShowPatternsInEditorList()
        {
            if (PatternEditKindCombo != null && PatternEditKindCombo.SelectedIndex != 0)
                PatternEditKindCombo.SelectedIndex = 0;
        }

        private void SetLookMode(string kind)
        {
            if (_plugin == null) return;
            if (_patternStore == null)
            {
                // The editor is not built, or its library was replaced under
                // it (InvalidatePatternUi), so there is nothing to load. A
                // list that was on looks still has to come back to patterns:
                // returning here left it on looks with the switch reading
                // "Your patterns", or hidden altogether in Simple, until
                // Edit or New rebuilt the editor.
                if (kind == null && _lookMode != null)
                {
                    _lookMode = null;
                    _evSelFrame = 0;
                    _evLook = null;
                    _lookScratch = null;
                    _patternBeforeLooks = null;
                    _editing = null;
                    if (PatternListPane != null) PatternListPane.Visibility = Visibility.Visible;
                    if (LookListPane != null) LookListPane.Visibility = Visibility.Collapsed;
                    ApplyLookModeChrome();
                }
                return;
            }
            if (string.Equals(kind, _lookMode, StringComparison.Ordinal)) return;

            if (_lookMode == null)
            {
                // Leaving patterns. A color the wheel is still owed (a write
                // held back by the throttle or an undo run) has to land now:
                // once the list holds looks, nothing is shown on the wheel.
                bool owed = _wheelShowOwed
                         || (_wheelShowTimer != null && _wheelShowTimer.IsEnabled)
                         || (_undoShowTimer != null && _undoShowTimer.IsEnabled);
                _wheelShowTimer?.Stop();
                _undoShowTimer?.Stop();
                _wheelShowOwed = false;
                if (owed) ShowOnWheelNow();
                _patternBeforeLooks = _editing;
            }

            _lookMode = kind;
            _evSelFrame = 0;
            _evLook = null;
            _lookScratch = null;
            if (PatternListPane != null) PatternListPane.Visibility = kind == null ? Visibility.Visible : Visibility.Collapsed;
            if (LookListPane != null) LookListPane.Visibility = kind == null ? Visibility.Collapsed : Visibility.Visible;

            if (kind == null)
            {
                _editing = _patternBeforeLooks;
                _patternBeforeLooks = null;
                ApplyLookModeChrome();
                RefreshPatternList();       // reloads the editor from the list's selection
                return;
            }
            SetPatternStatus(string.Empty);
            RefreshLookList(null);
        }

        /// <summary>Rebuild the list of looks and load one into the editor.</summary>
        /// <param name="selectId">The look to land on; null keeps the one in
        /// the editor, or takes the first.</param>
        private void RefreshLookList(string selectId)
        {
            if (LookList == null || _plugin == null || _lookMode == null) return;
            var lib = _plugin.LightPatterns;
            bool was = _evUiLoading;
            _evUiLoading = true;
            try
            {
                string keep = selectId ?? _evLook?.Id;
                LookList.Items.Clear();
                ListBoxItem first = null, wanted = null;
                foreach (var l in LightPatternStore.LooksOfKind(lib, _lookMode))
                {
                    var item = new ListBoxItem { Content = l.Name, Tag = l.Id, Padding = new Thickness(4, 2, 4, 2) };
                    LookList.Items.Add(item);
                    if (first == null) first = item;
                    if (keep != null && string.Equals(l.Id, keep, StringComparison.Ordinal)) wanted = item;
                }
                var pick = wanted ?? first;
                LookList.SelectedItem = pick;
                // Looked up again by id rather than kept: a restore can replace
                // the whole library underneath an open editor.
                _evLook = pick == null ? null : LightPatternStore.FindLook(lib, pick.Tag as string);
            }
            finally { _evUiLoading = was; }
            LoadSelectedLook();
        }

        private void LookList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_evUiLoading || _plugin == null || _lookMode == null) return;
            _evLook = LightPatternStore.FindLook(_plugin.LightPatterns, (LookList?.SelectedItem as ListBoxItem)?.Tag as string);
            _evSelFrame = 0;
            SetPatternStatus(string.Empty);
            LoadSelectedLook();
        }

        /// <summary>Put the look's picture into the editor, as the stand-in
        /// pattern the editor's handlers work on.</summary>
        private void LoadSelectedLook()
        {
            if (_lookMode == null) return;
            if (_evLook != null && _plugin != null)
                _evLook = LightPatternStore.FindLook(_plugin.LightPatterns, _evLook.Id);
            if (_evLook != null && _evSelFrame == 1 && !_evLook.HasSecondFrame) _evSelFrame = 0;

            _slotScratch = null;
            _lookScratch = _evLook == null ? null : new LightPattern
            {
                Id = "look:" + _evLook.Id + ":" + _evSelFrame,
                Name = _evLook.Name,
                DirectionWire = 3,
                RgbHex = (_evSelFrame == 1 ? _evLook.RgbHex2 : _evLook.RgbHex)
                         ?? new string('0', WheelLedChannel.LedCount * 6),
                Origin = "look",
                TrimExempt = _evLook.TrimExempt,
            };
            _editing = _lookScratch;

            _patternUiLoading = true;
            try { if (PatternNameBox != null) PatternNameBox.Text = _evLook?.Name ?? string.Empty; }
            finally { _patternUiLoading = false; }

            PaintLedCells();
            SelectLed(_selectedLed);
            ApplyEditorEnabledState();
            ApplyLookModeChrome();
            RefreshLookUndoButtons();
        }

        /// <summary>Show the controls that belong to what the list holds:
        /// fill direction, color tuning and the two link pickers for a
        /// pattern; the second picture and the timing for a look.</summary>
        private void ApplyLookModeChrome()
        {
            bool look = _lookMode != null;
            var forPattern = look ? Visibility.Collapsed : Visibility.Visible;
            if (PatternDirectionLabel != null) PatternDirectionLabel.Visibility = forPattern;
            if (PatternDirectionCombo != null) PatternDirectionCombo.Visibility = forPattern;
            if (PatternTrimHost != null) PatternTrimHost.Visibility = forPattern;
            if (PatternLookLinksGrid != null) PatternLookLinksGrid.Visibility = forPattern;
            if (LookFramePanel != null) LookFramePanel.Visibility = look ? Visibility.Visible : Visibility.Collapsed;
            if (!look) return;

            bool have = _evLook != null;
            bool two = have && _evLook.HasSecondFrame;
            bool was = _evUiLoading;
            _evUiLoading = true;
            try
            {
                if (LookFramePanel != null) LookFramePanel.IsEnabled = have;
                if (EventLookCopyBtn != null) EventLookCopyBtn.IsEnabled = have;
                if (EventLookDeleteBtn != null) EventLookDeleteBtn.IsEnabled = have;
                if (EventLookSecondFrameBox != null) EventLookSecondFrameBox.IsChecked = two;
                if (LookFramePickRow != null) LookFramePickRow.Visibility = two ? Visibility.Visible : Visibility.Collapsed;
                if (LookFrame1Radio != null) LookFrame1Radio.IsChecked = _evSelFrame == 0;
                if (LookFrame2Radio != null) LookFrame2Radio.IsChecked = _evSelFrame == 1;

                // Two pictures always alternate, so "flash" has nothing to add.
                if (EventLookFlashBox != null)
                {
                    EventLookFlashBox.IsChecked = two || (have && _evLook.BlinkMs > 0);
                    EventLookFlashBox.IsEnabled = have && !two;
                }
                if (EventLookMsBox != null)
                {
                    int ms = !have ? 0 : two ? EventLookRules.SwapMs(_evLook.BlinkMs) : _evLook.BlinkMs;
                    EventLookMsBox.Text = ms > 0 ? ms.ToString() : string.Empty;
                    EventLookMsBox.IsEnabled = have && (two || _evLook.BlinkMs > 0);
                }
            }
            finally { _evUiLoading = was; }
            PaintLookOtherStrip();
        }

        /// <summary>The picture the big strip is NOT editing, small, so both
        /// can be seen at once. A click on it swaps which one is edited.</summary>
        private void PaintLookOtherStrip()
        {
            if (LookOtherStrip == null) return;
            if (_lookOtherCells == null)
            {
                _lookOtherCells = new Border[WheelLedChannel.LedCount];
                LookOtherStrip.Items.Clear();
                for (int i = 0; i < _lookOtherCells.Length; i++)
                {
                    var cell = new Border
                    {
                        Width = 14, Height = 14, Margin = new Thickness(1, 0, 1, 0),
                        CornerRadius = new CornerRadius(2),
                        BorderThickness = new Thickness(1),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60)),
                        Background = Brushes.Black,
                        Cursor = Cursors.Hand,
                    };
                    cell.MouseLeftButtonUp += LookOtherStrip_Click;
                    _lookOtherCells[i] = cell;
                    LookOtherStrip.Items.Add(cell);
                }
            }
            byte[] rgb = _evLook == null ? null : (_evSelFrame == 1 ? _evLook.Rgb() : _evLook.Rgb2());
            for (int i = 0; i < _lookOtherCells.Length; i++)
                _lookOtherCells[i].Background = rgb != null && rgb.Length >= (i + 1) * 3
                    ? new SolidColorBrush(Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]))
                    : Brushes.Black;
        }

        private void LookOtherStrip_Click(object sender, MouseButtonEventArgs e)
        {
            if (_evLook == null || !_evLook.HasSecondFrame) return;
            _evSelFrame = _evSelFrame == 1 ? 0 : 1;
            LoadSelectedLook();
        }

        private void LookFramePick_Changed(object sender, RoutedEventArgs e)
        {
            if (_evUiLoading || _evLook == null || _lookMode == null) return;
            int f = LookFrame2Radio?.IsChecked == true && _evLook.HasSecondFrame ? 1 : 0;
            if (f == _evSelFrame) return;
            _evSelFrame = f;
            LoadSelectedLook();
        }

        /// <summary>Copy the stand-in's colors into the picture of the look
        /// it stands for, and save. This is what "show it on the wheel" means
        /// while a look is being edited.</summary>
        private void CommitLookFrame()
        {
            if (!EditingALook) return;
            if (_evSelFrame == 1) _evLook.RgbHex2 = _lookScratch.RgbHex;
            else _evLook.RgbHex = _lookScratch.RgbHex;
            SaveEventLooks();
        }

        // ---------------- undo for a look ----------------

        private readonly Dictionary<string, EditHistory<string>> _lookHistory
            = new Dictionary<string, EditHistory<string>>();

        private static string LookSnapshot(LightLook l)
            => (l.RgbHex ?? string.Empty) + "|" + (l.RgbHex2 ?? string.Empty) + "|" + l.BlinkMs;

        /// <summary>Record the look as it is, before a change. Both pictures
        /// and the timing are one step, so undoing "add a second picture"
        /// takes the picture away again.</summary>
        private void NoteLookEdit()
        {
            if (_evLook == null || string.IsNullOrEmpty(_evLook.Id)) return;
            EditHistory<string> h;
            if (!_lookHistory.TryGetValue(_evLook.Id, out h)) _lookHistory[_evLook.Id] = h = new EditHistory<string>();
            h.Record(LookSnapshot(_evLook));
            _lastEdited = "look";
            RefreshLookUndoButtons();
        }

        private void RefreshLookUndoButtons()
        {
            EditHistory<string> h = null;
            if (_evLook != null && !string.IsNullOrEmpty(_evLook.Id)) _lookHistory.TryGetValue(_evLook.Id, out h);
            if (PatternUndoBtn != null) PatternUndoBtn.IsEnabled = h != null && h.CanUndo;
            if (PatternRedoBtn != null) PatternRedoBtn.IsEnabled = h != null && h.CanRedo;
        }

        private void StepLookHistory(bool redo)
        {
            if (_evLook == null || string.IsNullOrEmpty(_evLook.Id)) return;
            EditHistory<string> h;
            string to;
            if (!_lookHistory.TryGetValue(_evLook.Id, out h)
                || !(redo ? h.TryRedo(LookSnapshot(_evLook), out to) : h.TryUndo(LookSnapshot(_evLook), out to)))
            {
                RefreshLookUndoButtons();
                return;
            }
            _sliderUndoKey = null;
            var parts = to.Split('|');
            if (parts.Length >= 3)
            {
                _evLook.RgbHex = parts[0];
                _evLook.RgbHex2 = parts[1].Length > 0 ? parts[1] : null;
                int ms;
                if (int.TryParse(parts[2], out ms)) _evLook.BlinkMs = ms;
                SaveEventLooks();
            }
            LoadSelectedLook();
            _lastEdited = "look";
            SetPatternStatus(redo ? Loc.T("PatternEditor_Redid") : Loc.T("PatternEditor_Undid"));
        }

        // ---------------- what only a look has ----------------

        private void EventLookSecondFrame_Changed(object sender, RoutedEventArgs e)
        {
            if (_evUiLoading || _evLook == null || _lookMode == null) return;
            NoteLookEdit();
            if (EventLookSecondFrameBox?.IsChecked == true)
            {
                // Start the second picture as something visibly different from
                // the first: a second picture equal to the first trades places
                // with itself and shows nothing.
                string yellow = LightLook.SolidHex(0xFF, 0xFF, 0x00);
                _evLook.RgbHex2 = string.Equals(_evLook.RgbHex, yellow, StringComparison.OrdinalIgnoreCase)
                    ? LightLook.SolidHex(0x00, 0x00, 0xFF) : yellow;
                if (_evLook.BlinkMs <= 0) _evLook.BlinkMs = EventLookRules.DefaultSwapMs;
                // Land on the new picture: it is the one about to be colored.
                _evSelFrame = 1;
            }
            else
            {
                _evLook.RgbHex2 = null;
                _evSelFrame = 0;
            }
            SaveEventLooks();
            LoadSelectedLook();
        }

        private void EventLookTiming_Changed(object sender, RoutedEventArgs e)
        {
            if (_evUiLoading || _evLook == null || _lookMode == null || _evLook.HasSecondFrame) return;
            NoteLookEdit();
            bool flash = EventLookFlashBox?.IsChecked == true;
            if (!flash) _evLook.BlinkMs = 0;
            else if (_evLook.BlinkMs <= 0)
                _evLook.BlinkMs = _evLook.Kind == LightLook.KindPit ? EventLookRules.DefaultSwapMs : 185;
            SaveEventLooks();
            ApplyLookModeChrome();
        }

        private void EventLookMs_Committed(object sender, RoutedEventArgs e)
        {
            if (_evUiLoading || _evLook == null || _lookMode == null) return;
            int ms;
            if (int.TryParse((EventLookMsBox?.Text ?? string.Empty).Trim(), out ms))
            {
                // 30 ms is about the fastest blink in the published car data;
                // a two-picture look is held to its floor on top of that.
                if (ms < 30) ms = 30; else if (ms > 5000) ms = 5000;
                if (_evLook.HasSecondFrame) ms = EventLookRules.SwapMs(ms);
                if (ms != _evLook.BlinkMs)
                {
                    NoteLookEdit();
                    _evLook.BlinkMs = ms;
                    SaveEventLooks();
                }
            }
            ApplyLookModeChrome();
        }

        private void EventLookMs_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) EventLookMs_Committed(sender, null);
        }

        /// <summary>The name box, while the list holds looks.</summary>
        private void CommitLookName()
        {
            if (_evLook == null || _plugin == null) return;
            string typed = (PatternNameBox?.Text ?? string.Empty).Trim();
            if (typed.Length == 0 || string.Equals(typed, _evLook.Name, StringComparison.Ordinal))
            {
                if (PatternNameBox != null) PatternNameBox.Text = _evLook.Name ?? string.Empty;
                return;
            }
            // Unique within its kind, so two pickers never show the same name
            // for different looks.
            var lib = _plugin.LightPatterns;
            var taken = new HashSet<string>(
                LightPatternStore.LooksOfKind(lib, _evLook.Kind).Where(l => !ReferenceEquals(l, _evLook) && l.Name != null)
                    .Select(l => l.Name), StringComparer.OrdinalIgnoreCase);
            string unique = typed;
            for (int n = 2; taken.Contains(unique) && n < 1000; n++) unique = typed + " (" + n + ")";
            _evLook.Name = unique;
            SaveEventLooks();
            RefreshLookList(_evLook.Id);
            RefreshEventLightsUi();     // the pickers list looks by name
            SetPatternStatus(Loc.F("EventLights_LookSaved_Fmt", unique));
        }

        private void EventLookNew_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin == null || _lookMode == null) return;
            bool pit = _lookMode == LightLook.KindPit;
            var made = LightPatternStore.AddLook(_plugin.LightPatterns, _lookMode,
                pit ? Loc.T("EventLights_NewPit") : Loc.T("EventLights_NewRedline"),
                LightLook.SolidHex(0xFF, 0xFF, 0xFF), null, pit ? EventLookRules.DefaultSwapMs : 185, "user");
            _evSelFrame = 0;
            SaveEventLooks();
            RefreshLookList(made?.Id);
            RefreshEventLightsUi();
            SetPatternStatus(Loc.T("PatternEditor_ClickLEDThenColor"));
        }

        private void EventLookCopy_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin == null || _evLook == null || _lookMode == null) return;
            var src = _evLook;
            var made = LightPatternStore.AddLook(_plugin.LightPatterns, src.Kind, src.Name,
                src.RgbHex, src.RgbHex2, src.BlinkMs, "user");
            if (made != null) made.TrimExempt = src.TrimExempt;
            _evSelFrame = 0;
            SaveEventLooks();
            RefreshLookList(made?.Id);
            RefreshEventLightsUi();
            SetPatternStatus(Loc.T("PatternEditor_CopiedEditOneFreely"));
        }

        private void EventLookDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin == null || _evLook == null || _lookMode == null) return;
            string name = _evLook.Name;
            if (!LightPatternStore.RemoveLook(_plugin.LightPatterns, _evLook.Id)) return;
            _evLook = null;
            _evSelFrame = 0;
            SaveEventLooks();
            RefreshLookList(null);
            RefreshEventLightsUi();
            SetPatternStatus(Loc.F("EventLights_LookDeleted_Fmt", name));
        }
    }
}
