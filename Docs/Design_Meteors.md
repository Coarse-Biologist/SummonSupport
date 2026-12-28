# Meteors and other conjurations

## How meteors work (built 2026-12-28)

A meteor aims at a place, not a creature: a circle shows on the ground under the target, a rock falls onto it, and
when it lands everyone in the circle whom it may affect is hit once. The target can walk out of it.

- The 16 meteors and the healing one are *Telegraphed Abilities* (`TelegraphAbility`), as the bosses' Meteor Rain is.
  Their numbers are on their assets: 3.5 m radius, 0.9 s from cast to hit, 0.8 s of it falling, 2 s of burning.
- **Falling Prefab** on such an ability is what drops onto each circle (`FallingObject`): it starts 14 m up and 8 m to
  the caster's right, speeds up, and only shows; the circle does the harm. Meteor Rain has it too.
- **Category** says what the notes teach it as: Conjuration for the meteors, None for the bosses' attacks.
- A player's meteor lands under whoever is nearest to the aim (within 4 m of it and in range); with no one there the
  cast costs nothing. A creature's lands under its target.
- Mods: Size adds 0.5 m of radius, Speed makes it land sooner, Number adds rocks scattered round the first. Pierce and
  Split are no longer offered for meteors: something that hits an area has no use for them.
- The healing meteor heals its caster too, if in the circle.
- `Targeting.GroundAt` finds the ground. Conjured objects placed ahead of the caster (walls, traps, portals) use it as well,
  so they stand on the ground instead of at the caster's height.

## Still to do for the feel (suggestions)

1. **A rock.** They are only particles now. A low-poly rock in the element's gradient, slowly turning, gives them weight.
2. **Sound.** None of the meteor assets has a sound package: a falling whoosh and a heavy hit.
3. **A short push** away from the middle, and less harm at the edge than in the middle.
4. **Something left behind.** 2-3 s of the element on the ground where it landed: fire, ice, a poison cloud. It makes
   each element play differently and gives a reason to choose the place.

## Other conjurations (suggestions)

- **The vines of Grasping Vines and Gravity Well** stand about 1 m under the caster's feet level, with most of the model
  below ground. That may be meant for the grab animation: worth a look on slopes.
- **Traps** differ only in colour: same damage, radius and 50 s. A small effect for each element would make them worth
  collecting. They also need something that shows they are ready.
- **Costs.** Lava Portal costs 200 power and Gravity Well 7.
