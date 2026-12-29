# Gameplay

osu!oss adds presentation and timing options to gameplay. The settings are under **Settings -> Gameplay** and **Settings -> Interface -> Visual Effects**.

## Breaks and skipping

Open **Settings -> Gameplay -> Gameplay**.

**Allow skipping break times** adds a skip button during breaks in local gameplay. Click the button or use the **Skip cutscene** key binding to jump to the safe resume point after the break. This option is off by default.

**Automatically skip** skips dead time without pressing anything. The choices are:

- **Nothing** skips nothing automatically (default).
- **Break times only** skips breaks automatically.
- **Intro/outro only** skips the beatmap intro and outro automatically.
- **Break times and intro/outro** skips breaks, intros, and outros automatically.

Automatic break skipping works even when **Allow skipping break times** is off. Both options apply only to local gameplay, not while watching replays or spectating. Skipping is disabled if the break is too short or contains active gameplay objects.

![Break skip control](images/gameplay/break-skip.png)

<!-- Screenshot: Gameplay during a break with the skip control visible over the playfield. -->

## Visual effects

Open **Settings -> Interface -> Visual Effects**.

**Parallax during gameplay** moves the beatmap background with the cursor during gameplay. It is on by default.

**Enable background flashes** pulses the beatmap background to the beat in song select and gameplay. It is on by default. The flash controls are:

- **Flash trigger** chooses which beats flash: **Every beat**, **Every 2 beats** (default), **Every bar**, or **Kiai only**.
- **Flash intensity** sets the peak brightness of a flash as a percentage.
- **Flash duration (ms)** sets how long a flash takes to fade out.
- **Flash sharpness** controls how quickly a flash reaches its peak and how tight the glow stays.

![Visual effects settings](images/gameplay/visual-effects.png)

<!-- Screenshot: Settings -> Interface -> Visual Effects with the parallax and background flash controls visible. -->

## Gameplay camera

Open **Settings -> Gameplay -> Gameplay camera**. Camera effects apply to the playfield and HUD during gameplay.

**Fisheye distortion** bends the view with a fisheye lens. Use **Fisheye strength** to adjust the amount.

**Perspective tilt** tilts the view based on the cursor or catcher position. **Maximum tilt** sets the limit in degrees.

**Follow cursor** shifts the view slightly toward the cursor or catcher. **Follow strength** controls how far the playfield moves. **Spring camera** smooths camera movement with a spring instead of following the target directly. **Camera spring frequency** and **Camera spring damping** tune the spring response.

![Gameplay camera settings](images/gameplay/camera-settings.png)

<!-- Screenshot: Settings -> Gameplay -> Gameplay camera with the fisheye, tilt, follow, and spring controls visible. -->

Camera effects and cursor effects can be used together. Cursor presentation is described in [Cursor](cursor.md).

## Audio offset calibration

Open **Settings -> Gameplay -> Audio** and click **Audio offset calibration**. The dialog plays a metronome and asks you to tap along. After at least three taps it suggests an audio offset. Use **Apply suggested offset** to replace your global audio offset, or **Cancel** to close the dialog without changing it.

The calibration applies to the global audio offset setting. It does not change per-beatmap offsets.
