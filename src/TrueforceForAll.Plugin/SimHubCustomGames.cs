// Adding a SimHub custom game from the plugin, for a game SimHub cannot read
// (see Core's UnknownGameDetection for why that matters to force feedback).
//
// SimHub has no plugin API for this. These are the same steps its own "new
// custom game" button takes (SimHub.Plugins.CustomGames.CustomGamesManager,
// read from SimHub 9.13.11 by decompiling, 2026-12-20):
//   1. new CustomSupportedGameManager(), which generates its Custom_<guid> code;
//   2. name, process names and the two detection switches on its settings
//      (both default off; SimHub's dialog is where a user turns them on);
//   3. a launcher (the setter is internal) and GameSettings.Order = 0;
//   4. insert into Configuration.Games, the list SimHub writes to
//      PluginsData\CustomGames.json.
// Then two internal calls its dialog makes on close: OnGameConfigurationApplied
// drops SimHub's cached list of game process names, which otherwise never sees
// the new one before a restart, and SaveSettings writes the file now rather
// than at exit. Writing CustomGames.json ourselves does not work while SimHub
// runs: it reads the file only at start and rewrites it from memory. After the
// switch, one more nudge: SimHub looks for running games only when a game's
// process starts or exits, so for a game that was already running it has to be
// asked (RequestProcessRescan), or the new entry sits inactive.
//
// Everything is reflection, so a SimHub update that moves any of it makes the
// add report Unsupported and the caller shows the manual steps instead. Call
// on the UI thread: Configuration.Games drives SimHub's game list view.

using System;
using System.Collections;
using System.Reflection;

namespace TrueforceForAll.Plugin
{
    internal static class SimHubCustomGames
    {
        internal enum AddResult { Added, AlreadyListed, Unsupported, Failed }

        private const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static Assembly SimHubPlugins => typeof(SimHub.Plugins.PluginManager).Assembly;
        private static Type ConfigurationType => SimHubPlugins.GetType("SimHub.Plugins.Configuration");
        private static Type CustomGameType => SimHubPlugins.GetType("SimHub.Plugins.CustomGames.CustomSupportedGameManager");

        /// <summary>Every game SimHub has, built in and custom. SimHub's own
        /// snapshot, safe off the UI thread (it locks internally).</summary>
        private static IEnumerable GamesSnapshot()
        {
            var get = ConfigurationType?.GetMethod("GetGamesSnapshot", AnyStatic, null, Type.EmptyTypes, null);
            return get?.Invoke(null, null) as IEnumerable;
        }

        private static string[] ProcessNamesOf(object game)
        {
            try { return game?.GetType().GetProperty("ProcessNames", AnyInstance)?.GetValue(game) as string[]; }
            catch { return null; }
        }

        /// <summary>The SimHub game that detects <paramref name="processName"/>,
        /// or null. Reading every game's process names is what SimHub's own
        /// detection scan does, so it is safe to repeat here. Null too when the
        /// list cannot be read at all; callers that must not guess check
        /// <paramref name="readable"/>.
        ///
        /// Matched the way SimHub's detection matches (MainModel.GetCurrentGame:
        /// the entry lowercased against running process names, which carry no
        /// extension), so an entry typed as "game.exe", which SimHub never
        /// detects, does not count as listed. Stripping the ".exe" here once made
        /// such a broken entry look fine: the player got a switch to a game that
        /// still could not run, then silence.</summary>
        internal static object FindGameForProcess(string processName, out bool readable)
        {
            readable = false;
            if (string.IsNullOrWhiteSpace(processName)) return null;
            IEnumerable games;
            try { games = GamesSnapshot(); }
            catch { return null; }
            if (games == null) return null;
            readable = true;
            foreach (var game in games)
            {
                var names = ProcessNamesOf(game);
                if (names == null) continue;
                foreach (var n in names)
                    if (string.Equals((n ?? "").Trim(), processName.Trim(), StringComparison.OrdinalIgnoreCase))
                        return game;
            }
            return null;
        }

        /// <summary>The code SimHub reports as GameName for a game object
        /// ("Custom_..." for a custom game).</summary>
        internal static string CodeOf(object game)
        {
            try { return game?.GetType().GetProperty("Code", AnyInstance)?.GetValue(game) as string; }
            catch { return null; }
        }

        /// <summary>For a custom game, whether its UseProcessDetectionToActivateGame
        /// switch is off (SimHub's label: "Activate and deactivate the game
        /// automatically when the process is opened or closed", under Automatic
        /// game activation): then SimHub never marks the game running by itself,
        /// whatever process is up. Null for a built-in game, or when the switch
        /// cannot be read.</summary>
        internal static bool? ProcessDetectionOff(object game)
        {
            try
            {
                var settings = game?.GetType().GetProperty("CustomSupportedGameManagerSettings", AnyInstance)?.GetValue(game);
                var prop = settings?.GetType().GetProperty("UseProcessDetectionToActivateGame", AnyInstance);
                if (prop == null) return null;
                return !(bool)prop.GetValue(settings);
            }
            catch { return null; }
        }

        private static readonly object NamesLock = new object();
        private static System.Collections.Generic.Dictionary<string, string> _customNames;
        private static long _customNamesAt;

        /// <summary>The name SimHub shows for the custom game with this code
        /// ("Custom_..."), or null when there is none or SimHub's list cannot
        /// be read. One pass over SimHub's games builds a code-to-name map that
        /// is reused for 30 seconds, so a display call costs a dictionary
        /// lookup; a code the map lacks (a game added since) refreshes it
        /// early, so a just-added game is named at once.</summary>
        internal static string NameForCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            lock (NamesLock)
            {
                bool stale = _customNames == null
                    || now - _customNamesAt > System.Diagnostics.Stopwatch.Frequency * 30;
                if (!stale && _customNames.TryGetValue(code, out var cached)) return cached;
                // A miss inside the window is a new game only if the map is not
                // brand new; refreshing at most once a second keeps a code that
                // is simply unknown from rebuilding on every call.
                if (!stale && now - _customNamesAt < System.Diagnostics.Stopwatch.Frequency) return null;
                var map = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var gameType = CustomGameType;
                    var games = GamesSnapshot();
                    if (games != null && gameType != null)
                        foreach (var g in games)
                        {
                            if (g == null || !gameType.IsInstanceOfType(g)) continue;
                            string c = CodeOf(g), n = NameOf(g);
                            if (!string.IsNullOrEmpty(c) && !string.IsNullOrWhiteSpace(n)) map[c] = n.Trim();
                        }
                }
                catch { }
                _customNames = map;
                _customNamesAt = now;
                return map.TryGetValue(code, out var found) ? found : null;
            }
        }

        /// <summary>The name SimHub shows for a game object in its game list.</summary>
        internal static string NameOf(object game)
        {
            try { return game?.GetType().GetProperty("Name", AnyInstance)?.GetValue(game) as string; }
            catch { return null; }
        }

        /// <summary>Add a custom game that SimHub detects by
        /// <paramref name="processName"/> (no ".exe"). A program SimHub already
        /// lists is not added twice: <paramref name="game"/> is then the
        /// existing entry. <paramref name="logReason"/> carries the reason for the
        /// log on Unsupported and Failed.</summary>
        internal static AddResult TryAdd(string name, string processName, out object game, out string logReason)
        {
            game = null;
            logReason = null;
            try
            {
                var cfg = ConfigurationType;
                var gameType = CustomGameType;
                if (cfg == null || gameType == null) { logReason = "SimHub's game types were not found"; return AddResult.Unsupported; }

                var existing = FindGameForProcess(processName, out _);
                if (existing != null) { game = existing; return AddResult.AlreadyListed; }

                var gamesProp = cfg.GetProperty("Games", AnyStatic);
                var games = gamesProp?.GetValue(null) as IList;
                var settingsProp = gameType.GetProperty("CustomSupportedGameManagerSettings", AnyInstance);
                var nameProp = gameType.GetProperty("Name", AnyInstance);
                var launcherProp = gameType.GetProperty("Launcher", AnyInstance);
                var createLauncher = gameType.GetMethod("CreateLauncher", AnyInstance, null, Type.EmptyTypes, null);
                var gameSettingsProp = gameType.GetProperty("GameSettings", AnyInstance);
                var applied = cfg.GetMethod("OnGameConfigurationApplied", AnyStatic, null, Type.EmptyTypes, null);
                var save = cfg.GetMethod("SaveSettings", AnyStatic, null, Type.EmptyTypes, null);
                if (games == null || settingsProp == null || nameProp == null || save == null)
                {
                    logReason = "a member SimHub's custom games rely on was not found";
                    return AddResult.Unsupported;
                }

                var created = Activator.CreateInstance(gameType);
                nameProp.SetValue(created, name);
                var settings = settingsProp.GetValue(created);
                var st = settings?.GetType();
                var procProp = st?.GetProperty("ProcessNames", AnyInstance);
                var autoProp = st?.GetProperty("UseAutomaticDetection", AnyInstance);
                var procDetectProp = st?.GetProperty("UseProcessDetectionToActivateGame", AnyInstance);
                if (procProp == null || autoProp == null || procDetectProp == null)
                {
                    logReason = "SimHub's custom game settings changed shape";
                    return AddResult.Unsupported;
                }
                procProp.SetValue(settings, processName);
                autoProp.SetValue(settings, true);
                procDetectProp.SetValue(settings, true);

                // Best effort, as SimHub sets them: without a launcher the game
                // list's Launch button has nothing to run, without Order the new
                // game sorts wherever. Neither is needed for detection.
                try
                {
                    var launcher = createLauncher?.Invoke(created, null);
                    var setLauncher = launcherProp?.GetSetMethod(true);
                    if (launcher != null && setLauncher != null) setLauncher.Invoke(created, new[] { launcher });
                }
                catch { }
                try
                {
                    var gs = gameSettingsProp?.GetValue(created);
                    gs?.GetType().GetProperty("Order", AnyInstance)?.SetValue(gs, 0);
                }
                catch { }

                games.Insert(0, created);
                game = created;

                try { applied?.Invoke(null, null); } catch { }
                try { save.Invoke(null, null); }
                catch (Exception ex)
                {
                    // In SimHub's list now and saved at exit anyway; say so in the
                    // log, since a crash before then would lose it.
                    logReason = "added, but SimHub's save failed: " + Inner(ex).Message;
                }
                return AddResult.Added;
            }
            catch (Exception ex)
            {
                logReason = Inner(ex).Message;
                return AddResult.Failed;
            }
        }

        /// <summary>Switch SimHub to <paramref name="game"/>, the way the
        /// Activate button in its custom games list does, then have SimHub look
        /// for running games again once the switch is done (see
        /// RequestProcessRescan). SimHub restarts every plugin to switch games,
        /// this one included, so call it last, on the UI thread, from a fresh
        /// dispatcher turn. False when the call could not be made.</summary>
        internal static bool TryActivate(object game)
        {
            try
            {
                var activate = game?.GetType().GetMethod("ActivateGame", AnyInstance, null, new[] { typeof(bool) }, null);
                if (activate == null) return false;
                var ui = System.Windows.Application.Current?.Dispatcher;
                var switching = activate.Invoke(game, new object[] { false }) as System.Threading.Tasks.Task;
                // After the switch, not before: a scan that lands mid-switch can
                // send a licensed SimHub with auto-detect on into a second switch
                // of its own. The continuation outlives this plugin instance (the
                // switch ends it), so it is static and touches only SimHub; it
                // hops back to SimHub's UI thread, where its window lives.
                if (ui != null)
                {
                    if (switching != null)
                        switching.ContinueWith(_ => ui.BeginInvoke(new Action(() => RequestProcessRescan())),
                            System.Threading.Tasks.TaskScheduler.Default);
                    else
                        ui.BeginInvoke(new Action(() => RequestProcessRescan()));
                }
                return true;
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] Switching SimHub to the new custom game failed: " + Inner(ex).Message);
                return false;
            }
        }

        /// <summary>Have SimHub look for running games on its next detection
        /// tick (every 3 s). It only rescans when a game's process starts or
        /// exits (MainWindow.FastProcessHelper_ProcessChanged sets
        /// testProcesses), and a game added while it is already running starts
        /// nothing, so SimHub switched to the new entry and never saw its
        /// process: the entry sat inactive until the player clicked Activate
        /// (owner's rig, NASCAR 25, 2026-12-21). One rescan is enough: SimHub
        /// keeps the result (runningGames) and every later tick marks the
        /// current game's process detected, which activates it. A private
        /// field of SimHub's window, so a SimHub update can move it; the
        /// fallback is the Activate click.</summary>
        internal static bool RequestProcessRescan()
        {
            try
            {
                var window = System.Windows.Application.Current?.MainWindow;
                var flag = window?.GetType().GetField("testProcesses", AnyInstance);
                if (flag == null || flag.FieldType != typeof(bool))
                {
                    SimHub.Logging.Current.Info("[TF4ALL] Could not ask SimHub to look for running games again; if the new game shows as not running, click Activate in SimHub.");
                    return false;
                }
                flag.SetValue(window, true);
                SimHub.Logging.Current.Info("[TF4ALL] Asked SimHub to look for running games again, so it finds the game it just switched to.");
                return true;
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info("[TF4ALL] Asking SimHub to look for running games again failed: " + Inner(ex).Message);
                return false;
            }
        }

        private static Exception Inner(Exception ex)
            => ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
    }
}
