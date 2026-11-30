<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Tuning the effects

Every effect ships tuned, so gain is all you may want to move. Going through them one at a time is how you learn what each one feels like and find the few you want to change.

## Simple and Advanced

One switch, **Simple** or **Advanced**, sets how much of the plugin you see; it sits at the top of the **Effects**, **Telemetry FFB** and **LIGHTSYNC & OLED** tabs. Simple shows the settings most people change, and Advanced shows everything. A fresh install starts in Simple.

On the **Effects** tab, Simple shows each effect's on and off and its gain, which is all most people move. Advanced shows every control below as well.

Switching never changes how the wheel feels. A control you cannot see keeps its value and keeps applying, so anything tuned in Advanced stays exactly as it was.

## One at a time

1. On the **Effects** tab, switch everything off except the one you are working on.
2. Trigger it. Most effects have a **Test** button beside them; press it again to stop the test. Most tests replay a moment recorded on track through the effect with your settings, so they answer your tuning. Driving is still the truest way to feel an effect.
3. Move its **Gain** until it sits where you want it.
4. Switch that one off, switch the next one on, and go again.

Turn them all back on at the end.

## The other controls

Gain is how loud an effect is, and it is in Simple. The rest are in **Advanced**:

- **Frequency** is its pitch: low feels like weight and thump, high feels like texture and buzz. It changes an effect's feel the most, so it is the one to try first.
- **Waveform** is the character, and most effects have one. Sine is round and smooth, Square and Saw are hard edged and rasp, Triangle sits between them, and Noise is a rough churn with no pitch to it.
- **Lowpass** cuts the high frequencies out, leaving the body of the effect.
- **Highpass** cuts the low frequencies out.
- **Pulse rate** is how fast the pulse opens and closes, and **Pulse length** is how much of each one is filled. Slow and short is punctuated; fast and full is a buzz.
- **Duration** and **Amp**, on the effects that have them, set how long a one-shot lasts and how hard it hits.

For a rattle or buzz that comes through every effect at once, the fix is in one place rather than in each effect: see [Trueforce EQ](trueforce-eq.md).

## Engine pulse

Engine pulse is built from the car's firing order. Each cylinder fires at its own point in the engine cycle, so a cross-plane V8 lopes, a V-twin leaves its gap, and a rotary hums flat.

That makes the engine layout the first thing to get right. It is set at the top of the plugin, in the active car's **Car Facts**, so it follows the car wherever you take it. Most cars arrive already known. The list runs from a single cylinder through parallel twins at 180 and 360 degrees, inline sixes, crossplane inline fours, boxers, even and odd fire V6s, V4s including the Panigale's Twin Pulse, cross and flat plane V8s, V10s, V12s, W engines, V-twins at three angles, and rotaries up to four rotors.

Past the gain and the waveform, all in **Advanced**:

- **Pitch** is worked out from the cylinder count and the revs, so it needs no setting. The slider offsets it up or down if you want the engine higher or lower than life.
- **Low-end body** adds a layer that helps the low end rumble stay present at high RPM.
- **High-RPM boost** boosts the gain as the revs climb, from halfway up, so the top of the range hits as hard as the bottom.
- **Electric cars** get a muted hum or silence. Real EVs are not silent and many pump synthetic sound, so the hum is the usual choice.

## The redline buzz

The buzz fires when you enter the redline, so it is only as right as the redline is. If it arrives early or late, the car's redline is set in the same **Car Facts** as the engine layout.

**Redline offset**, in **Advanced**, is the preference on top of that. Negative fires the buzz before the redline as an early shift cue, positive fires it after, and 0 sits right on it.

## Presets and sharing

**★ Save** at the top of the panel writes your tuning into the active game preset, and **Save as new…** keeps it under a name of its own. The car row beside it does the same for the car you are in, so one car can have its own feel without disturbing the game preset.

The share button next to them offers a preset to the community, and the **Presets** tab is where you browse what other people have shared. Your own presets live there too, ready to be renamed, duplicated, set as a game's default, or moved to and from a file.
