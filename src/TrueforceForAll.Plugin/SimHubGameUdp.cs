// Reading and moving the UDP port SimHub listens on for one game, for the
// Forza port fix (TrueforcePlugin.ForzaPorts.cs).
//
// SimHub has no plugin API for this. These are the steps its own game settings
// take (read from SimHub 9.13.11 by decompiling, 2026-12-20):
//   - Each game's port is SupportedGameManager.CurrentReader.CurrentUdpPort,
//     backed by its saved GameSettings.UDPPort. Writing it is what the port
//     field in SimHub's game dialog does.
//   - The running reader does not follow that by itself. When SimHub applies
//     settings and finds the live reader's port differs from the saved one, it
//     reloads the game (MainWindow.ChangeGame), which builds a fresh reader on
//     the saved port and restarts every plugin, this one included.
//     SupportedGameManager.ActivateGame(true) reaches the same ChangeGame.
//     SimHub never sets the live reader's port in place: that setter calls
//     Debugger.Break() on a reader already bound, so neither do we.
//   - Configuration.SaveSettings() (internal) writes the settings now rather
//     than at exit, so a crash before exit cannot undo the move.
//
// Everything is reflection by name: a SimHub update that moves any of it makes
// the calls report failure and the caller changes nothing. Call on the UI
// thread: the game objects back SimHub's game list view.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Reflection;

namespace TrueforceForAll.Plugin
{
    internal static class SimHubGameUdp
    {
        private const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static Type ConfigurationType
            => typeof(SimHub.Plugins.PluginManager).Assembly.GetType("SimHub.Plugins.Configuration");

        /// <summary>SimHub's game object for a game code ("FH5"), or null.</summary>
        internal static object FindGame(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            try
            {
                var get = ConfigurationType?.GetMethod("GetGamesSnapshot", AnyStatic, null, Type.EmptyTypes, null);
                if (!(get?.Invoke(null, null) is IEnumerable games)) return null;
                foreach (var g in games)
                {
                    var c = g?.GetType().GetProperty("Code", AnyInstance)?.GetValue(g) as string;
                    if (string.Equals(c, code, StringComparison.Ordinal)) return g;
                }
            }
            catch { }
            return null;
        }

        private static object ReaderOf(object game)
        {
            try { return game?.GetType().GetProperty("CurrentReader", AnyInstance)?.GetValue(game); }
            catch { return null; }
        }

        /// <summary>The port SimHub listens on for this game (its saved
        /// setting, or the game's default), or 0 when it cannot be read or the
        /// game is not a UDP game.</summary>
        internal static int ReadPort(object game)
        {
            try
            {
                var r = ReaderOf(game);
                var v = r?.GetType().GetProperty("CurrentUdpPort", AnyInstance)?.GetValue(r);
                return v is int p ? p : 0;
            }
            catch { return 0; }
        }

        /// <summary>Where SimHub passes this game's packets on to, as it would
        /// set them up on the next reload, or null when that cannot be read.</summary>
        internal static List<IPEndPoint> ReadForwards(object game)
        {
            try
            {
                var r = ReaderOf(game);
                var get = r?.GetType().GetMethod("GetUdpForwards", AnyInstance, null, Type.EmptyTypes, null);
                return get?.Invoke(r, null) as List<IPEndPoint>;
            }
            catch { return null; }
        }

        /// <summary>Every forward target SimHub has set for this game while its
        /// forwarding is on, INCLUDING one aimed at SimHub's own port on this
        /// machine. <see cref="ReadForwards"/> leaves that one out, because
        /// SimHub drops it; but it is only dropped while it points at
        /// SimHub's CURRENT port. Move SimHub and it comes alive, so a port
        /// move has to see the unfiltered list (2026-12-24 audit). Empty when
        /// forwarding is off; null when it cannot be read.</summary>
        internal static List<IPEndPoint> ReadForwardTargets(object game)
        {
            try
            {
                var r = ReaderOf(game);
                if (r == null) return null;
                var rt = r.GetType();
                var active = rt.GetProperty("UdpForwardActive", AnyInstance)?.GetValue(r);
                var result = new List<IPEndPoint>();
                if (!(active is bool on)) return null;
                if (!on) return result;

                var port = rt.GetProperty("CurrentUdpForwardPort", AnyInstance)?.GetValue(r);
                var ip = rt.GetProperty("CurrentUdpForwardIpAddress", AnyInstance)?.GetValue(r) as IPAddress;
                if (port is int p && p > 0 && p <= 65535 && ip != null) result.Add(new IPEndPoint(ip, p));

                var settings = rt.GetProperty("GameSettings", AnyInstance)?.GetValue(r);
                var extra = settings?.GetType().GetProperty("AddictionnalUDPRedirects", AnyInstance)?.GetValue(settings) as IEnumerable;
                if (extra != null)
                    foreach (var item in extra)
                    {
                        if (item == null) continue;
                        var it = item.GetType();
                        var ep = it.GetProperty("UDPForwardPort", AnyInstance)?.GetValue(item);
                        var eip = it.GetProperty("UDPForwardIpAddress", AnyInstance)?.GetValue(item) as IPAddress;
                        if (ep is int q && q > 0 && q <= 65535 && eip != null) result.Add(new IPEndPoint(eip, q));
                    }
                return result;
            }
            catch { return null; }
        }

        /// <summary>Save <paramref name="port"/> as SimHub's port for this game
        /// and write SimHub's settings. Takes effect on the next reload
        /// (<see cref="Reload"/>). False when it could not, with the reason for
        /// the log.</summary>
        internal static bool WritePort(object game, int port, out string logReason)
        {
            logReason = null;
            try
            {
                var r = ReaderOf(game);
                var prop = r?.GetType().GetProperty("CurrentUdpPort", AnyInstance);
                var save = ConfigurationType?.GetMethod("SaveSettings", AnyStatic, null, Type.EmptyTypes, null);
                if (prop == null || !prop.CanWrite || save == null)
                {
                    logReason = "SimHub's game settings changed shape";
                    return false;
                }
                prop.SetValue(r, port);
                if (ReadPort(game) != port)
                {
                    logReason = "SimHub kept its old port";
                    return false;
                }
                try { save.Invoke(null, null); }
                catch (Exception ex)
                {
                    // Applied in memory and saved at exit anyway; only a crash
                    // before then would lose it. Worth the log line, not a failure.
                    SimHub.Logging.Current.Warn("[TF4ALL] SimHub's settings save after the port change failed: " + Inner(ex).Message);
                }
                return true;
            }
            catch (Exception ex)
            {
                logReason = Inner(ex).Message;
                return false;
            }
        }

        /// <summary>Reload the game in SimHub so its reader binds the saved
        /// port. SimHub restarts every plugin to do it, this one included, so
        /// call it last and from a fresh dispatcher turn. False when the call
        /// could not be made.</summary>
        internal static bool Reload(object game)
        {
            try
            {
                var activate = game?.GetType().GetMethod("ActivateGame", AnyInstance, null, new[] { typeof(bool) }, null);
                if (activate == null) return false;
                activate.Invoke(game, new object[] { true });   // forceReset: reload even though it is the active game
                return true;
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] Reloading the game in SimHub failed: " + Inner(ex).Message);
                return false;
            }
        }

        private static Exception Inner(Exception ex)
            => ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
    }
}
