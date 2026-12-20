Test-button clips
=================

Each .csv here is a few seconds of recorded telemetry that an effect's Test
button replays through the effect's real OnTelemetry (EngineLoop.StartClipTest,
EffectClipTest). The file name is the effect's class name, and that is the whole
registration: drop in SomeEffect.csv and SomeEffect's Test button uses it. The
clips are embedded in TrueforceForAll.Engine.dll. An effect with no clip keeps
its synthetic TestPlay.

Cutting a clip
--------------

1. Record: type the CAPTURE access code, drive the moment, type it again. The
   file lands in Documents\TrueforceForAll.
2. Find the window:
     dotnet run --project tools/FixturePrep -- info capture.csv
3. Cut it, keeping only the columns the effect reads (t_us is always kept, and
   a per-tire quad is named without its _fl/_fr/_rl/_rr suffix):
     dotnet run --project tools/FixturePrep -- clip capture.csv src/TrueforceForAll.Engine/TestClips/SomeEffect.csv 12.5 15.0 --keep speed_kmh,rpm,max_rpm,throttle,gear,wheel_slip
   To repeat a moment, add --then 20.1-21.1,24.3-25.3: each extra window is
   joined straight after the one before.
4. Check that the effect speaks, and when:
     dotnet run --project tools/FixturePrep -- audition src/TrueforceForAll.Engine/TestClips/SomeEffect.csv SomeEffect
   Add Property=value to try a slider (Sensitivity=0.18), and --realtime for an
   effect that times a hold on the wall clock (the redline buzz).
5. dotnet test src/TrueforceForAll.Core.Tests. EffectClipTestTests plays every
   clip here and fails one that leaves its effect silent.

What makes a good clip
----------------------

- One clear moment, 1 to 4.5 seconds. The button should answer at once: start
  the window no more than about 150 ms before the effect first speaks.
- A strong version of the event. The user's thresholds are live during the
  test, so a marginal slide plays as silence for anyone running a low
  sensitivity.
- Only the columns the effect reads. Never num_cyl: the engine layout is the
  user's, and the player strips it anyway.
- Revs are replayed relative to the clip's max_rpm and mapped onto the live
  car's when one is known, so keep max_rpm in any clip that carries rpm.

The clips
---------

Eight are cut from the two Forza Motorsport parity fixtures in
src/TrueforceForAll.Core.Tests/Fixtures, with the same base columns
(speed_kmh,rpm,max_rpm,throttle,gear) plus the ones listed. One is cut from
an owner capture (Cut from owner captures, below), and four more are written
by hand (Hand-written clips, below).

  EnginePulseEffect   fm8-limit-wall  3.3-7.6     (base only)
      Full-throttle pull through 3rd and 4th: revs climb, drop on the shift,
      climb again.
  GearShiftEffect     fm8-limit-wall  2.88-3.88 + 4.87-5.87 + 7.57-8.57
                                      (base only)
      One thud a second for three seconds (owner call 2026-11-29: one shift
      thud is the test, repeated). Three full-throttle upshifts from one
      pull, 2nd to 3rd, 3rd to 4th, 4th to 5th, joined end to end with
      --then so each window's shift lands 0.2 s in. The gear carries
      straight across each join, so the joins themselves fire nothing.
  RevLimiterEffect    fm8-limit-wall  28.2-31.5   (base only)
      Wheelspin launch held against the limiter through 1st, 2nd and 3rd.
  TractionLossEffect  fm8-mixed       4.7-7.2     + wheel_slip
      Rear steps out under power, a big slide, then it grips again.
  AxleSlipEffect      fm8-limit-wall  14.8-18.0   + accel_sway, slip_ratio,
                                                    combined, susp_m, wheel_rot
      Power oversteer out of a corner: rear first, then both axles working.
  KerbThumpEffect     fm8-limit-wall  18.1-19.0   + on_strip
      Four wheel contacts along a curb at 145 km/h.
  LockupJudderEffect  fm8-limit-wall  10.8-14.1   + slip_ratio
      Fronts locked from 255 km/h down to 80.
  RoadBumpsEffect     fm8-limit-wall  19.5-21.8   + accel_heave, surface_rumble
      Rough curb surface, then the jolt of dropping off it. The surface
      texture half is Forza's channel. With a Forza title active the player
      passes it through and the effect's own "Surface texture" tick box
      decides whether it plays, as on track (owner call 2026-11-11). With
      any other game it is left out, because the Surface texture controls
      are hidden there (owner call 2026-11-29). The owner first judged the
      clip poor with iRacing active; once the texture was left out there
      it felt right, so it stays (2026-11-29).

Those fixtures were recorded before the Forza source learned this title's gear
numbering, so their gear column reads one low (1st as N) and shows the neutral
each shift passes through as 10. Every clip above was cut with
  --gears N=1,1=2,2=3,3=4,4=5,10=hold
which relabels it to what the source emits today. A new recording needs no
--gears.

Cut from owner captures
-----------------------

  EngineBrakeEffect   ffb_capture_20261220_135941 (American Truck
                      Simulator)  547.55-550.82
                      + engine_brake (base columns, no --gears)
      Engine brake on and throttle released in 16th gear, slowing from 74
      to 64 km/h as the revs fall from 1254 to 1075. Starts 70 ms before
      the switch comes on; ends just before the throttle came back at
      550.83. The capture gained its engine_brake column 2026-12-20
      (b115a97) for this clip.

Hand-written clips
------------------

These effects each read one simple signal, so a recording would add
nothing a few rows of CSV cannot say (owner call 2026-11-29). They were
generated, not cut: each file's second comment line states its shape, and
changing one means rewriting its rows to a new shape.

  CollisionEffect     collision_mag
      Three hits 1 s apart, each harder: 0.6 at 0.1 s, 1.2 at 1.1 s, 2.0
      at 2.1 s, two 100 Hz rows each. The threshold slider tops out at
      1.0, so the last two fire at any setting, and a user at the top
      loses the light first hit, as they would on track.
  AbsClickEffect      abs
      A hard stop, 180 to 70 km/h, with the flag switching on with each
      pump the way Assetto Corsa reports it: 30 ms on, 50 ms off (12.5 Hz),
      24 pumps from 0.1 s, rows at AC's 333 Hz. Per tick clicks on each
      pump; Pulse plays its own rhythm straight through.
  DrsEffect           drs
      Opens at 0.05 s and closes at 1.35 s, 280 to 295 km/h.
  PitLimiterEffect    pit
      2 s on the limiter at 60 km/h (moving: the effect ignores the flag
      below 1 km/h).

Still on the synthetic test
---------------------------

No recording carries this signal yet. It needs one capture:

  ImplementThudEffect Farming Simulator, an implement lowered: the hum while
                      it travels and the thud when it settles. info lists
                      every motion start, settle, flap and stage end with its
                      time. End the window after the settle thud, and keep
                        --keep impl_working,impl_moving,impl_speed,impl_event,impl_phase,impl_phase_speed,impl_manual
                      The counters are per session; the player makes the
                      switch into the clip and back silent (OnClipBoundary).
