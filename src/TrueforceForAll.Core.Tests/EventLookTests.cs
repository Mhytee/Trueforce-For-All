// Event looks: what the strip shows for the redline and the pit limiter.
//
// Two things are pinned here. The order a look is chosen in, because the owner
// settled it case by case (2026-11-29) and it is easy to get subtly wrong:
// matched car data beats a link on the showing pattern, but only while car
// matching is on. And the timing rules that keep slot writes down, because the
// wheel's slot memory has an endurance nobody outside Logitech knows.

using System.IO;
using System.Linq;
using TrueforceForAll.Core;
using TrueforceForAll.Plugin;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    /// <summary>Flags on the rev lights: which ones, which comes first, and
    /// what each looks like (owner, 2026-11-29: yellow, white, the meatball
    /// and the checkered flag; blue and green left out).</summary>
    public class EventFlagTests
    {
        private static bool Lit(byte[] rgb, int led)
            => rgb[led * 3] != 0 || rgb[led * 3 + 1] != 0 || rgb[led * 3 + 2] != 0;

        [Fact]
        public void YellowAndWhiteFillTheWholeBar()
        {
            var yellow = EventFlagRules.Picture(EventFlag.Yellow, 0);
            var white = EventFlagRules.Picture(EventFlag.White, 0);
            Assert.Equal(WheelLedChannel.LedCount * 3, yellow.Length);
            for (int i = 0; i < WheelLedChannel.LedCount; i++)
            {
                Assert.Equal(new byte[] { 0xFF, 0xFF, 0x00 }, yellow.Skip(i * 3).Take(3).ToArray());
                Assert.Equal(new byte[] { 0xFF, 0xFF, 0xFF }, white.Skip(i * 3).Take(3).ToArray());
            }
        }

        [Fact]
        public void TheMeatballIsEveryOtherLedOrangeWithTheRestDark()
        {
            // The flag is black with an orange disc, so half the bar stays
            // dark; a solid orange bar would read as a slow yellow.
            var rgb = EventFlagRules.Picture(EventFlag.Meatball, 0);
            for (int i = 0; i < WheelLedChannel.LedCount; i++)
            {
                if (i % 2 == 0)
                {
                    Assert.Equal(0xFF, rgb[i * 3]);
                    Assert.InRange(rgb[i * 3 + 1], (byte)0x40, (byte)0xC0);   // orange: some green, well short of yellow
                    Assert.Equal(0x00, rgb[i * 3 + 2]);
                }
                else Assert.False(Lit(rgb, i));
            }
            // It flashes in place: one picture, not two.
            Assert.False(EventFlagRules.TwoFrames(EventFlag.Meatball));
        }

        [Fact]
        public void TheCheckeredFlagsTwoFramesAreEachOthersOpposite()
        {
            Assert.True(EventFlagRules.TwoFrames(EventFlag.Checkered));
            var a = EventFlagRules.Picture(EventFlag.Checkered, 0);
            var b = EventFlagRules.Picture(EventFlag.Checkered, 1);
            for (int i = 0; i < WheelLedChannel.LedCount; i++)
            {
                Assert.NotEqual(Lit(a, i), Lit(b, i));
                Assert.Equal(i % 2 == 0, Lit(a, i));
            }
            // A third frame is the first again.
            Assert.Equal(a, EventFlagRules.Picture(EventFlag.Checkered, 2));
        }

        [Fact]
        public void OnlyTheCheckeredFlagHasTwoFrames()
        {
            Assert.False(EventFlagRules.TwoFrames(EventFlag.Yellow));
            Assert.False(EventFlagRules.TwoFrames(EventFlag.White));
        }

        [Fact]
        public void WhenSeveralComeOutTogetherTheUrgentOneShows()
        {
            var all = EventFlag.Yellow | EventFlag.White | EventFlag.Meatball | EventFlag.Checkered;
            Assert.Equal(EventFlag.Yellow, EventFlagRules.First(all));
            Assert.Equal(EventFlag.Meatball, EventFlagRules.First(all & ~EventFlag.Yellow));
            Assert.Equal(EventFlag.White, EventFlagRules.First(EventFlag.White | EventFlag.Checkered));
            Assert.Equal(EventFlag.Checkered, EventFlagRules.First(EventFlag.Checkered));
            Assert.Equal(EventFlag.None, EventFlagRules.First(EventFlag.None));
        }

        [Fact]
        public void AFlagSwapsNoFasterThanTheTwoFrameFloor()
        {
            // The checkered flag rewrites the slot on every swap, like any
            // two-frame look, so its state time has to respect the same floor.
            Assert.True(EventFlagRules.StateMs >= EventLookRules.SwapFloorMs);
            Assert.Equal(EventFlagRules.StateMs, EventLookRules.SwapMs(EventFlagRules.StateMs));
            // Three seconds of it is a bounded number of writes.
            Assert.True(EventFlagRules.ShowMs / EventFlagRules.StateMs <= 12);
        }
    }

    /// <summary>The undo history behind the pattern and look editors.</summary>
    public class EditHistoryTests
    {
        [Fact]
        public void UndoWalksBackThroughEachRecordedState()
        {
            var h = new EditHistory<string>();
            h.Record("a");          // before the edit that made it "b"
            h.Record("b");          // before the edit that made it "c"
            string to;
            Assert.True(h.TryUndo("c", out to)); Assert.Equal("b", to);
            Assert.True(h.TryUndo("b", out to)); Assert.Equal("a", to);
            Assert.False(h.TryUndo("a", out to));
            Assert.False(h.CanUndo);
        }

        [Fact]
        public void RedoBringsBackWhatWasUndone()
        {
            var h = new EditHistory<string>();
            h.Record("a"); h.Record("b");
            string to;
            h.TryUndo("c", out to);
            h.TryUndo("b", out to);
            Assert.True(h.TryRedo("a", out to)); Assert.Equal("b", to);
            Assert.True(h.TryRedo("b", out to)); Assert.Equal("c", to);
            Assert.False(h.CanRedo);
        }

        [Fact]
        public void AFreshEditEndsTheChanceToRedo()
        {
            var h = new EditHistory<string>();
            h.Record("a");
            string to;
            h.TryUndo("b", out to);
            Assert.True(h.CanRedo);
            h.Record("a");          // a new edit from the undone state
            Assert.False(h.CanRedo);
        }

        [Fact]
        public void AnActionThatChangedNothingIsNotAStep()
        {
            // Committing the hex box without changing it records the state
            // and then leaves it as it was. Undo must skip that, not appear
            // to do nothing.
            var h = new EditHistory<string>();
            h.Record("a");          // real edit: a -> b
            h.Record("b");          // no-op: still b afterwards
            string to;
            Assert.True(h.TryUndo("b", out to));
            Assert.Equal("a", to);
        }

        [Fact]
        public void TheSameStateIsNotRecordedTwiceInARow()
        {
            var h = new EditHistory<string>();
            h.Record("a"); h.Record("a"); h.Record("a");
            string to;
            Assert.True(h.TryUndo("b", out to));
            Assert.False(h.CanUndo);
        }

        [Fact]
        public void OnlyTheNewestStepsAreKept()
        {
            var h = new EditHistory<int>(cap: 3);
            for (int i = 0; i < 10; i++) h.Record(i);
            int to;
            Assert.True(h.TryUndo(10, out to)); Assert.Equal(9, to);
            Assert.True(h.TryUndo(9, out to)); Assert.Equal(8, to);
            Assert.True(h.TryUndo(8, out to)); Assert.Equal(7, to);
            Assert.False(h.TryUndo(7, out to));
        }
    }

    public class EventLookTests
    {
        // ---------------- the hold-off ----------------

        [Fact]
        public void TheHoldOffComesTwiceInsideTheShortestQuietThatCouldSave()
        {
            // Measured on the wheel: 16 s of quiet did not save, 27 s did. One
            // refresh lost or late must still leave another inside 16 s.
            Assert.True(EventLookRules.HoldOffMs * 2 <= EventLookRules.SaveQuietLoMs);
            Assert.True(EventLookRules.SaveQuietLoMs < EventLookRules.SaveQuietHiMs);
        }

        // ---------------- retuned shipped looks ----------------

        [Fact]
        public void AShippedLookNobodyEditedFollowsItsRetune()
        {
            // The light blue shipped as cornflower, which an LED shows as
            // nearly white, and the pit limiter looks shipped at 400 ms a
            // state, which read as slow (owner, on the wheel, 2026-11-29).
            var lib = new LightPatternLibrary();
            lib.Looks.Add(new LightLook
            {
                Id = "rl-lightblue", Kind = LightLook.KindRedline, Name = "Light blue flash",
                RgbHex = LightLook.SolidHex(0x64, 0x95, 0xED), BlinkMs = 185, Origin = "builtin",
            });
            lib.Looks.Add(new LightLook
            {
                Id = "pit-white", Kind = LightLook.KindPit, Name = "White flash",
                RgbHex = LightLook.SolidHex(0xFF, 0xFF, 0xFF), BlinkMs = 400, Origin = "builtin",
            });

            Assert.Equal(2, LightPatternStore.RetuneBuiltinLooks(lib));
            Assert.NotEqual(LightLook.SolidHex(0x64, 0x95, 0xED), lib.Looks[0].RgbHex);
            Assert.Equal(LightPatternStore.PitStateMs, lib.Looks[1].BlinkMs);
            // Doing it again changes nothing.
            Assert.Equal(0, LightPatternStore.RetuneBuiltinLooks(lib));
        }

        [Fact]
        public void AShippedLookTheUserChangedIsLeftAlone()
        {
            var lib = new LightPatternLibrary();
            lib.Looks.Add(new LightLook
            {
                Id = "pit-white", Kind = LightLook.KindPit, Name = "White flash",
                RgbHex = LightLook.SolidHex(0xFF, 0xFF, 0xFF), BlinkMs = 550, Origin = "builtin",   // their own timing
            });
            lib.Looks.Add(new LightLook
            {
                Id = "rl-lightblue", Kind = LightLook.KindRedline, Name = "Light blue flash",
                RgbHex = LightLook.SolidHex(0x10, 0x20, 0x30), BlinkMs = 185, Origin = "builtin",   // their own color
            });

            Assert.Equal(0, LightPatternStore.RetuneBuiltinLooks(lib));
            Assert.Equal(550, lib.Looks[0].BlinkMs);
            Assert.Equal(LightLook.SolidHex(0x10, 0x20, 0x30), lib.Looks[1].RgbHex);
        }

        [Fact]
        public void TheShippedLightBlueIsBlueEnoughForAnLed()
        {
            // Blue has to lead clearly, or the LED mixes it toward white.
            var look = LightPatternStore.BuiltinLooks.First(b => b.Id == "rl-lightblue");
            var rgb = LightSlotBackupStore.FromHex(look.Hex);
            Assert.True(rgb[2] >= 0xF0);
            Assert.True(rgb[0] <= 0x40, "too much red reads as white on the wheel");
            Assert.True(rgb[1] <= 0x90, "too much green reads as white on the wheel");
        }

        // ---------------- the two answers that are not looks ----------------

        [Fact]
        public void NothingChosenHandsTheChoiceOn()
        {
            Assert.Equal(EventPick.None, EventLookRules.Classify(null, LightLook.KindRedline, false));
            Assert.Equal(EventPick.None, EventLookRules.Classify("", LightLook.KindPit, false));
        }

        [Fact]
        public void ThePatternsOwnColorsIsAnAnswerForBothEvents()
        {
            // The owner's case: a default look is set, and one pattern should
            // still flash in its own colors. That only works if this ends the
            // search instead of falling through to the default.
            Assert.Equal(EventPick.OwnColors, EventLookRules.Classify(LightLook.OwnColorsId, LightLook.KindRedline, false));
            Assert.Equal(EventPick.OwnColors, EventLookRules.Classify(LightLook.OwnColorsId, LightLook.KindPit, false));
        }

        [Fact]
        public void OffIsAPitLimiterAnswerOnly()
        {
            Assert.Equal(EventPick.Off, EventLookRules.Classify(LightLook.OffId, LightLook.KindPit, false));
            Assert.Equal(EventPick.None, EventLookRules.Classify(LightLook.OffId, LightLook.KindRedline, false));
        }

        [Fact]
        public void AnIdForALookThatIsGoneIsNoChoiceAtAll()
        {
            Assert.Equal(EventPick.Look, EventLookRules.Classify("rl-blue", LightLook.KindRedline, lookExists: true));
            Assert.Equal(EventPick.None, EventLookRules.Classify("deleted-look", LightLook.KindRedline, lookExists: false));
        }

        [Fact]
        public void APatternsOwnAnswerBeatsTheDefaultLook()
        {
            // The answer counts as a link, so the order stops at it.
            bool link = EventLookRules.Classify(LightLook.OwnColorsId, LightLook.KindRedline, false) != EventPick.None;
            Assert.Equal(EventLookSource.PatternLink,
                EventLookRules.Resolve(matching: false, perCarEntry: false, carDataLook: false,
                                       patternLink: link, defaultLook: true));
        }

        [Fact]
        public void TheOwnColorsFlashIsNotSlowerThanTheSwapFloor()
        {
            Assert.True(EventLookRules.OwnFlashMs >= EventLookRules.SwapFloorMs);
        }

        // ---------------- which look wins ----------------

        [Fact]
        public void WithMatchingOnTheUsersCarEntryBeatsEverything()
        {
            Assert.Equal(EventLookSource.PerCar,
                EventLookRules.Resolve(matching: true, perCarEntry: true, carDataLook: true,
                                       patternLink: true, defaultLook: true));
        }

        [Fact]
        public void WithMatchingOnCarDataBeatsALinkOnTheShowingPattern()
        {
            // The owner's explicit call: "i want cars with a matched redline or
            // pit limiter look to use that matched data if i have matching
            // enabled. even if the pattern borrowed has a link on it".
            Assert.Equal(EventLookSource.CarData,
                EventLookRules.Resolve(matching: true, perCarEntry: false, carDataLook: true,
                                       patternLink: true, defaultLook: true));
        }

        [Fact]
        public void WithMatchingOffNothingAboutTheCarIsConsulted()
        {
            // Including the user's own entry for the car: turning matching off
            // is a clean switch from accurate to personal.
            Assert.Equal(EventLookSource.PatternLink,
                EventLookRules.Resolve(matching: false, perCarEntry: true, carDataLook: true,
                                       patternLink: true, defaultLook: true));
            Assert.Equal(EventLookSource.Default,
                EventLookRules.Resolve(matching: false, perCarEntry: true, carDataLook: true,
                                       patternLink: false, defaultLook: true));
        }

        [Fact]
        public void ACarWithNoMatchFallsThroughToTheLinkThenTheDefault()
        {
            Assert.Equal(EventLookSource.PatternLink,
                EventLookRules.Resolve(true, false, false, patternLink: true, defaultLook: true));
            Assert.Equal(EventLookSource.Default,
                EventLookRules.Resolve(true, false, false, patternLink: false, defaultLook: true));
        }

        [Fact]
        public void NothingSetMeansNothingChanges()
        {
            // None is the behavior from before looks existed: the bar flashes
            // in its own colors. Nobody who upgrades is moved off it.
            Assert.Equal(EventLookSource.None, EventLookRules.Resolve(true, false, false, false, false));
            Assert.Equal(EventLookSource.None, EventLookRules.Resolve(false, false, false, false, false));
        }

        // ---------------- what a look shows, when ----------------

        [Fact]
        public void ASteadyLookStaysLitOnItsOneFrame()
        {
            foreach (long t in new long[] { 0, 1, 500, 60_000 })
            {
                int frame; bool lit;
                EventLookRules.FrameAt(twoFrames: false, blinkMs: 0, elapsedMs: t, out frame, out lit);
                Assert.Equal(0, frame);
                Assert.True(lit);
            }
        }

        [Fact]
        public void AFlashingLookStartsLitAndAlternates()
        {
            int frame; bool lit;
            EventLookRules.FrameAt(false, 400, 0, out frame, out lit);    Assert.True(lit);
            EventLookRules.FrameAt(false, 400, 399, out frame, out lit);  Assert.True(lit);
            EventLookRules.FrameAt(false, 400, 400, out frame, out lit);  Assert.False(lit);
            EventLookRules.FrameAt(false, 400, 800, out frame, out lit);  Assert.True(lit);
            Assert.Equal(0, frame);
        }

        [Fact]
        public void ATwoFrameLookStaysLitAndTradesFrames()
        {
            int frame; bool lit;
            EventLookRules.FrameAt(true, 400, 0, out frame, out lit);    Assert.Equal(0, frame); Assert.True(lit);
            EventLookRules.FrameAt(true, 400, 400, out frame, out lit);  Assert.Equal(1, frame); Assert.True(lit);
            EventLookRules.FrameAt(true, 400, 800, out frame, out lit);  Assert.Equal(0, frame); Assert.True(lit);
        }

        [Theory]
        [InlineData(50, 250)]     // asked for faster than the floor: held to it
        [InlineData(100, 250)]
        [InlineData(250, 250)]
        [InlineData(400, 400)]
        [InlineData(0, EventLookRules.DefaultSwapMs)]      // names no time: the default
        public void ASwapNeverRunsFasterThanTheFloor(int asked, int expected)
        {
            // Every swap is a slot rewrite, so the floor holds whatever the
            // look says (owner, 2026-11-29).
            Assert.Equal(expected, EventLookRules.SwapMs(asked));

            int frame; bool lit;
            EventLookRules.FrameAt(true, asked, expected - 1, out frame, out lit);
            Assert.Equal(0, frame);
            EventLookRules.FrameAt(true, asked, expected, out frame, out lit);
            Assert.Equal(1, frame);
        }

        // ---------------- keeping writes down ----------------

        [Fact]
        public void ABlinkingRedlineWritesItsColorAtTheStartOfItsDarkState()
        {
            // The flash opens dark. The color write waits only for the dark
            // level to get out first, so the flash itself is never delayed and
            // the first lit state comes up in the color (owner, 2026-12-10: as
            // responsive as possible). It used to wait for most of the blink.
            Assert.Equal(EventLookRules.RedlineLeadMs, EventLookRules.RedlineDwellMs(blinks: true, stateMs: 185));
            Assert.Equal(EventLookRules.RedlineLeadMs, EventLookRules.RedlineDwellMs(true, 300));
            // A blink too short for that still leaves the write its last 25 ms.
            Assert.Equal(25, EventLookRules.RedlineDwellMs(true, 50));
            Assert.Equal(0, EventLookRules.RedlineDwellMs(true, 20));     // never negative
        }

        [Fact]
        public void TheWriteAndOneMissedAnswerStillFitInsideTheDarkState()
        {
            // The slot read and write at the start of an event take about
            // 20 ms; any one answer the wheel does not give (the read's, the
            // select's, the upload's, the refresh's) costs one 80 ms window.
            // Both have to be over before the shipped looks' first lit state at
            // 185 ms, or that state comes up late. (The once-a-second check of
            // which pattern the wheel is on still waits two windows, and is
            // not asked again for 30 s after a miss.)
            int start = EventLookRules.RedlineDwellMs(true, 185);
            Assert.True(start + 20 + 80 <= 185);
        }

        [Fact]
        public void TheColorWriteStartsBehindTheFlashGoingDark()
        {
            // The level writer sends a flash edge at once, or 20 ms behind its
            // last write. The color write must not get to the wheel first, or
            // a missed answer would hold the bar lit at the redline.
            Assert.True(EventLookRules.RedlineLeadMs > 20);
        }

        [Fact]
        public void ASteadyRedlineGetsItsColorAtOnce()
        {
            // No flash to wait for: the color is the whole signal.
            Assert.Equal(0, EventLookRules.RedlineDwellMs(blinks: false, stateMs: 185));
            Assert.Equal(0, EventLookRules.RedlineDwellMs(false, 0));
        }

        // ---------------- on and off ----------------

        private sealed class HoldState
        {
            public long OnSince, OffSince, ActiveSince; public bool Active;
            public void Step(bool on, long now, int dwell, int release, bool bridge)
                => EventLookRules.Hold(on, now, dwell, release, ref OnSince, ref OffSince, ref Active, ref ActiveSince, bridge);
        }

        [Fact]
        public void ASteadySignalComesOnAfterTheDwellAndGoesOffAfterTheRelease()
        {
            foreach (bool bridge in new[] { false, true })
            {
                var h = new HoldState();
                h.Step(true, 1000, 75, 100, bridge); Assert.False(h.Active);
                h.Step(true, 1074, 75, 100, bridge); Assert.False(h.Active);
                h.Step(true, 1075, 75, 100, bridge); Assert.True(h.Active);
                Assert.Equal(1075, h.ActiveSince);
                h.Step(false, 1200, 75, 100, bridge); Assert.True(h.Active);
                h.Step(false, 1299, 75, 100, bridge); Assert.True(h.Active);
                h.Step(false, 1300, 75, 100, bridge); Assert.False(h.Active);
            }
        }

        [Fact]
        public void ALimiterThatBouncesStillGetsItsColor()
        {
            // On for 40 ms, off for 30 ms, over and over: no single burst is as
            // long as the dwell. Counted from scratch at each cut the color
            // never came on; counted across the gaps it is on by the third burst.
            var plain = new HoldState(); var bridged = new HoldState();
            bool plainEver = false, bridgedEver = false;
            for (long t = 1000; t < 2000; t += 10)
            {
                bool on = (t - 1000) % 70 < 40;
                plain.Step(on, t, 75, 100, false); bridged.Step(on, t, 75, 100, true);
                plainEver |= plain.Active; bridgedEver |= bridged.Active;
                if (t >= 1200) Assert.True(bridged.Active);     // and it stays on through the cuts
            }
            Assert.False(plainEver);
            Assert.True(bridgedEver);
        }

        [Fact]
        public void AShiftEndsTheRedlineColorButALimiterCutDoesNot()
        {
            // A cut dips the revs a few percent; an upshift drops them a fifth
            // or more. Only the second is the redline over for certain.
            Assert.False(EventLookRules.RevsLeftRedline(7370, 7600));
            Assert.True(EventLookRules.RevsLeftRedline(5600, 7600));
            // Unknown revs on either frame: no opinion, the release decides.
            Assert.False(EventLookRules.RevsLeftRedline(double.NaN, 7600));
            Assert.False(EventLookRules.RevsLeftRedline(5600, double.NaN));
        }

        [Fact]
        public void AZeroReleaseEndsTheColorOnTheFrameTheRevsDrop()
        {
            // What the redline color gets on a shift: it used to wait out the
            // release and show on the one or two LEDs lit after the upshift
            // (owner, 2026-12-20).
            var h = new HoldState();
            h.Step(true, 1000, 30, 100, true);
            h.Step(true, 1030, 30, 100, true); Assert.True(h.Active);
            h.Step(false, 1040, 30, 0, true); Assert.False(h.Active);
        }

        [Fact]
        public void ATouchThatIsNotFollowedUpIsForgotten()
        {
            // One frame at the redline, then nothing for longer than the
            // release: the count starts over, so a touch a second later does
            // not inherit it.
            var h = new HoldState();
            h.Step(true, 1000, 75, 100, true);
            for (long t = 1010; t <= 1200; t += 10) h.Step(false, t, 75, 100, true);
            Assert.False(h.Active);
            h.Step(true, 2000, 75, 100, true); Assert.False(h.Active);
            h.Step(true, 2074, 75, 100, true); Assert.False(h.Active);
            h.Step(true, 2075, 75, 100, true); Assert.True(h.Active);
        }

        [Fact]
        public void WithoutBridgingAFlickerStartsTheCountOver()
        {
            // The pit limiter keeps this: a flicker of the flag is not a pit stop.
            var h = new HoldState();
            h.Step(true, 1000, 200, 200, false);
            h.Step(true, 1150, 200, 200, false);
            h.Step(false, 1160, 200, 200, false);
            h.Step(true, 1170, 200, 200, false);
            h.Step(true, 1300, 200, 200, false);
            Assert.False(h.Active);                 // 130 ms since the flicker, not 300 since the start
            h.Step(true, 1370, 200, 200, false);
            Assert.True(h.Active);
        }

        // ---------------- the bank ----------------

        [Fact]
        public void TheShippedLooksAreAddedOnceAndSetNoDefault()
        {
            var lib = new LightPatternLibrary();
            int added = LightPatternStore.AddBuiltinLooks(lib);
            Assert.Equal(LightPatternStore.BuiltinLooks.Length, added);
            Assert.True(lib.LooksSeeded);
            // Gaining looks changes nothing until the user picks one.
            Assert.Null(lib.DefaultRedlineLookId);
            Assert.Null(lib.DefaultPitLookId);

            // A look the user deletes stays deleted.
            Assert.True(LightPatternStore.RemoveLook(lib, "rl-blue"));
            Assert.Equal(0, LightPatternStore.AddBuiltinLooks(lib));
            Assert.Null(LightPatternStore.FindLook(lib, "rl-blue"));
        }

        [Fact]
        public void EveryShippedLookIsTenLedsPerFrame()
        {
            foreach (var b in LightPatternStore.BuiltinLooks)
            {
                Assert.Equal(WheelLedChannel.LedCount * 6, b.Hex.Length);
                Assert.NotNull(LightSlotBackupStore.FromHex(b.Hex));
                if (b.Hex2 != null)
                {
                    Assert.Equal(WheelLedChannel.LedCount * 6, b.Hex2.Length);
                    Assert.NotEqual(b.Hex, b.Hex2);     // two frames that are one picture would rewrite for nothing
                }
                Assert.True(b.Kind == LightLook.KindRedline || b.Kind == LightLook.KindPit);
            }
            // Ids are what links and per-car entries hold, so they must not collide.
            Assert.Equal(LightPatternStore.BuiltinLooks.Length,
                         LightPatternStore.BuiltinLooks.Select(b => b.Id).Distinct().Count());
        }

        [Fact]
        public void RemovingALookClearsEverythingThatPointedAtIt()
        {
            var lib = new LightPatternLibrary();
            LightPatternStore.AddBuiltinLooks(lib);
            var p = LightPatternStore.Add(lib, "Ice", 3, new byte[30], "user");
            p.RedlineLookId = "rl-blue";
            p.PitLookId = "pit-white";
            lib.DefaultRedlineLookId = "rl-blue";
            lib.DefaultPitLookId = "pit-pink";

            Assert.True(LightPatternStore.RemoveLook(lib, "rl-blue"));

            Assert.Null(p.RedlineLookId);
            Assert.Null(lib.DefaultRedlineLookId);
            // Untouched: they pointed elsewhere.
            Assert.Equal("pit-white", p.PitLookId);
            Assert.Equal("pit-pink", lib.DefaultPitLookId);
        }

        [Fact]
        public void LooksNeverCountAsPatterns()
        {
            // A pattern's list position is where it lives on the wheel. Looks
            // sit in their own list, so adding them must not move a pattern
            // into or out of a slot.
            var lib = new LightPatternLibrary();
            LightPatternStore.AddBuiltins(lib);
            var slotsBefore = lib.Patterns.Select(x => x.Slot).ToArray();
            int patternsBefore = lib.Patterns.Count;

            LightPatternStore.AddBuiltinLooks(lib);
            LightPatternStore.AddLook(lib, LightLook.KindRedline, "Mine", LightLook.SolidHex(1, 2, 3), null, 185, "user");

            Assert.Equal(patternsBefore, lib.Patterns.Count);
            Assert.Equal(slotsBefore, lib.Patterns.Select(x => x.Slot).ToArray());
        }

        [Fact]
        public void LookNamesAreUniqueWithinAKind()
        {
            var lib = new LightPatternLibrary();
            var a = LightPatternStore.AddLook(lib, LightLook.KindRedline, "Blue", LightLook.SolidHex(0, 0, 255), null, 185, "user");
            var b = LightPatternStore.AddLook(lib, LightLook.KindRedline, "Blue", LightLook.SolidHex(0, 0, 255), null, 185, "user");
            var c = LightPatternStore.AddLook(lib, LightLook.KindPit, "Blue", LightLook.SolidHex(0, 0, 255), null, 400, "user");
            Assert.Equal("Blue", a.Name);
            Assert.Equal("Blue (2)", b.Name);
            Assert.Equal("Blue", c.Name);       // a different kind is a different list
        }

        [Fact]
        public void LooksAndLinksSurviveTheFile()
        {
            string path = Path.Combine(Path.GetTempPath(), "tf4all-looks-" + Path.GetRandomFileName() + ".json");
            try
            {
                var store = new LightPatternStore(path);
                var lib = new LightPatternLibrary();
                LightPatternStore.AddBuiltinLooks(lib);
                var p = LightPatternStore.Add(lib, "Ice", 3, new byte[30], "user");
                p.RedlineLookId = "rl-skyblue";
                lib.DefaultPitLookId = "pit-stripes";
                store.Save(lib);

                var back = store.Load();
                Assert.Equal(lib.Looks.Count, back.Looks.Count);
                Assert.True(back.LooksSeeded);
                Assert.Equal("rl-skyblue", back.Patterns.Single().RedlineLookId);
                Assert.Equal("pit-stripes", back.DefaultPitLookId);
                var stripes = LightPatternStore.FindLook(back, "pit-stripes");
                Assert.True(stripes.HasSecondFrame);
                Assert.Equal(LightPatternStore.PitStateMs, stripes.BlinkMs);
            }
            finally { try { File.Delete(path); } catch { } }
        }

        [Fact]
        public void ALibraryFromBeforeLooksLoadsWithAnEmptyBank()
        {
            string path = Path.Combine(Path.GetTempPath(), "tf4all-looks-" + Path.GetRandomFileName() + ".json");
            try
            {
                File.WriteAllText(path, "{\"Version\":2,\"Patterns\":[],\"Looks\":null}");
                var lib = new LightPatternStore(path).Load();
                Assert.NotNull(lib.Looks);
                Assert.Empty(lib.Looks);
                Assert.False(lib.LooksSeeded);
            }
            finally { try { File.Delete(path); } catch { } }
        }

        // ---- the pit look parked (owner, 2026-12-08)

        private static (int frame, bool lit) Park(PitParkHold h, long now, double kmh, int frame, bool lit = true)
        {
            h.Step(now, kmh, frame, lit, out int f, out bool l);
            return (f, l);
        }

        [Fact]
        public void APitStopStillSwaps()
        {
            // "not immediately": stopped for a tyre change, the look keeps going.
            var h = new PitParkHold();
            Park(h, 0, 0, 0);
            Assert.Equal(1, Park(h, PitParkHold.HoldAfterMs - 1, 0, 1).frame);
            Assert.False(h.Held);
        }

        [Fact]
        public void ParkedForAWhileHoldsThePictureShowing()
        {
            // Nine minutes in the pits rewrote the slot about 1,900 times.
            var h = new PitParkHold();
            Park(h, 0, 0.3, 0);
            Assert.Equal(1, Park(h, PitParkHold.HoldAfterMs, 0.3, 1).frame);
            Assert.True(h.Held);
            Assert.Equal(1, Park(h, PitParkHold.HoldAfterMs + 300, 0.3, 0).frame);
            Assert.Equal(1, Park(h, PitParkHold.HoldAfterMs + 600, 0.3, 1).frame);
        }

        [Fact]
        public void MovingAgainResumesTheSwap()
        {
            var h = new PitParkHold();
            Park(h, 0, 0, 0);
            Park(h, PitParkHold.HoldAfterMs, 0, 1);
            Assert.Equal(0, Park(h, PitParkHold.HoldAfterMs + 300, 40, 0).frame);
            Assert.False(h.Held);
            // and the wait starts again from nothing
            Park(h, PitParkHold.HoldAfterMs + 600, 0, 1);
            Assert.False(h.Held);
        }

        [Fact]
        public void ACrawlDownThePitLaneIsMoving()
        {
            var h = new PitParkHold();
            for (long t = 0; t <= 2 * PitParkHold.HoldAfterMs; t += 1000) Park(h, t, 15, (int)(t / 300 % 2));
            Assert.False(h.Held);
        }

        [Fact]
        public void AFlashingLookHoldsLit()
        {
            var h = new PitParkHold();
            Park(h, 0, 0, 0, lit: true);
            Park(h, PitParkHold.HoldAfterMs, 0, 0, lit: true);
            Assert.True(Park(h, PitParkHold.HoldAfterMs + 300, 0, 0, lit: false).lit);
        }

        [Fact]
        public void ASpeedTheGameDoesNotReportNeverHolds()
        {
            var h = new PitParkHold();
            for (long t = 0; t <= 2 * PitParkHold.HoldAfterMs; t += 1000) Park(h, t, double.NaN, 0);
            Assert.False(h.Held);
        }

        [Fact]
        public void TheNextPitStopStartsFromMoving()
        {
            var h = new PitParkHold();
            Park(h, 0, 0, 0);
            Park(h, PitParkHold.HoldAfterMs, 0, 0);
            h.Reset();
            Park(h, PitParkHold.HoldAfterMs + 1000, 0, 1);
            Assert.False(h.Held);
        }
    }
}
