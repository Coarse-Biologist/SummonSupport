# Sky Cycle: ominous pixel-art day/night

## Setup (one click)
Open a scene, then choose **Tools ▸ Sky Cycle ▸ Create Sky Cycle Rig In Scene**. This:
- creates a `Sky Cycle` object with `SkyCycleController` and realtime **Sun** and **Moon** directional lights
- assigns `Materials/OminousPixelSky.mat` as the skybox
- uses `Profiles/OminousSky.asset` (the palette) and `Textures/SkyNoise.png` / `CloudShadowCookie.png`

Then save the scene. If the scene already has a realtime directional light, the tool logs a warning; disable that light or set it to Baked.

## Controls
**On the Sky Cycle object (per scene):**
- Scrub slider and preset buttons (Midnight, Pre-dawn, Sunrise, Noon, Afternoon, Sunset, Dusk, Nightfall)
- `dayLengthMinutes`, `nightSpeedMultiplier`, `autoAdvance`
- Orbit: `orbitYaw` (where the sun rises), `orbitTilt`, `moonPhase`, `moonCycleDays`
- Overrides: `coverageOffset` (stormier or clearer), `saturation`, `tint`, `lightIntensityMultiplier`
- Ownership toggles: lights, ambient, fog, cloud shadows, lightning
- Events: `onPhaseChanged` (UnityEvent) and `PhaseChanged` (C# event), plus `SetTime(hour)` and `TriggerLightning()`

**On the profile asset (the look):**
- **Keyframes:** a full palette at each hour (sky, glow, sun and moon light, ambient, fog, cloud lit/shadow/rim, coverage, stars). Add as many as you like; they're blended with a smooth ease and wrap at midnight. Right-click ▸ *Load Ominous Defaults* to reset.
- **Pixel style:** `skyPixelResolution` (chunkiness), `colorSteps` (palette size), `ditherStrength`
- **Sun, moon and stars:** sizes, halos, star density and twinkle, nebula tint
- **Clouds:** wind, sharpness, darkness, dome curve (depth), three layers (scale, speed, coverage bias, opacity). Lower layers move faster, which gives parallax.
- **Lightning:** interval, minimum coverage, night-only, color, light boost

## Performance
- The sky is one pass: about 13 texture fetches per sky pixel (3 cloud layers × 4, plus nebula and moon) and some cheap ALU. There are no loops and no runtime noise generation, because the noise is baked into a 256² texture.
- The CPU cost per frame is about 30 `Shader.SetGlobal*` calls plus some RenderSettings and light writes. Nothing allocates.
- Ambient uses Trilight instead of a skybox probe, so there are no `DynamicGI.UpdateEnvironment` rebakes.
- Only one directional light is enabled at a time (sun by day, moon by night), so URP keeps a single main light.
- In Edit mode, the controller only writes RenderSettings when you change something, so scenes aren't dirtied every frame.

## Screenshots
See `Screenshots~/`. Unity ignores this folder.
