// Simple mode on the Effects, Telemetry FFB and LIGHTSYNC & OLED tabs: one
// setting, shown as a switch at the top of each tab, that hides the fine
// tuning and leaves the controls most people change. On the Effects tab that
// is each effect's on/off, gain and frequency (waveforms, pulse rates,
// envelopes and the ducking coordinators hide). On the FFB tab it is each
// feature's on/off, the force-direction flips, and the sliders people
// measurably use (see below); Farming Simulator's Implement drag and Cornering
// weight checkboxes hide too, since nobody turns them off (owner, 2026-11-29).
// For the lights and the screen it is brightness, the on/off switches, the
// pattern, matching the car, and what the screen shows in which units (owner,
// 2026-11-29). The lights and screen blocks carry their tags with them when
// ApplyLightsyncTabVisibility moves them between that tab and the FFB tab.
// Settings, Presets and the other tabs
// are not affected (owner, 2026-11-07). It hides fields and nothing else: a
// hidden setting keeps its value and keeps applying, so switching modes never
// changes how the wheel feels. That is deliberate: tune in Advanced, switch
// back, and the tuning stays.
//
// What hides is marked in the XAML, not listed here: any element on these
// tabs with Tag="Advanced" collapses in Simple mode. Nothing else may set a
// tagged element's Visibility. A row that other code also shows and hides (the
// per-game panels, the Noise-only filter rows, the spike reduction method
// rows) sits INSIDE a tagged wrapper, so the two gates stay independent and
// neither undoes the other.
//
// On the FFB and LIGHTSYNC tabs Simple also folds each row's help paragraph
// into the row's tooltip (owner, 2026-11-29): the paragraphs were most of the
// FFB tab's height, and the lights read the same on either tab. LIGHTSYNC's
// editors, such as the pattern editor, keep theirs: those are instructions
// for the editor below, not help for the row above.
// Nothing is lost, the same words show on hover. Found by shape, not listed:
// an unnamed HelpText TextBlock with a bound Text (or an unnamed panel holding
// only one, for the paragraphs code shows and hides) right after a Grid,
// CheckBox or Button row, plus any such paragraph straight after it. Named
// lines in between (a clip warning, a status readout) are stepped over. A
// paragraph with
// no row above it (a section intro, a game note) stays, as does one built
// from inlines, which may hold a link a tooltip cannot click.
//
// Which rows Simple keeps on the FFB tab follows measured use (telemetry,
// 2026-11-29): a control stays if roughly one in seven of that game's users
// change it, and every group showed a clear gap between those and the rest.
//
// Global (Settings.SimpleMode), Portable in backup. Fresh installs start in
// Simple (TrueforcePlugin.Init); an existing install stays in Advanced until
// the user switches.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace TrueforceForAll.Plugin
{
    public partial class SettingsControl
    {
        private const string AdvancedTag = "Advanced";

        // Collected once: the tagged set is fixed at XAML load.
        private List<FrameworkElement> _advancedElements;
        // The mode last applied, so the RefreshFromPlugin timer only touches
        // the tree when the setting moved (a backup import, say).
        private bool? _simpleModeShown;
        // FFB-tab help paragraphs folded into tooltips in Simple. Collected
        // once, like the tagged set.
        private List<HelpFold> _helpFolds;

        private void ApplySimpleMode()
        {
            bool simple = _plugin?.Settings?.SimpleMode == true;
            if (_advancedElements == null)
            {
                _advancedElements = new List<FrameworkElement>();
                if (EffectsTab != null) CollectAdvanced(EffectsTab, _advancedElements);
                // The lights and screen blocks sit on exactly one of these two
                // at a time, so walking both finds them once wherever they are,
                // and the list keeps them after a later move.
                if (TelemetryFfbTab != null) CollectAdvanced(TelemetryFfbTab, _advancedElements);
                if (LightsyncTab != null) CollectAdvanced(LightsyncTab, _advancedElements);
            }
            var vis = simple ? Visibility.Collapsed : Visibility.Visible;
            foreach (var fe in _advancedElements) fe.Visibility = vis;

            if (_helpFolds == null)
            {
                _helpFolds = new List<HelpFold>();
                var helpStyle = TryFindResource("HelpText") as Style;
                if (TelemetryFfbTab != null && helpStyle != null)
                    CollectHelpFolds(TelemetryFfbTab, helpStyle, _helpFolds, null);
                if (LightsyncTab != null && helpStyle != null)
                    CollectHelpFolds(LightsyncTab, helpStyle, _helpFolds, LightsyncEditors());
            }
            foreach (var f in _helpFolds) f.Apply(simple);

            var prev = _suppressEvents;
            _suppressEvents = true;
            try
            {
                if (EffectsModeSimpleButton != null) EffectsModeSimpleButton.IsChecked = simple;
                if (EffectsModeAdvancedButton != null) EffectsModeAdvancedButton.IsChecked = !simple;
                if (FfbModeSimpleButton != null) FfbModeSimpleButton.IsChecked = simple;
                if (FfbModeAdvancedButton != null) FfbModeAdvancedButton.IsChecked = !simple;
                if (LightsyncModeSimpleButton != null) LightsyncModeSimpleButton.IsChecked = simple;
                if (LightsyncModeAdvancedButton != null) LightsyncModeAdvancedButton.IsChecked = !simple;
            }
            finally { _suppressEvents = prev; }
            _simpleModeShown = simple;
        }

        /// <summary>Re-applies only when the stored mode differs from what is
        /// on screen. Cheap enough for the refresh timer.</summary>
        private void SyncSimpleMode()
        {
            bool simple = _plugin?.Settings?.SimpleMode == true;
            if (_simpleModeShown != simple) ApplySimpleMode();
        }

        // Logical tree, not visual: a collapsed Expander's body has no visual
        // children until it is first opened, but its logical children exist
        // from load.
        private static void CollectAdvanced(DependencyObject node, List<FrameworkElement> into)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(node))
            {
                if (!(child is DependencyObject d)) continue;
                if (d is FrameworkElement fe && (fe.Tag as string) == AdvancedTag)
                {
                    into.Add(fe);
                    continue;   // its descendants go with it
                }
                CollectAdvanced(d, into);
            }
        }

        // ---- help paragraphs into tooltips (FFB and LIGHTSYNC tabs, Simple only) ----

        // The LIGHTSYNC tab's editors are its top-level expanders (the pattern
        // editor and the like), all but the one that holds the screen block.
        // Their paragraphs tell you how to use the editor below them, so none
        // of them folds. Color Trim is one too, and Advanced besides.
        private HashSet<DependencyObject> LightsyncEditors()
        {
            var editors = new HashSet<DependencyObject>();
            if ((LightsyncTab?.Content as ScrollViewer)?.Content is Panel root)
                foreach (UIElement c in root.Children)
                    if (c is Expander x && !ReferenceEquals(x, LightsyncScreenExpander)) editors.Add(x);
            return editors;
        }

        // skip: sections left out whole (null for none), with everything in them.
        private static void CollectHelpFolds(DependencyObject node, Style helpStyle, List<HelpFold> into,
                                             HashSet<DependencyObject> skip)
        {
            if (node is Panel panel)
            {
                FrameworkElement row = null;   // the last row a paragraph can belong to
                HelpFold open = null;          // the fold the previous sibling ended
                foreach (UIElement child in panel.Children)
                {
                    var fe = child as FrameworkElement;
                    if (fe == null || (skip != null && skip.Contains(fe))) { row = null; open = null; continue; }
                    // Hidden in Simple: step over it, so a paragraph after a
                    // hidden row still finds the visible row above that.
                    if ((fe.Tag as string) == AdvancedTag) continue;

                    var help = AsHelpParagraph(fe, helpStyle);
                    // A named line that is not a foldable paragraph (a clip
                    // warning, a status readout, a code-driven note) is see-
                    // through: the paragraph after it still belongs to the row.
                    if (help == null && fe is TextBlock && !string.IsNullOrEmpty(fe.Name)) continue;
                    if (help != null && open != null)
                    {
                        open.Add(fe, help);            // a second paragraph for the same row
                        continue;
                    }
                    if (help != null && row != null)
                    {
                        open = new HelpFold(row);
                        open.Add(fe, help);
                        into.Add(open);
                        row = null;
                        continue;
                    }
                    open = null;
                    row = (fe is Grid || fe is CheckBox || fe is Button) ? fe : null;
                    CollectHelpFolds(fe, helpStyle, into, skip);
                }
                return;
            }
            foreach (var child in LogicalTreeHelper.GetChildren(node))
            {
                if (!(child is DependencyObject d)) continue;
                if (d is FrameworkElement fe && (fe.Tag as string) == AdvancedTag) continue;
                if (skip != null && skip.Contains(d)) continue;
                CollectHelpFolds(d, helpStyle, into, skip);
            }
        }

        // The help TextBlock an element is, or wraps, else null. A bare
        // paragraph must be unnamed (a named one is code's to show and hide);
        // an unnamed one-child wrapper may hold a named one, which is how the
        // code-driven paragraphs opt in.
        private static TextBlock AsHelpParagraph(FrameworkElement fe, Style helpStyle)
        {
            if (!string.IsNullOrEmpty(fe.Name) || fe.Tag != null) return null;
            TextBlock tb = fe as TextBlock;
            if (tb == null && fe is Panel p && p.Children.Count == 1)
                tb = p.Children[0] as TextBlock;
            if (tb == null || tb.Style != helpStyle) return null;
            // Bound text only: inline content may carry a link.
            return BindingOperations.GetBindingBase(tb, TextBlock.TextProperty) != null ? tb : null;
        }

        /// <summary>One row and the paragraph(s) under it. Apply(true) hides
        /// the paragraphs, moves their bottom gap onto the row and adds their
        /// text to every tooltip in the row (or gives the row one); Apply(false)
        /// puts every value back exactly as XAML left it.</summary>
        private sealed class HelpFold
        {
            private readonly FrameworkElement _row;
            private readonly Thickness _rowMargin;
            private readonly List<FrameworkElement> _outers = new List<FrameworkElement>();
            private readonly List<TextBlock> _helps = new List<TextBlock>();
            private List<TipHolder> _holders;
            private bool? _shown;

            public HelpFold(FrameworkElement row) { _row = row; _rowMargin = row.Margin; }

            public void Add(FrameworkElement outer, TextBlock help) { _outers.Add(outer); _helps.Add(help); }

            public void Apply(bool simple)
            {
                if (_shown == simple) return;
                if (_holders == null) _holders = TipHolder.Collect(_row);
                foreach (var o in _outers) o.Visibility = simple ? Visibility.Collapsed : Visibility.Visible;

                var gap = _helps[_helps.Count - 1].Margin.Bottom;
                _row.Margin = simple
                    ? new Thickness(_rowMargin.Left, _rowMargin.Top, _rowMargin.Right, _rowMargin.Bottom + gap)
                    : _rowMargin;

                foreach (var h in _holders)
                {
                    if (simple) h.Join(_helps); else h.Restore();
                }
                _shown = simple;
            }
        }

        /// <summary>An element whose ToolTip a fold changes: the row itself
        /// always, plus anything inside it that carries its own tooltip.</summary>
        private sealed class TipHolder
        {
            private readonly FrameworkElement _el;
            private readonly BindingBase _origBinding;
            private readonly object _origValue;
            private readonly object _origDuration;

            private TipHolder(FrameworkElement el)
            {
                _el = el;
                _origBinding = BindingOperations.GetBindingBase(el, FrameworkElement.ToolTipProperty);
                _origValue = _origBinding == null ? el.ReadLocalValue(FrameworkElement.ToolTipProperty) : null;
                _origDuration = el.ReadLocalValue(ToolTipService.ShowDurationProperty);
            }

            // A tooltip that is already an element, not text, cannot be joined;
            // it is left alone, and the row's own tooltip still carries the help.
            private bool Joinable =>
                _origBinding != null || _origValue == DependencyProperty.UnsetValue || _origValue is string;

            public static List<TipHolder> Collect(FrameworkElement row)
            {
                var list = new List<TipHolder> { new TipHolder(row) };
                AddOwnTips(row, list);
                return list;
            }

            private static void AddOwnTips(DependencyObject node, List<TipHolder> into)
            {
                foreach (var child in LogicalTreeHelper.GetChildren(node))
                {
                    if (!(child is FrameworkElement fe)) continue;
                    if (fe.ReadLocalValue(FrameworkElement.ToolTipProperty) != DependencyProperty.UnsetValue)
                        into.Add(new TipHolder(fe));
                    AddOwnTips(fe, into);
                }
            }

            public void Join(List<TextBlock> helps)
            {
                if (!Joinable) return;
                var mb = new MultiBinding { Converter = HelpTipConverter.Instance };
                if (_origBinding != null) mb.Bindings.Add(_origBinding);
                else if (_origValue is string s) mb.Bindings.Add(new Binding { Source = s });
                foreach (var h in helps) mb.Bindings.Add(new Binding("Text") { Source = h });
                _el.SetBinding(FrameworkElement.ToolTipProperty, mb);
                // Help runs a sentence or two; the default 5 s closes mid-read.
                ToolTipService.SetShowDuration(_el, 30000);
            }

            public void Restore()
            {
                if (!Joinable) return;
                if (_origBinding != null) _el.SetBinding(FrameworkElement.ToolTipProperty, _origBinding);
                else if (_origValue == DependencyProperty.UnsetValue) _el.ClearValue(FrameworkElement.ToolTipProperty);
                else _el.SetValue(FrameworkElement.ToolTipProperty, _origValue);
                if (_origDuration == DependencyProperty.UnsetValue) _el.ClearValue(ToolTipService.ShowDurationProperty);
                else _el.SetValue(ToolTipService.ShowDurationProperty, _origDuration);
            }
        }

        /// <summary>Joins the original tooltip and the help text with a blank
        /// line, wrapped to a readable width. Every part is a live binding, so
        /// a language change re-runs this and the tooltip follows.</summary>
        private sealed class HelpTipConverter : IMultiValueConverter
        {
            public static readonly HelpTipConverter Instance = new HelpTipConverter();

            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            {
                var parts = new List<string>();
                if (values != null)
                    foreach (var v in values)
                        if (v is string s && s.Trim().Length > 0) parts.Add(s.Trim());
                if (parts.Count == 0) return null;
                return new TextBlock
                {
                    Text = string.Join(Environment.NewLine + Environment.NewLine, parts),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 420,
                };
            }

            public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
                => throw new NotSupportedException();
        }

        // Shared by all three tabs' switches; ApplySimpleMode then sets the
        // other pairs to match.
        private void EffectsMode_Checked(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || _plugin?.Settings == null) return;
            bool simple = sender == EffectsModeSimpleButton || sender == FfbModeSimpleButton
                       || sender == LightsyncModeSimpleButton;
            if (_plugin.Settings.SimpleMode == simple) return;
            _plugin.Settings.SimpleMode = simple;
            ApplySimpleMode();
            SchedulePersistDebounced();
        }

        /// <summary>For a link that lands on an Advanced section (a guide's
        /// Color Trim link): switch to Advanced, so the link reaches something.
        /// The switch at the top of the tab shows the change, and one click
        /// puts Simple back.</summary>
        private void ShowAdvancedMode()
        {
            if (_plugin?.Settings == null || !_plugin.Settings.SimpleMode) return;
            _plugin.Settings.SimpleMode = false;
            ApplySimpleMode();
            SchedulePersistDebounced();
        }
    }
}
