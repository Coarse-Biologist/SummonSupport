# Ability VFX kit

Pixel-art effects layered onto every ability: cast, projectile flight, impact, heal/buff and area (auras, conjured
objects, placed turrets). They are coloured per element, pooled and capped. Nothing here changes gameplay or sends
anything over the network.

Screenshots (before/after, captured in play mode on Map1) are in `Screenshots~/`. That folder is ignored by Unity.

## How it works

```
gameplay code                       kit
─────────────                       ───
AbilityHandler.CastAbility   ──►  AbilityVfx.Cast(ability, caster, spawn)        ring + motes + hand flash (+ slash for melee)
Projectile.SetParticleTrail  ──►  AbilityVfx.AttachProjectile(ability, transform) core + pixel trail + embers, follows until destroyed
Projectile / Melee / Beam /  ──►  AbilityVfx.HitBeing(ability, target, caster)   impact (harmful) or heal (helpful) on the target
  Aura / Charge / TargetMouse      AbilityVfx.Impact(ability, point, caster)      walls, ground, ricochets
Aura.HandleInstantiation     ──►  AbilityVfx.Area(ability, position, radius)     double ground ring + dust, scaled to the radius
CommandMinion (MMB, X)       ──►  AbilityVfx.MarkCommandedPoint / Being          rings closing in on where minions are sent (only the player who sent them sees it)
old OnHitEffect prefabs      ──►  AbilityVfx.PlayPrefab(prefab, pos, rot, follow) pooled instead of Instantiate/Destroy
```

* **`Shaders/SS_PixelVFX.shader`** is one small URP unlit HLSL shader that draws every shape procedurally: orb, ring,
  spark, star, crescent, square and plus. No textures are sampled. It:
  * snaps UVs to a `_Pixels` grid, so particles read as chunky pixels at any size;
  * posterizes brightness into 3 flat bands (dark / base / light) of the particle colour, which limits each element to
    a small palette;
  * fades with a hard per-pixel dissolve driven by the particle alpha (Colour over Lifetime) instead of a soft blend;
  * outputs HDR (`_Intensity`) on the additive variants, so the existing Bloom volume picks them up.
* **`ElementPalette`** gives each `Element` five values: Dark, Mid, Light, Accent and Glow. There are also *Heal* and
  *Physical* palettes. Helpful abilities with no element (First-Aid, Healing Orb) use Heal.
* **`VfxTemplates`** builds the effect templates in code (Cast, MuzzleFlash, Trail, Impact, Heal, Area, Slash, CommandMarker). There
  are no prefabs, so every count, size and lifetime is reviewable in one file. Particle systems are tagged with a
  tone, and the palette colours them when the effect plays.
* **`AbilityVfxRunner`** is one hidden `DontDestroyOnLoad` object that owns all pools. It has a single `LateUpdate`
  that moves following effects, recycles finished ones and animates the impact lights. Individual effects run no
  `Update`.
* **`AbilityVfxSettings`** (`Resources/AbilityVfxSettings.asset`) holds the per-layer toggles, lights, camera shake,
  budget caps and palette overrides. Without the asset, the kit runs on its defaults.

Players get the full cast effect. Minions, enemies and turrets cast much more often, so they only get the hand flash.

## Adding or changing an element

* **Recolour an element without code:** add an entry to *Palette Overrides* in `AbilityVfxSettings`.
* **New `Element` enum value:** add a `case` to `ElementPalette.Default`. Until you do, it falls back to Physical.
* **Brightness:** `Glow` runs from 0.5 to 6 and is mapped to shader intensity (`1.1 + glow * 0.28`). Keep Light colours
  away from pure white, or Bloom washes the hue out.

## Adding an ability effect

* **New ability type:** call one of the hooks above at the moment it casts, hits or opens an area. The kit picks the
  palette from `ability.ElementTypes` and `AbilityTypeTag`.
* **New look:** add a `VfxKind`, write a `BuildX` in `VfxTemplates` with the helpers there (`Add`, `Life`, `Burst`,
  `Size`), and play it with `AbilityVfxRunner.Instance.Play(kind, position, rotation, palette, scale)`.
* **Ticking sources:** pass `ticking: true` to `HitBeing` for beams, auras or anything else that hits every tick. It
  is then throttled per target.
* **Previewing in play mode:** `AbilityVfx.Showcase(origin, right)` plays every element's impact and area in a row.

## Performance notes

Measured in the editor on Map1 at 1222×687:

| | Draw calls | SetPass | GPU frame |
|---|---|---|---|
| Idle | 118 | 36 | 2.41 ms |
| 48 effects alive at once (stress) | 258 | 175 | 2.56 ms |

* **Spawning:** after warm-up, a spawn costs **~0.03 ms per effect** (48 effects took 2.0 ms) with no `Instantiate`.
  The first build of a kind costs ~1–2 ms, once per instance.
* **Particle budgets (max per instance):** Impact 26, Trail 46, Cast 18, Heal 19, Area 18, Slash 2.
  `ParticleCountScale` scales every burst and rate (use 0.5 on low-end machines).
* **Caps:** `MaxInstancesPerKind` (32; past it the oldest instance is recycled), `MaxImpactsPerFrame` (6),
  `ImpactThrottleSeconds` (0.3 per target for ticking sources), and `MaxImpactLights` (4 pooled point lights, about
  0.16 s each, no shadows; past 4 the oldest is reused).
* **Overdraw:** particles are small quads, and every pixel outside the shape is `clip`ped. There are no textures and no
  depth or opaque-texture reads. Large additive piles (dozens of effects in one spot) still wash out to white; the
  caps above keep normal play well below that.
* **Draw calls:** each effect adds about 3 draw calls. Glow levels use shared material variants, not property blocks,
  so systems of the same element can batch. Transparent sorting still interleaves materials.
* **Old on-hit prefabs:** these are now pooled when they contain only particle systems (no scripts or colliders).
  Prefabs with scripts are still `Instantiate`d and `Destroy`ed, as before.
  `ChargeAbilityMono` used to `Instantiate` its on-hit effect and never destroy it; that leak is fixed.

### Why not VFX Graph or compute shaders?

Each effect needs tens of particles, not thousands, so CPU Shuriken simulation is cheap. VFX Graph adds a fixed
per-system cost, needs compute support, and its graphs can't be reviewed as code. Compute shaders would be the right
tool for persistent fields of thousands of particles. A large aura storm is the likely candidate if one is ever
needed; the current auras are their own particle prefabs.

### Not done (on purpose)

* **Hit-stop:** `Time.timeScale` is global. In co-op it would freeze the other players' view of the world too.
* **Wind-up / anticipation:** casts resolve in the same frame they're pressed. A real wind-up would delay gameplay,
  which is a design change, not a VFX one. The cast ring and hand flash give the read without adding latency.
* **Blender meshes or animations:** the procedural shader shapes already cover rings, crescents and debris at zero
  mesh cost. New throw/cast animations need work on the character rig and animator, which is outside a VFX pass.

## Porting to the multiplayer branch

This branch was cut from `main`. The working multiplayer branch (`Crew/Multiplayer_Start_Claude_Pro`, 147 commits
ahead of `main`) has different versions of the hooked scripts, and it adds turrets. The same hooks for that branch are
in `Docs~/hooks_for_Crew-Multiplayer_Start_Claude_Pro.patch`. It passes `git apply --check` on that branch, and it is
the version that was tested in play mode. It adds the cast hook to `PerformCast`, which runs on every machine for
replayed casts too, and a placement ring to `TurretAbility.PlaceTurret`.
