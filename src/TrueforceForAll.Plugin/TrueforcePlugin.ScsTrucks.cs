// Truck identity for Euro Truck Simulator 2 and American Truck Simulator.
//
// SimHub's SCS reader (ETS2Reader.ETS2ManagerV2, which ATSManagerV2 inherits
// unchanged) returns null from GD_CarModel and never overrides GD_CarId, so
// GameManagerBase falls back to its "DC__<timestamp>" placeholder. That value
// changes only when the game restarts, NOT when the truck changes, so before
// this file every truck in a session shared one id and the next session got a
// new one: per-truck presets, car facts, engine pins and community lookups
// could never resolve, and the built-in truck table had nothing to key on.
//
// The truck's real identity is in the raw sample SimHub hands us (see
// ScsTruckTelemetry): the SDK's internal truck id, limited to identifier
// characters and dots and never localized, so it is stable across sessions,
// machines and game languages. Brand and Name are for display and follow the
// in-game language.

using System;
using GameReaderCommon;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        /// <summary>SimHub's GameName for the two SCS truck games. Both run
        /// on the same reader and the same SDK, so everything truck-specific
        /// keys on this one check.</summary>
        internal static bool IsScsTruckGame(string gameName)
        {
            return string.Equals(gameName, "ETS2", StringComparison.Ordinal)
                || string.Equals(gameName, "ATS", StringComparison.Ordinal);
        }

        /// <summary>The game's own display name for the active truck, for the
        /// car-name cascade. Refreshed only when the truck id changes.</summary>
        private volatile string _scsTruckDisplayName;
        private string _scsTruckIdSeen;

        /// <summary>The SDK's internal id for the truck being driven, without
        /// its "vehicle." prefix (for example "kenworth.w900"), or null when
        /// there is no truck yet (menus, game not running) or the reader's
        /// layout is not the one we know. Also refreshes
        /// <see cref="_scsTruckDisplayName"/> on a change, and logs each new
        /// truck once so a player's log shows what we keyed on.</summary>
        private string ReadScsTruckId(GameData data)
        {
            object raw;
            try { raw = data?.NewData?.GetRawDataObject(); }
            catch { return null; }
            if (!ScsTruckTelemetry.TryReadIdentity(raw, out string rawId, out string brand, out string name))
                return null;
            rawId = rawId.Trim();
            // The SDK reports the truck's unit name, "vehicle.kenworth.w900" (seen in a real
            // ATS 1.62 dump). The prefix is the same for every vehicle, so it is dropped: the
            // key is the def folder name ("kenworth.w900") whether or not a build includes it.
            string id = rawId.StartsWith("vehicle.", StringComparison.Ordinal)
                ? rawId.Substring("vehicle.".Length) : rawId;
            if (id.Length == 0) return null;

            if (!string.Equals(id, _scsTruckIdSeen, StringComparison.Ordinal))
            {
                _scsTruckIdSeen = id;
                brand = brand?.Trim();
                name = name?.Trim();
                _scsTruckDisplayName = ComposeScsTruckName(brand, name);
                try
                {
                    SimHub.Logging.Current.Info("[TF4ALL] " + (_activeGame ?? "SCS")
                        + " truck: id='" + rawId + "' brand='" + (brand ?? "")
                        + "' name='" + (name ?? "") + "'");
                }
                catch { }
            }
            return id;
        }

        /// <summary>"Scania" + "S" reads as "Scania S". Some trucks, mods
        /// especially, already carry the brand in the name; those are left
        /// alone rather than doubled.</summary>
        private static string ComposeScsTruckName(string brand, string name)
        {
            if (string.IsNullOrEmpty(name)) return string.IsNullOrEmpty(brand) ? null : brand;
            if (string.IsNullOrEmpty(brand)
                || name.StartsWith(brand, StringComparison.OrdinalIgnoreCase))
                return name;
            return brand + " " + name;
        }
    }
}
