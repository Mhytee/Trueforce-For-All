// The user's own library of wheel light Patterns.
//
// The wheel stores five custom slots. We store as many Patterns as the user
// likes and swap what is currently written into ONE designated slot, so that
// slot behaves like a folder rather than a preset: cycling walks the library
// and writes the next entry into it. The wheel is unchanged, the user gets
// unlimited Patterns.
//
// Order is meaningful: it IS the cycle order, so reordering is a real edit
// rather than cosmetic sorting.
//
// Self-contained (Newtonsoft + BCL only) so it link-compiles into the tests.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using TrueforceForAll.Core;

namespace TrueforceForAll.Plugin
{
    /// <summary>One named layout: how the strip fills and what each LED is.</summary>
    public sealed class LightPattern
    {
        /// <summary>Stable identity, so renaming or reordering never breaks a
        /// reference to a layout (a per-car assignment, the cycle position).</summary>
        public string Id { get; set; }

        public string Name { get; set; }

        /// <summary>Device direction value 1..4: 1 inside-out, 2 outside-in,
        /// 3 left-to-right, 4 right-to-left. Hardware-verified on a G PRO: the
        /// stored value genuinely drives the animation.</summary>
        public byte DirectionWire { get; set; } = 3;

        /// <summary>Hex, 3 bytes per LED, PHYSICAL order with LED 1 (the LEFTMOST,
        /// hardware-confirmed) first. Stored as text so the file stays readable
        /// and hand-editable.</summary>
        public string RgbHex { get; set; }

        /// <summary>Send these colors to the wheel exactly as stored, skipping
        /// the LED color trim.
        ///
        /// Patterns normally hold sRGB INTENT: what the color means on a
        /// screen, which the trim converts into what this particular wheel has
        /// to be sent to render it. That is right for anything picked on
        /// screen, and it is what lets a pattern travel to someone else's wheel
        /// and still look like itself.
        ///
        /// It is wrong for a pattern the user tuned BY EYE on the rim, or one
        /// imported out of the wheel's own slots. Those bytes already account
        /// for the wheel, so trimming them corrects the same error twice.
        /// Adopted-from-wheel patterns therefore default to exempt.
        ///
        /// Absent in the file means false, so everything already on disk keeps
        /// being trimmed.</summary>
        public bool TrimExempt { get; set; }

        /// <summary>Where this came from: "wheel" for a slot we imported,
        /// "builtin" for a shipped template, "user" for one they made, "sweep"
        /// for a copy of one of the wheel's four built-in sweeps (made by Edit
        /// on a sweep, see SweepCopyOrigin). Read by the usage counts
        /// (CountUserEdits) and the trim migration in Load.</summary>
        public string Origin { get; set; }

        /// <summary>Which of the wheel's five custom slots this pattern lives in,
        /// or -1 for one that exists only in the plugin.
        ///
        /// DERIVED FROM POSITION, never set by hand: the first five patterns in
        /// the list are the five the wheel is holding, and everything below is in
        /// the plugin. Moving a pattern up into the top five puts it on the wheel
        /// and moving it down takes it off, so where it sits IS where it lives.
        /// Kept as a field only so it survives a round trip through the file and
        /// can be read without the list to hand.</summary>
        public int Slot { get; set; } = -1;

        /// <summary>Stored on the wheel, so it still works with SimHub closed.
        /// </summary>
        public bool OnWheel => Slot >= 0;

        /// <summary>Optional link to a redline look (a <see cref="LightLook"/>
        /// id), for a themed pattern that brings its own flash. Null means "use
        /// my default look". Only consulted when no matched car data applies;
        /// see EventLookRules for the order.</summary>
        public string RedlineLookId { get; set; }

        /// <summary>Optional link to a pit-limiter look, same rules.</summary>
        public string PitLookId { get; set; }

        public byte[] Rgb() => LightSlotBackupStore.FromHex(RgbHex);

        public LightPattern Clone() => new LightPattern
        {
            Id = Id, Name = Name, DirectionWire = DirectionWire,
            RgbHex = RgbHex, Origin = Origin, Slot = Slot,
            TrimExempt = TrimExempt,
            RedlineLookId = RedlineLookId, PitLookId = PitLookId,
        };
    }

    /// <summary>What the whole strip shows for an EVENT rather than for the
    /// revs: the redline, the pit limiter. Always a full bar, so there is no
    /// fill direction; what it has instead is timing.
    ///
    /// Kept in their own list, apart from the patterns, on purpose. A pattern's
    /// position in its list IS where it lives on the wheel (the first five are
    /// the five slots), and a look never lives in a slot: it is written over
    /// the showing slot for as long as the event lasts and then taken off
    /// again. So looks must not count against the slots, appear in the cycle,
    /// or be reordered into residency (owner, 2026-11-29).</summary>
    public sealed class LightLook
    {
        public const string KindRedline = "redline";
        public const string KindPit = "pit";

        // Two choices that sit where a look's id would (a default, a link on a
        // pattern, an entry for a car) and are not looks. Both are an ANSWER,
        // so the search for a look stops at them instead of falling through
        // to the next rung (owner, 2026-11-29: a pattern has to be able to
        // say "just flash in my own colors" even when a default look is set).

        /// <summary>The pattern's own colors. At the redline that is the plain
        /// flash the bar has always done. On the pit limiter it is a flash of
        /// the whole bar in the pattern's colors, which changes no slot and so
        /// costs the wheel nothing.</summary>
        public const string OwnColorsId = "*own*";

        /// <summary>Pit limiter only: do nothing on the lights.</summary>
        public const string OffId = "*off*";

        public string Id { get; set; }
        public string Name { get; set; }

        /// <summary><see cref="KindRedline"/> or <see cref="KindPit"/>.</summary>
        public string Kind { get; set; } = KindRedline;

        /// <summary>Frame one: hex, 3 bytes per LED, physical order, LED 1 (the
        /// leftmost) first. Same format as <see cref="LightPattern.RgbHex"/>.</summary>
        public string RgbHex { get; set; }

        /// <summary>Frame two, for a look that swaps between two pictures (blue
        /// then yellow; stripes that trade places). Null or empty for a look
        /// with one picture.</summary>
        public string RgbHex2 { get; set; }

        /// <summary>How long each state lasts, in milliseconds. With one frame:
        /// 0 holds the bar steady, anything else flashes it on and off. With two
        /// frames: how long each is shown before they swap.</summary>
        public int BlinkMs { get; set; }

        /// <summary>Same meaning as <see cref="LightPattern.TrimExempt"/>.</summary>
        public bool TrimExempt { get; set; }

        /// <summary>"builtin" or "user". Provenance for the UI, never logic.</summary>
        public string Origin { get; set; }

        public bool HasSecondFrame => !string.IsNullOrWhiteSpace(RgbHex2);

        public byte[] Rgb() => LightSlotBackupStore.FromHex(RgbHex);
        public byte[] Rgb2() => HasSecondFrame ? LightSlotBackupStore.FromHex(RgbHex2) : null;

        public LightLook Clone() => new LightLook
        {
            Id = Id, Name = Name, Kind = Kind, RgbHex = RgbHex, RgbHex2 = RgbHex2,
            BlinkMs = BlinkMs, TrimExempt = TrimExempt, Origin = Origin,
        };

        /// <summary>Every LED the same color.</summary>
        public static string SolidHex(byte r, byte g, byte b)
        {
            var sb = new StringBuilder(WheelLedChannel.LedCount * 6);
            for (int i = 0; i < WheelLedChannel.LedCount; i++)
                sb.Append(r.ToString("X2")).Append(g.ToString("X2")).Append(b.ToString("X2"));
            return sb.ToString();
        }
    }

    /// <summary>The ordered library, persisted as one file.</summary>
    public sealed class LightPatternLibrary
    {
        public int Version { get; set; } = 1;

        /// <summary>Ordered. Index is cycle position.</summary>
        public List<LightPattern> Patterns { get; set; } = new List<LightPattern>();

        /// <summary>Id of the pattern currently written into the borrowed slot,
        /// so cycling resumes where it left off across restarts.</summary>
        public string CurrentId { get; set; }

        /// <summary>The pattern the USER last chose, as opposed to one a car's
        /// data put there. Their choice is a standing one, so it is restored when
        /// a car has nothing of its own to say. Automatic applies deliberately do
        /// NOT touch this, or the first car with published data would quietly
        /// redefine what the user had picked.</summary>
        public string StickyId { get; set; }

        /// <summary>True once we have imported what was already on the wheel, so
        /// a user who deletes an imported layout does not get it back next
        /// launch. Slot ASSIGNMENT still reconciles every time; this only governs
        /// whether unrecognised slot contents are ADDED as new patterns.
        ///
        /// Set only when all five slots answered (AdoptWheelOrder reports the
        /// misses). It is also what lets SyncSlotsToWheel write colors: until
        /// the wheel's own patterns are in the list, the list has no right to
        /// replace them.</summary>
        public bool ImportedFromWheel { get; set; }

        /// <summary>The bank of event looks. Unordered as far as the wheel is
        /// concerned: nothing here is ever stored in a slot.</summary>
        public List<LightLook> Looks { get; set; } = new List<LightLook>();

        /// <summary>The look used at the redline when nothing more specific
        /// applies (no matched car data, no link on the showing pattern). Null
        /// keeps the bar flashing in its own colors, which is how it behaved
        /// before looks existed.</summary>
        public string DefaultRedlineLookId { get; set; }

        /// <summary>The same for the pit limiter. Null shows nothing special.</summary>
        public string DefaultPitLookId { get; set; }

        /// <summary>True once the shipped looks have been added, so one the user
        /// deletes stays deleted.</summary>
        public bool LooksSeeded { get; set; }
    }

    /// <summary>Loads, saves and edits the layout library.</summary>
    public sealed class LightPatternStore
    {
        private readonly string _path;
        // Serialises writers. The editor saves from ~18 UI-thread handlers and a
        // car change saves from a thread-pool thread (ApplyLightPattern via
        // Task.Run), so two saves really can overlap. Without this they share one
        // temp file and one destination: the pid in the temp name only separates
        // PROCESSES, and both of these are the same process. One thread deleting
        // the library while the other is mid-move is how it ends up with no
        // library and an orphan temp, with the failure swallowed as a log line.
        private readonly object _io = new object();
        public Action<string> Log;

        /// <summary>The file this store is bound to. Exposed so a caller can tell
        /// whether the library it is holding still belongs where the plugin now
        /// reads and writes: the user folder is per-account, so signing in moves
        /// it underneath a store that captured the old path at construction.</summary>
        public string FilePath => _path;

        public LightPatternStore(string filePath) { _path = filePath; }

        public LightPatternLibrary Load()
        {
            lock (_io)
            try
            {
                if (!string.IsNullOrEmpty(_path) && File.Exists(_path))
                {
                    var lib = JsonConvert.DeserializeObject<LightPatternLibrary>(
                        File.ReadAllText(_path), SafeJson.Settings);
                    if (lib != null)
                    {
                        // Collections must never come back null: the rest of the
                        // code treats an empty library as "nothing yet", and a
                        // null would be an exception instead.
                        if (lib.Patterns == null) lib.Patterns = new List<LightPattern>();
                        lib.Patterns.RemoveAll(l => l == null);
                        foreach (var l in lib.Patterns)
                            if (string.IsNullOrEmpty(l.Id)) l.Id = NewId();
                        // Same rule for the looks: a file written before they
                        // existed has no list at all.
                        if (lib.Looks == null) lib.Looks = new List<LightLook>();
                        lib.Looks.RemoveAll(l => l == null);
                        foreach (var l in lib.Looks)
                            if (string.IsNullOrEmpty(l.Id)) l.Id = NewId();

                        // A pattern imported out of the wheel's own slots holds
                        // bytes the user already tuned by eye, so it must never
                        // be trimmed. Libraries written before TrimExempt
                        // existed have no flag, and on a calibrated wheel those
                        // patterns would mismatch every comparison and re-upload
                        // their slots on every tab open.
                        if (lib.Version < 2)
                        {
                            foreach (var l in lib.Patterns)
                                if (string.Equals(l.Origin, "wheel", StringComparison.OrdinalIgnoreCase))
                                    l.TrimExempt = true;
                            lib.Version = 2;
                        }
                        return lib;
                    }
                }
            }
            catch (Exception ex) { Warn("library unreadable, starting empty: " + ex.Message); }
            return new LightPatternLibrary();
        }

        public void Save(LightPatternLibrary lib)
        {
            if (lib == null) return;
            lock (_io)
            try
            {
                if (string.IsNullOrEmpty(_path)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                // Write beside the target, then REPLACE it in one step.
                //
                // Delete-then-move left a window with no library on disk at all:
                // a crash, a power cut or an antivirus grab in that window loses
                // every pattern the user ever made, and this file is now the only
                // copy that backups carry. File.Replace is atomic where the
                // filesystem supports it and keeps the old bytes until the new
                // ones are in place.
                //
                // The temp name carries the process id so two SimHub instances,
                // or a stale .tmp left by an earlier crash, cannot collide over
                // one fixed name and hand each other half a file.
                string tmp = _path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(lib, Formatting.Indented),
                                  new UTF8Encoding(false));
                if (File.Exists(_path))
                {
                    try { File.Replace(tmp, _path, null); }
                    catch (PlatformNotSupportedException)
                    {
                        // Not every filesystem can replace in place; fall back, but
                        // only after the replacement is known to be written.
                        File.Delete(_path);
                        File.Move(tmp, _path);
                    }
                }
                else
                {
                    File.Move(tmp, _path);
                }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            catch (Exception ex) { Warn("library write failed: " + ex.Message); }
        }

        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 12);

        private void Warn(string m)
        {
            var l = Log;
            if (l != null) { try { l("[TF4ALL] light library: " + m); } catch { } }
        }

        // ---------------- editing ----------------

        /// <summary>Append a layout, giving it an id and a name that does not
        /// collide with an existing one.</summary>
        public static LightPattern Add(LightPatternLibrary lib, string name, byte direction, byte[] rgb, string origin,
                                       bool trimExempt = false)
        {
            if (lib == null) return null;
            var layout = new LightPattern
            {
                Id = NewId(),
                Name = UniqueName(lib, string.IsNullOrWhiteSpace(name) ? "Layout" : name.Trim()),
                DirectionWire = (direction >= 1 && direction <= 4) ? direction : (byte)3,
                RgbHex = LightSlotBackupStore.ToHex(rgb),
                Origin = origin,
                TrimExempt = trimExempt,
            };
            lib.Patterns.Add(layout);
            NormalizeSlots(lib);
            return layout;
        }

        /// <summary>"GT3" twice becomes "GT3" and "GT3 (2)". Names are the handle
        /// the user reaches for, so two identical ones would be a trap.</summary>
        public static string UniqueName(LightPatternLibrary lib, string wanted)
        {
            if (lib?.Patterns == null || lib.Patterns.Count == 0) return wanted;
            var taken = new HashSet<string>(lib.Patterns.Where(l => l?.Name != null).Select(l => l.Name),
                                            StringComparer.OrdinalIgnoreCase);
            if (!taken.Contains(wanted)) return wanted;
            for (int n = 2; n < 1000; n++)
            {
                string candidate = wanted + " (" + n + ")";
                if (!taken.Contains(candidate)) return candidate;
            }
            return wanted + " " + NewId();
        }

        public static bool Remove(LightPatternLibrary lib, string id)
        {
            if (lib?.Patterns == null || string.IsNullOrEmpty(id)) return false;
            int i = lib.Patterns.FindIndex(l => l.Id == id);
            if (i < 0) return false;
            lib.Patterns.RemoveAt(i);
            if (lib.CurrentId == id) lib.CurrentId = null;
            // Everything below has shifted up, so one of them may have just moved
            // onto the wheel.
            NormalizeSlots(lib);
            return true;
        }

        /// <summary>Move a layout to a new position. Order is cycle order, so this
        /// is what lets a user put their favourites next to each other.</summary>
        public static bool Move(LightPatternLibrary lib, string id, int newIndex)
        {
            if (lib?.Patterns == null || string.IsNullOrEmpty(id)) return false;
            int i = lib.Patterns.FindIndex(l => l.Id == id);
            if (i < 0) return false;
            if (newIndex < 0) newIndex = 0;
            if (newIndex >= lib.Patterns.Count) newIndex = lib.Patterns.Count - 1;
            if (newIndex == i) return false;
            var item = lib.Patterns[i];
            lib.Patterns.RemoveAt(i);
            lib.Patterns.Insert(newIndex, item);
            // Position IS residency: this move may have put something on the
            // wheel or taken it off.
            NormalizeSlots(lib);
            return true;
        }

        public static bool Rename(LightPatternLibrary lib, string id, string name)
        {
            if (lib?.Patterns == null || string.IsNullOrWhiteSpace(name)) return false;
            var l = lib.Patterns.FirstOrDefault(x => x.Id == id);
            if (l == null) return false;
            if (string.Equals(l.Name, name.Trim(), StringComparison.Ordinal)) return false;
            // Exclude itself when checking, or renaming to its own name would
            // append a "(2)".
            var others = new LightPatternLibrary { Patterns = lib.Patterns.Where(x => x.Id != id).ToList() };
            l.Name = UniqueName(others, name.Trim());
            return true;
        }

        // ---------------- cycling ----------------

        /// <summary>The layout <paramref name="step"/> places along from the one
        /// showing now, wrapping at both ends. Returns null on an empty library.
        /// Wrapping rather than stopping because this is driven from a wheel
        /// button, where hitting an invisible end feels broken.</summary>
        public static LightPattern Step(LightPatternLibrary lib, int step)
        {
            if (lib?.Patterns == null || lib.Patterns.Count == 0) return null;
            int current = lib.Patterns.FindIndex(l => l.Id == lib.CurrentId);
            if (current < 0) current = step >= 0 ? -1 : 0;   // nothing showing: first press lands on entry 0
            int n = lib.Patterns.Count;
            int next = ((current + step) % n + n) % n;
            return lib.Patterns[next];
        }

        // ---------------- shipped patterns ----------------

        /// <summary>Patterns everyone gets, so the library is never empty and a
        /// new user has something to cycle on day one.
        ///
        /// Stored in PHYSICAL order (LED 1, the leftmost, first). Every one of
        /// these has been looked at on a G PRO and kept because it earned a
        /// place; three earlier entries were dropped rather than shipped. So
        /// treat the list as curated: adding one means putting it on a wheel
        /// first, not just liking the hex.
        ///
        /// Most of them were tuned BY EYE at the shipped color trim, so the
        /// stored bytes are not meant to read correctly as sRGB. What matters is
        /// what comes out the far side of LedColorGain, and moving the shipped
        /// gains means retuning these rather than just recompiling.
        ///
        /// Direction values are the device's own: 1 inside-out, 2 outside-in,
        /// 3 left-to-right, 4 right-to-left.</summary>
        public static readonly (string Name, byte Direction, string Hex)[] Builtins =
        {
            // Teal deepening across the bar into blue, ending on magenta.
            ("Deep Water",   3, "001414002828003C3C005050006464007878008C8C2F157D02034FF907D7"),
            // Magenta into red, finishing green.
            ("Magenta Rush", 3, "FF00FFFF00FFFF00FFFF00FFFF0000FF0000FF0000FF000000FF0000FF00"),
            // Yellow through orange into red: a heat ramp.
            ("Heat",         3, "FFB400FFA000FF8C00FF7800FF6400FF5000FF3C00FF2800FF1400FF0000"),
            // Warm at the top, cooling into purple as it runs back.
            ("Sunset",       3, "FFD080FFA850FF8030FF5820F03828D02040A018607010704B0C7A4B0875"),
            // Blue and green at the ends, magenta meeting in the middle.
            ("Neon Mirror",  2, "0000FF00FFAD00FF6C3916FBFF0037FF00373916FB00FF6C00FFAD0000FF"),
            // Ten distinct colors. Unmistakable, so it shows instantly which end
            // a strip starts from and which way it fills.
            ("Rainbow",      3, "FF0000FF6000FFFF0000FF0000FF8000FFFF0080FF0000FF8000FFFF00FF"),

            // The rest are ours rather than anyone's slots. Five slots means five
            // patterns on the wheel, so without a decent number below the line
            // there is nothing to move up and nothing to cycle into.

            // The canonical rev bar: five green, three amber, two red. Only two
            // red, because a ten-LED strip that turns red early reads as angry
            // long before the shift actually matters.
            ("Classic",      3, "00FF0000FF0000FF0000FF0000FF00FFA000FFA000FFA000FF0000FF0000"),
            // The same idea folded in half. A mirrored fill drives the strip in
            // pairs, so the bands have to be even: four green, four amber, two
            // red, rather than the five/three/two that only works in a line.
            ("Classic Mirror", 2, "00C80000C800FFA000FFA000FF0000FF0000FFA000FFA00000C80000C800"),
            // Pale blue deepening to navy.
            //
            // Read as sRGB this looks like a set of saturated blues rather than
            // a pale ramp, and it is meant to: it was tuned BY EYE on the rim at
            // the shipped color trim, so what matters is what comes out the far
            // side of that trim, not how the stored bytes read on a screen. Move
            // the shipped gains and this pattern needs retuning.
            ("Ice",          3, "559DFF4995FF3D8EFF3186FF247FFF186FFF125BF00C47E00633E1001EFF"),
            // Barely-lit at the ends, white hot where the two halves meet.
            ("Ember",        1, "FF0200DC0600AF1000FF7000FFD070FFD070FF7000AF1000DC0600FF0200"),
            // Three hard bands with a dark LED between them. The gaps make the
            // moment it crosses from one band to the next unmissable.
            ("Traffic",      3, "00FF0000FF0000FF00000000FFB000FFB000FFB000000000FF0000FF0000"),
            // Dim through to full white. The one to reach for when checking the
            // brightness control, since nothing else is competing for the eye.
            ("Mono",         3, "101010282828404040585858707070888888A0A0A0C0C0C0E0E0E0FFFFFF"),
            // Ice's blues split at the ends and meeting in the middle.
            ("Ice Split",    2, "0040FF0080FF00C0FF80E0FFFFFFFFFFFFFF80E0FF00C0FF0080FF0040FF"),
        };

        /// <summary>Put the shipped patterns into an empty library. Only ever
        /// fills a library that has none, so a user who deletes one does not get
        /// it back.</summary>
        public static int AddBuiltins(LightPatternLibrary lib)
        {
            if (lib == null || lib.Patterns.Count > 0) return 0;
            foreach (var b in Builtins)
                Add(lib, b.Name, b.Direction, LightSlotBackupStore.FromHex(b.Hex), "builtin");
            return Builtins.Length;
        }

        /// <summary>How much of a library its owner has made their own, for the
        /// anonymous usage snapshot: patterns they made (a copy counts), and
        /// shipped ones they changed. Patterns taken off the wheel count as
        /// neither, since their original colors are not known.
        ///
        /// A shipped pattern counts as changed when its name, fill direction or
        /// colors no longer match the Builtins table. That table is identical
        /// in every release since the library first shipped (0.3.0), so a
        /// mismatch is an edit. RETUNE A SHIPPED PATTERN and every install
        /// still holding the old colors reads as edited from then on, so accept
        /// the old values here in the same change.
        ///
        /// A copy of a built-in sweep counts as made only once its colors or
        /// fill direction have been changed. Edit on a sweep makes the copy
        /// before anything is touched, so one press of Edit would otherwise
        /// read as a pattern made. Renaming it alone is not counted.</summary>
        public static void CountUserEdits(IEnumerable<LightPattern> patterns, out int made, out int builtinsChanged)
        {
            made = 0;
            builtinsChanged = 0;
            if (patterns == null) return;
            foreach (var p in patterns)
            {
                if (p == null) continue;
                if (string.Equals(p.Origin, "user", StringComparison.OrdinalIgnoreCase)) { made++; continue; }
                if (string.Equals(p.Origin, SweepCopyOrigin, StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsUntouchedSweepCopy(p)) made++;
                    continue;
                }
                if (!string.Equals(p.Origin, "builtin", StringComparison.OrdinalIgnoreCase)) continue;
                bool asShipped = false;
                foreach (var b in Builtins)
                {
                    if (!string.Equals(b.Name, p.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    asShipped = b.Direction == p.DirectionWire
                             && string.Equals(b.Hex, p.RgbHex, StringComparison.OrdinalIgnoreCase);
                    break;
                }
                if (!asShipped) builtinsChanged++;
            }
        }

        // ---------------- copies of the built-in sweeps ----------------

        /// <summary>Origin of a pattern made from one of the wheel's four
        /// built-in sweeps. The sweeps are firmware and cannot be changed, so
        /// asking to edit one makes one of these instead (owner, 2026-12-06).</summary>
        public const string SweepCopyOrigin = "sweep";

        /// <summary>The colors a copy of a built-in sweep starts with. The wheel
        /// does not report a sweep's colors, so this is the plugin's own green,
        /// yellow and red ramp laid out for the sweep's fill direction: the same
        /// stand-in the dash draws for a sweep.</summary>
        /// <param name="directionWire">The device's 1..4 direction value.</param>
        public static byte[] SweepCopyRgb(byte directionWire)
        {
            LightDirection layout;
            switch (directionWire)
            {
                case 1:  layout = LightDirection.InsideOut; break;
                case 2:  layout = LightDirection.OutsideIn; break;
                case 4:  layout = LightDirection.RightToLeft; break;
                default: layout = LightDirection.LeftToRight; break;
            }
            var ramp = LovelyLightMath.DefaultRampColors(layout, WheelLedChannel.LedCount);
            var rgb = new byte[WheelLedChannel.LedCount * 3];
            for (int i = 0; i < WheelLedChannel.LedCount && i < ramp.Length; i++)
            {
                rgb[i * 3 + 0] = ramp[i].R;
                rgb[i * 3 + 1] = ramp[i].G;
                rgb[i * 3 + 2] = ramp[i].B;
            }
            return rgb;
        }

        /// <summary>A copy of a sweep whose colors are still the ones it was
        /// made with, for its fill direction.</summary>
        public static bool IsUntouchedSweepCopy(LightPattern p)
            => p != null
            && string.Equals(p.Origin, SweepCopyOrigin, StringComparison.OrdinalIgnoreCase)
            && string.Equals(p.RgbHex, LightSlotBackupStore.ToHex(SweepCopyRgb(p.DirectionWire)),
                             StringComparison.OrdinalIgnoreCase);

        // ---------------- slots ----------------

        /// <summary>Make every pattern's Slot agree with where it sits. The first
        /// five ARE the wheel's five slots, in order; everything after them lives
        /// in the plugin. Called after anything that changes the order.</summary>
        public static void NormalizeSlots(LightPatternLibrary lib)
        {
            if (lib?.Patterns == null) return;
            for (int i = 0; i < lib.Patterns.Count; i++)
            {
                var p = lib.Patterns[i];
                if (p == null) continue;
                p.Slot = i < WheelLedChannel.CustomSlotCount ? i : -1;
            }
        }

        /// <summary>Put the list in the order the WHEEL is already in, so the
        /// first time a user opens the tab the top five are the five they can
        /// actually see on the rim. Only meaningful once: after this, position is
        /// what drives the wheel rather than the other way round.
        ///
        /// A slot whose colors we already hold ADOPTS that pattern rather than
        /// adding a copy, which is what keeps one pattern to one entry. The
        /// shipped built-ins are copies of real slots, so without that every user
        /// would start with a duplicate of each.</summary>
        /// <summary>Do these two strips hold the same pattern? Compared with a
        /// tolerance, NOT byte for byte.
        ///
        /// The question being asked is "is this the same pattern", and the
        /// color trim stands between a stored pattern and the bytes that
        /// reached the wheel. Nudge the trim by a fraction of one count and
        /// every byte can round differently, so an exact test answers "no" for a
        /// pattern that is obviously the same one. That really happened: moving
        /// green from 0.60557 to 0.606 made four of five slots fail to match,
        /// and they were re-adopted as CUSTOM 2 to CUSTOM 5 while the named
        /// originals were pushed off the wheel.
        ///
        /// Two counts is safe. Two genuinely different patterns do not sit
        /// within two counts on all thirty bytes; two roundings of the same
        /// pattern always do.
        ///
        /// Note this is the opposite of what SyncSlotsToWheel wants, and
        /// deliberately so: that asks "is the wheel already holding exactly what
        /// we would send", where any difference is a real reason to write.</summary>
        public static bool SamePattern(byte[] a, byte[] b, int tolerance = 2)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (Math.Abs(a[i] - b[i]) > tolerance) return false;
            return true;
        }

        /// <summary>Do the slot's bytes hold <paramref name="pattern"/> as this
        /// plugin writes it under SOME color trim? The trim scales each channel
        /// and then lifts every LED back to its own peak (LedColorGain.Apply),
        /// so a slot written before the trim moved holds the same pattern in
        /// different bytes, and an exact or tolerance compare at today's trim
        /// says no. The channel ratios are worked out from the bytes, the
        /// pattern is trimmed with them and compared.</summary>
        public static bool SameUnderSomeTrim(byte[] pattern, byte[] onWheel, int tolerance = 3)
        {
            if (pattern == null || onWheel == null || pattern.Length != onWheel.Length
                || pattern.Length == 0 || pattern.Length % 3 != 0) return false;
            // How much each channel kept relative to another, from LEDs where
            // both are bright enough to say.
            var rg = new List<double>(); var rb = new List<double>(); var gb = new List<double>();
            const double bright = 32;
            for (int i = 0; i + 2 < pattern.Length; i += 3)
            {
                double pr = pattern[i], pg = pattern[i + 1], pb = pattern[i + 2];
                double hr = onWheel[i], hg = onWheel[i + 1], hb = onWheel[i + 2];
                if (pr >= bright && pg >= bright && hr > 0 && hg > 0) rg.Add((hg / pg) / (hr / pr));
                if (pr >= bright && pb >= bright && hr > 0 && hb > 0) rb.Add((hb / pb) / (hr / pr));
                if (pg >= bright && pb >= bright && hg > 0 && hb > 0) gb.Add((hb / pb) / (hg / pg));
            }
            double gR = 1, gG = Median(rg), gB = Median(rb);
            if (double.IsNaN(gG) && !double.IsNaN(gB) && gb.Count > 0) gG = gB / Median(gb);
            if (double.IsNaN(gB) && !double.IsNaN(gG) && gb.Count > 0) gB = gG * Median(gb);
            if (double.IsNaN(gG) && double.IsNaN(gB) && gb.Count > 0) { gG = 1; gB = Median(gb); }
            // A channel never seen beside another only ever lights alone, and
            // a lone channel is lifted back to its peak whatever its gain.
            if (double.IsNaN(gG) || gG <= 0) gG = 1;
            if (double.IsNaN(gB) || gB <= 0) gB = 1;
            return SamePattern(LedColorGain.Apply(pattern, (float)gR, (float)gG, (float)gB), onWheel, tolerance);
        }

        private static double Median(List<double> v)
        {
            if (v == null || v.Count == 0) return double.NaN;
            v.Sort();
            return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2.0;
        }

        /// <summary>Whether the library already has the pattern a slot holds,
        /// so writing over the slot loses nothing. A slot never programmed
        /// (all black) holds nothing to keep. Otherwise one pattern must have
        /// the same fill direction and the same colors, as the plugin would
        /// write them today, as stored, or under an earlier color trim.</summary>
        public static bool HoldsSlotContents(IEnumerable<LightPattern> patterns, WheelLedChannel.WheelLedSlot onWheel,
                                             Func<LightPattern, byte[]> wireBytes = null)
        {
            if (onWheel?.Rgb == null || onWheel.Rgb.All(b => b == 0)) return true;
            if (patterns == null) return false;
            if (wireBytes == null) wireBytes = p => p?.Rgb();
            foreach (var p in patterns)
            {
                if (p == null || p.DirectionWire != onWheel.DirectionWire) continue;
                var stored = p.Rgb();
                if (SamePattern(wireBytes(p), onWheel.Rgb) || SamePattern(stored, onWheel.Rgb)
                    || SameUnderSomeTrim(stored, onWheel.Rgb))
                    return true;
            }
            return false;
        }

        /// <summary>Take a slot's pattern into the library at that slot's
        /// place, because the wheel holds it and the library does not (owner,
        /// 2026-12-07): changed in G HUB with SimHub closed, or a library that
        /// came from a backup or another PC. The wheel's pattern wins and
        /// nothing needs writing. The pattern that was listed there moves to
        /// just below the top five, after any taken in before it in the same
        /// pass, so the other slots keep their places.</summary>
        /// <param name="keptBefore">How many this pass has taken in already.</param>
        public static LightPattern KeepSlotContents(LightPatternLibrary lib, int slot, string name,
                                                    byte direction, byte[] rgb, int keptBefore = 0)
        {
            if (lib?.Patterns == null || slot < 0 || slot >= lib.Patterns.Count) return null;
            var kept = Add(lib, name, direction, rgb, "wheel", trimExempt: true);
            if (kept == null) return null;
            lib.Patterns.Remove(kept);
            var displaced = lib.Patterns[slot];
            lib.Patterns[slot] = kept;
            int below = Math.Min(WheelLedChannel.CustomSlotCount + Math.Max(0, keptBefore), lib.Patterns.Count);
            lib.Patterns.Insert(Math.Max(slot + 1, below), displaced);
            NormalizeSlots(lib);
            return kept;
        }

        /// <param name="wireBytes">Turns a PATTERN into the bytes it becomes on
        /// the wire. Patterns normally hold sRGB intent, so on a calibrated
        /// wheel the bytes in a slot are the trimmed form and matching on raw
        /// values would adopt nothing and add a duplicate of every pattern. It
        /// takes the pattern rather than its bytes because the decision is per
        /// pattern: an exempt one goes out untrimmed, so its wire form IS its
        /// stored form. Defaults to the stored bytes, which is exactly right for
        /// an uncalibrated wheel and keeps this class free of any dependency on
        /// settings so it still link-compiles into the tests.</param>
        /// <param name="readName">The slot's own name on the wheel, used to name an
        /// adopted pattern instead of numbering it by position. Optional so the
        /// tests and any caller that cannot reach the wheel's name table still
        /// compile; those fall back to "CUSTOM n" as before.</param>
        public static int AdoptWheelOrder(LightPatternLibrary lib,
                                          Func<int, WheelLedChannel.WheelLedSlot> readSlot,
                                          int slotCount, bool allowAdd,
                                          Func<LightPattern, byte[]> wireBytes = null,
                                          Func<int, string> readName = null)
            => AdoptWheelOrder(lib, readSlot, slotCount, allowAdd, out _, wireBytes, readName);

        /// <param name="unreadable">How many of the slots gave no answer. The
        /// caller must not treat the wheel as imported while this is above
        /// zero: a slot that was never read still holds a pattern the library
        /// has no copy of, and SyncSlotsToWheel would write over it for good.
        /// A slot that reads as never programmed is an answer, not a miss.</param>
        public static int AdoptWheelOrder(LightPatternLibrary lib,
                                          Func<int, WheelLedChannel.WheelLedSlot> readSlot,
                                          int slotCount, bool allowAdd, out int unreadable,
                                          Func<LightPattern, byte[]> wireBytes = null,
                                          Func<int, string> readName = null)
        {
            unreadable = 0;
            if (lib == null || readSlot == null) { unreadable = Math.Max(0, slotCount); return 0; }
            if (wireBytes == null) wireBytes = p => p?.Rgb();
            int added = 0;

            for (int slot = 0; slot < slotCount; slot++)
            {
                WheelLedChannel.WheelLedSlot s = null;
                try { s = readSlot(slot); } catch { }
                if (s?.Rgb == null || s.Rgb.Length < 3) { unreadable++; continue; }   // leave the order alone
                if (s.Rgb.All(b => b == 0)) continue;               // never programmed: holds no pattern

                var match = lib.Patterns.FirstOrDefault(p => p != null
                    && SamePattern(wireBytes(p), s.Rgb)
                    && p.DirectionWire == s.DirectionWire);

                if (match == null)
                {
                    if (!allowAdd) continue;
                    // The user's own name for this slot, when the wheel gives us
                    // one. Numbering by position instead threw away a name we
                    // could read and then wrote the invented one back over it.
                    // Falls back to the position for a slot that has never been
                    // named, or a wheel that will not answer.
                    string onWheel = null;
                    if (readName != null)
                    {
                        try { onWheel = readName(slot); }
                        catch { }
                    }
                    if (!string.IsNullOrWhiteSpace(onWheel)) onWheel = onWheel.Trim();
                    if (string.IsNullOrWhiteSpace(onWheel)) onWheel = "CUSTOM " + (slot + 1);

                    // Straight out of the wheel, so already in the wheel's own
                    // space. Never trim these.
                    match = Add(lib, onWheel, s.DirectionWire, s.Rgb, "wheel", trimExempt: true);
                    added++;
                }

                // Move it to this slot's position. Slots are walked in order, so
                // the ones already placed stay where they were put.
                lib.Patterns.Remove(match);
                lib.Patterns.Insert(Math.Min(slot, lib.Patterns.Count), match);
            }

            NormalizeSlots(lib);
            return added;
        }

        // ---------------- event looks ----------------

        /// <summary>Looks everyone gets. Stable ids rather than generated ones,
        /// so a pattern that links to a shipped look still finds it on another
        /// PC.
        ///
        /// The redline colors are the ones the published car data actually uses
        /// at the red line, most common first (746 cars, 2026-11-29: blue 239,
        /// red 171, cornflower 14, white 8, sky blue 8, magenta 2). The pit
        /// limiter has no data source at all, so those are the shapes the owner
        /// described (two colors trading places; stripes trading places) plus
        /// the single-color flashes iRacing's car manuals show. 185 ms is the
        /// redline flash this plugin has always used; 400 ms is close to
        /// iRacing's pit flash and clear of the 250 ms floor on swaps.</summary>
        public static readonly (string Id, string Kind, string Name, string Hex, string Hex2, int BlinkMs)[] BuiltinLooks =
        {
            ("rl-blue",      LightLook.KindRedline, "Blue flash",       LightLook.SolidHex(0x00, 0x00, 0xFF), null, 185),
            ("rl-red",       LightLook.KindRedline, "Red flash",        LightLook.SolidHex(0xFF, 0x00, 0x00), null, 185),
            // Not the cornflower the car data uses (#6495ED): with that much
            // red and green in it an LED shows it as nearly white (owner, on
            // the wheel, 2026-11-29).
            ("rl-lightblue", LightLook.KindRedline, "Light blue flash", LightLook.SolidHex(0x28, 0x78, 0xFF), null, 185),
            ("rl-white",     LightLook.KindRedline, "White flash",      LightLook.SolidHex(0xFF, 0xFF, 0xFF), null, 185),
            ("rl-skyblue",   LightLook.KindRedline, "Sky blue flash",   LightLook.SolidHex(0x00, 0xBF, 0xFF), null, 185),
            ("rl-magenta",   LightLook.KindRedline, "Magenta flash",    LightLook.SolidHex(0xFF, 0x00, 0xFF), null, 185),

            ("pit-blue-yellow", LightLook.KindPit, "Blue and yellow",
                LightLook.SolidHex(0x00, 0x00, 0xFF), LightLook.SolidHex(0xFF, 0xFF, 0x00), PitStateMs),
            // Two white, two blue, two white, and the same with the colors traded.
            ("pit-stripes", LightLook.KindPit, "White and blue stripes",
                "FFFFFFFFFFFF0000FF0000FFFFFFFFFFFFFF0000FF0000FFFFFFFFFFFFFF",
                "0000FF0000FFFFFFFFFFFFFF0000FF0000FFFFFFFFFFFFFF0000FF0000FF", PitStateMs),
            ("pit-white",   LightLook.KindPit, "White flash",   LightLook.SolidHex(0xFF, 0xFF, 0xFF), null, PitStateMs),
            ("pit-magenta", LightLook.KindPit, "Magenta flash", LightLook.SolidHex(0xFF, 0x00, 0xFF), null, PitStateMs),
            ("pit-pink",    LightLook.KindPit, "Pink flash",    LightLook.SolidHex(0xFF, 0x69, 0xB4), null, PitStateMs),
        };

        /// <summary>How long each state of a shipped pit limiter look lasts.
        /// 400 read as too slow on the wheel (owner, 2026-11-29).</summary>
        public const int PitStateMs = 300;

        /// <summary>What a shipped look was before it was retuned, so a copy
        /// nobody has edited can follow the retune. Id, the old colors, the
        /// old state time. A look the user changed in any way no longer
        /// matches its entry here and is left exactly as they made it.</summary>
        private static readonly (string Id, string Hex, int BlinkMs)[] RetunedLooks =
        {
            ("rl-lightblue",    LightLook.SolidHex(0x64, 0x95, 0xED), 185),
            ("pit-blue-yellow", LightLook.SolidHex(0x00, 0x00, 0xFF), 400),
            ("pit-stripes",     "FFFFFFFFFFFF0000FF0000FFFFFFFFFFFFFF0000FF0000FFFFFFFFFFFFFF", 400),
            ("pit-white",       LightLook.SolidHex(0xFF, 0xFF, 0xFF), 400),
            ("pit-magenta",     LightLook.SolidHex(0xFF, 0x00, 0xFF), 400),
            ("pit-pink",        LightLook.SolidHex(0xFF, 0x69, 0xB4), 400),
        };

        /// <summary>Bring shipped looks that are still as they shipped up to
        /// their current tuning. Returns how many changed.</summary>
        public static int RetuneBuiltinLooks(LightPatternLibrary lib)
        {
            if (lib?.Looks == null) return 0;
            int changed = 0;
            foreach (var old in RetunedLooks)
            {
                var look = lib.Looks.FirstOrDefault(l => l != null && l.Id == old.Id);
                if (look == null || look.Origin != "builtin") continue;
                if (look.BlinkMs != old.BlinkMs
                    || !string.Equals(look.RgbHex, old.Hex, StringComparison.OrdinalIgnoreCase)) continue;
                var now = BuiltinLooks.FirstOrDefault(b => b.Id == old.Id);
                if (now.Id == null) continue;
                if (look.BlinkMs == now.BlinkMs
                    && string.Equals(look.RgbHex, now.Hex, StringComparison.OrdinalIgnoreCase)) continue;
                look.RgbHex = now.Hex; look.RgbHex2 = now.Hex2; look.BlinkMs = now.BlinkMs;
                changed++;
            }
            return changed;
        }

        /// <summary>Add the shipped looks, once. Returns how many were added.
        /// Sets no default: a library that gains looks behaves exactly as it
        /// did until the user picks one.</summary>
        public static int AddBuiltinLooks(LightPatternLibrary lib)
        {
            if (lib == null || lib.LooksSeeded) return 0;
            if (lib.Looks == null) lib.Looks = new List<LightLook>();
            int added = 0;
            foreach (var b in BuiltinLooks)
            {
                if (lib.Looks.Any(l => l.Id == b.Id)) continue;
                lib.Looks.Add(new LightLook
                {
                    Id = b.Id, Kind = b.Kind, Name = b.Name, RgbHex = b.Hex, RgbHex2 = b.Hex2,
                    BlinkMs = b.BlinkMs, Origin = "builtin",
                });
                added++;
            }
            lib.LooksSeeded = true;
            return added;
        }

        public static LightLook FindLook(LightPatternLibrary lib, string id)
        {
            if (lib?.Looks == null || string.IsNullOrEmpty(id)) return null;
            return lib.Looks.FirstOrDefault(l => l != null && l.Id == id);
        }

        public static List<LightLook> LooksOfKind(LightPatternLibrary lib, string kind)
        {
            if (lib?.Looks == null) return new List<LightLook>();
            return lib.Looks.Where(l => l != null
                && string.Equals(l.Kind, kind, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>The look One time setup's pit limiter switch turns on:
        /// White and blue stripes (owner, 2026-11-30).</summary>
        public const string SetupPitLookId = "pit-stripes";

        /// <summary>Whether the pit limiter shows something of ours on every
        /// pattern that has no answer of its own: a look that still exists, or
        /// the pattern's own colors. Off and nothing picked are both "no".</summary>
        public static bool PitDefaultOn(LightPatternLibrary lib)
        {
            if (lib == null) return false;
            var look = FindLook(lib, lib.DefaultPitLookId);
            bool exists = look != null && string.Equals(look.Kind, LightLook.KindPit, StringComparison.OrdinalIgnoreCase);
            var pick = EventLookRules.Classify(lib.DefaultPitLookId, LightLook.KindPit, exists);
            return pick == EventPick.Look || pick == EventPick.OwnColors;
        }

        /// <summary>One time setup's pit limiter switch. On picks White and
        /// blue stripes, unless something is already picked, which stays: a
        /// second run of setup must not undo a choice made on the LIGHTSYNC
        /// tab. Off picks nothing, so the revs keep showing under the limiter.
        /// Returns whether anything changed.</summary>
        public static bool SetPitDefaultOn(LightPatternLibrary lib, bool on)
        {
            if (lib == null) return false;
            string before = lib.DefaultPitLookId;
            if (!on)
            {
                lib.DefaultPitLookId = null;
            }
            else if (!PitDefaultOn(lib))
            {
                // The stripes can have been deleted. Any pit limiter look
                // beats none, and the pattern's own colors need no look at all.
                var pits = LooksOfKind(lib, LightLook.KindPit);
                var stripes = pits.FirstOrDefault(l => l.Id == SetupPitLookId);
                lib.DefaultPitLookId = stripes != null ? stripes.Id
                                     : pits.Count > 0 ? pits[0].Id
                                     : LightLook.OwnColorsId;
            }
            return !string.Equals(before ?? string.Empty, lib.DefaultPitLookId ?? string.Empty, StringComparison.Ordinal);
        }

        /// <summary>Add a look with a name that does not collide within its kind.</summary>
        public static LightLook AddLook(LightPatternLibrary lib, string kind, string name,
                                        string hex, string hex2, int blinkMs, string origin)
        {
            if (lib == null) return null;
            if (lib.Looks == null) lib.Looks = new List<LightLook>();
            string wanted = string.IsNullOrWhiteSpace(name) ? "Look" : name.Trim();
            var taken = new HashSet<string>(
                LooksOfKind(lib, kind).Where(l => l.Name != null).Select(l => l.Name),
                StringComparer.OrdinalIgnoreCase);
            string unique = wanted;
            for (int n = 2; taken.Contains(unique) && n < 1000; n++) unique = wanted + " (" + n + ")";
            var look = new LightLook
            {
                Id = NewId(), Kind = kind, Name = unique, RgbHex = hex,
                RgbHex2 = string.IsNullOrWhiteSpace(hex2) ? null : hex2,
                BlinkMs = Math.Max(0, blinkMs), Origin = origin,
            };
            lib.Looks.Add(look);
            return look;
        }

        /// <summary>Remove a look and everything that pointed at it, so nothing
        /// is left linked to a look that no longer exists.</summary>
        public static bool RemoveLook(LightPatternLibrary lib, string id)
        {
            if (lib?.Looks == null || string.IsNullOrEmpty(id)) return false;
            if (lib.Looks.RemoveAll(l => l != null && l.Id == id) == 0) return false;
            if (lib.DefaultRedlineLookId == id) lib.DefaultRedlineLookId = null;
            if (lib.DefaultPitLookId == id) lib.DefaultPitLookId = null;
            if (lib.Patterns != null)
                foreach (var p in lib.Patterns)
                {
                    if (p == null) continue;
                    if (p.RedlineLookId == id) p.RedlineLookId = null;
                    if (p.PitLookId == id) p.PitLookId = null;
                }
            return true;
        }
    }

    /// <summary>Where the look for an event came from.</summary>
    public enum EventLookSource { None, PerCar, CarData, PatternLink, Default }

    /// <summary>The rules for event looks, kept free of the wheel and of
    /// settings so they can be tested: which look wins, and what a look shows
    /// at a given moment.</summary>
    /// <summary>What an id standing where a look's id would turns out to be.</summary>
    public enum EventPick
    {
        /// <summary>Nothing chosen here: look further down the order.</summary>
        None,
        /// <summary>A look from the bank.</summary>
        Look,
        /// <summary>The pattern's own colors (see LightLook.OwnColorsId).</summary>
        OwnColors,
        /// <summary>Nothing on the lights (pit limiter only).</summary>
        Off,
    }

    /// <summary>Steps back and forward through edits, for the pattern and look
    /// editors. Holds whole snapshots: the things edited are a few dozen bytes.
    ///
    /// The caller records the state BEFORE each change. Undo hands back the
    /// most recent recorded state that differs from the current one, so an
    /// action that changed nothing never shows up as a dead step.</summary>
    public sealed class EditHistory<T>
    {
        private readonly List<T> _undo = new List<T>();
        private readonly List<T> _redo = new List<T>();
        private readonly int _cap;
        private readonly IEqualityComparer<T> _eq = EqualityComparer<T>.Default;

        public EditHistory(int cap = 50) { _cap = Math.Max(1, cap); }

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Record the state as it is before a change. A fresh edit
        /// ends any chance to redo what was undone before it.</summary>
        public void Record(T before)
        {
            _redo.Clear();
            if (_undo.Count > 0 && _eq.Equals(_undo[_undo.Count - 1], before)) return;
            _undo.Add(before);
            if (_undo.Count > _cap) _undo.RemoveAt(0);
        }

        public bool TryUndo(T current, out T restored)
        {
            while (_undo.Count > 0)
            {
                T prev = _undo[_undo.Count - 1];
                _undo.RemoveAt(_undo.Count - 1);
                if (_eq.Equals(prev, current)) continue;       // a step that changed nothing
                _redo.Add(current);
                restored = prev;
                return true;
            }
            restored = default(T);
            return false;
        }

        public bool TryRedo(T current, out T restored)
        {
            while (_redo.Count > 0)
            {
                T next = _redo[_redo.Count - 1];
                _redo.RemoveAt(_redo.Count - 1);
                if (_eq.Equals(next, current)) continue;
                _undo.Add(current);
                restored = next;
                return true;
            }
            restored = default(T);
            return false;
        }
    }

    public static class EventLookRules
    {
        /// <summary>How long each state lasts when the pit limiter flashes the
        /// bar in the pattern's own colors. About the rate the sims flash it.</summary>
        public const int OwnFlashMs = LightPatternStore.PitStateMs;

        // When the wheel commits a slot change to its permanent memory, measured
        // by cutting its power (SLOTPOWERTEST, owner's G PRO, 2026-11-29): not
        // when the write arrives, and not while writes keep coming (199 of
        // them over 101 s, none saved), but once they have STOPPED for a
        // while. 16 s of quiet did not save; 27 s did. A pattern switch is
        // saved by the same rule.

        /// <summary>The longest quiet that was seen NOT to save.</summary>
        public const int SaveQuietLoMs = 16000;
        /// <summary>The shortest quiet that was seen to save. After this long
        /// with nothing sent, a change of ours is taken to be saved.</summary>
        public const int SaveQuietHiMs = 27000;

        /// <summary>How often the hold-off selects the showing pattern again
        /// while driving, so the quiet never grows long enough for a slot's
        /// colors to be saved. Half the longest quiet seen not to save, which leaves
        /// room for a late thread or a slow reply.</summary>
        public const int HoldOffMs = 8000;

        /// <summary>What an id in a default, a link or a per-car entry means
        /// for this kind of event. <paramref name="lookExists"/> says whether
        /// the id names a look of that kind in the bank; an id that names
        /// nothing (a look since deleted) is no choice at all.</summary>
        public static EventPick Classify(string id, string kind, bool lookExists)
        {
            if (string.IsNullOrEmpty(id)) return EventPick.None;
            if (id == LightLook.OwnColorsId) return EventPick.OwnColors;
            // The redline has no "off": the bar's flash there is not ours to remove.
            if (id == LightLook.OffId)
                return kind == LightLook.KindPit ? EventPick.Off : EventPick.None;
            return lookExists ? EventPick.Look : EventPick.None;
        }

        /// <summary>A look that swaps between two frames rewrites the wheel's
        /// slot on every swap, so it gets a floor no matter what the look asks
        /// for (owner, 2026-11-29).</summary>
        public const int SwapFloorMs = 250;

        /// <summary>Swap time for a two-frame look that names none.</summary>
        public const int DefaultSwapMs = LightPatternStore.PitStateMs;

        /// <summary>Which source supplies the look. Each event (redline, pit
        /// limiter) is resolved on its own.
        ///
        /// With car matching ON the car's matched data wins, even over a link
        /// on the pattern that is showing: the user's own entry for the car,
        /// then the car's published data. With matching OFF neither is
        /// consulted, so the switch is a clean choice between accurate and
        /// personal. Below that: the showing pattern's link, then the default
        /// look, then nothing (the bar keeps its own colors). Owner's order,
        /// 2026-11-29.</summary>
        public static EventLookSource Resolve(bool matching, bool perCarEntry, bool carDataLook,
                                              bool patternLink, bool defaultLook)
        {
            if (matching && perCarEntry) return EventLookSource.PerCar;
            if (matching && carDataLook) return EventLookSource.CarData;
            if (patternLink) return EventLookSource.PatternLink;
            if (defaultLook) return EventLookSource.Default;
            return EventLookSource.None;
        }

        /// <summary>How long each of a two-frame look's frames is shown.</summary>
        public static int SwapMs(int blinkMs)
            => Math.Max(SwapFloorMs, blinkMs > 0 ? blinkMs : DefaultSwapMs);

        /// <summary>What a look shows <paramref name="elapsedMs"/> after it took
        /// the strip: which frame, and whether the bar is lit. Starts lit on
        /// frame one.</summary>
        public static void FrameAt(bool twoFrames, int blinkMs, long elapsedMs, out int frame, out bool lit)
        {
            if (elapsedMs < 0) elapsedMs = 0;
            if (twoFrames)
            {
                frame = (int)((elapsedMs / SwapMs(blinkMs)) & 1L);
                lit = true;
                return;
            }
            frame = 0;
            lit = blinkMs <= 0 || ((elapsedMs / blinkMs) & 1L) == 0L;
        }

        /// <summary>How long the redline must hold before its color is written.
        ///
        /// As short as the wheel allows (owner, 2026-12-10: "i want the flash
        /// as responsive as possible. the timing matters especially at high
        /// skill levels"). The wait used to be most of a blink (160 ms of a
        /// 185 ms one), to save a slot write on a tap of the limiter, back when
        /// how many writes the wheel's memory could take was the worry; it is
        /// not one any more. It also meant a visit to the redline shorter than
        /// that never got the color at all, and left the write 25 ms to finish
        /// in before the first lit state.
        ///
        /// A blinking redline opens with a dark state, and the write still
        /// rides inside it, but at its start: after <see cref="RedlineLeadMs"/>,
        /// which is what the level writer needs to get the dark level out
        /// first, so the write never delays the flash itself. That leaves the
        /// rest of the dark state for the write's steps, one missed answer
        /// from the wheel included, and the first lit state comes up in the
        /// right color.
        ///
        /// What it cannot do is show the color AT the redline on a visit
        /// shorter than one blink: the flash is dark for that long. It used to
        /// show on the bar as it relit afterwards, for the release time, as a
        /// confirmation; after an upshift that read as the first LED or two
        /// flashing the redline color (owner, 2026-12-20), so a shift now ends
        /// it at once (<see cref="RevsLeftRedline"/>).
        ///
        /// A steady look has no flash to wait for, and its color is the whole
        /// signal: it is written at once.</summary>
        public static int RedlineDwellMs(bool blinks, int stateMs)
            => blinks ? Math.Max(0, Math.Min(RedlineLeadMs, stateMs - 25)) : 0;

        /// <summary>The head start the flash's first dark level gets over the
        /// color write. A flash edge is an urgent level
        /// (WheelLedChannel.SetLevel), which the level writer sends at once or
        /// at most 20 ms behind its last write, so this is that with a little
        /// over.</summary>
        public const int RedlineLeadMs = 30;

        /// <summary>The on/off rule every event uses: on once the signal has
        /// held for <paramref name="dwellMs"/>, off once it has been gone for
        /// <paramref name="releaseMs"/>.</summary>
        /// <param name="bridgeGaps">Count the hold from the first touch across
        /// gaps shorter than the release. For the redline: a limiter drops
        /// the flag for a frame or two at every cut, and counting from scratch
        /// each time meant a car held on its limiter might never get its color
        /// (on-bursts of 12 to 138 ms in a recorded Forza drive), while once
        /// the color was on the same gaps were ridden out. With this both ends
        /// treat a bounce the same way.</param>
        public static void Hold(bool on, long now, int dwellMs, int releaseMs,
                                ref long onSince, ref long offSince, ref bool active, ref long activeSince,
                                bool bridgeGaps)
        {
            if (on)
            {
                offSince = 0;
                if (onSince == 0) onSince = now;
                if (!active && now - onSince >= dwellMs) { active = true; activeSince = now; }
                return;
            }
            if (!bridgeGaps) onSince = 0;
            if (!active && !bridgeGaps) return;
            if (offSince == 0) offSince = now;
            if (now - offSince < releaseMs) return;
            onSince = 0;
            active = false;
        }

        /// <summary>How long after the redline ends before the rev colors go
        /// back. Rides out the limiter's bounce, which drops the flag for a few
        /// frames at a time and would otherwise cost two writes per bounce.</summary>
        public const int RedlineReleaseMs = 100;

        /// <summary>How far the revs may fall below the last redline frame's and
        /// still read as a limiter cut rather than leaving the redline. A cut
        /// dips a few percent; an upshift drops a fifth or more. One figure for
        /// the flash (RpmLedController) and the redline color, so both read a
        /// cut and a shift the same way.</summary>
        public const double LimiterCutMinRatio = 0.92;

        /// <summary>The redline is over for certain: with the revs known on
        /// both frames, they have fallen past a limiter cut's dip. Ends the
        /// redline color at once instead of after <see cref="RedlineReleaseMs"/>,
        /// which showed it on the one or two LEDs lit after an upshift (owner,
        /// 2026-12-20). False when either is unknown, so a source with no revs
        /// keeps the release.</summary>
        public static bool RevsLeftRedline(double rpm, double redlineRpm)
            => !double.IsNaN(rpm) && !double.IsNaN(redlineRpm) && redlineRpm > 0
               && rpm < redlineRpm * LimiterCutMinRatio;

        /// <summary>The same for the pit limiter at both ends: a flicker of the
        /// flag is not a pit stop.</summary>
        public const int PitDwellMs = 200;
    }

    /// <summary>Holds the pit limiter look still while the car sits parked with
    /// the limiter on (owner, 2026-12-08). A two-picture look rewrites a slot at
    /// every swap, and nine minutes in the pits came to about 1,900 slot writes
    /// on the connection the game's force feedback uses. Not at once: a car
    /// stopped for a pit stop still swaps for a while. Moving again resumes the
    /// swap.</summary>
    public sealed class PitParkHold
    {
        /// <summary>Stopped this long with the limiter on before the look holds.</summary>
        public const int HoldAfterMs = 30000;

        /// <summary>Below this the car counts as stopped. A crawl down the pit
        /// lane is well above it.</summary>
        public const double StoppedBelowKmh = 2.0;

        private long _stoppedSince = -1;
        private int _heldFrame;

        /// <summary>The look is being held still.</summary>
        public bool Held { get; private set; }

        /// <summary>One frame while the pit look is up: the picture and lit state
        /// the look would show now, and what to show instead. Held, that is the
        /// picture showing when the hold began, lit. A speed the game does not
        /// report (NaN) counts as moving, so the look swaps as it always did.</summary>
        public void Step(long nowMs, double speedKmh, int frame, bool lit, out int showFrame, out bool showLit)
        {
            bool stopped = Math.Abs(speedKmh) < StoppedBelowKmh;
            if (!stopped)
            {
                _stoppedSince = -1;
                Held = false;
            }
            else
            {
                if (_stoppedSince < 0) _stoppedSince = nowMs;
                if (!Held && nowMs - _stoppedSince >= HoldAfterMs)
                {
                    Held = true;
                    _heldFrame = frame;
                }
            }
            showFrame = Held ? _heldFrame : frame;
            showLit = Held || lit;
        }

        /// <summary>The pit look went away: the next one starts from moving.</summary>
        public void Reset()
        {
            _stoppedSince = -1;
            Held = false;
        }
    }

    /// <summary>The flags the rev lights can show. Each has its own setting, and
    /// none depends on the redline and pit limiter looks being in use (owner,
    /// 2026-11-29). Blue and green are left out on purpose: blue comes out
    /// constantly in multiclass racing, and green says what the driver can
    /// already see. Black has no color an LED can show.</summary>
    [Flags]
    public enum EventFlag
    {
        None = 0,
        Yellow = 1,
        White = 2,
        /// <summary>Black with an orange disc: damage, pit now. SimHub calls
        /// it the orange flag.</summary>
        Meatball = 4,
        Checkered = 8,
    }

    /// <summary>What each flag looks like on ten LEDs. Free of the wheel and of
    /// settings, like <see cref="EventLookRules"/>, so it can be tested.</summary>
    public static class EventFlagRules
    {
        /// <summary>How long a flag is shown when it comes out. Not for as
        /// long as it flies: a full-course yellow can last minutes.</summary>
        public const int ShowMs = 3000;

        /// <summary>How long each state lasts while it shows. Above the
        /// two-frame floor, so the checkered flag swaps at this rate too.</summary>
        public const int StateMs = 300;

        /// <summary>The one flag to show when several come out on the same
        /// frame: the one that changes what the driver does soonest.</summary>
        public static EventFlag First(EventFlag rising)
        {
            if ((rising & EventFlag.Yellow) != 0) return EventFlag.Yellow;
            if ((rising & EventFlag.Meatball) != 0) return EventFlag.Meatball;
            if ((rising & EventFlag.White) != 0) return EventFlag.White;
            if ((rising & EventFlag.Checkered) != 0) return EventFlag.Checkered;
            return EventFlag.None;
        }

        /// <summary>The checkered flag is the only one with two pictures: the
        /// lit and dark LEDs trade places. The others flash in place.</summary>
        public static bool TwoFrames(EventFlag flag) => flag == EventFlag.Checkered;

        /// <summary>A flag's picture as sRGB intent, 3 bytes per LED, LED 1
        /// first. Yellow and white fill the bar. The meatball is every other
        /// LED orange with the ones between dark, because the flag itself is
        /// black and orange. The checkered flag is every other LED white, and
        /// its second frame is the other five.</summary>
        public static byte[] Picture(EventFlag flag, int frame)
        {
            var rgb = new byte[WheelLedChannel.LedCount * 3];
            for (int i = 0; i < WheelLedChannel.LedCount; i++)
            {
                byte r = 0, g = 0, b = 0;
                switch (flag)
                {
                    case EventFlag.Yellow: r = 0xFF; g = 0xFF; break;
                    case EventFlag.White: r = g = b = 0xFF; break;
                    case EventFlag.Meatball:
                        if ((i & 1) == 0) { r = 0xFF; g = 0x80; }
                        break;
                    case EventFlag.Checkered:
                        if ((i & 1) == (frame & 1)) r = g = b = 0xFF;
                        break;
                }
                rgb[i * 3] = r; rgb[i * 3 + 1] = g; rgb[i * 3 + 2] = b;
            }
            return rgb;
        }
    }
}
