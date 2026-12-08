// What happened on this PC today, as a handful of yes/no facts, for the
// anonymous usage ping. It answers the two questions the 2026-12-06 analysis
// could not: why a new install is never seen again after its first day (did
// the wheel stream open, did a game send data, did the wheel ever receive a
// haptic, did the FFB tap capture), and why an install stays on an old version
// (did the update check succeed, did it find an update, was the panel where
// the update button lives ever opened).
//
// Every fact only moves one way within a UTC day: a flag goes from false to
// true, the update result climbs failed < current < available, and the tap
// state stops changing once it has captured. So the set of distinct states a
// day can pass through is small and bounded, which is what lets the plugin
// send a fresh report each time the state changes without any rate limit of
// its own. A new UTC day starts from nothing.
//
// No free text, nothing from the user, nothing about the machine: fixed keys,
// booleans, two short enums, and three event lighting counts sent as bands
// that only climb (2026-12-07). The server re-checks every key and value.
//
// Pure and thread-agnostic (the caller locks), so it lives in Core where the
// test project can reach it.

using System;
using System.Text;

namespace TrueforceForAll.Core
{
    public sealed class UsageHealth
    {
        // Wire values. The server accepts exactly these, so they are a format,
        // not labels: never rename one without a migration.
        public const string UpdFailed    = "failed";
        public const string UpdCurrent   = "current";
        public const string UpdAvailable = "available";
        public const string TapTapping   = "tapping";

        /// <summary>The tap states the server accepts. Everything else the tap
        /// can say (Stopped, or a state added later) is not reported.</summary>
        public static readonly string[] TapValues =
            { "notinstalled", "simhubnotadmin", "needsadmin", "nowheelfound", "error", TapTapping };

        public string Day    { get; private set; }
        public bool   Stream { get; private set; }   // the haptic stream to the wheel was running
        public bool   Game   { get; private set; }   // a game's process was detected
        public bool   Data   { get; private set; }   // that game was sending telemetry to SimHub
        public bool   Fx     { get; private set; }   // the wheel received a non-silent haptic sample
        public bool   Panel  { get; private set; }   // the plugin's settings panel was on screen
        public string Tap    { get; private set; }   // FFB tap state, null when it never started
        public string Upd    { get; private set; }   // update check result, null when none finished

        // Event lighting's cost to the wheel's storage today (owner, 2026-12-07):
        // whether the wheel writes a value that did not change cannot be seen from
        // the PC, so how often real drivers make it save decides how much that
        // matters. Each is a band (CountBands), counted since SimHub started or
        // since the UTC day began, whichever is later; the server keeps the higher
        // band across a day's restarts, so a value is the busiest run of the day.
        public string EvSave   { get; private set; }  // saves of a slot, estimated from the quiet gaps
        public string EvSwitch { get; private set; }  // pattern switches over a built-in sweep
        public string EvHold   { get; private set; }  // hold-off re-selects of the pattern already showing

        // The running counts at the start of the day, so a SimHub left running past
        // midnight reports the new day from zero.
        private long _baseSave, _baseSwitch, _baseHold;
        private bool _seenDay;

        /// <summary>The bands a count is reported in, lowest first. Wire values:
        /// the server accepts exactly these and keeps the higher of two.</summary>
        public static readonly string[] CountBands =
            { "1-2", "3-10", "11-30", "31-100", "101-300", "301-1000", "1001+" };

        /// <summary>The band for a count, or null for none at all.</summary>
        public static string CountBand(long n)
        {
            if (n <= 0) return null;
            if (n <= 2) return CountBands[0];
            if (n <= 10) return CountBands[1];
            if (n <= 30) return CountBands[2];
            if (n <= 100) return CountBands[3];
            if (n <= 300) return CountBands[4];
            if (n <= 1000) return CountBands[5];
            return CountBands[6];
        }

        /// <summary>Fold in one observation. Returns true when the reported
        /// state changed (including the reset at a new UTC day), so the caller
        /// knows a report is due.</summary>
        /// <param name="evSaves">Event lighting's running count since SimHub
        /// started: estimated slot saves. Likewise the next two: sweep
        /// switches and hold-off re-selects. Only ever grow.</param>
        public bool Observe(string utcDay, bool stream, bool game, bool data, bool fx,
                            bool panel, string tap, string upd,
                            long evSaves = 0, long evSwitches = 0, long evHolds = 0)
        {
            if (string.IsNullOrEmpty(utcDay)) return false;
            string before = ToJson();
            bool newDay = !string.Equals(utcDay, Day, StringComparison.Ordinal);
            if (newDay)
            {
                Day = utcDay;
                Stream = Game = Data = Fx = Panel = false;
                Tap = null;
                Upd = null;
                EvSave = EvSwitch = EvHold = null;
                // The first observation of a run is a new day too, and its counts
                // are what that run had done before it was first sampled, which is
                // today's. Only a real change of day starts the counts again.
                bool midnight = _seenDay;
                _baseSave   = midnight ? evSaves    : 0;
                _baseSwitch = midnight ? evSwitches : 0;
                _baseHold   = midnight ? evHolds    : 0;
                _seenDay = true;
            }
            Stream |= stream;
            Game   |= game;
            Data   |= data;
            Fx     |= fx;
            Panel  |= panel;

            string t = NormalizeTap(tap);
            // Once the tap has captured today, that is the answer for the day: a
            // later stop (the game closed) is not a failure.
            if (t != null && Tap != TapTapping) Tap = t;

            if (UpdRank(upd) > UpdRank(Upd)) Upd = upd;

            // A band only climbs within a day, whatever count arrives.
            EvSave   = HigherBand(EvSave,   CountBand(evSaves    - _baseSave));
            EvSwitch = HigherBand(EvSwitch, CountBand(evSwitches - _baseSwitch));
            EvHold   = HigherBand(EvHold,   CountBand(evHolds    - _baseHold));

            return newDay || !string.Equals(before, ToJson(), StringComparison.Ordinal);
        }

        private static string HigherBand(string a, string b)
            => Array.IndexOf(CountBands, b) > Array.IndexOf(CountBands, a) ? b : a;

        /// <summary>Compact JSON object, fixed key order, only the facts that are
        /// true or known. "{}" when nothing has happened yet today.</summary>
        public string ToJson()
        {
            var sb = new StringBuilder("{");
            void Flag(string k, bool v)
            {
                if (!v) return;
                if (sb.Length > 1) sb.Append(',');
                sb.Append('"').Append(k).Append("\":true");
            }
            void Str(string k, string v)
            {
                if (v == null) return;
                if (sb.Length > 1) sb.Append(',');
                sb.Append('"').Append(k).Append("\":\"").Append(v).Append('"');
            }
            Flag("stream", Stream);
            Flag("game",   Game);
            Flag("data",   Data);
            Flag("fx",     Fx);
            Flag("panel",  Panel);
            Str("tap", Tap);
            Str("upd", Upd);
            Str("evsave",   EvSave);
            Str("evswitch", EvSwitch);
            Str("evhold",   EvHold);
            return sb.Append('}').ToString();
        }

        /// <summary>The tap state as its wire value, or null for Stopped and for
        /// anything the server would not accept. Takes the enum's name so Core's
        /// UsbPcapFfbTap.TapStatusKind maps without this class depending on it.</summary>
        public static string NormalizeTap(string kindName)
        {
            if (string.IsNullOrEmpty(kindName)) return null;
            string v = kindName.Trim().ToLowerInvariant();
            foreach (var ok in TapValues)
                if (v == ok) return ok;
            return null;
        }

        private static int UpdRank(string v)
        {
            switch (v)
            {
                case UpdFailed:    return 1;
                case UpdCurrent:   return 2;
                case UpdAvailable: return 3;
                default:           return 0;
            }
        }
    }
}
