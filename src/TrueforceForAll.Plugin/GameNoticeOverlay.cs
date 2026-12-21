// A small notice shown over the game itself, for things the player can only
// fix from SimHub while they are looking at the game (first use: a game SimHub
// is not reading, so the wheel has no force feedback; owner 2026-12-20: "the
// user would know there's no ffb but wouldn't know how to fix it unless they go
// to simhub").
//
// Rules it keeps:
// - It never takes focus on its own. A game that loses focus may pause, and the
//   plugin's own focus release would zero the wheel. WS_EX_NOACTIVATE lets its
//   buttons be clicked while the game stays the active window. The one
//   exception is the player choosing to type (Change name): typing needs the
//   keyboard, so only then does it take focus.
// - It is an ordinary topmost window beside the game, never anything inside
//   the game's process (anti-cheat).
// - It stays away from exclusive full screen, where a topmost window can knock
//   the game out of its display mode. Windows already tracks that state for its
//   own notifications (SHQueryUserNotificationState); borderless full screen,
//   the default for most current games, reads differently and gets the notice.
// - It goes away by itself after a while, and the caller closes it when what it
//   says stops being true.

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace TrueforceForAll.Plugin
{
    internal sealed class GameNoticeOverlay : Window
    {
        internal enum Answer { None, Primary, NotNow, NeverAsk }

        private static readonly Brush Bg      = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A));
        private static readonly Brush Edge    = new SolidColorBrush(Color.FromRgb(0xE5, 0xC0, 0x4A));
        private static readonly Brush TextFg  = new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0));
        private static readonly Brush MutedFg = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A));
        private static readonly Brush Gold    = new SolidColorBrush(Color.FromRgb(0xE5, 0xC0, 0x4A));
        private static readonly Brush LinkFg  = new SolidColorBrush(Color.FromRgb(0x6C, 0xB4, 0xEE));

        /// <summary>Where notices say where they went, for the SimHub log. Null
        /// off SimHub (the harnesses).</summary>
        internal static Action<string> Log;

        private readonly IntPtr _gameWindow;
        private readonly uint _gamePid;
        private readonly Action<Answer> _done;
        private readonly DispatcherTimer _autoHide;
        // Following the game: the window it was last placed over, that window's
        // monitor, and a once-a-second check while the notice is up.
        private DispatcherTimer _follow;
        private IntPtr _placedOver;
        private IntPtr _placedMonitor;
        private int _followTicks;
        private Answer _answer = Answer.None;
        private TextBlock _titleText, _bodyText, _noteText;
        private TextBox _nameBox;
        private UIElement _nameShown;
        private bool _editing;

        /// <summary>The name the player typed, or null when they never opened
        /// the name for editing (the suggested name stands).</summary>
        internal string EditedName => _editing ? _nameBox?.Text : null;

        /// <summary>Show the notice over <paramref name="gameWindow"/>. Returns
        /// null, showing nothing, when the game is in exclusive full screen.
        /// <paramref name="done"/> runs once on the UI thread when the notice
        /// closes, with what the player chose (None: it timed out or was closed
        /// from outside). <paramref name="name"/>, when given, is shown under the
        /// text with a "Change name" link that opens it for editing.</summary>
        internal static GameNoticeOverlay TryShow(IntPtr gameWindow, string title, string body, string note,
            string primaryLabel, string notNowLabel, string neverAskLabel, TimeSpan autoHide, Action<Answer> done,
            string name = null, string nameLabel = null, string changeNameLabel = null)
        {
            if (ExclusiveFullScreenRunning()) return null;
            var w = new GameNoticeOverlay(gameWindow, title, body, note, primaryLabel, notNowLabel, neverAskLabel,
                                          autoHide, done, name, nameLabel, changeNameLabel);
            w.Show();
            return w;
        }

        /// <summary>Builds the notice without showing it (the off-rig render
        /// harness draws exactly this).</summary>
        internal GameNoticeOverlay(IntPtr gameWindow, string title, string body, string note,
            string primaryLabel, string notNowLabel, string neverAskLabel, TimeSpan autoHide, Action<Answer> done,
            string name = null, string nameLabel = null, string changeNameLabel = null)
        {
            _gameWindow = gameWindow;
            if (gameWindow != IntPtr.Zero)
            {
                try { GetWindowThreadProcessId(gameWindow, out _gamePid); } catch { }
            }
            _done = done;

            Title = "Trueforce For All";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Focusable = false;
            SizeToContent = SizeToContent.Height;
            Width = 400;
            Background = Edge;
            // Off-screen until it knows its size; then placed over the game.
            Left = -32000;
            Top = -32000;

            var root = new StackPanel { Margin = new Thickness(14, 12, 14, 12) };
            root.Children.Add(new TextBlock
            {
                Text = "Trueforce For All",
                Foreground = MutedFg, FontSize = 11, Margin = new Thickness(0, 0, 0, 2),
            });
            _titleText = new TextBlock
            {
                Text = title, Foreground = Gold, FontSize = 14, FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
            };
            root.Children.Add(_titleText);
            if (!string.IsNullOrEmpty(body))
            {
                _bodyText = new TextBlock
                {
                    Text = body, Foreground = TextFg, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                };
                root.Children.Add(_bodyText);
            }
            if (!string.IsNullOrEmpty(note))
            {
                _noteText = new TextBlock
                {
                    Text = note, Foreground = MutedFg, FontSize = 11, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 0),
                };
                root.Children.Add(_noteText);
            }
            if (name != null)
                root.Children.Add(BuildNameRow(name, nameLabel, changeNameLabel));

            // A status notice (no answer wanted, as while SimHub switches games)
            // has no button row at all.
            bool asks = primaryLabel != null || notNowLabel != null;
            var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = false,
                                      Visibility = asks ? Visibility.Visible : Visibility.Collapsed };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var notNow = new Button { Content = notNowLabel, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0), Focusable = false };
            ModalButtonTheme.Secondary(notNow);
            notNow.Click += (s, e) => Finish(Answer.NotNow);
            var primary = new Button { Content = primaryLabel, Padding = new Thickness(12, 4, 12, 4), Focusable = false };
            ModalButtonTheme.Constructive(primary);
            primary.Click += (s, e) => Finish(Answer.Primary);
            buttons.Children.Add(notNow);
            buttons.Children.Add(primary);
            DockPanel.SetDock(buttons, Dock.Right);
            row.Children.Add(buttons);
            if (!string.IsNullOrEmpty(neverAskLabel))
            {
                var never = new Hyperlink(new Run(neverAskLabel)) { Foreground = LinkFg, Focusable = false };
                never.Click += (s, e) => Finish(Answer.NeverAsk);
                var neverText = new TextBlock(never)
                {
                    FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 10, 0), MaxWidth = 170,
                };
                DockPanel.SetDock(neverText, Dock.Left);
                row.Children.Add(neverText);
            }
            root.Children.Add(row);

            // A one-pixel gold frame: the window background shows through the margin.
            Content = new Border { Background = Bg, Margin = new Thickness(1), Child = root };

            _autoHide = new DispatcherTimer { Interval = autoHide };
            _autoHide.Tick += (s, e) => { _autoHide.Stop(); Close(); };

            SourceInitialized += OnSourceInitialized;
            ContentRendered += (s, e) =>
            {
                PlaceOverGame(_gameWindow, "placed");
                _autoHide.Start();
                // A game can show its first window somewhere else (a loading or
                // launcher window, another screen) and then its real one: the
                // notice follows the game's window in front, once a second, for
                // as long as it is up (rig, Assetto Corsa, 2026-12-21: one notice
                // shown 45 s after launch was never seen).
                _follow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _follow.Tick += (s2, e2) => FollowGame();
                _follow.Start();
            };
            Closed += (s, e) =>
            {
                _autoHide.Stop();
                _follow?.Stop();
                try { _done?.Invoke(_answer); } catch { }
            };
        }

        private void Finish(Answer a)
        {
            _answer = a;
            Close();
        }

        /// <summary>Turn a status notice into its closing line ("Force
        /// feedback is back") and take it away after
        /// <paramref name="closeAfter"/>. UI thread.</summary>
        internal void ShowDone(string title, TimeSpan closeAfter)
        {
            _titleText.Text = title;
            if (_bodyText != null) _bodyText.Visibility = Visibility.Collapsed;
            if (_noteText != null) _noteText.Visibility = Visibility.Collapsed;
            _autoHide.Stop();
            _autoHide.Interval = closeAfter;
            _autoHide.Start();
        }

        /// <summary>"Name in SimHub", the name, and a link that swaps the name
        /// for a pre-filled box.</summary>
        private UIElement BuildNameRow(string name, string nameLabel, string changeNameLabel)
        {
            var row = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (!string.IsNullOrEmpty(nameLabel))
                row.Children.Add(new TextBlock { Text = nameLabel, Foreground = MutedFg, FontSize = 11, Margin = new Thickness(0, 0, 0, 2) });

            var shown = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            shown.Inlines.Add(new Run(name) { Foreground = TextFg, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(changeNameLabel))
            {
                shown.Inlines.Add(new Run("   "));
                var change = new Hyperlink(new Run(changeNameLabel)) { Foreground = LinkFg, FontSize = 11, Focusable = false };
                change.Click += (s, e) => BeginEditName();
                shown.Inlines.Add(change);
            }
            _nameShown = shown;
            row.Children.Add(shown);

            _nameBox = new TextBox
            {
                Text = name, MaxLength = 80, FontSize = 13, Padding = new Thickness(6, 3, 6, 3),
                Foreground = TextFg, Background = new SolidColorBrush(Color.FromRgb(0x3D, 0x3D, 0x3D)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)),
                Visibility = Visibility.Collapsed,
            };
            _nameBox.KeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; Finish(Answer.Primary); }
                else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; Finish(Answer.NotNow); }
            };
            row.Children.Add(_nameBox);
            return row;
        }

        /// <summary>The player chose to type, so this is the one moment the
        /// notice takes focus: the game gives up the keyboard because the player
        /// asked it to, and the add that follows restarts the plugins anyway. It
        /// stops timing out too: someone typing is answering.</summary>
        internal void BeginEditName()
        {
            if (_editing || _nameBox == null) return;
            _editing = true;
            _autoHide.Stop();
            if (_nameShown != null) _nameShown.Visibility = Visibility.Collapsed;
            _nameBox.Visibility = Visibility.Visible;
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                    SetWindowLongValue(hwnd, GwlExStyle, GetWindowLongValue(hwnd, GwlExStyle) & ~WsExNoActivate);
            }
            catch { }
            Focusable = true;
            Activate();
            _nameBox.Focus();
            System.Windows.Input.Keyboard.Focus(_nameBox);
            _nameBox.SelectAll();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            long ex = GetWindowLongValue(hwnd, GwlExStyle);
            ex |= WsExNoActivate | WsExToolWindow | WsExTopmost;
            SetWindowLongValue(hwnd, GwlExStyle, ex);
        }

        /// <summary>Top centre of the monitor <paramref name="game"/> is on, in
        /// device pixels, so mixed-DPI setups land where the game actually is.
        /// With no monitor for it (the window has gone), the main monitor: the
        /// notice is never left parked off-screen. Logs where it went.</summary>
        private void PlaceOverGame(IntPtr game, string what)
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (!GetWindowRect(hwnd, out Rect32 me)) return;
                IntPtr mon = MonitorFromWindow(game != IntPtr.Zero ? game : hwnd, MonitorDefaultToNearest);
                var mi = new MonitorInfo { cbSize = Marshal.SizeOf(typeof(MonitorInfo)) };
                if (mon == IntPtr.Zero || !GetMonitorInfo(mon, ref mi))
                {
                    mon = MonitorFromPoint(new Point32(), MonitorDefaultToPrimary);
                    if (!GetMonitorInfo(mon, ref mi)) return;
                }
                int w = me.Right - me.Left, h = me.Bottom - me.Top;
                int areaW = mi.rcWork.Right - mi.rcWork.Left, areaH = mi.rcWork.Bottom - mi.rcWork.Top;
                int x = mi.rcWork.Left + Math.Max(0, (areaW - w) / 2);
                int y = mi.rcWork.Top + Math.Max(0, areaH / 20);
                SetWindowPos(hwnd, HwndTopmost, x, y, 0, 0, SwpNoSize | SwpNoActivate);
                _placedOver = game;
                _placedMonitor = mon;
                Rect32 g = default(Rect32);
                bool haveGame = game != IntPtr.Zero && GetWindowRect(game, out g);
                Log?.Invoke($"[TF4ALL] Notice {what} at ({x},{y}), {w}x{h}, on the screen at "
                    + $"({mi.rcMonitor.Left},{mi.rcMonitor.Top})-({mi.rcMonitor.Right},{mi.rcMonitor.Bottom}); "
                    + (haveGame ? $"the game's window is at ({g.Left},{g.Top})-({g.Right},{g.Bottom})." : "the game's window is gone."));
            }
            catch { }
        }

        /// <summary>Once a second while the notice is up: stay over the game's
        /// window in front, moving to its screen if that changed, and stay on
        /// top. The second check also logs what is on top at the notice's
        /// centre, which says whether the player could see it.</summary>
        private void FollowGame()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                IntPtr target = _placedOver;
                IntPtr front = GetForegroundWindow();
                if (front != IntPtr.Zero && front != hwnd && _gamePid != 0)
                {
                    GetWindowThreadProcessId(front, out uint pid);
                    if (pid == _gamePid) target = front;
                }
                if (target != IntPtr.Zero && IsWindow(target)
                    && MonitorFromWindow(target, MonitorDefaultToNearest) != _placedMonitor)
                    PlaceOverGame(target, "moved to the game's screen");
                else
                {
                    if (target != IntPtr.Zero && IsWindow(target)) _placedOver = target;
                    SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                }
                if (++_followTicks == 2) ReportWhatIsOnTop(hwnd, front);
            }
            catch { }
        }

        private void ReportWhatIsOnTop(IntPtr hwnd, IntPtr front)
        {
            if (Log == null || !GetWindowRect(hwnd, out Rect32 me)) return;
            var centre = new Point32 { X = (me.Left + me.Right) / 2, Y = (me.Top + me.Bottom) / 2 };
            IntPtr hit = GetAncestor(WindowFromPoint(centre), GaRoot);
            GetWindowThreadProcessId(front, out uint frontPid);
            string inFront = _gamePid != 0 && frontPid == _gamePid ? "the game is in front" : "the game is not in front";
            if (hit == hwnd)
            {
                Log($"[TF4ALL] Notice check: it is the window on top at its centre; {inFront}.");
                return;
            }
            GetWindowThreadProcessId(hit, out uint hitPid);
            string name;
            try { using (var p = System.Diagnostics.Process.GetProcessById((int)hitPid)) name = p.ProcessName; }
            catch { name = "pid " + hitPid; }
            var cls = new System.Text.StringBuilder(128);
            GetClassName(hit, cls, cls.Capacity);
            Log($"[TF4ALL] Notice check: covered at its centre by {name} [{cls}]; {inFront}.");
        }

        /// <summary>A Direct3D game in exclusive full screen is running.</summary>
        private static bool ExclusiveFullScreenRunning()
        {
            try { return SHQueryUserNotificationState(out int state) == 0 && state == QunsRunningD3DFullScreen; }
            catch { return false; }
        }

        // ---------- Win32 ----------

        private const int GwlExStyle = -20;
        private const long WsExNoActivate = 0x08000000L;
        private const long WsExToolWindow = 0x00000080L;
        private const long WsExTopmost = 0x00000008L;
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoActivate = 0x0010;
        private const uint MonitorDefaultToNearest = 2;
        private const uint MonitorDefaultToPrimary = 1;
        private const uint GaRoot = 2;
        private const int QunsRunningD3DFullScreen = 3;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect32 { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point32 { public int X, Y; }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point32 pt, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point32 pt);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int cbSize;
            public Rect32 rcMonitor;
            public Rect32 rcWork;
            public uint dwFlags;
        }

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out Rect32 rect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong32(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong32(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hwnd, int index, IntPtr value);

        // SimHub is 32-bit, where only the plain GetWindowLong exists; the Ptr
        // forms are for a 64-bit host.
        private static long GetWindowLongValue(IntPtr hwnd, int index)
            => IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, index).ToInt64() : GetWindowLong32(hwnd, index);

        private static void SetWindowLongValue(IntPtr hwnd, int index, long value)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hwnd, index, new IntPtr(value));
            else SetWindowLong32(hwnd, index, unchecked((int)value));
        }
    }
}
