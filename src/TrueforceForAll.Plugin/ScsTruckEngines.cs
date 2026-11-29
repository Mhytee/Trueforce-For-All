// Built-in engine table for the SCS truck games: Euro Truck Simulator 2 and
// American Truck Simulator.
//
// Keys are the SDK truck id with its "vehicle." prefix dropped, which is the
// game's own def/vehicle/truck/<id> folder name (TrueforcePlugin.ScsTrucks.cs
// reads it from SimHub's raw sample; SimHub itself reports no car for either
// game). Mod trucks carry their own ids and fall through to the generic
// even-fire six, which is what nearly every real truck is anyway.
//
// Sources (2026-11-29), game data rather than marketing copy:
//   ETS2 1.62.1: vanilla engine .sii copies in DevilDogTG/ETS2.Mods.DriveDogs.Economy
//     (src/def/vehicle/truck/<id>/engine), ids cross-checked against
//     Carsmaniac/paintjob-packer (vehicles/ets/scs).
//   ATS 1.62.2: the game's def extract in IDeserveToBeWrited/defATS
//     (dlc_<pkg>/def/vehicle/truck/<id>/engine and dlc_rt_ford/def/vehicle/car).
//   Runtime id shape: a real ATS 1.62 SDK dump reports "id":"vehicle.kenworth.w900".
//
// ONE ENGINE PER TRUCK. The SDK's truck config has no engine attribute, so a
// truck sold with both an inline-6 and a V8 cannot be told apart at runtime.
// Owner's call (2026-11-29): V8 where the V8 is a whole engine range (the four
// Scanias) or the six is not offered at all (the 2009 Actros, V6 or V8); the
// inline-6 where the V8 is a single top option (the Euro 5 MAN TGX, one V8 of
// seven engines). A player running the other engine overrides it once per
// truck, and the override sticks now that trucks have stable ids. Each
// affected row says what the alternative is.

using System;
using System.Collections.Generic;
using TrueforceForAll.Plugin.Effects;

namespace TrueforceForAll.Plugin
{
    internal static class ScsTruckEngines
    {
        private const EngineConfig I6 = EngineConfig.Inline;
        private const EngineConfig V8 = EngineConfig.V8CrossPlane;

        private static BuiltinCarSpec Six(string name) => new BuiltinCarSpec(6, electric: false, config: I6, displayName: name);
        private static BuiltinCarSpec Eight(string name) => new BuiltinCarSpec(8, electric: false, config: V8, displayName: name);
        private static BuiltinCarSpec Ev(string name) => new BuiltinCarSpec(0, electric: true, config: EngineConfig.Auto, displayName: name);

        public static readonly IReadOnlyDictionary<string, BuiltinCarSpec> Ets2
            = new Dictionary<string, BuiltinCarSpec>(StringComparer.OrdinalIgnoreCase)
        {
            // DAF: PACCAR MX inline-6 throughout.
            ["daf.xf"]              = Six("DAF XF105"),                     // PACCAR MX 12.9L
            ["daf.xf_euro6"]        = Six("DAF XF Euro 6"),                 // MX-11 10.8L, MX-13 12.9L
            ["daf.2021"]            = Six("DAF XF / XG / XG+ (2021)"),      // MX-11, MX-13
            ["daf.xd"]              = Six("DAF XD"),                        // MX-11 10.8L
            ["daf.xf_electric"]     = Ev("DAF XF Electric"),                // PACCAR EX-D2

            // Iveco: Cursor inline-6 throughout.
            ["iveco.stralis"]       = Six("Iveco Stralis"),                 // Cursor 8 / 10 / 13
            ["iveco.hiway"]         = Six("Iveco Stralis Hi-Way"),          // Cursor 9 / 11 / 13
            ["iveco.sway"]          = Six("Iveco S-Way"),                   // X-Cursor 13 12.9L

            // MAN.
            ["man.tgx"]             = Six("MAN TGX (Euro 5)"),              // D2066 / D2676 inline-6; alt: D2868 16.2L 90° V8 (680 hp, the one V8 of seven)
            ["man.tgx_euro6"]       = Six("MAN TGX Euro 6"),                // D1556 / D2066 / D2676 / D3876
            ["man.tgx_2020"]        = Six("MAN TGX (2020)"),                // D1556 / D2676 / D3876

            // Mercedes-Benz.
            ["mercedes.actros"]     = Eight("Mercedes-Benz Actros (2009)"), // OM 542 15.93L V8; alt: OM 541 11.95L V6 (no inline-6 offered)
            ["mercedes.actros2014"] = Six("Mercedes-Benz New Actros"),      // OM 471 12.8L, OM 473 15.6L

            // Renault.
            ["renault.magnum"]      = Six("Renault Magnum"),                // DXi13 12.8L
            ["renault.premium"]     = Six("Renault Premium"),               // DXi11 10.8L
            ["renault.t"]           = Six("Renault T"),                     // DTI 11, DTI 13, DE13 TC
            ["renault.etech_t"]     = Ev("Renault E-Tech T"),

            // Scania: every diesel model offers the DC16 V8 (firing order 1-5-4-2-6-3-7-8).
            ["scania.r"]            = Eight("Scania R (2009)"),             // DC16 V8; alt: DC12 / DC13 inline-6
            ["scania.streamline"]   = Eight("Scania Streamline"),           // DC16 V8; alt: DC12 / DC13 inline-6
            ["scania.r_2016"]       = Eight("Scania R (2016)"),             // DC16 16.4L V8; alt: DC13 12.7L inline-6
            ["scania.s_2016"]       = Eight("Scania S"),                    // DC16 16.4L V8; alt: DC13 12.7L inline-6
            ["scania.s_2024e"]      = Ev("Scania S BEV"),

            // Volvo: D13 / D16 / D17 inline-6 throughout.
            ["volvo.fh16"]          = Six("Volvo FH16 (2009)"),             // D13C, D16G
            ["volvo.fh16_2012"]     = Six("Volvo FH (2012)"),               // D13C, D13K, D16G
            ["volvo.fh_2021"]       = Six("Volvo FH (2021)"),               // D13K, D16K
            ["volvo.fh_2024"]       = Six("Volvo FH (2024)"),               // D13, D13 TC, D17
        };

        public static readonly IReadOnlyDictionary<string, BuiltinCarSpec> Ats
            = new Dictionary<string, BuiltinCarSpec>(StringComparer.OrdinalIgnoreCase)
        {
            // Every ATS diesel is an inline-6: Cummins ISX/X12/X15, PACCAR MX-13,
            // Cat C15, Detroit DD13/15/16, Volvo D11/13/16, Mack MP7/MP8,
            // Navistar A26, International S13.
            ["kenworth.t680"]             = Six("Kenworth T680"),
            ["kenworth.t680_2022"]        = Six("Kenworth T680 (2022)"),
            ["kenworth.w900"]             = Six("Kenworth W900"),
            ["peterbilt.579"]             = Six("Peterbilt 579"),
            ["peterbilt.389"]             = Six("Peterbilt 389"),
            ["volvo.vnl"]                 = Six("Volvo VNL (2014)"),
            ["volvo.vnl2018"]             = Six("Volvo VNL (2018)"),
            ["volvo.vnl2025"]             = Six("Volvo VNL (2025)"),
            ["volvo.vnr_e"]               = Ev("Volvo VNR Electric"),
            ["intnational.lonestar"]      = Six("International LoneStar"),   // "intnational" is the game's own spelling
            ["intnational.lt"]            = Six("International LT"),
            ["intnational.9900i"]         = Six("International 9900i"),
            ["mack.anthem"]               = Six("Mack Anthem"),
            ["mack.pinnacle"]             = Six("Mack Pinnacle"),
            ["freightliner.cascadia2019"] = Six("Freightliner Cascadia (2019)"),
            ["freightliner.cascadia2024"] = Six("Freightliner Cascadia (2024)"),
            ["westernstar.49x"]           = Six("Western Star 49X"),
            ["westernstar.57x"]           = Six("Western Star 57X"),
            ["westernstar.5700xe"]        = Six("Western Star 5700XE"),

            // Road Trip: Ford Car Pack. These live under def/vehicle/car, not
            // truck; that the SDK reports them as "vehicle.<id>" like the trucks
            // is likely but unconfirmed. A wrong guess here just never matches.
            ["ford.bronco_24"]   = new BuiltinCarSpec(6, electric: false, config: EngineConfig.V60, displayName: "Ford Bronco (2024)"), // 2.7L EcoBoost 60° V6
            ["ford.f150_23"]     = Eight("Ford F-150 (2023)"),           // 5.0L Coyote V8
            ["ford.mustang_67"]  = Eight("Ford Mustang (1967)"),         // 289 ci V8
            ["ford.victoria_06"] = Eight("Ford Crown Victoria (2006)"),  // 4.6L Modular V8
        };
    }
}
