# Balance analysis: affinity, knowledge, loot, crafting potential, ability costs

Source: the tables in this folder, written by `SummonSupport/Balance/Write Balance Report` from Map1's own settings.
The figures are for a new character without the level's test override (500 crafting potential). Kill rates are
spawn-limited: Map1's one spawner sends 1 creature (+ a difficulty roll) every 50 s, so about 1.4 kills/min on Novice.

## The short version

- **Crafting potential isn't the bottleneck; knowledge and affinity are.** Core power comes in at about 4.7 per kill,
  so the median elemental ability is affordable after about 60 kills (about 42 min on Novice). But the bench only lists
  an element's abilities once knowledge is over 20. That takes a median of **1,871 kills (about 22 hours) on Novice**
  and 328 kills on Legend.
- **An elemental minion is effectively unreachable.** A minion needs 50 affinity to slot elemental abilities. With
  starting knowledge 10 that takes 500 ether, and ether drops at about 0.01 per kill. Almost no run gets there within
  3,000 kills on Novice to Journeyman.
- **Elemental abilities are a downgrade until 100 affinity.** A caster's affinity scales elemental damage by
  max(0.4, affinity/100). A new character (10 affinity) deals 40% damage with Cold Slash. Plain Slash (no element, same
  cost and base damage) deals 100%.
- **Minions starve for power.** The starter minion has 100 power and regenerates 1/s. It tries an attack every second,
  and Slash costs 20 every 3 s (about 6.7/s), so it runs dry in about 17 s of combat. After that it can only attack
  about once every 20 s.

## Findings by area

### Loot drops (enemies.csv, economy_by_difficulty.csv)
1. **Map1's scene overrides take the scaling away.** On LevelManagerObj, `Hp_Scalar`, `Power_Scalar` and
   `Affinity_Scalar` are all set to 1; the component defaults are 1.5, 1.5 and 25.
   - A level-1 creature has the same HP as a level-0 one (50).
   - An elemental creature gains only +1 affinity per level, so drop chances that depend on affinity stay around 1–4%.
   - This setting is the biggest single lever on ether and knowledge income.
2. **Small creatures never drop organs.** `GetOrganType` returns its "no organ" value for HP ≤ 50, and every creature in
   the pool has 50 HP at level 0. Organs only come from level 2+ creatures (Novice: 6% of spawns), so 50 organ mass
   takes 449 kills on Novice.
3. **Cores drop from almost every kill.** All pool creatures have 100 power, so the drop check `power > roll(0–99)`
   always passes. The core tier roll then lands on Solid/Powerful/Hulking.
   - There are small gaps at exactly 80, 120 and 160, where nothing drops.
   - Cores are worth about 4.6 potential per level-0 kill.
4. **Ether drops on a `>=` quirk.** The ether check is `affinity >= roll(0–99)`, so a creature with 0 affinity still
   drops ether 1% of the time. That ether has no element, so it teaches nothing.

### Knowledge (crafting_knowledge.csv, milestones.csv)
5. Knowledge comes from three sources:
   - picking up ether: 1–2 knowledge each
   - lucky kills: a chance equal to the creature's affinity, for +1
   - crafting: 3% of the potential used
6. **Crafting rounds down for each kind of potential separately**, so any craft using fewer than 34 of one kind teaches
   nothing from it. A typical early craft (10/10/10) teaches 0; spending 100 split three ways teaches 1.
7. On Map1, knowledge per kill is 0.006 (Novice) to 0.032 (Legend). Knowledge > 20 takes 1,871 kills on Novice and 328
   on Legend.

### Affinity (crafting_affinity.csv, damage_scaling.csv)
8. Minion affinity per element = ether × knowledge/100 ÷ elements chosen. Knowledge therefore multiplies everything
   ether does, and at starting knowledge 10 a minion gets 1 affinity per 10 ether.
9. Elemental damage scaling:
   - It has a floor of 0.4×, so the first 40 points of affinity give no damage at all.
   - It reaches 1.0× only at 100 affinity.
   - Physical (element-less) abilities are never scaled, so they beat their elemental versions at every affinity below
     100.
10. **Resistance has no cap.** Each point removes 1%, so 100 affinity means immunity. Above 100 the damage multiplier
    goes negative, but damage at or below zero is simply skipped, so it's immunity rather than healing. Crafted minions
    with lots of ether, or future high-affinity enemies, would be immune to their own element.

### Ability costs vs time to earn them (abilities.csv)
11. Learning cost is (cooldown + 1) × (cost + 1), ×4 for beams. With about 4.7 core per kill (Novice):

    | Ability (examples) | Core cost | Kills (Novice) | Minutes (Novice) |
    |---|---|---|---|
    | First-Aid | 18 | 4 | 2.7 |
    | Fire Ball / Earth Ball | 63 | 13 | 9.4 |
    | Elemental Slash | 84 | 18 | 12.6 |
    | Beams | 96 | 21 | 14.4 |
    | Traps | 306 | 66 | 46 |
    | Meteors / Comets | 426 | 91 | 64 |
    | Auras | 451 | 97 | 68 |

    Core is plentiful compared with these prices. What actually stops players is the knowledge gate (finding 7) and the
    damage scaling (finding 9).
12. **The bench's level filter isn't applied.** `AlchemyBenchUI` passes `LevelUpHandler.CraftingPowerScalar` (100)
    where the player's level belongs, so the limit is 100 × 100 = 10,000 core and every ability is listed at any level.
    The `BenchLevelNeeded` column shows what the filter was meant to require.
13. **Value per power varies a lot.** Damage per point of power:
    - Slashes: 2.5
    - Balls: 1.5
    - Traps: 1.0
    - Auras: 0.25

    Beams show 33, but a beam's cost is a drain per regeneration tick while it's on, so that number isn't comparable
    and needs a fight measurement.
14. **Duplicate names.** 33 ability names are used by more than one asset, often with different numbers (for example
    Jungle Jump at 30 and 40 cost; Gamma Portal likewise). Players see two abilities with the same name.

## Suggested levers, in order of impact
1. Set Map1's `Affinity_Scalar` back near 25. Also give level-0 creatures of the spawner's element some base affinity,
   or ether and knowledge will stay rare however the formulas are tuned.
2. Make knowledge from crafting keep its fractions (or round up), and consider a higher `KnowledgeGainRate`.
3. Change caster scaling so an element is an upgrade, e.g. 1 + affinity/200 with no 0.4 floor. Cap resistance below 100
   (e.g. at 75% reduction).
4. Let creatures with 50 HP or less drop Wretched organs.
5. Pass the player's level to the bench filter.
6. Raise minion power regeneration, or slow the AI's attack attempts to match ability cooldowns and costs.
7. Turn off the SetupManager test override (500 potential) before balance play-tests.

## Not covered yet
- Real fight outcomes (time to kill, win rate, beam damage). That needs the play-mode arena simulation.
- XP and level pacing.
- Tools (each tool gives +5% to several rates; this report assumes 0 tools).
- A second enemy source spawned 3 creatures about 12 s after a level reload during testing. If it's part of normal
  play, kill rates are higher than the spawn-limited figures here.
