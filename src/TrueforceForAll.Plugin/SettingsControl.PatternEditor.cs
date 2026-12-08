// The light-pattern maker on the LIGHTSYNC tab.
//
// Deliberately its own partial class: SettingsControl.xaml.cs is already past
// 13,000 lines and adding another feature to it makes the file harder to work
// in for everyone.
//
// The ten rectangles ARE the strip, left to right. Index 0 is the leftmost LED,
// confirmed on hardware, so what the user arranges here is what lights there
// with no mental flip. Preview writes the pattern to the slot they lent us and
// sweeps the bar, because a static picture cannot show which way it fills.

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
        private LightPatternStore _patternStore;
        private LightPatternLibrary _patternLib;
        private LightPattern _editing;
        private int _selectedLed;
        private Border[] _ledCells;
        private bool _patternUiLoading;

        // Enough range to build a real rev pattern without a color-wheel dialog,
        // which WPF does not provide and which would be overkill for ten LEDs.
        private static readonly string[] Palette =
        {
            "FF0000", "FF4000", "FF8000", "FFC000", "FFFF00", "C0FF00",
            "00FF00", "00FF80", "00FFFF", "0080FF", "0000FF", "8000FF",
            "FF00FF", "FF0080", "FFFFFF", "808080", "202020", "000000",
        };

        private static readonly (string Label, byte Wire)[] Directions =
        {
            ("PatternEditor_DirLeftToRight",          3),
            ("PatternEditor_DirRightToLeft",          4),
            ("PatternEditor_DirOutwardMiddle", 1),
            ("PatternEditor_DirInwardEnds",    2),
        };

        /// <summary>Forget the cached library so EnsurePatternUi rebuilds against
        /// whatever the plugin holds now. Called when a restore has replaced the
        /// library file underneath us: without it the editor keeps editing the
        /// pre-restore copy and saves it back over the restored one.</summary>
        internal void InvalidatePatternUi()
        {
            _patternStore = null;
            _patternLib = null;
        }

        /// <summary>Take the wheel's own five patterns into the library, the
        /// one time that is owed. True when the library is now in the wheel's
        /// order and the import is done.
        ///
        /// It counts as done only when every slot answered. It used to be
        /// marked done whatever came back, so a first open with the wheel off,
        /// the plugin Off or a game holding the pipe left the library on the
        /// shipped patterns, and the next sync that could read the wheel wrote
        /// those over the user's own five slots with no copy kept anywhere.
        /// A partial read keeps what it did get and asks again later.</summary>
        private bool ImportWheelPatternsIfOwed()
        {
            if (_patternLib == null || _plugin == null || _patternLib.ImportedFromWheel) return false;
            int started = Environment.TickCount;
            int unread;
            // A slot on loan holds one of OUR patterns, written there to show
            // it; the user's own pattern for that slot is in the slot backup.
            // Reading the wheel there would take ours in as theirs, and theirs
            // would be written over once the loan was returned.
            LightPatternStore.AdoptWheelOrder(_patternLib, sl => _plugin?.ReadSlotForImport(sl),
                                              WheelLedChannel.CustomSlotCount, true, out unread,
                                              p => _plugin != null ? _plugin.ToWireBytes(p) : p.Rgb(),
                                              sl => _plugin?.ReadSlotNameForImport(sl));
            // Back off only after a try that waited on the wheel (a game
            // holding the pipe). One that failed at once (plugin Off, wheel
            // off) costs nothing, so the next Edit or New tries again.
            _wheelImportTriedMs = unchecked(Environment.TickCount - started) >= 250
                ? Environment.TickCount : unchecked(Environment.TickCount - WheelImportRetryMs);
            if (unread > 0)
            {
                // Said only for a wheel that has slots: with no wheel found the
                // tab is shown on trust and there was never anything to read.
                if (_plugin.WheelHasSelectableLightPattern)
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] {unread} of the wheel's light slots could not be read, so its own patterns "
                        + "are not in the library yet and nothing will be written over them. Asking again later.");
                return false;
            }
            _patternLib.ImportedFromWheel = true;
            return true;
        }

        private string PatternOrderKey()
            => _patternLib?.Patterns == null ? string.Empty
             : string.Join(",", _patternLib.Patterns.Select(p => p?.Id));

        // When the import above last waited on the wheel. Such a try is five
        // slot reads that block for over a second while a game holds the pipe,
        // so an import that is still owed is not asked for on every click.
        private int _wheelImportTriedMs = unchecked(Environment.TickCount - WheelImportRetryMs);
        private const int WheelImportRetryMs = 30000;

        private void EnsurePatternUi()
        {
            if (_patternStore != null)
            {
                // Built already, but the wheel could not be read at the time.
                // Edit and New come through here (and so does the tab when it
                // is shown again), so this is where the import gets its next
                // chance.
                if (_patternLib != null && !_patternLib.ImportedFromWheel
                    && unchecked(Environment.TickCount - _wheelImportTriedMs) >= WheelImportRetryMs)
                {
                    // The first build opens the channel before reading; a
                    // plugin switched on since then needs the same.
                    if (_plugin.MasterMode != TrueforceMasterMode.Off)
                        _plugin.EnsureLedChannelOpen();
                    string before = PatternOrderKey();
                    bool done = ImportWheelPatternsIfOwed();
                    // A partial read still takes in what it could, so the
                    // list can have changed without the import being done.
                    if (done || before != PatternOrderKey())
                    {
                        _patternStore.Save(_patternLib);
                        if (done)
                        {
                            string msg;
                            _plugin.SyncSlotsToWheel(out msg);
                            RefreshSlotNames();
                        }
                        // Not while the list holds looks: it reloads the editor.
                        if (_lookMode == null) RefreshPatternList();
                    }
                }
                return;
            }

            // The plugin owns the library so a bound button can cycle it with no
            // window open; the editor works on that same instance rather than a
            // second copy that would drift.
            _patternStore = _plugin.LightPatternStoreInstance;
            _patternLib = _plugin.LightPatterns;

            // Opening this tab means the user is about to work on lighting, so
            // bring the channel up now rather than letting the first click be the
            // one that quietly fails. Also lets the slot names and contents below
            // be read at all.
            // Not while the plugin is switched off: opening runs a full HID++ probe
            // and resolve against the wheel, which is exactly the endpoint traffic
            // "off" is supposed to end. The editor itself still builds, so the tab
            // works and nothing downstream finds a half-initialised panel.
            if (_plugin.MasterMode != TrueforceMasterMode.Off)
                _plugin.EnsureLedChannelOpen();

            BuildLedCells();
            BuildPalette();
            RefreshSlotNames();

            // Work out which pattern is in which slot by looking at the wheel.
            // A slot whose colors we already have is ASSIGNED to that pattern
            // rather than copied in, which is what keeps one pattern one entry.
            // New contents are added only the first time, so deleting an imported
            // pattern does not bring it back next launch.
            // The first time, put the list in the order the WHEEL is already in,
            // so the top five are the five the user can see on the rim. After
            // that, position is what drives the wheel rather than the reverse.
            ImportWheelPatternsIfOwed();
            LightPatternStore.NormalizeSlots(_patternLib);
            _patternStore.Save(_patternLib);

            // Make the wheel agree with the list. On a first run this writes no
            // colors (the order was just adopted FROM the wheel) but it does put
            // the pattern names onto the slots, so the base's own menu reads as
            // the patterns rather than whatever they were called before. While
            // the import above is still owed it writes no colors either: the
            // sync holds off until the wheel's own patterns are in the list.
            string syncMsg;
            _plugin.SyncSlotsToWheel(out syncMsg);
            RefreshSlotNames();

            if (PatternDirectionCombo != null && PatternDirectionCombo.Items.Count == 0)
                // The table holds key names, so each label resolves on the way in
                // and a language change rebuilds the list with the new words.
                foreach (var d in Directions) PatternDirectionCombo.Items.Add(Loc.T(d.Label));

            // Point the library at whatever the wheel is showing right now, so
            // the editor opens on the pattern the user is actually looking at
            // rather than an arbitrary first entry. Writes nothing: the colors
            // are already on the wheel.
            // Not while the wheel's own patterns are still owed: the import
            // that ends that takes the slot in under its own name, where this
            // would add it under an invented one that the import then keeps.
            if (string.IsNullOrEmpty(_patternLib.CurrentId) && _patternLib.ImportedFromWheel)
            {
                // No stage means the slots would not read, so there is nothing
                // to adopt. Leaving CurrentId empty is correct: the next open
                // tries again rather than pinning the library to a guess.
                int adopt = _plugin.StageSlot();
                if (adopt != TrueforcePlugin.NoStageSlot) AdoptSlotContentsAsPattern(adopt);
            }

            RefreshPatternList();
            RefreshBrightness();
            RefreshLedTrim();
            // The list can also hold redline and pit limiter looks. A rebuild
            // (a restore replaced the library) keeps whichever it was showing.
            BuildEditKindCombo();
            if (_lookMode != null) RefreshLookList(null);
        }

        /// <summary>Show the wheel's current brightness, or hide the control on a
        /// wheel that does not offer it. Reads only: the value is whatever the
        /// user already had, and nothing here writes it back.</summary>
        private void RefreshBrightness()
        {
            if (LedBrightnessRow == null || LedBrightnessSlider == null) return;
            int pct = _plugin?.ReadLedBrightness() ?? -1;
            if (pct < 0)
            {
                LedBrightnessRow.Visibility = Visibility.Collapsed;
                return;
            }
            _patternUiLoading = true;
            try
            {
                LedBrightnessSlider.Value = pct;
                if (LedBrightnessText != null) LedBrightnessText.Text = pct + "%";
                LedBrightnessRow.Visibility = Visibility.Visible;
            }
            finally { _patternUiLoading = false; }
        }

        private void LedBrightness_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_patternUiLoading || _plugin == null) return;
            int pct = (int)Math.Round(LedBrightnessSlider.Value);
            if (LedBrightnessText != null) LedBrightnessText.Text = pct + "%";
            // Throttled like the color edits: dragging a slider would otherwise
            // fire a write per pixel down the pipe the wheel shares with force.
            _pendingBrightness = pct;
            if (_brightnessTimer == null)
            {
                _brightnessTimer = new System.Windows.Threading.DispatcherTimer
                { Interval = TimeSpan.FromMilliseconds(250) };
                _brightnessTimer.Tick += (s, ev) =>
                {
                    _brightnessTimer.Stop();
                    // Said beside the slider. It used to go to the Pattern
                    // Editor's status line, which is off the page unless the
                    // editor is open, so a refused change looked like nothing.
                    SetBrightnessStatus(_plugin.WriteLedBrightness(_pendingBrightness)
                        ? null : Loc.T("PatternEditor_WheelWouldNotAccept"));
                };
            }
            _brightnessTimer.Stop();
            _brightnessTimer.Start();
        }

        private int _pendingBrightness = -1;
        private System.Windows.Threading.DispatcherTimer _brightnessTimer;

        // ---------------- color trim ----------------

        /// <summary>Put the stored trim on the three sliders. Percentages, because
        /// "green at 59%" is a thing a person can hold in their head where 0.588
        /// is not.</summary>
        private void RefreshLedTrim()
        {
            if (LedTrimRSlider == null || _plugin?.Settings == null) return;
            _patternUiLoading = true;
            try
            {
                // Shows what is IN FORCE, which for anyone who has never touched
                // these is the shipped tuning rather than 100 across the board.
                float r, g, b; _plugin.EffectiveLedTrim(out r, out g, out b);
                LedTrimRSlider.Value = r * 100.0;
                LedTrimGSlider.Value = g * 100.0;
                LedTrimBSlider.Value = b * 100.0;
                UpdateLedTrimText();

                // Stored trim is never in force without visible UI. Anyone who
                // has ever moved a slider finds the section already open rather
                // than a live correction hidden behind a collapsed header. Null
                // is the default and only a deliberate drag makes it concrete,
                // so this fires for almost nobody.
                if (LedTrimExpander != null)
                    LedTrimExpander.IsExpanded = _plugin.Settings.LedTrimR.HasValue
                                              || _plugin.Settings.LedTrimG.HasValue
                                              || _plugin.Settings.LedTrimB.HasValue;
            }
            finally { _patternUiLoading = false; }
        }

        private void UpdateLedTrimText()
        {
            if (LedTrimRText != null) LedTrimRText.Text = (int)Math.Round(LedTrimRSlider.Value) + "%";
            if (LedTrimGText != null) LedTrimGText.Text = (int)Math.Round(LedTrimGSlider.Value) + "%";
            if (LedTrimBText != null) LedTrimBText.Text = (int)Math.Round(LedTrimBSlider.Value) + "%";
        }

        private void LedTrim_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_patternUiLoading || _plugin?.Settings == null) return;
            UpdateLedTrimText();

            // Moving a slider is a deliberate choice, so all three become
            // concrete and no future change to the shipped tuning moves them.
            _plugin.Settings.LedTrimR = (float)(LedTrimRSlider.Value / 100.0);
            _plugin.Settings.LedTrimG = (float)(LedTrimGSlider.Value / 100.0);
            _plugin.Settings.LedTrimB = (float)(LedTrimBSlider.Value / 100.0);

            // Same throttle as the brightness and color edits: a slider drag
            // would otherwise fire a 64-byte upload per pixel down the pipe the
            // wheel also uses for force.
            if (_trimTimer == null)
            {
                _trimTimer = new System.Windows.Threading.DispatcherTimer
                { Interval = TimeSpan.FromMilliseconds(250) };
                _trimTimer.Tick += (s, ev) =>
                {
                    _trimTimer.Stop();
                    _plugin.PersistSettings();
                    // Re-show whatever is on the rim so the trim is judged live.
                    // A test color wins, because that is what they are looking
                    // at while dragging.
                    if (_trimTestColor != null)
                        ShowFlatTestColor(_trimTestColor[0], _trimTestColor[1], _trimTestColor[2], null);
                    else
                    {
                        LightPattern shown;
                        string fail = ShowTrimResultOnWheel(out shown);
                        // An exempt pattern does not move when the trim moves,
                        // which reads as the sliders being broken.
                        SetTrimStatus(fail ?? (shown?.TrimExempt == true
                            ? Loc.T("PatternEditor_PatternGoesWheelUnchanged") : null));
                    }
                };
            }
            _trimTimer.Stop();
            _trimTimer.Start();
        }

        private void LedTrimYellow_Click(object sender, RoutedEventArgs e)
            => ShowFlatTestColor(0xFF, 0xFF, 0x00, Loc.T("Lightsync_LedTrimYellowShown"));

        private void LedTrimWhite_Click(object sender, RoutedEventArgs e)
            => ShowFlatTestColor(0xFF, 0xFF, 0xFF, Loc.T("Lightsync_LedTrimWhiteShown"));

        private void LedTrimReset_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin?.Settings == null) return;
            // Back to the shipped tuning, NOT to no correction at all. Clearing
            // to null is what makes this button safe to press by accident: it
            // returns the wheel to how it arrives out of the box rather than
            // stranding it on uncorrected colors.
            _plugin.Settings.LedTrimR = null;
            _plugin.Settings.LedTrimG = null;
            _plugin.Settings.LedTrimB = null;
            _plugin.PersistSettings();
            RefreshLedTrim();
            _trimTestColor = null;
            LightPattern shown;
            string fail = ShowTrimResultOnWheel(out shown);
            SetTrimStatus(Loc.T("PatternEditor_BackTuningWheelShips") + (fail != null ? " " + fail : string.Empty));
        }

        /// <summary>Light every LED one flat color, sent as INTENT so it passes
        /// through the trim on the way out. That is the whole point: the user
        /// drags until the trimmed result looks like the color they asked
        /// for.</summary>
        private void ShowFlatTestColor(byte r, byte g, byte b, string status)
        {
            if (_plugin == null) return;
            _trimTestColor = new[] { r, g, b };

            var rgb = new byte[WheelLedChannel.LedCount * 3];
            for (int i = 0; i < WheelLedChannel.LedCount; i++)
            {
                rgb[i * 3 + 0] = r;
                rgb[i * 3 + 1] = g;
                rgb[i * 3 + 2] = b;
            }

            int stage = _plugin.StageSlot();
            if (stage == TrueforcePlugin.NoStageSlot)
            {
                _trimTestColor = null;
                SetTrimStatus(TrueforcePlugin.NoStageSlotMessage);
                return;
            }

            string msg;
            bool ok = _plugin.BorrowSlot(new WheelLedChannel.WheelLedSlot
            {
                Slot = (byte)stage,
                DirectionWire = 3,
                Rgb = rgb,
            }, out msg, displayLevel: WheelLedChannel.LedCount);

            if (!ok) { _trimTestColor = null; SetTrimStatus(msg); }
            else if (status != null) SetTrimStatus(status);
        }

        // Which flat color the trim sliders are being judged against, or null
        // when the rim is back to showing a real pattern.
        private byte[] _trimTestColor;
        private System.Windows.Threading.DispatcherTimer _trimTimer;

        // ---------------- undo ----------------
        //
        // Every edit here is saved as it is made, so without this a misclick
        // was permanent (owner, 2026-11-29). One history per pattern, kept for
        // as long as SimHub is open: the colors, the fill direction and the
        // color-tuning switch, recorded before each change. A slider drag is
        // one step, from press to release.

        private readonly Dictionary<string, EditHistory<string>> _patternHistory
            = new Dictionary<string, EditHistory<string>>();
        private long _sliderUndoMs;
        private string _sliderUndoKey;          // pattern and LED the open slider step belongs to
        private System.Windows.Threading.DispatcherTimer _undoShowTimer;
        /// <summary>Which editor was changed last, "pattern" or "look": the
        /// one Ctrl+Z and Ctrl+Y act on.</summary>
        private string _lastEdited;
        private bool _undoKeysHooked;

        private static string PatternSnapshot(LightPattern p)
            => (p.RgbHex ?? string.Empty) + "|" + p.DirectionWire + "|" + (p.TrimExempt ? "1" : "0");

        private EditHistory<string> PatternHistory(bool create)
        {
            if (_editing == null || EditingIsReadOnly || string.IsNullOrEmpty(_editing.Id)) return null;
            EditHistory<string> h;
            if (!_patternHistory.TryGetValue(_editing.Id, out h) && create)
                _patternHistory[_editing.Id] = h = new EditHistory<string>();
            return h;
        }

        /// <summary>Record the pattern as it is, before a change.</summary>
        /// <param name="fromSlider">The change is one tick of a color slider. A
        /// drag, or an arrow key held down, is hundreds of those and has to
        /// come back as a single step.</param>
        private void NotePatternEdit(bool fromSlider = false)
        {
            // A look keeps its own history (both pictures and the timing in
            // one step), so only the slider bookkeeping below is shared.
            bool look = EditingALook;
            var h = look ? null : PatternHistory(true);
            if (!look && h == null) return;
            if (fromSlider)
            {
                long now = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
                string key = _editing.Id + "/" + _selectedLed;
                bool sameRun = _sliderUndoKey == key && (RgbSliderDragInProgress() || now - _sliderUndoMs < 700);
                _sliderUndoKey = key;
                _sliderUndoMs = now;
                if (sameRun) return;
            }
            else _sliderUndoKey = null;
            if (look) { NoteLookEdit(); return; }
            h.Record(PatternSnapshot(_editing));
            _lastEdited = "pattern";
            RefreshPatternUndoButtons();
        }

        private void RefreshPatternUndoButtons()
        {
            if (_lookMode != null) { RefreshLookUndoButtons(); return; }
            var h = PatternHistory(false);
            if (PatternUndoBtn != null) PatternUndoBtn.IsEnabled = h != null && h.CanUndo;
            if (PatternRedoBtn != null) PatternRedoBtn.IsEnabled = h != null && h.CanRedo;
        }

        private void StepPatternHistory(bool redo)
        {
            if (_lookMode != null) { StepLookHistory(redo); return; }
            var h = PatternHistory(false);
            string to;
            if (h == null || !(redo ? h.TryRedo(PatternSnapshot(_editing), out to)
                                    : h.TryUndo(PatternSnapshot(_editing), out to)))
            {
                RefreshPatternUndoButtons();
                return;
            }
            _sliderUndoKey = null;
            var parts = to.Split('|');
            if (parts.Length < 3) return;
            _editing.RgbHex = parts[0];
            byte dir;
            if (byte.TryParse(parts[1], out dir)) _editing.DirectionWire = dir;
            _editing.TrimExempt = parts[2] == "1";
            _patternStore.Save(_patternLib);

            _patternUiLoading = true;
            try
            {
                if (PatternApplyTrimBox != null) PatternApplyTrimBox.IsChecked = !_editing.TrimExempt;
                if (PatternDirectionCombo != null)
                {
                    int d = Array.FindIndex(Directions, x => x.Wire == _editing.DirectionWire);
                    PatternDirectionCombo.SelectedIndex = d < 0 ? 0 : d;
                }
            }
            finally { _patternUiLoading = false; }
            PaintLedCells();
            SelectLed(_selectedLed);
            RefreshPatternUndoButtons();
            _lastEdited = "pattern";
            SetPatternStatus(redo ? Loc.T("PatternEditor_Redid") : Loc.T("PatternEditor_Undid"));

            // The wheel gets the result once the presses stop: stepping back
            // five times in a row is one slot write, not five.
            if (_undoShowTimer == null)
            {
                _undoShowTimer = new System.Windows.Threading.DispatcherTimer
                { Interval = TimeSpan.FromMilliseconds(450) };
                _undoShowTimer.Tick += (s, e) => { _undoShowTimer.Stop(); ShowOnWheelNow(); };
            }
            _undoShowTimer.Stop();
            _undoShowTimer.Start();
        }

        private void PatternUndo_Click(object sender, RoutedEventArgs e) => StepPatternHistory(false);
        private void PatternRedo_Click(object sender, RoutedEventArgs e) => StepPatternHistory(true);

        /// <summary>Ctrl+Z and Ctrl+Y (or Ctrl+Shift+Z) for whichever of the two
        /// editors was changed last. A text box keeps its own undo.</summary>
        private void HookEditorUndoKeys()
        {
            if (_undoKeysHooked) return;
            _undoKeysHooked = true;
            PreviewKeyDown += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                if (e.Key != Key.Z && e.Key != Key.Y) return;
                if (e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase) return;
                bool redo = e.Key == Key.Y || (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                // One strip serves patterns and looks, so the mode the editor
                // is in has to match what was edited last.
                if (PatternLedStrip == null || !PatternLedStrip.IsVisible) return;
                if (_lastEdited == "look" && _lookMode != null)
                {
                    StepLookHistory(redo);
                    e.Handled = true;
                }
                else if (_lastEdited == "pattern" && _lookMode == null)
                {
                    StepPatternHistory(redo);
                    e.Handled = true;
                }
            };
        }

        private void BuildLedCells()
        {
            if (PatternLedStrip == null) return;
            HookEditorUndoKeys();
            _ledCells = new Border[WheelLedChannel.LedCount];
            PatternLedStrip.Items.Clear();
            for (int i = 0; i < _ledCells.Length; i++)
            {
                var cell = new Border
                {
                    Width = 34, Height = 46, Margin = new Thickness(2, 0, 2, 0),
                    CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(2),
                    BorderBrush = Brushes.Transparent,
                    Background = Brushes.Black,
                    Cursor = Cursors.Hand,
                    Tag = i,
                    // Numbered so a user can say "LED 7 is wrong" and be understood.
                    Child = new TextBlock
                    {
                        Text = (i + 1).ToString(),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, 0, 2),
                        FontSize = 10, Opacity = 0.75, Foreground = Brushes.White,
                    },
                };
                cell.MouseLeftButtonUp += LedCell_Click;
                _ledCells[i] = cell;
                PatternLedStrip.Items.Add(cell);
            }
        }

        private void BuildPalette()
        {
            if (PatternPalette == null) return;
            PatternPalette.Items.Clear();
            foreach (string hex in Palette)
            {
                var sw = new Border
                {
                    Width = 26, Height = 26, Margin = new Thickness(0, 0, 4, 4),
                    CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60)),
                    Background = BrushFromHex(hex),
                    Cursor = Cursors.Hand,
                    Tag = hex,
                    ToolTip = "#" + hex,
                };
                sw.MouseLeftButtonUp += Swatch_Click;
                PatternPalette.Items.Add(sw);
            }
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            byte[] b = LightSlotBackupStore.FromHex(hex);
            return b != null && b.Length >= 3
                ? new SolidColorBrush(Color.FromRgb(b[0], b[1], b[2]))
                : Brushes.Black;
        }

        /// <summary>The wheel's own four sweeps, in device effect order (1..4).
        /// Shown for context: they are firmware patterns we cannot edit, but a
        /// user picking a pattern is choosing among ALL nine things the wheel can
        /// show, not just ours. Same order as the picker's labels and
        /// TrueforcePlugin.BuiltinEffectDirectionWire.</summary>
        private static string[] WheelBuiltinEffects =>
            new[]{ Loc.T("PatternEditor_InsideOut"), Loc.T("Settings_RemoteRevOutsideInRadio"), Loc.T("Settings_RemoteRevLtrRadio"), Loc.T("PatternEditor_RightLeft") };

        /// <summary>Device direction value for built-in sweep <paramref name="index"/>
        /// (0-based, effect index + 1). One definition, in TrueforcePlugin: the
        /// dash mirror needs the same table to draw a built-in sweep the way the
        /// wheel fills it.</summary>
        private static byte BuiltinEffectDirection(int index)
            => TrueforcePlugin.BuiltinEffectDirectionWire(index + 1);

        /// <summary>Whether the thing being edited is something the user can
        /// actually change. Built-in sweeps are firmware, so their controls are
        /// shown (so the direction is visible) but disabled.</summary>
        private bool EditingIsReadOnly => _editing?.Origin == "builtin-effect";

        /// <summary>One row of the picker. The list deliberately mirrors what the
        /// WHEEL offers, top to bottom: its four fixed sweeps, then its five
        /// stored slots, then the patterns inside the slot we borrow, which is the
        /// only section that is ours to reorder.</summary>
        private sealed class PatternRow
        {
            public string Text;
            public string Kind;          // header | note | wheelEffect | emptySlot | library
            public LightPattern Pattern; // library rows only
            public int Slot = -1;        // which slot the row sits at, -1 when none
            /// <summary>Physically stored on the wheel, so it works with SimHub
            /// closed. Drawn with a bracket down the left edge.</summary>
            public bool OnWheel;
            /// <summary>The bare name, without the indentation and markers the
            /// display text carries. What inline rename edits.</summary>
            public string EditableName;
            public override string ToString() => Text;
        }

        /// <summary>Which slot is being edited directly, or -1 when the editor is
        /// on a library pattern. Editing a wheel slot writes straight to that slot
        /// (with a backup first), because the user is changing THEIR slot rather
        /// than a pattern we swap through ours.</summary>
        /// <summary>Which slot the pattern being edited lives in, or -1 when it
        /// only exists in the plugin. Derived rather than tracked: it used to be
        /// a field set alongside _editing, which meant two things had to be
        /// updated together and a missed one edited the wrong target.</summary>
        private int _editingSlot => IsResident(_editing) ? _editing.Slot : -1;

        /// <summary>Whether a pattern really lives in one of the wheel's slots.
        /// Its place in the list says so (Slot), but only once the wheel's own
        /// patterns have been read into the library: until then the slots
        /// still hold the user's own patterns, and the top of the list is only
        /// listed there. Every pattern is then handled as the plugin's, shown
        /// through the slot on loan with a backup, edited and saved in the
        /// library, never written into a slot.</summary>
        private bool IsResident(LightPattern p)
            => p != null && p.OnWheel && _patternLib?.ImportedFromWheel == true;

        /// <summary>The library pattern the wheel is showing now, or null for a
        /// built-in sweep, the car's own colors or a slot whose pattern is not
        /// in the library yet. One of ours standing in the slot on loan, or
        /// the one that lives in the slot the wheel has selected. Read from the
        /// plugin's library, so it works with the editor put away.</summary>
        private LightPattern PatternShowingNow()
        {
            var lib = _plugin?.LightPatterns;
            if (lib?.Patterns == null) return null;
            // A slot lent to event lighting holds an event's colors, not a
            // pattern of ours, and the wheel is on a sweep.
            if (_plugin.BorrowedSlot >= 0 && !_plugin.EventLightsHoldLoan)
                return lib.Patterns.FirstOrDefault(p => p != null && p.Id == lib.CurrentId);
            int sel = _plugin.GetWheelPatternSelection();
            if (sel >= WheelSlotFirstEffect && sel <= 9 && lib.ImportedFromWheel)
                return lib.Patterns.FirstOrDefault(p => p != null && p.Slot == sel - WheelSlotFirstEffect);
            return null;
        }

        /// <summary>Scratch pattern used while editing a wheel slot directly, so
        /// the editor code has a single object to work against either way. Never
        /// stored in the library.</summary>
        private LightPattern _slotScratch;

        private System.Collections.Generic.List<PatternRow> _rows =
            new System.Collections.Generic.List<PatternRow>();

        // Set by an editor action that adds or moves a row, so the next
        // rebuild scrolls the list to it. Cleared by that rebuild.
        private bool _scrollListToSelection;

        private void RefreshPatternList()
        {
            if (PatternList == null) return;
            _patternUiLoading = true;
            try
            {
                string keepId = _editing?.Id;

                _rows.Clear();
                // Everything from here to the end of the slots physically lives on
                // the wheel and keeps working with SimHub closed. The bracket down
                // the left edge is what says so.
                _rows.Add(new PatternRow { Kind = "header", Text = Loc.T("PatternEditor_Wheel"), OnWheel = true });
                _rows.Add(new PatternRow { Kind = "note", Text = Loc.T("PatternEditor_TheseKeepWorkingSimHub"), OnWheel = true });
                for (int i = 0; i < WheelBuiltinEffects.Length; i++)
                    _rows.Add(new PatternRow
                    {
                        Kind = "wheelEffect",
                        Slot = i,                 // index into the four sweeps, effect = i + 1
                        OnWheel = true,
                        Text = "   " + WheelBuiltinEffects[i],
                    });
                // The patterns that are stored in a slot, in slot order, still
                // inside the bracket: they are on the wheel in the literal sense
                // that they survive SimHub closing.
                for (int i = 0; i < WheelLedChannel.CustomSlotCount; i++)
                {
                    var inSlot = _patternLib.Patterns.FirstOrDefault(p => p != null && p.Slot == i && IsResident(p));
                    _rows.Add(new PatternRow
                    {
                        Kind = inSlot != null ? "library" : "emptySlot",
                        Pattern = inSlot,
                        Slot = i,
                        OnWheel = true,
                        EditableName = inSlot?.Name,
                        // The "lent" marker is gone: which slot we borrow is our
                        // bookkeeping, not something the user picked or needs to
                        // track, and naming it invited the question of what a loan
                        // is. The backup and restore still work exactly the same.
                        Text = "   " + Loc.F("PatternEditor_CustomSlot_Fmt", i + 1,
                                   inSlot != null ? inSlot.Name
                                   : _patternLib.ImportedFromWheel ? Loc.T("PatternEditor_Empty")
                                   : Loc.T("PatternEditor_NotReadYet"))
                             + (inSlot != null && inSlot.Id == _patternLib.CurrentId ? "   ●" : ""),
                    });
                }

                _rows.Add(new PatternRow { Kind = "header", Text = Loc.T("PatternEditor_Plugin") });
                _rows.Add(new PatternRow
                {
                    Kind = "note",
                    Text = Loc.T("PatternEditor_TheseNeedSimHubRunning"),
                });
                foreach (var p in _patternLib.Patterns)
                {
                    if (p == null || IsResident(p)) continue;    // already listed above
                    _rows.Add(new PatternRow
                    {
                        Kind = "library",
                        Pattern = p,
                        Slot = -1,
                        EditableName = p.Name,
                        Text = "   " + p.Name + (p.Id == _patternLib.CurrentId ? "   ●" : ""),
                    });
                }

                PatternList.Items.Clear();
                var bracket = new SolidColorBrush(Color.FromRgb(0x5E, 0x9C, 0xD8));
                foreach (var row in _rows)
                {
                    var item = new ListBoxItem { Content = row.Text, Tag = row, Padding = new Thickness(4, 2, 4, 2) };

                    // A continuous bar down the left of every wheel-resident row
                    // reads as one bracket around the group, which is the point:
                    // it shows at a glance which patterns survive SimHub closing.
                    if (row.OnWheel)
                    {
                        item.BorderThickness = new Thickness(3, 0, 0, 0);
                        item.BorderBrush = bracket;
                    }

                    if (row.Kind == "header")
                    {
                        // Not a destination: a header is a label, and letting it
                        // be selected would leave the editor showing nothing.
                        item.IsEnabled = false;
                        item.FontWeight = FontWeights.SemiBold;
                        item.Opacity = 0.9;
                    }
                    else if (row.Kind == "note")
                    {
                        item.IsEnabled = false;
                        item.FontSize = 10;
                        item.Opacity = 0.6;
                        item.FontStyle = FontStyles.Italic;
                    }
                    else if (row.Kind == "emptySlot")
                    {
                        // A slot with nothing in it is a destination, not a thing
                        // to look at, so it is shown but cannot be selected.
                        item.IsEnabled = false;
                        item.Opacity = 0.5;
                        item.FontStyle = FontStyles.Italic;
                    }
                    else if (row.Kind == "wheelEffect")
                    {
                        // Selectable (picking one shows it on the wheel) but dimmed,
                        // because unlike everything else here they cannot be edited.
                        item.Opacity = 0.75;
                    }
                    PatternList.Items.Add(item);
                }

                int idx = -1;
                if (keepId != null)
                    idx = _rows.FindIndex(r => r.Kind == "library" && r.Pattern?.Id == keepId);
                if (idx < 0) idx = _rows.FindIndex(r => r.Kind == "library");
                if (idx >= 0)
                {
                    PatternList.SelectedIndex = idx;
                    // The list is longer than its box, and a new pattern or a
                    // copy lands at the bottom. ScrollIntoView, not the item's
                    // BringIntoView: on a list that has not laid out yet (the
                    // editor's first open) the item has no container to bring
                    // anywhere, and ScrollIntoView waits for one. Only after an
                    // action in the open editor: the scroll carries up to the
                    // page, and a rebuild because the wheel changed pattern
                    // (the picker, a rim button, a car) must not move the page.
                    if (_scrollListToSelection && _patternEditorOpen)
                        PatternList.ScrollIntoView(PatternList.Items[idx]);
                }
                _scrollListToSelection = false;
            }
            finally { _patternUiLoading = false; }
            LoadSelectedPattern();
            AbsorbOwnLightSelectionChange();
        }

        /// <summary>Mark the wheel's current light selection as already seen.
        ///
        /// The tick behind FollowExternalLightSelection exists to follow a RIM
        /// BUTTON changing the pattern behind this tab's back, and following it
        /// reassigns _editing and rebuilds the list. This tab's own writes bump
        /// the very same counter: ReleaseBorrowedSlot alone does it. So without
        /// this, moving a pattern was immediately followed by the list jumping
        /// to whatever sits in the wheel's selected slot, and the selection was
        /// lost after every single click of Up, which made moving anything more
        /// than one place a matter of reselecting between clicks.
        ///
        /// Called once the list has been rebuilt, which is the point at which
        /// this tab is authoritative about what is showing. A rim press in the
        /// moment between our write and this call would be swallowed; the next
        /// press is caught as normal.</summary>
        private void AbsorbOwnLightSelectionChange()
        {
            if (_plugin != null) _seenLightSelectionGen = _plugin.LightSelectionGeneration;
        }

        /// <summary>The library pattern behind the selected row, or null when the
        /// selection is on a header or one of the wheel's own entries.</summary>
        private LightPattern SelectedLibraryPattern()
        {
            int i = PatternList?.SelectedIndex ?? -1;
            if (i < 0 || i >= _rows.Count) return null;
            return _rows[i].Kind == "library" ? _rows[i].Pattern : null;
        }

        /// <summary>Point the list and the editor at whatever the wheel is showing
        /// now, after something outside this tab changed it. Rebuilds rather than
        /// just moving the selection, because the row text carries the marker that
        /// says which pattern is current.</summary>
        private void SyncPatternListToCurrent()
        {
            if (PatternList == null || _patternStore == null || _plugin == null) return;
            // A look is in the editor: a rim button changing the pattern must
            // not pull the editor off it.
            if (_lookMode != null) return;

            // The pattern showing is either one of ours standing in the lent slot,
            // or whichever one lives in the slot the wheel has selected.
            LightPattern now = PatternShowingNow();

            // A firmware sweep is showing, which is not one of ours. Leave the
            // editor where it is rather than yanking it somewhere arbitrary.
            if (now == null) return;
            if (_editing != null && _editing.Id == now.Id) return;   // already there

            _editing = now;
            RefreshPatternList();
        }

        private PatternRow SelectedRow()
        {
            int i = PatternList?.SelectedIndex ?? -1;
            return (i >= 0 && i < _rows.Count) ? _rows[i] : null;
        }

        /// <summary>Slot names as the wheel reports them, refreshed when the tab
        /// opens. Null until read; a wheel that is not connected simply shows the
        /// plain CUSTOM numbering.</summary>
        private string[] _slotNames;

        private void RefreshSlotNames()
        {
            try
            {
                var names = new string[WheelLedChannel.CustomSlotCount];
                for (int i = 0; i < names.Length; i++) names[i] = _plugin?.ReadSlotName(i);
                _slotNames = names;
            }
            catch { /* a wheel we cannot ask just shows CUSTOM 1..5 */ }
        }

        private void LoadSelectedPattern()
        {
            // While the list holds looks, every reload of the editor reloads
            // the look, whatever asked for it.
            if (_lookMode != null) { LoadSelectedLook(); return; }
            var row = SelectedRow();
            _slotScratch = null;

            if (row != null && row.Kind == "wheelEffect")
            {
                // A firmware sweep. Its DIRECTION we know exactly, because the
                // effect number is the direction. Its colors we cannot read: they
                // are fixed in the wheel and there is no way to ask for them, so
                // the strip is shown blank rather than inventing a guess and
                // passing it off as what the wheel does.
                _slotScratch = new LightPattern
                {
                    Id = "builtin" + row.Slot,
                    Name = WheelBuiltinEffects[row.Slot],
                    DirectionWire = BuiltinEffectDirection(row.Slot),
                    RgbHex = new string('0', WheelLedChannel.LedCount * 6),
                    Origin = "builtin-effect",
                };
                _editing = _slotScratch;
                SetPatternStatus(Loc.F("PatternEditor_BuiltIntoWheelFills_Fmt",
                    Loc.T(Directions.FirstOrDefault(d => d.Wire == _editing.DirectionWire).Label).ToLowerInvariant()));
            }
            else
            {
                _editing = SelectedLibraryPattern();
                if (_editing != null)
                    SetPatternStatus(IsResident(_editing)
                        ? Loc.F("PatternEditor_LivingCUSTOMWheelSo_Fmt", (_editing.Slot + 1))
                        : Loc.T("PatternEditor_LivingPluginSaveSlot"));
            }

            _patternUiLoading = true;
            try
            {
                if (PatternNameBox != null) PatternNameBox.Text = _editing?.Name ?? string.Empty;
                // A checkbox does not clear itself when the selection changes,
                // so without this it would show the previous pattern's state and
                // the next tick would write the exemption onto the wrong one.
                // Stored as the exemption, shown as the positive. Absent in the
                // file means trimmed, which is what keeps every pattern already
                // on disk behaving as it did.
                if (PatternApplyTrimBox != null) PatternApplyTrimBox.IsChecked = _editing != null && !_editing.TrimExempt;
                if (PatternDirectionCombo != null)
                {
                    int d = _editing == null ? 0
                        : Array.FindIndex(Directions, x => x.Wire == _editing.DirectionWire);
                    PatternDirectionCombo.SelectedIndex = d < 0 ? 0 : d;
                }
            }
            finally { _patternUiLoading = false; }

            PaintLedCells();
            SelectLed(_selectedLed);
            ApplyEditorEnabledState();
            RefreshPatternUndoButtons();
            // The redline and pit limiter link pickers follow the pattern too.
            RefreshPatternLookLinks();
        }

        /// <summary>Grey the editing controls for anything that cannot be changed.
        /// Shown rather than hidden, so a built-in sweep still reveals which way
        /// it fills; it just cannot be edited.</summary>
        private void ApplyEditorEnabledState()
        {
            bool editable = _editing != null && !EditingIsReadOnly;

            if (PatternNameBox != null) PatternNameBox.IsEnabled = editable;
            if (PatternDirectionCombo != null) PatternDirectionCombo.IsEnabled = editable;
            if (PatternApplyTrimBox != null) PatternApplyTrimBox.IsEnabled = editable;
            if (PatternHexBox != null) PatternHexBox.IsEnabled = editable;
            if (PatternRSlider != null) PatternRSlider.IsEnabled = editable;
            if (PatternGSlider != null) PatternGSlider.IsEnabled = editable;
            if (PatternBSlider != null) PatternBSlider.IsEnabled = editable;
            if (PatternFillAllBtn != null) PatternFillAllBtn.IsEnabled = editable;
            if (PatternMirrorBtn != null) PatternMirrorBtn.IsEnabled = editable;
            // Reverse edits the colors like the rest. It was left live on a
            // sweep, where it wrote the sweep's blank stand-in to the wheel.
            if (PatternReverseBtn != null) PatternReverseBtn.IsEnabled = editable;
            if (PatternPalette != null) PatternPalette.IsEnabled = editable;
            if (PatternLedStrip != null) PatternLedStrip.IsEnabled = editable;
            if (PatternLedStrip != null) PatternLedStrip.Opacity = editable ? 1.0 : 0.45;

            // Deleting or resetting a firmware sweep means nothing either, and
            // `editable` already covers that: a sweep is a _slotScratch object
            // whose Origin is "builtin-effect", so EditingIsReadOnly catches it.
            // Copy is the exception (owner, 2026-12-06): a sweep cannot be
            // changed, so a copy of the user's own is the way to edit one
            // (OpenCopyOfSweep).
            //
            // These used to carry `&& _editingSlot < 0` as well, aimed at the
            // same sweeps. It never reached them, because a scratch object never
            // assigns Slot and so inherits the -1 default. All it actually did
            // was switch Delete and Reset off for the five patterns sitting in
            // the wheel's slots, which are exactly the ones a user is most
            // likely to have edited. Reverting one already works: ShowOnWheelNow
            // routes a slot resident to WriteOwnSlot, the same call Reset ends
            // on, so the plumbing was there the whole time behind a dead guard.
            if (PatternDeleteBtn != null) PatternDeleteBtn.IsEnabled = editable;
            if (PatternCopyBtn != null) PatternCopyBtn.IsEnabled = _editing != null;
            if (PatternResetBtn != null) PatternResetBtn.IsEnabled = editable;

            // Each direction only makes sense from one side of the bracket: a
            // pattern of ours can be saved ONTO the wheel, one of the wheel's
            // slots can be copied OFF it.
            var row = SelectedRow();
            bool isPattern = row != null && row.Kind == "library" && row.Pattern != null;
            // Up and Down are how a pattern moves on and off the wheel, so they
            // are only meaningful on a pattern.
            if (PatternUpBtn != null)   PatternUpBtn.IsEnabled = isPattern;
            if (PatternDownBtn != null) PatternDownBtn.IsEnabled = isPattern;
        }

        private void PaintLedCells()
        {
            if (_ledCells == null) return;
            byte[] rgb = _editing?.Rgb();
            for (int i = 0; i < _ledCells.Length; i++)
            {
                Color c = (rgb != null && rgb.Length >= (i + 1) * 3)
                    ? Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2])
                    : Colors.Black;
                _ledCells[i].Background = new SolidColorBrush(c);
                // Label in whichever of black/white stays readable on the color.
                if (_ledCells[i].Child is TextBlock t)
                    t.Foreground = (c.R * 0.299 + c.G * 0.587 + c.B * 0.114) > 140
                        ? Brushes.Black : Brushes.White;
            }
        }

        private void SelectLed(int index)
        {
            if (_ledCells == null || _ledCells.Length == 0) return;
            _selectedLed = Math.Max(0, Math.Min(_ledCells.Length - 1, index));
            for (int i = 0; i < _ledCells.Length; i++)
                _ledCells[i].BorderBrush = i == _selectedLed
                    ? new SolidColorBrush(Color.FromRgb(0xFF, 0xC0, 0x40))
                    : Brushes.Transparent;

            // The number is data, the word around it is not, so the label goes
            // through a format key rather than a concatenation.
            if (PatternSelectedLedText != null)
                PatternSelectedLedText.Text = Loc.F("Lightsync_PatternSelectedLed_Fmt", _selectedLed + 1);

            byte[] rgb = _editing?.Rgb();
            if (rgb == null || rgb.Length < (_selectedLed + 1) * 3) return;
            byte r = rgb[_selectedLed * 3], g = rgb[_selectedLed * 3 + 1], b = rgb[_selectedLed * 3 + 2];

            _patternUiLoading = true;
            try
            {
                if (PatternHexBox != null) PatternHexBox.Text = string.Format("{0:X2}{1:X2}{2:X2}", r, g, b);
                if (PatternRSlider != null) PatternRSlider.Value = r;
                if (PatternGSlider != null) PatternGSlider.Value = g;
                if (PatternBSlider != null) PatternBSlider.Value = b;
                UpdateColorReadouts(r, g, b);
            }
            finally { _patternUiLoading = false; }
        }

        /// <summary>Re-apply the LIGHTSYNC tab's one code-assigned label after a
        /// language change. Every other label on the tab is bound through
        /// {loc:T} and re-renders itself; only the selected-LED caption is
        /// written from code. Reads nothing but the selection already in hand:
        /// no store load, no fetch, nothing that could raise the event again.
        /// The guard mirrors SelectLed, so a panel whose strip has never been
        /// built keeps its binding and re-renders on its own. Writing the
        /// caption directly rather than calling SelectLed keeps the hex box and
        /// the three sliders untouched, which matters while someone is typing
        /// in them.</summary>
        private void RelabelLightsyncTab()
        {
            if (_ledCells == null || _ledCells.Length == 0) return;
            if (PatternSelectedLedText != null)
                PatternSelectedLedText.Text = Loc.F("Lightsync_PatternSelectedLed_Fmt", _selectedLed + 1);
            BuildEditKindCombo();
        }

        private void UpdateColorReadouts(byte r, byte g, byte b)
        {
            if (PatternRText != null) PatternRText.Text = r.ToString();
            if (PatternGText != null) PatternGText.Text = g.ToString();
            if (PatternBText != null) PatternBText.Text = b.ToString();
            if (PatternCurrentSwatch != null)
                PatternCurrentSwatch.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
        }

        /// <summary>Write one LED's color into the pattern being edited and save.
        /// Saving on every touch keeps the library and the screen in step; there
        /// is no separate commit for the user to forget.</summary>
        private void SetLed(int index, byte r, byte g, byte b, bool alsoMirror = false)
        {
            if (_editing == null) return;
            byte[] rgb = _editing.Rgb() ?? new byte[WheelLedChannel.LedCount * 3];
            if (rgb.Length < WheelLedChannel.LedCount * 3) Array.Resize(ref rgb, WheelLedChannel.LedCount * 3);
            if (index < 0 || index >= WheelLedChannel.LedCount) return;

            rgb[index * 3] = r; rgb[index * 3 + 1] = g; rgb[index * 3 + 2] = b;
            if (alsoMirror)
            {
                int j = WheelLedChannel.LedCount - 1 - index;
                rgb[j * 3] = r; rgb[j * 3 + 1] = g; rgb[j * 3 + 2] = b;
            }
            _editing.RgbHex = LightSlotBackupStore.ToHex(rgb);
            // A library pattern persists to our file; a wheel slot lives on the
            // wheel, so there is nothing of ours to save for it. A look is
            // saved where its colors are copied into it (CommitLookFrame),
            // and a slider drag should not save the file twice a tick.
            if (_editingSlot < 0 && _lookMode == null) _patternStore.Save(_patternLib);
            PaintLedCells();
            ShowOnWheelThrottled();
        }

        /// <summary>Put what is on screen onto the wheel, lit, so editing is done
        /// by looking at the rim rather than at a swatch.
        ///
        /// Throttled because every call is a full slot write (an effect select, a
        /// 64-byte color upload and a commit), and a held arrow key would
        /// otherwise fire dozens a second down a pipe the wheel also uses for
        /// force. A trailing timer makes sure the LAST value still lands, so the
        /// rim never ends up showing something the screen does not.
        ///
        /// While a color slider is being DRAGGED nothing is written at all: the
        /// screen follows the drag and the wheel gets the color once, when the
        /// mouse lets go (owner, 2026-11-29). A slot write is a save on the
        /// wheel, G HUB's own editor makes one only when Save is pressed, and a
        /// drag used to make four or five a second.</summary>
        private void ShowOnWheelThrottled()
        {
            if (_editing == null || _plugin == null) return;
            // A look is not a pattern the wheel can be put on: the edit goes
            // into the look and the Preview button plays it.
            if (_lookMode != null) { CommitLookFrame(); return; }
            if (RgbSliderDragInProgress()) { _wheelShowOwed = true; return; }
            // A wheel slot being edited directly is its own target; otherwise we
            // need a lent slot to show anything.
            // Automatic always resolves to a real slot, so there is always somewhere to show it.

            long now = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
            if (now - _lastWheelShowMs >= WheelShowMinMs)
            {
                _lastWheelShowMs = now;
                ShowOnWheelNow();
                return;
            }

            if (_wheelShowTimer == null)
            {
                _wheelShowTimer = new System.Windows.Threading.DispatcherTimer
                { Interval = TimeSpan.FromMilliseconds(WheelShowMinMs) };
                _wheelShowTimer.Tick += (s, e) =>
                {
                    _wheelShowTimer.Stop();
                    _lastWheelShowMs = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
                    ShowOnWheelNow();
                };
            }
            _wheelShowTimer.Stop();
            _wheelShowTimer.Start();
        }

        private const int WheelShowMinMs = 220;
        private long _lastWheelShowMs;
        private System.Windows.Threading.DispatcherTimer _wheelShowTimer;

        // A color the screen is showing that the wheel has not been sent yet,
        // because the slider that set it is still being dragged.
        private bool _wheelShowOwed;
        private bool _rgbDragHooked;

        /// <summary>Whether one of the three color sliders has the mouse, i.e. a
        /// thumb drag is under way. A click on the track or an arrow key is not
        /// a drag and writes straight away, as before.</summary>
        private bool RgbSliderDragInProgress()
        {
            HookRgbSliderDragEnd();
            if (Mouse.LeftButton != MouseButtonState.Pressed) return false;
            return PatternRSlider?.IsMouseCaptureWithin == true
                || PatternGSlider?.IsMouseCaptureWithin == true
                || PatternBSlider?.IsMouseCaptureWithin == true;
        }

        /// <summary>Listen, once, for the end of a drag on each color slider.
        /// Hooked here rather than in the XAML so the first drag arms it and the
        /// markup stays as it is.</summary>
        private void HookRgbSliderDragEnd()
        {
            if (_rgbDragHooked) return;
            _rgbDragHooked = true;
            foreach (var s in new[] { PatternRSlider, PatternGSlider, PatternBSlider })
            {
                if (s == null) continue;
                s.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,
                    new System.Windows.Controls.Primitives.DragCompletedEventHandler((o, e) => FlushOwedWheelShow()));
                // A drag that ends any other way (focus taken mid-drag) still
                // has to land, or the rim would keep the color from before it.
                s.LostMouseCapture += (o, e) => FlushOwedWheelShow();
            }
        }

        private void FlushOwedWheelShow()
        {
            _sliderUndoKey = null;      // the drag is over; the next one is its own undo step
            if (!_wheelShowOwed) return;
            _wheelShowOwed = false;
            _lastWheelShowMs = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
            ShowOnWheelNow();
        }

        /// <summary>Write the pattern and light the whole bar, WITHOUT sweeping.
        /// The static full bar is what you want while placing colors; the sweep
        /// is a separate, deliberate action.</summary>
        /// <param name="pattern">The pattern to show. Passed EXPLICITLY by the
        /// click handler rather than read from _editing, so what lands on the
        /// wheel is what was clicked. Reading shared editor state here meant any
        /// desync wrote a different pattern than the one selected, silently.
        /// Null falls back to whatever is being edited, for the color edits that
        /// genuinely mean "the thing in front of me".</param>
        private void ShowOnWheelNow(LightPattern pattern = null, bool sweep = false)
        {
            var target = pattern ?? _editing;
            if (target == null || _plugin == null) return;
            if (_lookMode != null) { CommitLookFrame(); return; }
            // A built-in sweep's stand-in holds no colors (they cannot be read),
            // and the wheel shows the sweep itself. Writing the stand-in put ten
            // black LEDs into a slot and left the wheel on it.
            if (target.Origin == "builtin-effect") return;

            // Showing a real pattern ends any flat color the trim sliders were
            // being judged against, so a later trim drag re-shows this rather
            // than jumping back to the test swatch. Its hint goes with it.
            if (_trimTestColor != null) { _trimTestColor = null; SetTrimStatus(null); }

            string msg;
            // Editing one of the wheel's OWN slots writes to THAT slot. Showing a
            // library pattern goes through the same call the cycle uses, so the
            // two cannot drift apart again: they already had, one lighting the
            // full bar and the other keeping a rev level that is 0 when parked.
            bool ok = _editingSlot >= 0
                ? _plugin.WriteOwnSlot(_editingSlot, target, out msg, sweep)
                : _plugin.ApplyLightPattern(target, out msg, userChose: false, sweep: sweep);

            if (!ok) SetPatternStatus(msg);
        }

        /// <summary>Color Trim's re-show: put the pattern back on the rim with
        /// the trim that was just set, so the sliders are judged by eye.
        /// Returns why it could not, or null when it did or when there is
        /// nothing of ours on the rim to re-show (a built-in sweep, the car's
        /// own colors, a slot not read yet).
        ///
        /// Its own route rather than ShowOnWheelNow, because the trim sits
        /// outside the Pattern Editor and works with the editor put away, with
        /// its list on looks, or after a library reload left it unbuilt. In
        /// those cases the pattern is the one on the rim NOW: one remembered
        /// from earlier would undo a pick made since.</summary>
        /// <param name="shown">The pattern re-shown, or null.</param>
        private string ShowTrimResultOnWheel(out LightPattern shown)
        {
            shown = _lookMode == null && _patternStore != null ? _editing : PatternShowingNow();
            if (shown == null || _plugin == null || shown.Origin == "builtin-effect") { shown = null; return null; }
            _trimTestColor = null;
            string msg;
            // The plugin's library, not the editor's: the editor may be unbuilt.
            bool resident = shown.OnWheel && _plugin.LightPatterns?.ImportedFromWheel == true;
            bool ok = resident
                ? _plugin.WriteOwnSlot(shown.Slot, shown, out msg, false)
                : _plugin.ApplyLightPattern(shown, out msg, userChose: false, sweep: false);
            return ok ? null : msg;
        }

        // ---------------- handlers ----------------

        /// <summary>Take whatever is stored in a slot into the library and make it
        /// the one showing. Returns the pattern's name, or null if the slot could
        /// not be read. Writes nothing to the wheel: the colors are already
        /// there, which is the entire point.</summary>
        private string AdoptSlotContentsAsPattern(int slot)
        {
            var onWheel = _plugin?.ReadSlot(slot);
            if (onWheel?.Rgb == null || onWheel.Rgb.Length < WheelLedChannel.LedCount * 3) return null;
            // Never programmed: there is no pattern in it to take in. The same
            // rule as AdoptWheelOrder, which skips such a slot.
            if (onWheel.Rgb.All(b => b == 0)) return null;

            // Match against each pattern's TRIMMED bytes, because that is what
            // we would have written, and with a tolerance, because this asks
            // "is this the same pattern" rather than "is this byte-identical".
            // Comparing raw would find nothing on a calibrated wheel, and
            // comparing exactly breaks the moment the trim moves by a fraction
            // of a count. Either way the library would acquire a duplicate.
            var existing = _patternLib.Patterns.FirstOrDefault(p =>
                LightPatternStore.SamePattern(
                    _plugin != null ? _plugin.ToWireBytes(p) : p.Rgb(), onWheel.Rgb)
                && p.DirectionWire == onWheel.DirectionWire);

            // Bytes that match nothing were authored by the user or by G HUB,
            // so they are already in the wheel's own space. Store them raw and
            // never un-trim them.
            if (existing == null)
                existing = LightPatternStore.Add(_patternLib, "CUSTOM " + (slot + 1) + " (yours)",
                                                 onWheel.DirectionWire, onWheel.Rgb, "wheel",
                                                 trimExempt: true);

            _patternLib.CurrentId = existing.Id;
            _patternStore.Save(_patternLib);
            _editing = existing;
            RefreshPatternList();
            return existing.Name;
        }

        private void PatternRgbSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_patternUiLoading || _editing == null) return;
            byte r = (byte)(PatternRSlider?.Value ?? 0);
            byte g = (byte)(PatternGSlider?.Value ?? 0);
            byte b = (byte)(PatternBSlider?.Value ?? 0);

            _patternUiLoading = true;
            try { if (PatternHexBox != null) PatternHexBox.Text = string.Format("{0:X2}{1:X2}{2:X2}", r, g, b); }
            finally { _patternUiLoading = false; }

            UpdateColorReadouts(r, g, b);
            NotePatternEdit(fromSlider: true);
            SetLed(_selectedLed, r, g, b);
        }

        /// <summary>Put a shipped pattern back the way it came. Only meaningful
        /// for built-ins, since only they have an original to return to.</summary>
        private void PatternReset_Click(object sender, RoutedEventArgs e)
        {
            if (_editing == null || _lookMode != null) return;
            var shipped = LightPatternStore.Builtins
                .FirstOrDefault(b => string.Equals(b.Name, _editing.Name, StringComparison.OrdinalIgnoreCase));
            if (shipped.Name == null)
            {
                SetPatternStatus(Loc.T("PatternEditor_OwnPatternSoThere"));
                return;
            }

            NotePatternEdit();
            _editing.DirectionWire = shipped.Direction;
            _editing.RgbHex = shipped.Hex;
            // Shipped patterns are sRGB intent, so going back to how it shipped
            // means going back through the trim too.
            _editing.TrimExempt = false;
            _patternStore.Save(_patternLib);
            LoadSelectedPattern();
            SetPatternStatus(Loc.F("PatternEditor_BackHowShipped_Fmt", shipped.Name));
            ShowOnWheelNow();
        }

        /// <summary>The name the WHEEL reports for a slot, or null when it has
        /// none (or could not be read).</summary>
        private string SlotRealName(int slot)
        {
            string name = (_slotNames != null && slot >= 0 && slot < _slotNames.Length)
                        ? _slotNames[slot] : null;
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }

        private string SlotDisplayName(int slot) => SlotRealName(slot) ?? "unnamed";

        /// <summary>A pattern of the user's own that fills the way one of the
        /// wheel's four sweeps does, selected in the list and loaded in the
        /// editor. A sweep is firmware and cannot be changed, so asking to
        /// edit one opens a copy instead (owner, 2026-12-06): Edit beside the
        /// picker, and Copy on a sweep's row.
        ///
        /// The wheel does not report a sweep's colors, so the copy starts on
        /// the plugin's own green, yellow and red ramp, the stand-in the dash
        /// already draws for a sweep (LightPatternStore.SweepCopyRgb), and the
        /// status line says so. A copy nobody has touched yet is opened again
        /// rather than made twice. Its origin keeps it out of the usage count
        /// until it is changed (CountUserEdits).</summary>
        /// <param name="sweep">0-based, effect number minus one.</param>
        private bool OpenCopyOfSweep(int sweep)
        {
            if (_patternLib == null || _patternStore == null || _lookMode != null) return false;
            if (sweep < 0 || sweep >= WheelBuiltinEffects.Length) return false;

            byte wire = BuiltinEffectDirection(sweep);
            byte[] rgb = LightPatternStore.SweepCopyRgb(wire);
            string sweepName = WheelBuiltinEffects[sweep];
            string name = Loc.F("PatternEditor_CopyName_Fmt", sweepName);

            // By what it is, not by its name: a second copy is saved as
            // "... (2)" once the first has the name, and the name follows the
            // language.
            var made = _patternLib.Patterns.FirstOrDefault(p => p != null
                    && p.DirectionWire == wire
                    && LightPatternStore.IsUntouchedSweepCopy(p));
            if (made == null)
            {
                made = LightPatternStore.Add(_patternLib, name, wire, rgb, LightPatternStore.SweepCopyOrigin);
                if (made == null) return false;
                _patternStore.Save(_patternLib);
            }
            _editing = made;
            _scrollListToSelection = true;
            RefreshPatternList();
            SetPatternStatus(Loc.F("PatternEditor_SweepCopied_Fmt", sweepName));
            return true;
        }

        /// <summary>Which of the four sweeps the editor is showing, 0-based,
        /// or -1 for anything else.</summary>
        private int EditingSweepIndex()
        {
            if (!EditingIsReadOnly || _editing?.Id == null || !_editing.Id.StartsWith("builtin", StringComparison.Ordinal))
                return -1;
            int i;
            return int.TryParse(_editing.Id.Substring("builtin".Length), out i)
                   && i >= 0 && i < WheelBuiltinEffects.Length ? i : -1;
        }

        private void PatternCopy_Click(object sender, RoutedEventArgs e)
        {
            if (_editing == null || _lookMode != null) return;
            if (EditingIsReadOnly) { OpenCopyOfSweep(EditingSweepIndex()); return; }
            // The copy inherits the exemption. One that silently reverted to
            // intent would look wrong the instant it was shown, which is the
            // whole bug this flag exists to fix.
            var made = LightPatternStore.Add(_patternLib, Loc.F("PatternEditor_CopyName_Fmt", _editing.Name),
                                             _editing.DirectionWire, _editing.Rgb(), "user",
                                             trimExempt: _editing.TrimExempt);
            _patternStore.Save(_patternLib);
            _editing = made;
            _scrollListToSelection = true;
            RefreshPatternList();
            SetPatternStatus(Loc.T("PatternEditor_CopiedEditOneFreely"));
        }

        private void PatternList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // _patternUiLoading is set while the list is being rebuilt, so this
            // only ever fires on a real click. Rebuilds must NOT write to the
            // wheel, or every edit would trigger a second write.
            if (_patternUiLoading || _lookMode != null) return;
            LoadSelectedPattern();
            ApplySelectionToWheel();
        }

        /// <summary>Clicking a pattern shows it on the wheel, because a picker
        /// that does not pick is just a list.
        ///
        /// The two kinds of row mean different things, so they do different
        /// things. A pattern of OURS has to be written into the lent slot to be
        /// seen at all. One of the wheel's OWN slots is already stored there, so
        /// it only needs selecting: rewriting it would be destructive for no
        /// reason, when all the user asked for was to look at it.</summary>
        private void ApplySelectionToWheel()
        {
            var row = SelectedRow();
            if (row == null || _plugin == null) return;

            // Without this the select is merely STAGED when the channel is closed
            // (parked, no game), and the click looks like it did nothing. Skipped
            // while the plugin is off, where the write it prepares for is refused
            // anyway and the open would be pure wheel traffic.
            if (_plugin.MasterMode != TrueforceMasterMode.Off)
                _plugin.EnsureLedChannelOpen();

            // Names both what was CLICKED and what the editor is holding. If they
            // ever disagree, the selection is not reaching the editor, and the log
            // says so outright instead of leaving it to be inferred from which
            // pattern landed on the wheel.
            SimHub.Logging.Current.Info(
                $"[TF4ALL] pattern clicked: '{row.Pattern?.Name}' (id {row.Pattern?.Id}); "
                + $"editor holds '{_editing?.Name}' (id {_editing?.Id})");

            if (row.Kind == "wheelEffect")
            {
                // A firmware sweep, which genuinely lives on the wheel, so give
                // back any slot on loan: a loan exists only to show patterns the
                // wheel does not hold, and this is not one of those.
                _plugin.ReleaseBorrowedSlot();
                // Selecting an effect changes WHICH pattern the strip would draw,
                // but parked the level is 0 and the strip is dark, so nothing
                // appears to happen. Sweep it once the selection has landed.
                _plugin.PickRevLightPattern(row.Slot + 1, previewAfter: true);
                SetPatternStatus(Loc.T("PatternEditor_ShowingOneWheelS"));
            }
            else if (row.Kind == "library" && row.Pattern != null)
            {
                if (IsResident(row.Pattern))
                {
                    // Already stored in a slot, so this is only a selection.
                    // Rewriting it would be destructive for no reason when all the
                    // user asked for was to look at it.
                    _plugin.ReleaseBorrowedSlot();
                    _plugin.PickRevLightPattern(WheelSlotFirstEffect + row.Pattern.Slot, previewAfter: true);
                    SetPatternStatus(Loc.F("PatternEditor_ShowingCUSTOMEditsHere_Fmt", (row.Pattern.Slot + 1)));
                }
                else
                {
                    // Lives only in the plugin, so it has to be put INTO a slot to
                    // be seen at all. The slot on loan holds it while it is up, and
                    // its own pattern comes back afterwards.
                    int target = _plugin.StageSlot();
                    if (target == TrueforcePlugin.NoStageSlot)
                    {
                        SetPatternStatus(TrueforcePlugin.NoStageSlotMessage);
                        return;
                    }
                    ShowOnWheelNow(row.Pattern, sweep: true);
                    SetPatternStatus(Loc.F("PatternEditor_ShowingThroughCUSTOMSlot_Fmt", row.Pattern.Name, (target + 1)));
                }
            }
        }

        /// <summary>Device effect number of CUSTOM 1. Effects 1-4 are the firmware
        /// sweeps and 5-9 are the five custom slots.</summary>
        private const int WheelSlotFirstEffect = 5;

        // ---------------- rename in place ----------------

        private bool _renaming;

        /// <summary>Double-click a row to rename it where it sits. Renaming is the
        /// commonest edit once a library grows, and making the user reach for a
        /// separate field to do it is friction for no reason.</summary>
        private void PatternList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var row = SelectedRow();
            if (row == null || _renaming) return;
            if (row.Kind != "library" || row.Pattern == null) return;

            int index = PatternList.SelectedIndex;
            var item = PatternList.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
            if (item == null) return;

            _renaming = true;
            var box = new TextBox
            {
                Text = row.EditableName ?? string.Empty,
                // The wheel's own name field is eight characters; the library has
                // no such limit, so only cap where the hardware does.
                // The wheel's own name field is eight characters, so a pattern
                // that lives in a slot is capped where the hardware caps it.
                MaxLength = IsResident(row.Pattern) ? WheelLedChannel.SlotNameMaxLength : 40,
                Margin = new Thickness(2, 0, 2, 0),
            };

            bool committed = false;
            Action<bool> finish = commit =>
            {
                if (committed) return;
                committed = true;
                _renaming = false;
                string typed = box.Text;
                item.Content = row.Text;          // put the label back either way
                if (commit) CommitInlineRename(row, typed);
            };

            box.KeyDown += (s, ev) =>
            {
                if (ev.Key == Key.Enter) { ev.Handled = true; finish(true); }
                else if (ev.Key == Key.Escape) { ev.Handled = true; finish(false); }
            };
            box.LostFocus += (s, ev) => finish(true);

            item.Content = box;
            box.Focus();
            box.SelectAll();
        }

        private void CommitInlineRename(PatternRow row, string typed)
        {
            string name = (typed ?? string.Empty).Trim();
            if (name.Length == 0 || string.Equals(name, row.EditableName, StringComparison.Ordinal)) return;

            if (row.Pattern == null) return;

            if (LightPatternStore.Rename(_patternLib, row.Pattern.Id, name))
            {
                _patternStore.Save(_patternLib);
                // A pattern that lives in a slot is named in BOTH places, or the
                // base's own menu would keep showing the old name for something
                // the plugin now calls something else.
                if (IsResident(row.Pattern))
                {
                    // What LANDED, not what was typed: Rename de-duplicates, so
                    // a colliding name picks up a "(2)" and the wheel should say
                    // the same thing the list does.
                    bool ok = _plugin.WriteSlotName(row.Pattern.Slot, row.Pattern.Name);
                    RefreshSlotNames();
                    SetPatternStatus(ok
                        ? Loc.T("PatternEditor_RenamedWheelToo")
                        : Loc.F("PatternEditor_RenamedHereButWheel_Fmt", (row.Pattern.Slot + 1)));
                }
                else SetPatternStatus(Loc.T("PatternEditor_Renamed"));
            }
            RefreshPatternList();
        }

        private void LedCell_Click(object sender, MouseButtonEventArgs e)
        {
            if ((sender as Border)?.Tag is int i) SelectLed(i);
        }

        private void Swatch_Click(object sender, MouseButtonEventArgs e)
        {
            string hex = (sender as Border)?.Tag as string;
            byte[] c = LightSlotBackupStore.FromHex(hex);
            if (c == null || c.Length < 3) return;
            NotePatternEdit();
            SetLed(_selectedLed, c[0], c[1], c[2]);
            SelectLed(_selectedLed);   // refresh the hex box
        }

        private void PatternHex_Committed(object sender, RoutedEventArgs e)
        {
            if (_patternUiLoading || _editing == null) return;
            string t = (PatternHexBox?.Text ?? string.Empty).Trim().TrimStart('#');
            byte[] c = LightSlotBackupStore.FromHex(t);
            if (c == null || c.Length < 3) { SelectLed(_selectedLed); return; }   // reject, restore
            NotePatternEdit();
            SetLed(_selectedLed, c[0], c[1], c[2]);
        }

        private void PatternHex_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) PatternHex_Committed(sender, null);
        }

        private void PatternFillAll_Click(object sender, RoutedEventArgs e)
        {
            byte[] c = LightSlotBackupStore.FromHex((PatternHexBox?.Text ?? "").Trim().TrimStart('#'));
            if (c == null || c.Length < 3 || _editing == null) return;
            NotePatternEdit();
            for (int i = 0; i < WheelLedChannel.LedCount; i++) SetLed(i, c[0], c[1], c[2]);
        }

        /// <summary>Copy the left half onto the right. The two mirrored fills drive
        /// the strip in pairs, so a pattern for them has to be symmetric or the
        /// halves disagree.</summary>
        /// <summary>Copy the selected LED's color onto the one opposite it, so
        /// LED 2 pairs with LED 9 and so on. Per LED rather than per half: a
        /// mirrored bar is usually built one pair at a time, and copying the whole
        /// left half over the right threw away work every time it was pressed.</summary>
        private void PatternMirror_Click(object sender, RoutedEventArgs e)
        {
            if (_editing == null) return;
            int n = WheelLedChannel.LedCount;
            if (_selectedLed < 0 || _selectedLed >= n)
            {
                SetPatternStatus(Loc.T("PatternEditor_ClickLEDFirstThen"));
                return;
            }
            byte[] rgb = _editing.Rgb();
            if (rgb == null || rgb.Length < n * 3) return;

            int i = _selectedLed, j = n - 1 - i;
            if (i == j)
            {
                SetPatternStatus(Loc.T("PatternEditor_LEDOwnOppositeSo"));
                return;
            }
            rgb[j * 3 + 0] = rgb[i * 3 + 0];
            rgb[j * 3 + 1] = rgb[i * 3 + 1];
            rgb[j * 3 + 2] = rgb[i * 3 + 2];

            NotePatternEdit();
            _editing.RgbHex = LightSlotBackupStore.ToHex(rgb);
            _patternStore.Save(_patternLib);
            PaintLedCells();
            ShowOnWheelThrottled();
            SetPatternStatus(Loc.F("PatternEditor_LEDCopiedLED_Fmt", (i + 1), (j + 1)));
        }

        /// <summary>Turn the whole strip back to front: LED 1 takes LED 10's
        /// color, LED 2 takes LED 9's, and so on. Useful when a ramp was built
        /// from the wrong end, which is easy to do given the fill direction is a
        /// separate setting.</summary>
        private void PatternReverse_Click(object sender, RoutedEventArgs e)
        {
            if (_editing == null || EditingIsReadOnly) return;
            int n = WheelLedChannel.LedCount;
            byte[] rgb = _editing.Rgb();
            if (rgb == null || rgb.Length < n * 3) return;

            for (int i = 0; i < n / 2; i++)
            {
                int j = n - 1 - i;
                for (int c = 0; c < 3; c++)
                {
                    byte t = rgb[i * 3 + c];
                    rgb[i * 3 + c] = rgb[j * 3 + c];
                    rgb[j * 3 + c] = t;
                }
            }

            NotePatternEdit();
            _editing.RgbHex = LightSlotBackupStore.ToHex(rgb);
            _patternStore.Save(_patternLib);
            PaintLedCells();
            // Follow the color the user was looking at to its new position,
            // rather than leaving the selection pointing at a different color.
            if (_selectedLed >= 0 && _selectedLed < n) SelectLed(n - 1 - _selectedLed);
            ShowOnWheelThrottled();
            SetPatternStatus(Loc.T("PatternEditor_StripReversed"));
        }

        private void PatternDirection_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_patternUiLoading || _editing == null || _lookMode != null) return;
            int i = PatternDirectionCombo?.SelectedIndex ?? -1;
            if (i < 0 || i >= Directions.Length) return;
            NotePatternEdit();
            _editing.DirectionWire = Directions[i].Wire;
            _patternStore.Save(_patternLib);
            // Which way it fills is exactly what a still bar cannot show, so this
            // is one of the few changes worth playing rather than just lighting.
            PreviewCurrentPattern();
        }

        private void PatternApplyTrim_Changed(object sender, RoutedEventArgs e)
        {
            if (_patternUiLoading || _editing == null || _lookMode != null) return;
            NotePatternEdit();
            _editing.TrimExempt = PatternApplyTrimBox?.IsChecked != true;
            // Saved unconditionally. This flag has no representation on the
            // wheel to fall back on, so it cannot rely on a later incidental
            // save the way a color edit in a live slot can.
            _patternStore.Save(_patternLib);
            SetPatternStatus(_editing.TrimExempt
                ? Loc.T("PatternEditor_ColorsNowGoWheel")
                : Loc.T("PatternEditor_ColorsNowGoThrough"));
            // Only the colors changed, not the fill, so light it rather than
            // running a sweep.
            ShowOnWheelNow();
        }

        private void PatternName_Committed(object sender, RoutedEventArgs e)
        {
            if (_patternUiLoading || _editing == null) return;
            if (_lookMode != null) { CommitLookName(); return; }
            string name = (PatternNameBox?.Text ?? string.Empty).Trim();
            if (name.Length == 0) { PatternNameBox.Text = _editing.Name; return; }

            // Rename the PATTERN first, always. This used to write the name
            // straight onto the wheel and return for anything sitting in a slot,
            // never touching the library, so the next list refresh put the old
            // name back and renaming a slot pattern looked like it did nothing.
            // The wheel is a second place the name has to land, not the only one.
            if (!LightPatternStore.Rename(_patternLib, _editing.Id, name))
            {
                // Rename declines only when nothing would change, so just put
                // the box back to the real name and say nothing.
                if (PatternNameBox != null) PatternNameBox.Text = _editing.Name;
                return;
            }
            _patternStore.Save(_patternLib);

            // Rename de-duplicates, so what landed may not be what was typed.
            // The wheel must be given what the library actually holds.
            string landed = _editing.Name;

            // A pattern living in a slot is named in BOTH places, or the base's
            // own menu keeps showing the old name for something the plugin now
            // calls something else. The wire carries only eight characters, so
            // say so rather than truncating silently.
            if (_editingSlot >= 0)
            {
                bool ok = _plugin.WriteSlotName(_editingSlot, landed);
                RefreshSlotNames();
                SetPatternStatus(ok
                    ? (landed.Length > WheelLedChannel.SlotNameMaxLength
                        ? Loc.F("PatternEditor_RenamedWheelSOwn_Fmt", landed.Substring(0, WheelLedChannel.SlotNameMaxLength), WheelLedChannel.SlotNameMaxLength)
                        : Loc.T("PatternEditor_RenamedWheelToo"))
                    : Loc.F("PatternEditor_RenamedHereButWheel_Fmt", (_editingSlot + 1)));
            }
            else SetPatternStatus(Loc.T("PatternEditor_Renamed"));

            RefreshPatternList();
        }

        private void PatternName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) PatternName_Committed(sender, null);
        }

        private void PatternMove_Click(object sender, RoutedEventArgs e)
        {
            if (_editing == null || _lookMode != null) return;
            int step = ((sender as FrameworkElement)?.Tag as string) == "-1" ? -1 : 1;
            int i = _patternLib.Patterns.FindIndex(p => p.Id == _editing.Id);
            if (i < 0) return;
            bool wasOnWheel = _editing.OnWheel;
            if (!LightPatternStore.Move(_patternLib, _editing.Id, i + step)) return;

            _patternStore.Save(_patternLib);

            // Position IS residency, so a move can put this pattern on the wheel
            // or take it off, and may shift someone else across the line too.
            // The loan was showing something from below the line, and the line
            // has just moved, so hand it back before pushing the new order down.
            _plugin.ReleaseBorrowedSlot();
            string msg;
            _plugin.SyncSlotsToWheel(out msg);

            _scrollListToSelection = true;
            RefreshPatternList();
            RefreshSlotNames();

            bool nowOnWheel = _editing.OnWheel;
            // The wheel's own patterns are not in the list yet, so the sync
            // above wrote nothing; the on-wheel lines below would not be true.
            if (!_patternLib.ImportedFromWheel && (nowOnWheel || wasOnWheel))
            {
                SetPatternStatus(msg);
                return;
            }
            SetPatternStatus(
                nowOnWheel && !wasOnWheel
                    ? Loc.F("PatternEditor_NowCUSTOMWheelSo_Fmt", _editing.Name, (_editing.Slot + 1))
              : !nowOnWheel && wasOnWheel
                    ? Loc.F("PatternEditor_HasComeOffWheel_Fmt", _editing.Name)
              : nowOnWheel
                    ? Loc.F("PatternEditor_MovedCUSTOM_Fmt", (_editing.Slot + 1), msg)
                    : Loc.T("PatternEditor_MovedOrderOrderBound"));
        }

        private void PatternNew_Click(object sender, RoutedEventArgs e)
        {
            if (_lookMode != null) return;
            var rgb = new byte[WheelLedChannel.LedCount * 3];
            for (int i = 0; i < WheelLedChannel.LedCount; i++) { rgb[i * 3] = 0x20; rgb[i * 3 + 1] = 0x20; rgb[i * 3 + 2] = 0x20; }
            var made = LightPatternStore.Add(_patternLib, "My pattern", 3, rgb, "user");
            _patternStore.Save(_patternLib);
            _editing = made;
            _scrollListToSelection = true;
            RefreshPatternList();
            SetPatternStatus(Loc.T("PatternEditor_ClickLEDThenColor"));
        }

        private void PatternDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_editing == null || _lookMode != null) return;
            var answer = TrueforceDialog.Show(Window.GetWindow(this), Loc.T("PatternEditor_DeletePattern"),
                Loc.F("PatternEditor_DeleteCannotUndone_Fmt", _editing.Name), DialogKind.Destructive);
            if (answer != true) return;

            // Deleting one that lives on the wheel shifts everything below it up,
            // so a different pattern lands in that slot. Without pushing the new
            // order down, the rim would keep showing the deleted pattern's
            // colors while the list named its replacement, until the next move
            // or restart. Same release-then-sync that PatternMove_Click does,
            // and for the same reason: position IS residency.
            bool wasOnWheel = _editing.OnWheel;
            string name = _editing.Name;

            // Still in its slot until the sync below writes the next one in,
            // and the sync keeps any slot pattern the list does not have.
            _plugin?.NotePatternDeleted(_editing);
            LightPatternStore.Remove(_patternLib, _editing.Id);
            _patternStore.Save(_patternLib);
            _editing = null;

            string syncMsg = null;
            if (wasOnWheel && _plugin != null)
            {
                _plugin.ReleaseBorrowedSlot();
                _plugin.SyncSlotsToWheel(out syncMsg);
                RefreshSlotNames();
            }

            RefreshPatternList();
            SetPatternStatus(!wasOnWheel ? Loc.F("PatternEditor_Gone_Fmt", name)
                // Nothing was written while the wheel's own patterns are not
                // in the list, so the wheel did not take the next one in.
                : !_patternLib.ImportedFromWheel ? Loc.F("PatternEditor_Gone_Fmt", name) + " " + syncMsg
                : Loc.F("PatternEditor_GoneWheelHasTaken_Fmt", name));
        }

        private void PatternPreview_Click(object sender, RoutedEventArgs e) => PreviewCurrentPattern();

        /// <summary>Put the pattern on the wheel and sweep it. Goes through the
        /// same borrow path as everything else, so the slot's original contents
        /// are backed up before the first write and can be given back.</summary>
        private void PreviewCurrentPattern()
        {
            if (_editing == null || _plugin == null) return;
            if (_lookMode != null)
            {
                // A look plays the way an event shows it, then the wheel goes
                // back to the pattern it was on.
                if (_evLook != null) SetPatternStatus(PreviewRefusalText(_plugin.PreviewEventLook(_evLook.Id)));
                return;
            }

            // A built-in sweep plays as itself: the wheel holds it, and the
            // editor's stand-in for it has no colors to send. Sending the
            // stand-in was how Play left the strip dark on a blank slot.
            int sweepIndex = EditingSweepIndex();
            if (EditingIsReadOnly)
            {
                if (sweepIndex < 0) return;
                _plugin.ReleaseBorrowedSlot();
                _plugin.PickRevLightPattern(sweepIndex + 1, previewAfter: true);
                SetPatternStatus(Loc.T("PatternEditor_ShowingOneWheelS"));
                return;
            }

            byte[] rgb = _editing.Rgb();
            if (rgb == null || rgb.Length < WheelLedChannel.LedCount * 3)
            {
                SetPatternStatus(Loc.T("PatternEditor_PatternSColorsUnreadable"));
                return;
            }

            int stage = _plugin.StageSlot();
            if (stage == TrueforcePlugin.NoStageSlot)
            {
                SetPatternStatus(TrueforcePlugin.NoStageSlotMessage);
                return;
            }

            string msg;
            bool ok = _plugin.BorrowSlot(new WheelLedChannel.WheelLedSlot
            {
                Slot = (byte)stage,
                DirectionWire = _editing.DirectionWire,
                Rgb = rgb,
            }, out msg,
               displayLevel: WheelLedChannel.LedCount,
               slotName: _editing.Name,
               rawColors: _editing.TrimExempt);

            if (ok)
            {
                _patternLib.CurrentId = _editing.Id;
                // Pressing Play is the user choosing this pattern, so it becomes
                // the one that comes back on cars with nothing of their own.
                _patternLib.StickyId = _editing.Id;
                _patternStore.Save(_patternLib);
                _plugin.TestRpmLeds();   // sweep, so the fill direction is visible
                SetPatternStatus(Loc.T("PatternEditor_PlayingWheel"));
            }
            else SetPatternStatus(msg);
        }

        private void SetPatternStatus(string text)
        {
            if (PatternStatusText != null) PatternStatusText.Text = text ?? string.Empty;
        }

        // Brightness and Color Trim sit outside the Pattern Editor, which is
        // off the page until Edit or New asks for it, so each says what
        // happened on a line of its own. Empty takes the line away.
        private void SetBrightnessStatus(string text) => SetOwnStatus(LedBrightnessStatusText, text);
        private void SetTrimStatus(string text) => SetOwnStatus(LedTrimStatusText, text);

        private static void SetOwnStatus(TextBlock line, string text)
        {
            if (line == null) return;
            line.Text = text ?? string.Empty;
            line.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
