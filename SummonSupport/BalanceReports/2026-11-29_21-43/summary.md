# Balance report 2026-11-29 21:46

## Inputs read from the game
- Spawn pool (Assets/Scenes/Levels/FirstLevel3D/Map1/Map1.unity): Wormzard (HP 50, power 100, top affinity 0), Enemy_StarSquid Variant (HP 50, power 100, top affinity 0), Enemy Crabito Variant (HP 50, power 100, top affinity 0), Enemy_Goose Variant (HP 50, power 100, top affinity 0), Enemy_Frog (HP 50, power 100, top affinity 0), Spider_Variant (HP 50, power 100, top affinity 0)
- Wave: minimum 1 creatures every 50s, 99 waves; element chance 100%, preferred element Plant, strength scalar 1
- Balance settings: Assets/Resources/BalanceSettings.asset
- Level scaling: level L creatures get HP x1.25*L; creatures with an element get 10.00 + 15.00*L affinity (x spawn strength)
- Loot chance scale 1, knowledge per lucky defeat 1, crafting knowledge rate 0.03
- New character: knowledge 10 and affinity 10 in the chosen element; potential OrganMass 10, CorePower 10, EtherDensity 10
- **Test overrides are on in the level** (SetupManager): knowledge 0, crafting potential 500. Players in that level start with these; this report models a character without them.
- Starter minion: max power 100, 1 ability slot(s), 100 power per slot

## Income per kill and per minute (spawn-limited)
| Difficulty | Kills/min | Organ/kill | Core/kill | Ether/kill | Knowledge/kill | P(ether) |
|---|---|---|---|---|---|---|
| Novice | 1.43 | 1.31 | 4.79 | 0.65 | 0.257 | 0.130 |
| Apprentice | 1.68 | 1.66 | 4.92 | 0.81 | 0.322 | 0.161 |
| Journeyman | 1.92 | 2.02 | 5.05 | 0.95 | 0.380 | 0.190 |
| Master | 2.28 | 2.74 | 5.18 | 1.16 | 0.470 | 0.233 |
| Legend | 2.52 | 3.10 | 5.31 | 1.33 | 0.530 | 0.265 |

## Milestones for a new character (median kills, 300 runs, capped at 3000)
| Milestone | Novice | Apprentice | Journeyman | Master | Legend |
|---|---|---|---|---|---|
| First ether | 5 | 5 | 4 | 3 | 3 |
| Knowledge over 20 in one element (bench lists its abilities) | 42 | 34 | 29 | 23 | 21 |
| Hoarded ether makes a 50-affinity minion (can slot that element's abilities) | 149 | 119 | 101 | 83 | 73 |
| Core potential for the cheapest elemental library ability | 8 | 8 | 8 | 8 | 7 |
| Core potential for the median elemental library ability | 59 | 58 | 56 | 55 | 54 |
| Core potential 100 (one more minion ability slot when crafted) | 19 | 19 | 18 | 18 | 17 |
| Organ mass 50 (+50 max HP when crafted) | 30 | 24 | 20 | 14 | 13 |

## Ability strength (ability_strength.csv)
Strength = (damage + healing x 0.60) per cast x targets (areas: 2.0) + 10 per effect, x 1.25 if ranged (> 6 m). Suggested cost = strength x 0.40. DPS/HPS at the ability's cooldown (at most one cast per 1.0 s), listed (full-affinity) values.

### By ability type (median)
| Type | Abilities | Strength | DPS | HPS | Cost now | Suggested cost |
|---|---|---|---|---|---|---|
| AuraAbility | 16 | 140 | 14.0 | 0.0 | 56 | 56 |
| BeamAbility | 17 | 20 | 20.0 | 0.0 | 3 | 8 |
| ChargeAbility | 16 | 63 | 10.0 | 0.0 | 25 | 25 |
| ConjureAbility | 52 | 150 | 24.0 | 0.0 | 60 | 60 |
| DashAbility | 1 | 11 | 0.0 | 15.0 | 4 | 4 |
| MeleeAbility | 19 | 50 | 16.7 | 0.0 | 20 | 20 |
| ProjectileAbility | 30 | 50 | 15.0 | 0.0 | 20 | 20 |
| TargetMouseAbility | 3 | 38 | 6.7 | 0.0 | 15 | 15 |
| TeleportAbility | 34 | 125 | 16.7 | 0.0 | 50 | 50 |

### Healing abilities
| Ability | Heal per target | Targets | HPS | Cost | Suggested cost |
|---|---|---|---|---|---|
| Healing Spores | 54 | 2.0 | 54.0 | 32 CurrentPower | 32 |
| Healing Flow | 20 | 1.0 | 40.0 | 3 CurrentPower | 10 |
| Reverse Armageddon | 80 | 2.0 | 32.0 | 52 CurrentPower | 52 |
| Flash Heal | 50 | 1.0 | 25.0 | 15 CurrentHitpoints | 15 |
| Healing Orb | 45 | 1.0 | 22.5 | 14 CurrentPower | 14 |
| First-Aid | 39 | 1.0 | 19.5 | 9 CurrentPower | 9 |
| Dashing Heal | 15 | 1.0 | 15.0 | 4 CurrentPower | 4 |
| Healing Spores Portal | 54 | 1.0 | 9.0 | 41 CurrentPower | 41 |
| Healing Port | 50 | 1.0 | 8.3 | 40 CurrentPower | 40 |
| Healing Aura | 30 | 2.0 | 6.7 | 14 CurrentPower | 14 |
| Grasping Vines | 10 | 2.0 | 4.0 | 26 CurrentPower | 26 |

### Furthest from their suggested cost (x2 or more)
| Ability | Type | Strength | DPS | Cost now | Suggested |
|---|---|---|---|---|---|
| Rainbow Aura | AuraAbility | 1920 | 192.0 | 40 | 768 |
| Gravity Well | ConjureAbility | 18 | 0.8 | 40 | 7 |

## Fights (1000 per row; no movement or misses, see fights.csv)
- Player: 100 HP, 250 power, regen 2.00 HP / 2.00 power per 2.00s
- Minion prefab: 100 HP, 100 power, regen 1.00 HP / 2.00 power per 1.00s

| Scenario | Variant | Opponents | Allies win | Player survives | Minion survives | Median s | Minion starved |
|---|---|---|---|---|---|---|---|
| Player alone, no attack | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.1 | 0.00 |
| Player alone with Fire Ball | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.0 | 0.00 |
| Player alone, no attack | - | 1 creature L3 | 0.00 | 0.00 | 1.00 | 3.5 | 0.00 |
| Player alone with Fire Ball | - | 1 creature L3 | 0.00 | 0.00 | 1.00 | 3.5 | 0.00 |
| Starter minion [Party level 3] | Current | 1 creature L2 | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Starter minion [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L2 | 0.22 | 1.00 | 0.22 | 7.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.9 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L2 | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 2.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L2 | 0.21 | 1.00 | 0.21 | 7.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.6 | 0.00 |
| Player alone, no attack [Slash 50] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.0 | 0.00 |
| Starter minion, no healer [Slash 50] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Player alone, no attack [Slash 30] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 8.5 | 0.00 |
| Starter minion, no healer [Slash 30] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 4.6 | 0.00 |
| Player alone, no attack [Slash 20] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 20.5 | 0.00 |
| Starter minion, no healer [Slash 20] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 8.8 | 0.00 |
| Starter minion | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Current | Novice wave | 0.85 | 0.86 | 0.85 | 0.7 | 0.00 |
| Starter minion | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Current | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Minion +100 core + player | Current | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Current | Novice wave | 0.87 | 0.87 | 0.87 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.8 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.2 | 0.00 |
| Starter minion + player | Minion HP x2 | Novice wave | 0.88 | 0.89 | 0.88 | 0.7 | 0.00 |
| Starter minion | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.1 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 11.9 | 0.00 |
| Minion +50 organ + player | Minion HP x2 | Novice wave | 0.93 | 0.93 | 0.93 | 0.7 | 0.00 |
| Minion +50 organ | Minion HP x2 | 3 L0 creatures at once | 0.85 | 1.00 | 0.85 | 8.4 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.7 | 0.00 |
| Minion +100 core + player | Minion HP x2 | Novice wave | 0.89 | 0.90 | 0.89 | 0.7 | 0.00 |
| Minion +100 core | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L3 | 0.29 | 1.00 | 0.29 | 12.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion HP x2 | Novice wave | 0.94 | 0.94 | 0.94 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 3 L0 creatures at once | 0.55 | 1.00 | 0.55 | 8.4 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Starter minion + player | Minion power regen x2 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Starter minion | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.7 | 0.00 |
| Minion +50 organ + player | Minion power regen x2 | Novice wave | 0.87 | 0.88 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Minion +100 core + player | Minion power regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x2 | Novice wave | 0.87 | 0.88 | 0.87 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.8 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Starter minion + player | Minion power regen x3 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Starter minion | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.2 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Minion power regen x3 | Novice wave | 0.88 | 0.88 | 0.88 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Minion +100 core + player | Minion power regen x3 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x3 | Novice wave | 0.87 | 0.87 | 0.87 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Minion health regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Starter minion | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ + player | Minion health regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 4.4 | 0.00 |
| Minion +100 core + player | Minion health regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Minion +100 core | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.4 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion health regen x2 | Novice wave | 0.88 | 0.88 | 0.88 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.8 | 0.00 |

### The player as healer (their main role): minion + healing player
| Minion + healer | Variant | Opponents | Allies win | Median s | Healing per s | Heals per fight | Waves survived (of 10) |
|---|---|---|---|---|---|---|---|
| Starter minion + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 17.7 | 0.3 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 18.6 | 2.2 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L2 | 0.90 | 11.8 | 19.2 | 6.7 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L3 | 0.00 | 15.0 | 13.3 | 5.4 |  |
| Starter minion + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 6.4 | 0.9 |  |
| Starter minion + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.3 (0.40 all) |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.5 | 16.3 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 18.7 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L2 | 1.00 | 11.8 | 19.4 | 6.6 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L3 | 0.14 | 20.3 | 15.7 | 8.4 |  |
| Minion +50 organ + healer: First-Aid | Current | 3 L0 creatures at once | 0.58 | 8.3 | 13.6 | 3.1 |  |
| Minion +50 organ + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.3 (0.44 all) |
| Minion +100 core + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.5 | 17.1 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.6 | 18.7 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L2 | 0.94 | 11.8 | 19.2 | 6.8 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L3 | 0.03 | 16.5 | 13.9 | 6.1 |  |
| Minion +100 core + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 6.3 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.0 (0.37 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L0 | 1.00 | 1.0 | 22.6 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L1 | 1.00 | 1.6 | 25.9 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L2 | 1.00 | 8.8 | 18.8 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L3 | 0.63 | 12.8 | 17.5 | 7.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 3 L0 creatures at once | 0.37 | 8.1 | 11.7 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 7.1 (0.52 all) |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.6 | 14.7 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 22.8 | 3.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 26.3 | 10.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.71 | 20.8 | 27.8 | 20.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.50 | 8.1 | 20.1 | 4.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.5 (0.53 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.6 | 15.3 | 0.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.5 | 22.5 | 3.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 24.9 | 9.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.67 | 20.8 | 25.8 | 20.1 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.99 | 8.5 | 31.8 | 7.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.9 (0.66 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.6 | 14.8 | 0.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.5 | 22.2 | 2.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 25.9 | 10.1 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.66 | 20.8 | 27.0 | 20.7 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.48 | 6.0 | 19.8 | 4.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 6.9 (0.47 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 1.1 | 22.9 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 1.6 | 32.4 | 1.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.67 | 12.8 | 24.1 | 15.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.91 | 8.9 | 30.9 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.9 (0.62 all) |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 18.4 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 18.7 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.89 | 11.8 | 19.1 | 6.7 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.01 | 14.9 | 13.4 | 5.5 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 6.3 | 0.9 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.0 (0.36 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 16.5 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 18.7 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 19.3 | 6.7 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.14 | 20.2 | 15.6 | 8.4 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.60 | 8.3 | 13.8 | 3.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.4 (0.42 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 17.5 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 18.7 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.94 | 11.8 | 19.2 | 6.8 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.02 | 16.3 | 14.0 | 6.1 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 6.4 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.1 (0.38 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 1.1 | 21.8 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 1.5 | 26.2 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 18.9 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.74 | 12.9 | 18.1 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.36 | 8.1 | 11.4 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.50 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 14.9 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 22.6 | 3.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 26.3 | 10.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.64 | 20.9 | 27.1 | 20.6 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.47 | 6.0 | 19.5 | 4.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.1 (0.53 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 14.8 | 0.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 22.5 | 3.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 24.7 | 9.1 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.66 | 20.8 | 25.8 | 20.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.98 | 8.6 | 31.7 | 7.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.8 (0.64 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 14.8 | 0.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 22.5 | 3.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 25.9 | 10.2 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.66 | 20.8 | 27.1 | 20.6 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.49 | 6.0 | 19.5 | 4.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.2 (0.53 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 24.0 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 1.5 | 32.4 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 1.00 | 12.8 | 29.3 | 12.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.92 | 9.0 | 31.1 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 8.2 (0.70 all) |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 17.9 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 18.8 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.87 | 11.8 | 19.1 | 6.8 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.01 | 15.3 | 13.4 | 5.5 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.2 | 6.4 | 0.9 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.3 (0.40 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 16.5 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 18.6 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 19.4 | 6.7 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.13 | 20.3 | 15.6 | 8.4 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.58 | 8.3 | 13.6 | 3.1 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.6 (0.42 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 17.1 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 18.5 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.92 | 11.8 | 19.1 | 6.7 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.02 | 16.4 | 13.9 | 6.1 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.3 | 6.3 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.0 (0.36 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 1.0 | 21.2 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 1.6 | 25.9 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 18.9 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.73 | 12.9 | 18.0 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.36 | 8.1 | 11.6 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.50 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 14.9 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 22.3 | 2.9 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 26.1 | 10.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.67 | 20.8 | 27.4 | 20.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.49 | 8.1 | 19.9 | 4.1 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.4 (0.55 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 13.2 | 0.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 22.4 | 3.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.9 | 24.7 | 9.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.67 | 20.8 | 26.0 | 20.1 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.99 | 8.5 | 31.7 | 7.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 8.4 (0.70 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 15.3 | 0.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 22.3 | 3.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 25.9 | 10.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.66 | 20.8 | 27.2 | 20.6 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.50 | 8.1 | 20.2 | 4.2 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.8 (0.45 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 1.1 | 23.9 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 1.6 | 31.3 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 1.00 | 12.8 | 29.1 | 12.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.89 | 8.9 | 30.5 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 8.5 (0.74 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 11.9 | 26.4 | 10.4 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.68 | 20.8 | 27.1 | 20.3 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 6.6 (0.44 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 8.8 | 23.3 | 5.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.67 | 12.8 | 24.2 | 15.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 7.9 (0.64 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 11.8 | 26.3 | 10.2 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.68 | 20.8 | 26.5 | 20.2 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 7.4 (0.53 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 8.8 | 23.3 | 5.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.66 | 12.8 | 24.1 | 15.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 7.8 (0.63 all) |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 0.6 | 16.3 | 0.3 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 0.89 | 11.8 | 19.1 | 6.7 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.00 | 15.3 | 13.4 | 5.5 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.00 | 5.3 | 6.4 | 0.9 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 5.6 (0.33 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 1.1 | 21.6 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 18.8 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.66 | 12.8 | 17.6 | 7.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.36 | 8.1 | 11.5 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 7.3 (0.54 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 0.5 | 15.7 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 11.8 | 26.4 | 10.4 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.68 | 20.8 | 27.7 | 20.4 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.50 | 8.1 | 20.1 | 4.2 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.8 (0.48 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 1.1 | 23.8 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.65 | 12.8 | 23.9 | 15.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.90 | 9.0 | 30.8 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 7.9 (0.62 all) |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 4.5 | 18.7 | 2.2 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 0.00 | 120.1 | 10.4 | 32.7 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 35.7 | 13.8 | 21.9 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.00 | 5.3 | 7.4 | 1.0 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 5.3 (0.28 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 1.5 | 26.1 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 17.3 | 5.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 120.1 | 12.3 | 34.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.97 | 9.6 | 19.9 | 4.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 7.3 (0.54 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 4.5 | 16.5 | 2.5 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 0.00 | 120.1 | 8.3 | 32.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 66.1 | 13.8 | 26.4 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 0.77 | 17.4 | 17.5 | 7.4 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 6.1 (0.38 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 1.5 | 26.8 | 1.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 19.0 | 7.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 120.1 | 10.4 | 30.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 1.00 | 9.5 | 27.8 | 7.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 7.9 (0.65 all) |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 15.1 | 3.8 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 10.3 | 32.5 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 120.1 | 12.8 | 36.4 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 0.00 | 20.2 | 7.1 | 2.4 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 4.6 (0.19 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 4.5 | 12.3 | 1.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.67 | 15.6 | 13.2 | 12.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 120.1 | 11.8 | 36.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 1.00 | 14.6 | 16.2 | 6.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 6.7 (0.48 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 13.8 | 4.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 7.8 | 32.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 93.9 | 11.2 | 28.2 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 0.61 | 60.8 | 5.8 | 13.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 5.0 (0.24 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 4.6 | 14.9 | 2.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.65 | 15.6 | 13.4 | 16.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 120.1 | 9.3 | 31.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 1.00 | 14.6 | 19.8 | 8.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 7.1 (0.50 all) |

### Minion sustain: Novice waves in a row (a wave every 50s, regeneration only in between)
| Minion | Variant | Mean waves survived (of 10) | Survives all |
|---|---|---|---|
| Starter minion, no healer [Slash 50] | Current | 4.8 | 0.22 |
| Starter minion, no healer [Slash 30] | Current | 2.3 | 0.01 |
| Starter minion, no healer [Slash 20] | Current | 0.8 | 0.00 |
| Starter minion | Current | 4.8 | 0.22 |
| Starter minion + player healing (First-Aid) | Current | 5.9 | 0.36 |
| Minion +50 organ | Current | 5.3 | 0.28 |
| Minion +50 organ + player healing (First-Aid) | Current | 6.7 | 0.46 |
| Minion +100 core | Current | 4.8 | 0.21 |
| Minion +100 core + player healing (First-Aid) | Current | 6.2 | 0.39 |
| Minion +50 organ +100 core, 50 Cold | Current | 5.4 | 0.27 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Current | 6.8 | 0.48 |
| Starter minion | Minion HP x2 | 5.7 | 0.34 |
| Starter minion + player healing (First-Aid) | Minion HP x2 | 7.3 | 0.54 |
| Minion +50 organ | Minion HP x2 | 5.8 | 0.36 |
| Minion +50 organ + player healing (First-Aid) | Minion HP x2 | 8.2 | 0.70 |
| Minion +100 core | Minion HP x2 | 5.5 | 0.29 |
| Minion +100 core + player healing (First-Aid) | Minion HP x2 | 7.4 | 0.56 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 6.8 | 0.49 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion HP x2 | 8.0 | 0.66 |
| Starter minion | Minion power regen x2 | 4.6 | 0.23 |
| Starter minion + player healing (First-Aid) | Minion power regen x2 | 5.9 | 0.34 |
| Minion +50 organ | Minion power regen x2 | 5.0 | 0.23 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x2 | 6.5 | 0.44 |
| Minion +100 core | Minion power regen x2 | 4.9 | 0.23 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x2 | 5.8 | 0.35 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 5.1 | 0.28 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x2 | 7.0 | 0.52 |
| Starter minion | Minion power regen x3 | 4.6 | 0.18 |
| Starter minion + player healing (First-Aid) | Minion power regen x3 | 5.8 | 0.34 |
| Minion +50 organ | Minion power regen x3 | 5.4 | 0.31 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x3 | 7.0 | 0.47 |
| Minion +100 core | Minion power regen x3 | 4.9 | 0.22 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x3 | 6.0 | 0.36 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 5.2 | 0.26 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x3 | 7.1 | 0.51 |
| Starter minion | Minion health regen x2 | 4.5 | 0.20 |
| Starter minion + player healing (First-Aid) | Minion health regen x2 | 5.5 | 0.34 |
| Minion +50 organ | Minion health regen x2 | 5.2 | 0.26 |
| Minion +50 organ + player healing (First-Aid) | Minion health regen x2 | 6.9 | 0.46 |
| Minion +100 core | Minion health regen x2 | 4.7 | 0.22 |
| Minion +100 core + player healing (First-Aid) | Minion health regen x2 | 6.3 | 0.42 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 5.3 | 0.30 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion health regen x2 | 6.8 | 0.47 |
