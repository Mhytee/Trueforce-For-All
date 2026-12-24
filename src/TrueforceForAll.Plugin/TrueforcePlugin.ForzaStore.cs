// The Microsoft Store copies of Forza run in an app container, and Windows
// keeps an app container from sending to this PC (loopback) unless the
// package is exempt. Such a player turns Data Out on, points it at the plugin
// and still gets nothing. The cure is one command, CheckNetIsolation
// LoopbackExempt, which needs administrator rights; the plugin offers to run
// it, and Windows asks the player first.
//
// The package names come from SimHub's own game registry (decompiled
// 2026-12-20). A Store copy of any other Forza gets the written steps instead.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        // The package family names, as SimHub's own game registry lists them,
        // by SimHub's game code.
        private static readonly string[][] StoreForzaPackages =
        {
            new[] { "FH6", "Microsoft.ForteBaseGame_8wekyb3d8bbwe" },    // Forza Horizon 6
            new[] { "FH5", "Microsoft.624F8B84B80_8wekyb3d8bbwe" },      // Forza Horizon 5
            new[] { "FH4", "Microsoft.SunriseBaseGame_8wekyb3d8bbwe" },  // Forza Horizon 4
            new[] { "FM8", "Microsoft.ForzaMotorsport_8wekyb3d8bbwe" },  // Forza Motorsport (2023)
            new[] { "FM7", "Microsoft.ApolloBaseGame_8wekyb3d8bbwe" },   // Forza Motorsport 7
        };

        private volatile string _storeForzaBlocked;
        private volatile string _storeForzaCheckedFor;
        private long _storeForzaCheckedAt;
        private int _storeForzaChecking;

        /// <summary>The Store package of the Forza SimHub is on that Windows
        /// still blocks from sending to this PC, or null. Refreshed in the
        /// background (at most every 30 seconds, and at once when SimHub's
        /// game changes) while the panel asks for it.
        ///
        /// Of the game SimHub is on, not of any Forza installed: checking the
        /// first package found gave a blocked Horizon 4 no button while an
        /// exempt Horizon 5 was installed, and blamed Windows for a Steam copy
        /// whenever some other Forza from the Store sat on the disk
        /// (2026-12-24 audit).</summary>
        internal string StoreForzaBlockedPackage
        {
            get
            {
                string code = ForzaFixProfile();
                long now = Stopwatch.GetTimestamp();
                bool stale = _storeForzaCheckedAt == 0 || now - _storeForzaCheckedAt > Stopwatch.Frequency * 30
                             || !string.Equals(code, _storeForzaCheckedFor, StringComparison.Ordinal);
                if (stale && Interlocked.CompareExchange(ref _storeForzaChecking, 1, 0) == 0)
                {
                    _storeForzaCheckedAt = now;
                    _storeForzaCheckedFor = code;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try { _storeForzaBlocked = FindBlockedStoreForza(code); }
                        catch { _storeForzaBlocked = null; }
                        finally { Interlocked.Exchange(ref _storeForzaChecking, 0); }
                    });
                }
                // An answer for another game is not this game's.
                return string.Equals(code, _storeForzaCheckedFor, StringComparison.Ordinal) ? _storeForzaBlocked : null;
            }
        }

        private static string FindBlockedStoreForza(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            string pfn = null;
            foreach (var pair in StoreForzaPackages)
                if (string.Equals(pair[0], code, StringComparison.Ordinal)) { pfn = pair[1]; break; }
            if (pfn == null) return null;
            string packages = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
            if (!Directory.Exists(Path.Combine(packages, pfn))) return null;
            // Already exempt: listed by "LoopbackExempt -s" (no rights needed to list).
            string listed = RunCheckNetIsolation("LoopbackExempt -s", elevated: false);
            if (listed != null && listed.IndexOf(pfn, StringComparison.OrdinalIgnoreCase) >= 0) return null;
            return pfn;
        }

        private static string RunCheckNetIsolation(string args, bool elevated)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "CheckNetIsolation.exe"), args)
            {
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            if (elevated)
            {
                psi.UseShellExecute = true;   // the elevation prompt needs the shell
                psi.Verb = "runas";
            }
            else
            {
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
            }
            using (var p = Process.Start(psi))
            {
                if (p == null) return null;
                string output = elevated ? "" : p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                return elevated ? (p.HasExited && p.ExitCode == 0 ? "ok" : null) : output;
            }
        }

        /// <summary>Ask Windows to let the Store copy of Forza send to this PC.
        /// Windows shows its administrator prompt first. Runs in the background;
        /// the result goes to the log, and the banner follows on its own.</summary>
        internal void AllowStoreForzaLoopback()
        {
            string pfn = _storeForzaBlocked;
            if (pfn == null) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    bool ok = RunCheckNetIsolation("LoopbackExempt -a -n=" + pfn, elevated: true) != null;
                    SimHub.Logging.Current.Info(ok
                        ? $"[TF4ALL] Windows now lets {pfn} send telemetry to this PC. If nothing arrives yet, restart the game."
                        : $"[TF4ALL] Windows did not add the loopback exemption for {pfn}.");
                    if (ok) _storeForzaBlocked = null;
                }
                catch (Exception ex)
                {
                    // Declining the prompt lands here (the operation was cancelled by the user).
                    SimHub.Logging.Current.Info($"[TF4ALL] The loopback exemption for {pfn} was not added: {ex.Message}");
                }
                finally { _storeForzaCheckedAt = 0; }
            });
        }
    }
}
