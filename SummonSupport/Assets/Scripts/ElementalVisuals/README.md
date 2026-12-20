# Elemental Visuals

Changes a creature's model and materials based on its strongest elemental affinity.

| Affinity | Result (default numbers, all editable) |
|---|---|
| < 25 | Base model, no tint |
| 25 – 200 | Tint strength ramps from 1/8 to full. More tint slots show, emission grows |
| ≥ an element model's Min Affinity | Base model swapped for the library's model of that element (tint keeps ramping on it unless the model is shown as authored) |

Element models belong to a library, the body they were made for: the minion's library will eventually list one model
per element. Minions: the Heat model (the fire elemental) takes over at 150.

## Small and Greater minions

The alchemy bench crafts `ElementalMinion.prefab`. It starts with the small ice body (`SmallElemental`, about 1 m).
When its **max hitpoints + max power + strongest base affinity** reach `Greater Minion Threshold` (500), it becomes a
**Greater Minion**. Its body becomes the library's `GreaterModel` (`GreaterElementalBody.prefab`, the fire body), and
the whole minion grows by `Greater Minion Scale` (2). That scale also grows the root collider, nav agent and HP bar.
Both numbers are in `Resources/BalanceSettings` under *Crafting minions*.

`MinionStats.IsGreaterForm` decides it from the minion's stats, so every machine and every reload gets the same form.
`MinionStats.RefreshForm()` re-applies size and look. Crafting (`AlchemyHandler`), loading and replication
(`MinionProfileData.ApplyTo`) and `MinionStats.Start` already call it. Call it again after anything else changes
those stats.

## Pieces

| Type | What it is |
|---|---|
| `ElementalVisualLibrary` (asset) | One per creature body type (`MinionVisuals`, `GaseousVisuals`, ...). Holds the affinity curve, the element profiles, and the body's own models: its greater form and its element models |
| `ElementalVisualProfile` (asset) | One per element, shared by every library: colors, tint material, emission range |
| `ElementalModel` (component) | On the root of every model (the base model child and every Blender model prefab). Lists tint slots, Animator and ragdoll parts |
| `ElementalAppearance` (component) | On the creature root. Reads affinity, picks the model, applies the tint |
| `ElementalMaterialCache` | Shared material variants, quantized so creatures share materials. No per-creature copies |

The look depends only on `ElementalVisualState` (element, affinity, seed, greater form). Multiplayer needs no extra
component:
- Minions share their affinities through `MinionProfileData`. `ApplyTo` refreshes the look on every machine.
- Enemies share their strongest affinity through `NetworkEnemy`. The host sets it at spawn, and clients apply it
  and refresh.
- The color seed is the `NetworkObjectId`, so every machine picks the same colors.

## Suggested asset layout

```
Assets/Material/ElementalLibrary/
  MinionVisuals.asset           <- ElementalVisualLibrary of the minion body (its element models listed on it)
  GaseousVisuals.asset          <- ElementalVisualLibrary of the gaseous creature (no element models)
  Heat/
    Heat_Profile.asset          <- ElementalVisualProfile, shared by every library
  Cold/ ...
```

## Quick setup (one click)

**Tools → Elemental Visuals → Create Minion Library**
- Creates `MinionVisuals.asset` and 15 element profiles, one subfolder per element (default `Assets/Art/Elementals/Minion`).
- Fills each profile with the colors, gradients and glow materials ColorChanger already uses.
- Offers to set up a minion prefab (the bench now crafts `ElementalMinion.prefab`, which is already set up).
- Running it again only adds what is missing. Profiles you have edited are never overwritten.

**Tools → Elemental Visuals → Set Up Selected Creature Prefabs** does the prefab part for any prefabs you select.
To use a different library, select that library together with the prefabs.

Then play, right-click ElementalAppearance and choose **Preview Element** to test any element and affinity.

## Setting up a creature prefab by hand

1. Select the base model child (the FBX instance under `Minion3D`) and add **ElementalModel**.
   Right-click the component header, then:
   - **Auto-Detect Tint Slots**
   - **Collect Animator And Ragdoll Parts**
2. On the creature root, add **ElementalAppearance** and assign the library.

Minions must use `ElementalAppearance` (the old random `ColorChanger` recolor is gone). Enemies without it still use
`ColorChanger.ChangeElementalIndicatorByAffinity`.

## Making models in Blender

- **Rig:** a model can have its own rig. Give its prefab an Animator with its own controller, and keep the state
  names the AI plays: `Idle`, `Run`, `Melee`, `Projectile`, `SpecialAbility`. A model without a controller
  inherits the base model's controller at swap time, which only works if it uses the same bone names.
- **Material slot names** drive Auto-Detect:
  - `ElementalIndicator...`: shown from the first visible affinity (25), always in the profile's primary color
    (eyes, crown) so the element reads at a glance.
  - `Elemental_0`, `Elemental_1`, ... `Elemental_N`: revealed in order as affinity grows
    (0 first, N last). Example: four slots reveal at 0%, 25%, 50% and 75% tint strength.
  - `ElementalBlend_0`, `ElementalBlend_1`, ...: Blend slots revealed in order the same way (each ramps from its
    reveal point to full). `ElementalBlend...` without a number shows from the start.
  - Blend slots keep their own material. A shader spreads the element color over it (see below).
  - Anything else is never touched.
- **Import:** wrap each FBX in a prefab, add `ElementalModel` on the prefab root and run both context menus.
  Then add it to the body's library under Element Models (element, Min Affinity), or set it as the library's
  Greater Model.
- **Placement:** a swapped-in model keeps its prefab root's local position, rotation and scale. Author that root as
  it should sit under the creature (for the Greater body, at the small minion's size).
- **Actions:** export only the clean actions (one per clip, no `Armature|` duplicates from earlier imports). Then
  name the Unity clips after them in the importer, so each clip is imported once.

## Noise tint (the minion bodies)

`SummonSupport/ElementalNoiseTint` (Assets/Material/ElementalLibrary) is the ready-made Blend shader. Each slot
material gets the model's baked greyscale noise texture (`_NoiseMap`), its own untinted `_BaseColor` and a
`_TintStrength` (how strongly that slot ever takes the element). At runtime the element's gradient is passed in as a
ramp (`_RampMap`, built once per profile by `ElementalMaterialCache`) and looked up with the noise, so the color
varies across the surface. As `_ElementBlend` rises the tint spreads from the brightest noise to the darkest.

`_BaseEmission` is an optional glow while untinted (both bodies use none). Both bodies share the same untinted browns.

| Body | `ElementalBlend_0_Core` (1.0) | `ElementalBlend_1_Claws` (0.85) | `ElementalBlend_2_Body` (0.45) | Plain indicators |
|---|---|---|---|---|
| Greater (fire) | chest | claws, leg spikes | body | `ElementalIndicator_Crown`, `ElementalIndicator_Eyes` |
| Small (ice) | body and head shards, crown (`ElementalBlend_0_Crown`) | fingers | arms and feet | none: every slot is noise-tinted |

To bake the noise for another model: in Blender, give it one non-overlapping UV map, plug an object-space Noise
Texture into an Emission shader and bake (Emit) into a Non-Color image.

## Smooth "spreading" tint (custom Blend shaders)

Replace slots switch whole material slots on. For a gradual spread across one surface, make a Shader Graph with these
properties (reference names matter):

| Reference | Type | Set by code |
|---|---|---|
| `_ElementColor` | Color | Element color sample |
| `_ElementBlend` | Float 0..1 | Tint strength for this slot |
| `_ElementEmission` | Float | Emission multiplier |
| `_RampMap` | Texture2D (optional) | The element's gradient as a ramp |

In Blender, paint a grayscale mask: vertex color, or a texture in a spare channel. Dark areas should turn first.
In the graph, use `step(mask, _ElementBlend)` (or `smoothstep` for a soft edge) to lerp between the base albedo and
`_ElementColor`, and add `_ElementColor * _ElementEmission * thatMask` to emission.

## Tuning

- `StrengthSteps` (default 8): how finely tint strength is quantized. More steps means smoother but more materials.
  At most (steps × color samples) variants are cached per element per source material.
- `StrengthCurve` reshapes the 25→200 ramp, for example to make early affinity show more strongly.
- Element model thresholds are per entry, so a body can take one element's model at 90 and another's at 175, and
  one element can have several models at different affinities.
- `applyTint = false` on an element model shows it exactly as authored.

## Calling it from code

```csharp
// After changing affinities (crafting, upgrading, loading, enemy spawning):
ElementalAppearance.TryRefresh(livingBeing); // false if the creature has no configured ElementalAppearance
```

Components that cache the Animator or bones should implement `IElementalModelListener`.
`AnimationControllerScript` and `Ragdoll` already do.
