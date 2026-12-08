// The wheel's own rotation range: what each supported wheel accepts, and the
// bytes that set it.
//
// Facts from mescon's Linux driver (github.com/mescon/logitech-trueforce-
// linux-driver, read 2026-11-28 at 52bc991), facts only:
//
//   * G923 PlayStation (C266) speaks no HID++. Its range is the classic
//     Logitech command F8 81 <lo> <hi> 00 00 00, degrees little-endian, 40 to
//     900 (mainline/dd-lg4ff.c, from new-lg4ff). It rides the same output
//     report our F8 12 rev lights already use. The wheel cannot report the
//     range back.
//   * G923 Xbox (C26D / C26E) keeps its range inside the force-feedback
//     feature 0x8123: fn5 GET_APERTURE and fn6 SET_APERTURE, degrees
//     big-endian, 180 to 900. Our FFB tap already decodes fn6 off the wire.
//   * G PRO and RS50 use feature 0x8138 (Rotation Range): fn1 GET, fn2 SET
//     [hi, lo, 00], big-endian degrees, 90 to 2700 in 10 degree steps. The
//     index MUST come from the wheel's own feature table: on a real G PRO the
//     RS50's index for this feature (0x18) is the FFB filter. The G PRO turns
//     1080 degrees, the RS50 2700.
//
// Whether the wheel holds its own stop while a Trueforce stream runs:
// the RS50 does (mescon felt a mid-stream range change at the rim) and the
// G PRO behaves identically (owner, 2026-11-28: setting the range on the
// wheel does not hurt Trueforce). The G923 does not: once a stream runs its
// motor follows the stream and ignores its classic force engine, and
// Logitech's own SDK draws a G923's end stops itself, as torque in the
// stream. A G923 user confirmed it under this plugin (2026-11-28): a brief
// wall at the limit, then free rotation. So on a G923 the plugin draws the
// stop (SteeringRangeStop), and on the direct-drive wheels it leaves the
// stop to the wheel.

using System;

namespace TrueforceForAll.Core
{
    public static class WheelRotationRange
    {
        /// <summary>How a wheel's range is written.</summary>
        public enum Transport
        {
            None,       // not a wheel we know how to set
            ClassicF8,  // G923 PlayStation: F8 81 on the classic output report
            Hidpp,      // HID++: 0x8138 where present, else 0x8123's aperture
        }

        public const int G923MaxDeg = 900;
        public const int GProMaxDeg = 1080;
        public const int Rs50MaxDeg = 2700;

        public const byte ClassicPrefix   = 0xF8;
        public const byte ClassicSetRange = 0x81;

        /// <summary>HID++ Rotation Range feature (G PRO, RS50): fn1 GET,
        /// fn2 SET [hi, lo, 00].</summary>
        public const ushort PageRotationRange = 0x8138;
        /// <summary>HID++ force-feedback feature, whose fn5 / fn6 carry the
        /// range on a G923 Xbox (GET_APERTURE / SET_APERTURE [hi, lo]).</summary>
        public const ushort PageForceFeedback = 0x8123;

        static bool IsGPro(ushort pid, string product) =>
            !WheelDiscovery.IsRs50(pid, product)
            && (pid == 0xC268 || pid == 0xC272
                || WheelDiscovery.ClassifyProduct(product) == WheelDiscovery.WheelChassis.GPro);

        /// <summary>The widest range the wheel turns, or 0 when this is not a
        /// wheel we know. A G PRO in G923 compatibility mode is held to the
        /// G923's 900: what that mode accepts has not been measured.</summary>
        public static int MaxDegrees(ushort pid, string product)
        {
            if (WheelDiscovery.IsRs50(pid, product)) return Rs50MaxDeg;
            if (WheelDiscovery.IsG923Pid(pid)) return G923MaxDeg;
            if (IsGPro(pid, product)) return GProMaxDeg;
            return 0;
        }

        /// <summary>The narrowest range offered. The wheels accept less (40 on
        /// the PlayStation G923, 90 on the direct-drive wheels) but nobody
        /// steers a car with it, and a 90 degree wheel is the classic sign of
        /// a range written by mistake. The G923 Xbox refuses anything under
        /// 180.</summary>
        public static int MinDegrees(ushort pid, string product)
        {
            if (MaxDegrees(pid, product) <= 0) return 0;
            return 180;
        }

        public static Transport TransportFor(ushort pid, string product)
        {
            if (MaxDegrees(pid, product) <= 0) return Transport.None;
            // A G PRO wearing the PlayStation G923's PID keeps its own HID++
            // layout, so it is set like a G PRO.
            if (pid == 0xC266 && !WheelDiscovery.IsGProInG923Mode(pid, product))
                return Transport.ClassicF8;
            return Transport.Hidpp;
        }

        /// <summary>True when the wheel keeps its own stop at the range's edge
        /// while our Trueforce stream drives the motor. False on a G923, which
        /// is why the plugin draws the stop there (see the file header).</summary>
        public static bool HoldsOwnStopWhileStreaming(ushort pid, string product)
        {
            if (MaxDegrees(pid, product) <= 0) return false;
            return !WheelDiscovery.IsG923Pid(pid) || WheelDiscovery.IsGProInG923Mode(pid, product);
        }

        /// <summary>True for the wheels whose own menu sets the range and which
        /// announce the change (G PRO, RS50, through 0x8138), so the plugin can
        /// follow a change made on the wheel. The G923 has no such menu.</summary>
        public static bool FollowsWheelMenu(ushort pid, string product) =>
            TransportFor(pid, product) == Transport.Hidpp && HoldsOwnStopWhileStreaming(pid, product);

        /// <summary>How far inside a narrower range's edge the rim must be for
        /// the range to be written: a range that lands with the rim past its
        /// edge snaps the wheel (mescon's warning, measured on the direct-drive
        /// wheels), and a write takes a few milliseconds while the rim moves.</summary>
        public const float NarrowMarginDeg = 10f;

        /// <summary>True when a narrower range can be written with the rim
        /// where it is (degrees from center, either side): inside the new edge
        /// by NarrowMarginDeg. Owner, 2026-12-04: as soon as the rim is inside
        /// the new range, not only once it is centered and still. A widening
        /// never snaps the wheel, so it does not ask here; with a game running
        /// every change also waits for center (CanChangeInGameWithRimAt).</summary>
        public static bool CanNarrowWithRimAt(float rimDeg, int targetDeg)
        {
            if (float.IsNaN(rimDeg) || targetDeg <= 0) return false;
            float limit = targetDeg * 0.5f - NarrowMarginDeg;
            return Math.Abs(rimDeg) <= Math.Max(limit, 5f);
        }

        /// <summary>How near center the rim must be for the range to change,
        /// wider or narrower, while a game is running. The wheel reports its
        /// position as a share of its range, so a change moves that number at
        /// once while the rim stands still, and the game turns the car by the
        /// difference. Near center the difference is small. Owner, 2026-12-08:
        /// a 270 that landed with the rim at 122 degrees in Assetto Corsa
        /// jerked the wheel, the game's steering jumping about 120 degrees.</summary>
        public const float InGameCenterDeg = 20f;

        /// <summary>True when the range can change with the rim where it is
        /// (degrees from center, either side) while a game is running: within
        /// InGameCenterDeg of center. Unknown (NaN) never passes.</summary>
        public static bool CanChangeInGameWithRimAt(float rimDeg) =>
            !float.IsNaN(rimDeg) && Math.Abs(rimDeg) <= InGameCenterDeg;

        /// <summary>How a game learns the wheel's rotation, for the games that
        /// keep their own number and scale the steering and the soft lock by
        /// it. Setting the wheel without telling the game puts the car's lock
        /// (and the game's soft lock with it) at the wrong place on the wheel
        /// (owner, 2026-12-08: in Assetto Corsa at 1080 with the wheel at 270,
        /// CSP's wall landed a few degrees before the wheel's own).</summary>
        public enum GameRotationSource
        {
            None,         // the game spreads the car's lock over whatever the wheel turns (Forza)
            Setting,      // a rotation setting in the game's controls, to set to the wheel's
            Calibration,  // learned when the wheel is calibrated in the game
        }

        /// <summary>Which games keep their own rotation, by SimHub game code
        /// (2026-12-08): Assetto Corsa (controls.ini LOCK, read below),
        /// Competizione and EVO (Steer lock, which their setup guides say to
        /// set to the wheel's), RaceRoom (Steering wheel rotation, which the
        /// plugin reads), Le Mans Ultimate and rFactor 2 (Steering range under
        /// Calibrate), iRacing and Automobilista 2 (the calibration measures
        /// it). Not yet listed, unchecked: Assetto Corsa Rally, BeamNG, the
        /// truck games.</summary>
        public static GameRotationSource GameOwnRotation(string gameCode)
        {
            switch (gameCode)
            {
                case "AssettoCorsa":
                case "AssettoCorsaCompetizione":
                case "AssettoCorsaEVO":
                case "RRRE":
                case "RRRE64":
                case "RaceRoomRacingExperience":
                case "LMU":
                case "RFactor2":
                    return GameRotationSource.Setting;
                case "IRacing":
                case "Automobilista2":
                    return GameRotationSource.Calibration;
                default:
                    return GameRotationSource.None;
            }
        }

        /// <summary>Assetto Corsa's own rotation from its controls.ini (what
        /// Content Manager writes at launch): [STEER] LOCK, lock to lock. False
        /// when it is missing or out of any wheel's range, and when Content
        /// Manager's hardware lock is on ([__EXTRA_CM] HARDWARE_LOCK=1), which
        /// sets the wheel to each car's lock itself, so LOCK says nothing about
        /// the wheel.</summary>
        public static bool TryParseAcSteerLock(string iniText, out int lockDeg)
        {
            lockDeg = 0;
            if (string.IsNullOrEmpty(iniText)) return false;
            string section = null;
            int found = 0;
            bool hardwareLock = false;
            foreach (string raw in iniText.Split('\n'))
            {
                string line = raw.Trim();
                int semi = line.IndexOf(';');
                if (semi >= 0) line = line.Substring(0, semi).Trim();
                if (line.Length == 0) continue;
                if (line[0] == '[')
                {
                    int close = line.IndexOf(']');
                    section = close > 1 ? line.Substring(1, close - 1).Trim() : null;
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                if (string.Equals(section, "STEER", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(key, "LOCK", StringComparison.OrdinalIgnoreCase))
                {
                    double d;
                    if (double.TryParse(val, System.Globalization.NumberStyles.Float,
                                        System.Globalization.CultureInfo.InvariantCulture, out d))
                        found = (int)Math.Round(d);
                }
                else if (string.Equals(section, "__EXTRA_CM", StringComparison.OrdinalIgnoreCase)
                         && string.Equals(key, "HARDWARE_LOCK", StringComparison.OrdinalIgnoreCase))
                    hardwareLock = val == "1";
            }
            if (hardwareLock || found < 90 || found > Rs50MaxDeg) return false;
            lockDeg = found;
            return true;
        }

        /// <summary>The range to assume the wheel is at when deciding whether a
        /// write narrows it, and where the rim sits inside it: the widest of
        /// what was seen on the USB bus and what the plugin itself set on this
        /// connection, else the wheel's full travel. A range carried over from
        /// an earlier session proves nothing (the wheel may have been widened
        /// on its menu or in G HUB since), and assuming too narrow lets a
        /// narrowing through as "no change" with the rim past the new edge.
        /// Assuming too wide only makes the check stricter.</summary>
        public static int NarrowingBaseDeg(int seenDeg, int setThisSessionDeg, int maxDeg)
        {
            int known = Math.Max(seenDeg, setThisSessionDeg);
            if (known <= 0) return maxDeg;
            return maxDeg > 0 && known > maxDeg ? maxDeg : known;
        }

        /// <summary>Which remembered rotation applies, and which one the panel
        /// edits: the car's when it has one (it needs no game entry, and wins
        /// over the game's), else the game's. None when nothing is remembered:
        /// the plugin leaves the wheel as it is (owner, 2026-12-01).</summary>
        public enum RememberTarget { None, Car, Game }

        public static RememberTarget RememberTargetFor(bool gameRemembered, bool carRemembered)
        {
            if (carRemembered) return RememberTarget.Car;
            return gameRemembered ? RememberTarget.Game : RememberTarget.None;
        }

        /// <summary>A range the wheel will take: inside its bounds, and on the
        /// direct-drive wheels on the 10 degree grid 0x8138 works in. 0 stays 0
        /// (no range).</summary>
        public static int Clamp(int degrees, ushort pid, string product)
        {
            int max = MaxDegrees(pid, product);
            if (max <= 0 || degrees <= 0) return 0;
            int min = MinDegrees(pid, product);
            if (degrees < min) degrees = min;
            if (degrees > max) degrees = max;
            if (TransportFor(pid, product) == Transport.Hidpp && !WheelDiscovery.IsG923Pid(pid))
            {
                degrees = (int)Math.Round(degrees / 10.0, MidpointRounding.AwayFromZero) * 10;
                if (degrees > max) degrees = max;
            }
            return degrees;
        }

        /// <summary>The classic set-range report for a PlayStation G923:
        /// report id 0, then F8 81 lo hi 00 00 00, zero-padded to the output
        /// report's length (at least 8). The same framing as the F8 12 rev
        /// lights in LegacyLedF8Channel.</summary>
        public static byte[] BuildClassicReport(int degrees, int reportLength)
        {
            if (degrees < 0) degrees = 0;
            if (degrees > 0xFFFF) degrees = 0xFFFF;
            var r = new byte[Math.Max(8, reportLength)];
            r[0] = 0x00;
            r[1] = ClassicPrefix;
            r[2] = ClassicSetRange;
            r[3] = (byte)(degrees & 0xFF);
            r[4] = (byte)((degrees >> 8) & 0xFF);
            return r;
        }

        /// <summary>A SHORT-form HID++ set: [report, FF, feature, fn, hi, lo, 00].
        /// The same params serve 0x8138 fn2 and 0x8123 fn6 (which ignores the
        /// third byte).</summary>
        public static byte[] BuildHidppSet(byte reportId, byte featureIndex, byte fnByte, int degrees)
        {
            if (degrees < 0) degrees = 0;
            if (degrees > 0xFFFF) degrees = 0xFFFF;
            return new byte[]
            {
                reportId, 0xFF, featureIndex, fnByte,
                (byte)((degrees >> 8) & 0xFF), (byte)(degrees & 0xFF), 0x00,
            };
        }

        /// <summary>Degrees from a HID++ reply or rotation broadcast, big-endian
        /// in the first two params (bytes 4 and 5). -1 when the frame is short
        /// or the number is not a range any Logitech wheel has.</summary>
        public static int ParseDegrees(byte[] frame, int length)
        {
            if (frame == null || length < 6 || frame.Length < 6) return -1;
            int deg = (frame[4] << 8) | frame[5];
            return deg >= 40 && deg <= Rs50MaxDeg ? deg : -1;
        }
    }
}
