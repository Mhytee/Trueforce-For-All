// Drives the Logitech G PRO (and RS50, and G923 Xbox) wheel rim's rev/shift
// LEDs over HID++. The G923 Xbox uses the SAME 0x807A feature and level pair;
// it just exposes no 7-byte SHORT collection, so its SHORT-form commands ride
// the 20-byte LONG collection padded to 20B with report id 0x11 (see the
// _cmdShort fields). The G923 PlayStation variant is different: it uses the
// legacy F8-12 report, handled by LegacyLedF8Channel, not this class.
//
// Protocol decoded 2026-05-16 from a USBPcap capture of the rev lights being
// driven in a game on a G PRO (captures/gpro_leds.pcap; replies decoded
// 2026-08-11 by fn2_effect_probe.py). G HUB was CLOSED for that capture: the
// writer is Logitech's driver stack on its own, so do not describe this as
// "G HUB's sequence". mescon's RS50 RGB-zone model (page 0x807B, per-LED RGB,
// 6-step apply) does NOT apply to the G PRO. The G PRO is LEVEL-based, and
// mescon's PROTOCOL_SPECIFICATION.md section 9.3.2 names the functions:
//
//   * Feature page 0x807A (resolved via HID++ root getFeature; this wheel =
//     index 0x09, but it varies per wheel/firmware so always resolve it).
//   * Function-byte software-ID nibble = 0x0d (what the captured host uses).
//   * fn0 = GET_INFO. Reply params: [version, STRIP LENGTH, length again, ..].
//     The strip length is 0x0a on the G PRO/RS50 and 0x05 on a G923 (mescon,
//     issue #20, 2026-08-11): a G923 has ten LEDs but lights them outside-in
//     in fixed symmetric pairs, so only five steps are addressable. The level
//     is a fraction of THIS length, so we read it instead of assuming 10.
//   * fn1 = GET_CAPS (the supported-effect list). No longer sent: it existed
//     only for parity with the old arm burst and its reply was ignored.
//   * fn2 = GET_STATE. Reply param 0 = the live effect. 0 = displaying
//     nothing, and in that state the wheel REFUSES every fn6 level with
//     HID++ error 5 (LogitechInternal) - dark lights that look like success
//     to a writer that never reads replies, which we were until 2026-08-11.
//   * fn3 = SET_EFFECT. The captured host sends `fn3 param 0x02` only after
//     fn2 answered 0 (our capture); with the wheel already displaying, no
//     fn3 is sent (PeposCJ's first-party captures, spec 12.4). mescon's RS50
//     result says an unconditional fn3 stomps the user's chosen effect, so
//     we query first and skip it when the wheel is already lit.
//
// WHEN, not just what. mescon's two live G HUB captures (issue #20,
// 2026-08-14: a full AC EVO session and an iRacing LED bring-up) show the
// fn0/fn1/fn2 reads happening ONCE at wheel attach and then nothing but the
// bare fn2 + fn6 level pair, with no fn3/fn4/fn7 in any session; an arm
// sequence fired mid-session killed the wheel's input path on his hardware,
// and fired at SDK session init left the session open but never streaming.
// That squares with the load-bearing fn3 above if the effect selection is
// persistent firmware state which his wheels already had set. So ALL
// discovery and any fn3 happen once in TryOpenGroup, at attach, before a
// session exists; after that this class only ever sends the fn2 + fn6 pair.
// We used to re-run the whole burst on the first rev level, which is in
// game, mid-session, the exact case he measured.
//
// THIS IS ALIGNMENT AND DEAD-TRAFFIC REMOVAL, NOT A FIX FOR A BUG WE HAVE.
// The discriminating experiment already ran here (owner rig, FH6 on a G PRO,
// 2026-08-14): with Mode B on and our self-armed ep3 stream carrying force,
// mid-drive pattern switches (fn3 + fn6 + fn7, plus a preview sweep) produced
// NO force blip. Our own ep3 stream is immune to a mid-session fn3 on
// G PRO/Windows. mescon's kill was against a NATIVE, driver-armed stream on
// his Linux stack: same endpoint and wire format, different arming path, so
// his result is not refuted by ours and ours is not explained by his. What
// the re-burst cost us was three reads whose answers TryOpenGroup already
// had, on a pipe we know is sensitive, at the worst available moment. That
// is reason enough to stop sending it, and it keeps us honest against a
// second implementation's captures, but do not write this up as a fix. The
// G923 Xbox 0x807A path is still unvalidated on hardware, and that is where
// an untested divergence would have bitten.
//   * Per update + keepalive: SHORT fn2 `10 ff IDX 2d 00 00 00` then LONG
//     fn6 `11 ff IDX 6d 00 01 00 <len> 00 LL 00..` where byte 7 = strip
//     length and byte 9 (LL) = rev level 0..len = how many steps light. The
//     captured host resends this pair continuously even when LL is
//     unchanged; the wheel's onboard profile owns the colors / direction /
//     scaling, so there is NO RGB or per-LED control here, only the level.
//
// Transport detail (Windows): the HID++ interface is split into three HID
// collections by report size, maxOut 7=SHORT(0x10) / 20=LONG(0x11) /
// 64=VERY_LONG(0x12). A report ID is only valid on its own collection and a
// request's reply comes back on a different handle, so we open all three and
// route by report ID. Independent of FFB / the Trueforce ep3 stream.

using System;
using System.Collections.Generic;
using System.Threading;
using HidSharp;

namespace TrueforceForAll.Core
{
    public sealed class WheelLedChannel : IDisposable
    {
        // HID++ report IDs and their on-wire total lengths (incl. report ID).
        private const byte RepShort    = 0x10; private const int LenShort    = 7;
        private const byte RepLong     = 0x11; private const int LenLong     = 20;
        private const byte RepVeryLong = 0x12; private const int LenVeryLong = 64;

        private const byte DevWired   = 0xFF;  // HID++ device index for a wired device
        private const byte RootIndex  = 0x00;  // HID++ IRoot feature is always index 0
        // root getFeature: fn0 | sw-id 0x0B. Instance, not const: the
        // settings-only channel (see the ctor) answers to its own sw-id.
        private readonly byte RootGetFn = 0x0B;

        private const ushort PageRevLights = 0x807A; // LIGHTSYNC effect / rev level
        // Per-slot RGB config (Logitech: RPM_LED_PATTERN). Where a custom
        // LIGHTSYNC slot's colors and animation direction live. Documented from
        // mescon's Linux driver, which verified it on an RS50; whether a G PRO
        // implements it is exactly what ProbeSlotFeature exists to find out.
        private const ushort PageSlotConfig = 0x807B;
        // Standard HID++ brightness control. A DEVICE-level setting, not part of a
        // slot: mescon's driver stomped users' stored profile brightness by
        // writing it during slot applies (his issue #29), which is why our slot
        // writes never touch it and this lives on its own.
        private const ushort PageBrightness = 0x8040;
        private readonly byte SwId         = 0x0D;   // fn-byte sw-id nibble of the captured host
        // ReadSelection's own sw-id. The level keepalive sends fn2 with SwId
        // about once a second and never reads the replies, so they pile up on
        // the reply stream: a fn2 asked with SwId would be matched to one of
        // those, up to half a minute old. Nothing else here uses 0x0E (0x0A is
        // the OLED channel, 0x0B root lookups, 0x0C the settings channel).
        private const byte SelReadSwId = 0x0E;

        /// <summary>Default / maximum strip length. The real per-wheel length
        /// comes from fn0 at resolve time (10 on G PRO/RS50, 5 on a G923);
        /// use <see cref="StripLength"/> once the channel is ready.</summary>
        public const int LedCount = 10;

        // A game's HID++ FFB and these LEDs share ONE control pipe into a
        // single command processor on the wheel. The captured Logitech host
        // resends the level pair ~every 156 ms, but it isn't fighting a sim's
        // ~250-500 Hz FFB stream for that pipe; we are. Resending that fast
        // starved FFB (it cut in/out and the soft endstop snapped). The wheel
        // holds the level fine for far longer, so we keep alive only ~1 Hz,
        // and skip even that whenever a real change-write already refreshed
        // it within the interval.
        private const int KeepAliveMs = 1000;
        // Minimum gap between level-pair writes, matching the captured host,
        // which sends the pair at a STEADY ~156 ms regardless of how fast revs
        // change and never bursts.
        //
        // THE OLD REASON GIVEN HERE WAS WRONG and is recorded because it was
        // load-bearing. It claimed bursting LED writes starved the
        // game's FFB on the shared pipe and caused "FFB goes limp when the
        // lights come on". That is not what did it: the limp came from sending
        // FFB on the LED endpoint at all while Trueforce was driving force over
        // ep3, and it was fixed by zeroing FFB on that endpoint (owner,
        // 2026-08-24). Write RATE was never shown to be the cause.
        //
        // MEASURED 2026-08-24 on a G PRO: 40 ms (25 Hz) drives the bar visibly
        // more responsively with NO force cutout, in a car, with the game's own
        // FFB running. So the 160 ms floor was costing latency for nothing, and
        // the default is now the number that was actually driven rather than the
        // one G HUB happens to use.
        //
        // 40 is not a proven ceiling either: nobody has tried faster. It is the
        // fastest value with evidence behind it, which is the bar for changing
        // this. LEDRATE<ms> still moves it live if someone wants to push further.
        //
        // Note the floor only caps BURSTS. A rev bar has ten steps, so real
        // traffic is bounded by how often the level actually changes, not by
        // this number.
        private static volatile int _changeMinMs = 40;
        public static int ChangeMinMsValue
        {
            get { return _changeMinMs; }
            set { _changeMinMs = value < 10 ? 10 : (value > 1000 ? 1000 : value); }
        }
        private static int ChangeMinMs { get { return _changeMinMs; } }

        private readonly Action<string> _log;
        private readonly object _io = new object();

        // One open stream per HID++ report size (see file header).
        private HidStream _short, _long, _veryLong;
        private string _devName;

        // Where SHORT-form HID++ commands (getFeature, ARM, the fn2 of the level
        // pair) are written. The G PRO has a real 7-byte SHORT collection and
        // uses report id 0x10. The G923 Xbox exposes NO 7-byte collection, so its
        // SHORT commands ride the 20-byte LONG collection instead, padded to 20B
        // and sent with report id 0x11 (its FFB uses 0x11 the same way).
        private HidStream _cmdShort;
        private int  _cmdShortLen;      // pad SHORT commands to this length (7 or 20)
        private byte _cmdShortRepId;    // report id for SHORT commands (0x10 or 0x11)

        private byte _idxRev;       // resolved feature index of page 0x807A

        /// <summary>The HID++ feature index the rev lights live at on this
        /// wheel (0 until resolved). Lets the plugin look up what the wire tap
        /// last saw written to the strip.</summary>
        public byte RevFeatureIndex => _idxRev;
        private HidStream _replyStream;     // the collection that carried the getFeature reply
        private volatile int _stripLen = LedCount;  // fn0's strip length (10 G PRO/RS50, 5 G923)

        // Effect selection. The wheel has ONE pattern selector (the same one
        // its base menu shows); we read it (fn2) and set it (fn3 + commit +
        // fn7) deliberately, and NEVER revert it: a pick is exactly as real
        // as using the base's own menu. _knownSelection is the last state we
        // read or wrote (0 = not seen yet / displaying nothing);
        // _pendingSelect is a pick made while the pipe wasn't writable,
        // applied at the next arm.
        private volatile int _knownSelection;
        private volatile int _pendingSelect;
        private bool _ready;
        private volatile bool _armed;
        // True when the open path found a dark panel (fn2 = 0) and sent the
        // fn3 that wakes it. Only then is the post-pair fn2 check meaningful.
        private bool _wokeDarkPanel;
        private volatile int  _level;       // target rev level 0..StripLength (set by SetLevel)
        private int  _sentLevel = -1;       // last level actually written to the wire
        private long _lastWriteMs;          // last time the level pair hit the wire
        private Thread _hbThread;
        private volatile bool _hbStop;

        public bool IsReady => _ready;

        /// <summary>Addressable rev steps on this wheel, from fn0 (GET_INFO):
        /// 10 on the G PRO/RS50, 5 on a G923. <see cref="LedCount"/> until the
        /// wheel has answered. The fn6 level is a fraction of THIS.</summary>
        public int StripLength => _stripLen;

        public string ResolvedInfo =>
            _ready ? $"revFeat=0x{_idxRev:X2} strip={_stripLen} via {_devName}" : "(not resolved)";

        public WheelLedChannel(Action<string> log)
        {
            _log = log ?? (_ => { });
        }

        // ---- Settings-only channel ------------------------------------------
        //
        // The same discovery and transport, opened for the wheel's settings
        // (today: its rotation range) by someone who is NOT driving the lights.
        // It resolves no 0x807A, never wakes a dark panel and never arms, so a
        // user with the lights off gets nothing written to them. It answers to
        // its own sw-id (0x0C, beside the lights' 0x0D and the screen's 0x0A),
        // because every open handle on a collection sees every reply and only
        // the full function byte tells whose reply it is.
        private readonly bool _settingsOnly;
        private const byte SettingsSwId = 0x0C;

        public WheelLedChannel(Action<string> log, bool settingsOnly) : this(log)
        {
            _settingsOnly = settingsOnly;
            if (settingsOnly) { SwId = SettingsSwId; RootGetFn = SettingsSwId; }
        }

        private byte _idxRange;      // 0x8138 Rotation Range (G PRO, RS50), 0 = absent
        private byte _idxAperture;   // 0x8123 force feedback, for its aperture (G923 Xbox)
        private volatile int _knownRangeDeg;

        /// <summary>True when the wheel exposes a range this channel can read
        /// and write (settings-only channels, once open).</summary>
        public bool HasRotationRange => _ready && (_idxRange != 0 || _idxAperture != 0);

        /// <summary>True when the wheel has the Rotation Range feature (G PRO,
        /// RS50), which announces every change, the base's own menu included.
        /// The G923 Xbox keeps its range in 0x8123 and announces nothing.</summary>
        public bool AnnouncesRotationRange => _ready && _idxRange != 0;

        /// <summary>The range the wheel last told us, whichever came last: a
        /// reply to a read or write, or a change it announced on its own (0x8138
        /// broadcasts the new value whenever it changes). 0 until it has said
        /// anything on this connection.</summary>
        public int LastKnownRangeDeg => _knownRangeDeg;

        // The range listener: a handle of its own on the reply collection, read
        // by HidSharp's input receiver (the steering reader's pattern). It waits
        // with no timeout, so a quiet wheel costs nothing and throws nothing; a
        // timed read throws a TimeoutException on every empty pass, which
        // SimHub logs (first chance) as an error with a stack trace. Passive:
        // it writes nothing, so it adds no traffic to the pipe the game's force
        // shares. Every handle gets its own copy of every input report, so it
        // takes nothing from the replies the queries read.
        private HidStream _listenStream;
        private HidSharp.Reports.Input.HidDeviceInputReceiver _listenReceiver;
        private readonly object _listenGate = new object();
        private byte[] _listenBuf;
        private bool _announceLogged;

        /// <summary>True while the range listener runs.</summary>
        public bool IsListeningForRange
        {
            get { var r = _listenReceiver; return r != null && r.IsRunning; }
        }

        /// <summary>Start hearing the wheel's range announcements as they
        /// arrive (0x8138 wheels). A change shows in
        /// <see cref="LastKnownRangeDeg"/>. Opens a handle, so call it off the
        /// telemetry thread. False when it will not open.</summary>
        public bool StartRangeListener()
        {
            lock (_io)
            {
                if (!AnnouncesRotationRange) return false;
                if (IsListeningForRange) return true;
                StopRangeListenerLocked();
                var dev = _replyStream?.Device;
                if (dev == null) return false;
                try
                {
                    var rd = dev.GetReportDescriptor();
                    if (!dev.TryOpen(out HidStream s)) return false;
                    _listenStream = s;
                    _listenBuf = new byte[Math.Max(LenVeryLong, dev.GetMaxInputReportLength())];
                    _listenReceiver = rd.CreateHidDeviceInputReceiver();
                    _listenReceiver.Received += OnRangeListenReceived;
                    _listenReceiver.Start(s);
                    return true;
                }
                catch (Exception ex)
                {
                    _log($"[RANGE] could not listen for range changes: {ex.Message}");
                    StopRangeListenerLocked();
                    return false;
                }
            }
        }

        public void StopRangeListener()
        {
            lock (_io) StopRangeListenerLocked();
        }

        private void StopRangeListenerLocked()
        {
            var r = _listenReceiver;
            var s = _listenStream;
            _listenReceiver = null;
            _listenStream = null;
            try { if (r != null) r.Received -= OnRangeListenReceived; } catch { }
            try { s?.Close(); } catch { }
            try { s?.Dispose(); } catch { }
        }

        private void OnRangeListenReceived(object sender, EventArgs e)
        {
            var r = sender as HidSharp.Reports.Input.HidDeviceInputReceiver;
            if (r == null) return;
            lock (_listenGate)
            {
                var buf = _listenBuf;
                if (buf == null) return;
                try
                {
                    while (r.TryRead(buf, 0, out HidSharp.Reports.Report report))
                        NoteRangeBroadcast(buf, report != null ? Math.Min(report.Length, buf.Length) : buf.Length);
                }
                catch { }
            }
        }

        /// <summary>Settings-only open: streams, then the range feature. 0x8138
        /// first (G PRO, RS50); the G923 Xbox has none and keeps its range in
        /// 0x8123. Called under the probe gate from TryGroup.</summary>
        private bool ResolveSettingsFeatures(string stem)
        {
            _idxRange = TryGetFeature(WheelRotationRange.PageRotationRange);
            if (_idxRange == 0)
                _idxAperture = TryGetFeature(WheelRotationRange.PageForceFeedback);
            if (_idxRange == 0 && _idxAperture == 0)
            {
                _log($"[RANGE] no rotation-range feature answered in group {stem}");
                return false;
            }
            _log(_idxRange != 0
                ? $"[RANGE] rotation range at feature 0x{_idxRange:X2} (0x8138) via {_devName}"
                : $"[RANGE] rotation range in the force-feedback feature 0x{_idxAperture:X2} (0x8123) via {_devName}");
            return true;
        }

        /// <summary>Read the wheel's rotation range in degrees, or -1. drain:
        /// throw away whatever replies are queued first, so the answer is to
        /// THIS question. For the read a write is decided on; the repeating
        /// reads leave it off (see below).</summary>
        public int TryReadRotationRange(bool drain = false)
        {
            lock (_io)
            {
                if (!HasRotationRange) return -1;
                byte idx = _idxRange != 0 ? _idxRange : _idxAperture;
                byte fn  = _idxRange != 0 ? Fn(1) : Fn(5);   // 0x8138 GET / 0x8123 GET_APERTURE
                var resp = new byte[LenVeryLong];
                // No drain first: a drain ends on a read timeout, which SimHub
                // logs as an error with a stack trace, and this read repeats
                // while sync runs. TryMatchReply steps over whatever queued up
                // since, and a late reply to an earlier read still carries a
                // range the wheel really had. It is not corrected by the next
                // read, though: that one takes the reply this one left queued,
                // so every later read runs one behind until something drains.
                // Good enough for a number on a panel; a read that decides
                // whether a write is safe passes drain.
                if (!TryQueryOn(idx, fn, 0x00, resp, drain)) return -1;
                int deg = WheelRotationRange.ParseDegrees(resp, _lastReplyLength);
                if (deg > 0) _knownRangeDeg = deg;
                return deg;
            }
        }

        /// <summary>Write the wheel's rotation range and read it back. Returns
        /// what the wheel then reports (which may differ from the request: a
        /// direct-drive wheel on an onboard profile can keep that profile's own
        /// range), or -1 when the write was refused or not acknowledged.</summary>
        public int TryWriteRotationRange(int degrees)
        {
            lock (_io)
            {
                if (!HasRotationRange) return -1;
                byte idx = _idxRange != 0 ? _idxRange : _idxAperture;
                byte fn  = _idxRange != 0 ? Fn(2) : Fn(6);   // 0x8138 SET / 0x8123 SET_APERTURE
                var resp = new byte[LenVeryLong];
                try
                {
                    DrainReplies(_replyStream);
                    WriteShort(WheelRotationRange.BuildHidppSet(RepShort, idx, fn, degrees));
                    if (!TryMatchReply(_replyStream, idx, fn, resp, maxTimeouts: 2))
                    {
                        _log($"[RANGE] write of {degrees} degrees was not acknowledged");
                        return -1;
                    }
                    // Acknowledged: the wheel took it, even if the read below
                    // fails. Without this a stale value could pass for a change
                    // made on the wheel.
                    _knownRangeDeg = degrees;
                }
                catch (Exception ex) { _log($"[RANGE] write failed: {ex.Message}"); return -1; }
                byte getFn = _idxRange != 0 ? Fn(1) : Fn(5);
                if (!TryQueryOn(idx, getFn, 0x00, resp)) return degrees;   // acknowledged, unread
                int now = WheelRotationRange.ParseDegrees(resp, _lastReplyLength);
                if (now > 0) _knownRangeDeg = now;
                return now > 0 ? now : degrees;
            }
        }

        /// <summary>Learn a range change the wheel announced itself: 0x8138's
        /// broadcast is [rep, FF, idx, 00, hi, lo, ..] with a ZERO function
        /// byte, which is what makes it a notification rather than a reply.</summary>
        private void NoteRangeBroadcast(byte[] frame, int n)
        {
            if (frame == null || n < 6 || _idxRange == 0) return;
            if (frame[1] != DevWired || frame[2] != _idxRange || frame[3] != 0x00) return;
            int deg = WheelRotationRange.ParseDegrees(frame, n);
            if (deg > 0 && deg != _knownRangeDeg)
            {
                _knownRangeDeg = deg;
                // Once per connection: a knob being turned announces every
                // 10 degree step. The plugin logs where it settles.
                if (!_announceLogged)
                {
                    _announceLogged = true;
                    _log($"[RANGE] wheel announces its rotation range changes (first heard: {deg} degrees)");
                }
            }
        }

        // ---- Discovery + feature resolution ---------------------------------

        /// <summary>Find the wheel, group its HID++ sibling collections by
        /// report size, open them, and resolve the page 0x807A feature index.
        /// Idempotent; returns true once a channel is live.</summary>
        public bool OpenAndResolve()
        {
            lock (_io)
            {
                if (_ready) return true;
                DropStaleConnectionLocked();

                var groups = new Dictionary<string, List<HidDevice>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var list = DeviceList.Local;
                    foreach (var (pid, model) in WheelDiscovery.SupportedPids)
                    {
                        // On the G923 Xbox the Trueforce interface is mi_01 (it is
                        // mi_02 on the G PRO). Opening it here would collide with our
                        // ep3 Trueforce stream, so skip it for those PIDs; the HID++
                        // rev-light collections live on mi_00 (col02 = command,
                        // col03 = reply).
                        bool xboxG923Pid = pid == 0xC26D || pid == 0xC26E;
                        foreach (var dev in list.GetHidDevices(WheelDiscovery.LogitechVid, pid))
                        {
                            string path = dev.DevicePath ?? string.Empty;
                            if (path.IndexOf("mi_02", StringComparison.OrdinalIgnoreCase) >= 0)
                                continue;   // Trueforce audio interface, never HID++
                            // A G PRO in G923 compatibility mode wears this PID
                            // but keeps the G PRO layout, where mi_01 IS the
                            // HID++ interface (owner, 2026-08-29: skipping it
                            // left only the input-only joystick collection and
                            // no lights). The product string tells them apart.
                            bool skipMi01 = xboxG923Pid
                                && !WheelDiscovery.IsGProInG923Mode(pid, SafeProductName(dev));
                            if (skipMi01 && path.IndexOf("mi_01", StringComparison.OrdinalIgnoreCase) >= 0)
                                continue;   // G923 Xbox Trueforce interface
                            string stem = GroupStem(path);
                            if (!groups.TryGetValue(stem, out var g))
                                groups[stem] = g = new List<HidDevice>();
                            g.Add(dev);
                            _log($"[RPM-LED] candidate: {model} maxOut={SafeOutLen(dev)} path={path}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _log($"[RPM-LED] enumeration failed: {ex.Message}");
                    return false;
                }

                if (groups.Count == 0)
                {
                    _log("[RPM-LED] no non-Trueforce HID interfaces found for the wheel.");
                    return false;
                }

                // One HID++ probe on the wire at a time (see HidppProbeGate):
                // racing the OLED probe at startup cost whichever lost.
                lock (WheelDiscovery.HidppProbeGate)
                {
                    foreach (var kv in groups)
                        if (TryGroup(kv.Key, kv.Value)) return true;
                }

                _log("[RPM-LED] probed all interface groups; none answered HID++ getFeature.");
                return false;
            }
        }

        /// <summary>What is left of a connection that died under us: a write
        /// failed because the wheel was switched off or unplugged, which marks
        /// the channel not ready but kept its handles to a device that is gone,
        /// the sender thread, and the armed flag. Opening on top of that leaked
        /// the old handles, and a still-armed channel never armed the new
        /// connection. Dropped here so the next open starts clean and the
        /// first level write arms afresh. Writes nothing. Caller holds _io and
        /// has checked the channel is not ready.</summary>
        private void DropStaleConnectionLocked()
        {
            if (_short == null && _long == null && _veryLong == null && _hbThread == null && !_armed) return;
            _hbStop = true;
            _hbThread = null;      // the old sender sees it is no longer THE sender and ends
            _armed = false;
            _sentLevel = -1;
            // The wheel came back with nothing of ours lit. Left at the level
            // it was driving when the wheel went, a slot write on the new
            // connection (giving a lent slot back, at exit too) lit that many
            // LEDs and left them lit, since nothing armed is there to send the
            // 0 afterwards. The controller sends a real level once it drives
            // the bar again.
            _level = 0;
            _levelUrgent = false;
            foreach (var s in new[] { _short, _long, _veryLong })
            {
                if (s == null) continue;
                try { s.Dispose(); } catch { }
            }
            ClearStreams();
        }

        /// <summary>Whether a supported wheel is on the bus at all, asked
        /// without opening anything or logging. For retrying after the wheel
        /// went away: a full open logs every candidate it finds, which every
        /// few seconds while the wheel is off would fill the log.</summary>
        public static bool WheelOnBus()
        {
            try
            {
                var list = DeviceList.Local;
                foreach (var (pid, _) in WheelDiscovery.SupportedPids)
                    foreach (var unused in list.GetHidDevices(WheelDiscovery.LogitechVid, pid))
                        return true;
            }
            catch { }
            return false;
        }

        // Strip the per-report collection suffix so the SHORT/LONG/VERY_LONG
        // siblings of one interface share a key.
        private static string GroupStem(string path)
        {
            int i = path.IndexOf("&col", StringComparison.OrdinalIgnoreCase);
            return i > 0 ? path.Substring(0, i) : path;
        }

        private bool TryGroup(string stem, List<HidDevice> collections)
        {
            var opened = new List<HidStream>();
            try
            {
                HidStream shortS = null, longS = null, veryS = null;
                foreach (var dev in collections)
                {
                    int outLen = SafeOutLen(dev);
                    if (outLen != LenShort && outLen != LenLong && outLen != LenVeryLong)
                        continue;

                    HidStream s;
                    try { s = dev.Open(new OpenConfiguration()); }
                    catch (Exception ex)
                    {
                        _log($"[RPM-LED] open refused ({ex.Message}): {dev.DevicePath}");
                        continue;
                    }
                    s.ReadTimeout = 250;
                    s.WriteTimeout = 250;
                    opened.Add(s);

                    if (outLen == LenShort && shortS == null) { shortS = s; _devName = dev.GetFriendlyName(); }
                    else if (outLen == LenLong && longS == null) { longS = s; if (_devName == null) _devName = dev.GetFriendlyName(); }
                    else if (outLen == LenVeryLong && veryS == null) veryS = s;
                }

                // The G923 Xbox exposes no 7-byte SHORT collection: its SHORT-form
                // HID++ commands ride the 20-byte LONG collection instead. The G PRO
                // has a real SHORT collection. Require at least one writable command
                // collection of either kind.
                if (shortS == null && longS == null)
                {
                    _log($"[RPM-LED] group has no SHORT or LONG command collection: {stem}");
                    DisposeAll(opened); return false;
                }
                if (longS == null && veryS == null)
                {
                    _log($"[RPM-LED] group has no LONG/VERY_LONG reply collection: {stem}");
                    DisposeAll(opened); return false;
                }

                _short = shortS; _long = longS; _veryLong = veryS;
                if (shortS != null) { _cmdShort = shortS; _cmdShortLen = LenShort; _cmdShortRepId = RepShort; }
                else                { _cmdShort = longS;  _cmdShortLen = LenLong;  _cmdShortRepId = RepLong;  }

                if (_settingsOnly)
                {
                    // Nothing below is ours: no rev-light index, no strip
                    // length, no panel wake. Just the settings feature.
                    // getFeature replies set _replyStream as a side effect.
                    if (!ResolveSettingsFeatures(stem)) { DisposeAll(opened); ClearStreams(); return false; }
                    _ready = true;
                    foreach (var s in opened)
                        if (s != _short && s != _long && s != _veryLong)
                            try { s.Dispose(); } catch { }
                    return true;
                }

                byte idx = TryGetFeature(PageRevLights);
                if (idx == 0)
                {
                    _log($"[RPM-LED] no HID++ reply for 0x807A in group {stem}");
                    DisposeAll(opened); ClearStreams(); return false;
                }

                _idxRev = idx;

                // fn0 (GET_INFO) param 1 is the strip length: 10 on the
                // G PRO/RS50, 5 on a G923 (mescon, 2026-08-11). The fn6 level
                // is a fraction of it, so a G923 sent our old hardcoded
                // 0x0a/0..10 was out of range above level 5. Read it once
                // here (probe gate still held, reply stream warm). On any
                // failure keep the 10 default, which is the old behaviour.
                var info = new byte[LenVeryLong];
                if (TryQuery(Fn(0), 0x00, info))
                {
                    int sl = StripLengthFromInfo(info, info.Length);
                    if (sl > 0) _stripLen = sl;
                    else _log($"[RPM-LED] fn0 strip length out of range "
                              + $"({info[5]}); assuming {LedCount}");
                }
                else _log($"[RPM-LED] fn0 gave no reply; assuming a {LedCount}-step strip");

                // Seed the known selection (fn2 = GET_STATE) so the settings
                // picker can show where the wheel actually is from the first
                // open, not only after an arm has read it.
                int openEffect = -1;
                if (TryQuery(Fn(2), 0x00, info)) openEffect = info[4];
                _effectAtOpen = openEffect;
                if (openEffect > 0) _knownSelection = openEffect;

                // The color slot and brightness pages too, here, while the
                // connection is new and nothing is queued on it. They used to
                // be looked up at first use, which after a reconnect was in the
                // middle of a drive with the bar running: the lookup failed, and
                // every pattern that needs a slot write was refused while the
                // rev bar carried on (owner's G PRO, 2026-12-08; an RS50 tester,
                // 2026-12-10). Only on a ten-step strip: nothing writes a slot on
                // any other, and a wheel without the pages is not asked twice
                // more at every open. A miss here leaves the lookup at first use
                // as the fallback.
                //
                // Brightness only once the slot page has answered. A lookup's
                // answer does not say which page it is for, so after one that
                // went unanswered, a second sent straight behind it could take
                // the first one's late answer for its own, and brightness would
                // then be written to the color slots' page.
                if (_stripLen == LedCount)
                {
                    _idxSlot = TryGetFeature(PageSlotConfig);
                    if (_idxSlot != 0) _idxBrightness = TryGetFeature(PageBrightness);
                }

                // A brightness a masked write could not confirm back before the
                // connection went (DARKWRITETEST only) is put back now the wheel
                // answers again: the wheel keeps it, and the plugin writes
                // brightness nowhere else.
                if (_brightnessOwed >= 0) RestoreOwedBrightnessLocked();

                // Wake a dark panel HERE, at attach, rather than on the first
                // rev level. A wheel whose fn2 answers 0 is displaying nothing
                // and refuses every fn6 level with HID++ error 5, so the fn3
                // that starts it is load-bearing (mescon, 2026-08-11). Yet
                // mescon's two live G HUB captures (2026-08-14) contain no
                // fn3 in any session, and an arm sequence fired mid-session
                // killed the wheel's input path. Both hold if the effect
                // selection is persistent firmware state that G HUB's wheels
                // already had set, which is our reading of it. So the one fn3
                // we may still need goes out at attach, before a session
                // exists and before there is any force on the wheel to cut.
                var openPlan = PlanArmEffect(openEffect, _pendingSelect);
                if (openPlan.SendFn3)
                {
                    if (openPlan.WheelOwnEffect > 0)
                        ApplyEffectSwitch(openPlan.Fn3Param, 0);
                    else
                        WriteShort(new byte[] { RepShort, DevWired, _idxRev,
                                                Fn(3), openPlan.Fn3Param, 0x00, 0x00 });
                    _wokeDarkPanel = openEffect <= 0;
                    _knownSelection = openPlan.Fn3Param;
                    _pendingSelect = 0;
                    if (openEffect < 0)
                        _log("[RPM-LED] fn2 state unreadable at open; sent SET_EFFECT "
                             + $"{openPlan.Fn3Param} unconditionally (legacy behaviour)");
                    else if (openEffect == 0)
                        _log($"[RPM-LED] wheel displaying nothing; sent SET_EFFECT "
                             + $"{openPlan.Fn3Param} at open so level writes are accepted");
                    else
                        _log($"[RPM-LED] applying staged pattern pick at open: effect {openPlan.Fn3Param}");
                }
                else _log($"[RPM-LED] wheel displaying effect {openEffect}; selection left alone");

                _ready = true;
                // Dispose any opened-but-not-kept duplicate streams (a non-standard
                // topology exposing two collections of the same report size opens a
                // second stream assigned to no slot). The failure paths DisposeAll;
                // the success path must dispose the orphans or they leak till exit.
                foreach (var s in opened)
                    if (s != _short && s != _long && s != _veryLong)
                        try { s.Dispose(); } catch { }
                _log($"[RPM-LED] resolved {ResolvedInfo}  (short/long/vlong = "
                     + $"{_short != null}/{_long != null}/{_veryLong != null})");
                Interlocked.Increment(ref _openCount);
                _selReadOk = false; _selReadFails = 0; _selReadPauseUntilMs = 0;
                return true;
            }
            catch (Exception ex)
            {
                _log($"[RPM-LED] group probe error ({stem}): {ex.Message}");
                DisposeAll(opened); ClearStreams(); return false;
            }
        }

        private void ClearStreams()
        {
            StopRangeListenerLocked();
            _announceLogged = false;
            _short = _long = _veryLong = _cmdShort = _replyStream = null;
            _stripLen = LedCount;
            _wokeDarkPanel = false;
            _ready = false;
            _writeTimeouts = 0;
            // Feature indices are per-connection. _idxRev is re-resolved on every
            // open, but these short-circuit on a cached non-zero value, so a
            // reconnect (or a different base) would otherwise send a persistent
            // 32-byte slot write to whatever feature now sits at the old index.
            _idxSlot = 0;
            _idxBrightness = 0;
            _idxRange = 0;
            _idxAperture = 0;
            _knownRangeDeg = 0;
        }

        private static void DisposeAll(List<HidStream> streams)
        {
            foreach (var s in streams) { try { s.Dispose(); } catch { } }
        }

        private static string SafeProductName(HidDevice d)
        {
            try { return d.GetProductName() ?? string.Empty; }
            catch { return string.Empty; }
        }

        private static int SafeOutLen(HidDevice d)
        {
            try { return d.GetMaxOutputReportLength(); } catch { return -1; }
        }

        /// <summary>HID++ root getFeature(pageId). Writes the SHORT request and
        /// reads the reply off whichever collection carries it. Returns the
        /// resolved feature index, or 0 if no usable reply.</summary>
        private byte TryGetFeature(ushort pageId)
        {
            var req = new byte[LenShort];
            req[0] = _cmdShortRepId; req[1] = DevWired; req[2] = RootIndex; req[3] = RootGetFn;
            req[4] = (byte)(pageId >> 8); req[5] = (byte)(pageId & 0xFF); req[6] = 0x00;

            // Once one lookup has been answered, the collection replies land
            // on is known, and nothing reads it between our exchanges: the
            // level pair's answers (at least one pair a second while the bar
            // runs), the screen's and the wheel's announcements pile up on it.
            // Empty it first, so the answer to THIS request is not behind them.
            // A lookup made after the bar had been running used to give up four
            // stale frames in and report the color slots absent (owner's
            // G PRO, 2026-12-08: "slot write: 0x807B not present" after the
            // light connection had reopened by itself).
            var known = _replyStream;
            if (known != null) DrainReplies(known);

            try { _cmdShort.Write(PadShort(req)); }
            catch (Exception ex) { _log($"[RPM-LED] getFeature write failed: {ex.Message}"); return 0; }

            // The known reply collection, and only that one: every later
            // reply is read from it, so an answer that is not there is not
            // anywhere, and trying the others would only wait out their
            // timeouts with the connection's lock held.
            if (known != null)
            {
                byte idx = ReadFeatureReply(known, pageId);
                return idx == 0xFF ? (byte)0 : idx;
            }

            // The first lookup of a connection. Replies land on the largest
            // collection (the 64-byte VERY_LONG / col03 on the G923 Xbox); read
            // it first when there is no dedicated SHORT collection so we don't
            // burn read timeouts on the command one.
            var replyOrder = _short != null
                ? new[] { _long, _veryLong, _short }
                : new[] { _veryLong, _long };
            foreach (var s in replyOrder)
            {
                byte idx = ReadFeatureReply(s, pageId);
                if (idx == 0xFF) return 0;
                if (idx != 0) return idx;
            }
            return 0;
        }

        /// <summary>The longest one collection is read for a lookup's answer.
        /// Two read timeouts (250 ms each) end it sooner on a collection that
        /// carries nothing.</summary>
        private const int FeatureReplyDeadlineMs = 600;

        private byte ReadFeatureReply(HidStream s, ushort pageId)
        {
            if (s == null) return 0;
            bool timedOut = false;
            // A deadline, not a count of frames. Every open handle on the
            // collection gets a copy of every input report, so frames that are
            // not our answer used to use up the four tries this had, and a
            // feature the wheel does have read as absent.
            long deadline = NowMs() + FeatureReplyDeadlineMs;
            while (NowMs() < deadline)
            {
                byte[] resp = new byte[LenVeryLong];
                int n;
                try { n = s.Read(resp, 0, resp.Length); }
                catch (TimeoutException)
                {
                    // A single late reply (another HID++ talker such as G HUB
                    // mid-transaction) must not read as "feature absent".
                    if (timedOut) return 0;
                    timedOut = true; continue;
                }
                catch (Exception ex) { _log($"[RPM-LED] getFeature read failed: {ex.Message}"); return 0; }
                if (n < 5) continue;
                if (resp[1] != DevWired) continue;
                // HID++ error: 0xFF in the feature slot, our request echoed after.
                if (resp[2] == 0xFF && n >= 7 && resp[4] == RootIndex && resp[5] == RootGetFn)
                {
                    _log($"[RPM-LED] HID++ error 0x{resp[6]:X2} for 0x{pageId:X4}");
                    return 0xFF;
                }
                // Match the FULL function byte (sw-id included). A getFeature
                // reply does not echo the page it answers, so this is the only
                // thing tying a reply to OUR request: without it, the OLED
                // probe's reply on this shared pipe latched the display's
                // feature index as revFeat (seen 2026-08-08).
                if (resp[2] != RootIndex || resp[3] != RootGetFn) continue;
                byte idx = resp[4];
                if (idx != 0 && idx < 0x80)
                {
                    _replyStream = s;   // feature replies land here too
                    return idx;
                }
                // Our own request, answered with index 0: this wheel does not
                // have the page. That is the answer; reading on would only wait
                // out the timeouts (a second and a half per absent page).
                if (idx == 0) return 0xFF;
            }
            return 0;
        }

        // ---- Feature-level replies ------------------------------------------

        /// <summary>What one frame off the reply stream is, relative to a
        /// feature-level request we just made.</summary>
        internal enum FnReply
        {
            Skip,   // someone else's traffic (broadcast, another sw-id, root)
            Match,  // the reply to OUR request (device + feature + full fn byte)
            Error,  // HID++ error frame echoing our feature index
        }

        /// <summary>Classify a frame against a feature-level request. Matching
        /// needs the FULL function byte (sw-id included): replies carry no
        /// page, broadcasts carry sw-id 0, and the OLED channel's traffic on
        /// this same pipe carries sw-id 0x0A. The error shape is the one both
        /// channels have field-validated: 0xFF in the feature slot, our
        /// request echoed at [4..5], the code at [6] (5 = LogitechInternal =
        /// "no active effect, level refused"; 7 = INVALID_FUNCTION_ID).</summary>
        internal static FnReply ClassifyFnReply(byte[] resp, int n, byte featIdx, byte fnByte)
        {
            if (resp == null || n < 7) return FnReply.Skip;
            if (resp[1] != DevWired) return FnReply.Skip;
            if (resp[2] == 0xFF && resp[4] == featIdx) return FnReply.Error;
            if (resp[2] == featIdx && resp[3] == fnByte) return FnReply.Match;
            return FnReply.Skip;
        }

        /// <summary>fn0 (GET_INFO) reply params are [version, strip length,
        /// length again, ..]; params start at byte 4. Returns the strip
        /// length, or -1 when the frame is short or the value is not
        /// plausible (observed lengths: 10 = G PRO/RS50, 5 = G923).</summary>
        internal static int StripLengthFromInfo(byte[] resp, int n)
        {
            if (resp == null || n < 6) return -1;
            int len = resp[5];
            return (len >= 1 && len <= 20) ? len : -1;
        }

        /// <summary>What the arm burst does about the effect selection, given
        /// fn2's answer and any pending pick.</summary>
        internal struct ArmEffectPlan
        {
            public bool SendFn3;
            public byte Fn3Param;
            public int  WheelOwnEffect;   // fn2's answer, normalized (0 = none/unreadable)
        }

        /// <summary>Decide the arm burst's effect handling. Pure so the matrix
        /// is testable. currentEffect: fn2's answer, -1 = unreadable.
        /// pendingSelect: a pick waiting to land, 0 = none. Rules:
        ///  - pending pick not already active: select it (this also starts
        ///    a display showing nothing, since 0 != pick);
        ///  - no pick, wheel displaying nothing or unreadable: the captured
        ///    legacy fn3 param 0x02, without which a non-displaying wheel
        ///    refuses every level with HID++ error 5;
        ///  - no pick, wheel displaying: leave the selection alone.</summary>
        internal static ArmEffectPlan PlanArmEffect(int currentEffect, int pendingSelect)
        {
            var plan = new ArmEffectPlan
            { WheelOwnEffect = currentEffect > 0 ? currentEffect : 0 };
            if (pendingSelect > 0 && pendingSelect != currentEffect)
            { plan.SendFn3 = true; plan.Fn3Param = (byte)pendingSelect; }
            else if (currentEffect <= 0)
            { plan.SendFn3 = true; plan.Fn3Param = 0x02; }
            return plan;
        }

        // Drop everything queued on the reply stream (stale broadcasts, the
        // replies to writes we never read) so the next match-read starts
        // clean. Passive: nothing is written.
        private void DrainReplies(HidStream s)
        {
            if (s == null) return;
            int old = s.ReadTimeout;
            try
            {
                s.ReadTimeout = 1;
                var buf = new byte[LenVeryLong];
                for (int i = 0; i < 64; i++)
                {
                    int n;
                    try { n = s.Read(buf, 0, buf.Length); if (n <= 0) break; }
                    catch { break; }
                    // Frames we were going to discard anyway. Reading the wheel's
                    // own change notifications out of them costs nothing and adds
                    // no traffic; see NoteEffectBroadcast.
                    NoteEffectBroadcast(buf, n);
                    NoteRangeBroadcast(buf, n);
                }
            }
            finally { try { s.ReadTimeout = old; } catch { } }
        }

        /// <summary>Learn the wheel's selection from an UNSOLICITED effect-change
        /// notification, which is how a change made on the base's own menu reaches
        /// us. Without this our idea of the selection only ever reflects what WE
        /// last wrote, so a user turning the knob themselves is invisible.
        ///
        /// Deliberately read-only and free: these frames already arrive on the
        /// input endpoint and were being thrown away. Polling the wheel instead
        /// would put real traffic on the pipe it shares with the game's force,
        /// which is not worth it for this.
        ///
        /// Strict about what it accepts. A broadcast is our feature index with a
        /// ZERO function byte (no function nibble, no software id, which is what
        /// makes it a notification rather than a reply to something we asked), and
        /// an effect in the range the device actually uses. Anything else is left
        /// alone, because guessing here would move our idea of the selection to a
        /// slot the user is not on.</summary>
        private void NoteEffectBroadcast(byte[] frame, int n)
        {
            if (frame == null || n < 5) return;
            if (_idxRev == 0 || frame[2] != _idxRev) return;
            if (frame[3] != 0x00) return;               // a reply, not a notification
            int effect = frame[4];
            if (effect < 1 || effect > 9) return;
            if (_knownSelection == effect) return;

            _knownSelection = effect;
            _log($"[RPM-LED] wheel reports its selection changed to effect {effect}");
        }

        // Every observed reply arrives in ~3 ms (mescon measured a ~2.5 ms
        // median ack). Arm-time reads can run on SimHub's telemetry thread,
        // so they get a bound sized to the protocol, not the probe's 250 ms.
        private const int ReplyReadMs = 80;

        /// <summary>Drain, write one SHORT-form feature request, and read its
        /// reply into <paramref name="respOut"/>. False on write failure, no
        /// usable reply, or an error frame echoing this request.</summary>
        private bool TryQuery(byte fnByte, byte param0, byte[] respOut)
            => TryQueryOn(_idxRev, fnByte, param0, respOut);

        /// <summary>The same with the drain optional. The drain ends on a read
        /// that times out, and SimHub writes every caught exception to its log
        /// as an error with a stack, so a caller that asks many times over
        /// (event lighting, the bench tests) goes without: the reply matcher
        /// already skips frames that are not the answer to this request.</summary>
        private bool TryQuery(byte fnByte, byte param0, byte[] respOut, bool drain)
            => TryQueryOn(_idxRev, fnByte, param0, respOut, drain);

        /// <summary>The pause a quiet write takes where a drain used to be.</summary>
        private const int QuietGapMs = 1;

        /// <summary>Same, against an arbitrary resolved feature index. Split out
        /// so a second feature page can be questioned without the rev-light
        /// index being assumed.</summary>
        private bool TryQueryOn(byte featureIdx, byte fnByte, byte param0, byte[] respOut)
            => TryQueryOn(featureIdx, fnByte, param0, respOut, drain: true);

        /// <param name="maxTimeouts">How many reply windows (ReplyReadMs each)
        /// to wait for the answer. Two is the rule; one for a step whose answer
        /// is not needed and which runs while the redline flash waits on it.</param>
        private bool TryQueryOn(byte featureIdx, byte fnByte, byte param0, byte[] respOut, bool drain,
                                int maxTimeouts = 2)
        {
            var s = _replyStream;
            if (s == null || featureIdx == 0) return false;
            if (drain) DrainReplies(s);
            try { WriteShort(new byte[] { RepShort, DevWired, featureIdx, fnByte, param0, 0x00, 0x00 }); }
            catch (Exception ex)
            {
                _log($"[RPM-LED] query write failed: {ex.Message}");
                NoteWriteFailureLocked(ex);
                return false;
            }
            return TryMatchReply(s, featureIdx, fnByte, respOut, maxTimeouts);
        }

        /// <summary>Write timeouts in a row. See NoteWriteFailureLocked.</summary>
        private int _writeTimeouts;
        private const int WriteTimeoutsBeforeLost = 3;

        /// <summary>A write to the wheel threw. Tells a wheel that has gone
        /// (switched off, unplugged: the handle is dead and every write fails
        /// at once) from one that was busy for a moment (a timeout), and gives
        /// the connection up only for the first, so the controller opens a new
        /// one. Three timeouts in a row count as gone too.
        ///
        /// Two things used to go wrong here. Only the level writer noticed a
        /// dead handle, so with the bar not being driven (a menu, a pause) a
        /// pattern pick failed against it time after time and nothing
        /// reconnected. And the level writer gave the connection up for any
        /// exception, one 250 ms timeout on a wheel that was still there
        /// included, which tears down and reopens a working connection in the
        /// middle of a drive.
        ///
        /// Not for the settings-only channel, which has its own rules for a
        /// wheel that stops answering. True when the connection was given up.
        /// Caller holds _io.</summary>
        private bool NoteWriteFailureLocked(Exception ex)
        {
            if (_settingsOnly) return false;
            if (ex is TimeoutException && ++_writeTimeouts < WriteTimeoutsBeforeLost) return false;
            _writeTimeouts = 0;
            _ready = false;
            return true;
        }

        /// <summary>Number of custom LIGHTSYNC slots. Effects 5..9 ARE these
        /// slots (5 = CUSTOM 1), which is how a slot is selected.</summary>
        public const int CustomSlotCount = 5;

        /// <summary>One stored LIGHTSYNC slot: which way it fills and what color
        /// each LED is.
        ///
        /// <see cref="Rgb"/> is 30 bytes in PHYSICAL LED order, LED 1 first. The
        /// wire carries it reversed (LED 10 first); that is handled inside the
        /// channel so nothing above it has to remember.</summary>
        public sealed class WheelLedSlot
        {
            public byte Slot;

            /// <summary>Device direction value, 1..4: 1 inside-out, 2 outside-in,
            /// 3 left-to-right, 4 right-to-left. The firmware rejects anything
            /// else, so callers must map their own enum onto these.</summary>
            public byte DirectionWire;

            /// <summary>3 bytes per LED, LED 1 first.</summary>
            public byte[] Rgb;

            public WheelLedSlot Clone() => new WheelLedSlot
            {
                Slot = Slot,
                DirectionWire = DirectionWire,
                Rgb = Rgb == null ? null : (byte[])Rgb.Clone(),
            };
        }

        /// <summary>Resolve the per-slot RGB config page, or 0 if this wheel does
        /// not implement it. Cached after the first successful resolve: feature
        /// indices are fixed for the life of a connection.</summary>
        private byte SlotFeatureIndex()
        {
            if (_idxSlot != 0) return _idxSlot;
            _idxSlot = TryGetFeature(PageSlotConfig);
            return _idxSlot;
        }
        private byte _idxSlot;

        /// <summary>Read a stored slot's direction and colors.
        ///
        /// Colors come back in PHYSICAL LED order (LED 1 first). The wire order
        /// is reversed (LED 10 first), and that reversal is handled here so no
        /// caller has to think about it.</summary>
        /// <param name="quiet">Skip the drain before the request, which costs a
        /// logged exception every time (see TryQuery). For callers that read
        /// often.</param>
        /// <param name="replyWindows">How many reply windows (ReplyReadMs each)
        /// to wait for the answer. One for the read event lighting makes at the
        /// start of a redline, where the flash waits behind it and a miss is
        /// tried again in a moment anyway.</param>
        public bool TryReadSlot(int slot, out WheelLedSlot config, bool quiet = false, int replyWindows = 2)
        {
            config = null;
            if (slot < 0 || slot >= CustomSlotCount) return false;

            lock (_io)
            {
                if (!IsReady) return false;
                if (_stripLen != LedCount) return false;   // see TryWriteSlot
                byte idx = SlotFeatureIndex();
                if (idx == 0) return false;

                var resp = new byte[LenVeryLong];
                _lastReplyLength = 0;
                if (!TryQueryOn(idx, (byte)(0x10 | SwId), (byte)slot, resp, drain: !quiet,
                                maxTimeouts: replyWindows < 1 ? 1 : replyWindows)) return false;
                if (resp[4] != slot) { _log($"[RPM-LED] slot {slot} read: echo mismatch"); return false; }

                // REFUSE a reply too short to hold all thirty color bytes.
                //
                // The reply buffer is 64 zeroed bytes, so a shorter frame (this
                // page's wiring is not byte-verified on every wheel, and replies
                // can land on the 20-byte LONG collection) leaves a tail of zeros
                // that looks exactly like black LEDs. Accepting that would save a
                // half-black pattern as the user's ORIGINAL, and the restore would
                // later paint their slot black. Refusing is safe: the caller
                // declines to write a slot it could not read.
                const int needed = 6 + LedCount * 3;
                if (_lastReplyLength < needed)
                {
                    _log($"[RPM-LED] slot {slot + 1} read: reply was {_lastReplyLength} bytes, "
                         + $"needs {needed}; refusing rather than reading zeros as black LEDs");
                    return false;
                }

                var rgb = new byte[LedCount * 3];
                for (int i = 0; i < LedCount; i++)
                {
                    int src = 6 + (LedCount - 1 - i) * 3;   // 4 = slot, 5 = direction, then colors
                    if (src + 2 >= resp.Length) return false;
                    rgb[i * 3 + 0] = resp[src + 0];
                    rgb[i * 3 + 1] = resp[src + 1];
                    rgb[i * 3 + 2] = resp[src + 2];
                }
                config = new WheelLedSlot { Slot = (byte)slot, DirectionWire = resp[5], Rgb = rgb };
                return true;
            }
        }

        /// <summary>Write a slot's direction and colors, then select and repaint
        /// it. Colors are given in PHYSICAL LED order and reversed onto the wire
        /// here.
        ///
        /// THIS PERSISTS ON THE WHEEL. A slot is a saved preset, so this
        /// overwrites whatever the user had stored there until something writes it
        /// back. Callers must have taken a backup first.
        ///
        /// The sequence follows mescon's driver, which drives this page on both an
        /// RS50 and a G PRO: select the slot's effect on 0x807A, a pre-config
        /// level, the color upload on 0x807B, a commit level, then enable. The
        /// level is deliberately the CURRENT rev level rather than a full bar:
        /// committing at full length flashes every LED (observed on this wheel
        /// 2026-08-12), and our own testing showed fn7 promotes the staged effect
        /// at any level. It is floored at 1 because a level of 0 blanks the strip
        /// before the colors land, which is the bug that made mescon's uploads
        /// look like they had done nothing.</summary>
        /// <param name="displayLevel">How many steps to light once the colors
        /// land. -1 (the default) keeps the current rev level, which is what
        /// automatic use wants. Pass the strip length to show the whole pattern,
        /// which is what a human verifying a write wants.</param>
        /// <param name="quiet">Leave the one line a successful write logs out
        /// of the log, and skip the drains before each step (each costs a
        /// logged exception; see TryQuery). For event lighting, which writes
        /// on every redline and would otherwise fill the log. Failures are
        /// always logged.</param>
        /// <param name="dark">How to write when the strip is meant to be dark
        /// (the level asked for is 0). Null: <see cref="DarkSlotWrite.Floor"/>.
        /// Event lighting passes <see cref="DarkWriteDefault"/> for its writes
        /// around the redline flash.</param>
        public bool TryWriteSlot(WheelLedSlot config, int displayLevel = -1, bool quiet = false,
                                 DarkSlotWrite? dark = null)
        {
            if (config == null || config.Rgb == null || config.Rgb.Length < LedCount * 3) return false;
            if (config.Slot >= CustomSlotCount) return false;
            byte dir = config.DirectionWire;
            if (dir < 1 || dir > 4) dir = 3;    // firmware rejects anything else

            lock (_io)
            {
                if (!IsReady) return false;
                // The payload is a fixed ten-LED, thirty-byte block. A strip that
                // is not ten steps (a G923 addresses five) would be sent a
                // wrong-sized persistent write, so refuse rather than guess.
                if (_stripLen != LedCount)
                {
                    _log($"[RPM-LED] slot write: this wheel has a {_stripLen}-step strip, "
                         + $"not {LedCount}; refusing rather than writing a wrong-sized payload");
                    return false;
                }
                if (_veryLong == null)
                {
                    // The color upload needs the 64-byte collection. Finding out
                    // AFTER the effect switch has gone out would leave the wheel
                    // on the target slot showing its old colors.
                    _log("[RPM-LED] slot write: no 64-byte collection on this wheel");
                    return false;
                }
                byte idx = SlotFeatureIndex();
                if (idx == 0) { _log("[RPM-LED] slot write: 0x807B not present"); return false; }

                var resp = new byte[LenVeryLong];
                // The brightness to put back, when a write on a dark strip hid
                // its floor step by taking the brightness to 0. -1 = not masked.
                int maskedFrom = -1;
                try
                {
                    // A quiet write is event lighting's, made while the redline
                    // flash is running, and the level writes wait behind every
                    // reply this waits for. So one reply window a step instead
                    // of two: the select's and the refresh's answers are not
                    // needed, and the upload's is checked by reading the slot
                    // back when it does not come. A missed answer used to hold
                    // the flash for 160 ms a step.
                    int waits = quiet ? 1 : 2;

                    // A strip meant to be dark (a redline flash in its dark state,
                    // colors put back after an upshift) shows the floor step of
                    // step 2 as one LED lit for as long as the write takes. How
                    // that is handled is DarkSlotWrite's question.
                    int wanted = displayLevel >= 0 ? displayLevel : _level;
                    // Level 0 is proven only where the strip lights again within
                    // a blink, which is the redline flash, and event lighting
                    // asks for it there by name. Every other write (a pick, car
                    // colors, the exit restore, a pit limiter or flag ending on
                    // a dark bar) can leave the strip dark, the case the step 2
                    // note was written about, so they keep the floor.
                    var darkMode = dark ?? DarkSlotWrite.Floor;
                    bool darkStrip = wanted <= 0;
                    if (darkStrip && darkMode == DarkSlotWrite.BrightnessMask)
                        maskedFrom = MaskBrightnessLocked(waits, quiet);

                    // 1. Select this slot's effect (5 + slot) on the rev page.
                    if (!TryQueryOn(_idxRev, Fn(3), (byte)(0x05 + config.Slot), resp, drain: !quiet, maxTimeouts: waits))
                    {
                        // A quiet write is event lighting's, several a second in
                        // a pit lane, and with a game's force feedback on the same
                        // pipe the wheel answers a switch late now and then (about
                        // 3% of writes, owner's iRacing drive, 2026-12-08). The
                        // switch lands, and the wheel announces it. Counted for
                        // the caller's summary instead of a line each time.
                        if (quiet) Interlocked.Increment(ref _quietSelectUnacked);
                        else _log($"[RPM-LED] slot write: SET_EFFECT {5 + config.Slot} not acknowledged, continuing");
                    }

                    // 2. Pre-config level. Never 0 during the sequence itself: a
                    // level of 0 switches the strip off before the colors land,
                    // so they never appear. The level is put BACK afterwards.
                    // (Except under DarkSlotWrite.LevelZero: when the strip
                    // lights again straight after, the way the redline flash
                    // does, the colors do show. DARKWRITETEST on the owner's
                    // G PRO, 2026-12-20.)
                    int lvl = darkStrip && darkMode == DarkSlotWrite.LevelZero
                        ? 0 : Math.Max(1, Math.Min(_stripLen, wanted));
                    SendFn6(lvl);

                    // 3. The color upload itself: [slot][direction][30 RGB, LED10 first].
                    var pkt = new byte[LenVeryLong];
                    pkt[0] = RepVeryLong; pkt[1] = DevWired; pkt[2] = idx; pkt[3] = (byte)(0x20 | SwId);
                    pkt[4] = config.Slot;
                    pkt[5] = dir;
                    for (int i = 0; i < LedCount; i++)
                    {
                        int src = (LedCount - 1 - i) * 3;
                        pkt[6 + i * 3 + 0] = config.Rgb[src + 0];
                        pkt[6 + i * 3 + 1] = config.Rgb[src + 1];
                        pkt[6 + i * 3 + 2] = config.Rgb[src + 2];
                    }
                    // A drain is also a pause of a millisecond or two before the
                    // upload. The quiet path leaves the drain out; it keeps the
                    // pause, because the sequence was only ever proven on the
                    // wheel with it there.
                    if (quiet) Thread.Sleep(QuietGapMs); else DrainReplies(_replyStream);
                    // Report failure rather than optimism. A caller that treats an
                    // unacknowledged write as success can mark a backup settled
                    // while the wheel still holds our colors, and the next borrow
                    // then captures those as "the original". But no answer in
                    // time is not the same as not written, so the slot is asked
                    // what it holds before the write is called failed.
                    bool landed = UploadSlotLocked(pkt, idx, waits, resp, quiet);

                    // 4. Commit + enable so the strip repaints with the new colors.
                    // Whether or not the upload was confirmed: returning before
                    // this left the strip on the old colors when the upload had
                    // landed and only its answer was late, and left the floor
                    // level of step 2 lit.
                    SendFn6(lvl);
                    if (quiet) Thread.Sleep(QuietGapMs);
                    TryQueryOn(_idxRev, Fn(7), 0x00, resp, drain: !quiet, maxTimeouts: waits);

                    // Step 1 changed which effect the wheel is on, so record it.
                    // Leaving it stale made the settings picker keep naming the
                    // OLD pattern, and worse, SelectPatternNow early-returns true
                    // without writing when the cache already names the effect
                    // asked for, so picking the one it wrongly named did nothing
                    // at all and there was no way back through the UI.
                    _knownSelection = 5 + config.Slot;

                    // 5. Put the level back where it belongs. The floor above is a
                    // requirement of the UPLOAD, not a state to leave behind: a
                    // caller that asked for no particular level (the restore on
                    // exit, an apply while parked) wants the strip as it was,
                    // which is usually dark. Skipping this left exactly one LED
                    // lit after SimHub closed.
                    int settle = Math.Max(0, Math.Min(_stripLen, wanted));
                    if (settle != lvl) SendFn6(settle);

                    if (!landed)
                    {
                        _log("[RPM-LED] slot write: SET_CONFIG was not acknowledged");
                        return false;
                    }
                    if (!quiet) _log($"[RPM-LED] slot {config.Slot + 1} written (direction {dir})");
                    return true;
                }
                catch (Exception ex)
                {
                    _log($"[RPM-LED] slot write failed: {ex.Message}");
                    NoteWriteFailureLocked(ex);
                    return false;
                }
                finally
                {
                    // Whatever happened above, the user's brightness goes back.
                    if (maskedFrom >= 0) RestoreBrightnessLocked(maskedFrom);
                }
            }
        }

        /// <summary>How a slot write handles a strip that is meant to be dark.
        /// The upload sequence lights at least one LED (step 2 of TryWriteSlot),
        /// which on a dark strip shows as one LED ticking on for as long as the
        /// write takes, inside the redline flash's dark state.</summary>
        public enum DarkSlotWrite
        {
            /// <summary>One LED lit for the write, then the level put back. How
            /// it has always been; proven on the wheel. Every write but event
            /// lighting's.</summary>
            Floor = 0,
            /// <summary>The whole write at level 0. No LED lights, and the new
            /// colors show when the strip next lights: DARKWRITETEST on the
            /// owner's G PRO, 2026-12-20, 6 writes each confirmed and read back
            /// right, no tick, each flash in the new color, same 12 ms as
            /// Floor. Event lighting's default. The note on step 2 says level 0
            /// kept uploads from showing, from a time the strip stayed dark
            /// afterwards, so the other writes keep Floor.</summary>
            LevelZero = 1,
            /// <summary>The floor step as usual, with the wheel's brightness
            /// taken to 0 around the write and put back after. The brightness is
            /// the user's own setting and the wheel keeps it, so this is for the
            /// bench test only: a brightness that failed to go back would leave
            /// the rev lights dark until set again.</summary>
            BrightnessMask = 2,
        }

        /// <summary>What event lighting's slot writes around the redline flash
        /// do on a dark strip: LevelZero, or Floor for the rest of the run
        /// through the DARKWRITE dev code. Nothing else uses it. The brightness mask is
        /// never a default. Static, so a plugin re-init (a game change) keeps
        /// the choice; a SimHub restart goes back to LevelZero.</summary>
        public static DarkSlotWrite DarkWriteDefault
        {
            get => (DarkSlotWrite)Volatile.Read(ref _darkWriteDefault);
            set => Volatile.Write(ref _darkWriteDefault,
                                  value == DarkSlotWrite.BrightnessMask ? (int)DarkSlotWrite.Floor : (int)value);
        }
        private static int _darkWriteDefault = (int)DarkSlotWrite.LevelZero;

        /// <summary>Take the wheel's brightness to 0 for a write, having read
        /// what it was first. Returns the value to put back, or -1 when nothing
        /// was changed: no brightness feature, it could not be read (never set
        /// a value we could not put back), or it is 0 already. Caller holds _io
        /// and puts the value back with RestoreBrightnessLocked whatever happens.</summary>
        private int MaskBrightnessLocked(int waits, bool quiet)
        {
            if (_idxBrightness == 0) return -1;
            var resp = new byte[LenVeryLong];
            if (!TryQueryOn(_idxBrightness, (byte)(0x10 | SwId), 0x00, resp, drain: !quiet, maxTimeouts: waits))
                return -1;
            int current = (resp[4] << 8) | resp[5];
            if (current <= 0) return -1;
            // From here on the value is owed back, answered or not: an
            // unanswered write may still have landed. Returned even when the
            // write threw (a timeout can still have put it on the wire), so
            // the caller's finally always puts it back.
            _brightnessOwed = current;
            Interlocked.Increment(ref _brightnessMasks);
            try { WriteBrightnessRawLocked(0, waits); }
            catch (Exception ex)
            {
                _log($"[RPM-LED] brightness write failed: {ex.Message}");
                NoteWriteFailureLocked(ex);
            }
            return current;
        }

        /// <summary>Put the brightness back after MaskBrightnessLocked. Tried
        /// three times, then read back; a value that still cannot be confirmed
        /// stays owed (<see cref="BrightnessOwed"/>) and is logged, for
        /// RestoreOwedBrightness. Caller holds _io.</summary>
        private void RestoreBrightnessLocked(int value)
        {
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    if (WriteBrightnessRawLocked(value, 2)) { _brightnessOwed = -1; return; }
                }
                catch (Exception ex) { _log($"[RPM-LED] brightness put-back failed: {ex.Message}"); }
            }
            try
            {
                var resp = new byte[LenVeryLong];
                if (TryQueryOn(_idxBrightness, (byte)(0x10 | SwId), 0x00, resp, drain: true)
                    && ((resp[4] << 8) | resp[5]) == value)
                {
                    _brightnessOwed = -1;
                    return;
                }
            }
            catch { }
            _log($"[RPM-LED] the wheel's brightness could not be confirmed back at {value}; "
                 + "it stays owed and is tried again");
        }

        /// <summary>One brightness write of a raw device value, with its answer
        /// awaited. Caller holds _io.</summary>
        private bool WriteBrightnessRawLocked(int value, int waits)
        {
            var pkt = new byte[LenLong];
            pkt[0] = RepLong; pkt[1] = DevWired; pkt[2] = _idxBrightness; pkt[3] = (byte)(0x20 | SwId);
            pkt[4] = (byte)((value >> 8) & 0xFF);
            pkt[5] = (byte)(value & 0xFF);
            WriteLong(pkt);
            var resp = new byte[LenVeryLong];
            return TryMatchReply(_replyStream, _idxBrightness, (byte)(0x20 | SwId), resp, maxTimeouts: waits);
        }

        /// <summary>A brightness taken to 0 for a write and not yet confirmed
        /// back: the raw value owed, or -1.</summary>
        public int BrightnessOwed => Volatile.Read(ref _brightnessOwed);
        private int _brightnessOwed = -1;

        /// <summary>Writes made with the brightness taken to 0 around them.</summary>
        public long BrightnessMasks => Interlocked.Read(ref _brightnessMasks);
        private long _brightnessMasks;

        /// <summary>Put back a brightness still owed from a masked write. True
        /// when nothing is owed afterwards.</summary>
        public bool RestoreOwedBrightness()
        {
            lock (_io)
            {
                if (_brightnessOwed < 0) return true;
                if (!IsReady) return false;
                return RestoreOwedBrightnessLocked();
            }
        }

        /// <summary>The same, for a caller that holds _io and has a working
        /// connection: at open (a wheel that dropped and came back), and at
        /// Dispose, before the streams close. Looks the brightness feature up
        /// again if this connection has not yet.</summary>
        private bool RestoreOwedBrightnessLocked()
        {
            int owed = _brightnessOwed;
            if (owed < 0) return true;
            try
            {
                if (_idxBrightness == 0) _idxBrightness = TryGetFeature(PageBrightness);
                if (_idxBrightness == 0) return false;
                RestoreBrightnessLocked(owed);
            }
            catch (Exception ex) { _log($"[RPM-LED] brightness put-back failed: {ex.Message}"); }
            if (_brightnessOwed < 0) _log($"[RPM-LED] the wheel's brightness is back at {owed}");
            return _brightnessOwed < 0;
        }

        /// <summary>Send a slot's colors and find out whether they landed.
        ///
        /// The wheel answers an upload within a few milliseconds, except when
        /// it does not: on the owner's G PRO about one upload in a hundred drew
        /// no answer inside the window (2026-12-08, with a game's force feedback
        /// on the same connection). The write used to be called failed there,
        /// and event lighting tried again a second later, which is the redline
        /// color staying on the bar for a second after the redline (an RS50
        /// tester, 2026-12-10). Now the slot is read back: holding what was
        /// sent, the upload landed and only its answer went missing. Holding
        /// anything else, it is sent once more, here and now. Caller holds _io
        /// and has built <paramref name="pkt"/> as the SET_CONFIG frame.</summary>
        private bool UploadSlotLocked(byte[] pkt, byte idx, int waits, byte[] resp, bool quiet)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                WriteVeryLong(pkt);
                if (TryMatchReply(_replyStream, idx, (byte)(0x20 | SwId), resp, maxTimeouts: waits))
                    return true;
                bool answered;
                if (SlotHoldsLocked(pkt, idx, out answered))
                {
                    Interlocked.Increment(ref _uploadsReadBack);
                    if (!quiet) _log("[RPM-LED] slot write: SET_CONFIG drew no answer in time; "
                                     + "the slot was read back and holds the new colors");
                    return true;
                }
                // A wheel that does not answer the read either is not answering
                // at all just now. Sending again would only hold the connection
                // (and the level writes behind it) longer; the caller tries
                // again shortly.
                if (!answered) return false;
            }
            return false;
        }

        /// <summary>Whether the slot named in a SET_CONFIG frame holds exactly
        /// that frame's direction and colors. A GET_CONFIG answer carries them
        /// in the same order the upload does. Drained first, so the answer
        /// matched is to this question and not a late one to an earlier read
        /// of the same slot. Caller holds _io.</summary>
        /// <param name="answered">The wheel answered the read, whatever the
        /// slot turned out to hold.</param>
        private bool SlotHoldsLocked(byte[] pkt, byte idx, out bool answered)
        {
            var back = new byte[LenVeryLong];
            _lastReplyLength = 0;
            answered = TryQueryOn(idx, (byte)(0x10 | SwId), pkt[4], back, drain: true);
            if (!answered) return false;
            const int needed = 6 + LedCount * 3;
            if (_lastReplyLength < needed) return false;
            for (int i = 4; i < needed; i++)
                if (back[i] != pkt[i]) return false;
            return true;
        }

        /// <summary>How many uploads drew no answer in time and were confirmed
        /// by reading the slot back. For the caller's session summary.</summary>
        public long UploadsReadBack => Interlocked.Read(ref _uploadsReadBack);
        private long _uploadsReadBack;

        private byte _idxBrightness;

        /// <summary>Bytes in the last matched reply. Only meaningful immediately
        /// after a successful query, under the same lock.</summary>
        private int _lastReplyLength;

        /// <summary>Read the wheel's overall LED brightness as a percentage, or -1
        /// if this wheel does not expose it.
        ///
        /// fn0 reports the maximum the device uses and fn1 the current value; the
        /// two are combined so a device counting to 100 and one counting to 255
        /// both come back as a percentage.</summary>
        public int TryReadBrightnessPercent()
        {
            lock (_io)
            {
                if (!IsReady) return -1;
                if (_idxBrightness == 0) _idxBrightness = TryGetFeature(PageBrightness);
                if (_idxBrightness == 0) return -1;

                var resp = new byte[LenVeryLong];
                int max = 100;
                if (TryQueryOn(_idxBrightness, (byte)(0x00 | SwId), 0x00, resp))
                {
                    int reported = (resp[4] << 8) | resp[5];
                    if (reported > 0) max = reported;
                }
                if (!TryQueryOn(_idxBrightness, (byte)(0x10 | SwId), 0x00, resp)) return -1;

                int current = (resp[4] << 8) | resp[5];
                if (max <= 0) return -1;
                int pct = (int)Math.Round(100.0 * current / max);
                return Math.Max(0, Math.Min(100, pct));
            }
        }

        /// <summary>Set the wheel's overall LED brightness, as a percentage.
        ///
        /// ONLY ever called because the user moved the control. Nothing writes
        /// this on load, on shutdown, or as part of showing a pattern: it is a
        /// setting of theirs that happens to live on the wheel, and quietly
        /// rewriting it would be taking something that was not offered.</summary>
        public bool TryWriteBrightnessPercent(int percent)
        {
            if (percent < 0) percent = 0; else if (percent > 100) percent = 100;
            lock (_io)
            {
                if (!IsReady) return false;
                if (_idxBrightness == 0) _idxBrightness = TryGetFeature(PageBrightness);
                if (_idxBrightness == 0) { _log("[RPM-LED] brightness feature (0x8040) not present"); return false; }

                var resp = new byte[LenVeryLong];
                int max = 100;
                if (TryQueryOn(_idxBrightness, (byte)(0x00 | SwId), 0x00, resp))
                {
                    int reported = (resp[4] << 8) | resp[5];
                    if (reported > 0) max = reported;
                }

                int value = (int)Math.Round(max * percent / 100.0);
                var pkt = new byte[LenLong];
                pkt[0] = RepLong; pkt[1] = DevWired; pkt[2] = _idxBrightness; pkt[3] = (byte)(0x20 | SwId);
                pkt[4] = (byte)((value >> 8) & 0xFF);
                pkt[5] = (byte)(value & 0xFF);

                try
                {
                    DrainReplies(_replyStream);
                    WriteLong(pkt);
                    if (!TryMatchReply(_replyStream, _idxBrightness, (byte)(0x20 | SwId), resp, maxTimeouts: 2))
                    {
                        _log("[RPM-LED] brightness write was not acknowledged");
                        return false;
                    }
                    _log($"[RPM-LED] brightness set to {percent}% ({value}/{max})");
                    return true;
                }
                catch (Exception ex) { _log($"[RPM-LED] brightness write failed: {ex.Message}"); return false; }
            }
        }

        /// <summary>Longest slot name the wheel accepts. The wheel's own menu shows
        /// these, so a name set here is visible on the base itself. The slot
        /// page's own fn0 advertises 8, but the wheel takes and keeps 9 and
        /// refuses anything longer (hardware-verified by mescon, 2026-07-16,
        /// PROTOCOL_SPECIFICATION.md 9.6 in his Linux driver).</summary>
        public const int SlotNameMaxLength = 9;

        /// <summary>Read a slot's stored name, or null. fn3 on the slot page is
        /// GET_NAME (it is a read despite the number sitting where a "set" would
        /// on the other page).</summary>
        public string TryReadSlotName(int slot)
        {
            if (slot < 0 || slot >= CustomSlotCount) return null;
            lock (_io)
            {
                if (!IsReady) return null;
                byte idx = SlotFeatureIndex();
                if (idx == 0) return null;

                var resp = new byte[LenVeryLong];
                if (!TryQueryOn(idx, (byte)(0x30 | SwId), (byte)slot, resp)) return null;

                // Printable ASCII only, stopping at the first terminator: the
                // buffer is fixed width and the tail is whatever was there before.
                var sb = new System.Text.StringBuilder();
                for (int i = 5; i < Math.Min(resp.Length, 5 + SlotNameMaxLength + 2); i++)
                {
                    byte c = resp[i];
                    if (c == 0x00) break;
                    if (c >= 0x20 && c < 0x7F) sb.Append((char)c);
                }
                return sb.ToString().Trim();
            }
        }

        /// <summary>Name a slot, as shown in the wheel's own LIGHTSYNC menu.
        /// Truncated to <see cref="SlotNameMaxLength"/> and to plain ASCII, which
        /// is all the wire carries.</summary>
        /// <summary>What a name becomes once the wheel has it: trimmed, plain
        /// ASCII, and no longer than the field. Exposed so a caller can tell
        /// whether a slot ALREADY carries a name without writing it to find out,
        /// and so that comparison uses the same rules as the write rather than a
        /// second copy of them that could drift.</summary>
        public static string SlotNameFor(string name)
        {
            var ascii = new System.Text.StringBuilder();
            foreach (char c in (name ?? string.Empty).Trim())
            {
                if (ascii.Length >= SlotNameMaxLength) break;
                ascii.Append(c >= 0x20 && c < 0x7F ? c : '?');
            }
            // A cut that lands just after a space would leave it on the end.
            return ascii.ToString().TrimEnd();
        }

        /// <summary>Whether the name read back from a slot is already the one
        /// <paramref name="wanted"/> would be given. The wheel stores names in
        /// upper case and a read comes back trimmed, so an exact comparison
        /// never matched a mixed-case name and every slot sync wrote all five
        /// names again (two starts in the owner's log, 2026-12-21, "5 renamed"
        /// each time for the same names). A name that could not be read is not
        /// a match.</summary>
        public static bool SlotNameMatches(string onWheel, string wanted)
        {
            if (onWheel == null) return false;
            return string.Equals(onWheel.Trim(), SlotNameFor(wanted),
                                 StringComparison.OrdinalIgnoreCase);
        }

        public bool TryWriteSlotName(int slot, string name)
        {
            if (slot < 0 || slot >= CustomSlotCount) return false;
            lock (_io)
            {
                if (!IsReady) return false;
                byte idx = SlotFeatureIndex();
                if (idx == 0) return false;

                string ascii = SlotNameFor(name);

                var pkt = new byte[LenVeryLong];
                pkt[0] = RepVeryLong; pkt[1] = DevWired; pkt[2] = idx; pkt[3] = (byte)(0x40 | SwId);
                pkt[4] = (byte)slot;
                pkt[5] = (byte)ascii.Length;
                for (int i = 0; i < ascii.Length; i++) pkt[6 + i] = (byte)ascii[i];

                try
                {
                    DrainReplies(_replyStream);
                    WriteVeryLong(pkt);
                    var resp = new byte[LenVeryLong];
                    if (!TryMatchReply(_replyStream, idx, (byte)(0x40 | SwId), resp, maxTimeouts: 2))
                    {
                        _log($"[RPM-LED] slot {slot + 1} name was not acknowledged");
                        return false;
                    }
                    _log($"[RPM-LED] slot {slot + 1} named '{ascii}'");
                    return true;
                }
                catch (Exception ex) { _log($"[RPM-LED] slot name write failed: {ex.Message}"); return false; }
            }
        }

        /// <summary>The names we can put to a feature id. From the published
        /// HID++ feature tables and from this project's own work on the wheel;
        /// an id that is not here is simply one we have no name for.</summary>
        private static readonly Dictionary<int, string> KnownFeatureNames = new Dictionary<int, string>
        {
            { 0x0000, "Root" },
            { 0x0001, "Feature set (this list)" },
            { 0x0003, "Device firmware information" },
            { 0x0005, "Device name and type" },
            { 0x00C2, "Firmware update control" },
            { 0x1802, "Device reset" },
            { 0x1806, "Configurable device properties" },
            { 0x1BC0, "Sync call (G HUB sends it before a color change)" },
            { 0x1E00, "Enable hidden features" },
            { 0x80A4, "Axis response curve (pedals and steering, not lighting)" },
            { 0x80D0, "Combined pedals (not lighting)" },
            { 0x8120, "Gaming attachments" },
            { 0x8040, "Brightness control (ours: LED brightness)" },
            { 0x8060, "Report rate" },
            { 0x8070, "Color LED effects" },
            { 0x8071, "RGB effects" },
            { 0x807A, "Rev lights: effect and level (ours)" },
            { 0x807B, "LIGHTSYNC slot colors (ours)" },
            { 0x8080, "Per-key lighting" },
            { 0x8081, "Per-key lighting v2" },
            { 0x8090, "Mode status" },
            { 0x8100, "Onboard profiles" },
            { 0x8123, "Force feedback (ours)" },
            { 0x8130, "Base screen: display game data (ours)" },
            { 0x8137, "Profile and mode query" },
        };

        /// <summary>One root lookup: is feature <paramref name="pageId"/> on
        /// this wheel, and at which index? READ-ONLY, and the cheapest question
        /// HID++ has: the wheel answers from a fixed table.
        ///
        /// Unlike <see cref="TryGetFeature"/> this tells "the wheel says it has
        /// no such feature" (true, index 0) apart from "the wheel did not
        /// answer" (false), and it does not wait out timeouts on an absent
        /// feature, so thousands can be asked in a few seconds.</summary>
        /// <param name="drain">Clear waiting frames first. Only worth it after
        /// a lookup that drew no reply, whose late answer would otherwise be
        /// taken for this one's.</param>
        public bool TryLookupFeature(ushort pageId, out byte index, out byte type, out byte version,
                                     bool drain = false)
        {
            index = type = version = 0;
            lock (_io)
            {
                if (!IsReady || _replyStream == null || _cmdShort == null) return false;
                var req = new byte[LenShort];
                req[0] = _cmdShortRepId; req[1] = DevWired; req[2] = RootIndex; req[3] = RootGetFn;
                req[4] = (byte)(pageId >> 8); req[5] = (byte)(pageId & 0xFF); req[6] = 0x00;
                if (drain) DrainReplies(_replyStream);
                try { _cmdShort.Write(PadShort(req)); }
                catch (Exception ex) { _log($"[RPM-LED] feature lookup write failed: {ex.Message}"); return false; }
                var resp = new byte[LenVeryLong];
                if (!TryMatchReply(_replyStream, RootIndex, RootGetFn, resp, maxTimeouts: 2)) return false;
                index = resp[4]; type = resp[5]; version = resp[6];
                return true;
            }
        }

        /// <summary>The id ranges Logitech keeps its features in that a wheel
        /// could plausibly use: the core pages, device management, and the
        /// gaming block (which holds every feature this project drives, and
        /// the lighting ones).</summary>
        private static readonly int[][] FeatureScanRanges =
        {
            new[] { 0x0000, 0x00FF },
            new[] { 0x1000, 0x1FFF },
            new[] { 0x8000, 0x8FFF },
        };

        /// <summary>READ-ONLY list of the HID++ features the wheel offers.
        ///
        /// The ordinary way is to ask the feature-set page (0x0001) to recite
        /// the table. The G PRO says it has no such page (owner's wheel,
        /// 2026-11-29), so this asks the root, one id at a time, across the
        /// ranges above: about 8,400 lookups, each a fixed-table question that
        /// writes nothing. The indexes that come back say whether the list is
        /// complete: a gap in them is a feature outside the ranges asked.
        ///
        /// For finding out whether the wheel has a way to show colors on the
        /// rev lights that does not go through the saved slots.</summary>
        /// <param name="progress">Called now and then with a line to show.</param>
        public string ProbeFeatureList(Action<string> progress = null)
        {
            if (!IsReady)
            {
                try { OpenAndResolve(); } catch (Exception ex) { _log($"[RPM-LED] feature probe open threw: {ex.Message}"); }
            }
            if (!IsReady)
            {
                return "Could not open the wheel's HID++ channel, so there was nothing to ask. "
                     + "Check the wheel is connected and powered on, then try again.";
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Wheel: " + (_devName ?? "(unnamed)"));

            // id, index, type, version
            var found = new List<int[]>();
            int asked = 0, silent = 0, silentRun = 0;
            bool gaveUp = false;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var range in FeatureScanRanges)
            {
                for (int id = range[0]; id <= range[1] && !gaveUp; id++)
                {
                    byte idx, type, ver;
                    asked++;
                    // Drain before the first, and after any that drew no reply.
                    if (!TryLookupFeature((ushort)id, out idx, out type, out ver, drain: asked == 1 || silentRun > 0))
                    {
                        silent++;
                        // The wheel has stopped answering (unplugged, or a game
                        // took the channel). No point asking thousands more.
                        if (++silentRun >= 25) gaveUp = true;
                        continue;
                    }
                    silentRun = 0;
                    if (idx != 0 || id == 0x0000) found.Add(new[] { id, idx, type, ver });
                    if (progress != null && (asked & 0xFF) == 0)
                    {
                        try { progress($"asked {asked} ids, {found.Count} features found so far."); } catch { }
                    }
                }
                if (gaveUp) break;
            }

            found.Sort((x, y) => x[1] != y[1] ? x[1].CompareTo(y[1]) : x[0].CompareTo(y[0]));
            sb.AppendLine($"Asked the wheel about {asked} feature ids in {clock.Elapsed.TotalSeconds:0} s "
                          + "(0x0000-0x00FF, 0x1000-0x1FFF, 0x8000-0x8FFF). Index, feature id, flags, version, name:");
            var lighting = new List<string>();
            int unnamed = 0, maxIdx = 0;
            var seenIdx = new HashSet<int>();
            foreach (var e in found)
            {
                int id = e[0], idx = e[1], type = e[2], ver = e[3];
                string flags = ((type & 0x80) != 0 ? "obsolete " : "")
                             + ((type & 0x40) != 0 ? "hidden " : "")
                             + ((type & 0x20) != 0 ? "engineering " : "");
                string nm;
                if (!KnownFeatureNames.TryGetValue(id, out nm)) { nm = "(no name known)"; unnamed++; }
                sb.AppendLine($"  0x{idx:X2}  0x{id:X4}  {(flags.Length > 0 ? flags.Trim() : "-")}  v{ver}  {nm}");
                if (id >= 0x8040 && id <= 0x80FF) lighting.Add($"0x{id:X4} {nm}");
                seenIdx.Add(idx);
                if (idx > maxIdx) maxIdx = idx;
            }

            sb.AppendLine();
            sb.AppendLine("Features in the lighting range (0x8040 to 0x80FF): "
                          + (lighting.Count > 0 ? string.Join("; ", lighting) : "none"));
            var gaps = new List<int>();
            for (int i = 1; i < maxIdx; i++) if (!seenIdx.Contains(i)) gaps.Add(i);
            if (gaps.Count == 0)
            {
                sb.AppendLine($"Indexes 0x00 to 0x{maxIdx:X2} are all accounted for, so this looks like the whole table.");
            }
            else
            {
                // A gap is a feature whose id lies outside the ranges asked.
                // When the wheel has a feature-set page, that page can be asked
                // what sits at an index directly: another read from its table.
                var setEntry = found.Find(e => e[0] == 0x0001);
                byte idxSet = setEntry != null ? (byte)setEntry[1] : (byte)0;
                sb.AppendLine("Indexes the id search did not reach, asked by index instead:");
                foreach (int gi in gaps)
                {
                    var resp = new byte[LenVeryLong];
                    bool ok;
                    lock (_io) { ok = idxSet != 0 && IsReady && TryQueryOn(idxSet, (byte)(0x10 | SwId), (byte)gi, resp, drain: false); }
                    if (!ok) { sb.AppendLine($"  0x{gi:X2}  (the wheel would not say)"); continue; }
                    int gid = (resp[4] << 8) | resp[5], gtype = resp[6], gver = resp[7];
                    string gflags = ((gtype & 0x80) != 0 ? "obsolete " : "")
                                  + ((gtype & 0x40) != 0 ? "hidden " : "")
                                  + ((gtype & 0x20) != 0 ? "engineering " : "");
                    string gname;
                    if (!KnownFeatureNames.TryGetValue(gid, out gname)) gname = "(no name known)";
                    sb.AppendLine($"  0x{gi:X2}  0x{gid:X4}  {(gflags.Length > 0 ? gflags.Trim() : "-")}  v{gver}  {gname}");
                    if (gid >= 0x8040 && gid <= 0x80FF) sb.AppendLine("        ^ in the lighting range");
                }
            }
            sb.AppendLine($"{unnamed} feature(s) have no name we know.");
            if (gaveUp) sb.AppendLine("STOPPED EARLY: the wheel stopped answering, so the list is incomplete.");
            else if (silent > 0) sb.AppendLine($"{silent} lookup(s) drew no reply and were skipped.");
            sb.AppendLine("Nothing was written to the wheel.");

            string report = sb.ToString();
            _log("[RPM-LED] feature probe:\n" + report);
            return report;
        }

        /// <summary>READ-ONLY probe of the per-slot RGB config page (0x807B).
        ///
        /// Everything known about slot programming comes from mescon's Linux
        /// driver, which verified it on an RS50; his own notes say the G PRO's
        /// wiring is not byte-verified. This asks the wheel directly and writes
        /// what it says to the log. It only ever READS: it resolves the feature
        /// and requests each slot's stored config. Nothing is written to a slot,
        /// no effect is selected, and the rev-light state is untouched, so it is
        /// safe to run at any time, including with a game running.
        ///
        /// Returns a human-readable report; the caller logs and/or shows it.</summary>
        public string ProbeSlotFeature()
        {
            // Open on demand so the probe works with no game running, the same
            // way the LED test button does. Otherwise this would only be usable
            // mid-session, which is exactly when poking the wheel is least wise.
            if (!IsReady)
            {
                try { OpenAndResolve(); } catch (Exception ex) { _log($"[RPM-LED] probe open threw: {ex.Message}"); }
            }

            var sb = new System.Text.StringBuilder();
            lock (_io)
            {
                if (!IsReady)
                {
                    return "Could not open the wheel's HID++ channel, so there was nothing to ask. "
                         + "Check the wheel is connected and powered on, then try again.";
                }

                sb.AppendLine("Wheel: " + (_devName ?? "(unnamed)"));
                sb.AppendLine($"Rev page 0x807A resolved at index 0x{_idxRev:X2}, strip length {_stripLen}.");

                byte idxSlot = TryGetFeature(PageSlotConfig);
                if (idxSlot == 0)
                {
                    sb.AppendLine("Slot page 0x807B: NOT PRESENT on this wheel.");
                    sb.AppendLine("This wheel does not expose the per-slot color feature over HID++, "
                                + "so custom colors cannot be written by us the way they can on an RS50.");
                    string none = sb.ToString();
                    _log("[RPM-LED] slot probe:\n" + none);
                    return none;
                }

                sb.AppendLine($"Slot page 0x807B: PRESENT at index 0x{idxSlot:X2}.");
                sb.AppendLine("Stored slot configs (fn1 GET_CONFIG), raw reply bytes:");

                for (byte slot = 0; slot < 5; slot++)
                {
                    var resp = new byte[LenVeryLong];
                    // fn1 with the same sw-id nibble the rest of this channel uses.
                    bool ok = TryQueryOn(idxSlot, (byte)(0x10 | SwId), slot, resp);
                    if (!ok)
                    {
                        sb.AppendLine($"  CUSTOM {slot + 1}: no reply (feature present but this call refused).");
                        continue;
                    }

                    var hex = new System.Text.StringBuilder();
                    for (int i = 4; i < Math.Min(resp.Length, 36); i++) hex.Append(resp[i].ToString("X2")).Append(' ');
                    sb.AppendLine($"  CUSTOM {slot + 1}: {hex.ToString().TrimEnd()}");
                    // Expected shape per mescon: [slot echo][direction 1..4][30 bytes RGB, LED10 first].
                    if (resp[4] == slot)
                        sb.AppendLine($"      slot echo OK, direction byte = {resp[5]} "
                                    + "(1=inside-out 2=outside-in 3=left-to-right 4=right-to-left)");
                    else
                        sb.AppendLine($"      slot echo MISMATCH (got {resp[4]}), so the reply shape differs from the RS50's.");
                }

                string report = sb.ToString();
                _log("[RPM-LED] slot probe:\n" + report);
                return report;
            }
        }

        /// <summary>Read frames off <paramref name="s"/> until one matches our
        /// feature + full fn byte, skipping foreign traffic. Error frames for
        /// our feature are always logged; one echoing THIS request fails it.</summary>
        private bool TryMatchReply(HidStream s, byte fnByte, byte[] respOut, int maxTimeouts)
            => TryMatchReply(s, _idxRev, fnByte, respOut, maxTimeouts);

        private bool TryMatchReply(HidStream s, byte featureIdx, byte fnByte, byte[] respOut, int maxTimeouts)
        {
            if (s == null) return false;
            int oldTimeout = 250;
            try { oldTimeout = s.ReadTimeout; s.ReadTimeout = ReplyReadMs; } catch { }
            try
            {
                // Deadline, not an iteration count: every open handle on the
                // collection gets a copy of every input report, so foreign
                // frames (the OLED channel's replies, the wheel's broadcasts)
                // each consume a read WITHOUT a TimeoutException. An
                // iteration bound alone would let that chatter stretch a
                // telemetry-thread arm read far past its budget.
                long deadline = NowMs() + (long)ReplyReadMs * maxTimeouts;
                int timeouts = 0;
                while (NowMs() < deadline)
                {
                    var resp = new byte[LenVeryLong];
                    int n;
                    try { n = s.Read(resp, 0, resp.Length); }
                    catch (TimeoutException)
                    {
                        if (++timeouts >= maxTimeouts) return false;
                        continue;
                    }
                    catch (Exception ex) { _log($"[RPM-LED] reply read failed: {ex.Message}"); return false; }

                    // Foreign frames are skipped below; a notification among them
                    // still tells us what the wheel is showing.
                    NoteEffectBroadcast(resp, n);
                    NoteRangeBroadcast(resp, n);

                    switch (ClassifyFnReply(resp, n, featureIdx, fnByte))
                    {
                        case FnReply.Match:
                            // Record how many bytes ACTUALLY arrived. The buffer is
                            // 64 bytes of zeros, so a shorter frame leaves a tail of
                            // zeros that reads as real data. For a slot config that
                            // means black LEDs saved as the user's "original", so
                            // callers that index deep into a reply must check this.
                            _lastReplyLength = n;
                            Array.Copy(resp, respOut, Math.Min(respOut.Length, resp.Length));
                            return true;
                        case FnReply.Error:
                            byte echoedFn = resp[5], code = resp[6];
                            _log($"[RPM-LED] HID++ error 0x{code:X2}"
                                 + (code == 0x05 ? " (LogitechInternal: no active effect, level refused)" : "")
                                 + $" echoing fn{echoedFn >> 4:X}");
                            if (echoedFn == fnByte) return false;
                            break;
                    }
                }
                return false;
            }
            finally { try { s.ReadTimeout = oldTimeout; } catch { } }
        }

        // ---- Rev-level protocol --------------------------------------------

        private byte Fn(int fn) => (byte)((fn << 4) | SwId);

        private static long NowMs() => DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;

        /// <summary>Start the level pair and its ~1 Hz keepalive. There is NO
        /// arm burst any more. mescon's two live G HUB captures (2026-08-14, a
        /// full AC EVO session and an iRacing LED bring-up) show fn0/fn1/fn2
        /// discovery reads ONCE at wheel attach and then the bare fn2 + fn6
        /// level pair forever, with no fn3/fn4/fn7 in any session. Our old
        /// burst re-read fn0/fn1/fn2, which TryOpenGroup had already read, and
        /// it fired on the FIRST REV LEVEL: in game, mid-session. That is
        /// precisely the shape and the moment mescon measured killing a
        /// wheel's input path, so the re-burst is gone and the effect decision
        /// moved to TryOpenGroup. What is left here is a pattern pick the user
        /// staged AFTER the channel opened, which is a deliberate action
        /// rather than a sequence we invent. See the file header for why this
        /// is protocol alignment rather than a fix: our ep3 stream was tested
        /// immune to mid-session fn3 on this hardware.</summary>
        private void Arm()
        {
            if (_armed) return;

            if (_pendingSelect > 0 && _pendingSelect != _knownSelection)
            {
                // Staged while the pipe was busy (a game running its own FFB).
                // Level 0: arming always starts from a dark bar.
                ApplyEffectSwitch((byte)_pendingSelect, 0);
                _knownSelection = _pendingSelect;
                _log($"[RPM-LED] applying pending pattern pick: effect {_pendingSelect}");
            }
            _pendingSelect = 0;

            // Best-effort check on the pair's own fn2 reply: a wheel still
            // reporting 0 after the open-time wake will refuse every level
            // with error 5 and the lights stay dark while everything here
            // logs success. TryMatchReply also surfaces any error frame (the
            // fn6 refusal included), so this is where a dead strip becomes
            // visible. Drain first so the match can only be the pair's own
            // reply, not a queued echo or broadcast from open.
            var resp = new byte[LenVeryLong];
            bool verify = _wokeDarkPanel;
            if (verify) DrainReplies(_replyStream);
            SendPair(0);
            if (verify
                && TryMatchReply(_replyStream, Fn(2), resp, maxTimeouts: 1)
                && resp[4] == 0)
            {
                _log("[RPM-LED] wheel still reports no active effect after the open-time "
                     + "wake; level writes will be refused and the lights may stay dark");
            }

            _sentLevel = 0;
            _armed = true;

            _hbStop = false;
            _hbThread = new Thread(SenderLoop)
            { IsBackground = true, Name = "RpmLedSender" };
            _hbThread.Start();
        }

        // SHORT fn2 then LONG fn6 with byte 7 = strip length and byte 9 =
        // level. Exactly the pair in the capture; sending fn2 first matches
        // the captured ordering.
        private void SendPair(int level)
        {
            WriteShort(new byte[] { RepShort, DevWired, _idxRev, Fn(2), 0x00, 0x00, 0x00 });
            SendFn6(level);
            _lastWriteMs = NowMs();
        }

        /// <summary>How many fn6 level writes this channel has put on the wire.
        /// The FFB tap counts the same writes from the OTHER side, where it
        /// cannot tell ours from a game's, so subtracting this is what lets the
        /// plugin recognise a FOREIGN writer on the rev bar. Without it our own
        /// driving reads as contention and we would yield against ourselves.</summary>
        public long LevelWritesIssued => Interlocked.Read(ref _levelWritesIssued);
        private long _levelWritesIssued;

        private void SendFn6(int level)
        {
            int len = _stripLen;
            byte lvl = (byte)(level < 0 ? 0 : level > len ? len : level);
            var f6 = new byte[LenLong];
            f6[0] = RepLong; f6[1] = DevWired; f6[2] = _idxRev; f6[3] = Fn(6);
            f6[4] = 0x00; f6[5] = 0x01; f6[6] = 0x00; f6[7] = (byte)len; f6[8] = 0x00;
            f6[9] = lvl;   // 0..len = steps lit
            WriteLong(f6);
            Interlocked.Increment(ref _levelWritesIssued);
        }

        // Switch a DISPLAYING wheel to another effect. A bare fn3 only STAGES
        // the selection: observed on the G PRO 2026-08-12, fn2 starts
        // reporting the new effect while the strip keeps rendering the old
        // pattern, and the staged value evaporated once our streams closed.
        // mescon's 9.12 sequence is what actually repaints: fn3 select, fn6
        // pre-config (level 0), fn6 commit (level = strip length), fn7
        // enable/refresh. The from-nothing ARM never needed this because a
        // dark panel has no old pattern to keep (the May capture shows fn3 +
        // a level write sufficing from effect 0). Replies are read so a
        // refusal (a custom slot fn3, or fn7 missing on some firmware) is a
        // log line instead of a silent no-op. Caller holds _io.
        // The 9.12 bracket (fn6 level 0 pre-config, fn6 FULL BAR commit)
        // frames an RGB rewrite; transcribed literally for a pure pattern
        // switch it flashed every LED at each switch and again at restore
        // (owner, on-wheel, 2026-08-12). So commit at the REAL target level:
        // 0 for a preview start or a restore (dark, no flash), the current
        // revs mid-session (seamless). If a retest shows the pattern no
        // longer repaints, the full-bar commit was load-bearing after all;
        // reinstate SendFn6(0) + SendFn6(_stripLen) here before fn7.
        private bool ApplyEffectSwitch(byte effect, int level, bool drain = true)
        {
            var resp = new byte[LenVeryLong];
            // Without the drain this is event lighting's (a switch over a
            // sweep at every redline, the re-select), made while the flash
            // runs: one reply window a step, as in a quiet slot write.
            int waits = drain ? 2 : 1;
            bool taken = TryQueryOn(_idxRev, Fn(3), effect, resp, drain, waits);
            if (!taken)
                _log($"[RPM-LED] SET_EFFECT {effect} drew no reply; the switch may not take");
            SendFn6(level);             // commit at the level we actually want lit
            if (!drain) Thread.Sleep(QuietGapMs);
            if (!TryQueryOn(_idxRev, Fn(7), 0x00, resp, drain, waits))
                _log("[RPM-LED] fn7 refresh drew no reply; the pattern may not repaint until re-arm");
            _lastWriteMs = NowMs();
            return taken;
        }

        // The ONLY thing that writes the level pair after arming. Fixed
        // cadence, never bursts: at most one pair per ChangeMinMs when the
        // target moved, plus a ~1 Hz keepalive when it's steady. This bounds
        // our HID++ pipe usage to the captured host's footprint so it doesn't
        // starve the sim's FFB.
        private void SenderLoop()
        {
            const int tickMs = 30;
            // Only while this is THE sender. A connection dropped after the
            // wheel went away (DropStaleConnectionLocked) and armed again can
            // clear _hbStop before an old sender wakes from its sleep; without
            // this it would run on beside the new one.
            var me = Thread.CurrentThread;
            int wait = tickMs;
            while (!_hbStop && ReferenceEquals(Volatile.Read(ref _hbThread), me))
            {
                // The tick, or sooner when SetLevel has an urgent level.
                _hbWake.WaitOne(wait);
                wait = tickMs;
                if (_hbStop || !_ready) continue;

                long now = NowMs();
                bool changed   = _level != _sentLevel;
                bool urgent    = changed && _levelUrgent;
                long since     = now - _lastWriteMs;
                bool dueChange = changed && since >= (urgent ? UrgentMinMs : ChangeMinMs);
                bool dueKeep   = !changed && since >= KeepAliveMs;
                if (!dueChange && !dueKeep)
                {
                    // An urgent level that came right behind another write goes
                    // out as soon as it may, not a whole tick later.
                    if (urgent) wait = (int)Math.Max(1, Math.Min(tickMs, UrgentMinMs - since));
                    continue;
                }

                lock (_io)
                {
                    if (!ReferenceEquals(_hbThread, me)) return;   // replaced while asleep
                    if (!_ready || !_armed) continue;
                    // Cleared before the level is read, so an urgent level set
                    // while this write is going out keeps its urgency.
                    _levelUrgent = false;
                    int target = _level;
                    if (target == _sentLevel && (NowMs() - _lastWriteMs) < KeepAliveMs)
                        continue;
                    try
                    {
                        SendPair(target);
                        _sentLevel = target;
                    }
                    catch (Exception ex)
                    {
                        // A dead handle forces a re-probe at the next
                        // OpenAndResolve(). A timeout alone does not: the wheel
                        // is still there, and the level goes out on a later tick.
                        if (NoteWriteFailureLocked(ex))
                            _log($"[RPM-LED] sender failed: {ex.Message}");
                        else
                            _log($"[RPM-LED] level write timed out ({ex.Message}); keeping the connection");
                    }
                }
            }
        }

        /// <summary>Set the target rev level 0..<see cref="StripLength"/>.
        /// Arms on first call. Does NOT write here, only updates the target;
        /// SenderLoop writes it at a fixed cadence so we never burst the
        /// shared HID++ pipe and starve FFB. Worst-case LED latency ~
        /// ChangeMinMs, the captured host's own cadence.</summary>
        /// <param name="urgent">An edge of the redline flash: the sender is
        /// woken for it and it does not wait out the pacing between changes
        /// (only <see cref="UrgentMinMs"/>). The flash going dark is the first
        /// thing a driver sees at the redline, and it used to trail the
        /// redline frame by up to 60 ms when the bar had still been filling:
        /// the 30 ms tick turned the 40 ms pacing into two ticks. A flash has
        /// a handful of edges a second, each of which was going to be written
        /// anyway, so this moves them earlier and adds none.</param>
        public void SetLevel(int level, bool urgent = false)
        {
            if (!_ready) return;
            int max = _stripLen;
            if (level < 0) level = 0; else if (level > max) level = max;
            if (!_armed)
            {
                lock (_io)
                {
                    if (!_ready) return;
                    try { if (!_armed) Arm(); }
                    catch (Exception ex)
                    {
                        _log($"[RPM-LED] arm failed: {ex.Message}");
                        // Any failure, a timeout included: this runs on the
                        // telemetry thread, and trying the arm again on the
                        // next frame would hold that thread for a write timeout
                        // each time. The reconnect opens a new connection off it.
                        _writeTimeouts = 0;
                        _ready = false;
                        return;
                    }
                }
            }
            _level = level;   // volatile; SenderLoop picks it up
            // Only for a level that still has to go out: an urgent push of the
            // level already on the wheel would leave the flag standing, and the
            // next ordinary change would then skip the pacing too.
            if (urgent && level != _sentLevel)
            {
                _levelUrgent = true;
                _hbWake.Set();
            }
        }

        /// <summary>A level has been set that the sender has not written yet.
        /// For event lighting, which lets the flash's own edge out before it
        /// takes the channel for a color write.</summary>
        public bool LevelPending => _ready && _armed && _level != _sentLevel;

        // Wakes the sender ahead of its tick for an urgent level, and the
        // shortest gap such a level keeps from the write before it.
        private readonly AutoResetEvent _hbWake = new AutoResetEvent(false);
        private volatile bool _levelUrgent;
        private const int UrgentMinMs = 20;

        /// <summary>Map a 0..1 rev fill (or redline) to the wheel's level
        /// range. The wheel's onboard profile owns colors / direction; we
        /// only choose how many steps.</summary>
        public void ApplyRevBar(double pct, bool redline)
        {
            if (pct < 0) pct = 0; else if (pct > 1) pct = 1;
            int max = _stripLen;
            int lvl = redline ? max : (int)Math.Floor(pct * max + 0.5);
            SetLevel(lvl);
        }

        /// <summary>The wheel's pattern selection as last read (fn2 at arm /
        /// resolve) or written by us. 0 = not seen yet, or the wheel was
        /// displaying nothing. The base's own menu shows the same state.</summary>
        public int KnownSelection => _knownSelection;

        /// <summary>The effect the wheel itself reported the last time the
        /// channel opened, before anything of ours was sent: -1 when it did
        /// not answer, 0 when it was displaying nothing. Unlike
        /// <see cref="KnownSelection"/> it is never overwritten by a pick, so
        /// after a power cycle it says what the wheel REMEMBERED.</summary>
        public int EffectAtOpen => _effectAtOpen;
        private volatile int _effectAtOpen = -1;

        /// <summary>How many times this channel has opened. A change means the
        /// wheel went away and came back (unplugged, switched off, a power
        /// cut), so anything believed about what its slots hold is void: a
        /// slot change it had not saved yet is gone.</summary>
        public int OpenCount => Volatile.Read(ref _openCount);
        private int _openCount;

        /// <summary>Quiet slot writes whose effect select the wheel did not
        /// confirm in time, since this channel was made. The write went on and
        /// the select landed; quiet writes count these instead of logging each
        /// one.</summary>
        public long QuietSelectUnacked => Interlocked.Read(ref _quietSelectUnacked);
        private long _quietSelectUnacked;

        // ReadSelection's record: whether a read has ever been answered on
        // this connection, how many in a row have not, and a pause after one
        // went unanswered. Reset when the channel opens.
        private bool _selReadOk;
        private int _selReadFails;
        private long _selReadPauseUntilMs;
        /// <summary>A read that was not asked, so the caller goes by
        /// <see cref="KnownSelection"/>: the wheel never answered selection
        /// reads on this connection (three tries), or one went unanswered
        /// under 30 s ago. Each unanswered read costs two timed-out reads,
        /// which SimHub logs as errors.</summary>
        public const int SelectionReadUnavailable = -2;

        /// <summary>Ask the wheel which pattern it is on, and believe the
        /// answer. <see cref="KnownSelection"/> is otherwise only what we last
        /// wrote or the wheel last announced, and a pattern picked on the
        /// base's own menu is not announced to us on its own: nothing reads
        /// the reply stream between our own exchanges. Event lighting asks
        /// before it moves the wheel, so it does not move it back off the
        /// user's pick.
        ///
        /// One SHORT fn2 (GET_STATE, the same read the open does) with a sw-id
        /// of its own; frames queued ahead of the reply are walked and their
        /// announcements noted on the way, so nothing timed out and nothing is
        /// drained. Returns the effect (0 = displaying nothing), -1 when there
        /// was no answer, or <see cref="SelectionReadUnavailable"/>.</summary>
        public int ReadSelection()
        {
            if (!_ready) return -1;
            lock (_io)
            {
                if (!_ready) return -1;
                return ReadSelectionLocked();
            }
        }

        /// <summary>One selection read, timed, for SAVEPROBE: milliseconds
        /// from the write to the matching reply, or -1 when there was no
        /// reply within about 400 ms or the channel is not open. The same
        /// frame as <see cref="ReadSelection"/>, but without its bookkeeping,
        /// so a slow reply here never pauses the engine's own reads. A wheel
        /// busy saving may answer late; that delay is what the probe looks
        /// for.</summary>
        public double TimeSelectionRead()
        {
            if (!_ready) return -1;
            lock (_io)
            {
                var s = _replyStream;
                if (!_ready || s == null || _idxRev == 0) return -1;
                byte fn = (byte)(0x20 | SelReadSwId);
                var resp = new byte[LenVeryLong];
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    WriteShort(new byte[] { RepShort, DevWired, _idxRev, fn, 0x00, 0x00, 0x00 });
                    if (!TryMatchReply(s, _idxRev, fn, resp, maxTimeouts: 5)) return -1;
                }
                catch { return -1; }
                return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0
                       / System.Diagnostics.Stopwatch.Frequency;
            }
        }

        /// <summary>Caller holds _io.</summary>
        private int ReadSelectionLocked()
        {
            if (!_selReadOk && _selReadFails >= 3) return SelectionReadUnavailable;
            if (NowMs() < _selReadPauseUntilMs) return SelectionReadUnavailable;
            var s = _replyStream;
            if (s == null || _idxRev == 0) return -1;
            byte fn = (byte)(0x20 | SelReadSwId);
            var resp = new byte[LenVeryLong];
            bool answered;
            try
            {
                WriteShort(new byte[] { RepShort, DevWired, _idxRev, fn, 0x00, 0x00, 0x00 });
                answered = TryMatchReply(s, _idxRev, fn, resp, maxTimeouts: 2);
            }
            catch (Exception ex)
            {
                _log($"[RPM-LED] selection read failed: {ex.Message}");
                NoteWriteFailureLocked(ex);
                answered = false;
            }
            if (!answered)
            {
                if (++_selReadFails == 3 && !_selReadOk)
                    _log("[RPM-LED] the wheel does not answer selection reads; a pattern picked on the "
                         + "base is only noticed when the wheel announces it");
                // A wheel that has answered before: a busy moment. Not asked
                // again for a while, rather than on every pass.
                if (_selReadOk) _selReadPauseUntilMs = NowMs() + 30000;
                return -1;
            }
            _selReadFails = 0;
            _selReadOk = true;
            int effect = resp[4];
            if (effect >= 1 && effect <= 9 && effect != _knownSelection)
            {
                _log($"[RPM-LED] the wheel is on effect {effect}, not {_knownSelection} as last known");
                _knownSelection = effect;
            }
            return effect;
        }

        /// <summary>Remember a pick for the next arm, for when the pipe is
        /// not writable right now (a game running its own FFB). A later
        /// <see cref="SelectPatternNow"/> supersedes it.</summary>
        public void StagePattern(int effect)
        {
            if (effect >= 1 && effect <= 9) _pendingSelect = effect;
        }

        /// <summary>Set the wheel's pattern selection NOW, exactly like using
        /// the base's own menu: nothing ever reverts it. No-ops when the
        /// wheel is already there. Works armed (mid-session, keeps the
        /// current level lit) or merely ready (idle). Caller decides the
        /// pipe is safe to write; caller opens the channel first.</summary>
        /// <param name="quiet">Leave the line a successful switch logs out of
        /// the log, and skip the drains (see TryQuery). Event lighting
        /// switches at every redline over a sweep.</param>
        /// <param name="evenIfKnown">Send it even when the wheel is believed to
        /// be there already. For putting the wheel back after a slot write that
        /// was not acknowledged: its first step selects the slot, so the wheel
        /// may have moved while the belief did not.</param>
        public bool SelectPatternNow(int effect, bool quiet = false, bool evenIfKnown = false)
        {
            if (effect < 1) return false;
            if (effect > 9) effect = 9;
            if (!_ready) return false;
            lock (_io)
            {
                if (!_ready) return false;
                _pendingSelect = 0;   // this write supersedes any staged pick
                if (_knownSelection == effect && !evenIfKnown) return true;
                try
                {
                    ApplyEffectSwitch((byte)effect, _armed ? _level : 0, drain: !quiet);
                    if (_armed) _sentLevel = _level;
                    _knownSelection = effect;
                    if (!quiet) _log($"[RPM-LED] wheel selection set to effect {effect}");
                    return true;
                }
                catch (Exception ex)
                {
                    _log($"[RPM-LED] pattern select failed: {ex.Message}");
                    // A dead connection (the wheel was off and on again since
                    // the last write): the pick is kept, staged, so the open
                    // that follows applies it. It used to be dropped here, and
                    // with nothing driving the bar no write ever noticed the
                    // connection was dead, so every pick failed the same way.
                    // Only a pick, though. A quiet select is event lighting's
                    // own switch onto its lent slot; staged, the reopen would
                    // move the wheel onto that slot and the user's sweep would
                    // be lost. Event lighting puts itself right after a reopen.
                    if (NoteWriteFailureLocked(ex) && !quiet) _pendingSelect = effect;
                    return false;
                }
            }
        }

        /// <summary>Select the pattern the wheel is already on, again: the
        /// same three steps as a switch, to the effect it is showing, at the
        /// level it is showing. Nothing changes on the rim.
        ///
        /// For the hold-off. The wheel commits a slot's colors to permanent
        /// memory only once it has been left alone for a while (16 to 27 s,
        /// measured by cutting its power). Sending the slot the colors it
        /// already holds does NOT restart that wait (37 times over five
        /// minutes, and it saved anyway). This does: eight of these, 8 s
        /// apart, and the slot's colors were not saved, both with the wheel
        /// on the slot and with it on a built-in sweep (SLOTHOLDTEST, owner's
        /// G PRO, 2026-11-29). It does not hold off the save of the selection
        /// itself after a real switch. Quiet: no drains, nothing logged on
        /// success. False when the wheel did not acknowledge the select.
        ///
        /// The wheel is asked which pattern it is on first (ReadSelection), and
        /// that is the one selected again. Re-selecting what we last wrote put
        /// the wheel back on it when the user had picked another pattern on
        /// the base meanwhile (audit, 2026-12-06). With no answer it falls
        /// back to the last known pattern, as it did before the read existed:
        /// holding the save off matters more than the rare pick that lands in
        /// the same moment a read goes unanswered.</summary>
        public bool ReassertSelection()
        {
            if (!_ready) return false;
            lock (_io)
            {
                if (!_ready) return false;
                int live = ReadSelectionLocked();
                // No answer: the last known pattern, as before reads existed.
                // Sending nothing let the wheel save an event color the hold-off
                // exists to keep out of its memory.
                int effect = live < 0 ? _knownSelection : live;
                if (effect < 1 || effect > 9) return false;
                try
                {
                    bool taken = ApplyEffectSwitch((byte)effect, _armed ? _level : 0, drain: false);
                    if (_armed) _sentLevel = _level;
                    return taken;
                }
                catch (Exception ex)
                {
                    _log($"[RPM-LED] pattern re-select failed: {ex.Message}");
                    NoteWriteFailureLocked(ex);
                    return false;
                }
            }
        }

        /// <summary>Rev level to 0 (LEDs off) and stop the keepalive so the
        /// rim returns to its profile idle state.</summary>
        public void TurnOff()
        {
            // Stop/capture UNDER the lock: Arm() writes _hbStop/_hbThread
            // under _io too, so doing this outside raced a concurrent
            // first-call Arm (ForceOff on the UI thread vs SetLevel on the
            // telemetry thread) and leaked the freshly started sender thread.
            Thread t;
            lock (_io)
            {
                _hbStop = true;
                t = _hbThread; _hbThread = null;
                if (_ready)
                {
                    // Level to 0 only. The pattern SELECTION is deliberately
                    // left exactly where it is: a pick is as real as using
                    // the base's own menu, and nothing here reverts it.
                    try { if (_armed) SendPair(0); }
                    catch (Exception ex)
                    {
                        _log($"[RPM-LED] TurnOff failed: {ex.Message}");
                        // The wheel has gone: say so, so the controller looks
                        // for it. This is usually the first write to find out
                        // (the gate closing as the wheel goes off), and it used
                        // to leave the channel reading ready on a dead handle.
                        NoteWriteFailureLocked(ex);
                    }
                }
                _level = 0;
                _sentLevel = -1;
                _armed = false;
            }
            // Join OUTSIDE _io: the sender's loop body takes _io, so joining
            // while holding it would deadlock against a tick already blocked
            // on the lock.
            try { t?.Join(300); } catch { }
        }

        public void Clear() => TurnOff();

        /// <summary>Stop the keepalive WITHOUT writing anything, leaving the strip
        /// showing whatever it currently shows.
        ///
        /// For the mode that owns a slot's colors but not the bar's level. Once
        /// armed, the sender resends the level pair every second forever, and in a
        /// game driving its own lights that is continuous traffic on the endpoint
        /// its force feedback shares, for a level that is not ours to set. TurnOff
        /// would stop it too, but only by writing a 0 that blanks the colors we
        /// just uploaded, so the two are not interchangeable.</summary>
        public void StopKeepAlive()
        {
            Thread t;
            lock (_io)
            {
                _hbStop = true;
                t = _hbThread; _hbThread = null;
                // _armed MUST clear with the thread. SetLevel only calls Arm() when
                // !_armed, so leaving it set would mean no sender thread and no
                // re-arm: every later SetLevel would update a field nothing reads,
                // and the eventual TurnOff would see _armed and blank the very
                // colors the slot write had just uploaded.
                //
                // _level is left alone on purpose. It is what the wheel is showing,
                // and nothing here changes that.
                _armed = false;
                _sentLevel = -1;
            }
            // Joined outside _io, same deadlock reasoning as TurnOff.
            try { t?.Join(300); } catch { }
        }

        // Callers build a 7-byte SHORT payload with r[0] as a placeholder report
        // id. Route it to the command stream: the G PRO uses its real 7-byte SHORT
        // collection (report 0x10); the G923 Xbox has none, so SHORT rides the
        // 20-byte LONG collection padded to 20B with report id 0x11.
        // Each of these clears the count of write timeouts in a row once its
        // write has gone out, so three timeouts far apart never add up to a
        // connection given up (NoteWriteFailureLocked).
        private void WriteShort(byte[] r)
        {
            r[0] = _cmdShortRepId;
            _cmdShort.Write(PadShort(r));
            _writeTimeouts = 0;
        }
        private void WriteLong(byte[] r)
        {
            if (_long != null) _long.Write(r); else _cmdShort.Write(r);
            _writeTimeouts = 0;
        }

        // The 0x807B slot config needs 32 parameter bytes, which only the 64-byte
        // VERY_LONG report can carry. Falls back to the LONG collection if the
        // wheel exposes no VERY_LONG one, where it will simply fail rather than
        // silently truncate the colors.
        private void WriteVeryLong(byte[] r)
        {
            if (_veryLong != null) _veryLong.Write(r);
            else if (_long != null) _long.Write(r);
            else _cmdShort.Write(r);
            _writeTimeouts = 0;
        }

        // Pad a SHORT (7-byte) payload up to the command stream's output length.
        // A no-op for the G PRO (LenShort == 7); pads to 20B for the G923 Xbox.
        private byte[] PadShort(byte[] r)
        {
            if (_cmdShortLen <= r.Length) return r;
            var padded = new byte[_cmdShortLen];
            Array.Copy(r, padded, r.Length);
            return padded;
        }

        public void Dispose()
        {
            try { TurnOff(); } catch { }
            lock (_io)
            {
                // Last chance for a brightness still owed (SimHub closing while
                // DARKWRITETEST could not confirm it back).
                if (_brightnessOwed >= 0 && _ready) RestoreOwedBrightnessLocked();
                foreach (var s in new[] { _short, _long, _veryLong })
                {
                    if (s == null) continue;
                    try { s.Dispose(); } catch { }
                }
                ClearStreams();
                _ready = false;
            }
        }
    }
}
