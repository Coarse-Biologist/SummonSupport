# Balance report 2026-11-29 21:42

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
| ProjectileAbility | 30 | 56 | 15.0 | 0.0 | 22 | 22 |
| TargetMouseAbility | 3 | 63 | 6.7 | 0.0 | 25 | 25 |
| TeleportAbility | 34 | 130 | 16.7 | 0.0 | 52 | 52 |

### Healing abilities
| Ability | Heal per target | Targets | HPS | Cost | Suggested cost |
|---|---|---|---|---|---|
| Healing Spores | 54 | 2.0 | 54.0 | 54 CurrentPower | 54 |
| Healing Flow | 20 | 1.0 | 40.0 | 3 CurrentPower | 16 |
| Reverse Armageddon | 80 | 2.0 | 32.0 | 84 CurrentPower | 84 |
| Flash Heal | 50 | 1.0 | 25.0 | 25 CurrentHitpoints | 25 |
| Healing Orb | 45 | 1.0 | 22.5 | 22 CurrentPower | 22 |
| First-Aid | 39 | 1.0 | 19.5 | 16 CurrentPower | 16 |
| Dashing Heal | 15 | 1.0 | 15.0 | 8 CurrentPower | 8 |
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
| Starter minion [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L2 | 0.22 | 1.00 | 0.22 | 7.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.9 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L2 | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 2.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L2 | 0.20 | 1.00 | 0.20 | 7.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.7 | 0.00 |
| Player alone, no attack [Slash 50] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.0 | 0.00 |
| Starter minion, no healer [Slash 50] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Player alone, no attack [Slash 30] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 8.5 | 0.00 |
| Starter minion, no healer [Slash 30] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 4.6 | 0.00 |
| Player alone, no attack [Slash 20] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 20.5 | 0.00 |
| Starter minion, no healer [Slash 20] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 8.8 | 0.00 |
| Starter minion | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Starter minion + player | Current | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Starter minion | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Current | Novice wave | 0.89 | 0.89 | 0.89 | 0.7 | 0.00 |
| Minion +50 organ | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Minion +100 core + player | Current | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Current | Novice wave | 0.88 | 0.89 | 0.88 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.2 | 0.00 |
| Starter minion + player | Minion HP x2 | Novice wave | 0.89 | 0.89 | 0.89 | 0.6 | 0.00 |
| Starter minion | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.1 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 11.9 | 0.00 |
| Minion +50 organ + player | Minion HP x2 | Novice wave | 0.93 | 0.93 | 0.93 | 0.7 | 0.00 |
| Minion +50 organ | Minion HP x2 | 3 L0 creatures at once | 0.85 | 1.00 | 0.85 | 8.4 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.7 | 0.00 |
| Minion +100 core + player | Minion HP x2 | Novice wave | 0.89 | 0.89 | 0.89 | 0.6 | 0.00 |
| Minion +100 core | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L3 | 0.28 | 1.00 | 0.28 | 12.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion HP x2 | Novice wave | 0.92 | 0.93 | 0.92 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 3 L0 creatures at once | 0.55 | 1.00 | 0.55 | 8.3 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Starter minion + player | Minion power regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.6 | 0.00 |
| Starter minion | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Minion power regen x2 | Novice wave | 0.88 | 0.88 | 0.88 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Minion +100 core + player | Minion power regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x2 | Novice wave | 0.89 | 0.89 | 0.89 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Starter minion + player | Minion power regen x3 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Starter minion | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.7 | 0.00 |
| Minion +50 organ + player | Minion power regen x3 | Novice wave | 0.88 | 0.89 | 0.88 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.5 | 0.00 |
| Minion +100 core + player | Minion power regen x3 | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x3 | Novice wave | 0.87 | 0.87 | 0.87 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.4 | 0.00 |
| Starter minion + player | Minion health regen x2 | Novice wave | 0.88 | 0.89 | 0.88 | 0.7 | 0.00 |
| Starter minion | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.1 | 0.00 |
| Minion +50 organ + player | Minion health regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 4.3 | 0.00 |
| Minion +100 core + player | Minion health regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +100 core | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.5 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion health regen x2 | Novice wave | 0.88 | 0.89 | 0.88 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |

### The player as healer (their main role): minion + healing player
| Minion + healer | Variant | Opponents | Allies win | Median s | Healing per s | Heals per fight | Waves survived (of 10) |
|---|---|---|---|---|---|---|---|
| Starter minion + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 17.7 | 0.3 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 18.6 | 2.2 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L2 | 0.90 | 11.8 | 19.2 | 6.7 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L3 | 0.00 | 14.9 | 13.3 | 5.4 |  |
| Starter minion + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 6.4 | 0.9 |  |
| Starter minion + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.2 (0.39 all) |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.5 | 16.4 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 18.7 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L2 | 1.00 | 11.8 | 19.4 | 6.6 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L3 | 0.13 | 20.4 | 15.6 | 8.4 |  |
| Minion +50 organ + healer: First-Aid | Current | 3 L0 creatures at once | 0.58 | 8.3 | 13.6 | 3.1 |  |
| Minion +50 organ + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.2 (0.43 all) |
| Minion +100 core + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.5 | 17.0 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.6 | 18.7 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L2 | 0.94 | 11.8 | 19.2 | 6.8 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L3 | 0.03 | 16.5 | 13.8 | 6.1 |  |
| Minion +100 core + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 6.3 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.0 (0.37 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L0 | 1.00 | 1.0 | 22.6 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L1 | 1.00 | 1.6 | 25.9 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L2 | 1.00 | 8.8 | 18.8 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L3 | 0.62 | 12.9 | 17.4 | 7.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 3 L0 creatures at once | 0.37 | 8.1 | 11.6 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 7.0 (0.52 all) |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.6 | 14.5 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 22.8 | 3.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 25.8 | 10.1 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.17 | 23.2 | 21.6 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.49 | 8.1 | 19.8 | 4.1 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 6.8 (0.44 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.5 | 14.2 | 0.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.5 | 22.5 | 3.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 24.6 | 9.2 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.56 | 20.9 | 22.1 | 13.8 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.99 | 8.5 | 31.7 | 7.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.8 (0.62 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.6 | 13.8 | 0.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.5 | 22.2 | 2.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 25.4 | 9.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.25 | 23.1 | 21.8 | 13.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.50 | 8.1 | 20.0 | 4.1 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 6.6 (0.44 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 1.1 | 24.8 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 1.6 | 32.7 | 1.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 8.8 | 22.6 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.65 | 12.8 | 25.0 | 11.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.92 | 8.9 | 30.8 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.8 (0.61 all) |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 17.6 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 18.7 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.86 | 11.8 | 19.0 | 6.7 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.01 | 15.2 | 13.4 | 5.5 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 6.2 | 0.8 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.0 (0.35 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 17.4 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 18.5 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.99 | 11.8 | 19.3 | 6.7 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.13 | 20.3 | 15.6 | 8.4 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.61 | 8.4 | 14.1 | 3.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.49 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 19.2 | 0.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 18.7 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.93 | 11.9 | 19.2 | 6.8 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.03 | 16.3 | 14.0 | 6.1 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 6.4 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.3 (0.39 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 20.9 | 0.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 1.6 | 25.9 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 18.8 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.73 | 12.8 | 18.0 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.36 | 8.1 | 11.7 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.3 (0.53 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 15.7 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 22.5 | 3.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 25.7 | 10.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.19 | 23.2 | 21.7 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.48 | 8.1 | 20.1 | 4.1 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.4 (0.44 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 14.1 | 0.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 22.6 | 3.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 24.6 | 9.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.58 | 20.9 | 22.2 | 13.8 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.99 | 8.5 | 31.7 | 7.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.4 (0.57 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 14.4 | 0.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 22.3 | 3.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 25.5 | 9.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.20 | 23.2 | 21.6 | 13.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.50 | 8.1 | 20.4 | 4.2 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.4 (0.43 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 23.0 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 1.5 | 31.2 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.92 | 12.8 | 26.9 | 11.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.90 | 8.9 | 30.4 | 7.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 8.1 (0.70 all) |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 18.8 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 18.6 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.87 | 11.8 | 19.0 | 6.7 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 15.0 | 13.3 | 5.4 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.3 | 6.4 | 0.9 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 5.6 (0.32 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 18.3 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 18.6 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 19.3 | 6.7 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.14 | 20.4 | 15.6 | 8.4 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.54 | 8.3 | 13.2 | 3.0 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.2 (0.55 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 17.5 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 18.6 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.94 | 11.8 | 19.2 | 6.8 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.03 | 16.4 | 13.9 | 6.1 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.3 | 6.2 | 0.8 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.5 (0.42 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 1.1 | 22.2 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 1.5 | 26.3 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 18.9 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.75 | 12.8 | 18.0 | 6.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.33 | 8.1 | 11.3 | 2.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.50 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 14.7 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 22.5 | 2.9 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 25.9 | 10.1 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.18 | 23.2 | 21.7 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.48 | 6.0 | 19.4 | 4.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.5 (0.43 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 13.9 | 0.3 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 22.7 | 3.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 24.6 | 9.1 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.56 | 20.9 | 22.2 | 13.8 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.99 | 8.5 | 31.9 | 7.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.9 (0.63 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 15.6 | 0.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 22.3 | 3.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 25.6 | 10.0 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.23 | 23.2 | 21.6 | 13.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.48 | 6.0 | 19.2 | 3.9 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.51 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 1.0 | 22.8 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 1.6 | 31.6 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.94 | 12.8 | 27.0 | 11.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.91 | 8.9 | 31.1 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 8.1 (0.64 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 11.8 | 26.0 | 10.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.20 | 23.3 | 21.5 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 6.4 (0.45 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 8.8 | 23.0 | 5.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.69 | 12.7 | 25.7 | 11.2 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 7.9 (0.65 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 11.8 | 25.9 | 10.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.23 | 23.6 | 21.0 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 6.9 (0.48 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 8.8 | 23.3 | 5.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.66 | 12.8 | 24.9 | 11.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 8.1 (0.69 all) |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 0.5 | 16.8 | 0.3 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 0.88 | 11.8 | 19.0 | 6.8 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.00 | 14.9 | 13.3 | 5.4 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.00 | 5.4 | 6.4 | 0.9 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.1 (0.38 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 1.0 | 22.3 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 18.8 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.63 | 12.8 | 17.5 | 7.2 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.34 | 8.1 | 11.3 | 2.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 7.2 (0.52 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 0.5 | 15.2 | 0.3 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 11.8 | 25.9 | 10.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.16 | 23.4 | 21.6 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.49 | 8.1 | 20.0 | 4.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.4 (0.41 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 1.0 | 22.5 | 0.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 22.7 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.65 | 12.8 | 25.0 | 11.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.89 | 8.9 | 30.2 | 6.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 8.0 (0.65 all) |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 4.5 | 18.5 | 2.2 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 0.00 | 120.1 | 7.1 | 21.4 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 36.0 | 12.7 | 13.7 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.00 | 5.3 | 7.4 | 1.0 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 4.7 (0.21 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 1.5 | 26.1 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 17.3 | 5.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 93.4 | 9.3 | 19.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.97 | 9.6 | 19.7 | 4.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 6.6 (0.49 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 4.6 | 16.4 | 2.5 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 0.00 | 55.2 | 7.9 | 14.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 26.8 | 16.4 | 13.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 0.78 | 17.4 | 17.7 | 7.5 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 5.9 (0.33 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 1.6 | 26.2 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 19.1 | 7.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 35.0 | 13.0 | 14.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 1.00 | 9.6 | 27.8 | 7.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 8.1 (0.66 all) |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 15.1 | 3.8 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 7.3 | 23.0 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 83.3 | 9.4 | 18.0 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 0.00 | 20.3 | 7.0 | 2.5 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 4.9 (0.23 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 4.6 | 12.3 | 1.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.68 | 15.6 | 12.8 | 11.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 120.1 | 7.5 | 21.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 1.00 | 14.5 | 16.2 | 6.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 6.7 (0.46 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 13.7 | 4.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.00 | 70.7 | 5.8 | 15.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 30.0 | 13.7 | 14.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 0.61 | 60.8 | 5.7 | 12.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 4.9 (0.18 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 4.5 | 14.8 | 2.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.67 | 15.6 | 13.2 | 12.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 43.3 | 9.9 | 14.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 1.00 | 14.5 | 19.7 | 8.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 7.5 (0.56 all) |

### Minion sustain: Novice waves in a row (a wave every 50s, regeneration only in between)
| Minion | Variant | Mean waves survived (of 10) | Survives all |
|---|---|---|---|
| Starter minion, no healer [Slash 50] | Current | 4.5 | 0.18 |
| Starter minion, no healer [Slash 30] | Current | 2.1 | 0.00 |
| Starter minion, no healer [Slash 20] | Current | 0.8 | 0.00 |
| Starter minion | Current | 4.2 | 0.16 |
| Starter minion + player healing (First-Aid) | Current | 5.6 | 0.33 |
| Minion +50 organ | Current | 5.0 | 0.26 |
| Minion +50 organ + player healing (First-Aid) | Current | 6.7 | 0.47 |
| Minion +100 core | Current | 5.0 | 0.22 |
| Minion +100 core + player healing (First-Aid) | Current | 5.7 | 0.33 |
| Minion +50 organ +100 core, 50 Cold | Current | 5.2 | 0.24 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Current | 6.9 | 0.51 |
| Starter minion | Minion HP x2 | 4.7 | 0.21 |
| Starter minion + player healing (First-Aid) | Minion HP x2 | 7.1 | 0.54 |
| Minion +50 organ | Minion HP x2 | 6.3 | 0.41 |
| Minion +50 organ + player healing (First-Aid) | Minion HP x2 | 8.6 | 0.74 |
| Minion +100 core | Minion HP x2 | 5.1 | 0.27 |
| Minion +100 core + player healing (First-Aid) | Minion HP x2 | 7.7 | 0.61 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 6.4 | 0.39 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion HP x2 | 8.2 | 0.68 |
| Starter minion | Minion power regen x2 | 5.0 | 0.22 |
| Starter minion + player healing (First-Aid) | Minion power regen x2 | 6.2 | 0.37 |
| Minion +50 organ | Minion power regen x2 | 5.0 | 0.24 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x2 | 6.8 | 0.43 |
| Minion +100 core | Minion power regen x2 | 4.6 | 0.24 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x2 | 6.0 | 0.35 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 5.1 | 0.25 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x2 | 6.8 | 0.49 |
| Starter minion | Minion power regen x3 | 4.7 | 0.19 |
| Starter minion + player healing (First-Aid) | Minion power regen x3 | 5.8 | 0.31 |
| Minion +50 organ | Minion power regen x3 | 4.9 | 0.23 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x3 | 6.4 | 0.43 |
| Minion +100 core | Minion power regen x3 | 4.7 | 0.23 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x3 | 6.4 | 0.36 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 5.3 | 0.28 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x3 | 7.7 | 0.58 |
| Starter minion | Minion health regen x2 | 4.6 | 0.20 |
| Starter minion + player healing (First-Aid) | Minion health regen x2 | 6.2 | 0.39 |
| Minion +50 organ | Minion health regen x2 | 5.2 | 0.25 |
| Minion +50 organ + player healing (First-Aid) | Minion health regen x2 | 6.8 | 0.48 |
| Minion +100 core | Minion health regen x2 | 4.7 | 0.19 |
| Minion +100 core + player healing (First-Aid) | Minion health regen x2 | 6.0 | 0.32 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 5.0 | 0.24 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion health regen x2 | 7.2 | 0.54 |
