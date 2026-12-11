// Dash remote bridge: exposes plugin state as SimHub properties and
// registers dash-triggerable actions so a DashStudio dashboard (served to
// a phone/tablet by SimHub's web dash server) can control TF4ALL while
// driving. Scope (owner-decided, 2026-07-20): master gain, audio capture
// gain, per-effect enable + gain, and the two feel-relevant car facts
// (engine layout, redline). Presets and car names stay desktop-only.
//
// Mechanics:
//  - Properties register via AttachDelegate and surface as
//    "TrueforcePlugin.Dash.*" (PluginManager prepends the class name).
//    Getters are polled on demand by SimHub; anything that walks the
//    car-facts store is served from a 500 ms snapshot cache instead of
//    resolving per poll.
//  - Actions register via AddAction and fire from dash ButtonItems'
//    TriggerAction ("TrueforcePlugin.DashFxEngineToggle"). AddAction
//    entries are deliberately NOT hardware-bindable (see the
//    AddInputMapping comment in Init); the two existing MasterGainUp/Down
//    input mappings stay for controller binding.
//  - Mutations follow the settings panel's write path: EnsureSectionDraft
//    (car-scoped edit lands in the car override, not the global),
//    mutate the ActiveXxx POCO, ApplyActiveCarOverride() to push live,
//    PersistSettings() (same immediate-persist choice as
//    NudgeMasterGain). Enabled/Gain are primitives read lock-free by the
//    render thread, so cross-thread writes are safe (TelemetryEffect
//    thread model).
//  - Car-fact edits reuse the headless store commits
//    (SaveActiveVariantUserEngine / SaveActiveVariantUserRedline) and
//    submit to the community ONLY on the silent fast path
//    (AutoSubmitCarFacts + CommunityEnabled). Any case the desktop would
//    resolve with a dialog (consent ask, limiter-suspect redline) saves
//    locally and skips the submit; the desktop flows remain the place
//    where dialogs happen. Redline shares ride a quiet-window debounce
//    (DashScheduleRedlineShare) so a burst of stepper taps submits only
//    the value the user settled on.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SimHub.Plugins;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin.Effects;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public sealed partial class TrueforcePlugin
    {
        /// <summary>Raised after any dash-remote mutation so an open
        /// SettingsControl can re-pull values (its sliders otherwise show
        /// stale state until the next reload). The home Feedback tile needs
        /// nothing: it polls on a 1 s timer.</summary>
        public event Action DashRemoteChanged;

        // Keypad / overlay state for the dash's engine-layout picker and the
        // shared numeric keypad. Written on SimHub's action-trigger thread,
        // read on the property-poll thread; strings are reference-atomic so
        // torn reads are impossible and eventual consistency is fine here.
        private volatile string _dashOverlay = "";        // "" | "layout" | "keypad" | "presets"
        // On-screen keyboard (Dash.Overlay == "kbd"). The numeric keypad next
        // to this one covers gains and the redline; a car name is the one fact
        // on the dash that needs letters, and without this it could only be
        // changed at the PC.
        private volatile string _dashKbdEntry = "";
        private volatile string _dashKbdTitle = "";
        private volatile string _dashKbdTarget = "";
        // Sticky rather than one-shot, because model names run in blocks of
        // capitals and a shift that dropped after every letter would mean
        // three presses to type GT3. Starts OFF.
        private volatile bool _dashKbdCaps = false;
        private const int DashKbdMaxLen = 40;
        // Where the next character lands. Without it the only edit possible
        // was deleting back to the mistake and retyping the rest, which on a
        // forty character name means retyping most of it to fix a letter.
        private volatile int _dashKbdCaret;

        private volatile string _dashKeypadEntry = "";    // digits being typed
        // What the keypad edits when SET is pressed: "master" | "audio" |
        // "redline" | "fx:<Key>" (a _dashFx table key) | "modeb:<Key>" (a
        // _dashModeB table key). The title doubles as the
        // validation-feedback line: SET with a bad value swaps it for a
        // specific error (with the field's range), and the next keypress
        // restores the base title.
        private volatile string _dashKeypadTarget = "";
        private volatile string _dashKeypadTitle = "";
        private volatile string _dashKeypadBaseTitle = "";
        private float _dashKeypadMin, _dashKeypadMax;   // valid range for the open session

        // Active tab for the dash's tab-bar navigation (screen indices:
        // 0=Home, 1=Car facts, 2=Effects, 3=Presets, 4=Visualizer,
        // 5=Tele-FFB). Every dash screen gates its ScreenEnabledExpression
        // on Dash.Tab, so the plugin owns which screen shows and the tab
        // bar is the only navigation. Replaces screen swiping: the web
        // viewer fires ButtonItems on touch-down and swallows the gesture,
        // so on a button-dense screen starting a swipe kept triggering
        // whatever the finger landed on without ever changing screen. With
        // exactly one screen enabled, SimHub's swipe/NextScreen is inert.
        // Seeded at Init from Settings (DashLastTab or DashDefaultTab per
        // the remember-last-tab pref); tab taps write back DashLastTab.
        private const int DashTabCount = 7;
        private volatile int _dashTab;

        // Tab-bar SLOT indirection so users can hide and reorder tabs from
        // the Settings tab. The djson's six slots are position-fixed; each
        // binds its label / visibility / highlight to Dash.TabSlot<i>.* and
        // fires DashTabSlotSelect<i>, and the plugin maps slots to screens
        // here. _dashTabSlots = enabled screen indices in display order
        // (never empty; sanitizer falls back to Drive). Volatile reference
        // swap: rebuilt on the UI/action thread, read per property poll.
        // Index-matched with RemoteDashTabNames in SettingsControl; add a
        // screen to one and it goes in the other.
        private static readonly string[] DashTabNames =
            { "GAINS", "CAR FACTS", "EFFECTS", "PRESETS", "VISUALIZER", "TELE-FFB", "DRIVE" };
        // Factory display order: Drive leads (it is the while-driving screen),
        // then Home, and Tele-FFB sits between Effects and Presets. An empty
        // stored DashTabOrder resolves to exactly this. NOTE an existing
        // install keeps its saved order and picks Drive up at the END, since
        // the sanitizer appends unknown-to-the-stored-list tabs rather than
        // reordering what the user chose.
        private static readonly int[] DashTabFactoryOrder = { 6, 0, 1, 4, 2, 5, 3 };
        // Tabs a fresh install starts with switched OFF. Gains is here
        // because the Drive tab's own gains box covers it, so the tab is a
        // duplicate for most people; it is one checkbox away in Settings.
        // Applied ONLY when the user has never touched the tab editor (an
        // empty DashTabOrder), so nobody's existing layout is rearranged by
        // an update, and an empty disabled list still means "all on" for
        // anyone who has configured tabs. It cannot be a default on the
        // settings field itself: see project-settings-json-append-landmine.
        private static readonly int[] DashTabFactoryDisabled = { 0 };
        private volatile int[] _dashTabSlots = new int[0];

        // ------------------------------------------------------------------
        // Drive screen: four corner boxes around the gear readout. The dash
        // emits EVERY content widget into EVERY slot and shows one, gated on
        // Dash.Drive.Slot<i>; the plugin just publishes which key each slot
        // holds. That keeps swapping instant (no dash regeneration) at the
        // cost of item count, which is why the scope option renders a reduced
        // column count in a box rather than the full Visualizer trace.
        // Everything except CarFacts and Scope binds to SimHub's own game
        // properties, so no telemetry is plumbed through this plugin for it.
        // ------------------------------------------------------------------
        // Damage is deliberately absent: no shipped SimHub dashboard binds a
        // damage property, so the names are unverified, and Forza's damage
        // model is thin anyway. A relative (drivers ahead / behind) box is the
        // obvious next option: PersistantTrackerPlugin.DriverAhead_NN_* and
        // DriverBehind_NN_* carry it without the obsolete leaderboard item.
        // Sorted by LABEL, with Empty pinned last: it is the absence of a
        // choice rather than one of them, so it does not belong in the E's.
        // Keys and labels are index-matched, and the on-dash picker indexes
        // a tile straight into these, so all three lists move together.
        internal static readonly string[] DashDriveContentKeys =
            { "CarFacts", "Damage", "Friction", "Fuel", "GCircle", "Home",
              "Inputs", "Delta", "Presets", "Radar", "Relative",
              "TyreTemps", "TyreWear", "Scope", "None" };
        // Friendly labels for the Settings-tab pickers, index-matched above.
        internal static string[] DashDriveContentLabels =>
            new[]{ Loc.T("Settings_CarFacts"), Loc.T("DashRemote_Damage"), Loc.T("DashRemote_FrictionCircle"), Loc.T("DashRemote_Fuel"), Loc.T("DashRemote_GCircle"),
                  Loc.T("Settings_Gains"), Loc.T("DashRemote_Inputs"), Loc.T("DashRemote_LapTimes"), Loc.T("Presets_PresetsTab_Header"), Loc.T("DashRemote_Radar"),
                  Loc.T("DashRemote_Relative"), Loc.T("DashRemote_TireTemps"), Loc.T("DashRemote_TireWear"), Loc.T("Settings_Visualizer"), Loc.T("DashRemote_Empty") };
        // Slot order: top-left, top-right, bottom-left, bottom-right. The
        // bottom pair is what a phone sees when two-row layout is off, so the
        // two most useful boxes live there.
        private static readonly string[] DashDriveFactorySlots =
            { "CarFacts", "TyreTemps", "Scope", "Friction" };
        internal const int DashDriveSlotCount = 4;
        // Which box the on-dash picker is editing. Set when it opens, read
        // by the picker's title and by every tile it offers.
        private volatile int _dashDriveEditSlot;
        // Cached sanitized slots, refreshed alongside the tab slot map so the
        // property getters never re-walk settings per poll.
        private volatile string[] _dashDriveSlots = (string[])DashDriveFactorySlots.Clone();

        // Content keys a game NEVER reports, comma-wrapped so the dash can
        // test one with a plain indexOf(",Key,"). The wrapping is what stops
        // a substring match; without it "Radar" would also be found inside a
        // hypothetical "RadarRange".
        //
        // The bar for an entry here is high, and deliberately so: this is the
        // list that takes a box AWAY from someone, and a wrong entry is worse
        // than no entry. "The game does not report it", not "there is nothing
        // to show right now". A gap we have not confirmed simply stays off
        // the list, and the box keeps its own "this game does not report it"
        // notice for the cases we cannot know in advance.
        //
        // Horizon: no opponents in the packet, no damage, no tyre wear (those
        // fields exist but stay zero), and a fuel level pinned at 100%, which
        // is worse than missing because it reads like a real number.
        //
        // Lap timing is DELIBERATELY NOT HERE any more. Horizon was listed as
        // having none, and it does report lap times in races (confirmed on a
        // wheel, 2026-08-06); it is free roam that has nothing to time. That
        // fails this list's own bar, which is "the game does not report it"
        // rather than "there is nothing to show right now". So it goes to the
        // learner instead, which is the half of this system built for exactly
        // that shape: a player who only ever free-roams stops being offered it
        // after enough driving, and one race is enough to earn it back.
        // Motorsport (FM7/FM8) is deliberately absent: its fuel and lap
        // reporting are unconfirmed, so nothing of its is greyed out.
        private const string HorizonGaps = ",Damage,Fuel,Radar,Relative,TyreWear,";
        private static readonly Dictionary<string, string> DashUnsupportedByGame =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "FH4", HorizonGaps },
                { "FH5", HorizonGaps },
                { "FH6", HorizonGaps },
            };

        // The boxes we can learn about by watching. A game that reports one of
        // these reports it early and in every session, so never having seen it
        // after a decent amount of driving is real evidence. The rest of the
        // gated boxes are not learnable and rely on the table above.
        private static readonly string[] DashLearnableKeys =
            { "Delta", "Friction", "Fuel", "TyreTemps", "TyreWear" };
        // How long a game has to be DRIVEN before absence counts as evidence.
        // Ten minutes is far past the point where a game that reports tyre
        // temperatures has reported them, and short enough that a Horizon
        // player is not waiting a week for the picker to tell them the truth.
        private const int DashCapLearnSeconds = 600;
        // Flush cadence. The learner runs per frame and settings writes hit
        // the disk, so evidence is banked in memory and written in batches.
        private const double DashCapFlushSeconds = 60;

        // SimHub's fuel-unit setting, mirrored off NewData.FuelUnit. False
        // (litres) until a frame says otherwise, which is also the right
        // answer for a user who never touched the setting.
        private volatile bool _simHubFuelGallons;
        // SimHub's own litres-to-gallons ratio, copied deliberately rather
        // than rounded: matching its arithmetic is the whole point, so our
        // tank and its Fuel property can never read differently. US gallons.
        private const float LitresToGallons = 0.264172f;

        /// <summary>The Farming Simulator tank in whatever unit SimHub is
        /// set to, or -1 when not reported. Only a LIQUID tank converts: an
        /// electric machine's kWh and a methane machine's kg are not volumes
        /// and have no gallon reading, so they pass through untouched.</summary>
        private float DashFsFuelLevel()
        {
            var fs = _fsPipeSource;
            float lvl = fs?.FuelLevel ?? -1f;
            if (lvl < 0f) return -1f;
            return _simHubFuelGallons && fs.FuelUnit == "L" ? lvl * LitresToGallons : lvl;
        }

        /// <summary>The label for that number, moving with it.</summary>
        private string DashFsFuelUnit()
        {
            string unit = _fsPipeSource?.FuelUnit ?? "L";
            return _simHubFuelGallons && unit == "L" ? "gal" : unit;
        }

        private string _capGame;
        private readonly HashSet<string> _capSeenRun = new HashSet<string>(StringComparer.Ordinal);
        private double _capSec;
        private double _capUnflushedSec;
        private int _capLastTick;
        // What the dash reads. Rebuilt on a game change and after each flush
        // rather than per poll, since it only changes when one of those does.
        private volatile string _dashUnsupported = "";

        /// <summary>The comma-wrapped content keys the running game never
        /// reports: the hand-written table, plus anything learnable this game
        /// has never produced in enough driving to judge. Empty for a game
        /// with no known gaps, and for no game at all, so an unknown title
        /// greys out nothing.</summary>
        private string DashUnsupportedFor(string game)
        {
            if (string.IsNullOrEmpty(game)) return "";
            string curated = DashUnsupportedByGame.TryGetValue(game, out var gaps) ? gaps : "";
            var s = Settings;
            if (s == null) return curated;
            int driven = 0;
            if (s.DashDriveDrivenSec != null) s.DashDriveDrivenSec.TryGetValue(game, out driven);
            driven += (int)_capUnflushedSec;
            if (driven < DashCapLearnSeconds) return curated;

            string seen = "";
            if (s.DashDriveSeen != null && s.DashDriveSeen.TryGetValue(game, out var sv) && sv != null) seen = sv;
            var sb = new System.Text.StringBuilder(curated.Length == 0 ? "," : curated);
            foreach (var k in DashLearnableKeys)
            {
                if (seen.IndexOf("," + k + ",", StringComparison.Ordinal) >= 0) continue;
                if (_capSeenRun.Contains(k)) continue;                     // seen this run, not banked yet
                // Slip is our own frame data and its latch can flip between
                // learner passes; honor it directly so a game already driven
                // 10+ minutes pre-update is never greyed while slip flows.
                if (k == "Friction" && _dashSlipSeen) continue;
                if (sb.ToString().IndexOf("," + k + ",", StringComparison.Ordinal) >= 0) continue;
                sb.Append(k).Append(",");
            }
            return sb.Length <= 1 ? "" : sb.ToString();
        }

        /// <summary>Republish what the running game cannot do. Cheap, but not
        /// per-poll cheap, so it runs when the answer can actually change: a
        /// game change, and each time learned evidence is banked.</summary>
        internal void RecomputeDashUnsupported()
        {
            _dashUnsupported = DashUnsupportedFor(_activeGame);
        }

        /// <summary>Watch what the game actually reports, so the picker can
        /// tell a box this title cannot fill from one that simply has nothing
        /// to show right now. Per frame, allocation-free on the common path
        /// (everything already seen, nothing to bank).</summary>
        internal void DashLearnCapabilities(GameReaderCommon.GameData data)
        {
            var s = Settings;
            var nd = data?.NewData;
            // SimHub's own fuel-unit preference rides every frame as the
            // enum name ("Liters" / "Gallons"). Latched here, AHEAD of the
            // learner's early returns, because the fuel box needs it even in
            // states the learner skips (no settings yet, game just gone).
            if (nd != null && !string.IsNullOrEmpty(nd.FuelUnit))
                _simHubFuelGallons =
                    nd.FuelUnit.IndexOf("Gallon", StringComparison.OrdinalIgnoreCase) >= 0;
            string game = _activeGame;
            if (s == null || nd == null || string.IsNullOrEmpty(game)) { _capLastTick = 0; return; }
            if (!string.Equals(game, _capGame, StringComparison.Ordinal))
            {
                DashFlushCapabilities();
                _capGame = game;
                _capSeenRun.Clear();
                _capSec = 0; _capUnflushedSec = 0; _capLastTick = 0;
                _dashSlipSeen = false;   // the new game earns its own latch
                _axleFeedSeen = false; _axleFeedFrames = 0;
                // The focus feature re-arms per game: one title's identification
                // must not license releasing the wheel in an unrecognised next one.
                ResetGameFocusIdentification();
            }

            // Driving time only. A car sitting in the pits reports no lap
            // time and no wear however long you leave it there, and counting
            // that would teach us the game reports neither.
            int now = Environment.TickCount;
            if (nd.SpeedKmh > 20)
            {
                if (_capLastTick != 0)
                {
                    int dt = unchecked(now - _capLastTick);
                    // A negative or huge step is a wrapped tick count or a
                    // stalled feed, not elapsed driving.
                    if (dt > 0 && dt < 2000) { _capSec += dt / 1000.0; _capUnflushedSec += dt / 1000.0; }
                }
                _capLastTick = now;
            }
            else _capLastTick = 0;

            var fz = ForzaUdpSource?.DashExtras;
            if (!_capSeenRun.Contains("TyreTemps")
                && (nd.TyreTemperatureFrontLeft > 0 || (fz?.TireTempFL ?? 0f) > 0))
                _capSeenRun.Add("TyreTemps");
            if (!_capSeenRun.Contains("TyreWear")
                && (nd.TyreWearFrontLeft > 0 || (fz?.HasWear == true && (fz?.TireWearFL ?? 0f) > 0)))
                _capSeenRun.Add("TyreWear");
            if (!_capSeenRun.Contains("Fuel")
                && (nd.MaxFuel > 0 || (fz?.FuelFraction ?? 0f) > 0
                    || (_fsPipeSource?.FuelPercent ?? -1f) >= 0f))
                _capSeenRun.Add("Fuel");
            // Lap timing, not a lap DELTA: a running lap clock is the proof
            // that the game times laps at all, and it is there from the moment
            // you leave the pits rather than after a reference lap exists.
            if (!_capSeenRun.Contains("Delta") && nd.CurrentLapTime.TotalSeconds > 0)
                _capSeenRun.Add("Delta");
            // Slip rollups are our own frame data, not SimHub's: the stash
            // latch in DispatchFrame is the sighting.
            if (!_capSeenRun.Contains("Friction") && _dashSlipSeen)
                _capSeenRun.Add("Friction");

            if (_capUnflushedSec >= DashCapFlushSeconds) DashFlushCapabilities();
        }

        /// <summary>Bank this run's evidence into settings. Merges rather than
        /// replaces: what a game was seen to report is never unlearned.</summary>
        internal void DashFlushCapabilities()
        {
            var s = Settings;
            if (s == null || string.IsNullOrEmpty(_capGame)) return;
            if (_capSeenRun.Count == 0 && _capSec < 1) return;
            try
            {
                if (s.DashDriveSeen == null) s.DashDriveSeen = new Dictionary<string, string>();
                if (s.DashDriveDrivenSec == null) s.DashDriveDrivenSec = new Dictionary<string, int>();

                s.DashDriveSeen.TryGetValue(_capGame, out var seen);
                if (string.IsNullOrEmpty(seen)) seen = ",";
                bool changed = false;
                foreach (var k in _capSeenRun)
                {
                    if (seen.IndexOf("," + k + ",", StringComparison.Ordinal) >= 0) continue;
                    seen += k + ",";
                    changed = true;
                }
                if (changed) s.DashDriveSeen[_capGame] = seen;

                if (_capSec >= 1)
                {
                    s.DashDriveDrivenSec.TryGetValue(_capGame, out var had);
                    s.DashDriveDrivenSec[_capGame] = had + (int)_capSec;
                    changed = true;
                }
                _capSec = 0; _capUnflushedSec = 0;
                if (changed)
                {
                    PersistSettings();
                    RecomputeDashUnsupported();
                }
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] Banking game capabilities failed: " + ex.Message);
            }
        }

        /// <summary>The stored slot list in force right now: the running
        /// game's own when per-game layouts are on and that game has one,
        /// otherwise the shared list. A game with no entry deliberately reads
        /// the shared one rather than the factory defaults, so switching to a
        /// title you have never set up lands on the layout you were already
        /// using instead of resetting the dash under you.</summary>
        private List<string> ActiveDashDriveSlotList()
        {
            var s = Settings;
            if (s == null) return null;
            if (s.DashDriveSlotsPerGame && s.DashDriveSlotsByGame != null
                && !string.IsNullOrEmpty(_activeGame)
                && s.DashDriveSlotsByGame.TryGetValue(_activeGame, out var per)
                && per != null && per.Count > 0)
                return per;
            return s.DashDriveSlots;
        }

        /// <summary>Store a new set of four slots where the current mode says
        /// they belong: the running game's entry with per-game layouts on, the
        /// shared list otherwise. With no game running there is nothing to key
        /// against, so those changes go to the shared list even when per-game
        /// is on. Callers persist; this only decides the destination.</summary>
        internal void SetDashDriveSlots(IList<string> slots)
        {
            var s = Settings;
            if (s == null || slots == null) return;
            var list = new List<string>(slots);
            if (s.DashDriveSlotsPerGame && !string.IsNullOrEmpty(_activeGame))
            {
                if (s.DashDriveSlotsByGame == null)
                    s.DashDriveSlotsByGame = new Dictionary<string, List<string>>();
                s.DashDriveSlotsByGame[_activeGame] = list;
            }
            else s.DashDriveSlots = list;
        }

        /// <summary>The four Drive-screen slot contents, sanitized: an unknown
        /// or missing entry falls back to that slot's factory default, so an
        /// empty stored list is exactly the shipped layout.</summary>
        internal string[] GetDashDriveSlots()
        {
            var outp = new string[DashDriveSlotCount];
            var stored = ActiveDashDriveSlotList();
            for (int i = 0; i < DashDriveSlotCount; i++)
            {
                string v = stored != null && i < stored.Count ? stored[i] : null;
                // Lap times merged into Lap delta, so anyone already using it
                // lands on the box that absorbed it rather than being reset to
                // a factory default with nothing to do with their choice.
                if (v == "LapTimes") v = "Delta";
                outp[i] = !string.IsNullOrEmpty(v)
                          && Array.IndexOf(DashDriveContentKeys, v) >= 0
                    ? v
                    : DashDriveFactorySlots[i];
            }
            return outp;
        }

        /// <summary>Full tab order (screen indices, disabled tabs included),
        /// sanitized. Shared by the dash slot map and the Settings-tab
        /// editor. Unknown indices drop; tabs the stored list doesn't know
        /// (empty list, or a tab added by an update) append at the end in
        /// factory order. Dedupe keeps the LAST occurrence deliberately:
        /// Json.NET's Auto ObjectCreationHandling appends a stored array
        /// onto a pre-initialized list, so a list corrupted by the old
        /// non-empty default reads factory-prefix + user-order-suffix, and
        /// last-wins recovers the user's order instead of the prefix.</summary>
        internal List<int> GetDashTabFullOrder()
        {
            var order = new List<int>(DashTabCount);
            var seen = new HashSet<int>();
            var stored = Settings?.DashTabOrder;
            if (stored != null)
                for (int i = stored.Count - 1; i >= 0; i--)
                {
                    int t = stored[i];
                    if (t >= 0 && t < DashTabCount && seen.Add(t)) order.Add(t);
                }
            order.Reverse();
            foreach (int t in DashTabFactoryOrder)
                if (seen.Add(t)) order.Add(t);
            return order;
        }

        /// <summary>Which tabs are switched off right now. A stored order is
        /// the signal that the user has been through the tab editor, so from
        /// then on their disabled list is taken literally, empty included.
        /// Before that they are on factory settings and get the factory set.
        /// Shared with the Settings editor so both agree on what is off.</summary>
        internal List<int> DashEffectiveDisabledTabs()
        {
            var stored = Settings?.DashTabsDisabled;
            if (stored != null && stored.Count > 0) return new List<int>(stored);
            bool configured = Settings?.DashTabOrder != null && Settings.DashTabOrder.Count > 0;
            return configured ? new List<int>() : new List<int>(DashTabFactoryDisabled);
        }

        /// <summary>Rebuild the slot map from settings. Called at Init, by
        /// the Settings-tab editor after any layout change, and by the
        /// restore/import/account-switch paths that rewrite the layout; if
        /// the current tab just got disabled, snaps to the first enabled
        /// one.</summary>
        internal void RefreshDashTabSlots()
        {
            // Drive-screen box assignments ride the same refresh, so every
            // caller that reacts to a settings change (editor, restore,
            // import, account switch) picks both up.
            _dashDriveSlots = GetDashDriveSlots();
            var order = GetDashTabFullOrder();
            var disabled = DashEffectiveDisabledTabs();
            if (disabled.Count > 0)
                order.RemoveAll(t => disabled.Contains(t));
            if (order.Count == 0) order.Add(0);   // hand-edited file disabled everything
            _dashTabSlots = order.ToArray();
            if (Array.IndexOf(_dashTabSlots, _dashTab) < 0)
            {
                // The snap is a forced navigation: drop any open overlay
                // exactly like DashSelectTab does, else an overlay whose
                // members live only on the now-disabled screen strands with
                // every button on the dash hidden (dead remote until a
                // SimHub restart).
                _dashTab = _dashTabSlots[0];
                _dashOverlay = "";
                _dashPresetScope = "";
            }
        }

        // Live RPM for the rev strip, stashed per frame in DispatchFrame.
        // The strip's percent uses OUR effective redline (user pin >
        // community > telemetry > estimate), which is the whole point: on
        // Forza a generic SimHub rev bar keys off the limiter, not the
        // redline start.
        private volatile float _dashLiveRpm;
        // Gear + speed for the Drive tab, stashed from the same frame.
        private volatile string _dashLiveGear = "";
        private volatile float _dashLiveSpeedKmh;

        // Axle slip rollups off the live frame, for the friction circle.
        // Written on the telemetry thread in DispatchFrame; the stamp gates
        // staleness so the dot parks at center when frames stop. There is
        // deliberately NO measured-g fallback: without slip a "friction
        // circle" is just the g circle normalized to a guess, and the dash
        // already has the real g circle one box over. Games without slip
        // data have the box declared unsupported instead (the SlipOn latch
        // below for the box's own notice, the capability learner for the
        // picker).
        private volatile float _dashSlipFront;
        private volatile float _dashSlipRear;
        private volatile int   _dashSlipStampMs;
        // Latched per game run: rollups seen once = this game reports slip.
        // The live half of the friction box's data test. A latch rather
        // than freshness so a pause or a pit stop cannot flap the box into
        // its "not reported" notice mid-session.
        private volatile bool _dashSlipSeen;

        // Can the LIVE source feed AxleSlipEffect? It needs FrontGrip01 and
        // RearGrip01, which only exist where a source publishes per-tire quads
        // (Forza, AC, the CSV reader) or the axle rollups directly (Farming Sim).
        // Anything running through SimHub's generic reader has neither, so the
        // effect is inert there: iRacing and Wreckfest both, and the panel used
        // to name those one at a time and still miss the next one.
        //
        // Verdict is DELAYED rather than instant, and defaults to "yes". Hiding
        // a section the moment a game starts, before any frame has arrived, then
        // showing it again a second later would be worse than a short wait, so
        // absence has to be demonstrated over a few seconds of frames.
        private volatile bool _axleFeedSeen;
        private int _axleFeedFrames;
        private const int AxleFeedVerdictFrames = 300;   // ~5 s at 60 Hz

        /// <summary>True while axle slip could still work here: either the pair
        /// of rollups has been seen this game run, or not enough frames have
        /// arrived yet to say it never will.</summary>
        public bool AxleSlipFeedable
        {
            get { return _axleFeedSeen || _axleFeedFrames < AxleFeedVerdictFrames; }
        }
        // Display lag state: -1 = re-seed on next sample.
        private const int   DashSlipFreshMs = 700;
        private const float DashSlipUiTauS  = 0.12f;
        private float _dashSlipEma = -1f;
        private int   _dashSlipEmaTick;

        // ---------- themes ----------
        // A theme is a PALETTE, not a layout: the dashboard binds its
        // structural colors to these, so switching one repaints every
        // screen live with no reload. Semantic colors (green for good, red
        // for trouble) are deliberately NOT themed, because a theme that
        // can turn a warning green is a theme that can lie.
        //
        // Adding one is a row here plus a row in DashThemeNames. Nothing in
        // the dashboard generator needs to know it exists.
        internal sealed class DashTheme
        {
            public string Name, Bg, Card, CardEdge, Sub, Btn, BtnEdge, Tile, TileOn;
            // Three accents for the idle card's ambient art. Not used for
            // anything that carries meaning, so a theme is free to be loud
            // here without a loud theme being able to misreport anything.
            public string Accent1, Accent2, Accent3;

            // The three text tones are the SAME in every theme, and are
            // read-only so that a palette cannot set them. A warm grey under
            // Ember and a green one under Forest read as the dashboard being
            // tinted rather than themed, and nearly every value on screen is
            // text, so that tint lands on everything at once. Color belongs
            // in the outlines, the tiles and the idle art, all of which a
            // theme still owns.
            public string Text => "#FFF4F4F4";
            public string Muted => "#FFA0A0A0";
            // The faintest readable tone. The visualizer lanes are not here
            // either: amber is the game's force and purple is Trueforce, the
            // legend says so, and theming the swatch alone made the key
            // disagree with the line it was keying.
            public string Dim => "#FF6E6E6E";
            // Hairlines: ring outlines, tick marks, rev sockets. Far darker
            // than the faint-text tone because they are not read, only
            // sensed. They shared a key with faint text until text went
            // neutral, which would have brightened every one of them.
            public string Line => "#FF3C3F44";
        }

        // Idle patterns that were tried and dropped. Every pattern on the card
        // is gated on its own name, so a setting still pointing at a retired
        // one shows an empty card rather than falling back to anything: the
        // dash has no way to know the name is stale. Resolving it here fixes
        // it for someone who never opens the settings tab.
        private static readonly string[] RetiredIdleStyles =
            { "Rain", "Orbit", "Spiral", "Warp", "Bloom" };

        private string LiveIdleStyle()
        {
            string s = Settings?.DashIdleStyle;
            if (string.IsNullOrEmpty(s)) return "Topo";
            foreach (string gone in RetiredIdleStyles)
                if (string.Equals(s, gone, StringComparison.OrdinalIgnoreCase)) return "Topo";
            return s;
        }

        internal static readonly DashTheme[] DashThemes =
        {
            // Color lives in the OUTLINES, the tiles and the idle art. It
            // is deliberately absent from the ground and from the text: a
            // theme that tints those looks washed rather than styled, and
            // less clean than the plain ones it was meant to beat. The text
            // tones are not even fields here, so this cannot drift back.
            new DashTheme {
                Name = "Midnight", Bg = "#FF000000", Card = "#00FFFFFF", CardEdge = "#FF5C6478",
                Sub = "#FF0E0E10", Btn = "#FF1C1C20", BtnEdge = "#FF3A4150",
                Tile = "#FF141414", TileOn = "#FF23503A",
                Accent1 = "#FF3D7FC4", Accent2 = "#FF35A98A", Accent3 = "#FF7A55C0" },
            new DashTheme {
                Name = "Slate", Bg = "#FF101216", Card = "#FF1B1F27", CardEdge = "#00FFFFFF",
                Sub = "#FF232936", Btn = "#FF232936", BtnEdge = "#00FFFFFF",
                Tile = "#FF232936", TileOn = "#FF23503A",
                Accent1 = "#FF3D6FB5", Accent2 = "#FF37D67A", Accent3 = "#FF5A6478" },
            new DashTheme {
                Name = "Carbon", Bg = "#FF0A0B0D", Card = "#FF141619", CardEdge = "#FF6E7684",
                Sub = "#FF101216", Btn = "#FF1E222A", BtnEdge = "#FF4A5262",
                Tile = "#FF1E222A", TileOn = "#FF3A4450",
                Accent1 = "#FF7E8899", Accent2 = "#FF5C6674", Accent3 = "#FF98A2B3" },
            new DashTheme {
                Name = "Blueprint", Bg = "#FF04070C", Card = "#00FFFFFF", CardEdge = "#FF35A7E8",
                Sub = "#FF0A1119", Btn = "#FF0E1620", BtnEdge = "#FF2C7DA8",
                Tile = "#FF0E1620", TileOn = "#FF124E6B",
                Accent1 = "#FF35A7E8", Accent2 = "#FF57D0F0", Accent3 = "#FF1F6E9E" },
            new DashTheme {
                Name = "Ember", Bg = "#FF090706", Card = "#00FFFFFF", CardEdge = "#FFE8642A",
                Sub = "#FF150F0C", Btn = "#FF1C1512", BtnEdge = "#FFA8501F",
                Tile = "#FF1C1512", TileOn = "#FF6B3110",
                Accent1 = "#FFE8642A", Accent2 = "#FFFFA23D", Accent3 = "#FFC42020" },
            new DashTheme {
                Name = "Neon", Bg = "#FF06060A", Card = "#00FFFFFF", CardEdge = "#FFC63BFF",
                Sub = "#FF0E0E16", Btn = "#FF15151F", BtnEdge = "#FF8A2FB4",
                Tile = "#FF15151F", TileOn = "#FF4A1F66",
                Accent1 = "#FFC63BFF", Accent2 = "#FF2BE0FF", Accent3 = "#FFFF3DA6" },
            new DashTheme {
                Name = "Forest", Bg = "#FF050806", Card = "#00FFFFFF", CardEdge = "#FF3FBF6A",
                Sub = "#FF0C120E", Btn = "#FF111A14", BtnEdge = "#FF2A8049",
                Tile = "#FF111A14", TileOn = "#FF1F5C38",
                Accent1 = "#FF3FBF6A", Accent2 = "#FF8FE04A", Accent3 = "#FF1F7A5A" },
            new DashTheme {
                Name = "Mono", Bg = "#FF000000", Card = "#00FFFFFF", CardEdge = "#FFFFFFFF",
                Sub = "#FF121212", Btn = "#FF1C1C1C", BtnEdge = "#FFCFCFCF",
                Tile = "#FF1C1C1C", TileOn = "#FF4A4A4A",
                Accent1 = "#FFFFFFFF", Accent2 = "#FFB4B4B4", Accent3 = "#FF6E6E6E" },
        };

        internal static string[] DashThemeNames()
        {
            var n = new string[DashThemes.Length];
            for (int i = 0; i < DashThemes.Length; i++) n[i] = DashThemes[i].Name;
            return n;
        }

        /// <summary>The selected theme, or the first one when the stored name
        /// is unknown: a dashboard with no palette is an unreadable dashboard,
        /// so this never returns null.</summary>
        internal DashTheme ActiveDashTheme()
        {
            string want = Settings?.DashTheme;
            if (!string.IsNullOrEmpty(want))
                foreach (var t in DashThemes)
                    if (string.Equals(t.Name, want, StringComparison.OrdinalIgnoreCase)) return t;
            return DashThemes[0];
        }

        // ---------- radar ----------
        // Opponents carry RelativeCoordinatesToPlayer, a PointF already in
        // the player's own frame, plus a length in metres. SimHub's own
        // SpotterCarLeft/Right is a bare yes or no with no distance in it,
        // and its radar item colors every opponent alike, so both the dot
        // colors and the proximity warning are worked out here.
        internal const int   RadarDots   = 8;
        internal const float RadarRangeM = 40f;   // the rim
        internal const float RadarMidM   = 20f;   // white becomes yellow
        internal const float RadarNearM  = 8f;    // yellow becomes red

        // Normalised to the circle, -1..1, y negative ahead. Level is 0 for
        // an empty slot, then 1 far, 2 middle, 3 close, which is what picks
        // the dot color. Quadrants are the diagonals, front/right/rear/left,
        // 0 clear, 1 something in there, 2 something close.
        private volatile float[] _radarX = new float[RadarDots];
        private volatile float[] _radarY = new float[RadarDots];
        private volatile int[]   _radarLvl = new int[RadarDots];
        private volatile int[]   _radarQuad = new int[4];

        /// <summary>Rebuild the radar from this frame's opponents. Called from
        /// DataUpdate; one walk of a list SimHub has already built, and it
        /// stops at once when there is nobody out there. Nearest first, so in
        /// heavy traffic the closest cars are the ones that get drawn.</summary>
        private void DashUpdateRadar(GameReaderCommon.GameData data)
        {
            var xs = new float[RadarDots];
            var ys = new float[RadarDots];
            var lv = new int[RadarDots];
            var qd = new int[4];

            var opps = data?.NewData?.Opponents;
            if (opps != null && opps.Count > 0)
            {
                var near = new List<KeyValuePair<double, PointF>>(RadarDots + 8);
                foreach (var o in opps)
                {
                    if (o == null || o.IsPlayer || !o.IsConnected) continue;
                    if (o.IsCarInPit || o.IsCarInPitLane) continue;
                    var rc = o.RelativeCoordinatesToPlayer;
                    if (!rc.HasValue) continue;
                    float rx = rc.Value.X, ry = rc.Value.Y;
                    if (float.IsNaN(rx) || float.IsNaN(ry)) continue;
                    double d = o.RelativeVectorLengthToPlayer;
                    if (d <= 0 || double.IsNaN(d)) d = Math.Sqrt(rx * rx + ry * ry);
                    if (d > RadarRangeM) continue;
                    near.Add(new KeyValuePair<double, PointF>(d, new PointF(rx, ry)));

                    // Diagonals as the sector boundaries, so a car dead ahead
                    // lands wholly in front rather than half in two corners.
                    // Axis convention CONFIRMED on track 2026-08-03: positive
                    // X is the player's right, positive Y is behind. SimHub
                    // documents neither, so do not "tidy" these signs.
                    double bearing = Math.Atan2(rx, -ry) * (180.0 / Math.PI);
                    if (bearing < 0) bearing += 360.0;
                    int q = (int)Math.Floor(((bearing + 45.0) % 360.0) / 90.0);
                    if (q < 0 || q > 3) continue;
                    int ql = d <= RadarNearM ? 2 : (d <= RadarMidM ? 1 : 0);
                    if (ql > qd[q]) qd[q] = ql;
                }
                near.Sort((a, b) => a.Key.CompareTo(b.Key));
                for (int i = 0; i < near.Count && i < RadarDots; i++)
                {
                    xs[i] = near[i].Value.X / RadarRangeM;
                    ys[i] = near[i].Value.Y / RadarRangeM;
                    double d = near[i].Key;
                    lv[i] = d <= RadarNearM ? 3 : (d <= RadarMidM ? 2 : 1);
                }
            }
            _radarX = xs; _radarY = ys; _radarLvl = lv; _radarQuad = qd;
        }

        // Idle mode: how long the car has been stopped, and whether the user
        // waved this stop away. Both are per-stop, not persisted.
        private const int IdlePhaseMs = 60000;
        private int  _dashIdleSinceTick;
        private volatile bool _dashIdleDismissed;
        private bool _dashIdleGameWasOn;

        /// <summary>Should the idle card be showing.
        ///
        /// Two different situations, and only one of them is a timer. With no
        /// game running there is no dashboard to show, so the card is the
        /// screen: it appears at once. With a game running but the car sitting
        /// still, the real dashboard is the useful thing and the card is an
        /// interruption, so that case waits out the delay the user chose and
        /// is meant to be set long.
        ///
        /// Driving always clears it, and so does a game appearing, which is
        /// the clearest "I am back" there is.</summary>
        private bool DashIdleActive()
        {
            if (Settings?.DashIdleEnabled != true) return false;
            // Never over an open keypad or picker. Those are the one set of
            // buttons the hide pass leaves live, being an overlay's own, and
            // a user part way through typing a redline is plainly still here.
            if (!string.IsNullOrEmpty(_dashOverlay)) return false;
            bool elapsed = DashIdleElapsed();
            if (_dashIdleDismissed) return false;
            return elapsed;
        }

        /// <summary>The timing question on its own: no game at all, or a game
        /// running with the car parked longer than the chosen delay.
        ///
        /// Split out of DashIdleActive so the rim-LED audio meter can ask the
        /// same question the idle card asks and the two cannot drift apart. It
        /// deliberately leaves out the card's OWN conditions (whether the card
        /// is switched on, whether an overlay is open, whether this stop was
        /// waved away on the phone): none of those are about whether the driver
        /// is driving, which is the only part anything else wants.
        ///
        /// Stateful, and it has to be: the delay is measured from the moment
        /// the car stopped. Callers now reach it from more than one thread (the
        /// dashboard's property poll, DataUpdate, and the telemetry path when
        /// the LED meter's idle option is on). That is deliberately unlocked:
        /// every caller is computing the same answer from the same clock, the
        /// fields are word-sized, and the worst a race can do is start or reset
        /// the stop-watch one tick early on a timer measured in minutes.</summary>
        private bool DashIdleElapsed()
        {
            bool gameOn = !string.IsNullOrEmpty(_currentGameName);
            if (gameOn != _dashIdleGameWasOn)
            {
                _dashIdleGameWasOn = gameOn;
                _dashIdleSinceTick = 0;
                if (gameOn) _dashIdleDismissed = false;
            }
            if (!gameOn) return true;

            // An arcade cabinet publishes force and no telemetry, so its speed
            // is zero for the whole session and the speed test would call a
            // driver mid-race parked. Ten minutes into a run the idle card would
            // take the phone dashboard over. The cabinet still answers the
            // question, just not with a number: it emits frames while it runs,
            // so _telemetryStalled going false IS the cabinet being alive, and
            // that is what stands in for speed here.
            bool arcadeLive = _teknoSource != null && ActiveGameIsArcade;
            bool driving = !_telemetryStalled
                && (_telemetrySource?.IsSessionActive ?? true)
                && (_dashLiveSpeedKmh > 3f || arcadeLive);
            int now = Environment.TickCount;
            if (driving)
            {
                _dashIdleSinceTick = 0;
                _dashIdleDismissed = false;
                return false;
            }
            if (_dashIdleSinceTick == 0) _dashIdleSinceTick = now == 0 ? 1 : now;
            int delayMs = Math.Max(0, Settings?.DashIdleDelaySeconds ?? 600) * 1000;
            return unchecked(now - _dashIdleSinceTick) >= delayMs;
        }

        /// <summary>Plugin version as the idle card shows it. Trailing zero
        /// revision dropped: 0.2.6.0 is noise, 0.2.6 is the release.</summary>
        private static string DashPluginVersion()
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return "";
            return v.Revision == 0
                ? $"{v.Major}.{v.Minor}.{v.Build}"
                : $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
        }

        /// <summary>The friction circle's distance from center. Slip is the
        /// only quantity that can actually EXCEED the limit: measured
        /// acceleration physically cannot (a sliding tyre transmits LESS, so
        /// the reading drops as grip lets go), which is why slip is the only
        /// thing that can push the dot outside the ring and MEAN "grip is
        /// gone in that direction". Worst of both axles, not the front-only
        /// number Mode B steers by: the fronts still grip and steer in a
        /// rear slide, so that number read moderate while the car was fully
        /// sideways. Divided by the grip auto-cal's learned per-car peak
        /// (1.0 when auto-cal is off), the same truth divisor the force
        /// model uses, so the ring sits at the car's real peak and not at
        /// the game's nominal 1.0. No slip, no circle: the box is
        /// unsupported on such games (see the SlipOn latch), and stale slip
        /// (frames stopped) parks the dot at center.</summary>
        private float DashGripUse()
        {
            if (_telemetryStalled) return 0f;
            int now = Environment.TickCount;
            if (unchecked(now - _dashSlipStampMs) > DashSlipFreshMs)
            {
                _dashSlipEma = -1f;   // re-seed the lag when slip comes back
                return 0f;
            }
            float raw = Math.Max(_dashSlipFront, _dashSlipRear)
                / Math.Max(0.2f, _mbCalPeak);
            if (float.IsNaN(raw)) return 0f;
            // Cap well above the dash's 1.3-radius clamp: a burnout can push
            // normalized slip to 5+, and an uncapped lag would then spend
            // noticeable time sliding back down through the visible range.
            if (raw > 3f) raw = 3f;
            // Light time-based display lag so a one-frame kerb spike reads
            // as a flick rather than the dot teleporting.
            float dt = unchecked(now - _dashSlipEmaTick) / 1000f;
            _dashSlipEmaTick = now;
            if (dt < 0f) dt = 0f; else if (dt > 0.25f) dt = 0.25f;
            if (_dashSlipEma < 0f) _dashSlipEma = raw;
            else _dashSlipEma += (raw - _dashSlipEma)
                * (1f - (float)Math.Exp(-dt / DashSlipUiTauS));
            return _dashSlipEma;
        }

        // Driver inputs for the Drive tab's inputs box. Steer is -2 when the
        // active source reports no steering at all.
        private volatile float _dashLiveThrottle;
        private volatile float _dashLiveSteer = -2f;
        // Redline hysteresis latch for Dash.RevFlash, mirroring the wheel
        // LED latch's 1% dead band. Only touched by the property getter.
        private bool _dashRevFlashLatch;

        // Transient feedback line ("toast") for actions that cannot run right
        // now (no game / no car / desktop edit open). The dash shows a bar on
        // every screen while Dash.Toast is non-empty; expiry is served by the
        // getter so no timer is needed.
        // Separate from the toast, which is a red bar across the middle of the
        // card for things that could not be done. Confirming a value is not a
        // problem report, and putting every press of a stepper into that bar
        // would be shouting. This one is small, quiet, out of the way, and
        // gone in well under two seconds.
        private volatile string _dashReadout = "";
        private int _dashReadoutAtTick;
        private const int DashReadoutMs = 1600;

        private volatile string _dashToast = "";
        private int _dashToastAtTick;
        private const int DashToastMs = 2000;

        // For the BOUND controls only: Trueforce gain up and down, mapped to
        // a wheel button in SimHub's Controls tab.
        //
        // That is the one place where a control has no readout anywhere near
        // it, because there is no screen involved at all. Everything on the
        // dash itself sits next to a tile showing its value, so announcing
        // those as well is noise, and every press of a stepper putting a card
        // over the middle of the screen is worse than saying nothing.
        // ---------- rev-light mirror for the dash ----------
        //
        // Deliberately independent of whether we drive the wheel. The level comes
        // from the same maths the strip would use, so the dash shows what the
        // wheel WOULD show even in a game where writing an LED is off the table.
        // Nothing here touches the hardware.

        private volatile int _dashLightLevel;
        private volatile bool _dashLightRedline;
        private volatile int _dashLightSteps;
        private LovelyLightMath.LightProfileSnapshot _dashLightProfile;
        /// <summary>The published profile is the ramp we synthesized, not colors
        /// anyone chose, so a strip-length change rebuilds it at the new size.
        /// Set ONLY by PublishFallbackLightProfile: a profile read off the wheel
        /// carries the wheel's own ten entries whatever the strip length, so
        /// treating it as rebuildable threw it away on a five-step wheel one
        /// frame after adopting it.</summary>
        private volatile bool _dashLightProfileIsFallback;
        /// <summary>The colors of an event in progress (a redline look, a pit
        /// limiter look, a flag), drawn over the rev colors for as long as it
        /// lasts. Null the rest of the time. Kept apart from the profile above
        /// so the rev colors are still there, untouched, the moment it ends.</summary>
        private volatile LovelyLightMath.LightProfileSnapshot _dashLightEvent;

        /// <summary>From event lighting, once per change: the picture the event
        /// shows, as chosen on screen, or null when it is over. Sends nothing
        /// to the wheel.</summary>
        internal void PublishDashEventColors(byte[] rgb)
        {
            if (rgb == null) { _dashLightEvent = null; return; }
            var rev = _dashLightProfile;
            _dashLightEvent = new LovelyLightMath.LightProfileSnapshot
            {
                Rgb = (byte[])rgb.Clone(),
                // An event fills the way the pattern under it does.
                Direction = rev?.Direction ?? LightDirection.LeftToRight,
                Name = rev?.Name,
            };
        }

        /// <summary>LEDs to mirror, or 0 when there is nothing to mirror: no
        /// level-capable wheel on this rig, or one that has gone away. The dash
        /// reads this as the "is there a wheel to follow" test and falls back to
        /// its own computed strip at 0, so it must NOT report a hopeful ten.
        ///
        /// The live strip length rather than the family constant: a G923 runs a
        /// five-step bar, and mirroring it against ten drew a full strip as a
        /// half-full one.</summary>
        public int DashLightCount => _dashLightSteps;
        public int DashLightLevel => _dashLightLevel;
        public bool DashLightRedline => _dashLightRedline;

        public string DashLightPatternName
        {
            get
            {
                var snap = _dashLightProfile;
                if (!string.IsNullOrEmpty(snap?.Name)) return snap.Name;
                var lib = _lightPatterns;   // avoid building the library just to answer a poll
                var cur = lib?.Patterns?.FirstOrDefault(p => p.Id == lib.CurrentId);
                return cur?.Name ?? "";
            }
        }

        /// <summary>Color of one LED as "#RRGGBB", for a dash to bind straight to
        /// a rectangle's fill.</summary>
        public string DashLightColor(int led)
        {
            var snap = _dashLightEvent ?? _dashLightProfile;
            if (snap?.Rgb == null || snap.Rgb.Length < (led + 1) * 3) return "#000000";
            return string.Format("#{0:X2}{1:X2}{2:X2}",
                snap.Rgb[led * 3], snap.Rgb[led * 3 + 1], snap.Rgb[led * 3 + 2]);
        }

        /// <summary>Whether this LED is lit right now, accounting for the fill
        /// direction: a mirrored pattern lights in pairs from the ends or the
        /// middle, so position alone does not answer it.
        ///
        /// The redline is NOT special-cased here. The level already carries it:
        /// a blinking car alternates full bar and dark, and a car whose real dash
        /// holds steady (470 of the 717 published cars) stays at full. Lighting
        /// the whole bar on the redline flag instead meant the flash had to come
        /// from somewhere else, and that somewhere else did not know which cars
        /// hold steady, so the dash blinked while the rim beside it did not.
        /// </summary>
        public bool DashLightOn(int led)
        {
            var snap = _dashLightProfile;
            int level = _dashLightLevel;
            if (level <= 0) return false;

            int leds = _dashLightSteps;
            if (leds <= 0 || led >= leds) return false;

            var dir = snap?.Direction ?? LightDirection.LeftToRight;
            int step = LovelyLightMath.StepIndexForLed(led, dir, leds);
            int steps = LovelyLightMath.StepCount(dir, leds);
            if (steps <= 0) return false;

            // level is 0..leds; scale it onto this layout's step count so a
            // mirrored pattern lights the right number of PAIRS.
            int litSteps = (int)Math.Round((double)level * steps / leds);
            return step < litSteps;
        }

        /// <summary>Called from the telemetry path with what the strip is doing,
        /// so the dash mirrors it whether or not the wheel is being written.
        /// <paramref name="steps"/> is the wheel's own strip length, which is
        /// also what tells the dash there is a wheel to follow at all.</summary>
        internal void PublishDashLights(int level, bool redline, int steps)
        {
            if (steps < 0) steps = 0;
            _dashLightLevel = level;
            _dashLightRedline = redline;
            _dashLightSteps = steps;

            // Colors, if nobody has supplied any. A profile only arrives when
            // the user picks a pattern or the car data paints one, so without
            // this the common case (a wheel showing whatever it was already set
            // to, which we never read back) mirrored as ten black LEDs. The
            // conventional ramp is the honest answer there: it is what the level
            // means, in the colors everyone expects, and a real pattern
            // replaces it the moment one is chosen.
            if (steps > 0 && (_dashLightProfile == null
                              || (_dashLightProfileIsFallback && _dashLightProfile.Rgb?.Length != steps * 3)))
                PublishFallbackLightProfile(steps, LightDirection.LeftToRight);
        }

        /// <summary>Our own green-amber-red ramp as the published profile, sized
        /// to this wheel's strip and laid out for <paramref name="direction"/>.
        /// </summary>
        private void PublishFallbackLightProfile(int steps, LightDirection direction,
                                                 string name = "")
        {
            var colors = LovelyLightMath.DefaultRampColors(direction, steps);
            var rgb = new byte[steps * 3];
            for (int i = 0; i < steps && i < colors.Length; i++)
            {
                rgb[i * 3 + 0] = colors[i].R;
                rgb[i * 3 + 1] = colors[i].G;
                rgb[i * 3 + 2] = colors[i].B;
            }
            PublishDashLightProfile(rgb, direction, name, isFallback: true);
        }

        // The selection whose colors are published, so a change is noticed.
        // -1 = nothing published yet.
        private volatile int _dashLightSelPublished = -1;

        /// <summary>Keep the dash's colors pointed at whatever the wheel is
        /// showing NOW.
        ///
        /// Polled rather than pushed from the places that change the selection,
        /// because they are not the only ones that change it: the base's own menu
        /// does too, and the channel learns about that from an unsolicited
        /// notification. One read of a cached int per frame catches every route.
        ///
        /// Three cases:
        ///   * a slot we lent is showing something WE put there, so whoever lent
        ///     it published the colors and the name already. Nothing to read.
        ///   * one of the wheel's own five slots: read it back in full, colors
        ///     and direction, under our name for the pattern in it.
        ///   * one of the four built-in sweeps: the colors are firmware and
        ///     cannot be read, so keep the ramp and take the direction, which is
        ///     the part of a sweep the dash can honestly reproduce.
        ///
        /// Gated on <paramref name="ffbQuiet"/> because reading a slot is HID++
        /// traffic on the same endpoint the game's force feedback uses, and this
        /// project's settled rule is that we only touch it while the game's FFB is
        /// PROVEN quiet. A selection changed during a loud stretch is picked up at
        /// the next quiet frame, since nothing records it as published until it
        /// has been.</summary>
        private void SyncDashLightProfile(bool ffbQuiet)
        {
            var leds = _rpmLeds;
            if (leds == null || !leds.IsReady) return;

            // Not the lent slot an event color is briefly up in: the dash keeps
            // the sweep the user chose, and nothing is read per event.
            int sel = EventHomeSelection(leds.KnownSelection);
            if (sel == _dashLightSelPublished) return;
            if (sel < 1 || sel > 9) return;          // never read the wheel yet

            int slot = sel - 5;
            // Ours, standing in a lent slot: ApplyLightPattern or the car-color
            // apply published it, under a better name than the slot carries.
            if (slot >= 0 && slot == BorrowedSlot)
            {
                _dashLightSelPublished = sel;
                return;
            }

            if (!ffbQuiet) return;
            // Claimed before the read so a slow read is not started twice. A
            // selection that changes again re-arms this on its own.
            _dashLightSelPublished = sel;
            int steps = leds.MirrorSteps;
            Task.Run(() => PublishDashProfileForSelection(sel, steps));
        }

        /// <summary>Read what selection <paramref name="sel"/> looks like and
        /// publish it as the dash's colors. BLOCKING (it talks to the wheel), so
        /// every caller is already off SimHub's update thread.
        ///
        /// Called both from the poll and straight from the pick, because the poll
        /// lives in the telemetry path and a user cycling patterns in the menus
        /// with no game running is not in it. The pick is the responsive route;
        /// the poll is the backstop that also catches the base's own menu.</summary>
        private void PublishDashProfileForSelection(int sel, int steps)
        {
            try
            {
                _dashLightSelPublished = sel;
                int slot = sel - 5;
                if (slot >= 0 && slot < WheelLedChannel.CustomSlotCount)
                {
                    var s = ReadSlot(slot);
                    bool programmed = s?.Rgb != null && s.Rgb.Length >= steps * 3
                                      && Array.Exists(s.Rgb, b => b != 0);
                    if (programmed)
                    {
                        // Straight out of the wheel, so already in the wheel's own
                        // color space: published as read, never trimmed. Our name
                        // for it first: the slot's own label is whatever it was
                        // called before the plugin ever ran.
                        PublishDashLightProfile(s.Rgb, DirectionFromWire(s.DirectionWire),
                                                LibraryNameForSlot(slot) ?? ReadSlotName(slot) ?? "");
                        return;
                    }
                }

                if (sel >= 1 && sel <= 4)
                    PublishFallbackLightProfile(steps,
                        DirectionFromWire(BuiltinEffectDirectionWire(sel)),
                        RevPatternLabel(sel));
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] dash light sync failed: " + ex.Message);
            }
        }

        /// <summary>Called when the shown pattern changes, so the dash's colors
        /// follow. Cheap: a snapshot rather than a live read.</summary>
        internal void PublishDashLightProfile(byte[] rgb, LightDirection direction, string name,
                                              bool isFallback = false)
        {
            _dashLightProfile = new LovelyLightMath.LightProfileSnapshot
            {
                Rgb = rgb == null ? null : (byte[])rgb.Clone(),
                Direction = direction,
                Name = name,
            };
            _dashLightProfileIsFallback = isFallback;
        }

        /// <summary>The level-capable wheel has gone away, so there is nothing to
        /// mirror and the dash should go back to drawing its own strip.</summary>
        internal void ClearDashLights()
        {
            _dashLightLevel = 0;
            _dashLightRedline = false;
            _dashLightSteps = 0;
            _dashLightEvent = null;
            // A different wheel may be next, so its selection is worth asking
            // about again.
            _dashLightSelPublished = -1;
        }

        private void DashReadout(string label, string value)
        {
            _dashReadoutAtTick = Environment.TickCount;
            // The halves go to the wheel's screen, which draws ASCII only: a
            // language's own capital outside ASCII would be a blank there, so
            // they keep the invariant rules. The joined line is the dash's.
            _dashReadoutLabel = (label ?? "").ToUpperInvariant();
            _dashReadoutValue = (value ?? "").ToUpperInvariant();
            _dashReadout = Loc.Upper(label + "   " + value);
        }

        // The same readout, kept unjoined for surfaces that lay the label and
        // the value out themselves. The wheel's OLED is one: its firmware
        // draws the two on separate rows in different sizes, so it needs the
        // halves, not the joined bar string.
        private volatile string _dashReadoutLabel = "";
        private volatile string _dashReadoutValue = "";

        /// <summary>The readout that is live right now, or false when none is.
        /// Same signal and the same expiry the dash's Dash.Readout property
        /// uses, so every surface that shows it agrees on when it is up.</summary>
        internal bool TryGetActiveReadout(out string label, out string value)
        {
            label = _dashReadoutLabel;
            value = _dashReadoutValue;
            if (label.Length == 0 && value.Length == 0) return false;
            int age = unchecked(Environment.TickCount - _dashReadoutAtTick);
            return age >= 0 && age <= DashReadoutMs;
        }

        // Gains read as a percentage, which is how the desktop sliders and
        // the tiles show them. 1.0 is 100%, and a stepper that moves 1.00 to
        // 1.12 should not report "1.1".
        private void DashReadoutGain(string label, float gain)
        {
            DashReadout(label, Math.Round(gain * 100f).ToString("0") + "%");
        }

        private void DashToast(string message)
        {
            _dashToastAtTick = Environment.TickCount;
            _dashToast = message;
        }

        // Gate for the per-car surfaces (car facts, car presets). Explains
        // WHY the tap did nothing instead of silently no-opping.
        // Caps is sticky rather than one-shot: model names run in blocks of
        // capitals, so a shift that dropped after every letter would mean
        // pressing it three times to type GT3.
        private void DashKbdAppend(char c)
        {
            var e = _dashKbdEntry ?? "";
            if (e.Length >= DashKbdMaxLen) return;
            if (c >= 'A' && c <= 'Z' && !_dashKbdCaps) c = char.ToLowerInvariant(c);
            int at = DashKbdClampCaret(e);
            _dashKbdEntry = e.Insert(at, c.ToString());
            _dashKbdCaret = at + 1;
        }

        // The caret is held separately from the text, so anything that
        // shortens the text can leave it past the end.
        private int DashKbdClampCaret(string e)
        {
            int c = _dashKbdCaret;
            if (c < 0) c = 0;
            if (c > e.Length) c = e.Length;
            _dashKbdCaret = c;
            return c;
        }

        private bool DashRequireCar()
        {
            if (string.IsNullOrEmpty(_activeGame))
            {
                DashToast(Loc.T("DashRemote_NOGAMERUNNINGSTART"));
                return false;
            }
            if (string.IsNullOrEmpty(_activeCarId))
            {
                DashToast(Loc.T("DashRemote_NOCARDETECTEDGET"));
                return false;
            }
            return true;
        }

        // Preset picker state. The name list is built ONCE at open (car
        // presets come off disk via GetCarPresets; slot getters must never
        // touch the store per poll) and paged 8 rows at a time.
        private volatile string _dashPresetScope = "";              // "game" | "car"
        private volatile string _dashPresetTitle = "";
        private volatile string _dashPresetCurrent = "";            // highlight row
        private volatile string[] _dashPresetList = new string[0];
        private int _dashPresetPage;
        private const int DashPresetRows = 8;
        // Sentinel row at index 0 of the CAR picker list: clears the car's
        // preset (desktop "None" row parity). Selection is intercepted BY
        // INDEX (car scope, i == 0), never by comparing against this string
        // (a user preset could share the name; worst case there is a
        // cosmetic double-highlight, never a wrong action). Must be
        // non-empty (empty slots hide their row + tap zone in the djson)
        // and must not end in " (default)" (ToDisplayName rewrites that).
        private const string DashCarPresetNoneRow = "NONE  (USE GAME PRESET)";

        // Per-session dedupe for silent car-fact submissions, mirroring the
        // desktop prompts' _enginePromptedThisSession semantics (same value
        // re-saved = no re-submit; a different value re-engages).
        private readonly HashSet<string> _dashFactSubmitted = new HashSet<string>();
        private readonly object _dashFactSubmittedLock = new object();

        // Debounce for the silent redline share. Every 50 RPM stepper tap
        // saves locally, but sharing each intermediate step would spray the
        // community with values the user was only passing through. Each
        // save (re)arms a short countdown and only the value still on the
        // table when it runs out is submitted: a quick burst of taps shares
        // once, taps spaced past the window still share individually (the
        // per-value dedupe above applies as ever). Game/car are captured at
        // arm time so a car swap mid-countdown drops the pending share
        // instead of attributing it to the new car.
        private const int DashRedlineShareQuietMs = 3000;
        private System.Threading.Timer _dashRedlineShareTimer;
        private readonly object _dashRedlineShareLock = new object();
        private bool _dashRedlineSharePending;
        private int _dashRedlineShareValue;
        private string _dashRedlineShareGame, _dashRedlineShareCar;

        // Audio gain mirrors the home Feedback tile: 0.05 steps, 0..3 range
        // (FeedbackBoxInjector.AudioMax).
        private const float DashAudioGainStep = 0.05f;
        private const float DashAudioGainMax  = 3.0f;

        // ------------------------------------------------------------------
        // Unsaved-tuning tracking for the dash's Save/Revert bar. Effect and
        // audio edits are DRAFTS under the desktop's draft model: a car
        // change discards them and a restart re-resolves the car's preset
        // from disk, so without an explicit save a dash tune silently
        // evaporates. The dash tracks the sections IT edited since the last
        // save/revert; the bar shows while the set is non-empty AND the
        // recorded car still matches (a car swap already discarded the
        // draft, so stale dirtiness must not outlive it).
        // ------------------------------------------------------------------
        private readonly HashSet<SectionKind> _dashDirty = new HashSet<SectionKind>();
        private readonly object _dashDirtyLock = new object();
        private string _dashDirtyCarId = "";

        private void DashRecordDirty(SectionKind kind)
        {
            // Anchored sections are governed ENTIRELY by the truthful
            // IsSectionDirty compare: an edit-then-undo (toggle off, toggle
            // back on) must read clean again, so nothing sticky may linger
            // for them. The local sticky set exists only for anchor-less
            // sections (no active preset = nothing to compare against),
            // mirroring the desktop's sticky bit.
            bool anchorless = false;
            try { anchorless = !SectionHasAnchor(kind); } catch { }
            if (anchorless)
            {
                lock (_dashDirtyLock)
                {
                    string car = _activeCarId ?? "";
                    if (_dashDirtyCarId != car) { _dashDirty.Clear(); _dashDirtyCarId = car; }
                    _dashDirty.Add(kind);
                }
            }
            _dashSnapValid = false;   // bar reflects the edit on the next poll
        }

        private void DashClearDirty()
        {
            lock (_dashDirtyLock) { _dashDirty.Clear(); }
            _dashSnapValid = false;
        }

        // Truthful cross-surface dirtiness (owner decision 2026-07-21: dash
        // and desktop indicators cross-track). A section counts as dirty
        // when live state differs from its saved anchor, via the SAME
        // IsSectionDirty the desktop's Save buttons use, so a desktop
        // slider edit lights the dash bar and vice versa (the desktop side
        // already recomputes from IsSectionDirty on DashRemoteChanged ->
        // RefreshFromPlugin). The dash-local set supplements the
        // anchor-less case (no active preset = nothing to compare
        // against), where the desktop keeps a sticky bit for the same
        // reason.
        private SectionKind[] DashDirtySections()
        {
            var list = new List<SectionKind>();
            try
            {
                foreach (SectionKind k in Enum.GetValues(typeof(SectionKind)))
                    if (SectionHasAnchor(k) && IsSectionDirty(k)) list.Add(k);
            }
            catch { /* comparison trouble reads as clean; the local set below still contributes */ }
            SectionKind[] sticky;
            lock (_dashDirtyLock)
            {
                if (_dashDirtyCarId == (_activeCarId ?? ""))
                {
                    sticky = new SectionKind[_dashDirty.Count];
                    _dashDirty.CopyTo(sticky);
                }
                else
                {
                    _dashDirty.Clear();   // car changed; that draft is gone
                    sticky = new SectionKind[0];
                }
            }
            foreach (var k in sticky)
            {
                // A section that has GAINED an anchor since it was recorded
                // (a preset was applied) is governed by the compare now;
                // its sticky entry must not keep the bar lit.
                bool anchorless = false;
                try { anchorless = !SectionHasAnchor(k); } catch { }
                if (anchorless && !list.Contains(k)) list.Add(k);
            }
            return list.ToArray();
        }

        // Car-level drift the per-section compare can miss (car-preset-only
        // edits anchor to the car file, not the game preset).
        private bool DashCarDrift()
        {
            try
            {
                return !string.IsNullOrEmpty(_activeCarId) && IsActiveCarPresetDirty();
            }
            catch { return false; }
        }

        private bool DashHasDirty() => DashDirtySections().Length > 0 || DashCarDrift();

        // Is there anything the REVERT button could actually undo? Revert
        // needs a saved baseline to restore. Anchored dirty sections and
        // car-preset drift have one; an anchor-less edit (no active preset,
        // so nothing to compare against) does not - the bar still lights so
        // SAVE can capture it into a new preset, but there is nothing to
        // revert TO. The dash gates the revert button on this so the user
        // never sees a revert affordance that can't do anything.
        private bool DashCanRevert()
        {
            try
            {
                foreach (SectionKind k in Enum.GetValues(typeof(SectionKind)))
                    if (SectionHasAnchor(k) && IsSectionDirty(k)) return true;
            }
            catch { /* comparison trouble reads as not-revertable */ }
            return DashCarDrift();
        }

        // All car-scoped sections, used when only car-level drift is
        // detected: patching every car-scope section from live IS a
        // whole-override save/revert, and it reuses the per-section paths
        // (including the built-in fork fallback).
        private SectionKind[] DashAllCarScopeSections()
        {
            var list = new List<SectionKind>();
            foreach (SectionKind k in Enum.GetValues(typeof(SectionKind)))
                if (SectionHasCarScope(k)) list.Add(k);
            return list.ToArray();
        }

        // ------------------------------------------------------------------
        // Signal scope (the dash's Visualizer screen): two stacked scrolling
        // traces sampled on the producer thread. Texture = peak abs of each
        // rendered 1 kHz batch (the actual ep3 haptic stream, 0..1); FFB =
        // the signed force the device actually wrote to ep3 cur (post
        // smoothing/scale/spike taming, re-oriented to game direction,
        // -1..1). One column advances every ScopeColMs,
        // so ScopeCols columns = ~2.5 s of scrolling history. Rings are
        // written by the producer thread and read by the property-poll
        // thread; float element reads are atomic, a torn column is one
        // frame of cosmetic noise at worst.
        // ------------------------------------------------------------------
        private const int ScopeCols  = 78;
        private const int ScopeColMs = 32;
        private readonly float[] _scopeTex = new float[ScopeCols];
        private readonly float[] _scopeFfb = new float[ScopeCols];
        private volatile int _scopeHead;
        private float _scopeAccum;      // producer-thread only

        /// <summary>How hard the wheel is being driven right now, 0 to 1.
        /// The force actually written to ep3, de-scaled the way the dash scope
        /// does it so a reduced output scale still reads full when the wheel is
        /// genuinely railed. MAGNITUDE: a bar that fills from one end cannot
        /// carry a direction without giving up half its travel.</summary>
        internal double LiveFfbMagnitude01()
        {
            var dev = _device;
            if (dev == null) return 0.0;
            float f = (dev.LastFfbOutput) / 32768f;
            float sc = dev.FfbScale;
            if (sc > 0.05f && sc < 1f) f /= sc;
            if (f < 0) f = -f;
            return f > 1f ? 1.0 : f;
        }

        /// <summary>The texture level riding the Trueforce stream, 0 to 1: the
        /// same peak the dash scope draws its upper trace from.</summary>
        internal double LiveTrueforceLevel01()
        {
            float t = _scopeTex[(_scopeHead + ScopeCols - 1) % ScopeCols];
            return t < 0f ? 0.0 : t > 1f ? 1.0 : t;
        }
        private long _scopeNextColTicks;

        /// <summary>Called once per producer tick with the batch RunOneTick
        /// just rendered/pushed. Allocation-free; the hot-path cost is four
        /// abs/max ops and a Stopwatch read.</summary>
        internal void DashScopeTick(float[] buf, int count)
        {
            float peak = _scopeAccum;
            for (int i = 0; i < count; i++)
            {
                float a = buf[i];
                if (a < 0f) a = -a;
                if (a > peak) peak = a;
            }
            _scopeAccum = peak;

            long now = Stopwatch.GetTimestamp();
            if (_scopeNextColTicks == 0)
                _scopeNextColTicks = now + Stopwatch.Frequency * ScopeColMs / 1000;
            if (now < _scopeNextColTicks) return;
            _scopeNextColTicks = now + Stopwatch.Frequency * ScopeColMs / 1000;

            int h = _scopeHead;
            // Envelope decay blend: a column never drops below 55% of its
            // predecessor, so single-slice transients read as a flowing
            // waveform instead of isolated flicker (display only; the raw
            // peak still tops the column when it is the larger value).
            float tex = peak > 1f ? 1f : peak;
            float prevTex = _scopeTex[(h + ScopeCols - 1) % ScopeCols] * 0.55f;
            _scopeTex[h] = tex > prevTex ? tex : prevTex;
            // Post-processing output: the force actually written to ep3 cur
            // (smoothing, scale and spike taming applied), re-oriented to the
            // game's force direction so the trace reads like the game's FFB
            // and clip marks land on the rail the line is pinned to.
            var dev = _device;
            float ffb = (dev?.LastFfbOutput ?? (short)0) / 32768f;
            if (dev != null)
            {
                // BOTH corrections below undo something the DEVICE did, so both
                // must be skipped when the device skipped it. An authored mode
                // (the iRacing reshape) sets FfbBypassTapCorrections and applies
                // neither invert nor scale, so undoing them anyway reports a
                // force that was never sent.
                //
                // The scale one is the bug that matters: with FfbScale at 0.80,
                // dividing an already-full-scale value by 0.80 inflates it 1.25x
                // and the CLIP badge lights at 80% of true full scale. Nothing
                // crashes and nothing looks wrong, you just conclude your
                // Strength is too high and quietly back it off for no reason.
                if (dev.FfbBypassTapCorrections)
                {
                    // Authored modes negate at SOURCE (see ComputeIRacingForce),
                    // so the display still flips to read in the game's direction.
                    // Unconditional here, unlike below, because that negation is
                    // ours and does not depend on the user's invert setting.
                    ffb = -ffb;
                }
                else
                {
                    if (dev.FfbInvertSign) ffb = -ffb;
                    // Undo display attenuation: with FfbScale < 1 the output tops
                    // out at the scale value, which parked the clip point mid-lane
                    // on the dash. Normalizing puts the rail (= clipping) at the
                    // lane edge; scale >= 1 already rails at 1.0 via the clamp.
                    float sc = dev.FfbScale;
                    if (sc > 0.05f && sc < 1f) ffb /= sc;
                }
            }
            if (ffb > 1f) ffb = 1f; else if (ffb < -1f) ffb = -1f;
            // Light one-pole smoothing so the line trace bends instead of
            // stepping between 32 ms samples.
            _scopeFfbSmooth += (ffb - _scopeFfbSmooth) * 0.5f;
            _scopeFfb[h] = _scopeFfbSmooth;
            // Clip detection on the SMOOTHED value, i.e. exactly what the
            // dash line draws (the chart samples Ffb77 = this), so a clip
            // can only register when the drawn line actually reaches the
            // rail. 0.98 of full scale is within 2 px of the rail on the
            // 800x480 dash.
            if (_scopeFfbSmooth >= 0.98f || _scopeFfbSmooth <= -0.98f)
            {
                _dashClipSign = _scopeFfbSmooth > 0f ? 1 : -1;
                // 150 ms hold: keeps the strips' display-rate sampling from
                // missing a clip AND bridges micro-dips below the threshold
                // so a hovering force reads as one continuous clip. The glow
                // (badge + line red) stays SOLID until this expires, then
                // crossfades out over 1.5 s.
                System.Threading.Interlocked.Exchange(ref _dashClipUntilTicks,
                    now + Stopwatch.Frequency * 150 / 1000);
            }
            // Spike-reduction badge: the device counts reduced packets at
            // 1 kHz; comparing counts at the 32 ms column rate catches the
            // 1 ms events a boolean sample would miss. First sample only
            // seeds the baseline (a count carried over from earlier driving
            // must not light the badge on dash open). Same 150 ms hold +
            // 1.5 s fade contract as the clip glow; yellow on the dash.
            int tamedCount = dev?.SpikeTameCount ?? 0;
            if (_dashSpikeSeen.HasValue && tamedCount != _dashSpikeSeen.Value)
            {
                System.Threading.Interlocked.Exchange(ref _dashSpikeUntilTicks,
                    now + Stopwatch.Frequency * 150 / 1000);
            }
            _dashSpikeSeen = tamedCount;
            _scopeHead = (h + 1) % ScopeCols;
            _scopeAccum = 0f;
        }
        private float _scopeFfbSmooth;   // producer-thread only
        private volatile int _dashClipSign;
        private long _dashClipUntilTicks; // Interlocked; clip hold; glow decays from its expiry
        private int? _dashSpikeSeen;      // producer-thread only; null until first sample
        private long _dashSpikeUntilTicks; // Interlocked; spike hold; glow decays from its expiry

        // ------------------------------------------------------------------
        // Snapshot cache for the poll-heavy readouts. GetActiveCarFactsSummary
        // walks the variant store under _carFactsLock; at SimHub's property
        // poll rate that would be wasteful, so rebuild at most every 500 ms.
        // Rebuild races are harmless (idempotent, last write wins).
        // ------------------------------------------------------------------
        private sealed class DashSnapshot
        {
            public string Game = "", CarName = "", PresetName = "", CarPresetName = "";
            public string EngineLayout = "", EngineSource = "", EnginePin = "Auto";
            public int Redline, MaxRpm;
            public string RedlineSource = "";
            public bool TuningDirty;
            public bool CanRevert;
            // Tele-FFB screen state. Snapshot-served (not per-poll) because
            // the enabled check walks the ModeBGameEnabled dictionary, which
            // the toggle mutates on another thread.
            public bool ModeBSupported;
            public bool ModeBOn;
            // Spring-mode game (Farming Simulator): the djson swaps the
            // Forza knob rows for the FS set on this flag. Mutually
            // exclusive with ModeBSupported by construction.
            public bool ModeBSpringGame;
            // Effects-screen row slots: key -> packed index in display
            // order, -1 = hidden for the active game. The djson rows bind
            // position and visibility to these so per-game dead knobs
            // close up instead of leaving holes.
            public System.Collections.Generic.Dictionary<string, int> FxSlots;
        }
        private DashSnapshot _dashSnap = new DashSnapshot();
        // Freshness is an explicit flag + tick pair, NOT an int.MinValue
        // sentinel tick: TickCount - int.MinValue wraps negative, which reads
        // as "fresh" and permanently serves the empty initial snapshot (the
        // v2 on-wheel bug: dash showed "No game" with a car loaded).
        private int _dashSnapTick;
        private volatile bool _dashSnapValid;

        private DashSnapshot DashSnap()
        {
            int now = Environment.TickCount;
            if (_dashSnapValid && unchecked(now - _dashSnapTick) < 500) return _dashSnap;
            // set first so a throwing rebuild doesn't re-run per poll
            _dashSnapTick = now;
            _dashSnapValid = true;
            try
            {
                var s = new DashSnapshot
                {
                    Game       = _activeGame ?? "",
                    PresetName = _activePresetName ?? "",
                };
                if (!string.IsNullOrEmpty(_activeCarId))
                    s.CarPresetName = GetActiveCarPresetName(_activeCarId) ?? "";
                var sum = GetActiveCarFactsSummary();
                // Mirror the desktop header ("headerCar" in SettingsControl): a
                // detected car with no friendly name yet must still read as a
                // car, never "No car detected". Games whose car ids don't match
                // their names (e.g. Wreckfest 2's "car11:default") have an empty
                // CarName until the community fills the car facts, so fall back
                // to the raw carId the desktop already shows. A filled-in name
                // takes over. Display-only: Dash.CarName never feeds a submit.
                s.CarName = !string.IsNullOrWhiteSpace(sum.CarName)
                    ? sum.CarName
                    : (_activeCarId ?? "");
                s.EngineLayout  = sum.EngineTypeDisplay ?? "Auto";
                s.EngineSource  = sum.EngineTypeProvenance ?? "";
                // Prefer the user's pin over the resolved value: resolution
                // only re-runs on telemetry frames, so right after a keypad
                // set (or while paused) the resolved number can lag and make
                // a successful save look ignored. Same choice the desktop
                // makes (CarFactsSummary.UserRedline doc).
                s.Redline       = sum.UserRedline ?? sum.EffectiveRedline ?? 0;
                s.MaxRpm        = sum.MaxRpm ?? 0;
                s.RedlineSource = sum.RedlineSource ?? "";
                var (pin, _) = GetActiveVariantUserEngine();
                s.EnginePin = (pin ?? Effects.EngineLayout.Auto).ToString();
                // Dirty compare (18 IsSectionDirty calls) rides the 500 ms
                // snapshot cadence rather than the per-frame property poll.
                s.TuningDirty = DashHasDirty();
                s.CanRevert   = DashCanRevert();
                s.ModeBSupported  = ActiveGameSupportsModeB;
                s.ModeBOn         = ModeBEnabledForActiveGame;
                s.ModeBSpringGame = ActiveGameIsSpringGame;
                s.FxSlots         = BuildDashFxSlots();
                _dashSnap = s;
            }
            catch { /* keep serving the previous snapshot */ }
            return _dashSnap;
        }

        // ------------------------------------------------------------------
        // Per-effect dispatch table. All settings POCOs expose Enabled/Gain
        // with identical shapes but share no interface, so each row captures
        // its own accessors. SetGain == null means toggle-only on the dash
        // (Airborne: its strength is Reduction, a set-and-forget ducking
        // depth, not a live-tweak gain).
        // ------------------------------------------------------------------
        private sealed class DashFx
        {
            public string Key;
            public SectionKind Kind;
            public Func<bool> GetOn;
            public Action<bool> SetOn;
            public Func<float> GetGain;
            public Action<float> SetGain;
            // Ceiling for the dash steppers and keypad, matched PER EFFECT to
            // that effect's desktop slider Maximum. A dash value above the
            // slider's range cannot be represented on the desktop: WPF coerces
            // the thumb to the max while the readout shows the raw number, and
            // the next drag of that slider writes the coerced value back,
            // silently discarding the dash tune.
            public float Max;
        }
        private DashFx[] _dashFx;

        private DashFx[] BuildDashFxTable() => new[]
        {
            new DashFx { Key = "Engine", Max = 2f,     Kind = SectionKind.Engine,       GetOn = () => ActiveEngine.Enabled,       SetOn = v => ActiveEngine.Enabled = v,       GetGain = () => ActiveEngine.Gain,       SetGain = v => ActiveEngine.Gain = v },
            new DashFx { Key = "Bumps", Max = 2f,      Kind = SectionKind.Bumps,        GetOn = () => ActiveBumps.Enabled,        SetOn = v => ActiveBumps.Enabled = v,        GetGain = () => ActiveBumps.Gain,        SetGain = v => ActiveBumps.Gain = v },
            new DashFx { Key = "Traction", Max = 2f,   Kind = SectionKind.Traction,     GetOn = () => ActiveTraction.Enabled,     SetOn = v => ActiveTraction.Enabled = v,     GetGain = () => ActiveTraction.Gain,     SetGain = v => ActiveTraction.Gain = v },
            new DashFx { Key = "AxleSlip", Max = 3f,   Kind = SectionKind.AxleSlip,     GetOn = () => ActiveAxleSlip.Enabled,     SetOn = v => ActiveAxleSlip.Enabled = v,     GetGain = () => ActiveAxleSlip.Gain,     SetGain = v => ActiveAxleSlip.Gain = v },
            new DashFx { Key = "Kerb", Max = 3f,       Kind = SectionKind.KerbThump,    GetOn = () => ActiveKerbThump.Enabled,    SetOn = v => ActiveKerbThump.Enabled = v,    GetGain = () => ActiveKerbThump.Gain,    SetGain = v => ActiveKerbThump.Gain = v },
            new DashFx { Key = "Lockup", Max = 3f,     Kind = SectionKind.LockupJudder, GetOn = () => ActiveLockupJudder.Enabled, SetOn = v => ActiveLockupJudder.Enabled = v, GetGain = () => ActiveLockupJudder.Gain, SetGain = v => ActiveLockupJudder.Gain = v },
            new DashFx { Key = "Shift", Max = 2f,      Kind = SectionKind.Shift,        GetOn = () => ActiveShift.Enabled,        SetOn = v => ActiveShift.Enabled = v,        GetGain = () => ActiveShift.Gain,        SetGain = v => ActiveShift.Gain = v },
            new DashFx { Key = "Abs", Max = 2f,        Kind = SectionKind.Abs,          GetOn = () => ActiveAbs.Enabled,          SetOn = v => ActiveAbs.Enabled = v,          GetGain = () => ActiveAbs.Gain,          SetGain = v => ActiveAbs.Gain = v },
            new DashFx { Key = "Pit", Max = 2f,        Kind = SectionKind.PitLimiter,   GetOn = () => ActivePitLimiter.Enabled,   SetOn = v => ActivePitLimiter.Enabled = v,   GetGain = () => ActivePitLimiter.Gain,   SetGain = v => ActivePitLimiter.Gain = v },
            new DashFx { Key = "Drs", Max = 2f,        Kind = SectionKind.Drs,          GetOn = () => ActiveDrs.Enabled,          SetOn = v => ActiveDrs.Enabled = v,          GetGain = () => ActiveDrs.Gain,          SetGain = v => ActiveDrs.Gain = v },
            new DashFx { Key = "Collision", Max = 2f,  Kind = SectionKind.Collision,    GetOn = () => ActiveCollision.Enabled,    SetOn = v => ActiveCollision.Enabled = v,    GetGain = () => ActiveCollision.Gain,    SetGain = v => ActiveCollision.Gain = v },
            new DashFx { Key = "RevLimiter", Max = 2f, Kind = SectionKind.RevLimiter,   GetOn = () => ActiveRevLimiter.Enabled,   SetOn = v => ActiveRevLimiter.Enabled = v,   GetGain = () => ActiveRevLimiter.Gain,   SetGain = v => ActiveRevLimiter.Gain = v },
            new DashFx { Key = "Airborne", Max = 0f,   Kind = SectionKind.Airborne,     GetOn = () => ActiveAirborne.Enabled,     SetOn = v => ActiveAirborne.Enabled = v,     GetGain = null,                          SetGain = null },
            new DashFx { Key = "ImplThud", Max = 3f,   Kind = SectionKind.ImplementThud, GetOn = () => ActiveImplementThud.Enabled, SetOn = v => ActiveImplementThud.Enabled = v, GetGain = () => ActiveImplementThud.Gain, SetGain = v => ActiveImplementThud.Gain = v },
            new DashFx { Key = "EngBrake", Max = 3f,   Kind = SectionKind.EngineBrake,  GetOn = () => ActiveEngineBrake.Enabled,  SetOn = v => ActiveEngineBrake.Enabled = v,  GetGain = () => ActiveEngineBrake.Gain,  SetGain = v => ActiveEngineBrake.Gain = v },
        };

        // ------------------------------------------------------------------
        // Effects-screen row packing. The desktop hides per-game dead knobs
        // (owner rule 2026-08-08: an effect whose telemetry a game never
        // provides reads as broken); the dash mirrors it by serving each
        // row's packed slot index. Rows are absolutely positioned in the
        // djson, so a plain hide would leave holes; the slot drives both
        // Visible and position (same indirection idea as the tab bar, but
        // identity stays per effect and only geometry is served).
        // ------------------------------------------------------------------

        // Display order of the dash Effects screen rows; MUST match the
        // djson generator's $effects list (make-tf4all-dash.ps1 screen 3).
        // ImplThud and EngBrake sit last so the static fallback grid (older
        // plugin, no slot properties) matches the 13-row layout with both
        // hidden. The grid holds 14 slots (2 columns x 7), so no game may
        // ever pack more than 14 rows.
        private static readonly string[] DashFxDisplayOrder =
            { "Engine", "Bumps", "Traction", "AxleSlip", "Kerb", "Lockup", "Shift",
              "Abs", "Pit", "Drs", "Collision", "RevLimiter", "Audio", "ImplThud", "EngBrake" };

        // Per-game availability, mirroring the desktop panel-visibility
        // block in SettingsControl.RefreshFromPlugin; keep the two in sync
        // by hand. No active game = show everything except Implement thud
        // (FS and the truck games only, on the desktop too).
        private bool DashFxSupported(string key)
        {
            string g = _activeGame;
            bool spring = ActiveGameIsSpringGame;
            bool forza = g == "FM8"
                || (g != null && g.StartsWith("FH", StringComparison.Ordinal));
            // iRacing publishes no per-tire slip angle, slip ratio or wheel
            // rotation speed, so the voices built on those have no honest input
            // and are hidden rather than shown doing nothing.
            bool ir = IsIRacingReshapeGame(g);
            bool trucks = IsScsTruckGame(g);
            switch (key)
            {
                // FS: Axle slip is its one slip voice, its brake model never
                // outruns the road, and Kerb thump's voice folds into Road
                // bumps ("Terrain texture") there.
                case "Traction":
                    return !spring;
                // iRacing: Lockup judder needs a signed slip ratio and wheel
                // rotation speed, neither of which iRacing publishes, so there is
                // no honest source for it. Kerb thump DOES work there now: the
                // rumble-strip event is raised from PlayerTrackSurfaceMaterial.
                case "Kerb":
                    return !spring;
                case "Lockup":
                    return !spring && !ir;
                // FS has no ABS, pits or DRS; Forza telemetry carries no
                // ABS flag and Horizon has no pits and no DRS.
                //
                // iRacing KEEPS DRS. A dump of its channels from one car showed
                // none, but iRacing rebuilds its telemetry variable table PER
                // CAR, so that only proved the MX-5 has no DRS. The handful of
                // cars that do have it publish it, SimHub maps it, and the row
                // is correct for them.
                // The truck games: SimHub's SCS reader marks ABS, pit limiter
                // and DRS NotAvailable, so all three are dead rows there (and
                // dropping them keeps a truck grid at 12 of the 14 slots).
                case "Abs":
                case "Pit":
                case "Drs":
                    return !spring && !forza && !trucks;
                // Axle slip needs front/rear grip rollups. Those are reachable
                // for iRacing only through a bicycle-model estimate, which is not
                // built yet; showing the row now would promise a dead voice.
                case "AxleSlip":
                    return !ir;
                // The truck games feed it too (trailer coupling, lift axles).
                case "ImplThud":
                    return spring || trucks;
                case "EngBrake":
                    return trucks;
                default:
                    return true;
            }
        }

        private System.Collections.Generic.Dictionary<string, int> BuildDashFxSlots()
        {
            var d = new System.Collections.Generic.Dictionary<string, int>(DashFxDisplayOrder.Length);
            int next = 0;
            foreach (var key in DashFxDisplayOrder)
                d[key] = DashFxSupported(key) ? next++ : -1;
            return d;
        }

        // Multiplicative gain step so one press moves small gains (0.07) and
        // large gains (1.5) by a comparable feel amount. Floor + zero rules:
        // stepping down below 0.005 lands on exactly 0 (silence), stepping up
        // from 0 restarts at 0.01.
        private static float DashStepGain(float g, bool up, float max)
        {
            if (max <= 0f) max = 2f;   // table default guard
            if (up)
            {
                if (g >= max) return max;
                if (g < 0.005f) return 0.01f;
                float n = g * 1.12f;
                return n > max ? max : n;
            }
            float d = g / 1.12f;
            return d < 0.005f ? 0f : d;
        }

        // ------------------------------------------------------------------
        // Telemetry FFB (Mode B) knobs for the dash's Tele-FFB screen. These
        // are GLOBAL settings (no SectionKind, no preset/car scope), so the
        // mutate path is the master-gain shape: direct settings write +
        // ApplyModeBFromSettings + PersistSettings. Deliberately does NOT
        // touch the UNSAVED/SAVE bar: there is nothing preset-side to save,
        // exactly like the desktop Telemetry FFB tab. Ranges mirror the
        // desktop sliders: WPF clamps an out-of-range hydrated value to a
        // slider's Max, so a wider dash range would get silently clamped
        // the next time that slider is dragged. Steps are absolute, not
        // the effects' multiplicative x1.12: these are feel ranges with
        // meaningful zeros.
        // ------------------------------------------------------------------
        private sealed class DashModeBKnob
        {
            public string Key;      // property/action suffix + keypad routing key
            public string Label;    // keypad title
            public float Min, Max, Step;
            public string Fmt;      // current-value display format
            public Func<TrueforceSettings, float> Get;
            public Action<TrueforceSettings, float> Set;
        }
        private DashModeBKnob[] _dashModeB;

        private static DashModeBKnob[] BuildDashModeBTable() => new[]
        {
            new DashModeBKnob { Key = "Strength", Label = "STRENGTH",         Min = 0.05f, Max = 1.5f, Step = 0.05f, Fmt = "0.00", Get = s => s.ModeBSatGain,         Set = (s, v) => s.ModeBSatGain = v },
            // Min force, damping and centering read as a share of the desktop
            // slider's top, as the panel shows them: 1.00 is 0.5 or 0.6 of
            // full force raw (owner, 2026-11-29). The setting stays raw.
            new DashModeBKnob { Key = "MinForce", Label = "MIN FORCE",        Min = 0f,    Max = 1f,   Step = 0.02f, Fmt = "0.00", Get = s => s.ModeBMinForce / 0.5f, Set = (s, v) => s.ModeBMinForce = v * 0.5f },
            new DashModeBKnob { Key = "Damper",   Label = "DAMPING",          Min = 0f,    Max = 1f,   Step = 0.05f, Fmt = "0.00", Get = s => s.ModeBDamper / 0.6f,   Set = (s, v) => s.ModeBDamper = v * 0.6f },
            new DashModeBKnob { Key = "Center",   Label = "CENTERING",        Min = 0f,    Max = 1f,   Step = 0.05f, Fmt = "0.00", Get = s => s.ModeBCenter / 0.5f,   Set = (s, v) => s.ModeBCenter = v * 0.5f },
            new DashModeBKnob { Key = "Lat",      Label = "CORNERING WEIGHT", Min = 0f,    Max = 2f,   Step = 0.05f, Fmt = "0.00", Get = s => s.ModeBLatGain,         Set = (s, v) => s.ModeBLatGain = v },
            new DashModeBKnob { Key = "Rise",     Label = "WEIGHT BUILDUP",   Min = 0.2f,  Max = 2f,   Step = 0.05f, Fmt = "0.00", Get = s => s.ModeBRiseGamma,       Set = (s, v) => s.ModeBRiseGamma = v },
            new DashModeBKnob { Key = "Reversal", Label = "REVERSAL DAMPING", Min = 0f,    Max = 1f,   Step = 0.05f, Fmt = "0.00", Get = s => s.ModeBReversalDampGain, Set = (s, v) => s.ModeBReversalDampGain = v },
            new DashModeBKnob { Key = "Smooth",   Label = "SMOOTHING MS",     Min = 5f,    Max = 100f, Step = 5f,    Fmt = "0",    Get = s => s.ModeBEmaMs,           Set = (s, v) => s.ModeBEmaMs = v },
            // Spring-mode (Farming Simulator) rows: the djson shows these
            // INSTEAD of the Forza rows while Dash.ModeB.SpringGame is up.
            // Same registration loop and keypad routing. Damping is the one
            // shared field (ModeBDamper), so the FS screen reuses the
            // "Damper" knob above and none is added here. Ranges mirror the
            // desktop spring sliders (same clamp rationale as the Forza set).
            new DashModeBKnob { Key = "FsStrength", Label = "STRENGTH",         Min = 0.05f, Max = 2f,   Step = 0.05f, Fmt = "0.00", Get = s => (float)s.SpringModeStrength,          Set = (s, v) => s.SpringModeStrength = v },
            new DashModeBKnob { Key = "FsMinForce", Label = "MIN FORCE",        Min = 0f,    Max = 1f,   Step = 0.02f, Fmt = "0.00", Get = s => (float)s.SpringModeMinForce / 0.5f,   Set = (s, v) => s.SpringModeMinForce = v * 0.5 },
            new DashModeBKnob { Key = "FsCenter",   Label = "CENTERING",        Min = 0f,    Max = 2f,   Step = 0.05f, Fmt = "0.00", Get = s => (float)s.SpringModeCenterGain,        Set = (s, v) => s.SpringModeCenterGain = v },
            new DashModeBKnob { Key = "FsTerrain",  Label = "TERRAIN STRENGTH", Min = 0f,    Max = 2f,   Step = 0.05f, Fmt = "0.00", Get = s => (float)s.SpringModeTerrainGain,       Set = (s, v) => s.SpringModeTerrainGain = v },
            new DashModeBKnob { Key = "FsDrag",     Label = "IMPLEMENT DRAG",   Min = 0f,    Max = 3f,   Step = 0.05f, Fmt = "0.00", Get = s => (float)s.SpringModeDragGain,          Set = (s, v) => s.SpringModeDragGain = v },
            new DashModeBKnob { Key = "FsWeight",   Label = "CORNERING WEIGHT", Min = 0f,    Max = 2f,   Step = 0.05f, Fmt = "0.00", Get = s => (float)s.SpringModeChassisWeightGain, Set = (s, v) => s.SpringModeChassisWeightGain = v },
            new DashModeBKnob { Key = "FsSpeed",    Label = "SPEED EFFECT",     Min = 0f,    Max = 1f,   Step = 0.05f, Fmt = "0.00", Get = s => (float)s.SpringModeSpeedEffect,       Set = (s, v) => s.SpringModeSpeedEffect = v },
        };

        private void DashNudgeModeB(DashModeBKnob k, float delta)
        {
            var s = Settings;
            if (s == null) return;
            DashNoteActivity();
            // Round to 3 decimals so repeated float adds don't accumulate
            // dust in the readout (0.13 + 0.02 must show 0.15, not 0.1500001).
            float next = (float)Math.Round(k.Get(s) + delta, 3);
            if (next < k.Min) next = k.Min;
            if (next > k.Max) next = k.Max;
            DashSetModeB(k, next);
        }

        // Shared commit for steppers and the keypad. The Forza knobs are
        // tunables consumed by ApplyModeBFromSettings (none are feel toggles),
        // so one apply call pushes the live model; the 1 kHz FFB thread picks
        // the volatiles up next tick, no re-arm needed. The Fs* knobs are
        // read live from Settings by the spring/kick paths every tick, so
        // for them the apply call is redundant but harmless (it preserves an
        // armed spring mode, see the _forceModeB note in ApplyModeBFromSettings).
        private void DashSetModeB(DashModeBKnob k, float value)
        {
            var s = Settings;
            if (s == null) return;
            try
            {
                k.Set(s, value);
                ApplyModeBFromSettings();
                PersistSettings();
                RaiseDashRemoteChanged();
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error(
                    "[TF4ALL] Dash Telemetry FFB action failed (" + k.Key + "): " + ex.Message);
            }
        }

        private void RaiseDashRemoteChanged()
        {
            try { DashRemoteChanged?.Invoke(); } catch { }
        }

        // Remote taps are user activity (owner decision 2026-07-20): they
        // prove a human is at this rig, so they feed the same activity
        // signal the desktop panel stamps, which gates the cloud auto-pull.
        // Stamped in the shared action sinks rather than per registration;
        // every dash flow passes through one of them.
        private void DashNoteActivity()
        {
            try { NoteUserActivity(); } catch { }
        }

        // ==================================================================
        // Registration. Called once from Init; wrapped there so a SimHub API
        // hiccup can't abort plugin startup.
        // ==================================================================
        /// <summary>The most recent technique the game scored, named. Techniques are one-frame
        /// pulses and the reader latches them, so this holds the last one briefly rather than
        /// blinking past faster than a display can show it.</summary>
        private string ArcadeLastTechnique()
        {
            uint bits = ArcadeMem().TechniqueFlags;
            if (bits == 0) return _arcadeTechniqueLast ?? "";
            // Bit numbers taken from the code that counts these, not from the display ids. Each
            // counter shifts the flag word by its own amount and then announces an id, and the two
            // together give the pairing: bit 3 is id 11, bit 6 is id 14, bit 4 is id 16. An earlier
            // version assumed the bit equalled the id and was wrong on every one.
            if ((bits & (1u << 3)) != 0) _arcadeTechniqueLast = "GUTTER RUN";
            else if ((bits & (1u << 6)) != 0) _arcadeTechniqueLast = "SHORTCUT";
            else if ((bits & (1u << 4)) != 0) _arcadeTechniqueLast = "WHEEL LIFT";
            return _arcadeTechniqueLast ?? "";
        }

        private string _arcadeTechniqueLast;

        /// <summary>The latest arcade memory reading, or an empty one when no such game is mapped.
        /// Never null, so every property above is safe to bind.</summary>
        private TrueforceForAll.Core.Id8Sample ArcadeMem()
        {
            var m = _arcadeMemory;
            return m != null ? m.Last : default(TrueforceForAll.Core.Id8Sample);
        }

        /// <summary>The car in play: the one being driven during a race, else the one selected in
        /// the garage, which is what identifies it in the menus.</summary>
        private TrueforceForAll.Core.Id8Car ArcadeCarNow()
        {
            var s = ArcadeMem();
            return s.Car ?? s.GarageCar;
        }

        private string ArcadeCarNameNow()
        {
            var c = ArcadeCarNow();
            return c != null ? c.Name : "";
        }

        /// <summary>The redline for whichever tacho face is active. Zero when no car is known.</summary>
        private int ArcadeRedlineNow()
        {
            var s = ArcadeMem();
            var c = ArcadeCarNow();
            return c != null ? c.Redline(s.TunedFace) : 0;
        }

        /// <summary>The race clock as a display string. Blank before GO, since the field counts up
        /// from a negative value through the countdown and a leading minus reads as a fault.</summary>
        private string ArcadeElapsedText()
        {
            int ms = ArcadeMem().RaceElapsedMs;
            if (ms <= 0) return "";
            int totalSeconds = ms / 1000;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}:{1:00}.{2:000}", totalSeconds / 60, totalSeconds % 60, ms % 1000);
        }

        private void InitDashRemote(PluginManager pluginManager)
        {
            _dashFx = BuildDashFxTable();
            _dashModeB = BuildDashModeBTable();

            // Opening tab: last used when the user opted into remembering it
            // (default), else their chosen fixed default. Clamped so a
            // settings file written by a future dash with more tabs can't
            // strand this one on a screen that doesn't exist; the slot
            // refresh then snaps a disabled tab to the first enabled one.
            int startTab = Settings?.DashRememberLastTab != false
                ? (Settings?.DashLastTab ?? 0)
                : (Settings?.DashDefaultTab ?? 0);
            _dashTab = Math.Max(0, Math.Min(DashTabCount - 1, startTab));
            RefreshDashTabSlots();

            // Shelved with the rest of the arcade path, and gated HERE rather than inside each
            // getter because AttachDelegate REGISTERS the name with SimHub: twenty-odd Arcade.*
            // properties would otherwise be offered to every dash on every install, all of them
            // permanently empty. Init-time, so unlocking needs a SimHub restart to see them.
            if (ArcadeUnlocked)
            {
                // ---------- properties: arcade memory map ----------
                // Read out of an emulated cabinet's own memory, because these games publish no
                // telemetry at all. Everything here is empty or zero unless such a game is running and
                // its pointer chain resolved, so a dash binding to them degrades quietly.
                this.AttachDelegate("Arcade.Mapped",       () => ArcadeMem().Valid);
                this.AttachDelegate("Arcade.InRace",       () => ArcadeMem().InRace);
                this.AttachDelegate("Arcade.PlayerName",   () => ArcadeMem().PlayerName ?? "");
                // The same name romanised, for anything that cannot draw Japanese.
                this.AttachDelegate("Arcade.PlayerNameAscii", () => ArcadeMem().PlayerNameAscii ?? "");
                this.AttachDelegate("Arcade.TeamName",     () => ArcadeMem().TeamName ?? "");
                this.AttachDelegate("Arcade.CarName",      () => ArcadeCarNameNow());
                this.AttachDelegate("Arcade.CarCode",      () => ArcadeCarNow()?.Code ?? "");
                this.AttachDelegate("Arcade.Redline",      () => ArcadeRedlineNow());
                this.AttachDelegate("Arcade.Cylinders",    () => ArcadeCarNow()?.Cylinders ?? 0);
                this.AttachDelegate("Arcade.IsRotary",     () => ArcadeCarNow()?.IsRotary ?? false);
                this.AttachDelegate("Arcade.GearCount",    () => ArcadeCarNow()?.GearCount ?? 0);
                this.AttachDelegate("Arcade.CourseName",   () => ArcadeMem().CourseName ?? "");
                this.AttachDelegate("Arcade.TimeLeftSeconds", () => ArcadeMem().TimeLeftSeconds);
                this.AttachDelegate("Arcade.ElapsedMs",    () => ArcadeMem().RaceElapsedMs);
                this.AttachDelegate("Arcade.ElapsedText",  () => ArcadeElapsedText());
                this.AttachDelegate("Arcade.Lap",          () => ArcadeMem().LapsCompleted + 1);
                this.AttachDelegate("Arcade.TotalLaps",    () => ArcadeMem().TotalLaps);
                this.AttachDelegate("Arcade.LapFraction",  () => ArcadeMem().CourseFraction);
                this.AttachDelegate("Arcade.GapMetres",    () => ArcadeMem().GapMetres);
                this.AttachDelegate("Arcade.Paused",       () => ArcadeMem().Paused);
                this.AttachDelegate("Arcade.SpeedFraction", () => ArcadeMem().SpeedFraction);
                this.AttachDelegate("Arcade.ManualGearbox", () => ArcadeMem().ManualGearbox);
                this.AttachDelegate("Arcade.Airborne",     () => ArcadeMem().Airborne);
                this.AttachDelegate("Arcade.SideslipDeg",  () => ArcadeMem().SideslipDeg);
                this.AttachDelegate("Arcade.ImpactG",      () => ArcadeMem().ImpactG);
                // The techniques the game itself scores. A name rather than a bitfield, because the
                // number means nothing to a dash and these are the game's own language for what you
                // just did well.
                this.AttachDelegate("Arcade.LastTechnique", () => ArcadeLastTechnique());
            }

            // ---------- properties: status ----------
            this.AttachDelegate("Dash.WheelOk", () =>
            {
                // Snapshot _device: the recovery worker nulls it between a
                // poll's null check and the dereference otherwise (teardown
                // window NRE thrown into SimHub's property engine).
                var d = _device;
                return d != null && !d.StreamFaulted
                    && System.Threading.Volatile.Read(ref _recoveryInProgress) == 0;
            });
            this.AttachDelegate("Dash.WheelStatus",  () => StreamStatus);

            // ---------- properties: steering rotation ----------
            //
            // For a dash to draw the wheel's rotation: the range it is at now
            // (ours, else what it reports, else its full travel), the widest it
            // turns, whether the plugin set the range, and where the rim is in
            // degrees from center (right positive). Field reads only: SimHub
            // polls every attached delegate on its update tick.
            this.AttachDelegate("SteeringRotation.Degrees",    () => SteeringRangeCurrentDeg);
            this.AttachDelegate("SteeringRotation.MaxDegrees", () => SteeringRangeMaxDeg);
            this.AttachDelegate("SteeringRotation.SetByPlugin", () => SteeringRangeOnWheelDeg > 0);
            this.AttachDelegate("SteeringRotation.RimAngle",   () =>
            {
                float a = SteeringRangeRimAngleDeg;
                return float.IsNaN(a) ? 0.0 : Math.Round(a, 1);
            });

            // ---------- properties: rev lights, for a dash to mirror ----------
            //
            // The wheel's rev strip, published so a dashboard can draw the same
            // thing on screen. This is the ONE lighting path with no hardware
            // caveat attached: it sends nothing to the wheel, so it cannot cut a
            // game's force feedback, and it works in every title including the
            // ones where we never drive an LED and the ones the plugin disables
            // itself for. A user whose game lights its own wheel still gets the
            // car's real pattern on their dash.
            //
            // Per-LED rather than one blob so a dash can bind ten rectangles
            // directly, with no string parsing in a formula.
            //
            // Registered only when the feature is unlocked. They are harmless to
            // evaluate, but SimHub polls every attached delegate on its update
            // tick and this project already knows dashboards are sensitive to
            // binding count, so a user who never entered the code should not
            // carry twenty-four more entries in the property tree.
            if (Settings?.LightsyncTabUnlocked == true)
            {
                this.AttachDelegate("Dash.Lights.Count",   () => DashLightCount);
                this.AttachDelegate("Dash.Lights.Level",   () => DashLightLevel);
                this.AttachDelegate("Dash.Lights.Redline", () => DashLightRedline);
                this.AttachDelegate("Dash.Lights.Pattern", () => DashLightPatternName);
                for (int i = 0; i < WheelLedChannel.LedCount; i++)
                {
                    int led = i;   // captured per delegate
                    this.AttachDelegate("Dash.Lights.Led" + (led + 1).ToString("00") + "Color",
                                        () => DashLightColor(led));
                    this.AttachDelegate("Dash.Lights.Led" + (led + 1).ToString("00") + "On",
                                        () => DashLightOn(led));
                }
            }
            this.AttachDelegate("Dash.Game",         () => DashSnap().Game);
            this.AttachDelegate("Dash.CarName",      () => DashSnap().CarName);
            // Built-ins are stored " (default)" but display " (built-in)"
            // everywhere (desktop dropdowns do the same relabel). Applied at
            // the display delegates only; _dashPresetList and the snapshot
            // stay raw because select/apply needs the stored names.
            this.AttachDelegate("Dash.PresetName",   () => BuiltinPresets.ToDisplayName(DashSnap().PresetName));
            // Kept as-is for djson files already deployed on people's phones:
            // "on" has always meant the full plugin, and that is still true.
            this.AttachDelegate("Dash.PluginOn",     () => PluginEnabled);
            // The full answer, for a dash that wants to name the mode. EFFECTIVE, so
            // it agrees with Dash.PluginOn and with the toggle beside it: publishing
            // the stored choice would print "full" next to a switch reading off in
            // any game the plugin had yielded.
            this.AttachDelegate("Dash.MasterMode",   () => ModeLabel(MasterMode));
            this.AttachDelegate("Dash.MasterGain",   () => MasterGain);
            this.AttachDelegate("Dash.AudioGain",    () => ActiveAudioGain);
            this.AttachDelegate("Dash.AudioOn",      () => ActiveAudioEnabled);

            // ---------- properties: car facts ----------
            this.AttachDelegate("Dash.EngineLayout",       () => DashSnap().EngineLayout);
            this.AttachDelegate("Dash.EngineLayoutSource", () => DashSnap().EngineSource);
            this.AttachDelegate("Dash.EnginePin",          () => DashSnap().EnginePin);
            this.AttachDelegate("Dash.Redline",            () => DashSnap().Redline);
            this.AttachDelegate("Dash.RedlineSource",      () => DashSnap().RedlineSource);
            this.AttachDelegate("Dash.MaxRpm",             () => DashSnap().MaxRpm);
            this.AttachDelegate("Dash.Overlay",            () => _dashOverlay);
            this.AttachDelegate("Dash.Tab",                () => _dashTab);
            this.AttachDelegate("Dash.KbdEntry",          () => _dashKbdEntry);
            // Which CELL the caret sits in, for the dash to draw a bar at.
            // Putting a caret character into the text instead shifted
            // everything right of it by one cell, which pushed the tap
            // targets out of step with the letters they sit under.
            this.AttachDelegate("Dash.KbdCaret", () => DashKbdClampCaret(_dashKbdEntry ?? ""));
            this.AttachDelegate("Dash.KbdTitle",          () => _dashKbdTitle);
            this.AttachDelegate("Dash.KbdCaps",           () => _dashKbdCaps);
            this.AttachDelegate("Dash.KeypadEntry",        () => _dashKeypadEntry);
            this.AttachDelegate("Dash.KeypadTitle",        () => _dashKeypadTitle);
            // ---------- properties: tuning save / revert ----------
            this.AttachDelegate("Dash.TuningDirty", () => DashSnap().TuningDirty);
            this.AttachDelegate("Dash.CanRevert",   () => DashSnap().CanRevert);
            this.AttachDelegate("Dash.SaveContext", () =>
            {
                var s = DashSnap();
                string c = s.CarName != "" ? s.CarName : "(no car)";
                string p = s.PresetName != "" ? s.PresetName : "(manual tune)";
                return "CAR  " + c + "      GAME PRESET  " + p;
            });

            // ---------- properties: signal scope (polled at display rate) ----------
            // Index 0 = oldest column (left edge), ScopeCols-1 = newest.
            for (int c = 0; c < ScopeCols; c++)
            {
                int idx = c;
                this.AttachDelegate("Dash.Scope.Tex" + idx, () => _scopeTex[(_scopeHead + idx) % ScopeCols]);
                this.AttachDelegate("Dash.Scope.Ffb" + idx, () => _scopeFfb[(_scopeHead + idx) % ScopeCols]);
            }
            // Auto max force readiness, for the dash button. Confidence rather
            // than a bare boolean so the button can come UP to readiness in view
            // instead of flipping with no warning: a driver watching it fill can
            // tell that pressing is about to be worthwhile.
            // Whether the auto-force row belongs on screen at all: iRacing, with
            // us actually driving the wheel. With the takeover off, the number it
            // sets changes nothing, and a control that does nothing is worse than
            // an absent one. Also gated on having something to act on: in the
            // car now, or the learner has seen driving this session. Before the
            // first drive the row promised SET MAX FORCE with nothing measured
            // (owner rig, 2026-08-15); after a stint it stays up, because the
            // garage is exactly where the tap gets used.
            this.AttachDelegate("Dash.IRacingAutoShow",
                () => ModeBEnabledForActiveGame
                      && ((IRacingStyleAutoHere
                              && (_irFrame != null || IRacingPeakSettled || IRacingPeakConfidence > 0.001))
                          || (IsR3EGame(_activeGame)
                              && (_irFrame != null || R3EPeakSettled || R3EPeakConfidence > 0.001)))
                      ? 1 : 0);
            // The synthesis side's equivalent row. Its learner is continuous, so
            // unlike the iRacing one there is nothing to time and nothing to grey:
            // what a driver needs here is what it has learned so far, and a way to
            // throw it away when a tune or a tire change made it wrong.
            this.AttachDelegate("Dash.ModeBRelearnShow",
                () => !IsIRacingReshapeGame(_activeGame) && ModeBEnabledForActiveGame
                      && _forceMode == ForceModeModeB ? 1 : 0);
            this.AttachDelegate("Dash.ModeBStrengthConf",   () => ModeBStrengthConfidence);
            this.AttachDelegate("Dash.ModeBStrengthScale",  () => ModeBAutoStrengthScale);
            this.AttachDelegate("Dash.ModeBAutoStrengthOn", () => Settings?.ModeBAutoStrength == true ? 1 : 0);
            this.AttachDelegate("Dash.IRacingAutoReady",
                () => (IRacingStyleAutoHere && IRacingPeakSettled)
                      || (IsR3EGame(_activeGame) && R3EPeakSettled) ? 1 : 0);
            this.AttachDelegate("Dash.IRacingAutoConfidence",
                () => IRacingStyleAutoHere ? IRacingPeakConfidence
                    : IsR3EGame(_activeGame) ? R3EPeakConfidence : 0.0);
            // What pressing it would set, so the button can show the number
            // rather than asking the driver to trust it blind. RaceRoom's R3EFFB
            // route shares these delegates so the shipped dash lights up unchanged;
            // its value is a 0..1 normalized peak, not Nm, so the dash's "NM"
            // suffix reads cosmetically there.
            this.AttachDelegate("Dash.IRacingAutoNm",
                () => IRacingStyleAutoHere ? IRacingLearnedMaxNm
                    : IsR3EGame(_activeGame) ? (double)R3EObservedPeak : 0.0);
            this.AttachDelegate("Dash.IRacingMaxForceNm",
                () => IRacingStyleAutoHere ? IRacingEffectiveMaxForceNm
                    : IsR3EGame(_activeGame) ? (double)R3EEffectivePeak : 0.0);
            // Unit for the two numbers above. iRacing's are Nm; RaceRoom's R3EFFB
            // value is a 0..1 normalized peak with no unit, so the dash drops the
            // suffix there instead of mislabeling it "NM".
            this.AttachDelegate("Dash.IRacingAutoUnit",
                () => IRacingStyleAutoHere ? "NM" : "");

            // Live clip state (+1/-1/0, 150 ms hold): drives the rail
            // marker strips on the visualizer.
            this.AttachDelegate("Dash.Scope.FfbClip", () =>
                Stopwatch.GetTimestamp() < System.Threading.Interlocked.Read(ref _dashClipUntilTicks)
                    ? _dashClipSign : 0);
            // Badge + whole-line glow: SOLID 1 while the clip hold is
            // active (still clipping), then decaying linearly to 0 over
            // 1.5 s from the moment clipping stops. The dash binds it to
            // the red badge layer's Opacity and lerps the line color
            // amber -> red by it (formulas have no clock, so the fade is
            // computed here).
            this.AttachDelegate("Dash.Scope.FfbClipGlow", () =>
            {
                long until = System.Threading.Interlocked.Read(ref _dashClipUntilTicks);
                if (until == 0) return 0f;
                long nowT = Stopwatch.GetTimestamp();
                if (nowT < until) return 1f;
                float sec = (float)(nowT - until) / Stopwatch.Frequency;
                float g = 1f - sec / 1.5f;
                return g > 0f ? g : 0f;
            });
            // Spike-reduction badge glow: same contract as FfbClipGlow
            // (solid 1 while the hold is active, then linear fade to 0
            // over 1.5 s); the dash binds it to the yellow SPIKE badge
            // layer's Opacity on the visualizer.
            this.AttachDelegate("Dash.Scope.SpikeGlow", () =>
            {
                long until = System.Threading.Interlocked.Read(ref _dashSpikeUntilTicks);
                if (until == 0) return 0f;
                long nowT = Stopwatch.GetTimestamp();
                if (nowT < until) return 1f;
                float sec = (float)(nowT - until) / Stopwatch.Frequency;
                float g = 1f - sec / 1.5f;
                return g > 0f ? g : 0f;
            });

            // ---------- properties: rev strip (polled at display rate) ----------
            // ---------- properties: Drive screen slots ----------
            // Each box on the Drive screen renders every content option and
            // shows the one whose key matches its slot property, so a change
            // in Settings applies on the next poll with no dash reload.
            for (int sl = 0; sl < DashDriveSlotCount; sl++)
            {
                int idx = sl;
                this.AttachDelegate("Dash.Drive.Slot" + idx, () =>
                {
                    var slots = _dashDriveSlots;
                    return idx < slots.Length ? slots[idx] : "None";
                });
            }
            this.AttachDelegate("Dash.Drive.TwoRows", () => Settings?.DashDriveTwoRows != false);
            // Which boxes this GAME can never fill, for the picker to grey
            // out. Capability, not "is there data this instant": being alone
            // on track is not the same as a game having no opponent data, and
            // a radar tile you cannot pick because nobody else turned up
            // would be wrong about Assetto Corsa.
            this.AttachDelegate("Dash.Drive.Unsupported", () => _dashUnsupported);
            this.AttachDelegate("Dash.Drive.EditSlot", () =>
            {
                switch (_dashDriveEditSlot)
                {
                    case 0: return "TOP LEFT";
                    case 1: return "TOP RIGHT";
                    case 2: return "BOTTOM LEFT";
                    default: return "BOTTOM RIGHT";
                }
            });
            // Friction circle: our own Mode B numbers, not the game's. Util is
            // how much of the tyre's grip the model is using (1 = the limit);
            // the g pair gives the direction the load is coming from, taken
            // from the same accelerations the crash duck reads so the box
            // works on any telemetry source we support.
            this.AttachDelegate("Dash.FlagsOn",     () => Settings?.DashFlagsEnabled == true);
            this.AttachDelegate("Dash.RevCentered", () => Settings?.DashRevStripCentered == true);
            this.AttachDelegate("Dash.SpotterOn", () => Settings?.DashSpotterEnabled != false);
            AttachIncidentProperties();

            // Structural colors the dashboard paints itself with.
            this.AttachDelegate("Dash.Theme.Bg",       () => ActiveDashTheme().Bg);
            this.AttachDelegate("Dash.Theme.Card",     () => ActiveDashTheme().Card);
            this.AttachDelegate("Dash.Theme.CardEdge", () => ActiveDashTheme().CardEdge);
            this.AttachDelegate("Dash.Theme.Sub",      () => ActiveDashTheme().Sub);
            this.AttachDelegate("Dash.Theme.Btn",      () => ActiveDashTheme().Btn);
            this.AttachDelegate("Dash.Theme.BtnEdge",  () => ActiveDashTheme().BtnEdge);
            this.AttachDelegate("Dash.Theme.Tile",     () => ActiveDashTheme().Tile);
            this.AttachDelegate("Dash.Theme.TileOn",   () => ActiveDashTheme().TileOn);
            this.AttachDelegate("Dash.Theme.Text",     () => ActiveDashTheme().Text);
            this.AttachDelegate("Dash.Theme.Muted",    () => ActiveDashTheme().Muted);
            this.AttachDelegate("Dash.Theme.Accent1",  () => ActiveDashTheme().Accent1);
            this.AttachDelegate("Dash.Theme.Accent2",  () => ActiveDashTheme().Accent2);
            this.AttachDelegate("Dash.Theme.Accent3",  () => ActiveDashTheme().Accent3);
            this.AttachDelegate("Dash.Theme.Dim",      () => ActiveDashTheme().Dim);
            this.AttachDelegate("Dash.Theme.Line",     () => ActiveDashTheme().Line);
            // A 0..1 phase over 1.2 s, for anything that should pulse. Derived
            // here rather than in the dash so every connected screen pulses
            // together, the same reason the rev flash is plugin side.
            this.AttachDelegate("Dash.PulseT", () =>
                (Environment.TickCount & 0x7FFFFFFF) % 1200 / 1200f);
            // Radar: per dot a position and a level for its color, plus
            // one level per quadrant so the wedge needs no arithmetic.
            for (int i = 0; i < RadarDots; i++)
            {
                int k = i;   // captured per delegate, not shared
                this.AttachDelegate("Dash.Radar.D" + k + "X", () =>
                { var a = _radarX; return k < a.Length ? a[k] : 9f; });
                this.AttachDelegate("Dash.Radar.D" + k + "Y", () =>
                { var a = _radarY; return k < a.Length ? a[k] : 9f; });
                this.AttachDelegate("Dash.Radar.D" + k + "L", () =>
                { var a = _radarLvl; return k < a.Length ? a[k] : 0; });
            }
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                this.AttachDelegate("Dash.Radar.Q" + k, () =>
                { var a = _radarQuad; return k < a.Length ? a[k] : 0; });
            }
            this.AttachDelegate("Dash.Idle.On",     () => DashIdleActive());
            this.AttachDelegate("Dash.Idle.Style",  () => LiveIdleStyle());
            this.AttachDelegate("Dash.Idle.Name",   () => Settings?.DashIdleDriverName ?? "");
            this.AttachDelegate("Dash.Idle.Number", () => Settings?.DashIdleNumber ?? "");
            this.AttachDelegate("Dash.Idle.NameAbove", () => Settings?.DashIdleNameAbove == true);
            this.AttachDelegate("Dash.Idle.Font", () => Settings?.DashIdleFont ?? "");
            this.AttachDelegate("Dash.Idle.Color",  () =>
            {
                string c = Settings?.DashIdleColor;
                return string.IsNullOrWhiteSpace(c) ? "#FFF2F4F8" : c;
            });
            // Animation phase, 0..1 over 20 s. A PHASE rather than a clock so
            // every curve built on it closes seamlessly at the wrap, and
            // derived plugin-side like the rev flash so every connected dash
            // animates in step rather than each drifting on its own timer.
            this.AttachDelegate("Dash.Idle.T", () =>
                (Environment.TickCount & 0x7FFFFFFF) % IdlePhaseMs / (float)IdlePhaseMs);
            // Plugin status, which is the other half of what an idle screen is
            // for: it is the one time anyone is looking at the dash and not at
            // the road.
            this.AttachDelegate("Dash.Version",   () => DashPluginVersion());
            this.AttachDelegate("Dash.Supporter", () => LastKnownSupporter);
            this.AttachDelegate("Dash.UpdateReady", () =>
                UpdateChecker != null && UpdateChecker.IsUpdateAvailable);
            this.AttachDelegate("Dash.UpdateVersion", () =>
                UpdateChecker != null && UpdateChecker.IsUpdateAvailable
                    ? (UpdateChecker.LatestVersionTag ?? "") : "");
            this.AttachDelegate("Dash.DrivePedals", () => Settings?.DashDrivePedals != false);

            // ---------- properties: Forza dash extras ----------
            // A Forza player usually has "Also forward to SimHub" off, which
            // leaves SimHub's own game properties empty for the whole session,
            // so the Drive tab's tyre / fuel / lap boxes would sit on their
            // "not reported" notice while the data is arriving at OUR
            // listener. These republish what we parse, and the dash prefers
            // them over SimHub's when they are live. Zero means "this title
            // does not report it": Motorsport fills tyre temps and lap data,
            // Horizon leaves parts of it empty, and only the FM2023 packet
            // carries wear at all.
            this.AttachDelegate("Dash.Forza.Live",     () => ForzaUdpSource?.DashExtras != null);
            // Is there a car on a track right now. The Drive boxes use it to
            // decide whether an absent value is a limit of the GAME or just
            // this moment: "this game does not report tire temperatures" is a
            // claim about the title, and pausing is not evidence for it.
            // Frames are arriving, and where a source knows the difference
            // (Forza keeps sending while paused), it says we are on track.
            // A SimHub-fed game has no such flag, so there the stall watchdog
            // is the whole test, which is right: pausing stops its frames.
            this.AttachDelegate("Dash.SessionLive", () =>
                !_telemetryStalled && (_telemetrySource?.IsSessionActive ?? true));
            this.AttachDelegate("Dash.Forza.TempFL",   () => ForzaUdpSource?.DashExtras?.TireTempFL ?? 0f);
            this.AttachDelegate("Dash.Forza.TempFR",   () => ForzaUdpSource?.DashExtras?.TireTempFR ?? 0f);
            this.AttachDelegate("Dash.Forza.TempRL",   () => ForzaUdpSource?.DashExtras?.TireTempRL ?? 0f);
            this.AttachDelegate("Dash.Forza.TempRR",   () => ForzaUdpSource?.DashExtras?.TireTempRR ?? 0f);
            this.AttachDelegate("Dash.Forza.HasWear",  () => ForzaUdpSource?.DashExtras?.HasWear == true);
            this.AttachDelegate("Dash.Forza.WearFL",   () => ForzaUdpSource?.DashExtras?.TireWearFL ?? 0f);
            this.AttachDelegate("Dash.Forza.WearFR",   () => ForzaUdpSource?.DashExtras?.TireWearFR ?? 0f);
            this.AttachDelegate("Dash.Forza.WearRL",   () => ForzaUdpSource?.DashExtras?.TireWearRL ?? 0f);
            this.AttachDelegate("Dash.Forza.WearRR",   () => ForzaUdpSource?.DashExtras?.TireWearRR ?? 0f);
            // Forza reports fuel as a tank fraction, so publish a percentage.
            this.AttachDelegate("Dash.Forza.FuelPct",  () => (ForzaUdpSource?.DashExtras?.FuelFraction ?? 0f) * 100f);
            this.AttachDelegate("Dash.Forza.Boost",    () => ForzaUdpSource?.DashExtras?.Boost ?? 0f);
            this.AttachDelegate("Dash.Forza.BestLap",  () => ForzaUdpSource?.DashExtras?.BestLapSec ?? 0f);
            this.AttachDelegate("Dash.Forza.LastLap",  () => ForzaUdpSource?.DashExtras?.LastLapSec ?? 0f);
            this.AttachDelegate("Dash.Forza.CurLap",   () => ForzaUdpSource?.DashExtras?.CurrentLapSec ?? 0f);
            this.AttachDelegate("Dash.Forza.Position", () => ForzaUdpSource?.DashExtras?.RacePosition ?? 0);
            // ---------- properties: Farming Simulator fuel ----------
            // From the TF4ALL game mod (>= 0.2.21): the tank SimHub's own FS
            // feed also reports, plus the burn rate it does not, which is
            // what makes a time-left readout possible at all. -1 means "not
            // reported" (no mod, older mod, on foot, not an FS session);
            // the fuel box falls back to SimHub's properties on it.
            // The running game is a Farming Simulator title. The fuel box
            // keys its third row on THIS, not on whether a burn rate is
            // reporting this instant: FS is "Time left" even while the
            // engine is off (a rate-keyed row flipped to a meaningless
            // "Laps left --" at every shutdown), racing is "Laps left".
            this.AttachDelegate("Dash.Fs.Game", () =>
                _activeGame != null
                && _activeGame.StartsWith("FarmingSimulator", StringComparison.Ordinal));
            this.AttachDelegate("Dash.Fs.FuelPct",     () => _fsPipeSource?.FuelPercent ?? -1f);
            // Level and its unit travel together and BOTH honor SimHub's
            // fuel-unit setting, so the number can never disagree with the
            // label beside it. The tank stays native inside the plugin (the
            // drain math is a ratio, so the unit cancels out); this is the
            // display edge, the same place SimHub converts its own Fuel.
            this.AttachDelegate("Dash.Fs.FuelL",       () => DashFsFuelLevel());
            this.AttachDelegate("Dash.Fs.FuelUnit",    () => DashFsFuelUnit());
            this.AttachDelegate("Dash.Fs.FuelMinLeft", () => _fsPipeSource?.FuelMinutesLeft ?? -1f);
            // Gear and speed off the live frame, so the Drive tab's center
            // works on whichever telemetry source is running rather than
            // only when SimHub is being fed. Empty gear and a zero speed
            // read as "no telemetry", which the dash falls back from.
            this.AttachDelegate("Dash.Gear",     () => _telemetryStalled ? "" : _dashLiveGear);
            this.AttachDelegate("Dash.SpeedKmh", () => _telemetryStalled ? 0f : _dashLiveSpeedKmh);
            // Inputs box. Throttle and steering come off the frame (so they
            // work on every source we support); brake rides the Forza extras
            // because the force path never needed it and it is not on the
            // frame. Steering has no SimHub equivalent at all.
            this.AttachDelegate("Dash.Throttle", () => _telemetryStalled ? 0f : _dashLiveThrottle);
            this.AttachDelegate("Dash.Steer",    () => _telemetryStalled ? -2f : _dashLiveSteer);
            this.AttachDelegate("Dash.Brake",    () => ForzaUdpSource?.DashExtras?.Brake01 ?? 0f);
            // -1 means "this source does not report it", which the inputs box
            // reads as "hide the bar". A clutch or handbrake that is genuinely
            // released reports 0 and still draws, so an automatic shows an
            // empty clutch bar rather than losing it.
            this.AttachDelegate("Dash.Clutch",    () => (float?)ForzaUdpSource?.DashExtras?.Clutch01 ?? -1f);
            this.AttachDelegate("Dash.Handbrake", () => (float?)ForzaUdpSource?.DashExtras?.Handbrake01 ?? -1f);
            // Grip in use, for the friction circle: the tyre model's own
            // utilization, nothing else. The ring is the grip peak, so
            // breaching it means the loaded axle is sliding, which is the
            // friction-circle reading of "grip gone in that direction".
            // Games without slip data do NOT get an imitation (measured g
            // is just the g circle again): SlipOn is the box's data test,
            // and the capability learner greys the picker tile. The g pair
            // gives the direction the load comes from.
            this.AttachDelegate("Dash.Drive.Util",   () => DashGripUse());
            this.AttachDelegate("Dash.Drive.SlipOn", () => _dashSlipSeen);
            this.AttachDelegate("Dash.Drive.GLat",  () => _lastSwayAccel  / 9.81f);
            this.AttachDelegate("Dash.Drive.GLong", () => _lastSurgeAccel / 9.81f);

            // Auto hands the strip to the wheel: colors, direction and fill all
            // come from Dash.Lights.*, so the dash draws the rim. The dash falls
            // back to its own strip (and to RevOutsideIn for its direction)
            // whenever Dash.Lights.Count reads 0, which is every rig without a
            // level-capable Logitech wheel, so this is safe to default on.
            this.AttachDelegate("Dash.RevAuto", () => Settings?.DashRevStripAuto != false);
            this.AttachDelegate("Dash.RevOutsideIn", () => Settings?.DashRevStripOutsideIn == true);
            this.AttachDelegate("Dash.Rpm", () => _telemetryStalled ? 0 : (int)_dashLiveRpm);
            this.AttachDelegate("Dash.RpmPct", () =>
            {
                if (_telemetryStalled) return 0f;
                float rpm = _dashLiveRpm;
                int redline = RevLimiter?.EffectiveRedlineRpm ?? 0;
                if (redline < 500 || rpm <= 0f) return 0f;
                float pct = rpm / redline * 100f;
                return pct > 120f ? 120f : pct;
            });
            // Flash gate for the rev strip: steady true below the redline,
            // blinking at/above it. Cadence AND phase deliberately match the
            // wheel's own rev lights (RpmLedController.OnFrame): the same
            // UTC-ms clock and the same 185 ms half-period (~2.7 Hz, the
            // iRacing-style shift blink), so a wheel-mounted remote flashes
            // in step with the rim LEDs. The on-condition mirrors the
            // wheel's redline latch too (on AT the line, released below 99%
            // of it) so both start and stop flashing at the same moments.
            this.AttachDelegate("Dash.RevFlash", () =>
            {
                if (_telemetryStalled) { _dashRevFlashLatch = false; return true; }
                float rpm = _dashLiveRpm;
                int redline = RevLimiter?.EffectiveRedlineRpm ?? 0;
                if (redline < 500) { _dashRevFlashLatch = false; return true; }
                if (_dashRevFlashLatch) { if (rpm < redline * 0.99f) _dashRevFlashLatch = false; }
                else if (rpm >= redline) _dashRevFlashLatch = true;
                if (!_dashRevFlashLatch) return true;
                long nowMs = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
                return ((nowMs / 185L) & 1L) == 0L;
            });
            this.AttachDelegate("Dash.Readout", () =>
            {
                if (_dashReadout.Length == 0) return "";
                int rage = unchecked(Environment.TickCount - _dashReadoutAtTick);
                return rage < 0 || rage > DashReadoutMs ? "" : _dashReadout;
            });
            this.AttachDelegate("Dash.Toast", () =>
            {
                if (_dashToast.Length == 0) return "";
                int age = unchecked(Environment.TickCount - _dashToastAtTick);
                return age < 0 || age > DashToastMs ? "" : _dashToast;
            });

            // ---------- properties: preset picker ----------
            this.AttachDelegate("Dash.CarPresetName",    () => BuiltinPresets.ToDisplayName(DashSnap().CarPresetName));
            this.AttachDelegate("Dash.Preset.Title",     () => _dashPresetTitle);
            // Current + slots relabel identically, so the djson's
            // slot-equals-current highlight match still holds.
            this.AttachDelegate("Dash.Preset.Current",   () => BuiltinPresets.ToDisplayName(_dashPresetCurrent));
            this.AttachDelegate("Dash.Preset.PageLabel", () =>
            {
                var list = _dashPresetList;
                int pages = Math.Max(1, (list.Length + DashPresetRows - 1) / DashPresetRows);
                return (Math.Min(_dashPresetPage, pages - 1) + 1) + "/" + pages;
            });
            for (int slot = 1; slot <= DashPresetRows; slot++)
            {
                int idx = slot - 1;
                this.AttachDelegate("Dash.Preset.Slot" + slot, () =>
                {
                    var list = _dashPresetList;
                    int i = _dashPresetPage * DashPresetRows + idx;
                    return i >= 0 && i < list.Length ? BuiltinPresets.ToDisplayName(list[i]) : "";
                });
            }

            // ---------- properties + actions: per effect ----------
            foreach (var fx in _dashFx)
            {
                var f = fx;   // capture per iteration
                this.AttachDelegate("Dash.Fx." + f.Key + ".On", () =>
                    Settings != null && f.GetOn());
                this.AddAction("DashFx" + f.Key + "Toggle", (a, b) =>
                    DashMutateFx(f, () => f.SetOn(!f.GetOn())));
                if (f.GetGain == null) continue;
                this.AttachDelegate("Dash.Fx." + f.Key + ".Gain", () =>
                    Settings == null ? 0f : f.GetGain());
                this.AddAction("DashFx" + f.Key + "GainUp", (a, b) =>
                    DashMutateFx(f, () => f.SetGain(DashStepGain(f.GetGain(), up: true, max: f.Max))));
                this.AddAction("DashFx" + f.Key + "GainDown", (a, b) =>
                    DashMutateFx(f, () => f.SetGain(DashStepGain(f.GetGain(), up: false, max: f.Max))));
                this.AddAction("DashFx" + f.Key + "GainOpen", (a, b) =>
                    DashOpenKeypad("fx:" + f.Key, f.Key.ToUpperInvariant() + " GAIN (now "
                        + (Settings == null ? 0f : f.GetGain()).ToString("0.###")
                        + ", max " + f.Max.ToString("0.##") + ")", 0f, f.Max));
            }

            // Audio capture is a peer voice, not a TelemetryEffect: it goes
            // through the live setters (same path as the home Feedback tile)
            // and ApplyAudioCaptureSettings, not ApplyActiveCarOverride.
            this.AttachDelegate("Dash.Fx.Audio.On",   () => ActiveAudioEnabled);
            this.AttachDelegate("Dash.Fx.Audio.Gain", () => ActiveAudioGain);
            this.AddAction("DashFxAudioToggle", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                // Stage into the car layer first, exactly like the desktop's
                // audio handlers: without this the edit lands on the GLOBAL
                // audio settings, so the UNSAVED bar lights but REVERT finds
                // nothing to undo and the change is already permanent.
                EnsureSectionDraft(SectionKind.Audio);
                SetActiveAudioEnabledLive(!ActiveAudioEnabled);
                PersistSettings();
                DashRecordDirty(SectionKind.Audio);
                RaiseDashRemoteChanged();
            });
            this.AddAction("DashAudioGainUp",   (a, b) => DashNudgeAudioGain(+DashAudioGainStep));
            this.AddAction("DashAudioGainDown", (a, b) => DashNudgeAudioGain(-DashAudioGainStep));

            // Row slots for the Effects screen (Audio included; it is a
            // peer voice but occupies a row like any effect). -1 = hidden
            // for the active game; the djson rows bind Visible + position
            // to these so the grid packs per game.
            foreach (var fxKey in DashFxDisplayOrder)
            {
                var kk = fxKey;
                this.AttachDelegate("Dash.Fx." + kk + ".Slot", () =>
                {
                    var slots = DashSnap().FxSlots;
                    return slots != null && slots.TryGetValue(kk, out int v) ? v : 0;
                });
            }

            // ---------- properties + actions: Telemetry FFB (Tele-FFB tab) ----------
            // Mode B settings are global (no preset/car scope), so the
            // mutate path is the master-gain shape and none of this touches
            // the UNSAVED/SAVE bar. Supported/On ride the snapshot: the
            // enabled check walks the ModeBGameEnabled dictionary.
            this.AttachDelegate("Dash.ModeB.Supported",   () => DashSnap().ModeBSupported);
            this.AttachDelegate("Dash.ModeB.On",          () => DashSnap().ModeBOn);
            this.AttachDelegate("Dash.ModeB.RevLightsOn", () => Settings?.ModeBRevLightsEnabled != false);
            // Spring-mode game flavor of the same screen: the djson swaps
            // the Forza rows for the FS set on SpringGame. Spring emulation
            // itself has no enable tile (owner call 2026-08-08: it is how
            // Farming Simulator works, not an option), so the FS tile pair
            // is Terrain feel + rev lights. Terrain is settings-only live
            // apply, the same contract as the desktop SpringTerrain_Changed.
            this.AttachDelegate("Dash.ModeB.SpringGame",  () => DashSnap().ModeBSpringGame);
            this.AttachDelegate("Dash.ModeB.TerrainOn",   () => Settings?.SpringModeTerrainEnabled != false);
            this.AddAction("DashSpringTerrainToggle", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                Settings.SpringModeTerrainEnabled = !Settings.SpringModeTerrainEnabled;
                PersistSettings();
                RaiseDashRemoteChanged();
            });
            // Auto max force, bindable to a wheel button. This is the one control
            // whose natural moment is ON TRACK, at the end of a clean lap, when
            // the peak is freshest. Making the driver alt-tab to press it is
            // asking them to lose the very data it depends on.
            // ONE bind for "recalibrate this car's force to what you have seen",
            // dispatched on the live mode. Both sides mean the same thing to the
            // driver and neither is worth a second button on a wheel that has few.
            //
            // They are not symmetric underneath, and the toast has to carry that,
            // because on a wheel button it is the entire feedback. iRacing ADOPTS
            // a learned number: the apply half needs a human because nothing is
            // applied continuously. Mode B DISCARDS one: its apply half is already
            // automatic, so the only half left for a human is the reset. So the
            // same press is constructive in one game and destructive in the other,
            // and the message must say which happened rather than "done".
            this.AddAction("CalibrateCarForce", (a, b) =>
            {
                DashNoteActivity();
                if (IRacingStyleAutoHere)
                {
                    // Refusing early is the point: pressing on an out-lap would
                    // set Max force from a peak the car has not reached yet,
                    // making everything too strong, and nothing would say why.
                    if (!IRacingPeakSettled)
                    {
                        DashToast(IRacingObservedPeakNm <= 0.5
                            ? Loc.T("DashRemote_DRIVELAPFIRST")
                            : Loc.T("DashRemote_STILLLEARNINGCARKEEP"));
                        return;
                    }
                    double applied = ApplyIRacingAutoMaxForce();
                    DashToast(applied > 0.5
                        ? Loc.F("DashRemote_PEAKFORCESETNM_Fmt", applied.ToString("F1", System.Globalization.CultureInfo.InvariantCulture))
                        : Loc.T("DashRemote_NOTHINGLEARNEDYET"));
                    RaiseDashRemoteChanged();
                    return;
                }
                // RaceRoom R3EFFB adopts its learned peak the same way iRacing does.
                if (IsR3EGame(_activeGame) && ModeBEnabledForActiveGame)
                {
                    if (!R3EPeakSettled)
                    {
                        DashToast(R3EObservedPeak <= 0.02f
                            ? Loc.T("DashRemote_DRIVELAPFIRST")
                            : Loc.T("DashRemote_STILLLEARNINGCARKEEP"));
                        return;
                    }
                    float appliedR3e = ApplyR3EAutoStrength();
                    DashToast(appliedR3e > 0.01f
                        ? Loc.F("DashRemote_CARMAXSET_Fmt", appliedR3e.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                        : Loc.T("DashRemote_NOTHINGLEARNEDYET"));
                    RaiseDashRemoteChanged();
                    return;
                }
                if (ModeBEnabledForActiveGame && _forceMode == ForceModeModeB)
                {
                    string status = RequestGripCalReset();
                    // The queue path answers "no car variant loaded yet" with a
                    // sentence rather than a wipe, so it has to say which one.
                    DashToast(status != null && status.StartsWith("No car", StringComparison.OrdinalIgnoreCase)
                        ? Loc.T("DashRemote_NOCARLOADEDYET")
                        : Loc.T("DashRemote_RELEARNINGCARSCRATCH"));
                    RaiseDashRemoteChanged();
                    return;
                }
                DashToast(string.IsNullOrEmpty(_activeGame)
                    ? Loc.T("DashRemote_NOGAMERUNNINGSTART")
                    : Loc.T("DashRemote_NOTHINGCALIBRATEGAME"));
            });

            this.AddAction("DashModeBToggle", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                if (!ActiveGameSupportsModeB)
                {
                    DashToast(string.IsNullOrEmpty(_activeGame)
                        ? Loc.T("DashRemote_NOGAMERUNNINGSTART")
                        : Loc.T("DashRemote_TELEMETRYFFBNOTAVAILABLE"));
                    return;
                }
                // Applies live + persists; per-game flag, deliberately not
                // part of the shared recipe.
                SetModeBEnabledForActiveGame(!ModeBEnabledForActiveGame);
                _dashSnapValid = false;
                RaiseDashRemoteChanged();
            });
            this.AddAction("DashModeBRevLightsToggle", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                Settings.ModeBRevLightsEnabled = !Settings.ModeBRevLightsEnabled;
                PersistSettings();
                // Desktop parity (ModeBRevLights_Changed): douse the rim
                // LEDs immediately on disable instead of leaving the last
                // frame lit until the next natural write.
                if (!Settings.ModeBRevLightsEnabled) TurnOffRpmLeds();
                RaiseDashRemoteChanged();
            });
            // Tap the gear column on the Drive tab to switch the rev strip
            // between full width and the gear column. It is the one dash
            // setting you want to try rather than reason about, and the
            // column has no other tap target, so the whole thing is the
            // control. Also on a Settings checkbox for discoverability.
            // Dismiss idle for this stop. Deliberately NOT a setting: it
            // clears itself the moment the car moves, so a tap means "not
            // now" rather than "never again".
            this.AddAction("DashIdleExit", (a, b) =>
            {
                DashNoteActivity();
                _dashIdleDismissed = true;
                RaiseDashRemoteChanged();
            });
            // Change what a Drive box shows, from the dash. Four openers and
            // one tile per content type: the picker applies to whichever box
            // was tapped, so the tiles do not need to know about slots.
            for (int i = 0; i < DashDriveSlotCount; i++)
            {
                int slot = i;   // captured per action, not shared
                this.AddAction("DashDriveBoxOpen" + slot, (a2, b2) =>
                {
                    DashNoteActivity();
                    _dashDriveEditSlot = slot;
                    _dashOverlay = "drivebox";
                    RaiseDashRemoteChanged();
                });
            }
            for (int i = 0; i < DashDriveContentKeys.Length; i++)
            {
                int idx = i;
                this.AddAction("DashDriveBoxPick" + idx, (a2, b2) =>
                {
                    if (Settings == null) return;
                    DashNoteActivity();
                    var cur = GetDashDriveSlots();
                    int slot = _dashDriveEditSlot;
                    if (slot < 0 || slot >= cur.Length) { _dashOverlay = ""; return; }
                    cur[slot] = DashDriveContentKeys[idx];
                    // Stored as a plain list of four, which is what the
                    // sanitizer expects to read back. Which list it lands in
                    // is the per-game setting's business, not the picker's.
                    SetDashDriveSlots(cur);
                    PersistSettings();
                    RefreshDashTabSlots();
                    _dashOverlay = "";
                    DashToast(Loc.F("DashRemote_BOXSET_Fmt", Loc.Upper(DashDriveContentLabels[idx])));
                    RaiseDashRemoteChanged();
                });
            }
            this.AddAction("DashDriveBoxCancel", (a2, b2) =>
            {
                _dashOverlay = "";
                RaiseDashRemoteChanged();
            });
            this.AddAction("DashRevStripSpanToggle", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                Settings.DashRevStripCentered = !Settings.DashRevStripCentered;
                PersistSettings();
                DashToast(Settings.DashRevStripCentered
                    ? Loc.T("DashRemote_REVSTRIPOVERGEAR")
                    : Loc.T("DashRemote_REVSTRIPFULLWIDTH"));
                RaiseDashRemoteChanged();
            });
            foreach (var kb in _dashModeB)
            {
                var k = kb;   // capture per iteration
                this.AttachDelegate("Dash.ModeB." + k.Key, () =>
                {
                    var s = Settings;
                    return s == null ? 0f : k.Get(s);
                });
                this.AddAction("DashModeB" + k.Key + "Up",   (a, b) => DashNudgeModeB(k, +k.Step));
                this.AddAction("DashModeB" + k.Key + "Down", (a, b) => DashNudgeModeB(k, -k.Step));
                this.AddAction("DashModeB" + k.Key + "Open", (a, b) =>
                {
                    var s = Settings;
                    if (s == null) return;
                    DashOpenKeypad("modeb:" + k.Key,
                        k.Label + " (now " + k.Get(s).ToString(k.Fmt) + ", "
                        + k.Min.ToString("0.##") + "-" + k.Max.ToString("0.##") + ")",
                        k.Min, k.Max);
                });
            }

            // ---------- actions: global ----------
            // Master gain reuses NudgeMasterGain (applies + persists + raises
            // MasterGainChangedExternally) with the user's configured step.
            this.AddAction("DashMasterGainUp",   (a, b) => { DashNoteActivity(); NudgeMasterGain(+MasterGainStep); });
            this.AddAction("DashMasterGainDown", (a, b) => { DashNoteActivity(); NudgeMasterGain(-MasterGainStep); });
            this.AddAction("DashPluginToggle",   (a, b) =>
            {
                DashNoteActivity();
                // Acts on the EFFECTIVE state, as it always did, so one tap still
                // turns the plugin on for the game you are in. A three-way cycle
                // here read as a dead toggle: in a game the plugin had auto-yielded,
                // the first tap moved to lights only and Dash.PluginOn stayed false,
                // so it took three taps to do what one used to, via a mode the user
                // never asked for. Lights only stays reachable from the settings
                // panel, and off returns you to it if that is where you were.
                SetMasterEnabledFromToggle(!PluginEnabled);
                RaiseDashRemoteChanged();
            });

            // ---------- properties + actions: tab-bar navigation ----------
            // The bar is six position-fixed SLOTS; each binds its label,
            // visibility and highlight to these properties and fires the
            // slot action, and the plugin maps slots to screens per the
            // user's layout. Direct DashTabSelect<screen> actions stay
            // registered for compatibility with an older deployed djson.
            for (int i = 0; i < DashTabCount; i++)
            {
                int slot = i;
                this.AttachDelegate("Dash.TabSlot" + slot + ".Label", () =>
                {
                    var slots = _dashTabSlots;
                    return slot < slots.Length ? DashTabNames[slots[slot]] : "";
                });
                this.AttachDelegate("Dash.TabSlot" + slot + ".On", () =>
                    slot < _dashTabSlots.Length);
                this.AttachDelegate("Dash.TabSlot" + slot + ".Active", () =>
                {
                    var slots = _dashTabSlots;
                    return slot < slots.Length && slots[slot] == _dashTab;
                });
                this.AddAction("DashTabSlotSelect" + slot, (a, b) =>
                {
                    var slots = _dashTabSlots;
                    if (slot >= slots.Length) return;
                    DashSelectTab(slots[slot]);
                });
                this.AddAction("DashTabSelect" + slot, (a, b) => DashSelectTab(slot));
            }

            // ---------- actions: engine layout picker ----------
            this.AddAction("DashEngineLayoutOpen",  (a, b) =>
            {
                if (!DashRequireCar()) return;
                _dashOverlay = "layout";
            });
            this.AddAction("DashEngineLayoutClose", (a, b) => { _dashOverlay = ""; });
            foreach (Effects.EngineLayout layout in Enum.GetValues(typeof(Effects.EngineLayout)))
            {
                // Custom needs a pattern picked from the library, a desktop
                // flow; the dash still DISPLAYS Custom when a variant uses it.
                if (layout == Effects.EngineLayout.Custom) continue;
                var l = layout;
                this.AddAction("DashEngineLayoutSet_" + l, (a, b) => DashSetEngineLayout(l));
            }

            // ---------- actions: redline steppers ----------
            this.AddAction("DashRedlineUp",   (a, b) => DashNudgeRedline(+50));
            this.AddAction("DashRedlineDown", (a, b) => DashNudgeRedline(-50));

            // ---------- actions: shared numeric keypad ----------
            // One keypad serves every tap-to-type value; the open action
            // stamps the target + a title that shows the current value.
            this.AddAction("DashRedlineOpen", (a, b) =>
            {
                if (!DashRequireCar()) return;
                int cur = GetActiveVariantUserRedline() ?? (RevLimiter?.EffectiveRedlineRpm ?? 0);
                DashOpenKeypad("redline",
                    "REDLINE RPM (" + (cur >= 500 ? "now " + cur + ", " : "") + "500-25000)",
                    500f, 25000f);
            });
            this.AddAction("DashMasterGainOpen", (a, b) =>
                DashOpenKeypad("master", "MASTER GAIN (now " + MasterGain.ToString("0.00") + ", max 2)", 0f, 2f));
            this.AddAction("DashAudioGainOpen", (a, b) =>
                DashOpenKeypad("audio", "AUDIO GAIN (now " + ActiveAudioGain.ToString("0.00") + ", max 3)", 0f, DashAudioGainMax));
            // ---------- on-screen keyboard ----------
            this.AddAction("DashCarNameOpen", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                if (!DashRequireCar()) return;
                // Prefilled with the name in use, since a rename is usually a
                // correction to what is already there rather than a fresh
                // start. DEL is one tap away if it is not.
                string cur = DashSnap().CarName ?? "";
                _dashKbdEntry = cur.Length > DashKbdMaxLen ? cur.Substring(0, DashKbdMaxLen) : cur;
                _dashKbdCaret = _dashKbdEntry.Length;
                _dashKbdTarget = "carname";
                _dashKbdTitle = "CAR NAME";
                _dashKbdCaps = false;
                _dashOverlay = "kbd";
            });
            this.AddAction("DashKbdCancel", (a, b) =>
                { _dashOverlay = ""; _dashKbdEntry = ""; _dashKbdTarget = ""; });
            this.AddAction("DashKbdCaps", (a, b) => { _dashKbdCaps = !_dashKbdCaps; });
            this.AddAction("DashKbdBack", (a, b) =>
            {
                var e = _dashKbdEntry ?? "";
                int c = DashKbdClampCaret(e);
                if (c == 0) return;              // nothing to the left of it
                _dashKbdEntry = e.Remove(c - 1, 1);
                _dashKbdCaret = c - 1;
            });
            this.AddAction("DashKbdLeft", (a, b) =>
            {
                int c = DashKbdClampCaret(_dashKbdEntry ?? "");
                if (c > 0) _dashKbdCaret = c - 1;
            });
            this.AddAction("DashKbdRight", (a, b) =>
            {
                var e = _dashKbdEntry ?? "";
                int c = DashKbdClampCaret(e);
                if (c < e.Length) _dashKbdCaret = c + 1;
            });
            // One tap target per character cell in the entry line. Tapping
            // past the end of the text lands at the end, which is what the
            // gesture means there.
            for (int cell = 0; cell <= DashKbdMaxLen; cell++)
            {
                int at = cell;   // capture per iteration
                this.AddAction("DashKbdCaret" + at, (a, b) =>
                {
                    var e = _dashKbdEntry ?? "";
                    _dashKbdCaret = at > e.Length ? e.Length : at;
                });
            }
            this.AddAction("DashKbdSpace", (a, b) => DashKbdAppend(' '));
            foreach (char ch in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
            {
                char c = ch;   // capture per iteration
                this.AddAction("DashKbd" + c, (a, b) => DashKbdAppend(c));
            }
            this.AddAction("DashKbdDash", (a, b) => DashKbdAppend('-'));
            this.AddAction("DashKbdDot",  (a, b) => DashKbdAppend('.'));
            this.AddAction("DashKbdSet", (a, b) =>
            {
                if (Settings == null) return;
                DashNoteActivity();
                string name = (_dashKbdEntry ?? "").Trim();
                if (_dashKbdTarget != "carname") { _dashOverlay = ""; return; }
                // Checked here so the reason can be said out loud. The save
                // itself just returns on a name it will not take, which from
                // the dash looks like the button did nothing.
                if (name.Length < 2)  { DashToast(Loc.T("DashRemote_NAMETOOSHORT")); return; }
                if (name.Length > 96) { DashToast(Loc.T("DashRemote_NAMETOOLONG")); return; }
                // The SAME call the desktop makes. A second save path would be
                // a second set of rules about what a name is, what gets
                // shared and what gets deduped, and they would drift.
                CarNameShareFlow.SetNameAndMaybeShare(this, _activeGame, _activeCarId, name, null);
                _dashOverlay = "";
                _dashKbdEntry = "";
                _dashKbdTarget = "";
                _dashSnapValid = false;   // the header shows the new name at once
                RaiseDashRemoteChanged();
                DashToast(Loc.T("DashRemote_CARRENAMED"));
            });

            this.AddAction("DashKeypadCancel", (a, b) => { _dashOverlay = ""; _dashKeypadEntry = ""; _dashKeypadTarget = ""; });
            this.AddAction("DashKeypadBack", (a, b) =>
            {
                _dashKeypadTitle = _dashKeypadBaseTitle;   // typing clears any error
                var e = _dashKeypadEntry;
                if (e.Length > 0) _dashKeypadEntry = e.Substring(0, e.Length - 1);
            });
            this.AddAction("DashKeypadDot", (a, b) =>
            {
                _dashKeypadTitle = _dashKeypadBaseTitle;
                // Redline is integer-only; gains take one decimal point.
                if (_dashKeypadTarget == "redline") return;
                var e = _dashKeypadEntry;
                if (e.Length < 6 && !e.Contains(".")) _dashKeypadEntry = (e.Length == 0 ? "0." : e + ".");
            });
            for (int d = 0; d <= 9; d++)
            {
                var digit = d;
                this.AddAction("DashKeypadDigit" + digit, (a, b) =>
                {
                    _dashKeypadTitle = _dashKeypadBaseTitle;
                    var e = _dashKeypadEntry;
                    if (e.Length < 6) _dashKeypadEntry = e + digit;
                });
            }
            this.AddAction("DashKeypadSet", (a, b) => DashCommitKeypadEntry());

            // ---------- actions: preset picker ----------
            this.AddAction("DashPresetOpenGame", (a, b) => DashOpenPresetPicker("game"));
            this.AddAction("DashPresetOpenCar",  (a, b) => DashOpenPresetPicker("car"));
            this.AddAction("DashPresetClose",    (a, b) =>
            {
                _dashOverlay = "";
                _dashPresetScope = "";
            });
            this.AddAction("DashPresetPrev", (a, b) => DashPresetTurnPage(-1));
            this.AddAction("DashPresetNext", (a, b) => DashPresetTurnPage(+1));
            for (int slot = 1; slot <= DashPresetRows; slot++)
            {
                int idx = slot - 1;
                this.AddAction("DashPresetSelect" + slot, (a, b) => DashPresetSelect(idx));
            }

            // ---------- actions: tuning save / revert ----------
            // SAVE opens the scope chooser (a one-overlay miniature of the
            // desktop save popover); with no car active there is nothing
            // car-scoped to choose, so it saves straight to the game preset.
            this.AddAction("DashTuneSaveOpen", (a, b) =>
            {
                DashNoteActivity();
                if (IsOfflineEditing || IsOfflineEditingCar)
                {
                    DashToast(Loc.T("DashRemote_BLOCKEDFINISHPRESETEDIT"));
                    return;
                }
                if (!DashHasDirty()) { DashToast(Loc.T("DashRemote_NOUNSAVEDTUNING")); return; }
                if (string.IsNullOrEmpty(_activeCarId)) { DashSaveTuningToGame(); return; }
                _dashOverlay = "savescope";
            });
            this.AddAction("DashTuneSaveCancel", (a, b) =>
            {
                if (_dashOverlay == "savescope") _dashOverlay = "";
            });
            this.AddAction("DashTuneSaveCar",  (a, b) => { _dashOverlay = ""; DashSaveTuningToCar(); });
            this.AddAction("DashTuneSaveGame", (a, b) => { _dashOverlay = ""; DashSaveTuningToGame(); });
            this.AddAction("DashTuneSaveBoth", (a, b) => { _dashOverlay = ""; DashSaveTuningToBoth(); });
            this.AddAction("DashTuneRevert", (a, b) =>
            {
                DashNoteActivity();
                if (IsOfflineEditing || IsOfflineEditingCar)
                {
                    DashToast(Loc.T("DashRemote_BLOCKEDFINISHPRESETEDIT"));
                    return;
                }
                var dirty = DashDirtySections();
                if (dirty.Length == 0 && DashCarDrift()) dirty = DashAllCarScopeSections();
                if (dirty.Length == 0) { DashToast(Loc.T("DashRemote_NOUNSAVEDTUNING")); return; }
                bool anyReverted = false;
                foreach (var k in dirty)
                {
                    // Car-scoped sections revert their draft (falls back to
                    // the preset with no car). Global-only sections (Master,
                    // Ducking, Spike reduction, Stationary spring) have no
                    // car draft; RevertSectionDraft dead-ended on them with
                    // a car active, leaving the bar lit after a "REVERTED"
                    // toast.
                    try
                    {
                        bool r = SectionHasCarScope(k) ? RevertSectionDraft(k) : RevertSection(k);
                        anyReverted |= r;
                    }
                    catch { }
                }
                if (!anyReverted)
                {
                    // Nothing had a saved baseline to revert to (e.g. an
                    // anchor-less edit with no active preset). Don't clear the
                    // bar or persist over an edit we never undid, and don't
                    // claim success.
                    DashToast(Loc.T("DashRemote_NOTHINGREVERT"));
                    return;
                }
                DashClearDirty();
                PersistSettings();
                DashToast(Loc.T("DashRemote_REVERTEDSAVED"));
                RaiseDashRemoteChanged();
            });

            SimHub.Logging.Current.Info("[TF4ALL] Dash remote bridge registered (properties + actions for the TF4ALL Remote dashboard).");
        }

        // Shared tab switch for slot taps and the legacy direct-select
        // actions. Tapping the already-active tab is a no-op past the
        // overlay drop (the slot buttons stay live on the active slot).
        /// <summary>Step the dash to the next or previous tab, wrapping. Walks
        /// the SLOT list rather than the tab indices, so it follows the order
        /// the user arranged and skips anything they disabled instead of
        /// stopping on a hidden screen.
        ///
        /// Deliberately produces no readout: the dash is the feedback, and
        /// putting the tab name on the wheel would cost the driving screen to
        /// say something the phone already shows.</summary>
        public void CycleDashTab(int direction)
        {
            var slots = _dashTabSlots;
            if (slots == null || slots.Length == 0) return;
            int cur = Array.IndexOf(slots, _dashTab);
            int next = (cur < 0 ? 0 : cur) + (direction < 0 ? -1 : 1);
            if (next < 0) next = slots.Length - 1;
            else if (next >= slots.Length) next = 0;
            DashSelectTab(slots[next]);
        }

        private void DashSelectTab(int tab)
        {
            if (tab < 0 || tab >= DashTabCount) return;
            // Disabled tabs are not navigable: a legacy DashTabSelect action
            // from an old deployed djson (or a slot tap racing a desktop
            // disable) must not park the dash on a hidden screen.
            if (Array.IndexOf(_dashTabSlots, tab) < 0) return;
            DashNoteActivity();
            _dashTab = tab;
            // The dash hides the bar while an overlay is up, so overlay
            // state seen here is stale; drop it rather than strand an open
            // overlay on the new tab.
            _dashOverlay = "";
            _dashPresetScope = "";
            // Record for remember-last-tab. Disk write only while the
            // pref is on (crash resilience); off, the field still
            // rides along with the next ordinary settings save.
            if (Settings != null && Settings.DashLastTab != tab)
            {
                Settings.DashLastTab = tab;
                if (Settings.DashRememberLastTab)
                {
                    try { PersistSettings(); }
                    catch (Exception ex)
                    {
                        SimHub.Logging.Current.Warn(
                            "[TF4ALL] Persist DashLastTab failed: " + ex.Message);
                    }
                }
            }
            // Close the desktop-disable race: if RefreshDashTabSlots
            // published a layout without this tab between the membership
            // check above and the write, re-snap here; whichever of the two
            // runs last leaves a consistent state.
            var slots = _dashTabSlots;
            if (slots.Length > 0 && Array.IndexOf(slots, _dashTab) < 0)
            {
                _dashTab = slots[0];
                _dashOverlay = "";
                _dashPresetScope = "";
            }
        }

        // Shared mutate path for table effects: draft, mutate, push live,
        // persist, notify. Mirrors the settings panel's handler shape
        // (EnsureSectionDraft + ActiveXxx write + Apply) plus the immediate
        // persist that NudgeMasterGain established for headless surfaces.
        private void DashMutateFx(DashFx f, Action mutate)
        {
            if (Settings == null) return;
            DashNoteActivity();
            try
            {
                EnsureSectionDraft(f.Kind);
                mutate();
                ApplyActiveCarOverride();
                PersistSettings();
                DashRecordDirty(f.Kind);
                RaiseDashRemoteChanged();
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error($"[TF4ALL] Dash effect action failed ({f.Key}): {ex.Message}");
            }
        }

        private void DashNudgeAudioGain(float delta)
        {
            if (Settings == null) return;
            DashNoteActivity();
            float next = ActiveAudioGain + delta;
            if (next < 0f) next = 0f;
            if (next > DashAudioGainMax) next = DashAudioGainMax;
            EnsureSectionDraft(SectionKind.Audio);   // car layer, so REVERT can undo it
            // Reaching for the gain on a capture that is off means the user
            // wants to hear it: turning it up otherwise does nothing at all
            // and reads as a broken control. Winding it all the way to zero
            // is the same statement in reverse, so it switches capture off
            // rather than leaving it running on a silent gain.
            if (next <= 0f)
            {
                if (ActiveAudioEnabled) SetActiveAudioEnabledLive(false);
            }
            else if (!ActiveAudioEnabled)
            {
                SetActiveAudioEnabledLive(true);
            }
            SetActiveAudioGainLive(next);
            PersistSettings();   // SetActiveAudioGainLive leaves persisting to the caller
            DashRecordDirty(SectionKind.Audio);
            RaiseDashRemoteChanged();
        }

        private void DashSetEngineLayout(Effects.EngineLayout layout)
        {
            _dashOverlay = "";
            if (Settings == null) return;
            DashNoteActivity();
            if (!DashRequireCar()) return;
            // Auto clears the pin (SaveActiveVariantUserEngine treats Auto as
            // null); returns false when no variant signature exists yet, i.e.
            // no telemetry has been observed for this car.
            if (!SaveActiveVariantUserEngine(layout, null))
            {
                DashToast(Loc.T("DashRemote_NOTSAVEDDRIVECAR"));
                return;
            }
            _dashSnapValid = false;   // show the new pin immediately
            DashTrySilentEngineSubmit(layout);
            RaiseDashRemoteChanged();
        }

        private void DashNudgeRedline(int delta)
        {
            if (Settings == null) return;
            DashNoteActivity();
            if (!DashRequireCar()) return;
            // Step from the user's pin when present, else from the resolved
            // effective value; with nothing resolved yet there is no base to
            // step from - point at the keypad instead.
            int baseRpm = GetActiveVariantUserRedline() ?? (RevLimiter?.EffectiveRedlineRpm ?? 0);
            if (baseRpm < 500)
            {
                DashToast(Loc.T("DashRemote_NOREDLINEKNOWNYET"));
                return;
            }
            int next = baseRpm + delta;
            if (next < 500) next = 500;
            if (next > 25000) next = 25000;
            if (SaveActiveVariantUserRedline(next).HasValue)
            {
                _dashSnapValid = false;
                DashScheduleRedlineShare(next);
                RaiseDashRemoteChanged();
            }
        }

        private void DashOpenKeypad(string target, string title, float min, float max)
        {
            DashNoteActivity();
            _dashKeypadTarget    = target;
            _dashKeypadTitle     = title;
            _dashKeypadBaseTitle = title;
            _dashKeypadMin       = min;
            _dashKeypadMax       = max;
            _dashKeypadEntry     = "";
            _dashOverlay         = "keypad";
        }

        // Validation feedback: swap the title for the error; the digits stay
        // so the user can see and fix what they typed. Any keypress restores
        // the base title.
        private void DashKeypadError(string message)
        {
            _dashKeypadTitle = message;
        }

        // SET on the shared keypad. Invalid / out-of-range entries leave the
        // keypad open with the digits kept and put a specific error (with the
        // field's range) in the title so the user sees WHY it did not take.
        private void DashCommitKeypadEntry()
        {
            if (Settings == null) return;
            DashNoteActivity();
            string target = _dashKeypadTarget;
            string entry  = _dashKeypadEntry;

            if (entry.Length == 0)
            {
                DashKeypadError("TYPE A VALUE, THEN SET");
                return;
            }

            if (target == "redline")
            {
                if (!int.TryParse(entry, out int rpm))
                {
                    DashKeypadError("NOT A WHOLE NUMBER");
                    return;
                }
                if (rpm < 500)   { DashKeypadError("TOO LOW, MINIMUM 500");    return; }
                if (rpm > 25000) { DashKeypadError("TOO HIGH, MAXIMUM 25000"); return; }
                if (!SaveActiveVariantUserRedline(rpm).HasValue)
                {
                    // No variant signature yet (no telemetry observed for
                    // this car) or no active car. Surface it in the keypad
                    // instead of silently keeping the digits.
                    DashKeypadError("NOT SAVED (drive the car a moment first)");
                    SimHub.Logging.Current.Info(
                        $"[TF4ALL] Dash redline set {rpm} rejected: no live variant signature (game='{_activeGame}', car='{_activeCarId}').");
                    return;
                }
                SimHub.Logging.Current.Info($"[TF4ALL] Dash redline set {rpm} saved for '{_activeCarId}'.");
                DashCloseKeypad();
                _dashSnapValid = false;
                DashScheduleRedlineShare(rpm);
                RaiseDashRemoteChanged();
                return;
            }

            if (!float.TryParse(entry, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float v))
            {
                DashKeypadError("NOT A NUMBER");
                return;
            }
            if (v < _dashKeypadMin)
            {
                DashKeypadError("TOO LOW, MINIMUM " + _dashKeypadMin.ToString("0.##"));
                return;
            }
            if (v > _dashKeypadMax)
            {
                DashKeypadError("TOO HIGH, MAXIMUM " + _dashKeypadMax.ToString("0.##"));
                return;
            }

            if (target == "master")
            {
                MasterGain = v;
                PersistSettings();
                try { MasterGainChangedExternally?.Invoke(); } catch { }
                DashCloseKeypad();
                RaiseDashRemoteChanged();
                return;
            }
            if (target == "audio")
            {
                EnsureSectionDraft(SectionKind.Audio);   // car layer, so REVERT can undo it
                // Same reasoning as the steppers: typing a gain in means the
                // user expects to hear it.
                if (!ActiveAudioEnabled && v > 0f) SetActiveAudioEnabledLive(true);
                SetActiveAudioGainLive(v);
                PersistSettings();
                DashRecordDirty(SectionKind.Audio);
                DashCloseKeypad();
                RaiseDashRemoteChanged();
                return;
            }
            if (target.StartsWith("fx:", StringComparison.Ordinal))
            {
                string key = target.Substring(3);
                foreach (var f in _dashFx)
                {
                    if (f.Key != key || f.SetGain == null) continue;
                    DashMutateFx(f, () => f.SetGain(v));
                    DashCloseKeypad();
                    return;
                }
            }
            if (target.StartsWith("modeb:", StringComparison.Ordinal))
            {
                // Range already validated against the min/max stamped at
                // open (the knob's desktop slider range).
                string key = target.Substring(6);
                foreach (var k in _dashModeB)
                {
                    if (k.Key != key) continue;
                    DashSetModeB(k, v);
                    DashCloseKeypad();
                    return;
                }
            }
        }

        private void DashCloseKeypad()
        {
            _dashOverlay = "";
            _dashKeypadEntry = "";
            _dashKeypadTarget = "";
        }

        // ==================================================================
        // Tuning save implementations. Each mirrors a desktop save-popover
        // scope using the same headless plugin paths; toasts carry the
        // outcome since the dash has no dialogs.
        // ==================================================================

        // THIS CAR ONLY: patch the dirty sections into the car's saved
        // preset file. A built-in car preset (or a car with none) cannot be
        // edited in place; mirror the desktop's silent fork instead:
        // SaveActiveCarPresetAs saves the whole live override as a new user
        // car preset and binds it as this car's default.
        private void DashSaveTuningToCar()
        {
            DashNoteActivity();
            if (IsOfflineEditing || IsOfflineEditingCar)
            {
                DashToast(Loc.T("DashRemote_BLOCKEDFINISHPRESETEDIT"));
                return;
            }
            if (string.IsNullOrEmpty(_activeCarId)) { DashToast(Loc.T("DashRemote_NOCARDETECTED")); return; }
            var dirty = DashDirtySections();
            // Car-level drift with no per-section hit: patch every car-scope
            // section, which is a whole-override save through the same path.
            if (dirty.Length == 0 && DashCarDrift()) dirty = DashAllCarScopeSections();
            // Global-only sections (Master, Ducking, Spike reduction,
            // Stationary spring) cannot live in a car file, and
            // SaveSectionToActiveCarOverride refuses them; unfiltered they
            // tripped the fork fallback into minting a junk "<car> tune"
            // preset on EVERY retry whenever cross-tracked desktop drift
            // included one, silently rebinding the car each time.
            var carScoped = new List<SectionKind>();
            bool globalLeftover = false;
            foreach (var k in dirty)
            {
                if (SectionHasCarScope(k)) carScoped.Add(k);
                else globalLeftover = true;
            }
            if (carScoped.Count == 0)
            {
                DashToast(dirty.Length > 0
                    ? Loc.T("DashRemote_THOSECHANGESGAMEWIDE")
                    : Loc.T("DashRemote_NOUNSAVEDTUNING"));
                return;
            }
            string carPresetName = GetActiveCarPresetName(_activeCarId);
            bool carBuiltinLocked = !string.IsNullOrEmpty(carPresetName)
                && IsCarPresetBuiltin(_activeCarId, carPresetName) && !DevMode;
            try
            {
                bool allOk = true;
                foreach (var k in carScoped)
                {
                    if (!SaveSectionToActiveCarOverride(k)) { allOk = false; break; }
                }
                if (!allOk)
                {
                    Settings.CarOverrides.TryGetValue(_activeCarId, out var liveOvr);
                    bool liveEmpty = liveOvr == null || liveOvr.IsEmpty;
                    // Reset-to-default commit: the user cleared every section
                    // (empty live override) on a car bound to a writable user
                    // preset. That's "follow the game default", not a fork -
                    // persist the empty override, which deletes the car file,
                    // exactly as the desktop car Save does. The section-level
                    // save can't express this (it refuses an absent override),
                    // so it misrouted into the fork, which then refused the
                    // empty override and dead-ended with SAVE FAILED.
                    if (liveEmpty && !carBuiltinLocked && !string.IsNullOrEmpty(carPresetName))
                    {
                        bool committed;
                        lock (_carFactsLock) { committed = PersistActiveCarOverride(); }
                        if (!committed) { DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub")); return; }
                        ApplyActiveCarOverride();
                        DashClearDirty();
                        _dashSnapValid = false;
                        DashToast(Loc.T("DashRemote_SAVEDCAR"));
                        RaiseDashRemoteChanged();
                        return;
                    }
                    string name = DashUniqueCarPresetName();
                    bool forked;
                    // Same lock the preset picker's apply takes: the fork now
                    // reloads CarOverrides via SwitchActiveCarPreset, which
                    // can race the data thread's car-change draft handling
                    // when triggered from the dash action thread.
                    lock (_carFactsLock) { forked = SaveActiveCarPresetAs(name); }
                    if (!forked)
                    {
                        DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub"));
                        return;
                    }
                    DashClearDirty();
                    _dashSnapValid = false;
                    DashToast(Loc.F("DashRemote_SAVEDASNEWCAR_Fmt", Loc.Upper(name)));
                    RaiseDashRemoteChanged();
                    return;
                }
                DashClearDirty();
                _dashSnapValid = false;
                DashToast(globalLeftover
                    ? Loc.T("DashRemote_SAVEDCARGAMEWIDE")
                    : Loc.T("DashRemote_SAVEDCAR"));
                RaiseDashRemoteChanged();
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error("[TF4ALL] Dash car save failed: " + ex.Message);
                DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub"));
            }
        }

        // GAME PRESET: the dirty sections become the game default (promoted
        // to the global sections and written into the active preset); the
        // car follows it. A built-in active preset forks to a user copy
        // automatically (same SavePresetAs flow the desktop's fork uses,
        // owner decision 2026-07-21: no desktop-detour errors), and no
        // active preset at all auto-creates one named after the game.
        private void DashSaveTuningToGame()
        {
            DashNoteActivity();
            if (IsOfflineEditing || IsOfflineEditingCar)
            {
                // During a desktop offline edit _activePresetName is pinned
                // to the preset UNDER EDIT; a dash save here would write the
                // half-finished edit baseline into it behind the desktop
                // session's back.
                DashToast(Loc.T("DashRemote_BLOCKEDFINISHPRESETEDIT"));
                return;
            }
            var dirty = DashDirtySections();
            if (dirty.Length == 0) { DashToast(Loc.T("DashRemote_NOUNSAVEDTUNING")); return; }
            string preset = _activePresetName;
            bool fork = string.IsNullOrEmpty(preset) || (IsBuiltinPreset(preset) && !DevMode);
            try
            {
                // Two-phase promote, same as the desktop popover: copy the
                // sections' live values up to the globals BEFORE the preset
                // write (non-destructive), and only release the car layer -
                // which patches the saved car file - AFTER the write is
                // confirmed. The old code promoted (and stripped the car
                // file) up front, so a failed SavePresetAs left the car file
                // already rewritten under a SAVE FAILED toast.
                foreach (var k in dirty) CopySectionToGlobals(k);
                if (fork)
                {
                    string newName = DashUniqueGamePresetName(
                        !string.IsNullOrEmpty(preset) ? preset
                        : (string.IsNullOrEmpty(_activeGame) ? "My preset" : _activeGame));
                    bool reused = false;
                    if (!SavePresetAs(newName))
                    {
                        // Duplicate-content refusal (owner rule: a new name
                        // must not duplicate an existing preset's tuning):
                        // the preset the user wants already exists with
                        // exactly these values, so REUSE it instead of
                        // dead-ending. Any other failure stays an error.
                        string dup = LastLocalDuplicateName;
                        if (string.IsNullOrEmpty(dup))
                        {
                            DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub"));
                            return;
                        }
                        newName = dup;
                        // Keep the user's personal FFB: it's excluded from the
                        // identity hash, so the reused preset's stored FFB
                        // must not yank live wheel strength.
                        ApplyPresetKeepingPersonalFfb(dup);
                        reused = true;
                    }
                    foreach (var k in dirty) ReleaseSectionFromCarLayer(k);
                    // Desktop fork parity (ForkAndSaveAsGamePreset): the fork
                    // is what's playing, so it becomes the game default too.
                    // Without this the built-in re-loads next session and the
                    // fork looks lost. NOT during offline edits: there
                    // _activeGame is pinned to the EDITED preset's game, and
                    // binding would rewrite that game's default behind the
                    // desktop edit session's back.
                    if (!string.IsNullOrEmpty(_activeGame)
                        && !IsOfflineEditing && !IsOfflineEditingCar)
                        SetDefaultPresetForGame(_activeGame, newName);
                    ApplyActiveCarOverride();
                    PersistSettings();
                    DashClearDirty();
                    _dashSnapValid = false;
                    DashToast(reused
                        ? Loc.F("DashRemote_SameAsExistingPreset_Fmt", Loc.Upper(newName))
                        : Loc.F("DashRemote_SavedAsNewPreset_Fmt", Loc.Upper(newName)));
                    RaiseDashRemoteChanged();
                    return;
                }
                bool allSectionsOk = true;
                foreach (var k in dirty)
                {
                    if (!SaveSectionToActivePreset(k)) allSectionsOk = false;
                }
                // Release only after the preset write succeeded for every
                // section; a partial failure leaves the car layer (and the
                // dirty bar) intact so the user can retry.
                if (allSectionsOk)
                    foreach (var k in dirty) ReleaseSectionFromCarLayer(k);
                ApplyActiveCarOverride();
                PersistSettings();
                DashClearDirty();
                _dashSnapValid = false;
                DashToast(allSectionsOk
                    ? Loc.F("DashRemote_SAVEDPRESET_Fmt", Loc.Upper(preset))
                    : Loc.T("DashRemote_PARTLYSAVEDPRESETSee"));
                RaiseDashRemoteChanged();
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error("[TF4ALL] Dash game-preset save failed: " + ex.Message);
                DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub"));
            }
        }

        // Fork/create name for game presets: the built-in's name (or the
        // game's), de-duped the same way the desktop fork does.
        private string DashUniqueGamePresetName(string baseName)
        {
            // Built-ins are STORED with a structural " (default)" suffix; a
            // fork named "Forza Horizon (default) (1)" reads like nonsense,
            // so strip it from the base before de-duping.
            const string defaultSuffix = " (default)";
            if (baseName != null && baseName.EndsWith(defaultSuffix, StringComparison.Ordinal))
                baseName = baseName.Substring(0, baseName.Length - defaultSuffix.Length);
            var existing = new HashSet<string>(PresetNames ?? Enumerable.Empty<string>());
            string name = baseName;
            int i = 1;
            while (existing.Contains(name)) name = baseName + " (" + i++ + ")";
            return name;
        }

        // BOTH: game default + this car keeps its own pinned copy. The car
        // half's writability is decided UP FRONT: SaveSectionToBoth returns
        // okDefault OR okCar, so a refused car write (built-in car preset,
        // no bound car preset) still read as success, the fork fallback
        // never fired, and the toast claimed "+ THIS CAR" while the car
        // file stayed factory and the tune reverted on restart. Global-only
        // sections ride the preset half only.
        private void DashSaveTuningToBoth()
        {
            DashNoteActivity();
            if (IsOfflineEditing || IsOfflineEditingCar)
            {
                DashToast(Loc.T("DashRemote_BLOCKEDFINISHPRESETEDIT"));
                return;
            }
            var dirty = DashDirtySections();
            if (dirty.Length == 0) { DashToast(Loc.T("DashRemote_NOUNSAVEDTUNING")); return; }
            if (string.IsNullOrEmpty(_activeCarId)) { DashSaveTuningToGame(); return; }
            string preset = _activePresetName;
            bool forkPreset = string.IsNullOrEmpty(preset) || (IsBuiltinPreset(preset) && !DevMode);
            string carPresetName = GetActiveCarPresetName(_activeCarId);
            // DEV authoring writes through to a factory car preset (like
            // the THIS-CAR path and desktop do), so a built-in is writable
            // in DevMode; non-dev forks below.
            bool carWritable = !string.IsNullOrEmpty(carPresetName)
                && (!IsCarPresetBuiltin(_activeCarId, carPresetName) || DevMode);
            var carScoped = new List<SectionKind>();
            foreach (var k in dirty)
                if (SectionHasCarScope(k)) carScoped.Add(k);
            try
            {
                // ---- game-preset half (all dirty sections) ----
                string forkName = null;
                bool reusedPreset = false;
                bool presetOk = true;
                if (forkPreset)
                {
                    // Copy (not promote) up front: non-destructive, so a
                    // failed SavePresetAs can't leave the car file stripped.
                    // BOTH keeps the car pinned, so we re-pin the sections
                    // afterward rather than releasing the car layer.
                    foreach (var k in dirty) CopySectionToGlobals(k);
                    forkName = DashUniqueGamePresetName(
                        !string.IsNullOrEmpty(preset) ? preset
                        : (string.IsNullOrEmpty(_activeGame) ? "My preset" : _activeGame));
                    if (!SavePresetAs(forkName))
                    {
                        // Duplicate-content refusal: reuse the identical
                        // existing preset (same rationale as the GAME path),
                        // preserving the user's personal FFB.
                        string dup = LastLocalDuplicateName;
                        if (string.IsNullOrEmpty(dup))
                        {
                            DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub"));
                            return;
                        }
                        forkName = dup;
                        ApplyPresetKeepingPersonalFfb(dup);
                        reusedPreset = true;
                    }
                    // Fork parity with DashSaveTuningToGame: the fork is
                    // what's playing, so it becomes the game default too.
                    if (!string.IsNullOrEmpty(_activeGame))
                        SetDefaultPresetForGame(_activeGame, forkName);
                    // Re-pin the car copy from the globals (which now hold
                    // the saved values) so the car half writes them.
                    foreach (var k in carScoped) SnapshotSectionToCarOverride(k);
                }
                else
                {
                    foreach (var k in dirty)
                    {
                        if (SectionHasCarScope(k))
                        {
                            CopySectionToGlobals(k);
                            SnapshotSectionToCarOverride(k);
                        }
                        if (!SaveSectionToActivePreset(k)) presetOk = false;
                    }
                }

                // ---- car half (car-scoped sections only) ----
                bool carHalfOk = true;
                bool carForked = false;
                string carForkName = null;
                if (carScoped.Count > 0)
                {
                    if (carWritable)
                    {
                        foreach (var k in carScoped)
                        {
                            if (!SaveSectionToActiveCarOverride(k)) { carHalfOk = false; break; }
                        }
                    }
                    else
                    {
                        carHalfOk = false;   // built-in or unbound: fork below
                    }
                    if (!carHalfOk)
                    {
                        carForkName = DashUniqueCarPresetName();
                        // Locked for the same reason as the THIS-CAR fork.
                        lock (_carFactsLock) { carHalfOk = SaveActiveCarPresetAs(carForkName); }
                        carForked = carHalfOk;
                    }
                }

                ApplyActiveCarOverride();
                PersistSettings();
                DashClearDirty();
                _dashSnapValid = false;
                string presetPart = forkName != null
                    ? (reusedPreset ? "SAME AS EXISTING PRESET: " : "SAVED AS NEW PRESET: ") + Loc.Upper(forkName)
                    : (presetOk ? "SAVED TO PRESET" : "PARTLY SAVED TO PRESET (see log)");
                string carPart = carScoped.Count == 0
                    ? ""
                    : carForked ? " + NEW CAR PRESET: " + Loc.Upper(carForkName)
                    : carHalfOk ? " + THIS CAR"
                    : "; CAR COPY FAILED (see log)";
                DashToast(presetPart + carPart);
                RaiseDashRemoteChanged();
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error("[TF4ALL] Dash save-to-both failed: " + ex.Message);
                DashToast(Loc.T("DashRemote_SAVEFAILEDSeeSimHub"));
            }
        }

        // Fork name for the silent car-preset fork: the car's display name
        // plus "tune", made unique against the car's existing presets.
        private string DashUniqueCarPresetName()
        {
            string baseName = string.IsNullOrEmpty(_activeCarDisplayName)
                ? "Dash tune" : _activeCarDisplayName + " tune";
            IReadOnlyDictionary<string, CarPresetEntry> existing = null;
            try { existing = GetCarPresets(_activeCarId); } catch { }
            if (existing == null)
            {
                // Store unreadable: NEVER hand back the bare base name.
                // SaveActiveCarPresetAs overwrites by name and earlier forks
                // used exactly this base, so a bare fallback would silently
                // clobber a previous tune. A tick suffix keeps it unique.
                return baseName + " " + (Environment.TickCount & 0xFFFF);
            }
            string name = baseName;
            int n = 2;
            while (existing.ContainsKey(name)) name = baseName + " " + n++;
            return name;
        }

        // Build the picker list ONCE at open. Ordering mirrors the desktop
        // pickers: built-ins first, then alphabetical. Car presets come off
        // disk here (GetCarPresets -> store LoadAll), which is fine once per
        // open but must never happen in a slot property getter.
        private void DashOpenPresetPicker(string scope)
        {
            if (Settings == null) return;
            DashNoteActivity();
            try
            {
                string[] list;
                string current;
                string title;
                if (scope == "car")
                {
                    // Toast instead of an empty picker: matches the other
                    // per-car surfaces (car facts).
                    if (!DashRequireCar()) return;
                    string carId = _activeCarId;
                    var entries = GetCarPresets(carId);
                    var names = entries
                        .OrderBy(kv => kv.Value != null && kv.Value.IsBuiltin ? 0 : 1)
                        .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(kv => kv.Key)
                        .ToArray();
                    // NONE row first (desktop parity): row 1 always clears
                    // back to the game preset. See DashCarPresetNoneRow.
                    list = new string[names.Length + 1];
                    list[0] = DashCarPresetNoneRow;
                    Array.Copy(names, 0, list, 1, names.Length);
                    current = GetActiveCarPresetName(carId) ?? "";
                    // No active car preset = the NONE row is the current one,
                    // so the overlay highlights it (djson compares strings).
                    if (current.Length == 0) current = DashCarPresetNoneRow;
                    // Key the empty-library title off the REAL entries; the
                    // sentinel row alone doesn't count as having presets.
                    title = names.Length > 0 ? Loc.T("DashRemote_CARPRESETS") : Loc.T("DashRemote_CARPRESETSNoneCar");
                }
                else
                {
                    scope = "game";
                    list = PresetNames
                        .OrderBy(n => IsBuiltinPreset(n) ? 0 : 1)
                        .ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                    current = _activePresetName ?? "";
                    title = list.Length > 0 ? Loc.T("DashRemote_GAMEPRESETS") : Loc.T("DashRemote_GAMEPRESETSLibraryEmpty");
                }
                _dashPresetList = list;
                _dashPresetCurrent = current;
                _dashPresetTitle = title;
                // open on the page containing the current selection
                int at = string.IsNullOrEmpty(current) ? -1 : Array.IndexOf(list, current);
                _dashPresetPage = at >= 0 ? at / DashPresetRows : 0;
                _dashPresetScope = scope;
                _dashOverlay = "presets";
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn($"[TF4ALL] Dash preset picker open failed ({scope}): {ex.Message}");
            }
        }

        private void DashPresetTurnPage(int delta)
        {
            var list = _dashPresetList;
            int pages = Math.Max(1, (list.Length + DashPresetRows - 1) / DashPresetRows);
            int next = _dashPresetPage + delta;
            if (next < 0) next = 0;
            if (next > pages - 1) next = pages - 1;
            _dashPresetPage = next;
        }

        private void DashPresetSelect(int rowIdx)
        {
            if (Settings == null) return;
            DashNoteActivity();
            var list = _dashPresetList;
            int i = _dashPresetPage * DashPresetRows + rowIdx;
            if (i < 0 || i >= list.Length) return;
            string name = list[i];
            // The offline-edit banner means unsaved authoring is in flight;
            // the auto-apply path suppresses itself for the same reason, and
            // the plugin apply methods do NOT guard this themselves.
            if (IsOfflineEditing || IsOfflineEditingCar)
            {
                DashToast(Loc.T("DashRemote_BLOCKEDFINISHPRESETEDIT"));
                SimHub.Logging.Current.Info("[TF4ALL] Dash preset apply skipped: an offline preset edit is in progress.");
                return;
            }
            try
            {
                if (_dashPresetScope == "car")
                {
                    string carId = _activeCarId;
                    if (string.IsNullOrEmpty(carId)) return;
                    // The UI only ever runs this on the WPF thread; from the
                    // dash trigger thread the CarOverrides reload could race
                    // the data thread's car-change draft handling, so take the
                    // same lock that path uses (reentrant, so the PersistCore
                    // inside is fine).
                    if (i == 0)
                    {
                        // NONE row (index-keyed, see DashCarPresetNoneRow):
                        // clear the car's preset back to the game preset.
                        lock (_carFactsLock)
                        {
                            if (!ClearActiveCarPreset(carId)) return;
                        }
                        name = DashCarPresetNoneRow;
                    }
                    else
                    {
                        lock (_carFactsLock)
                        {
                            if (!SelectCarForEditing(carId, name)) return;
                        }
                    }
                }
                else
                {
                    if (!ApplyPreset(name)) return;
                    // Select-is-default (desktop header parity): picking a
                    // game preset while a game is running binds it as that
                    // game's auto-load default in the same step.
                    if (!string.IsNullOrEmpty(_activeGame))
                        SetDefaultPresetForGame(_activeGame, name);
                }
                _dashPresetCurrent = name;
                // Applying a preset replaces the live tuning wholesale; any
                // dash draft it overwrote is no longer revertable/saveable.
                DashClearDirty();
                _dashOverlay = "";
                _dashPresetScope = "";
                _dashSnapValid = false;
                RaiseDashRemoteChanged();
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error($"[TF4ALL] Dash preset apply failed ({name}): {ex.Message}");
            }
        }

        // Silent community submit for a dash engine-layout pin. Desktop
        // parity (MaybePromptToSubmitEngineData) minus everything that needs
        // a dialog: consent must already be settled on the silent fast path,
        // and Auto / Electric / Custom never submit (Auto is "don't know",
        // Electric is a different feature, Custom has its own desktop path).
        private void DashTrySilentEngineSubmit(Effects.EngineLayout layout)
        {
            var s = Settings;
            if (s == null || !s.AutoSubmitCarFacts || !s.CommunityEnabled) return;
            if (layout == Effects.EngineLayout.Auto
                || layout == Effects.EngineLayout.Electric
                || layout == Effects.EngineLayout.Custom) return;
            string game = _activeGame, carId = _activeCarId;
            if (string.IsNullOrEmpty(game) || string.IsNullOrEmpty(carId)) return;
            // Desktop skips the share when the pick just agrees with
            // auto-detect: nothing to correct.
            var auto = EnginePulse?.AutoLayout;
            if (auto.HasValue && auto.Value == layout) return;
            lock (_dashFactSubmittedLock)
            {
                if (!_dashFactSubmitted.Add(carId + "|engine|" + layout)) return;
            }
            SubmitEngineLayoutToCommunity(game, carId, layout);
        }

        // (Re)arm the share countdown with the latest saved value. Called in
        // place of a direct DashTrySilentRedlineSubmit by both the steppers
        // and the keypad, so "type it, then fine-tune with taps" also
        // collapses into one submission. The local save has already happened
        // by the time this runs; only the community share waits.
        private void DashScheduleRedlineShare(int claimed)
        {
            lock (_dashRedlineShareLock)
            {
                _dashRedlineSharePending = true;
                _dashRedlineShareValue   = claimed;
                _dashRedlineShareGame    = _activeGame;
                _dashRedlineShareCar     = _activeCarId;
                if (_dashRedlineShareTimer == null)
                    _dashRedlineShareTimer = new System.Threading.Timer(
                        _ => DashFlushRedlineShare(), null,
                        DashRedlineShareQuietMs, System.Threading.Timeout.Infinite);
                else
                    _dashRedlineShareTimer.Change(
                        DashRedlineShareQuietMs, System.Threading.Timeout.Infinite);
            }
        }

        // Timer body; End also calls it so quitting SimHub inside the quiet
        // window doesn't drop the last share. No-op when nothing is pending.
        private void DashFlushRedlineShare()
        {
            int claimed; string game, carId;
            lock (_dashRedlineShareLock)
            {
                if (!_dashRedlineSharePending) return;
                _dashRedlineSharePending = false;
                claimed = _dashRedlineShareValue;
                game    = _dashRedlineShareGame;
                carId   = _dashRedlineShareCar;
            }
            try { DashTrySilentRedlineSubmit(claimed, game, carId); } catch { }
        }

        // Silent community submit for a dash redline pin. Desktop parity
        // (MaybePromptToSubmitRedlineData) with the two dialog cases turned
        // into skips: an unsettled consent never submits, and a
        // limiter-suspect value (within 2% of the observed rev ceiling) is
        // saved locally but not shared, because the desktop would have asked
        // "are you sure this isn't the limiter?" first.
        // Takes the CAPTURED game/car pair from arm time: re-reading the
        // live fields here opened a window where a car swap landing between
        // the flush's check and the submit attributed the old car's redline
        // to the new car. The single mismatch gate below both drops stale
        // values and keeps the active-car state reads (observed ceiling,
        // per-gear pins) coherent with the pair being submitted.
        private void DashTrySilentRedlineSubmit(int claimed, string game, string carId)
        {
            var s = Settings;
            if (s == null || !s.AutoSubmitCarFacts || !s.CommunityEnabled) return;
            if (string.IsNullOrEmpty(game) || string.IsNullOrEmpty(carId)) return;
            if (game != _activeGame || carId != _activeCarId) return;   // armed for a departed car: drop
            var ep = EnginePulse;
            if (ep == null) return;
            // Games that report their own redline need no community value.
            if (ep.ObservedRedlineRpm >= 500) return;
            if (claimed < 500 || claimed > 25000) return;
            // Same 50 RPM banding as the desktop path so the two surfaces
            // feed one consensus row instead of fragmenting it.
            int implied = (int)Math.Round(claimed / 50.0) * 50;
            double maxRpm = ep.ObservedMaxRpm;
            if (maxRpm >= 500 && implied >= maxRpm * 0.98) return;   // limiter-suspect
            int? confirmed = GetActiveVariantConfirmedCommunityRedline();
            if (confirmed.HasValue && Math.Abs(confirmed.Value - implied) <= 100) return;
            lock (_dashFactSubmittedLock)
            {
                if (!_dashFactSubmitted.Add(carId + "|redline|" + implied)) return;
            }
            // Same payload shape as the desktop path: per-gear pins ride
            // along, snapped to the same 50 RPM bands.
            var perGear = new List<GearRedline>();
            var src = GetActiveVariantPerGearRedlines();
            if (src != null)
                foreach (var g in src)
                    if (g != null && g.Gear >= 1 && g.Gear <= 16 && g.Rpm >= 500 && g.Rpm <= 25000)
                        perGear.Add(new GearRedline { Gear = g.Gear, Rpm = (int)Math.Round(g.Rpm / 50.0) * 50 });
            SubmitRedlineToCommunity(game, carId, implied, perGear);
        }
    }
}
