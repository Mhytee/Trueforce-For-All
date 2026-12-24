// A game driving the wheel that SimHub is not reading: offer to add it to
// SimHub as a custom game, or to switch SimHub to the game it already has.
//
// With SimHub reporting no running game there are no frames, the FFB provider
// reads that as a paused game and holds the game's force at zero, so in Normal
// the wheel goes limp (CarX Drift Racing Online report, 2026-12-20). Two causes,
// two cures:
//   - SimHub has no profile for the game. A custom game makes SimHub report it
//     running, and the capture path then carries its force as for any title.
//   - SimHub has one but is set to another game. SimHub only switches by
//     itself with automatic game detection on, which needs a SimHub license
//     (MainWindow.autodetectTimer_Tick: AutoSwitchGame && HasBaseLicense), so on
//     free SimHub this is every launch after the first, a custom game included.
//     Never automatic from here: that would hand out a feature SimHub sells, or
//     override a user who turned it off. One click is the same as picking the
//     game in SimHub's list.
// Watch: four times a second, in Normal with the capture running and no SimHub
// game, the program in front while the game drives the wheel: force that keeps
// changing, or an effect it loaded in its menu (UnknownGameWatch in Core), about
// two seconds in all. Offer: once per program per session, over the game itself
// (GameNoticeOverlay) or, when it cannot show there, as a SimHub dialog; on a
// wheel with a screen, "NO FFB" there until the player answers; and an amber
// line in the panel for as long as the game runs unread. Either cure ends in a
// game switch, which restarts this plugin like any game switch does.
//
// In Lightsync only the plugin captures nothing, so it cannot see the game's
// force, and the force is fine there anyway (the game drives the wheel itself).
// What SimHub on the wrong game costs there is the lights' data. So in that mode
// a game SimHub already has, in front for five seconds while SimHub is set to
// another, gets the switch offer, worded for the lights (owner 2026-12-21: the
// switch was never offered when the game SimHub sat on was in Lightsync). Never
// the add offer there: with no force there is no sign an unknown program is a
// game, and a custom game gives the lights no data. Off is left alone: the
// player told the plugin to stand aside for that game.
//
// Never touches the game's process beyond reading its program path with the
// least access Windows has (PROCESS_QUERY_LIMITED_INFORMATION, what Task Manager
// uses): no handle with memory rights, nothing inside the game.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        /// <summary>A program driving the wheel that SimHub is not reading.
        /// Immutable; replaced or cleared as a whole.</summary>
        internal sealed class UnknownGameOffer
        {
            public uint Pid;
            public string ProcessName;     // without ".exe", as SimHub matches it
            // Add: the guessed name. Switch: SimHub's own name for the game.
            public string SuggestedName;
            // Switch only: the SimHub game that already detects this program.
            public object SimHubGame;
            public bool IsSwitch => SimHubGame != null;
            // Offered in Lightsync only: the force is fine, the lights get no
            // data. Switch offers only; worded for the lights everywhere.
            public bool LightsOnly;
        }

        private volatile UnknownGameOffer _unknownGameOffer;
        private readonly UnknownGameWatch _unknownGameWatch = new UnknownGameWatch();
        private long _unknownGameCheckTicks;
        private long _unknownGameSamplesSeen = -1;
        private long _unknownGameEffectsSeen = -1;
        // The notice over the game, while it is up. UI thread only.
        private GameNoticeOverlay _unknownGameOverlay;
        // The player has answered this offer (any button, either surface) or
        // said never for this game: the wheel's screen stops asking.
        private volatile bool _unknownGameOledDone;
        // SimHub's selected game (data.GameName), running or not.
        private volatile string _simHubSelectedGame;
        // Foreground pid -> process name, so a sample only walks the process
        // table when the window in front changes.
        private uint _unknownFrontPid;
        private string _unknownFrontName;
        // A program with nothing to offer (SimHub is already set to it, or its
        // list could not be read): never offered this session.
        private volatile uint _unknownRuledOutPid;
        private volatile bool _unknownGameResolving;
        // A switch asked of SimHub and not yet happened: the watch stands down.
        private volatile bool _simHubSwitchPending;
        private volatile bool _unknownGameDialogShowing;
        // Programs whose offer already popped this session. UI thread only.
        private readonly HashSet<string> _unknownGamePopped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;

        // The Lightsync-only watch: the program in front and since when, and
        // the programs already looked up and found not to be one of SimHub's
        // games (DataUpdate thread and the lookup's thread pool thread).
        private uint _lightsFrontPid;
        private long _lightsFrontSince;
        private readonly HashSet<uint> _lightsRuledOut = new HashSet<uint>();
        private const int LightsFrontSeconds = 5;

        // Where the notices report where they went (GameNoticeOverlay.Log).
        private static void NoticeLog(string line) => SimHub.Logging.Current.Info(line);

        // ---------- while SimHub switches games ----------
        // A switch ends this instance and starts a new one, so what spans it is
        // static: the plugin's assembly stays loaded across SimHub's restart.
        private static int s_instanceCount;
        private readonly int _instanceId = Interlocked.Increment(ref s_instanceCount);
        // When the player last asked SimHub to switch (Stopwatch ticks; 0 none),
        // and the instance that asked: only one SimHub started after it can
        // say the switch is done.
        private static long s_switchAskedTicks;
        private static int s_switchAskedBy;
        private static volatile string s_switchName;
        // 1 while the "switching" notice waits for force feedback to come back.
        private static int s_switchWatchOpen;
        // The notice itself. UI thread only.
        private static GameNoticeOverlay s_switchingNotice;
        // This instance's first tick with everything back, held a moment.
        private long _switchReadySince;
        // Set while Init's startup re-attach has yet to run or be skipped.
        private volatile bool _startupReattachPending;
        private const int SwitchNoticeCapSeconds = 30;
        private const int SwitchReattachSkipSeconds = 60;

        // ---------- the watch (DataUpdate thread) ----------

        private void UpdateUnknownGameWatch()
        {
            if (_shuttingDown || Settings == null) return;
            // 4 Hz: with UnknownGameWatch's eight samples, about two seconds from
            // the game first touching the wheel to the offer (owner 2026-12-20:
            // the 5 s+ at 1 Hz felt slow). Each sample is a foreground-window
            // call and a few counter reads; the process name is cached per pid.
            long now = Stopwatch.GetTimestamp();
            if (_unknownGameCheckTicks != 0 && now - _unknownGameCheckTicks < Stopwatch.Frequency / 4) return;
            _unknownGameCheckTicks = now;

            UpdateSwitchingNotice(now);

            // SimHub reads a game, or an arcade cabinet stands in for one, or the
            // Forza listener hears one (a Forza-format bridge: its program is
            // never in SimHub's list, and its stretches with no vehicle stop
            // SimHub's game, so the offer would point at the wrong fix):
            // nothing to offer.
            // Off, not "not Normal": Settings.PluginEnabled is true in Normal
            // only, so testing it here returned before the Lightsync only branch
            // below and that mode's switch offer could never show (2026-12-24
            // audit).
            bool forzaHeard = ForzaListenerHearsPackets;
            if (IsGameRunning || ActiveGameIsArcade || forzaHeard || MasterMode == TrueforceMasterMode.Off)
            {
                ClearUnknownGame(IsGameRunning ? "SimHub now reads a game"
                    : forzaHeard ? "the Forza listener hears a game" : null);
                return;
            }

            // Held until the game closes or SimHub starts reading it, not until
            // it leaves the front: the player alt-tabs to SimHub to act on it.
            var offer = _unknownGameOffer;
            if (offer != null)
            {
                if (!ProcessStillRunning(offer.Pid)) ClearUnknownGame("the game closed");
                // Worded for one mode: a change of mode takes it down, and the
                // watch for the new mode starts over.
                else if (offer.LightsOnly != (MasterMode == TrueforceMasterMode.LightsyncOnly))
                    ClearUnknownGame("the plugin's mode for SimHub's game changed");
                return;
            }
            // A switch the player asked for and still settling: during SimHub's
            // restart the game drives the wheel unread for a few seconds, which
            // is not a reason to offer again.
            if (_unknownGameResolving || _simHubSwitchPending || Volatile.Read(ref s_switchWatchOpen) != 0) return;

            if (MasterMode == TrueforceMasterMode.LightsyncOnly)
            {
                _unknownGameWatch.Reset();
                _unknownGameSamplesSeen = -1;
                _unknownGameEffectsSeen = -1;
                // Only with a wheel to light: Normal's offer needs the game's
                // force on the capture, and this one has no such proof, so
                // without the wheel it would offer over any game played on a
                // gamepad while SimHub sits on another.
                if (WheelStatusOk) UpdateLightsSwitchWatch(now);
                else _lightsFrontPid = 0;
                return;
            }
            _lightsFrontPid = 0;

            // Building a candidate needs the capture's view of the game's force,
            // which exists only in Normal with the tap up, and no bench run of
            // ours writing force of its own.
            var tap = _ffbTap;
            if (MasterMode != TrueforceMasterMode.Normal || tap == null || !tap.IsRunning
                || _fxTestMode != 0 || _autoTuner != null || _dampCal != null)
            {
                _unknownGameWatch.Reset();
                _unknownGameSamplesSeen = -1;
                _unknownGameEffectsSeen = -1;
                return;
            }

            // Advance only: a recreated tap restarts its counters at zero, and
            // that must re-baseline rather than read as force.
            long samples = tap.FfbSamplesCaptured;
            bool captured = _unknownGameSamplesSeen >= 0 && samples > _unknownGameSamplesSeen;
            _unknownGameSamplesSeen = samples;
            short? latest = captured ? tap.TryGetFreshFfbTarget(1500) : null;

            // The game's effects: HID++ downloads (G PRO, RS50), and the classic
            // protocol's spring and damper/friction updates (G923). A game in its
            // menu often loads a centering spring and sends nothing else.
            long effects = (tap.HidppEffects?.ParametricDownloads ?? 0)
                         + tap.SpringUpdatesCaptured + tap.ClassicConditionUpdatesCaptured;
            bool effectActivity = _unknownGameEffectsSeen >= 0 && effects > _unknownGameEffectsSeen;
            _unknownGameEffectsSeen = effects;
            bool effectPlaying = tap.AnyHidppParametricPlaying || tap.AnyClassicSpringPlaying;

            uint pid = FrontProgram(out string processName);
            if (pid != 0 && pid == _unknownRuledOutPid) return;
            if (!_unknownGameWatch.Observe(pid, captured, latest, effectActivity, effectPlaying)) return;

            // A candidate. The window title is read now, while the game is still
            // the one in front; the rest touches SimHub's list and the disk and
            // runs off this thread.
            string title = WindowTitle(GetForegroundWindow());
            _unknownGameResolving = true;
            ThreadPool.QueueUserWorkItem(_ => ResolveUnknownGame(pid, processName, title));
        }

        /// <summary>Lightsync only: a program in front for
        /// <see cref="LightsFrontSeconds"/> is looked up in SimHub's list once;
        /// one of SimHub's games gets the switch offer, anything else is set
        /// aside quietly for this session.</summary>
        private void UpdateLightsSwitchWatch(long now)
        {
            uint pid = FrontProgram(out string processName);
            bool ruledOut;
            lock (_lightsRuledOut) ruledOut = _lightsRuledOut.Contains(pid);
            if (pid == 0 || ruledOut) { _lightsFrontPid = 0; return; }
            if (pid != _lightsFrontPid) { _lightsFrontPid = pid; _lightsFrontSince = now; return; }
            if (now - _lightsFrontSince < Stopwatch.Frequency * LightsFrontSeconds) return;
            _lightsFrontPid = 0;
            _unknownGameResolving = true;
            ThreadPool.QueueUserWorkItem(_ => ResolveUnknownGame(pid, processName, null, lightsOnly: true));
        }

        private void RuleOutForLights(uint pid)
        {
            lock (_lightsRuledOut)
            {
                if (_lightsRuledOut.Count > 256) _lightsRuledOut.Clear();
                _lightsRuledOut.Add(pid);
            }
        }

        private void ClearUnknownGame(string why)
        {
            var offer = _unknownGameOffer;
            if (offer == null && _unknownGameWatch.Pid == 0) return;
            _unknownGameOffer = null;
            _unknownGameOledDone = false;
            _unknownGameWatch.Reset();
            _unknownGameSamplesSeen = -1;
            _unknownGameEffectsSeen = -1;
            if (offer != null) CloseUnknownGameNotice();
            if (offer != null && why != null)
                SimHub.Logging.Current.Info($"[TF4ALL] No longer offering to set SimHub up for {offer.ProcessName}: {why}.");
        }

        /// <summary>Take the notice off the game, from any thread. Also called
        /// from End: a game switch ends this instance, and its notice must not
        /// outlive it.</summary>
        internal void CloseUnknownGameNotice()
        {
            var app = Application.Current;
            if (app == null) return;
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                var w = _unknownGameOverlay;
                _unknownGameOverlay = null;
                try { w?.Close(); } catch { }
            }));
        }

        /// <summary>The program in front, or 0 when nothing in front can be the
        /// game (our own SimHub window, the shell, a browser, MAIRA).</summary>
        private uint FrontProgram(out string processName)
        {
            processName = null;
            IntPtr hwnd;
            uint pid;
            try
            {
                hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return 0;
                GetWindowThreadProcessId(hwnd, out pid);
            }
            catch { return 0; }
            if (pid == 0 || pid == OwnPid) return 0;

            string name;
            if (pid == _unknownFrontPid) name = _unknownFrontName;
            else
            {
                name = null;
                try { using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName; }
                catch { /* exited between the two calls */ }
                _unknownFrontPid = pid;
                _unknownFrontName = name;
            }
            if (string.IsNullOrEmpty(name) || UnknownGameNaming.IsNeverTheGame(name) || IsMairaProcessName(name))
                return 0;
            processName = name;
            return pid;
        }

        // ---------- deciding what to offer (thread pool) ----------

        private void ResolveUnknownGame(uint pid, string processName, string windowTitle, bool lightsOnly = false)
        {
            try
            {
                // If SimHub's list cannot be read at all, say nothing rather
                // than guess.
                var known = SimHubCustomGames.FindGameForProcess(processName, out bool readable);
                if (!readable)
                {
                    if (lightsOnly) RuleOutForLights(pid);
                    else RuleOut(pid, $"{processName} drives the wheel while SimHub reports no game; SimHub's game list could not be read, so nothing is offered.");
                    return;
                }

                // Lightsync only: a program SimHub does not have, or the game
                // SimHub is already set to, is set aside without a word. Most
                // programs in front are not games at all.
                if (lightsOnly && (known == null
                    || string.Equals(SimHubCustomGames.CodeOf(known), _simHubSelectedGame, StringComparison.OrdinalIgnoreCase)))
                {
                    RuleOutForLights(pid);
                    return;
                }

                if (known != null)
                {
                    string code = SimHubCustomGames.CodeOf(known);
                    // SimHub is already set to this game and still reports it not
                    // running: its telemetry is off, or it is a custom game with
                    // process detection off, which neither a switch nor a second
                    // profile would cure. No offer (owner, 2026-12-20: likely
                    // rare, SimHub-made entries normally have it on), but the
                    // log names the second case so a support log shows the cure.
                    if (string.Equals(code, _simHubSelectedGame, StringComparison.OrdinalIgnoreCase))
                    {
                        RuleOut(pid, SimHubCustomGames.ProcessDetectionOff(known) == true
                            ? $"{processName} drives the wheel and SimHub is set to it ({code}), but that custom game has "
                              + "\"Activate and deactivate the game automatically when the process is opened or closed\" off, "
                              + "so SimHub never marks it running and its force feedback cannot pass through. Ticking it "
                              + "(Automatic game activation, in the game's settings in SimHub) fixes it."
                            : $"{processName} drives the wheel and SimHub is set to it ({code}) but reports it not running; nothing to offer.");
                        return;
                    }
                    string name = UnknownGameNaming.Clean(SimHubCustomGames.NameOf(known));
                    if (name.Length == 0) name = code ?? processName;
                    if (_shuttingDown || IsGameRunning) return;
                    _unknownGameOledDone = OfferDeclinedForGood(processName);
                    _unknownGameOffer = new UnknownGameOffer
                    {
                        Pid = pid, ProcessName = processName, SuggestedName = name, SimHubGame = known,
                        LightsOnly = lightsOnly,
                    };
                    SimHub.Logging.Current.Info(lightsOnly
                        ? $"[TF4ALL] {processName} has been in front for {LightsFrontSeconds} s; SimHub has it as '{name}' ({code}) but is set to "
                          + $"{SelectedGameForLog()}, where the plugin is in Lightsync only, so the wheel's lights get no data from it; offering to switch SimHub to it."
                        : $"[TF4ALL] {processName} drives the wheel; SimHub has it as '{name}' ({code}) but is set to "
                          + $"{SelectedGameForLog()}, so its force feedback cannot pass through; offering to switch SimHub to it.");
                    ShowUnknownGameOffer(fromPanel: false);
                    return;
                }

                // A sim we know by its program that SimHub's list does not name:
                // something unusual about this SimHub, and a custom game for a
                // supported title would be the wrong fix.
                if (ExeLabels.ContainsKey(processName))
                {
                    RuleOut(pid, $"{processName} drives the wheel while SimHub reports no game; it is a supported game SimHub's list does not name, so no custom game is offered.");
                    return;
                }

                string path = ProgramPath(pid);
                string steam = SteamStoreName(path);
                string product = null, description = null;
                if (!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        var info = FileVersionInfo.GetVersionInfo(path);
                        product = info.ProductName;
                        description = info.FileDescription;
                    }
                    catch { }
                }
                string suggested = UnknownGameNaming.Pick(steam, product, description, windowTitle, processName);

                if (_shuttingDown || IsGameRunning) return;   // SimHub found it meanwhile
                _unknownGameOledDone = OfferDeclinedForGood(processName);
                _unknownGameOffer = new UnknownGameOffer { Pid = pid, ProcessName = processName, SuggestedName = suggested };
                SimHub.Logging.Current.Info(
                    $"[TF4ALL] {processName} drives the wheel but SimHub has no game for it, so its force feedback cannot pass through; "
                    + $"offering to add it to SimHub as a custom game (suggested name '{suggested}'"
                    + (UnknownGameNaming.MultiGameHostName(processName) != null ? ", a program that runs many games"
                       : steam != null ? ", from Steam" : "") + ").");
                ShowUnknownGameOffer(fromPanel: false);
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info("[TF4ALL] Working out what to offer for the game SimHub is not reading failed: " + ex.Message);
            }
            finally { _unknownGameResolving = false; }
        }

        /// <summary>SimHub's selected game for a log line: its name with the code
        /// after it when they differ ("NASCAR 25 (Custom_710ffed8-...)"), so a
        /// support log says which game without a lookup.</summary>
        private string SelectedGameForLog()
        {
            string code = _simHubSelectedGame;
            if (string.IsNullOrEmpty(code)) return "no game";
            string name = GameNames.Display(code);
            return string.IsNullOrEmpty(name) || string.Equals(name, code, StringComparison.Ordinal) ? code : $"{name} ({code})";
        }

        private void RuleOut(uint pid, string logLine)
        {
            _unknownRuledOutPid = pid;
            SimHub.Logging.Current.Info("[TF4ALL] " + logLine);
        }

        /// <summary>The store name Steam filed this program's install folder
        /// under, or null outside a Steam library.</summary>
        private static string SteamStoreName(string exePath)
        {
            try
            {
                if (!UnknownGameNaming.TrySplitSteamPath(exePath, out string library, out string installDir)) return null;
                string apps = Path.Combine(library, "steamapps");
                if (!Directory.Exists(apps)) return null;
                foreach (var manifest in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                {
                    string text;
                    try { text = File.ReadAllText(manifest); }
                    catch { continue; }
                    if (string.Equals(UnknownGameNaming.ReadAcfValue(text, "installdir"), installDir, StringComparison.OrdinalIgnoreCase))
                        return UnknownGameNaming.ReadAcfValue(text, "name");
                }
            }
            catch { }
            return null;
        }

        // ---------- the offer (UI thread) ----------

        private bool SimHubGameOfferDismissedFor(string processName)
        {
            var list = Settings?.SimHubGameOfferDismissed;
            if (list == null || string.IsNullOrEmpty(processName)) return false;
            foreach (var p in list)
                if (string.Equals(p, processName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The player said "Don't ask again" for this program. Read off
        /// the UI thread too, so a copy is walked: the UI thread may be adding
        /// to the list at the same moment.</summary>
        private bool OfferDeclinedForGood(string processName)
        {
            try
            {
                var list = Settings?.SimHubGameOfferDismissed;
                if (list == null || string.IsNullOrEmpty(processName)) return false;
                foreach (var p in list.ToArray())
                    if (string.Equals(p, processName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        private void PersistNeverAsk(string processName)
        {
            _unknownGameOledDone = true;
            if (Settings.SimHubGameOfferDismissed == null)
                Settings.SimHubGameOfferDismissed = new List<string>();
            if (!SimHubGameOfferDismissedFor(processName))
                Settings.SimHubGameOfferDismissed.Add(processName);
            try { PersistSettings(); } catch { }
        }

        /// <summary>Offer the fix (add, or switch). On its own
        /// (<paramref name="fromPanel"/> false): once per program per session,
        /// never for a program the player said not to ask about, and over the
        /// game first, since that is where the player is looking; the SimHub
        /// dialog only when the notice cannot show there (the game no longer in
        /// front, or in exclusive full screen). From the panel's link: the
        /// SimHub dialog, without the never-ask box.</summary>
        internal void ShowUnknownGameOffer(bool fromPanel)
        {
            var app = Application.Current;
            if (app == null || _unknownGameOffer == null) return;
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                var offer = _unknownGameOffer;
                if (offer == null || _unknownGameDialogShowing || _simHubSwitchPending || Settings == null || _shuttingDown) return;
                if (!fromPanel)
                {
                    if (SimHubGameOfferDismissedFor(offer.ProcessName) || _unknownGamePopped.Contains(offer.ProcessName)) return;
                    _unknownGamePopped.Add(offer.ProcessName);
                    if (TryShowGameNotice(offer)) return;
                }
                else
                {
                    // One surface at a time: the panel's link replaces the notice.
                    var w = _unknownGameOverlay;
                    _unknownGameOverlay = null;
                    try { w?.Close(); } catch { }
                }
                _unknownGameDialogShowing = true;
                try
                {
                    var parts = BuildOfferDialog(offer, fromPanel);
                    bool? r = TrueforceDialog.Show(app.MainWindow, parts.Title, parts.Body, DialogKind.Info,
                        okLabel: parts.OkLabel, cancelLabel: parts.CancelLabel,
                        greenOk: true, extraContent: parts.Extra);

                    // SimHub may have switched games while the dialog was open,
                    // ending this plugin instance. Nothing here may run on a
                    // stopped instance, least of all a settings write that would
                    // land over the new instance's.
                    if (_shuttingDown) return;
                    _unknownGameOledDone = true;   // answered: the wheel's screen stops asking

                    if (r == true)
                    {
                        if (offer.IsSwitch) SwitchSimHubTo(offer.SimHubGame, offer.SuggestedName, justAdded: false, offer.Pid);
                        else
                        {
                            string typed = UnknownGameNaming.Clean(parts.NameBox?.Text);
                            AddUnknownGameToSimHub(offer, typed.Length > 0 ? typed : offer.SuggestedName);
                        }
                    }
                    else if (parts.NeverAsk?.IsChecked == true)
                        PersistNeverAsk(offer.ProcessName);
                }
                catch (Exception ex)
                { SimHub.Logging.Current.Info("[TF4ALL] SimHub game offer failed: " + ex.Message); }
                finally { _unknownGameDialogShowing = false; }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>The notice over the game. UI thread. False when it cannot
        /// show there: the game is no longer the window in front, or it is in
        /// exclusive full screen.</summary>
        private bool TryShowGameNotice(UnknownGameOffer offer)
        {
            IntPtr front;
            uint pid;
            try
            {
                front = GetForegroundWindow();
                GetWindowThreadProcessId(front, out pid);
            }
            catch { return false; }
            if (front == IntPtr.Zero || pid != offer.Pid) return false;

            string title = offer.LightsOnly
                ? Loc.F("Plugin_GameNoticeLightsTitle_Fmt", offer.SuggestedName)
                : Loc.F("Plugin_GameNoticeTitle_Fmt", offer.SuggestedName);
            string body = offer.LightsOnly ? Loc.T("Plugin_GameNoticeLightsBody")
                : offer.IsSwitch ? Loc.T("Plugin_GameNoticeSwitchBody") : Loc.T("Plugin_GameNoticeAddBody");
            string primary = offer.IsSwitch ? Loc.T("Plugin_SwitchGameSwitch") : Loc.T("Plugin_UnknownGameAdd");
            GameNoticeOverlay w = null;
            try
            {
                // An add names a new SimHub entry, so it shows the name with a
                // "Change name" link; a switch goes to an entry that exists.
                GameNoticeOverlay.Log = NoticeLog;
                w = GameNoticeOverlay.TryShow(front, title, body, Loc.T("Plugin_GameNoticePause"),
                    primary, Loc.T("SupportPrompt_NotNow"), Loc.T("Plugin_UnknownGameNeverAsk"),
                    TimeSpan.FromSeconds(30), answer => OnGameNoticeAnswer(offer, answer, w?.EditedName),
                    name: offer.IsSwitch ? null : offer.SuggestedName,
                    nameLabel: Loc.T("Plugin_UnknownGameNameLabel"),
                    changeNameLabel: Loc.T("Plugin_GameNoticeChangeName"));
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info("[TF4ALL] The notice over the game failed to show: " + ex.Message);
                return false;
            }
            if (w == null)
            {
                SimHub.Logging.Current.Info($"[TF4ALL] {offer.ProcessName} runs in exclusive full screen, so the offer waits in SimHub instead of showing over the game.");
                return false;
            }
            _unknownGameOverlay = w;
            SimHub.Logging.Current.Info($"[TF4ALL] Showing the offer over {offer.ProcessName}.");
            return true;
        }

        /// <summary>What the player chose on the notice over the game. UI
        /// thread. The notice belongs to the instance that showed it; if SimHub
        /// switched games meanwhile, that instance has ended and does nothing.</summary>
        private void OnGameNoticeAnswer(UnknownGameOffer offer, GameNoticeOverlay.Answer answer, string editedName)
        {
            _unknownGameOverlay = null;
            if (_shuttingDown || Settings == null) return;
            SimHub.Logging.Current.Info($"[TF4ALL] Offer over {offer.ProcessName}: {(answer == GameNoticeOverlay.Answer.None ? "timed out" : answer.ToString())}"
                + (editedName != null ? ", name edited" : "") + ".");
            switch (answer)
            {
                case GameNoticeOverlay.Answer.Primary:
                    _unknownGameOledDone = true;
                    if (offer.IsSwitch) SwitchSimHubTo(offer.SimHubGame, offer.SuggestedName, justAdded: false, offer.Pid);
                    else
                    {
                        string typed = UnknownGameNaming.Clean(editedName);
                        AddUnknownGameToSimHub(offer, typed.Length > 0 ? typed : offer.SuggestedName);
                    }
                    break;
                case GameNoticeOverlay.Answer.NotNow:
                    _unknownGameOledDone = true;
                    break;
                case GameNoticeOverlay.Answer.NeverAsk:
                    PersistNeverAsk(offer.ProcessName);
                    break;
                // None: it timed out unanswered. The wheel's screen keeps asking,
                // in case the notice was missed; the panel keeps its line.
            }
        }

        /// <summary>The wheel screen's message while an offer waits for an
        /// answer (G PRO, RS50). The screen's font and its 19 and 10 character
        /// rows make it English capitals, like the panel's other alerts. A
        /// gain readout still wins: that is the player asking for something.</summary>
        internal bool TryGetUnknownGameOled(out string smallRow, out string largeRow)
        {
            smallRow = largeRow = null;
            var offer = _unknownGameOffer;
            if (offer == null || _unknownGameOledDone) return false;
            smallRow = offer.IsSwitch ? "SWITCH SIMHUB GAME" : "ADD GAME IN SIMHUB";
            largeRow = "NO FFB";   // Normal only: Lightsync leaves the screen alone, so a lights offer never shows here
            return true;
        }

        /// <summary>Everything the offer dialog shows, built apart from showing
        /// it, so the off-rig harness can render exactly this in each language
        /// without SimHub.</summary>
        internal sealed class OfferDialogParts
        {
            public string Title, Body, OkLabel, CancelLabel;
            public StackPanel Extra;
            public TextBox NameBox;     // add offer only
            public CheckBox NeverAsk;   // the popup only, not from the panel's link
        }

        internal static OfferDialogParts BuildOfferDialog(UnknownGameOffer offer, bool fromPanel)
        {
            var parts = new OfferDialogParts { CancelLabel = Loc.T("SupportPrompt_NotNow") };
            var muted = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A));
            var panel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (offer.IsSwitch)
            {
                parts.Title = Loc.F("Plugin_SwitchGameTitle_Fmt", offer.SuggestedName);
                parts.Body = offer.LightsOnly
                    ? Loc.F("Plugin_SwitchGameLightsBody_Fmt", offer.SuggestedName)
                    : Loc.F("Plugin_SwitchGameBody_Fmt", offer.SuggestedName);
                parts.OkLabel = Loc.T("Plugin_SwitchGameSwitch");
                panel.Children.Add(MutedLine(Loc.T("Plugin_SwitchGameDetail"), muted, 0));
            }
            else
            {
                parts.Title = Loc.F("Plugin_UnknownGameTitle_Fmt", offer.SuggestedName);
                parts.Body = Loc.F("Plugin_UnknownGameBody_Fmt", offer.SuggestedName);
                parts.OkLabel = Loc.T("Plugin_UnknownGameAdd");
                panel.Children.Add(new TextBlock
                {
                    Text = Loc.T("Plugin_UnknownGameNameLabel"),
                    Foreground = muted, FontSize = 11, Margin = new Thickness(0, 0, 0, 2),
                });
                var box = new TextBox
                {
                    Text = offer.SuggestedName,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)),
                    Background = new SolidColorBrush(Color.FromRgb(0x3D, 0x3D, 0x3D)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x40, 0x40, 0x40)),
                    Padding = new Thickness(6, 4, 6, 4), FontSize = 13, MaxLength = 80,
                };
                box.Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
                panel.Children.Add(box);
                parts.NameBox = box;
                string exe = offer.ProcessName + ".exe";
                panel.Children.Add(MutedLine(Loc.F("Plugin_UnknownGameDetail_Fmt", exe), muted, 8));
                // One entry for a loader or an emulator comes up for every game
                // it runs; say so before it is made.
                if (UnknownGameNaming.MultiGameHostName(offer.ProcessName) != null)
                    panel.Children.Add(MutedLine(Loc.F("Plugin_UnknownGameHostNote_Fmt", exe), muted, 6));
            }
            if (!fromPanel)
            {
                parts.NeverAsk = new CheckBox
                {
                    Content = Loc.T("Plugin_UnknownGameNeverAsk"),
                    Foreground = muted, FontSize = 12, Margin = new Thickness(0, 10, 0, 0),
                };
                panel.Children.Add(parts.NeverAsk);
            }
            parts.Extra = panel;
            return parts;
        }

        private static TextBlock MutedLine(string text, Brush brush, double top) => new TextBlock
        {
            Text = text, Foreground = brush, FontSize = 12, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, top, 0, 0),
        };

        private void AddUnknownGameToSimHub(UnknownGameOffer offer, string name)
        {
            var app = Application.Current;
            var result = SimHubCustomGames.TryAdd(name, offer.ProcessName, out object game, out string logReason);
            switch (result)
            {
                case SimHubCustomGames.AddResult.Added:
                case SimHubCustomGames.AddResult.AlreadyListed:
                    SimHub.Logging.Current.Info(
                        (result == SimHubCustomGames.AddResult.Added
                            ? $"[TF4ALL] Added '{name}' to SimHub as a custom game ({SimHubCustomGames.CodeOf(game)}, detected by {offer.ProcessName})"
                            : $"[TF4ALL] SimHub already lists {offer.ProcessName} ({SimHubCustomGames.CodeOf(game)})")
                        + (logReason != null ? "; " + logReason : "") + ".");
                    SwitchSimHubTo(game, name, justAdded: true, offer.Pid);
                    break;
                default:
                    SimHub.Logging.Current.Warn($"[TF4ALL] Could not add {offer.ProcessName} to SimHub as a custom game: {logReason ?? "unknown reason"}.");
                    TrueforceDialog.Show(app?.MainWindow, Loc.T("Plugin_UnknownGameAddFailedTitle"),
                        Loc.F("Plugin_UnknownGameAddFailed_Fmt", name, offer.ProcessName), DialogKind.Warning);
                    break;
            }
        }

        /// <summary>Ask SimHub to switch to <paramref name="game"/>. Runs on a
        /// fresh dispatcher turn, after the dialog has fully closed: the switch
        /// restarts every plugin, this one included, so nothing of ours may
        /// still be on the stack when it runs. A notice over the game says so
        /// first and stays until force feedback is back (UpdateSwitchingNotice).
        /// If SimHub cannot be switched, the player is told where to pick the
        /// game, and after an add that it was added all the same.</summary>
        private void SwitchSimHubTo(object game, string name, bool justAdded, uint gamePid)
        {
            var app = Application.Current;
            if (app == null) return;
            SimHub.Logging.Current.Info($"[TF4ALL] Switching SimHub to '{name}' ({SimHubCustomGames.CodeOf(game)}) at the player's request.");
            _simHubSwitchPending = true;
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                BeginSwitchingNotice(name, gamePid);
                // The switch holds this thread for a while, so it waits one more
                // turn, below the priorities that draw and place the notice.
                app.Dispatcher.BeginInvoke(new Action(() => FinishSwitchRequest(app, game, name, justAdded)),
                    System.Windows.Threading.DispatcherPriority.Background);
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void FinishSwitchRequest(Application app, object game, string name, bool justAdded)
        {
            if (SimHubCustomGames.TryActivate(game)) return;
            _simHubSwitchPending = false;
            EndSwitchingNotice(done: false, "SimHub could not be switched");
            Interlocked.Exchange(ref s_switchAskedTicks, 0);
            if (justAdded)
                TrueforceDialog.Show(app.MainWindow, Loc.T("Plugin_UnknownGameAddedTitle"),
                    Loc.F("Plugin_UnknownGameAddedPickIt_Fmt", name), DialogKind.Info);
            else
                TrueforceDialog.Show(app.MainWindow, Loc.T("Plugin_SwitchGameFailedTitle"),
                    Loc.F("Plugin_SwitchGameFailed_Fmt", name), DialogKind.Warning);
        }

        /// <summary>Record the switch and show the notice over the game, which
        /// stays through SimHub's restart of every plugin (the force is rough
        /// for those seconds: the old instance lets go, the new one brings the
        /// wheel up, SimHub finds the game). UI thread.</summary>
        private void BeginSwitchingNotice(string name, uint gamePid)
        {
            Interlocked.Exchange(ref s_switchAskedTicks, Stopwatch.GetTimestamp());
            Volatile.Write(ref s_switchAskedBy, _instanceId);
            s_switchName = name;
            Interlocked.Exchange(ref s_switchWatchOpen, 1);

            var old = s_switchingNotice;
            s_switchingNotice = null;
            try { old?.Close(); } catch { }

            IntPtr window = GameWindowOf(gamePid);
            if (window == IntPtr.Zero)
            {
                SimHub.Logging.Current.Info("[TF4ALL] The game has no window to show the switching notice over.");
                return;
            }
            GameNoticeOverlay w = null;
            try
            {
                // No buttons: there is nothing to answer. Its own timer is the
                // backstop if no instance comes up to close it.
                GameNoticeOverlay.Log = NoticeLog;
                w = GameNoticeOverlay.TryShow(window, Loc.F("Plugin_GameNoticeSwitchingTitle_Fmt", name),
                    Loc.T("Plugin_GameNoticeSwitchingBody"), null, null, null, null,
                    TimeSpan.FromSeconds(SwitchNoticeCapSeconds),
                    _ => { if (ReferenceEquals(s_switchingNotice, w)) s_switchingNotice = null; });
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info("[TF4ALL] The switching notice failed to show: " + ex.Message);
                return;
            }
            s_switchingNotice = w;   // null in exclusive full screen: nothing shown
        }

        /// <summary>The game's window: the one in front if it is the game's
        /// (the player answered the notice over it), else its main window (the
        /// player answered in SimHub). Window lookups only; no process handle.</summary>
        private static IntPtr GameWindowOf(uint pid)
        {
            try
            {
                IntPtr front = GetForegroundWindow();
                GetWindowThreadProcessId(front, out uint frontPid);
                if (front != IntPtr.Zero && frontPid == pid) return front;
                using (var p = Process.GetProcessById((int)pid))
                    return p.MainWindowHandle;
            }
            catch { return IntPtr.Zero; }
        }

        /// <summary>Close the switching notice once SimHub has finished: the
        /// instance it started reads the game, the wheel is up and streaming,
        /// and the startup re-attach (if it runs) is behind it, all held for
        /// a moment and a half. Then "Force feedback is back" for a moment.
        /// Gives up quietly after <see cref="SwitchNoticeCapSeconds"/>.
        /// DataUpdate thread, four times a second.</summary>
        private void UpdateSwitchingNotice(long now)
        {
            if (Volatile.Read(ref s_switchWatchOpen) == 0) return;
            long asked = Interlocked.Read(ref s_switchAskedTicks);
            double secs = asked == 0 ? double.MaxValue : (now - asked) / (double)Stopwatch.Frequency;
            if (secs > SwitchNoticeCapSeconds)
            {
                EndSwitchingNotice(done: false, $"not settled {SwitchNoticeCapSeconds} s after the player asked, so the notice goes");
                return;
            }
            // The instance that asked is on its way out.
            if (Volatile.Read(ref s_switchAskedBy) == _instanceId) return;
            bool ready = IsGameRunning
                && (MasterMode != TrueforceMasterMode.Normal
                    || (WheelStatusOk && StreamStatusOk && !_startupReattachPending));
            if (!ready) { _switchReadySince = 0; return; }
            if (_switchReadySince == 0) { _switchReadySince = now; return; }
            if (now - _switchReadySince < Stopwatch.Frequency * 3 / 2) return;
            EndSwitchingNotice(done: true, $"force feedback is back, {secs:0.0} s after the player asked");
        }

        private static void EndSwitchingNotice(bool done, string why)
        {
            if (Interlocked.Exchange(ref s_switchWatchOpen, 0) == 0) return;
            SimHub.Logging.Current.Info($"[TF4ALL] Switch to '{s_switchName}': {why}.");
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                var w = s_switchingNotice;
                if (w == null) return;
                try
                {
                    if (done) w.ShowDone(Loc.T("Plugin_GameNoticeSwitchDone"), TimeSpan.FromSeconds(2.5));
                    else { s_switchingNotice = null; w.Close(); }
                }
                catch { }
            }));
        }

        /// <summary>Whether Init may skip the startup re-attach: only on a start
        /// SimHub made for a switch the player asked for in the last minute,
        /// and only on a wheel known to be free of the G923 audio wedge the
        /// re-attach clears (a G PRO or RS50, a G PRO in G923 mode included).
        /// That wedge comes from any SimHub restart while a game holds the
        /// wheel, so a G923 keeps it after a switch too. Logs either way.</summary>
        private bool SkipStartupReattachForSwitch()
        {
            long asked = Interlocked.Read(ref s_switchAskedTicks);
            if (asked == 0) return false;
            double secs = (Stopwatch.GetTimestamp() - asked) / (double)Stopwatch.Frequency;
            if (secs > SwitchReattachSkipSeconds) return false;
            bool free = WheelHasOledScreen || GProInG923Mode;
            SimHub.Logging.Current.Info(free
                ? $"[TF4ALL] Startup re-attach skipped: SimHub restarted the plugins for the game switch the player asked for {secs:0} s ago, and this wheel does not have the G923 audio wedge it clears."
                : "[TF4ALL] Startup re-attach kept after the game switch the player asked for: this wheel can have the G923 audio wedge, which any restart while a game holds the wheel can cause.");
            return free;
        }

        // ---------- the seeded preset's name ----------

        /// <summary>A custom game seeded before the plugin read SimHub's names
        /// for custom games got a preset called after its code
        /// ("Custom_7ce16030-...", owner's rig, NASCAR 25, 2026-12-21). If that
        /// preset is still the untouched seed and still this game's default, it
        /// takes the game's name ("NASCAR 25"). One the player has saved into is
        /// theirs and keeps its name; so does one whose new name is taken
        /// (ignoring case: preset files are named after presets, and Windows
        /// ignores case). Settles after one rename.</summary>
        private void RenameUntouchedCustomSeed(string gameName)
        {
            try
            {
                if (string.IsNullOrEmpty(gameName)
                    || !gameName.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase)) return;
                if (Settings?.Presets == null || Settings.GameDefaults == null) return;
                if (!Settings.GameDefaults.TryGetValue(gameName, out var bound)
                    || !string.Equals(bound, gameName, StringComparison.Ordinal)) return;
                if (!Settings.Presets.TryGetValue(bound, out var snap) || !IsPristineSeed(snap)) return;
                string name = GameNames.Display(gameName);
                if (string.IsNullOrWhiteSpace(name) || string.Equals(name, gameName, StringComparison.Ordinal)) return;
                // The name its file can carry (SeededPresetNameFor): renaming to
                // the raw "GRIP: Combat Racing" wrote "GRIP_ Combat Racing.json"
                // and repointed the game at a name no preset loads under, which
                // dropped the game's default.
                name = BuiltinPresetWriter.GamePresetLoadName(name);
                if (string.Equals(name, gameName, StringComparison.Ordinal)) return;
                foreach (var key in Settings.Presets.Keys.ToArray())
                    if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return;
                if (RenamePreset(bound, name))
                    SimHub.Logging.Current.Info($"[TF4ALL] The untouched preset for custom game {gameName} now carries SimHub's name for it, '{name}'.");
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info("[TF4ALL] Renaming a custom game's seeded preset failed: " + ex.Message);
            }
        }

        // ---------- panel text ----------

        /// <summary>The panel's line for the current offer, from one read of the
        /// offer so the parts always match. <paramref name="link"/> and
        /// <paramref name="after"/> finish the sentence as plain text (the
        /// self-test report); <paramref name="button"/> labels the green
        /// button the panel shows under it (owner 2026-12-21: a link read as
        /// too minor for the one thing that fixes the wheel). False when there
        /// is no offer.</summary>
        internal bool TryGetUnknownGameQuiet(out string lead, out string link, out string after, out string button)
        {
            var offer = _unknownGameOffer;
            lead = link = after = button = null;
            if (offer == null) return false;
            if (offer.IsSwitch)
            {
                lead = offer.LightsOnly
                    ? Loc.F("Plugin_SwitchGameLightsQuiet_Fmt", offer.SuggestedName)
                    : Loc.F("Plugin_SwitchGameQuiet_Fmt", offer.SuggestedName);
                link = Loc.T("Plugin_SwitchGameQuietLink");
                button = Loc.T("Plugin_SwitchGameSwitch");
            }
            else
            {
                lead = Loc.F("Plugin_UnknownGameQuiet_Fmt", offer.SuggestedName);
                link = Loc.T("Plugin_UnknownGameQuietLink");
                button = Loc.T("Plugin_UnknownGameAdd");
            }
            after = Loc.T("Plugin_UnknownGameQuietAfter");
            return true;
        }

        /// <summary>The whole line as plain text, for the wheel-quiet
        /// diagnostic and the self-test report.</summary>
        internal string UnknownGameQuietText
            => TryGetUnknownGameQuiet(out string lead, out string link, out string after, out _)
                ? lead + " " + link + after : null;

        // ---------- Win32 ----------

        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint Synchronize = 0x00100000;
        private const uint WaitObject0 = 0;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder exeName, ref uint size);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

        /// <summary>False once the process has exited. A process we may not
        /// open (a game run as administrator, with SimHub not) is looked up in
        /// the process list instead, which needs no access to it.</summary>
        private static bool ProcessStillRunning(uint pid)
        {
            IntPtr h = OpenProcess(Synchronize | ProcessQueryLimitedInformation, false, pid);
            if (h == IntPtr.Zero)
            {
                if (Marshal.GetLastWin32Error() != 5) return false;   // not ERROR_ACCESS_DENIED: gone
                try { using (Process.GetProcessById((int)pid)) return true; }
                catch { return false; }
            }
            try { return WaitForSingleObject(h, 0) != WaitObject0; }
            finally { CloseHandle(h); }
        }

        private static string ProgramPath(uint pid)
        {
            IntPtr h = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) && size > 0 ? sb.ToString(0, (int)size) : null;
            }
            catch { return null; }
            finally { CloseHandle(h); }
        }

        private static string WindowTitle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(256);
                int n = GetWindowText(hwnd, sb, sb.Capacity);
                return n > 0 ? sb.ToString(0, n) : null;
            }
            catch { return null; }
        }
    }
}
