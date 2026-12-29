# Cursor

osu!oss adds cursor presentation options under **Settings -> Cursor**. The sections are **Cursor Trail**, **Ghosting**, **Cursor effects**, and **Trail Motion Blur**. The settings apply to the game cursor, while the menu cursor can use the active skin cursor from [Skins](appearance/skins.md).

## Cursor Trail

Open **Settings -> Cursor -> Cursor Trail**.

**Use custom settings** applies the effect and appearance options below. When it is off, gameplay uses the stock osu! cursor trail and the menu trail is hidden. It is on by default.

**Effect** chooses the trail style. The built-in effects are **Skin** (default, uses the skin trail), **Classic**, **Argon**, **Pulse**, **Cursor** (trail parts drawn from the skin cursor), **Rainbow**, **Comet**, and **Glow**. Plugins can register additional trail effects.

**Colour mode** leaves the trail's colours untouched with **Skin**, fills it with **Primary colour** using **Solid**, or blends **Primary colour** into **Secondary colour** using **Gradient**. **Gradient mode** applies the gradient **PerPart** or **AlongTrail**. **Gradient direction** is **Horizontal**, **Vertical**, or **Diagonal**; for ribbons, horizontal follows the trail and vertical crosses its width.

![Cursor trail settings](images/cursor/trail-settings.png)

<!-- Screenshot: Settings -> Cursor -> Cursor Trail with Use custom settings enabled and the effect, colour, and size controls visible. -->

The appearance controls are **Opacity**, **Length** (trail fade duration multiplier), **Density** (how close trail parts are placed), **Part size**, **Fade exponent**, and **Blending** (**Skin**, **Normal**, or **Additive**). **Rotate with cursor**, **Smooth movements**, and **Clear near cursor** each have **Skin**, **Enabled**, and **Disabled** choices. **Part origin** sets where a trail part is anchored: **Skin**, **Centre**, or **TopLeft**.

## Cursor effects

Open **Settings -> Cursor -> Cursor effects**.

**Velocity deformation** stretches the cursor while it moves quickly. Tune it with **Deformation strength**, **Maximum stretch**, and **Deformation smoothing** (in milliseconds).

**Cursor rotation** rotates the cursor while it moves (**Movement**), leaves rotation to the skin (**Skin**), or turns rotation off (**Off**). **Rotation smoothing** sets the response time in milliseconds.

**Click scaling** uses an elastic spring while a button is held (**Elastic**), leaves scaling to the skin (**Skin**), or turns scaling off (**Off**). **Held cursor scale** sets the pressed scale, and **Cursor spring frequency** and **Cursor spring damping** tune the spring.

**Click ripples** draw a ring on clicks. **Ripple duration** sets how long a ripple takes to fade out, **Ripple size** scales it, **Ripple thickness** sets its width in osu! pixels, and **Ripple opacity** sets its overall transparency.

![Cursor effects settings](images/cursor/cursor-effects.png)

<!-- Screenshot: Settings -> Cursor -> Cursor effects with the deformation, rotation, scaling, and ripple controls visible. -->

## Ghosting

Open **Settings -> Cursor -> Ghosting**.

**Enable cursor ghosting** blends weighted copies of the cursor behind it, approximating Danser's motion blur. In menus it also requires **Use skin cursor** under **Settings -> Skinning -> Skins**. Ghosting is off by default.

**Oversample** multiplies the reference FPS when spacing ghost samples. For example, 60 FPS with an oversample of 16 produces 960 samples per second. **Blend frames** sets how many ghost copies are blended together, and **Reference FPS** sets the frame rate used to calculate the motion blur window.

**Blend function** chooses the weight curve applied to the copies. **Gauss multiplier** controls the falloff of the Gaussian blend functions, and **Opacity** sets the overall opacity of the ghost layer.

![Cursor ghosting settings](images/cursor/ghosting.png)

<!-- Screenshot: Settings -> Cursor -> Ghosting enabled, with an example of the ghost trail if possible. -->

## Trail Motion Blur

Open **Settings -> Cursor -> Trail Motion Blur**.

**Enable trail motion blur** blends the cursor trail across recent display frames, approximating Danser's motion blur. It is off by default.

**Blend frames** sets how many recent display frames are blended together. **Blend function** chooses the weight curve, **Gauss multiplier** controls the Gaussian falloff, and **Opacity** sets the overall opacity of the blurred trail. **Blend mode** combines frames with **Normal** or **Additive** blending; additive blending produces brighter smears.

![Trail motion blur settings](images/cursor/trail-motion-blur.png)

<!-- Screenshot: Settings -> Cursor -> Trail Motion Blur enabled, ideally with a gameplay example showing the blurred trail. -->

Cursor effects and motion blur are presentation-only. They do not change judgements, scoring, or input. Third-party scripts can read cursor state only when scripting or a plugin grants input permission; see [JavaScript scripting](extending/scripting.md).
