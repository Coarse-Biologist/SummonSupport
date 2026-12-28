# Suggestions: meteors and other conjurations

Suggestions only (2026-12-27); nothing here is built. Measured in generatedMap1 by dropping meteors on still enemies.

## What happens now

| Meteor | Measured |
|---|---|
| Heat, Cold | Reach the enemy after 0.4-0.5 s, hit it, and keep falling at 20 m/s: 100 m under the ground when their 6 s end |
| Acid (`Radius` 5) | Hits while still 5 m up, then falls through the ground |
| Fungi (`Radius` 20) | Never falls: its area already covers the enemy, so it hits at 10 m up and is gone within 0.25 s |
| Air (`SpawnOffset` 10, 0, 5) | Comes from the side at ground height, then drifts upward |

Causes, all in `Aura`:

- `SeekTarget` sets the Rigidbody's velocity every frame and stops once the target is within `Radius`. Nothing sets the
  velocity back to zero, so the meteor keeps its last speed.
- Nothing looks for the ground. The trigger only knows living beings.
- A meteor hurts what it touches on the way, not what is where it lands. With `Radius` 1 it is a single-target hit that
  costs 104 power.
- `Radius` is at once the size of the look, the reach of the hit and the distance at which it stops.

## Making them work

Recommended: **a meteor aims at a place on the ground, falls to it, and hits everything around it once when it lands.**

1. When cast, find the ground under the target (a ray down on the ground layer). That point is where it lands. It does not
   follow the target, so enemies can move out of it and the player can lead them.
2. Show the landing circle there with `TelegraphIndicator`, as the bosses' Meteor Rain does.
3. Move it from its start to that point over a set fall time. No Rigidbody and no trigger are needed, so it cannot miss
   the ground or tunnel through a thin floor.
4. On landing, use what `TelegraphAbility.Land` does: `Targeting.Find` in the circle, `HandleEffectPackage` on each, then
   `AbilityVfx.Area` and `AbilityVfx.Impact`. Every machine replays the cast and only the host does harm, so this works
   online as it is.

`TelegraphAbility` already does 1, 2 and 4 for the bosses. The cleanest way is to give it an optional falling object
(prefab, start height, sideways offset) and turn the 17 meteor assets into telegraphed abilities. The bosses' Meteor Rain
then gets visible rocks too: now only its circles show. `SeeksTarget` in `ConjureAbility` would then be unused by any
asset and could go.

Decisions this needs:
- Meteors would no longer be Conjuration unless `TelegraphAbility` gets a category setting. The notes teach by category.
- The mods Size, Speed, Extra count, Pierce and Split need a meaning: Size = radius, Speed = shorter fall, Extra count =
  more rocks scattered round the first. Pierce and Split have none for something that hits an area.

The small fix, if you want to keep them as they are: set the velocity to zero when the target is reached, and end the
meteor on the ground. They stop falling through, but still hit only one enemy.

## Making them feel good

In order of effect for the work:

1. **Fall at an angle.** Start about 14 m up and 8 m to the caster's side. Straight down is mostly hidden above the
   camera: in the test the rocks were half out of view.
2. **Speed up while falling.** 0.7-0.9 s in all, slow at first, fastest at the ground.
3. **A real landing.** `AbilityVfx.Impact` at two to three times its scale with its light and camera shake, dust along
   the ground, and a short push away from the middle.
4. **A trail.** The Trail module of the meteors' particle system is off. A trail makes the direction readable.
5. **A rock.** They are only particles now. A low-poly rock in the element's gradient, slowly turning, gives them weight.
6. **Sound.** None of the meteor assets has a sound package: a falling whoosh and a heavy hit.
7. **Something left behind.** 2-3 s of the element on the ground where it landed: fire, ice, a poison cloud. It makes
   each element play differently and gives a reason to choose the place.

Starting numbers: radius 3.5 m, fall 0.8 s, full damage in the inner half and half at the edge, cooldown 5-6 s.

## Other conjurations

- **Ice Wall appears 90 m up in the sky.** Its `SpawnOffset` is (0, 90, 0) and its `RotationOffset` 0. It looks as if the
  90 was meant for `RotationOffset`, to turn the wall across the player's view. Swap the two and check which way it faces.
- **Conjured objects take the caster's height.** They are placed level with the player, so on hills and ramps they float
  or sink. The same ray to the ground fixes traps, portals, wells and walls.
- **The vines of Grasping Vines and Gravity Well** stand about 1 m under the caster's feet level, with most of the model
  below ground. That may be meant for the grab animation: worth a look on slopes.
- **Traps** differ only in colour: same damage, radius and 50 s. A small effect for each element would make them worth
  collecting. They also need something that shows they are ready.
- **Costs.** Lava Portal costs 200 power and Gravity Well 7.

## Order I would do it in

1. Ice Wall's offset, and the ray to the ground for all conjured objects (small).
2. Meteors land and hit an area, with the landing circle (medium).
3. Angle, acceleration, trail, big landing and sound (small each).
4. Rock model and what is left on the ground (needs art and balancing).
