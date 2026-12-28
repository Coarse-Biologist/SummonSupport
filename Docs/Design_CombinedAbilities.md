# Combined Abilities ("Combine" at the Alchemy Bench)

Branch: `claude/concoct_combine` (based on `Crew/Multiplayer_Start_Claude_Pro`)

At the alchemy bench, **Abilities → Combine** fuses two of the player's known abilities into one new ability.
The combined ability takes **one slot**, is cast with **one key**, and fires **both parts in the same frame**
(unless it moves the caster first, see below).
Players and minions can both use it.

## Costs (`BalanceSettings_SO`, header "Combined abilities")

| What | Formula | Setting (default) |
|---|---|---|
| Bench price (Core Power) | `(learnCost(A) + learnCost(B)) × CombinedCostScalar`, rounded up | `combinedCostScalar` (1.5) |
| Power per cast | `(castCost(A) + castCost(B)) × CombinedCastScalar`, each part's cost after its mods | `combinedCastScalar` (1.0) |
| Cooldown | the longer of the two parts' cooldowns (after mods), plus lethargy | — |

`learnCost` is `Ability.GetCoreCraftingCost`, the price the bench charges to concoct that ability on its own.

## Rules

- **Combinable:** two different abilities from the player's known abilities. A combination is refused if:
  - a part is itself a combo,
  - a part is a beam (a beam stays on as a power drain until switched off, which doesn't fit a one-time cost),
  - both parts move the caster,
  - a part is not in `SetupManager.AllAbilities`.
- **No dissolving.** Once combined, the combo stays known.
- **Cooldowns:** a combo has its own cooldown. Firing it does nothing to its parts' cooldowns, so the parts can
  sit in other slots and be cast separately.
- **Mods** belong to the parts. A Damage mod on Fireball also strengthens Fireball inside every combo, and a Cost mod
  on a part lowers the combo's cast cost. Combos are not listed under Modify.
- **Minions** can slot a combo if they could use each part (affinity, no dash, turrets only for minions) and the
  combo's full cast cost fits in their max power. When casting, they need the full combined cost, just as for any
  other ability (`HasPowerFor`).

## Activation order: sorted

`CombinedAbility.ActivateParts` activates both parts within one `CastAbility`. Cost, cooldown, ionization and network sharing happen **once, for the combo**. The combo counts as
used if either part did something.

Within that frame the parts are sorted by phase (`CombinedAbility.GetPhase`):

1. **Buff:** auras and abilities that help their target. They fire first so they are in place before anything lands.
2. **Strike:** everything else aimed at a target or area.
3. **Reposition:** teleport, dash, charge. They fire **first or last**, chosen at the bench:
   - *Move, then cast*: the default for teleports. Blink, then strike from where you arrive.
     With a teleport or a charge the other part waits until the movement is over, then is aimed from there (at the
     being teleported to, or straight ahead after a charge). If there is no one to teleport to, it fires at once.
   - *Cast, then move*: the default for dashes and charges. Fire from where you stand while you move away.
   Without a movement part, order changes nothing and the choice is not shown.

Only the **lead part** (the first to fire) plays its cast animation. Each part plays its own cast sound and cast VFX.

## Identity, saves and multiplayer

A combo is not an asset. `CombinedAbility.Get(a, b, order)` returns one cached runtime instance per
(part, part, order). Its **registry id** encodes both parts' `AllAbilities` indices and the order:

```
id = AbilityRegistry.ComboIdBase (1 << 28) + ((first * 4096 + second) << 1 | order)
```

Here `first` is the lower index, so A + B and B + A are the same combo.
`AbilityRegistry.IndexOf` and `AbilityAt` understand these ids. Everything that already stores or sends abilities by
registry index therefore handles combos with no other changes:

- **Saves:** the player's known and slotted abilities (`AbilityData`), and minions' `MinionProfileData`.
- **Network casts** (`AbilityCastData.abilityIndex`): the host rebuilds the same combo, checks it is known, off
  cooldown and affordable, charges the combined cost, and relays it.
- **Known abilities pushed to the host** (`NetworkPlayer.PushKnownAbilities`).

Shared targets: as with any ability that sets off another, the first part with a shared target query pins targets for
replays, and the second part looks for its own targets on each machine.

Limits: `AllAbilities` may hold up to 4096 abilities before combo ids would collide. Reordering or removing entries in
`AllAbilities` changes saved combos, the same way it already changes saved abilities.

## Files

| File | Change |
|---|---|
| `Abilities/CombinedAbility.cs` (new) | The type, combine rules, phases and order, price, cached instances |
| `Multiplayer/AbilityRegistry.cs` | Combo ids: `EncodeCombo`, `TryDecodeCombo`, `IndexOf` and `AbilityAt` |
| `Abilities/AbilityHandler.cs` | `HandleCombinedAbility`; lead-only animation; combined cost and cooldown; triggered combos |
| `Abilities/CreatureAbilityHandler.cs` | Slot and candidate rules applied to each part of a combo |
| `Alchemy/AlchemyBenchUI.cs` | Combine screen (pick two, pick order, preview, confirm); combos hidden from Modify |
| `Balancing/BalanceSettings_SO.cs` | `CombinedCostScalar`, `CombinedCastScalar` |
| `Abilities/Ability.cs` | `DisplayAbilityInfo` is now virtual (a combo lists both parts) |
