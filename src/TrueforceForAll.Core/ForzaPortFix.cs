// The pure decisions behind the Forza port fix (the plugin's "Fix it" button):
// which port SimHub moves to, and whether a forward SimHub already makes would
// turn the new route into a loop. The SimHub side (reading and writing its
// game settings) lives in the plugin; this part has no SimHub reference so it
// can be tested.
//
// The fix: a game sends Forza Data Out packets to port X, where SimHub
// listens, so the plugin never sees them. The plugin takes X over, SimHub
// moves to a free port Y, and the plugin passes every packet on to Y.

using System;
using System.Collections.Generic;
using System.Net;

namespace TrueforceForAll.Core
{
    public static class ForzaPortFix
    {
        /// <summary>How far above the game's port the search for SimHub's new
        /// port goes. SimHub's own convention puts a forward on its port + 1,
        /// so the first candidates sit where a SimHub user would look.</summary>
        public const int SearchSpan = 50;

        /// <summary>The port SimHub moves to: the first of gamePort + 1 ..
        /// gamePort + SearchSpan (wrapping below 1024 back to 1024) that is not
        /// in <paramref name="avoid"/> and that <paramref name="isFree"/> says
        /// nobody holds. 0 when none is.</summary>
        public static int PickSimHubPort(int gamePort, IEnumerable<int> avoid, Func<int, bool> isFree)
        {
            if (gamePort < 1 || gamePort > 65535 || isFree == null) return 0;
            var skip = new HashSet<int>(avoid ?? Array.Empty<int>()) { gamePort };
            for (int i = 1; i <= SearchSpan; i++)
            {
                int p = gamePort + i;
                if (p > 65535) p = 1024 + (p - 65536);
                if (p < 1 || skip.Contains(p)) continue;
                bool free;
                try { free = isFree(p); } catch { free = false; }
                if (free) return p;
            }
            return 0;
        }

        /// <summary>True when one of SimHub's forward targets lands on this
        /// machine at <paramref name="port"/> (a loopback address, or the
        /// any-address). Taking that port over would bounce every packet
        /// between the plugin and SimHub.</summary>
        public static bool ForwardsTo(IEnumerable<IPEndPoint> targets, int port)
        {
            if (targets == null) return false;
            foreach (var t in targets)
            {
                if (t == null || t.Port != port) continue;
                if (IPAddress.IsLoopback(t.Address) || t.Address.Equals(IPAddress.Any)) return true;
            }
            return false;
        }
    }
}
