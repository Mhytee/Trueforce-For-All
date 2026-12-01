// FFB tab: Steering rotation. The wheel's own lock-to-lock range per game,
// with an optional per-car override, and (G923 only) the strength of the stop
// the plugin draws at its edge. The plugin side is TrueforcePlugin.SteeringRange.cs;
// this file only edits settings and shows what the wheel is at. Every write to
// the wheel happens there, debounced and only with the rim centered, so a
// slider drag here writes nothing to the hardware until it settles.

using System;
using System.Windows;
using System.Windows.Controls;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public partial class SettingsControl
    {
        private void RefreshSteeringRangeUi()
        {
            if (SteeringRangeExpander == null) return;
            if (_plugin == null || !_plugin.SteeringRangeSupported)
            {
                SteeringRangeExpander.Visibility = Visibility.Collapsed;
                return;
            }
            SteeringRangeExpander.Visibility = Visibility.Visible;

            bool prev = _suppressEvents;
            _suppressEvents = true;
            try
            {
                string game = _plugin.SteeringRangeGame;
                bool hasGame = !string.IsNullOrEmpty(game);
                int gameDeg = hasGame ? _plugin.GetSteeringRangeForGame(game) : 0;
                int carDeg = hasGame ? _plugin.GetSteeringRangeForActiveCar() : 0;
                bool on = gameDeg > 0;

                int max = _plugin.SteeringRangeMaxDeg;
                int min = _plugin.SteeringRangeMinDeg;
                if (SteeringRangeSlider != null)
                {
                    SteeringRangeSlider.Minimum = min;
                    SteeringRangeSlider.Maximum = max;
                    // Off for this game: show what the wheel is at, so ticking
                    // the box starts from where it already is.
                    int shown = carDeg > 0 ? carDeg : gameDeg > 0 ? gameDeg : _plugin.SteeringRangeCurrentDeg;
                    if (shown < min) shown = min; else if (shown > max) shown = max;
                    SteeringRangeSlider.Value = shown;
                    SteeringRangeSlider.IsEnabled = on;
                    if (SteeringRangeText != null)
                    {
                        SteeringRangeText.Text = shown.ToString();
                        SteeringRangeText.IsEnabled = on;
                    }
                }
                if (SteeringRangeCheck != null)
                {
                    SteeringRangeCheck.IsChecked = on;
                    SteeringRangeCheck.IsEnabled = hasGame;
                }
                if (SteeringRangeCarCheck != null)
                {
                    bool hasCar = _plugin.SteeringRangeHasCar;
                    SteeringRangeCarCheck.IsChecked = carDeg > 0;
                    SteeringRangeCarCheck.IsEnabled = on && hasCar;
                    // Greyed out, the tooltip says why (it shows while disabled).
                    SteeringRangeCarCheck.ToolTip = !hasCar ? Loc.T("SteeringRange_ThisCarOnly_NoCar_Tip")
                        : !on ? Loc.T("SteeringRange_ThisCarOnly_Off_Tip")
                        : Loc.T("SteeringRange_ThisCarOnly_Tip");
                }
                if (SteeringRangeStopPanel != null)
                    SteeringRangeStopPanel.Visibility = _plugin.SteeringRangeDrawsStop
                        ? Visibility.Visible : Visibility.Collapsed;
                if (SteeringRangeSyncHelp != null)
                    SteeringRangeSyncHelp.Visibility = _plugin.SteeringRangeFollowsWheelMenu
                        ? Visibility.Visible : Visibility.Collapsed;
                if (SteeringRangeStopSlider != null)
                {
                    SteeringRangeStopSlider.Value = _plugin.Settings?.SteeringRangeStopStrength ?? 1.0;
                    if (SteeringRangeStopText != null)
                        SteeringRangeStopText.Text = SteeringRangeStopSlider.Value.ToString("F2");
                }
                BuildSteeringRangePresets(min, max, on);
                SyncSteeringRangePresets();
                BuildSteeringRangeOtherCombo(min, max);
                if (SteeringRangeHeaderValue != null)
                {
                    int headerDeg = on ? (carDeg > 0 ? carDeg : gameDeg) : 0;
                    if (headerDeg > max) headerDeg = max;
                    SteeringRangeHeaderValue.Text = headerDeg > 0 ? headerDeg + DegSign : "";
                }
                _steeringRangeUiKey = SteeringRangeUiKey();
            }
            finally { _suppressEvents = prev; }
            UpdateSteeringRangeStatus();
            _gaugeMaxDeg = _gaugeRangeDeg = -1;   // redraw the ticks on the next pass
            UpdateSteeringRangeGauge();
        }

        private const string DegSign = "°";

        // ---- Quick picks ---------------------------------------------------------

        // 2700 is the RS50's full travel; like 1080, it shows only on a wheel
        // that turns that far.
        private static readonly int[] SteeringRangePresetDegs = { 270, 360, 540, 900, 1080, 2700 };
        private int _presetsBuiltForMax = -1;

        /// <summary>The one-press rotations that fit this wheel. Rebuilt only
        /// when the wheel's maximum changes; enabled with the slider.</summary>
        private void BuildSteeringRangePresets(int min, int max, bool enabled)
        {
            var host = SteeringRangePresets;
            if (host == null) return;
            if (_presetsBuiltForMax != max)
            {
                _presetsBuiltForMax = max;
                host.Children.Clear();
                var style = TryFindResource("SegmentButton") as Style;
                foreach (int d in SteeringRangePresetDegs)
                {
                    if (d < min || d > max) continue;
                    var b = new RadioButton
                    {
                        Content = d + DegSign,
                        Tag = d,
                        GroupName = "SteeringRangePreset",
                        Padding = new Thickness(10, 3, 10, 3),
                        Margin = new Thickness(0, 0, 6, 4),
                    };
                    if (style != null) b.Style = style;
                    b.Checked += SteeringRangePreset_Checked;
                    host.Children.Add(b);
                }
            }
            host.IsEnabled = enabled;
        }

        /// <summary>Show the pick matching the slider as selected, none when the
        /// slider sits between them.</summary>
        private void SyncSteeringRangePresets()
        {
            if (SteeringRangePresets == null || SteeringRangeSlider == null) return;
            int v = (int)Math.Round(SteeringRangeSlider.Value);
            bool prev = _suppressEvents;
            _suppressEvents = true;
            try
            {
                foreach (var child in SteeringRangePresets.Children)
                    if (child is RadioButton b && b.Tag is int d)
                        b.IsChecked = d == v;
            }
            finally { _suppressEvents = prev; }
        }

        private void SteeringRangePreset_Checked(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || SteeringRangeSlider == null) return;
            if (sender is RadioButton b && b.Tag is int d)
                SteeringRangeSlider.Value = d;   // ValueChanged saves it, the same as dragging
        }

        // ---- Live gauge ----------------------------------------------------------

        // Geometry, matching the Canvas in the XAML: center, ring radius, tick
        // lengths, and how far round the arc the wheel's full travel reaches
        // each side of straight up (screen degrees).
        private const double GaugeCx = 100, GaugeCy = 86, GaugeR = 62;
        private const double GaugeTickLong = 10, GaugeTickShort = 6, GaugeSweep = 110;
        private const int GaugeTickCount = 40;

        private int _gaugeMaxDeg = -1, _gaugeRangeDeg = -1;
        private double _gaugeMarkerAngle = double.NaN;
        private string _gaugeAngleText;
        private string _steeringRangeUiKey;

        /// <summary>From the meter tick (30 Hz, only while a meter is on
        /// screen). One visibility check when the section is shut.</summary>
        private void UpdateSteeringRangeGauge()
        {
            if (SteeringRangeGauge == null || _plugin == null || !SteeringRangeGauge.IsVisible) return;
            int max = _plugin.SteeringRangeMaxDeg;
            int range = _plugin.SteeringRangeCurrentDeg;
            if (max <= 0) return;
            if (max != _gaugeMaxDeg || range != _gaugeRangeDeg)
            {
                _gaugeMaxDeg = max;
                _gaugeRangeDeg = range;
                RebuildSteeringRangeTicks(max, range);
                if (SteeringRangeGaugeLabel != null) SteeringRangeGaugeLabel.Text = range + DegSign;
            }

            float rim = _plugin.SteeringRangeRimAngleDeg;
            string text = float.IsNaN(rim) ? "-" : ((int)Math.Round(rim)) + DegSign;
            if (text != _gaugeAngleText)
            {
                _gaugeAngleText = text;
                if (SteeringRangeAngleText != null) SteeringRangeAngleText.Text = text;
            }
            double screen = float.IsNaN(rim) ? 0 : rim / (max * 0.5) * GaugeSweep;
            if (screen > GaugeSweep + 4) screen = GaugeSweep + 4;
            else if (screen < -GaugeSweep - 4) screen = -GaugeSweep - 4;
            if (double.IsNaN(_gaugeMarkerAngle) || Math.Abs(screen - _gaugeMarkerAngle) >= 0.25)
            {
                _gaugeMarkerAngle = screen;
                if (SteeringRangeMarkerRotate != null) SteeringRangeMarkerRotate.Angle = screen;
            }
            if (SteeringRangeMarker != null)
                SteeringRangeMarker.Opacity = float.IsNaN(rim) ? 0.3 : 1.0;
        }

        /// <summary>The tick ring: the wheel's full travel, lit inside the range
        /// it is at now, with a longer tick exactly at each edge of that range
        /// (the regular ticks need not land on it).</summary>
        private void RebuildSteeringRangeTicks(int maxDeg, int rangeDeg)
        {
            if (SteeringRangeTicksIn == null || SteeringRangeTicksOut == null) return;
            var lit = new System.Windows.Media.StreamGeometry();
            var dim = new System.Windows.Media.StreamGeometry();
            double half = maxDeg * 0.5;
            using (var gl = lit.Open())
            using (var gd = dim.Open())
            {
                for (int i = 0; i <= GaugeTickCount; i++)
                {
                    double wheel = -half + maxDeg * i / (double)GaugeTickCount;
                    double len = i % 5 == 0 ? GaugeTickLong : GaugeTickShort;
                    bool inside = Math.Abs(wheel) <= rangeDeg * 0.5 + 0.01;
                    AddGaugeTick(inside ? gl : gd, wheel / half * GaugeSweep, GaugeR, GaugeR + len);
                }
                if (rangeDeg > 0 && rangeDeg < maxDeg)
                {
                    double edge = rangeDeg * 0.5 / half * GaugeSweep;
                    AddGaugeTick(gl, edge, GaugeR - 3, GaugeR + GaugeTickLong + 2);
                    AddGaugeTick(gl, -edge, GaugeR - 3, GaugeR + GaugeTickLong + 2);
                }
            }
            lit.Freeze();
            dim.Freeze();
            SteeringRangeTicksIn.Data = lit;
            SteeringRangeTicksOut.Data = dim;
        }

        private static void AddGaugeTick(System.Windows.Media.StreamGeometryContext g, double screenDeg, double r0, double r1)
        {
            double a = screenDeg * Math.PI / 180.0;
            double s = Math.Sin(a), c = Math.Cos(a);
            g.BeginFigure(new Point(GaugeCx + r0 * s, GaugeCy - r0 * c), false, false);
            g.LineTo(new Point(GaugeCx + r1 * s, GaugeCy - r1 * c), true, false);
        }

        // ---- Status tick (4 Hz) ----------------------------------------------------

        // The adopt count makes a rotation saved from the wheel's own menu
        // (G PRO, RS50) move the slider like a game change does.
        private string SteeringRangeUiKey() =>
            (_plugin?.SteeringRangeGame ?? "") + "|" + (_plugin?.ActiveCarId ?? "") + "|"
            + (_plugin?.SteeringRangeMaxDeg ?? 0) + "|" + (_plugin?.SteeringRangeAdoptCount ?? 0);

        /// <summary>While the section is open: follow a game or car change, and
        /// ask a HID++ wheel what range it is at (the plugin rate-limits that
        /// to every 3 s). Nothing at all while it is shut.</summary>
        private void SteeringRangeStatusTick()
        {
            if (_plugin == null || SteeringRangeExpander == null) return;
            if (_plugin.SteeringRangeSupported && SteeringRangeExpander.Visibility != Visibility.Visible)
            {
                // The wheel arrived after the panel was built.
                RefreshSteeringRangeUi();
                return;
            }
            if (!SteeringRangeExpander.IsVisible) return;
            if (SteeringRangeUiKey() != _steeringRangeUiKey) { RefreshSteeringRangeUi(); return; }
            if (SteeringRangeExpander.IsExpanded) _plugin.RequestSteeringRangeReadback();
        }

        private void UpdateSteeringRangeStatus()
        {
            if (SteeringRangeStatusText == null || _plugin == null) return;
            string game = _plugin.SteeringRangeGame;
            int onWheel = _plugin.SteeringRangeOnWheelDeg;
            int reports = _plugin.SteeringRangeWheelReportsDeg;
            int want = _plugin.SteeringRangeWantedForActiveGame();
            string text;
            if (string.IsNullOrEmpty(game))
                text = Loc.F("SteeringRange_Status_NoGame_Fmt", _plugin.SteeringRangeMaxDeg);
            else if (want <= 0)
                text = Loc.F("SteeringRange_Status_Off_Fmt", _plugin.SteeringRangeCurrentDeg);
            else if (onWheel != want)
                text = Loc.T("SteeringRange_Status_Waiting");
            else if (reports > 0 && reports != onWheel)
                text = Loc.F("SteeringRange_Status_Differs_Fmt", onWheel, reports);
            else if (_plugin.SteeringRangeGameUsesOtherGames(game))
                text = Loc.F("SteeringRange_Status_OtherGames_Fmt", onWheel);
            else
                text = Loc.F("SteeringRange_Status_Set_Fmt", onWheel);
            SteeringRangeStatusText.Text = text;
        }

        // ---- Other games -------------------------------------------------------

        /// <summary>"Leave the wheel as it is" plus the quick-pick rotations
        /// that fit the wheel and its full travel, with the stored value added
        /// if it is none of those. Rebuilt on every refresh (a handful of items)
        /// so the first item follows a language change.</summary>
        private void BuildSteeringRangeOtherCombo(int min, int max)
        {
            var combo = SteeringRangeOtherCombo;
            if (combo == null || _plugin == null) return;
            int stored = _plugin.GetSteeringRangeOtherGames();
            var values = new System.Collections.Generic.List<int>();
            foreach (int d in SteeringRangePresetDegs)
                if (d >= min && d <= max) values.Add(d);
            if (max > 0 && !values.Contains(max)) values.Add(max);
            if (stored > 0 && !values.Contains(stored)) values.Add(stored);
            values.Sort();

            combo.Items.Clear();
            combo.Items.Add(new ComboBoxItem { Content = Loc.T("SteeringRange_OtherGames_Leave"), Tag = 0 });
            foreach (int d in values)
                combo.Items.Add(new ComboBoxItem { Content = d + DegSign, Tag = d });
            foreach (var item in combo.Items)
                if (item is ComboBoxItem ci && ci.Tag is int t && t == stored) { combo.SelectedItem = ci; break; }
        }

        private void SteeringRangeOther_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressEvents || _plugin == null || SteeringRangeOtherCombo == null) return;
            if (SteeringRangeOtherCombo.SelectedItem is ComboBoxItem ci && ci.Tag is int d)
            {
                _plugin.SetSteeringRangeOtherGames(d);
                UpdateSteeringRangeStatus();
            }
        }

        private void OnSteeringRangeApplied()
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    // A rotation saved from the wheel's own menu moves the
                    // slider and the header; anything else is status and gauge.
                    if (SteeringRangeExpander != null && SteeringRangeExpander.IsVisible
                        && SteeringRangeUiKey() != _steeringRangeUiKey)
                    {
                        RefreshSteeringRangeUi();
                        return;
                    }
                    UpdateSteeringRangeStatus();
                    UpdateSteeringRangeGauge();
                }));
            }
            catch { }
        }

        private void SteeringRange_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || _plugin == null || SteeringRangeCheck == null) return;
            string game = _plugin.SteeringRangeGame;
            if (string.IsNullOrEmpty(game)) return;
            if (SteeringRangeCheck.IsChecked == true)
            {
                int deg = SteeringRangeSlider != null ? (int)Math.Round(SteeringRangeSlider.Value) : _plugin.SteeringRangeMaxDeg;
                _plugin.SetSteeringRangeForGame(game, deg);
            }
            else
            {
                // Off for the game. A car's own value is kept for when it is
                // switched back on. Nothing is put back: the game now gets the
                // "Other games" rotation, or the wheel stays as it is.
                _plugin.SetSteeringRangeForGame(game, 0);
            }
            RefreshSteeringRangeUi();
        }

        private void SteeringRange_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (SteeringRangeText != null && SteeringRangeSlider != null)
                SteeringRangeText.Text = ((int)Math.Round(SteeringRangeSlider.Value)).ToString();
            if (_suppressEvents || _plugin == null || SteeringRangeSlider == null) return;
            string game = _plugin.SteeringRangeGame;
            if (string.IsNullOrEmpty(game) || _plugin.GetSteeringRangeForGame(game) <= 0) return;
            int deg = (int)Math.Round(SteeringRangeSlider.Value);
            if (SteeringRangeCarCheck?.IsChecked == true) _plugin.SetSteeringRangeForActiveCar(deg);
            else _plugin.SetSteeringRangeForGame(game, deg);
            if (SteeringRangeHeaderValue != null) SteeringRangeHeaderValue.Text = deg + DegSign;
            SyncSteeringRangePresets();
            UpdateSteeringRangeStatus();
        }

        private void SteeringRangeCar_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || _plugin == null || SteeringRangeCarCheck == null) return;
            if (SteeringRangeCarCheck.IsChecked == true)
            {
                int deg = SteeringRangeSlider != null ? (int)Math.Round(SteeringRangeSlider.Value) : 0;
                if (deg > 0) _plugin.SetSteeringRangeForActiveCar(deg);
            }
            else _plugin.SetSteeringRangeForActiveCar(0);   // back to the game's value
            RefreshSteeringRangeUi();
        }

        private void SteeringRangeStop_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (SteeringRangeStopText != null && SteeringRangeStopSlider != null)
                SteeringRangeStopText.Text = SteeringRangeStopSlider.Value.ToString("F2");
            if (_suppressEvents || _plugin == null || _plugin.Settings == null || SteeringRangeStopSlider == null) return;
            _plugin.Settings.SteeringRangeStopStrength = (float)SteeringRangeStopSlider.Value;
            _plugin.PersistSettings();
        }
    }
}
