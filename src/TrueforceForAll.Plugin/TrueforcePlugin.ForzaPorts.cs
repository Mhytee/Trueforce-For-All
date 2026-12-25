// Per-game Forza ports, and the Fix it button that sets them.
//
// The problem it fixes: a game sends its Forza Data Out packets to the port
// SimHub listens on, so SimHub reads them and the plugin never sees them. The
// plugin then runs on SimHub's secondhand feed (EvaluateForzaTelemetryFallback),
// which carries less detail and, for players without a SimHub license, only
// 10 updates a second. The usual cure is to re-point the game at the plugin and
// forward to SimHub, which means finding the setting in the game (or a mod's
// config) and typing ports in two places.
//
// The fix does it from our side instead, without touching the game: the
// plugin takes over the port the game already sends to, SimHub moves to a free
// port, and the plugin passes every packet on to it. The packets reach the
// plugin first and SimHub still gets all of them.
//
// SimHub keeps a port per game, so the plugin's ports are per game too
// (ForzaSettings.GamePorts, keyed by SimHub's game code). A game with no entry
// uses the shared Port and forward fields, exactly as before.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        /// <summary>The SimHub Forza profile whose ports apply to
        /// <paramref name="game"/>: the game itself for a Forza title. Null for
        /// a game the Forza listener does not read.</summary>
        private string ForzaPortProfileFor(string game)
        {
            if (string.IsNullOrEmpty(game) || !IsForzaGameName(game)) return null;
            string profile = game;
            AdjustForzaPortProfile(game, ref profile);
            return profile;
        }

        /// <summary>For a game the Forza listener reads under another name: the
        /// profile whose ports it uses. Optional; absent, a game is its own profile.</summary>
        partial void AdjustForzaPortProfile(string game, ref string profile);

        /// <summary>True while the Forza listener hears packets, empty ones
        /// included: a game is up and sending, even when SimHub's own game
        /// reads as stopped (a game that streams empty packets while paused).</summary>
        internal bool ForzaListenerHearsPackets
        {
            get
            {
                var fz = _forzaUdp;
                return fz != null && fz.PacketsReceived > 0 && fz.MsSinceLastFrame < 2000;
            }
        }

        /// <summary>The ports of <paramref name="game"/>'s own, or null when it
        /// uses the shared ones.</summary>
        private ForzaGamePorts ForzaGamePortsFor(string game)
        {
            var map = Settings?.Forza?.GamePorts;
            string profile = ForzaPortProfileFor(game);
            if (map == null || profile == null) return null;
            return map.TryGetValue(profile, out var e) && e != null
                && e.Port >= 1 && e.Port <= 65535 && e.SimHubPort >= 0 && e.SimHubPort <= 65535
                ? e : null;
        }

        /// <summary>The Forza settings as they apply to <paramref name="game"/>:
        /// its own ports, when it has them, over the shared port and forward.
        /// Everything that builds or describes the listener reads through this.</summary>
        private ForzaSettings EffectiveForzaSettings(string game)
        {
            var f = Settings?.Forza;
            if (f == null) return null;
            var e = ForzaGamePortsFor(game);
            if (e == null)
            {
                // A forward with no port goes to SimHub's own port for the game
                // (TrueforcePlugin.ForzaAnnounce.cs).
                if (f.ForwardEnabled && f.ForwardPort == 0)
                {
                    int auto = AutoSimHubForwardPort(game, f.Port);
                    if (auto > 0)
                        return new ForzaSettings
                        {
                            Enabled          = f.Enabled,
                            Port             = f.Port,
                            BindAddress      = f.BindAddress,
                            ForwardEnabled   = true,
                            ForwardHost      = f.ForwardHost,
                            ForwardPort      = auto,
                            ForwardGapBridge = f.ForwardGapBridge,
                        };
                }
                return f;
            }
            // SimHubPort 0: forward to SimHub's own port for the game, as found
            // now (the scan's fix leaves SimHub where it is).
            int fwd = e.SimHubPort > 0 ? e.SimHubPort : AutoSimHubForwardPort(game, e.Port);
            return new ForzaSettings
            {
                Enabled          = f.Enabled,
                Port             = e.Port,
                BindAddress      = f.BindAddress,
                ForwardEnabled   = !e.ForwardOff && fwd > 0,
                ForwardHost      = string.IsNullOrWhiteSpace(e.ForwardHost) ? "127.0.0.1" : e.ForwardHost.Trim(),
                ForwardPort      = fwd,
                ForwardGapBridge = f.ForwardGapBridge,
            };
        }

        /// <summary>The active game's own ports, or null when it uses the
        /// shared ones. The Forza section shows and edits whichever applies.</summary>
        internal ForzaGamePorts ActiveForzaOwnPorts => ForzaGamePortsFor(_activeGame);

        // ---------- the automatic SimHub port ----------
        //
        // A Forza forward with no port goes to SimHub's own port for that game,
        // read from SimHub's game settings (SimHubGameUdp), so forwarding to
        // SimHub needs no port typed in. Never our own listening port, which
        // would loop.

        // What SimHub has for one game: its port, and where it passes the
        // game's packets on to (null when that cannot be read).
        private sealed class SimHubUdpView
        {
            public long At;
            public int Port;
            public List<IPEndPoint> Forwards;
        }

        private readonly Dictionary<string, SimHubUdpView> _simHubPortCache
            = new Dictionary<string, SimHubUdpView>(StringComparer.Ordinal);

        /// <summary>SimHub's port and forwards for a game code. Cached for five
        /// seconds: reading SimHub's settings is reflection, and this is asked
        /// whenever the listener is described. Never null.</summary>
        private SimHubUdpView SimHubUdpFor(string code)
        {
            if (string.IsNullOrEmpty(code)) return new SimHubUdpView();
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            lock (_simHubPortCache)
            {
                if (_simHubPortCache.TryGetValue(code, out var hit) && now - hit.At < System.Diagnostics.Stopwatch.Frequency * 5)
                    return hit;
            }
            var view = new SimHubUdpView { At = now };
            try
            {
                var game = SimHubGameUdp.FindGame(code);
                if (game != null)
                {
                    view.Port = SimHubGameUdp.ReadPort(game);
                    view.Forwards = SimHubGameUdp.ReadForwards(game);
                }
            }
            catch { view.Port = 0; view.Forwards = null; }
            lock (_simHubPortCache) _simHubPortCache[code] = view;
            return view;
        }

        /// <summary>SimHub's UDP port for a game code, or 0 when it cannot be read.</summary>
        private int SimHubPortFor(string code) => SimHubUdpFor(code).Port;

        // The profile whose loop was last logged, so the line is written once.
        private string _forzaLoopSkipLogged;

        /// <summary>The SimHub port a forward with no port of its own goes to
        /// for <paramref name="game"/>, or 0 for none.</summary>
        private int AutoSimHubForwardPort(string game, int listenPort)
        {
            string profile = ForzaPortProfileFor(game);
            AdjustAutoForwardProfile(game, ref profile);
            var simHub = SimHubUdpFor(profile);
            int port = simHub.Port;
            if (port < 1 || port > 65535 || port == listenPort) return 0;
            // SimHub already passes this game's packets on to the port the
            // plugin listens on: sending them back to SimHub would bounce every
            // packet between the two for good. Until 0.6.0 an empty forward
            // port forwarded nothing, so this is a setup that worked (SimHub's
            // own forward feeding the plugin, "Also forward to SimHub" ticked
            // with the port left empty) and must keep working after the update
            // (2026-12-24 audit).
            if (ForzaPortFix.ForwardsTo(simHub.Forwards, listenPort))
            {
                if (!string.Equals(_forzaLoopSkipLogged, profile, StringComparison.Ordinal))
                {
                    _forzaLoopSkipLogged = profile;
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] Not forwarding Forza telemetry to SimHub for '{profile}': SimHub already passes this game's packets "
                        + $"on to the plugin's port {listenPort}, and sending them back would loop.");
                }
                return 0;
            }
            return port;
        }

        /// <summary>For a game without a Forza profile of its own: the SimHub
        /// profile a forward to SimHub should use. Optional.</summary>
        partial void AdjustAutoForwardProfile(string game, ref string profile);

        /// <summary>The forward target as it applies to the active game:
        /// host and port (0 when nothing is forwarded).</summary>
        internal KeyValuePair<string, int> EffectiveForzaForward
        {
            get
            {
                var f = EffectiveForzaSettings(_activeGame);
                return f == null || !f.ForwardEnabled
                    ? new KeyValuePair<string, int>("", 0)
                    : new KeyValuePair<string, int>(f.ForwardHost, f.ForwardPort);
            }
        }

        /// <summary>The port the Forza listener uses for the active game.</summary>
        public int EffectiveForzaPort => EffectiveForzaSettings(_activeGame)?.Port ?? 0;

        /// <summary>The active game's own ports, for the panel line: the game's
        /// name, the port the plugin listens on and SimHub's port it passes
        /// packets on to. False when the active game uses the shared ports.</summary>
        internal bool TryGetActiveForzaGamePorts(out string gameName, out int port, out int simHubPort)
        {
            gameName = null; port = 0; simHubPort = 0;
            var e = ForzaGamePortsFor(_activeGame);
            if (e == null) return false;
            gameName = GameNames.Display(ForzaPortProfileFor(_activeGame));
            port = e.Port;
            simHubPort = e.SimHubPort;
            return true;
        }

        /// <summary>True when a Forza game looks to be up although its telemetry
        /// may reach nobody: SimHub reads it, SimHub sees its program running,
        /// or the port scan found its packets elsewhere. SimHub's own "running"
        /// follows the telemetry, so on its own it misses the very player whose
        /// game sends to a port nobody listens on.</summary>
        internal bool ForzaGameLooksUp
            => IsForzaRunning
               || (_gameProcessDetected && IsForzaGameName(_lastNamedGame))
               || DiscoveredAlternatePort > 0;

        // ---------- the scan's fix ----------

        /// <summary>Listen for the active Forza game on <paramref name="port"/>,
        /// the port the scan found its telemetry on, and pass every packet on to
        /// SimHub's own port. SimHub is left as it is. False when the active game
        /// has no Forza profile to keep the port under.</summary>
        internal bool AdoptForzaPortForActiveGame(int port)
        {
            string profile = ForzaPortProfileFor(_activeGame);
            if (profile == null || Settings?.Forza == null || port < 1 || port > 65535) return false;
            // The game sends to SimHub's own port for it (8000 by default), while
            // SimHub is not on that game yet. Taking that port as it is would
            // leave the two sharing it the moment SimHub switches to the game,
            // each getting half the packets. So SimHub moves to a free port, as
            // in the fix for a game whose telemetry SimHub already reads.
            if (SimHubPortFor(profile) == port)
            {
                var plan = PlanForzaPortFix(out _, out _);
                if (plan != null && plan.GamePort == port && string.Equals(plan.Profile, profile, StringComparison.Ordinal))
                    return ApplyForzaPortFix(plan);
            }
            if (Settings.Forza.GamePorts == null) Settings.Forza.GamePorts = new Dictionary<string, ForzaGamePorts>();
            Settings.Forza.GamePorts[profile] = new ForzaGamePorts { Port = port, SimHubPort = 0 };
            SimHub.Logging.Current.Info(
                $"[TF4ALL] Fix it for '{profile}': the game sends to port {port}; the plugin listens there and passes every packet on to SimHub's own port.");
            ApplyForzaSettings();   // saves, and rebuilds the listener on the new port
            return true;
        }

        // ---------- the fix ----------

        /// <summary>True when the Fix it button applies: Normal, the packets are
        /// reaching SimHub and not the plugin, and SimHub is on a Forza profile.
        /// Cheap enough for every panel refresh; the SimHub side is read when
        /// the button is pressed.</summary>
        internal bool CanOfferForzaPortFix
            => MasterMode == TrueforceMasterMode.Normal
               && !_forzaFixApplied
               && (_forzaOnSimHubFallback || ForzaViaSimHubForward)
               && ForzaFixProfile() != null;

        // Set once the fix has been applied in this run of the plugin. SimHub
        // reloads the game to finish, which starts a new instance; until then
        // a second press would plan from the port SimHub was just moved to and
        // move it again, leaving nobody on the port the game sends to
        // (2026-12-24 audit). Also covers a reload that could not be made.
        private volatile bool _forzaFixApplied;

        /// <summary>True while Forza's telemetry reaches the plugin the long
        /// way round: the game sends to SimHub and SimHub's own forwarding
        /// passes it on to the plugin's port. It works, but only while SimHub
        /// is on that game and forwarding, and the preferred route is the
        /// other one: the game to the plugin, the plugin on to SimHub (owner,
        /// 2026-12-24). The fix applies to it as it does to the fallback.</summary>
        internal bool ForzaViaSimHubForward
        {
            get
            {
                if (MasterMode != TrueforceMasterMode.Normal || _forzaOnSimHubFallback) return false;
                string game = _activeGame;
                string profile = ForzaFixProfile();
                if (profile == null || ForzaGamePortsFor(game) != null || !ForzaListenerHearsPackets) return false;
                int listen = EffectiveForzaPort;
                return listen > 0 && ForzaPortFix.ForwardsTo(SimHubUdpFor(profile).Forwards, listen);
            }
        }

        // SimHub's own Forza profile: the one whose port moves.
        private string ForzaFixProfile()
        {
            string sh = _lastNamedGame;   // SimHub's own code, as it reports it
            return IsForzaGameName(sh) ? sh : null;
        }

        internal enum ForzaPortFixProblem { None, NotApplicable, Unreadable, Loop, NoFreePort }

        /// <summary>What the fix would do, read from SimHub now.</summary>
        internal sealed class ForzaPortFixPlan
        {
            public string Profile;      // SimHub's game code ("FH5")
            public string GameName;     // its readable name
            public int    GamePort;     // the port the game sends to, SimHub's until now
            public int    SimHubPort;   // the free port SimHub moves to
            public object SimHubGame;   // SimHub's game object
        }

        /// <summary>Plan the fix for SimHub's current Forza profile. Reads only.
        /// Null with the reason when it cannot be done; for a loop,
        /// <paramref name="loopPort"/> is the port SimHub already forwards to.</summary>
        internal ForzaPortFixPlan PlanForzaPortFix(out ForzaPortFixProblem problem, out int loopPort)
        {
            loopPort = 0;
            string profile = ForzaFixProfile();
            if (Settings?.Forza == null || profile == null) { problem = ForzaPortFixProblem.NotApplicable; return null; }

            var game = SimHubGameUdp.FindGame(profile);
            int gamePort = game == null ? 0 : SimHubGameUdp.ReadPort(game);
            // Every target SimHub has set, the one aimed at its own port
            // included: SimHub leaves that one unused only while it points at
            // the port SimHub is on now (SimHubGameUdp.ReadForwardTargets).
            var forwards = game == null ? null : SimHubGameUdp.ReadForwardTargets(game);
            if (gamePort < 1 || gamePort > 65535 || forwards == null)
            {
                problem = ForzaPortFixProblem.Unreadable;
                return null;
            }
            // Already applied to this game: SimHub sits on the port the fix
            // moved it to. Planning again from there would move it once more.
            if (Settings.Forza.GamePorts != null
                && Settings.Forza.GamePorts.TryGetValue(profile, out var done) && done != null
                && (done.SimHubMovedToPort > 0 ? done.SimHubMovedToPort : done.SimHubPort) == gamePort)
            {
                problem = ForzaPortFixProblem.NotApplicable;
                return null;
            }
            // SimHub already passing this game's packets on to the port we would
            // take: our forward to SimHub and SimHub's forward to us would loop.
            if (ForzaPortFix.ForwardsTo(forwards, gamePort))
            {
                problem = ForzaPortFixProblem.Loop;
                loopPort = gamePort;
                return null;
            }

            var avoid = new List<int> { Settings.Forza.Port, EffectiveForzaPort };
            if (Settings.Forza.GamePorts != null)
                foreach (var kv in Settings.Forza.GamePorts)
                    if (kv.Value != null) { avoid.Add(kv.Value.Port); avoid.Add(kv.Value.SimHubPort); }
            // Nor a port SimHub forwards this game to on this machine: SimHub
            // would drop that forward the moment it sat on the port itself,
            // and whatever was listening there would lose its feed. Such a
            // port probes as free whenever its listener is closed.
            foreach (var t in forwards)
                if (t != null && (IPAddress.IsLoopback(t.Address) || t.Address.Equals(IPAddress.Any)))
                    avoid.Add(t.Port);
            int simHubPort = ForzaPortFix.PickSimHubPort(gamePort, avoid, UdpPortIsFree);
            if (simHubPort == 0) { problem = ForzaPortFixProblem.NoFreePort; return null; }

            problem = ForzaPortFixProblem.None;
            return new ForzaPortFixPlan
            {
                Profile    = profile,
                GameName   = GameNames.Display(profile),
                GamePort   = gamePort,
                SimHubPort = simHubPort,
                SimHubGame = game,
            };
        }

        // Nobody holds the port: an exclusive bind succeeds. SimHub's reader and
        // our listener both share theirs, so an exclusive bind fails on either.
        private static bool UdpPortIsFree(int port)
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.ExclusiveAddressUse = true;
                    s.Bind(new IPEndPoint(IPAddress.Any, port));
                    return true;
                }
            }
            catch { return false; }
        }

        /// <summary>Carry the plan out: our ports for the profile first (saved),
        /// then SimHub's port (saved in SimHub), then a reload of the game in
        /// SimHub so its reader moves. The reload restarts this plugin, which
        /// comes back listening on the game's port. False when SimHub refused
        /// (the reason goes to the log); nothing is left changed then.</summary>
        internal bool ApplyForzaPortFix(ForzaPortFixPlan plan)
        {
            if (plan == null || Settings?.Forza == null) return false;
            if (Settings.Forza.GamePorts == null) Settings.Forza.GamePorts = new Dictionary<string, ForzaGamePorts>();
            var map = Settings.Forza.GamePorts;
            map.TryGetValue(plan.Profile, out var previous);

            map[plan.Profile] = new ForzaGamePorts
            {
                Port = plan.GamePort, SimHubPort = plan.SimHubPort,
                SimHubWasOnPort = plan.GamePort, SimHubMovedToPort = plan.SimHubPort,
            };
            PersistSettingsCore();
            if (!SimHubGameUdp.WritePort(plan.SimHubGame, plan.SimHubPort, out string logReason))
            {
                if (previous != null) map[plan.Profile] = previous; else map.Remove(plan.Profile);
                PersistSettingsCore();
                SimHub.Logging.Current.Warn($"[TF4ALL] Forza port fix for '{plan.Profile}' not applied: {logReason}.");
                return false;
            }
            _forzaFixApplied = true;
            WriteSimHubPortMovesNote();
            SimHub.Logging.Current.Info(
                $"[TF4ALL] Forza port fix for '{plan.Profile}': the plugin takes port {plan.GamePort}, which the game "
                + $"sends to, and passes every packet on to SimHub, moved to port {plan.SimHubPort}. Reloading the game in SimHub.");
            ReloadSimHubGameLater(plan.SimHubGame, plan.GameName);
            return true;
        }

        // ---------- outside Normal: SimHub keeps its telemetry ----------
        //
        // The fix leaves SimHub depending on the plugin: the game sends to the
        // port the plugin took, and SimHub hears it only through the plugin's
        // forward. The listener is a Normal-mode thing, so with the plugin in
        // Lightsync only or Off (for that game or for every game) nobody
        // listened where the game sends: SimHub's dashboards and shakers lost
        // Forza, and so did the plugin's own rev lights in Lightsync only,
        // which draw from SimHub's data (2026-12-24 audit).
        //
        // So outside Normal, a game with ports of its own gets a relay: the
        // same listener class with nobody reading its frames, passing every
        // packet on to SimHub and doing nothing else. It touches neither the
        // wheel nor the effects. Only for a game the fix was applied to: a
        // game on the shared ports binds nothing outside Normal, as before.
        //
        // The relay and the Normal listener never hold the port together (they
        // would split the packets): every start of the Normal listener stops
        // the relay first, under the same lock, and the relay waits for the
        // listener to be gone before it binds.

        private ForzaUdpTelemetrySource _forzaRelay;   // _sourceSwapLock
        private string _forzaRelayKey;                 // _sourceSwapLock
        private long _forzaRelayCheckTicks;            // DataUpdate thread
        private bool _forzaRelayFailLogged;

        /// <summary>Once a second from DataUpdate: start, rebuild or stop the
        /// relay to match the mode, the game and its ports.</summary>
        private void UpdateForzaRelay()
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_forzaRelayCheckTicks != 0 && now - _forzaRelayCheckTicks < System.Diagnostics.Stopwatch.Frequency) return;
            _forzaRelayCheckTicks = now;
            // The usual case, without the lock: nothing running, nothing wanted.
            if (_forzaRelay == null
                && (MasterMode == TrueforceMasterMode.Normal || ForzaGamePortsFor(_activeGame) == null)) return;
            lock (_sourceSwapLock) ReconcileForzaRelayLocked();
        }

        private void ReconcileForzaRelayLocked()
        {
            string game = _activeGame;
            ForzaSettings cfg = null;
            IPEndPoint to = null;
            string key = null;
            if (_pipelineReady && !_shuttingDown && MasterMode != TrueforceMasterMode.Normal
                && _forzaUdp == null && ForzaGamePortsFor(game) != null)
            {
                cfg = EffectiveForzaSettings(game);
                to = BuildForzaForwardEndpoint(cfg);
                if (cfg != null && to != null) key = ForzaConfigKeyFor(game);
            }
            if (_forzaRelay != null && !string.Equals(key, _forzaRelayKey, StringComparison.Ordinal))
                StopForzaRelayLocked();
            if (string.IsNullOrEmpty(key) || _forzaRelay != null) return;
            try
            {
                var relay = new ForzaUdpTelemetrySource(cfg.Port, ParseIpOrAny(cfg.BindAddress), to)
                {
                    Logger = msg => SimHub.Logging.Current.Info($"[TF4ALL] {msg}"),
                };
                relay.GapBridge.Enabled = Settings.Forza.ForwardGapBridge;
                relay.Start();
                _forzaRelay = relay;
                _forzaRelayKey = key;
                _forzaRelayFailLogged = false;
                SimHub.Logging.Current.Info(
                    $"[TF4ALL] Forza relay for '{game}': the plugin is not in Normal, so it only passes the game's packets "
                    + $"from port {cfg.Port} on to SimHub at {to}. Nothing else reads them.");
            }
            catch (Exception ex)
            {
                if (_forzaRelayFailLogged) return;
                _forzaRelayFailLogged = true;
                SimHub.Logging.Current.Warn(
                    $"[TF4ALL] Forza relay for '{game}' could not listen on port {cfg.Port} ({ex.GetType().Name}): {ex.Message}. "
                    + "SimHub gets no Forza telemetry until the plugin is back in Normal.");
            }
        }

        /// <summary>Stop the relay. Call with _sourceSwapLock held.</summary>
        private void StopForzaRelayLocked()
        {
            var relay = _forzaRelay;
            if (relay == null) return;
            _forzaRelay = null;
            _forzaRelayKey = null;
            try { relay.Dispose(); } catch { }
            SimHub.Logging.Current.Info("[TF4ALL] Forza relay stopped.");
        }

        // ---------- for the uninstaller ----------
        //
        // With the plugin removed nothing passes the packets on, and SimHub,
        // still on the port the fix moved it to, would hear no Forza at all.
        // The uninstaller offers to put SimHub's port back, and it cannot read
        // the plugin's settings (one JSON document, in Pascal script), so the
        // moves are also kept as plain lines it can: "<SimHub game code>=<the
        // port SimHub was on>,<the port it was moved to>". Written whenever a
        // fix is applied and at every start, so it follows the settings.

        internal const string SimHubPortMovesFileName = "simhub-port-moves.txt";

        internal void WriteSimHubPortMovesNote()
        {
            try
            {
                string path = System.IO.Path.Combine(TfPaths.CommonRoot, BuiltinPresets.RootFolderName, SimHubPortMovesFileName);
                var lines = new List<string>();
                var map = Settings?.Forza?.GamePorts;
                if (map != null)
                    foreach (var kv in map)
                    {
                        var e = kv.Value;
                        if (string.IsNullOrEmpty(kv.Key) || e == null) continue;
                        // The ports of the move itself, not the section's
                        // editable ones. An entry from before those were kept
                        // apart holds the move in its two ports.
                        int wasOn = e.SimHubWasOnPort > 0 ? e.SimHubWasOnPort : e.Port;
                        int movedTo = e.SimHubMovedToPort > 0 ? e.SimHubMovedToPort : e.SimHubPort;
                        if (wasOn < 1 || wasOn > 65535 || movedTo < 1 || movedTo > 65535) continue;
                        // Game codes are short names such as "FH5"; anything else is not written.
                        bool plain = true;
                        foreach (char c in kv.Key) if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') { plain = false; break; }
                        if (plain) lines.Add(kv.Key + "=" + wasOn + "," + movedTo);
                    }
                if (lines.Count == 0)
                {
                    if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                    return;
                }
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllLines(path, lines, new System.Text.UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Info("[TF4ALL] The note of SimHub's moved ports (for the uninstaller) was not written: " + ex.Message);
            }
        }

        // From a fresh dispatcher turn: the reload restarts this plugin, so
        // nothing of ours may still be on the stack when it runs. When SimHub
        // cannot reload, both settings are saved already and the player is
        // told to reload the game (or restart SimHub) to finish.
        private void ReloadSimHubGameLater(object game, string gameName)
        {
            var app = Application.Current;
            if (app == null) return;
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_shuttingDown || SimHubGameUdp.Reload(game)) return;
                TrueforceDialog.Show(app.MainWindow, Loc.T("Plugin_ForzaPortReloadTitle"),
                    Loc.T("Plugin_ForzaPortReload"), DialogKind.Info);
            }), System.Windows.Threading.DispatcherPriority.Background);
        }
    }
}
