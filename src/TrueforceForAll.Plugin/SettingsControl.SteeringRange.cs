// FFB tab: Steering rotation. A control for the wheel's own lock-to-lock
// range (owner, 2026-12-01): the slider sets the wheel, and "Remember for this
// game" (ticked by default, owner 2026-12-04) or "Remember for this car" sets
// it again each time, the car's winning. A rotation changed outside the plugin
// is shown, with a one-click Remember button; it is never saved on its own. On
// a G923 a help line says the plugin draws the stop at the edge. The plugin
// side is TrueforcePlugin.SteeringRange.cs; every write to the wheel happens
// there, debounced, and a narrower rotation only once the rim is inside it,
// so a slider drag here writes nothing to the hardware until it settles.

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
                bool hasCar = _plugin.SteeringRangeHasCar;
                int gameDeg = hasGame ? _plugin.GetSteeringRangeForGame(game) : 0;
                int carDeg = hasCar ? _plugin.GetSteeringRangeForActiveCar() : 0;
                int remembered = carDeg > 0 ? carDeg : gameDeg;

                int max = _plugin.SteeringRangeMaxDeg;
                int min = _plugin.SteeringRangeMinDeg;
                if (SteeringRangeSlider != null)
                {
                    SteeringRangeSlider.Minimum = min;
                    SteeringRangeSlider.Maximum = max;
                    // The remembered rotation when there is one (the gauge shows
                    // the wheel); else a set still on its way; else what the
                    // wheel is at, so the slider follows a change made on it.
                    int ask = _plugin.SteeringRangeAskDeg;
                    int shown = remembered > 0 ? remembered : ask > 0 ? ask : _plugin.SteeringRangeCurrentDeg;
                    if (shown < min) shown = min; else if (shown > max) shown = max;
                    SteeringRangeSlider.Value = shown;
                    if (SteeringRangeText != null) SteeringRangeText.Text = shown.ToString();
                }
                // Greyed out, the tooltip says why (it shows while disabled).
                if (SteeringRangeGameCheck != null)
                {
                    // Ticked by default (owner, 2026-12-04): unticked only once
                    // the user unticks it for this game.
                    SteeringRangeGameCheck.IsChecked = hasGame && _plugin.SteeringRangeRemembersGame(game);
                    SteeringRangeGameCheck.IsEnabled = hasGame;
                    SteeringRangeGameCheck.ToolTip = hasGame ? Loc.T("SteeringRange_RememberGame_Tip")
                                                             : Loc.T("SteeringRange_RememberGame_NoGame_Tip");
                }
                if (SteeringRangeCarCheck != null)
                {
                    // Ticked is the car having an entry, which holds no number
                    // until there is a rotation to keep.
                    SteeringRangeCarCheck.IsChecked = hasCar && _plugin.SteeringRangeRemembersCar;
                    SteeringRangeCarCheck.IsEnabled = hasCar;
                    SteeringRangeCarCheck.ToolTip = hasCar ? Loc.T("SteeringRange_RememberCar_Tip")
                                                           : Loc.T("SteeringRange_RememberCar_NoCar_Tip");
                }
                if (SteeringRangeStopPanel != null)
                    SteeringRangeStopPanel.Visibility =
                        _plugin.SteeringRangeDrawsStop && _plugin.Settings?.SteeringRangeStopOff != true
                        ? Visibility.Visible : Visibility.Collapsed;
                BuildSteeringRangePresets(min, max);
                SyncSteeringRangePresets();
                if (SteeringRangeHeaderValue != null)
                {
                    // What the wheel is at, when anything has said. Never what
                    // is remembered here: until the write lands (or when it
                    // cannot) that is a number the wheel is not at.
                    int headerDeg = _plugin.SteeringRangeKnownDeg;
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
        /// when the wheel's maximum changes.</summary>
        private void BuildSteeringRangePresets(int min, int max)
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
                    // Click, not Checked: the pick already showing must still
                    // work, to send a remembered rotation again after the wheel
                    // was changed somewhere else.
                    b.Click += SteeringRangePreset_Click;
                    host.Children.Add(b);
                }
            }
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

        private void SteeringRangePreset_Click(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || SteeringRangeSlider == null) return;
            if (sender is RadioButton b && b.Tag is int d)
            {
                if ((int)Math.Round(SteeringRangeSlider.Value) != d)
                {
                    SteeringRangeSlider.Value = d;   // ValueChanged saves it, the same as dragging
                    return;
                }
                // Already showing it: set the wheel again. What is kept here
                // is left alone when there is something: the slider shows it
                // as THIS wheel takes it (a 1080 kept on a G PRO reads 900 on
                // a G923), and saving that back would shrink a number that
                // travels. With nothing kept yet, this is the first set.
                int kept = _plugin == null ? 0
                    : SteeringRangeCarCheck?.IsChecked == true ? _plugin.GetSteeringRangeForActiveCar()
                    : SteeringRangeGameCheck?.IsChecked == true ? _plugin.GetSteeringRangeForGame(_plugin.SteeringRangeGame)
                    : 0;
                if (kept > 0) { _plugin.SetSteeringRangeNow(d); UpdateSteeringRangeStatus(); }
                else SteeringRange_ValueChanged(SteeringRangeSlider, null);
            }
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

        // What the wheel is at is part of the key, so a change made on the
        // wheel or in G HUB moves the slider and the header like a game change
        // does.
        private string SteeringRangeUiKey() =>
            (_plugin?.SteeringRangeGame ?? "") + "|" + (_plugin?.SteeringRangeCarId ?? "") + "|"
            + (_plugin?.SteeringRangeMaxDeg ?? 0) + "|" + (_plugin?.SteeringRangeKnownDeg ?? 0);

        /// <summary>While the section is on screen (its header shows what the
        /// wheel is at, even collapsed): follow a game or car change, and ask a
        /// HID++ wheel what range it is at (the plugin rate-limits that to
        /// every 3 s, a read on a worker). Nothing at all off screen, and no
        /// read while the window is minimized.</summary>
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
            // The line follows a narrowing that waits for the rim, and the
            // button a write that lands; both only touch the controls when
            // their text changes.
            UpdateSteeringRangeStatus();
            // Minimized, the section still counts as visible, and nobody is
            // looking at the number a read would refresh.
            var win = Window.GetWindow(this);
            if (win == null || win.WindowState != WindowState.Minimized)
                _plugin.RequestSteeringRangeReadback();
        }

        /// <summary>The line under the section, and the Remember button: it
        /// keeps the angle the wheel is at, set on the wheel or in G HUB, in
        /// one click whenever that is not what is remembered here.</summary>
        private void UpdateSteeringRangeStatus()
        {
            if (SteeringRangeStatusText == null || _plugin == null) return;
            string game = _plugin.SteeringRangeGame;
            int remembered = _plugin.SteeringRangeRememberedHere;
            int known = _plugin.SteeringRangeKnownDeg;
            int offer = _plugin.SteeringRangeOfferDeg;
            int waiting = _plugin.SteeringRangeWaitingForRimDeg;
            // What the plugin is trying to put on the wheel: the remembered
            // rotation, else a one-time set still on its way.
            int aim = remembered > 0 ? remembered : _plugin.SteeringRangeAskDeg;
            string text;
            if (waiting > 0)
                text = _plugin.SteeringRangeWaitingBlind
                    ? Loc.F("SteeringRange_Status_WaitingBlind_Fmt", waiting)
                    : Loc.F("SteeringRange_Status_Waiting_Fmt", waiting);
            else if (aim > 0 && _plugin.SteeringRangeWriteFailing)
                text = Loc.F("SteeringRange_Status_Failed_Fmt", aim);
            // "Set" only once it is: while the write is on its way the line
            // is about to be true, but a wheel known to be somewhere else
            // (its own menu, an onboard profile that kept its own rotation) is
            // said to be there.
            else if (remembered > 0 && known > 0 && known != remembered && !_plugin.SteeringRangeWritePending)
                text = Loc.F("SteeringRange_Status_Outside_Fmt", known, remembered);
            else if (remembered > 0)
                text = Loc.F("SteeringRange_Status_Set_Fmt", remembered);
            else if (string.IsNullOrEmpty(game))
                text = Loc.F("SteeringRange_Status_NoGame_Fmt", _plugin.SteeringRangeMaxDeg);
            else if (known > 0)
                text = Loc.F("SteeringRange_Status_LeftAt_Fmt", known);
            else
                text = Loc.T("SteeringRange_Status_LeftAlone");
            if (SteeringRangeStatusText.Text != text) SteeringRangeStatusText.Text = text;

            UpdateSteeringRangeGameNote(game, known);

            if (SteeringRangeRememberWheelButton != null)
            {
                if (offer > 0)
                {
                    string label = Loc.F("SteeringRange_RememberWheel_Fmt", offer);
                    if (!Equals(SteeringRangeRememberWheelButton.Content, label)) SteeringRangeRememberWheelButton.Content = label;
                }
                var vis = offer > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (SteeringRangeRememberWheelButton.Visibility != vis) SteeringRangeRememberWheelButton.Visibility = vis;
            }
        }

        /// <summary>The game's own rotation, for a game that keeps one and
        /// scales its steering and soft lock by it: a warning where the
        /// plugin can read the game's number and it differs from the wheel's,
        /// else a reminder to set it to match while the plugin has a say in
        /// the wheel's rotation there. Nothing for a game with no setting of
        /// its own (Forza), or once the two are known to match.</summary>
        private void UpdateSteeringRangeGameNote(string game, int wheelDeg)
        {
            if (SteeringRangeGameNote == null || SteeringRangeGameMismatch == null) return;
            string note = "", mismatch = "";
            var source = _plugin.SteeringRangeGameSource;
            if (source != TrueforceForAll.Core.WheelRotationRange.GameRotationSource.None && wheelDeg > 0)
            {
                string name = SteeringRangeGameName(game);
                int told = _plugin.SteeringRangeGameSettingDeg;
                if (told > 0)
                {
                    if (told != wheelDeg) mismatch = Loc.F("SteeringRange_GameMismatch_Fmt", name, told, wheelDeg);
                }
                else if (_plugin.SteeringRangeSetByPluginHere)
                    note = source == TrueforceForAll.Core.WheelRotationRange.GameRotationSource.Calibration
                        ? Loc.F("SteeringRange_GameCalibrate_Fmt", name, wheelDeg)
                        : Loc.F("SteeringRange_GameSetting_Fmt", name, wheelDeg);
            }
            SetSteeringRangeLine(SteeringRangeGameNote, note);
            SetSteeringRangeLine(SteeringRangeGameMismatch, mismatch);
        }

        /// <summary>The game's name for those lines. Three names GameNames does
        /// not carry are added here, not there: its map also names a game's
        /// seeded preset (SeededPresetNameFor), so a name added there would
        /// seed a second preset beside an existing user's and point Reset
        /// effects at it.</summary>
        private static string SteeringRangeGameName(string game)
        {
            switch (game)
            {
                case "AssettoCorsaEVO": return "Assetto Corsa EVO";
                case "Automobilista2":  return "Automobilista 2";
                case "RFactor2":        return "rFactor 2";
                default:                return GameNames.Display(game);
            }
        }

        private static void SetSteeringRangeLine(TextBlock line, string text)
        {
            if (line.Text != text) line.Text = text;
            var vis = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (line.Visibility != vis) line.Visibility = vis;
        }

        private void SteeringRangeRememberWheel_Click(object sender, RoutedEventArgs e)
        {
            if (_plugin == null) return;
            _plugin.RememberSteeringRangeOnWheel();
            RefreshSteeringRangeUi();
        }

        private void OnSteeringRangeApplied()
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    // A change on the wheel moves the slider and the header;
                    // anything else is status and gauge.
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

        /// <summary>Remember for this game (ticked by default): ticking keeps
        /// the angle the wheel is at as the game's; unticking forgets it and
        /// makes the slider's sets there one-time, and the wheel stays as it is
        /// (nothing is put back). A car's own rotation is separate and stays.
        /// Ticking never keeps a number nobody chose: not the slider's resting
        /// place when the wheel's angle is unknown (its full travel, which
        /// would then be written to the wheel), and not the car's rotation
        /// while the slider is showing that.</summary>
        private void SteeringRangeGame_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || _plugin == null || SteeringRangeGameCheck == null) return;
            string game = _plugin.SteeringRangeGame;
            if (string.IsNullOrEmpty(game)) return;
            bool on = SteeringRangeGameCheck.IsChecked == true;
            int deg = on && _plugin.GetSteeringRangeForActiveCar() <= 0 ? _plugin.SteeringRangeAngleToKeep : 0;
            _plugin.SetSteeringRangeForGame(game, deg, remember: on);
            RefreshSteeringRangeUi();
        }

        /// <summary>Remember for this car: the same, for the car being driven.
        /// It needs no game entry, and wins over the game's. It starts from
        /// the game's rotation when the game has one, else the angle the wheel
        /// is at; with neither, the box is ticked with nothing kept yet, and
        /// the next slider move or Remember press fills it in.</summary>
        private void SteeringRangeCar_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents || _plugin == null || SteeringRangeCarCheck == null) return;
            bool on = SteeringRangeCarCheck.IsChecked == true;
            int deg = 0;
            if (on)
            {
                // The game's kept rotation as stored, not as "wanted": that
                // reads 0 while the plugin is Off for this game, and the car
                // would then take the wheel's angle in place of the game's.
                deg = _plugin.GetSteeringRangeForGame(_plugin.SteeringRangeGame);
                if (deg <= 0) deg = _plugin.SteeringRangeAngleToKeep;
            }
            _plugin.SetSteeringRangeForActiveCar(deg, remember: on);
            RefreshSteeringRangeUi();
        }

        /// <summary>The slider (and the quick picks, through it): set the wheel
        /// now, and update whichever rotation is remembered here, the car's
        /// when it has one, else the game's. The save waits for the drag to
        /// settle; the plugin reads the setting at once.</summary>
        private void SteeringRange_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (SteeringRangeText != null && SteeringRangeSlider != null)
                SteeringRangeText.Text = ((int)Math.Round(SteeringRangeSlider.Value)).ToString();
            if (_suppressEvents || _plugin == null || SteeringRangeSlider == null) return;
            int deg = (int)Math.Round(SteeringRangeSlider.Value);
            string game = _plugin.SteeringRangeGame;
            bool saved = false;
            if (SteeringRangeCarCheck?.IsChecked == true)
                saved = _plugin.SetSteeringRangeForActiveCar(deg, persist: false);
            else if (SteeringRangeGameCheck?.IsChecked == true && !string.IsNullOrEmpty(game))
                saved = _plugin.SetSteeringRangeForGame(game, deg, persist: false);
            if (saved) SchedulePersistDebounced();
            _plugin.SetSteeringRangeNow(deg);
            SyncSteeringRangePresets();
            UpdateSteeringRangeStatus();
        }
    }
}
