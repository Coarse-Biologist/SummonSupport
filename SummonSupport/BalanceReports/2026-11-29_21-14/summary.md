# Balance report 2026-11-29 21:17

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
Strength = (damage + healing x 1.00) per cast x targets (areas: 2.0) + 10 per effect, x 1.25 if ranged (> 6 m). Suggested cost = strength x 0.40. DPS/HPS at the ability's cooldown (at most one cast per 1.0 s), listed (full-affinity) values.

### By ability type (median)
| Type | Abilities | Strength | DPS | HPS | Cost now | Suggested cost |
|---|---|---|---|---|---|---|
| AuraAbility | 16 | 140 | 14.0 | 0.0 | 56 | 56 |
| BeamAbility | 17 | 20 | 20.0 | 0.0 | 3 | 8 |
| ChargeAbility | 16 | 63 | 10.0 | 0.0 | 25 | 25 |
| ConjureAbility | 52 | 150 | 24.0 | 0.0 | 60 | 60 |
| DashAbility | 1 | 19 | 0.0 | 15.0 | 8 | 8 |
| MeleeAbility | 19 | 50 | 16.7 | 0.0 | 20 | 20 |
| ProjectileAbility | 30 | 50 | 15.0 | 0.0 | 20 | 20 |
| TargetMouseAbility | 3 | 63 | 6.7 | 0.0 | 25 | 25 |
| TeleportAbility | 34 | 130 | 16.7 | 0.0 | 52 | 52 |

### Healing abilities
| Ability | Heal per target | Targets | HPS | Cost | Suggested cost |
|---|---|---|---|---|---|
| Healing Spores | 54 | 2.0 | 54.0 | 54 CurrentPower | 54 |
| Healing Flow | 20 | 1.0 | 40.0 | 3 CurrentPower | 16 |
| Reverse Armageddon | 80 | 2.0 | 32.0 | 84 CurrentPower | 84 |
| Flash Heal | 50 | 1.0 | 25.0 | 25 CurrentHitpoints | 25 |
| Dashing Heal | 15 | 1.0 | 15.0 | 8 CurrentPower | 8 |
| Healing Orb | 30 | 1.0 | 15.0 | 15 CurrentPower | 15 |
| First-Aid | 25 | 1.0 | 12.5 | 10 CurrentPower | 10 |
| Healing Spores Portal | 54 | 1.0 | 9.0 | 52 CurrentPower | 52 |
| Healing Port | 50 | 1.0 | 8.3 | 50 CurrentPower | 50 |
| Healing Aura | 30 | 2.0 | 6.7 | 24 CurrentPower | 24 |
| Grasping Vines | 10 | 2.0 | 4.0 | 30 CurrentPower | 30 |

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
| Starter minion [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 2.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L2 | 0.20 | 1.00 | 0.20 | 7.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.0 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L2 | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 2.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L2 | 0.24 | 1.00 | 0.24 | 7.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.7 | 0.00 |
| Player alone, no attack [Slash 50] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.0 | 0.00 |
| Starter minion, no healer [Slash 50] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Player alone, no attack [Slash 30] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 8.5 | 0.00 |
| Starter minion, no healer [Slash 30] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 4.6 | 0.00 |
| Player alone, no attack [Slash 20] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 20.6 | 0.00 |
| Starter minion, no healer [Slash 20] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 8.8 | 0.00 |
| Starter minion | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Current | Novice wave | 0.87 | 0.87 | 0.87 | 0.6 | 0.00 |
| Starter minion | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Current | Novice wave | 0.87 | 0.88 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Minion +100 core + player | Current | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Current | Novice wave | 0.86 | 0.86 | 0.86 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.8 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.2 | 0.00 |
| Starter minion + player | Minion HP x2 | Novice wave | 0.85 | 0.86 | 0.85 | 0.7 | 0.00 |
| Starter minion | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 11.9 | 0.00 |
| Minion +50 organ + player | Minion HP x2 | Novice wave | 0.92 | 0.92 | 0.92 | 0.7 | 0.00 |
| Minion +50 organ | Minion HP x2 | 3 L0 creatures at once | 0.83 | 1.00 | 0.83 | 8.4 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.7 | 0.00 |
| Minion +100 core + player | Minion HP x2 | Novice wave | 0.89 | 0.90 | 0.89 | 0.7 | 0.00 |
| Minion +100 core | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L3 | 0.28 | 1.00 | 0.28 | 12.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion HP x2 | Novice wave | 0.94 | 0.95 | 0.94 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 3 L0 creatures at once | 0.52 | 1.00 | 0.52 | 8.3 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Minion power regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Starter minion | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.7 | 0.00 |
| Minion +50 organ + player | Minion power regen x2 | Novice wave | 0.88 | 0.88 | 0.88 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Minion +100 core + player | Minion power regen x2 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x2 | Novice wave | 0.88 | 0.88 | 0.88 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.8 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Minion power regen x3 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Starter minion | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Minion power regen x3 | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Minion +100 core + player | Minion power regen x3 | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x3 | Novice wave | 0.88 | 0.88 | 0.88 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Minion health regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Starter minion | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ + player | Minion health regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 4.4 | 0.00 |
| Minion +100 core + player | Minion health regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +100 core | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.5 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion health regen x2 | Novice wave | 0.88 | 0.89 | 0.88 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |

### The player as healer (their main role): minion + healing player
| Minion + healer | Variant | Opponents | Allies win | Median s | Healing per s | Heals per fight | Waves survived (of 10) |
|---|---|---|---|---|---|---|---|
| Starter minion + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 11.4 | 0.3 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L2 | 0.20 | 14.3 | 9.0 | 5.1 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L3 | 0.00 | 10.7 | 6.8 | 3.0 |  |
| Starter minion + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Starter minion + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 5.1 (0.26 all) |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 11.5 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L2 | 0.69 | 11.8 | 11.4 | 6.2 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L3 | 0.00 | 14.4 | 8.6 | 5.0 |  |
| Minion +50 organ + healer: First-Aid | Current | 3 L0 creatures at once | 0.29 | 8.3 | 6.2 | 2.6 |  |
| Minion +50 organ + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 5.8 (0.37 all) |
| Minion +100 core + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 12.2 | 0.4 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 12.0 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L2 | 0.27 | 14.4 | 9.3 | 5.2 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L3 | 0.00 | 11.0 | 7.0 | 3.3 |  |
| Minion +100 core + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 4.0 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 5.4 (0.27 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L0 | 1.00 | 1.1 | 14.2 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L1 | 1.00 | 1.5 | 16.7 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L3 | 0.15 | 14.2 | 9.2 | 5.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 3 L0 creatures at once | 0.16 | 8.1 | 5.6 | 2.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.2 (0.41 all) |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.5 | 14.5 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 19.3 | 3.5 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 22.1 | 11.8 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.59 | 20.7 | 22.8 | 19.6 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.22 | 5.7 | 11.4 | 3.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.1 (0.51 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.5 | 14.1 | 0.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 19.3 | 3.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 21.6 | 11.2 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.64 | 20.9 | 22.1 | 20.2 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.88 | 8.5 | 23.5 | 7.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.4 (0.57 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.6 | 15.5 | 0.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.5 | 18.9 | 3.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.8 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.61 | 20.8 | 22.6 | 19.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.27 | 5.7 | 12.2 | 3.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.2 (0.52 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 1.0 | 22.0 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 1.5 | 28.4 | 1.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 8.8 | 20.2 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.66 | 12.8 | 21.2 | 14.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.62 | 8.5 | 19.9 | 6.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.5 (0.57 all) |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 11.7 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 11.8 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.18 | 14.4 | 8.9 | 5.1 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.00 | 10.8 | 6.8 | 3.0 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 5.4 (0.30 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 11.7 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.67 | 11.8 | 11.3 | 6.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.00 | 14.3 | 8.6 | 5.0 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.31 | 8.3 | 6.4 | 2.6 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.1 (0.36 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 12.4 | 0.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.27 | 14.3 | 9.3 | 5.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.00 | 11.0 | 7.0 | 3.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 4.0 | 0.8 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 5.2 (0.28 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 13.1 | 0.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 1.5 | 16.8 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.16 | 14.1 | 9.3 | 5.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.15 | 8.1 | 5.5 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.6 (0.42 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 14.5 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 19.4 | 3.6 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 22.1 | 11.8 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.60 | 20.8 | 22.7 | 19.7 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.22 | 5.7 | 11.4 | 3.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.6 (0.41 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 15.3 | 0.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 19.2 | 3.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.66 | 20.8 | 22.5 | 20.1 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.88 | 8.5 | 23.6 | 7.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.1 (0.55 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 13.5 | 0.4 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 19.0 | 3.6 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 21.8 | 11.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.64 | 20.8 | 22.6 | 19.8 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.27 | 5.7 | 12.1 | 3.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.8 (0.45 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 21.1 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 1.6 | 27.7 | 1.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 20.3 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 1.00 | 12.8 | 24.5 | 14.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.63 | 8.5 | 20.3 | 6.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.5 (0.57 all) |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 11.3 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.18 | 14.4 | 8.9 | 5.1 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 10.7 | 6.8 | 3.0 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.2 | 4.0 | 0.8 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 5.3 (0.28 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 11.0 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.69 | 11.8 | 11.3 | 6.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 14.4 | 8.6 | 5.0 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.28 | 8.3 | 6.1 | 2.6 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.1 (0.34 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 10.5 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 12.0 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.29 | 14.2 | 9.4 | 5.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 11.0 | 7.0 | 3.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 5.4 (0.31 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 1.1 | 13.3 | 0.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 1.6 | 16.7 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.13 | 14.4 | 9.2 | 5.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.16 | 8.1 | 5.6 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.5 (0.41 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 15.3 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 19.4 | 3.6 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.9 | 22.1 | 12.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.57 | 20.8 | 22.6 | 19.8 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.22 | 5.8 | 11.4 | 3.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.8 (0.49 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 16.1 | 0.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 19.1 | 3.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 21.6 | 11.2 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.68 | 20.8 | 22.6 | 20.2 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.85 | 8.5 | 23.0 | 7.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.5 (0.58 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 16.0 | 0.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 19.0 | 3.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.7 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.63 | 20.8 | 22.5 | 19.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.27 | 5.7 | 11.8 | 3.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.7 (0.46 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 1.0 | 22.1 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 1.5 | 27.6 | 1.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 20.3 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 1.00 | 12.8 | 24.4 | 13.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.62 | 8.5 | 20.0 | 6.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 8.1 (0.65 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 11.8 | 22.3 | 11.8 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.53 | 20.8 | 22.3 | 19.2 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 6.7 (0.48 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 8.8 | 20.5 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.69 | 12.8 | 21.3 | 14.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 7.4 (0.58 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 11.8 | 22.3 | 11.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.45 | 20.7 | 21.2 | 17.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 6.7 (0.47 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 8.8 | 20.5 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.68 | 12.8 | 21.4 | 15.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 7.3 (0.52 all) |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 0.6 | 11.7 | 0.3 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 0.18 | 14.3 | 8.9 | 5.1 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.00 | 10.8 | 6.8 | 3.0 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 4.9 (0.23 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 1.1 | 14.2 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.16 | 14.1 | 9.3 | 5.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.13 | 8.1 | 5.4 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.3 (0.41 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 0.5 | 15.8 | 0.5 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 11.8 | 22.2 | 12.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.61 | 20.8 | 22.8 | 19.8 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.22 | 5.8 | 11.6 | 3.3 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.4 (0.43 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 1.0 | 21.9 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 20.1 | 6.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.70 | 12.8 | 21.5 | 14.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.63 | 8.5 | 20.1 | 6.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 7.8 (0.61 all) |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 4.6 | 11.9 | 2.2 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 0.00 | 40.7 | 7.5 | 13.1 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 15.6 | 8.1 | 5.3 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.00 | 5.2 | 4.8 | 1.0 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 4.4 (0.19 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 1.5 | 16.8 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 12.3 | 6.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 21.9 | 9.4 | 9.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.48 | 20.1 | 7.4 | 3.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 6.6 (0.44 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 4.5 | 15.1 | 2.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 0.00 | 120.1 | 6.3 | 27.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 41.3 | 13.5 | 22.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 0.05 | 5.4 | 10.1 | 2.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 5.3 (0.30 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 1.6 | 22.8 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 1.00 | 11.7 | 16.4 | 8.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 59.8 | 10.4 | 24.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 1.00 | 9.5 | 24.9 | 8.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 7.6 (0.59 all) |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 10.8 | 4.1 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 6.8 | 32.4 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 20.2 | 8.7 | 8.8 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 0.00 | 5.6 | 5.1 | 1.3 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 4.7 (0.21 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 4.6 | 11.2 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.66 | 15.6 | 9.7 | 14.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 31.9 | 8.7 | 15.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 0.86 | 14.6 | 10.9 | 6.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 6.5 (0.42 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 10.8 | 4.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 5.6 | 29.7 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 53.4 | 10.9 | 22.5 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 0.55 | 60.6 | 5.2 | 13.8 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 4.7 (0.21 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 4.5 | 11.7 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.67 | 15.6 | 11.4 | 15.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 93.8 | 7.6 | 26.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 1.00 | 14.6 | 16.7 | 9.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 7.8 (0.61 all) |

### Minion sustain: Novice waves in a row (a wave every 50s, regeneration only in between)
| Minion | Variant | Mean waves survived (of 10) | Survives all |
|---|---|---|---|
| Starter minion, no healer [Slash 50] | Current | 4.5 | 0.18 |
| Starter minion, no healer [Slash 30] | Current | 2.1 | 0.01 |
| Starter minion, no healer [Slash 20] | Current | 0.8 | 0.00 |
| Starter minion | Current | 4.4 | 0.18 |
| Starter minion + player healing (First-Aid) | Current | 5.1 | 0.27 |
| Minion +50 organ | Current | 4.8 | 0.24 |
| Minion +50 organ + player healing (First-Aid) | Current | 6.2 | 0.38 |
| Minion +100 core | Current | 4.4 | 0.20 |
| Minion +100 core + player healing (First-Aid) | Current | 5.3 | 0.28 |
| Minion +50 organ +100 core, 50 Cold | Current | 5.1 | 0.26 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Current | 6.2 | 0.36 |
| Starter minion | Minion HP x2 | 5.2 | 0.29 |
| Starter minion + player healing (First-Aid) | Minion HP x2 | 6.6 | 0.45 |
| Minion +50 organ | Minion HP x2 | 6.0 | 0.38 |
| Minion +50 organ + player healing (First-Aid) | Minion HP x2 | 7.1 | 0.53 |
| Minion +100 core | Minion HP x2 | 5.6 | 0.31 |
| Minion +100 core + player healing (First-Aid) | Minion HP x2 | 6.9 | 0.47 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 6.9 | 0.51 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion HP x2 | 8.0 | 0.65 |
| Starter minion | Minion power regen x2 | 4.6 | 0.22 |
| Starter minion + player healing (First-Aid) | Minion power regen x2 | 5.0 | 0.22 |
| Minion +50 organ | Minion power regen x2 | 4.9 | 0.21 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x2 | 6.2 | 0.36 |
| Minion +100 core | Minion power regen x2 | 5.1 | 0.25 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x2 | 5.5 | 0.30 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 5.3 | 0.28 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x2 | 6.4 | 0.42 |
| Starter minion | Minion power regen x3 | 4.7 | 0.24 |
| Starter minion + player healing (First-Aid) | Minion power regen x3 | 5.1 | 0.26 |
| Minion +50 organ | Minion power regen x3 | 5.3 | 0.29 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x3 | 5.6 | 0.34 |
| Minion +100 core | Minion power regen x3 | 4.2 | 0.17 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x3 | 5.4 | 0.32 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 4.9 | 0.23 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x3 | 6.2 | 0.40 |
| Starter minion | Minion health regen x2 | 4.0 | 0.14 |
| Starter minion + player healing (First-Aid) | Minion health regen x2 | 5.3 | 0.27 |
| Minion +50 organ | Minion health regen x2 | 5.3 | 0.29 |
| Minion +50 organ + player healing (First-Aid) | Minion health regen x2 | 5.9 | 0.33 |
| Minion +100 core | Minion health regen x2 | 4.8 | 0.21 |
| Minion +100 core + player healing (First-Aid) | Minion health regen x2 | 5.9 | 0.33 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 5.2 | 0.27 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion health regen x2 | 6.6 | 0.47 |
