// A game SimHub does not know, driving the wheel anyway.
//
// SimHub reports no running game for a title it has no profile for (CarX Drift
// Racing Online was the report, 2026-12-20), so no frames reach the plugin, and
// in Normal the FFB provider reads that as a paused game and holds the game's
// force at zero. A SimHub custom game cures it: SimHub then reports the game as
// running and the capture path carries its force. This file decides which
// program to offer as that custom game and what to call it. The plugin does the
// Windows and SimHub parts; everything here is pure so it can be tested.
//
// Nothing on the USB wire says which program sent a force, so the program is a
// judgment: the one in front while the capture sees the game's force changing.
// A game almost always needs focus to drive the wheel. The player confirms the
// name before anything is created, which is what makes a wrong guess cheap.

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace TrueforceForAll.Core
{
    /// <summary>Which foreground programs can never be the game, and how to
    /// turn what Windows and Steam say about a program into a game name.</summary>
    public static class UnknownGameNaming
    {
        // Programs that sit in front of a running game without being it: our own
        // host, the shell, launchers, browsers, chat, capture and remote tools.
        // The list only has to catch what is likely to be in front for several
        // seconds while a game keeps writing force; the confirm step covers the
        // rest.
        private static readonly HashSet<string> NeverTheGame = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SimHubWPF", "explorer", "ApplicationFrameHost", "ShellExperienceHost",
            "StartMenuExperienceHost", "SearchHost", "SearchApp", "TextInputHost",
            "LockApp", "Taskmgr", "SystemSettings", "mmc", "dwm", "rundll32",
            "WindowsTerminal", "cmd", "powershell", "pwsh", "conhost", "notepad",
            "lghub", "lghub_agent", "lghub_system_tray", "lghub_updater",
            "steam", "steamwebhelper", "EpicGamesLauncher", "EADesktop", "Origin",
            "upc", "UbisoftConnect", "GalaxyClient", "Battle.net", "RockstarLauncher",
            "chrome", "msedge", "firefox", "opera", "brave", "vivaldi",
            "Discord", "Spotify", "Teams", "ms-teams", "slack", "Code", "devenv",
            "obs64", "obs32", "Overwolf", "GameBar", "XboxPcApp", "NVIDIA Share",
            "nvcontainer", "mstsc", "remoting_desktop", "AnyDesk", "TeamViewer",
            "CrewChiefV4", "TeknoParrotUi",
        };

        /// <summary>True for a program that is never the game, whatever is
        /// writing force while it is in front.</summary>
        public static bool IsNeverTheGame(string processName)
            => string.IsNullOrWhiteSpace(processName) || NeverTheGame.Contains(processName.Trim());

        // Names a program carries that say nothing about which game it is: the
        // engine's own stock strings, and words too generic to name a profile.
        private static readonly HashSet<string> Generic = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Unity", "Unity Player", "UnityPlayer", "Unity Technologies",
            "Unreal Engine", "UnrealEngine", "UE4", "UE4Game", "UE5Game",
            "BootstrapPackagedGame", "Epic Games", "Epic Games Launcher",
            "Godot Engine", "GameMaker", "Launcher", "Game", "Application", "App",
            "Main", "Client", "Win64", "Shipping", "DirectX", "OpenGL", "Vulkan",
            "Windows", "Microsoft Windows Operating System", "Steam",
        };

        // Unreal's packaged-build suffixes, which only get in the way of a name.
        private static readonly string[] BuildSuffixes =
        {
            "-Win64-Shipping", "-Win32-Shipping", "-WinGDK-Shipping", "-Win64-Test", "-Win64-Development",
        };

        /// <summary>Strip the trademark marks, collapse whitespace and cap the
        /// length. Null in, empty out.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            foreach (var mark in new[] { "(TM)", "(R)", "(C)" })
                s = s.Replace(mark, "");
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                if (c == '\u2122' || c == '\u00AE' || c == '\u00A9') continue;   // TM, (R), (C)
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            string r = sb.ToString().Trim().Trim('"').Trim();
            if (r.Length > 80) r = r.Substring(0, 80).TrimEnd();
            return r;
        }

        /// <summary>Whether a cleaned candidate is worth offering as the game's
        /// name: at least two characters, a letter in it, not a stock engine
        /// string.</summary>
        public static bool IsUsable(string name)
        {
            string c = Clean(name);
            if (c.Length < 2) return false;
            bool letter = false;
            foreach (char ch in c) if (char.IsLetter(ch)) { letter = true; break; }
            if (!letter) return false;
            // Steam's placeholder for an app whose manifest has no name yet
            // ("appid_270150"; two of them on the owner's machine, 2026-12-20).
            if (Regex.IsMatch(c, @"^appid_\d+$", RegexOptions.IgnoreCase)) return false;
            return !Generic.Contains(c);
        }

        /// <summary>The program name made presentable, for when nothing better
        /// is known: Unreal's build suffix dropped, underscores as spaces.</summary>
        public static string PrettyProcessName(string processName)
        {
            string p = (processName ?? "").Trim();
            foreach (var suffix in BuildSuffixes)
                if (p.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    p = p.Substring(0, p.Length - suffix.Length);
                    break;
                }
            p = Clean(p.Replace('_', ' '));
            return p.Length > 0 ? p : (processName ?? "").Trim();
        }

        // Programs that run many games in one process name: TeknoParrot's
        // loaders (seen in a TeknoParrot install, 2026-12-20) and the
        // standalone emulators. SimHub recognizes a custom game by process name
        // alone, so one entry for such a program comes up for every game it
        // runs. The suggestion names the program, not the first game it
        // happened to be running, or a profile called after one title would
        // appear for all of them.
        private static readonly Dictionary<string, string> MultiGameHosts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "BudgieLoader", "TeknoParrot (BudgieLoader)" },
            { "BudgieLoader_x64", "TeknoParrot (BudgieLoader)" },
            { "Dolphin", "Dolphin" },
            { "DolphinNoGUI", "Dolphin" },
            { "Play", "Play!" },
            { "rpcs3", "RPCS3" },
            { "mame", "MAME" },
            { "mame64", "MAME" },
            { "Supermodel", "Supermodel" },
            { "demul", "Demul" },
            { "flycast", "Flycast" },
            { "pcsx2", "PCSX2" },
            { "pcsx2-qt", "PCSX2" },
            { "pcsx2x64", "PCSX2" },
            { "emulator_multicpu", "Model 2 Emulator" },
            { "retroarch", "RetroArch" },
            { "Cemu", "Cemu" },
            { "xenia", "Xenia" },
            { "xenia_canary", "Xenia" },
        };

        /// <summary>The name to suggest for a program that runs many games
        /// under one process name, or null for an ordinary program.</summary>
        public static string MultiGameHostName(string processName)
            => !string.IsNullOrWhiteSpace(processName) && MultiGameHosts.TryGetValue(processName.Trim(), out var n) ? n : null;

        /// <summary>The first usable name, in order of trust: Steam's store
        /// name, the program's product name, its file description, the window
        /// title, then the program name itself. A program that runs many games
        /// is named after itself whatever the rest says.</summary>
        public static string Pick(string steamName, string productName, string fileDescription,
                                  string windowTitle, string processName)
        {
            string host = MultiGameHostName(processName);
            if (host != null) return host;
            foreach (var candidate in new[] { steamName, productName, fileDescription, windowTitle })
                if (IsUsable(candidate)) return Clean(candidate);
            return PrettyProcessName(processName);
        }

        /// <summary>Split a program path inside a Steam library into the
        /// library root and the game's install folder, the key Steam's
        /// manifests are filed under. False for a path outside one.</summary>
        public static bool TrySplitSteamPath(string exePath, out string libraryRoot, out string installDir)
        {
            libraryRoot = null;
            installDir = null;
            if (string.IsNullOrEmpty(exePath)) return false;
            string p = exePath.Replace('/', '\\');
            const string marker = "\\steamapps\\common\\";
            int i = p.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i <= 0) return false;
            int start = i + marker.Length;
            int end = p.IndexOf('\\', start);
            if (end <= start) return false;   // the exe sits in common itself: no game folder
            libraryRoot = p.Substring(0, i);
            installDir = p.Substring(start, end - start);
            return installDir.Length > 0;
        }

        /// <summary>One top-level value out of a Steam app manifest
        /// (<c>"key"  "value"</c>, with <c>\"</c> and <c>\\</c> escapes).
        /// Null when the key is absent.</summary>
        public static string ReadAcfValue(string acf, string key)
        {
            if (string.IsNullOrEmpty(acf) || string.IsNullOrEmpty(key)) return null;
            var m = Regex.Match(acf, "\"" + Regex.Escape(key) + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"",
                                RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            var raw = m.Groups[1].Value;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] == '\\' && i + 1 < raw.Length) { sb.Append(raw[++i]); continue; }
                sb.Append(raw[i]);
            }
            return sb.ToString();
        }
    }

    /// <summary>Decides, one sample at a time, when the program in front is a
    /// game driving the wheel. A program becomes a candidate after
    /// <see cref="SamplesToOffer"/> samples in front, with either of two kinds
    /// of evidence:
    /// <list type="bullet">
    /// <item>Driving: at least <see cref="MinForceSamples"/> samples with fresh
    /// force captured, and the force taking at least two different values. A
    /// game being driven changes its force all the time, while a device
    /// heartbeat repeats one value.</item>
    /// <item>Menus: an effect (a centering spring, a damper) downloaded or
    /// updated while this program was in front, and still playing. Many games
    /// load one as soon as they reach their menu, so the offer can come up
    /// before the player is even on track. Only effects started while the
    /// program was in front count, so one left over from an earlier game
    /// cannot point at whatever window comes next.</item>
    /// </list>
    /// Fires once per program; <see cref="Reset"/> re-arms it.</summary>
    public sealed class UnknownGameWatch
    {
        /// <summary>2 s at the plugin's 4 Hz sampling (was 5 s at 1 Hz; owner
        /// 2026-12-20: offer sooner).</summary>
        public const int DefaultSamplesToOffer = 8;
        public const int DefaultMinForceSamples = 4;

        public int SamplesToOffer { get; }
        public int MinForceSamples { get; }

        private uint _pid;
        private int _samples;
        private int _forceSamples;
        private short? _firstForce;
        private bool _forceVaried;
        private bool _effectSeen;
        private bool _fired;

        public UnknownGameWatch(int samplesToOffer = DefaultSamplesToOffer, int minForceSamples = DefaultMinForceSamples)
        {
            SamplesToOffer = Math.Max(1, samplesToOffer);
            MinForceSamples = Math.Max(1, minForceSamples);
        }

        /// <summary>The program currently being counted, 0 when none.</summary>
        public uint Pid => _pid;

        /// <summary>Feed one sample. <paramref name="frontPid"/> 0 means
        /// nothing usable is in front (our own window, the desktop, a
        /// browser): the count pauses there rather than restarting, so a quick
        /// look at SimHub does not cost the game its progress. A different
        /// program in front starts the count over for it.
        /// <paramref name="effectActivity"/>: the game downloaded or updated an
        /// effect since the last sample. <paramref name="effectPlaying"/>: an
        /// effect is playing now. Returns true on the one sample that makes the
        /// program a candidate.</summary>
        public bool Observe(uint frontPid, bool forceCaptured, short? latestForce,
                            bool effectActivity = false, bool effectPlaying = false)
        {
            if (frontPid == 0) return false;
            if (frontPid != _pid)
            {
                Reset();
                _pid = frontPid;
            }
            _samples++;
            if (effectActivity) _effectSeen = true;
            if (forceCaptured)
            {
                _forceSamples++;
                if (latestForce.HasValue)
                {
                    if (!_firstForce.HasValue) _firstForce = latestForce;
                    else if (latestForce.Value != _firstForce.Value) _forceVaried = true;
                }
            }
            if (_fired || _samples < SamplesToOffer) return false;
            bool driving = _forceSamples >= MinForceSamples && _forceVaried;
            bool menuEffect = _effectSeen && effectPlaying;
            if (!driving && !menuEffect) return false;
            _fired = true;
            return true;
        }

        public void Reset()
        {
            _pid = 0;
            _samples = 0;
            _forceSamples = 0;
            _firstForce = null;
            _forceVaried = false;
            _effectSeen = false;
            _fired = false;
        }
    }
}
