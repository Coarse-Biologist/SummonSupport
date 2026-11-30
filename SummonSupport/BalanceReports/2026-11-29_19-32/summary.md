# Balance report 2026-11-29 19:35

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
| Core potential for the cheapest elemental library ability | 11 | 11 | 11 | 11 | 10 |
| Core potential for the median elemental library ability | 58 | 57 | 55 | 54 | 53 |
| Core potential 100 (one more minion ability slot when crafted) | 19 | 19 | 18 | 18 | 17 |
| Organ mass 50 (+50 max HP when crafted) | 30 | 24 | 20 | 14 | 13 |

## Fights (1000 per row; no movement or misses, see fights.csv)
- Player: 100 HP, 250 power, regen 2.00 HP / 2.00 power per 2.00s
- Minion prefab: 100 HP, 100 power, regen 1.00 HP / 2.00 power per 1.00s

| Scenario | Variant | Opponents | Allies win | Player survives | Minion survives | Median s | Minion starved |
|---|---|---|---|---|---|---|---|
| Player alone, no attack | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.0 | 0.00 |
| Player alone with Fire Ball | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.0 | 0.00 |
| Player alone, no attack | - | 1 creature L3 | 0.00 | 0.00 | 1.00 | 3.8 | 0.00 |
| Player alone with Fire Ball | - | 1 creature L3 | 0.00 | 0.00 | 1.00 | 3.7 | 0.00 |
| Starter minion [Party level 3] | Current | 1 creature L2 | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Starter minion [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 2.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L2 | 0.21 | 1.00 | 0.21 | 7.4 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 3] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.5 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L2 | 0.00 | 1.00 | 0.00 | 4.8 | 0.00 |
| Starter minion [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 2.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L2 | 0.17 | 1.00 | 0.17 | 6.9 | 0.00 |
| Minion +50 organ +100 core, 50 Cold [Party level 5] | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.5 | 0.00 |
| Player alone, no attack [Slash 50] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 5.1 | 0.00 |
| Starter minion, no healer [Slash 50] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Player alone, no attack [Slash 30] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 8.5 | 0.00 |
| Starter minion, no healer [Slash 30] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 4.6 | 0.00 |
| Player alone, no attack [Slash 20] | - | 1 creature L0 | 0.00 | 0.00 | 1.00 | 20.6 | 0.00 |
| Starter minion, no healer [Slash 20] | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 8.8 | 0.00 |
| Starter minion | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.6 | 0.00 |
| Starter minion + player | Current | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Starter minion | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Current | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.6 | 0.00 |
| Minion +100 core + player | Current | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.4 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Current | Novice wave | 0.90 | 0.90 | 0.90 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Current | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 8.6 | 0.00 |
| Starter minion + player | Minion HP x2 | Novice wave | 0.89 | 0.89 | 0.89 | 0.7 | 0.00 |
| Starter minion | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.1 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 12.1 | 0.00 |
| Minion +50 organ + player | Minion HP x2 | Novice wave | 0.92 | 0.92 | 0.92 | 0.6 | 0.00 |
| Minion +50 organ | Minion HP x2 | 3 L0 creatures at once | 0.85 | 1.00 | 0.85 | 8.4 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion HP x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 9.0 | 0.00 |
| Minion +100 core + player | Minion HP x2 | Novice wave | 0.90 | 0.91 | 0.90 | 0.6 | 0.00 |
| Minion +100 core | Minion HP x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 5.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 1 creature L3 | 0.35 | 1.00 | 0.35 | 12.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion HP x2 | Novice wave | 0.94 | 0.94 | 0.94 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 3 L0 creatures at once | 0.56 | 1.00 | 0.56 | 8.4 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Starter minion | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.6 | 0.00 |
| Starter minion + player | Minion power regen x2 | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Starter minion | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.8 | 0.00 |
| Minion +50 organ + player | Minion power regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +100 core | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.6 | 0.00 |
| Minion +100 core + player | Minion power regen x2 | Novice wave | 0.85 | 0.85 | 0.85 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.1 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.4 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.6 | 0.00 |
| Starter minion + player | Minion power regen x3 | Novice wave | 0.86 | 0.86 | 0.86 | 0.6 | 0.00 |
| Starter minion | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 5.7 | 0.00 |
| Minion +50 organ + player | Minion power regen x3 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Minion +50 organ | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.7 | 0.00 |
| Minion +100 core + player | Minion power regen x3 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Minion +100 core | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.4 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion power regen x3 | Novice wave | 0.89 | 0.89 | 0.89 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Starter minion | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 3.6 | 0.00 |
| Starter minion + player | Minion health regen x2 | Novice wave | 0.84 | 0.84 | 0.84 | 0.7 | 0.00 |
| Starter minion | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.5 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.3 | 0.00 |
| Minion +50 organ + player | Minion health regen x2 | Novice wave | 0.87 | 0.87 | 0.87 | 0.7 | 0.00 |
| Minion +50 organ | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 4.1 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 0.6 | 0.00 |
| Minion +100 core | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 4.6 | 0.00 |
| Minion +100 core + player | Minion health regen x2 | Novice wave | 0.86 | 0.86 | 0.86 | 0.7 | 0.00 |
| Minion +100 core | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.3 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L0 | 1.00 | 1.00 | 1.00 | 1.0 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 1 creature L3 | 0.00 | 1.00 | 0.00 | 6.5 | 0.00 |
| Minion +50 organ +100 core, 50 Cold + player | Minion health regen x2 | Novice wave | 0.89 | 0.90 | 0.89 | 1.2 | 0.00 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 3 L0 creatures at once | 0.00 | 1.00 | 0.00 | 1.7 | 0.00 |

### The player as healer (their main role): minion + healing player
| Minion + healer | Variant | Opponents | Allies win | Median s | Healing per s | Heals per fight | Waves survived (of 10) |
|---|---|---|---|---|---|---|---|
| Starter minion + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.5 | 11.4 | 0.3 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 12.0 | 2.2 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L2 | 0.23 | 15.0 | 9.0 | 5.3 |  |
| Starter minion + healer: First-Aid | Current | 1 creature L3 | 0.00 | 11.0 | 6.9 | 3.1 |  |
| Starter minion + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Starter minion + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 5.3 (0.28 all) |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 11.6 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L2 | 0.71 | 11.8 | 11.3 | 6.3 |  |
| Minion +50 organ + healer: First-Aid | Current | 1 creature L3 | 0.00 | 14.7 | 8.6 | 5.2 |  |
| Minion +50 organ + healer: First-Aid | Current | 3 L0 creatures at once | 0.29 | 8.3 | 6.3 | 2.6 |  |
| Minion +50 organ + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 5.6 (0.35 all) |
| Minion +100 core + healer: First-Aid | Current | 1 creature L0 | 1.00 | 0.6 | 12.1 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L1 | 1.00 | 4.5 | 12.0 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L2 | 0.31 | 14.8 | 9.2 | 5.3 |  |
| Minion +100 core + healer: First-Aid | Current | 1 creature L3 | 0.00 | 11.1 | 7.0 | 3.3 |  |
| Minion +100 core + healer: First-Aid | Current | 3 L0 creatures at once | 0.00 | 5.3 | 4.0 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 5.5 (0.30 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L0 | 1.00 | 1.1 | 14.1 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L1 | 1.00 | 1.6 | 16.7 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L2 | 1.00 | 8.8 | 12.1 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 1 creature L3 | 0.21 | 14.8 | 9.6 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 3 L0 creatures at once | 0.17 | 8.1 | 5.7 | 2.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Current | 10 Novice waves in a row |  |  |  |  | 6.4 (0.44 all) |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.5 | 14.2 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 19.3 | 3.6 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.7 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.64 | 20.8 | 22.8 | 20.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.22 | 5.7 | 11.3 | 3.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 6.7 (0.46 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.5 | 13.9 | 0.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 19.3 | 3.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 21.0 | 10.9 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.66 | 20.8 | 22.1 | 20.7 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.88 | 8.5 | 23.6 | 7.6 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.1 (0.53 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 0.5 | 15.2 | 0.4 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 4.6 | 19.0 | 3.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 11.8 | 21.3 | 11.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.64 | 20.8 | 22.4 | 20.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.28 | 5.7 | 12.2 | 3.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.0 (0.52 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L0 | 1.00 | 1.0 | 21.8 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L1 | 1.00 | 1.5 | 28.7 | 1.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L2 | 1.00 | 8.8 | 19.9 | 6.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 1 creature L3 | 0.68 | 12.8 | 21.2 | 15.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 3 L0 creatures at once | 0.63 | 8.5 | 20.2 | 6.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Current | 10 Novice waves in a row |  |  |  |  | 7.5 (0.60 all) |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.6 | 12.7 | 0.4 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.24 | 14.9 | 9.0 | 5.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.00 | 10.9 | 6.9 | 3.1 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Starter minion + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 5.5 (0.30 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 10.6 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 11.9 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.72 | 11.8 | 11.3 | 6.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.00 | 14.7 | 8.6 | 5.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.29 | 8.3 | 6.2 | 2.6 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.1 (0.36 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 12.6 | 0.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 4.5 | 12.0 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 0.33 | 14.6 | 9.4 | 5.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.00 | 11.1 | 7.2 | 3.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.00 | 5.3 | 3.9 | 0.8 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 5.2 (0.28 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 13.8 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L1 | 1.00 | 1.6 | 16.6 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 1 creature L3 | 0.21 | 14.7 | 9.6 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 3 L0 creatures at once | 0.16 | 8.1 | 5.6 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.5 (0.43 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 14.3 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 19.5 | 3.6 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.8 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.62 | 20.8 | 22.5 | 20.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.22 | 5.7 | 11.5 | 3.2 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 6.7 (0.44 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 15.0 | 0.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 19.3 | 3.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 21.2 | 11.0 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.66 | 20.8 | 22.1 | 20.6 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.88 | 8.5 | 23.6 | 7.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.6 (0.60 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 0.5 | 13.6 | 0.4 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 4.6 | 18.9 | 3.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 11.8 | 21.3 | 11.6 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 0.67 | 20.8 | 22.6 | 20.2 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.28 | 5.7 | 12.2 | 3.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.49 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L0 | 1.00 | 1.0 | 21.4 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L1 | 1.00 | 1.6 | 27.2 | 1.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L2 | 1.00 | 8.8 | 19.8 | 6.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 1 creature L3 | 1.00 | 12.8 | 24.2 | 13.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 3 L0 creatures at once | 0.62 | 8.5 | 20.2 | 6.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x2 | 10 Novice waves in a row |  |  |  |  | 7.9 (0.63 all) |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 10.9 | 0.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 11.9 | 2.2 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.21 | 15.2 | 9.0 | 5.3 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 10.9 | 6.8 | 3.1 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.3 | 4.0 | 0.9 |  |
| Starter minion + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 5.6 (0.31 all) |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 11.5 | 0.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 12.0 | 2.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.70 | 11.8 | 11.3 | 6.3 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 14.7 | 8.6 | 5.2 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.29 | 8.3 | 6.1 | 2.6 |  |
| Minion +50 organ + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 5.9 (0.37 all) |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 11.3 | 0.3 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 4.5 | 12.0 | 2.2 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 0.31 | 14.9 | 9.3 | 5.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.00 | 11.2 | 7.2 | 3.4 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Minion +100 core + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 5.6 (0.32 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L0 | 1.00 | 1.0 | 13.0 | 0.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L1 | 1.00 | 1.6 | 16.6 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 1 creature L3 | 0.19 | 14.7 | 9.5 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 3 L0 creatures at once | 0.15 | 8.1 | 5.5 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 6.6 (0.43 all) |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.5 | 14.5 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 19.2 | 3.5 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.8 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.61 | 20.8 | 22.5 | 20.0 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.23 | 5.8 | 11.7 | 3.3 |  |
| Starter minion + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.3 (0.55 all) |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 15.4 | 0.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 19.2 | 3.5 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 21.2 | 10.9 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.64 | 20.9 | 21.9 | 20.7 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.86 | 8.5 | 23.1 | 7.4 |  |
| Minion +50 organ + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.7 (0.59 all) |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 0.6 | 14.9 | 0.4 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 4.6 | 19.0 | 3.5 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 11.8 | 21.3 | 11.6 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 0.64 | 20.8 | 22.3 | 20.4 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.27 | 5.7 | 12.0 | 3.3 |  |
| Minion +100 core + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 7.0 (0.51 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L0 | 1.00 | 1.0 | 22.2 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L1 | 1.00 | 1.5 | 28.0 | 1.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L2 | 1.00 | 8.8 | 19.9 | 6.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 1 creature L3 | 1.00 | 12.8 | 24.2 | 14.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 3 L0 creatures at once | 0.63 | 8.5 | 20.1 | 6.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb | Minion power regen x3 | 10 Novice waves in a row |  |  |  |  | 8.0 (0.64 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 11.8 | 22.5 | 11.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.25 | 20.1 | 20.0 | 14.8 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 6.5 (0.44 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L2 | 1.00 | 8.8 | 20.7 | 7.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 1 creature L3 | 0.62 | 12.8 | 22.0 | 15.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 3] | Current | 10 Novice waves in a row |  |  |  |  | 7.7 (0.62 all) |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 0.99 | 11.8 | 22.7 | 11.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.27 | 20.2 | 20.0 | 15.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 6.3 (0.39 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L2 | 1.00 | 8.8 | 21.2 | 7.2 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 1 creature L3 | 0.61 | 12.9 | 21.9 | 14.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Party level 5] | Current | 10 Novice waves in a row |  |  |  |  | 7.5 (0.54 all) |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 0.6 | 11.5 | 0.3 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 0.20 | 14.9 | 8.9 | 5.2 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.00 | 10.9 | 6.8 | 3.1 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.00 | 5.3 | 4.1 | 0.9 |  |
| Starter minion + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 5.0 (0.27 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L0 | 1.00 | 1.1 | 14.4 | 0.7 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 12.2 | 4.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 1 creature L3 | 0.21 | 14.7 | 9.5 | 5.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 3 L0 creatures at once | 0.15 | 8.1 | 5.5 | 2.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.2 (0.40 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 0.6 | 14.2 | 0.4 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 11.8 | 21.7 | 11.7 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.59 | 20.8 | 22.3 | 20.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.22 | 5.8 | 11.6 | 3.3 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 6.5 (0.45 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L0 | 1.00 | 1.0 | 21.4 | 1.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L2 | 1.00 | 8.8 | 19.9 | 6.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 1 creature L3 | 0.69 | 12.8 | 21.2 | 15.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 3 L0 creatures at once | 0.61 | 8.5 | 19.8 | 6.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 50] | Current | 10 Novice waves in a row |  |  |  |  | 7.7 (0.63 all) |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 4.6 | 11.9 | 2.2 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 0.00 | 50.5 | 6.9 | 16.6 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 16.3 | 8.4 | 5.8 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.00 | 5.2 | 4.8 | 1.0 |  |
| Starter minion + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 4.5 (0.21 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L0 | 1.00 | 1.5 | 16.8 | 1.0 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 12.1 | 6.3 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 1 creature L3 | 0.00 | 24.3 | 9.3 | 10.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 3 L0 creatures at once | 0.45 | 20.3 | 7.1 | 3.8 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 6.6 (0.43 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 4.5 | 15.0 | 2.9 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 0.00 | 120.1 | 7.7 | 37.3 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 42.4 | 13.0 | 25.0 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 0.04 | 5.3 | 10.0 | 2.5 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 5.5 (0.30 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L0 | 1.00 | 1.6 | 23.1 | 1.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L2 | 1.00 | 11.8 | 15.8 | 8.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 1 creature L3 | 0.00 | 100.1 | 10.2 | 32.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 3 L0 creatures at once | 1.00 | 9.5 | 25.0 | 8.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 30] | Current | 10 Novice waves in a row |  |  |  |  | 7.6 (0.58 all) |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 10.7 | 4.1 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 6.7 | 32.0 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 21.9 | 9.0 | 12.5 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 0.00 | 5.6 | 5.1 | 1.4 |  |
| Starter minion + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 4.9 (0.22 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L0 | 1.00 | 4.6 | 11.2 | 2.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L2 | 0.67 | 15.5 | 9.7 | 14.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 1 creature L3 | 0.00 | 46.8 | 8.8 | 25.4 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 3 L0 creatures at once | 0.84 | 14.6 | 10.7 | 6.6 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 6.8 (0.45 all) |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 8.8 | 10.8 | 4.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.00 | 120.1 | 7.0 | 36.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 66.0 | 9.9 | 30.1 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 0.57 | 60.5 | 5.4 | 13.6 |  |
| Starter minion + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 5.1 (0.25 all) |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L0 | 1.00 | 4.6 | 11.8 | 2.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L2 | 0.65 | 15.6 | 11.0 | 16.9 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 1 creature L3 | 0.00 | 120.1 | 8.4 | 37.5 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 3 L0 creatures at once | 1.00 | 14.6 | 16.7 | 9.1 |  |
| Minion +50 organ +100 core, 50 Cold + healer: First-Aid + Healing Orb [Slash 20] | Current | 10 Novice waves in a row |  |  |  |  | 7.1 (0.53 all) |

### Minion sustain: Novice waves in a row (a wave every 50s, regeneration only in between)
| Minion | Variant | Mean waves survived (of 10) | Survives all |
|---|---|---|---|
| Starter minion, no healer [Slash 50] | Current | 4.3 | 0.18 |
| Starter minion, no healer [Slash 30] | Current | 2.4 | 0.00 |
| Starter minion, no healer [Slash 20] | Current | 0.8 | 0.00 |
| Starter minion | Current | 4.6 | 0.18 |
| Starter minion + player healing (First-Aid) | Current | 5.2 | 0.29 |
| Minion +50 organ | Current | 5.3 | 0.29 |
| Minion +50 organ + player healing (First-Aid) | Current | 5.8 | 0.35 |
| Minion +100 core | Current | 4.6 | 0.21 |
| Minion +100 core + player healing (First-Aid) | Current | 5.2 | 0.25 |
| Minion +50 organ +100 core, 50 Cold | Current | 5.0 | 0.26 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Current | 6.4 | 0.39 |
| Starter minion | Minion HP x2 | 5.2 | 0.27 |
| Starter minion + player healing (First-Aid) | Minion HP x2 | 6.7 | 0.47 |
| Minion +50 organ | Minion HP x2 | 6.4 | 0.38 |
| Minion +50 organ + player healing (First-Aid) | Minion HP x2 | 7.6 | 0.59 |
| Minion +100 core | Minion HP x2 | 5.2 | 0.28 |
| Minion +100 core + player healing (First-Aid) | Minion HP x2 | 6.6 | 0.44 |
| Minion +50 organ +100 core, 50 Cold | Minion HP x2 | 6.8 | 0.44 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion HP x2 | 7.7 | 0.64 |
| Starter minion | Minion power regen x2 | 4.8 | 0.24 |
| Starter minion + player healing (First-Aid) | Minion power regen x2 | 5.1 | 0.25 |
| Minion +50 organ | Minion power regen x2 | 4.6 | 0.21 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x2 | 6.0 | 0.39 |
| Minion +100 core | Minion power regen x2 | 4.5 | 0.16 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x2 | 5.4 | 0.31 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x2 | 5.5 | 0.29 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x2 | 6.8 | 0.50 |
| Starter minion | Minion power regen x3 | 4.8 | 0.23 |
| Starter minion + player healing (First-Aid) | Minion power regen x3 | 5.2 | 0.24 |
| Minion +50 organ | Minion power regen x3 | 5.5 | 0.29 |
| Minion +50 organ + player healing (First-Aid) | Minion power regen x3 | 6.1 | 0.40 |
| Minion +100 core | Minion power regen x3 | 4.6 | 0.21 |
| Minion +100 core + player healing (First-Aid) | Minion power regen x3 | 5.6 | 0.29 |
| Minion +50 organ +100 core, 50 Cold | Minion power regen x3 | 5.5 | 0.32 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion power regen x3 | 6.5 | 0.44 |
| Starter minion | Minion health regen x2 | 4.8 | 0.23 |
| Starter minion + player healing (First-Aid) | Minion health regen x2 | 5.0 | 0.25 |
| Minion +50 organ | Minion health regen x2 | 5.1 | 0.27 |
| Minion +50 organ + player healing (First-Aid) | Minion health regen x2 | 6.2 | 0.39 |
| Minion +100 core | Minion health regen x2 | 4.4 | 0.17 |
| Minion +100 core + player healing (First-Aid) | Minion health regen x2 | 5.5 | 0.30 |
| Minion +50 organ +100 core, 50 Cold | Minion health regen x2 | 5.6 | 0.33 |
| Minion +50 organ +100 core, 50 Cold + player healing (First-Aid) | Minion health regen x2 | 6.8 | 0.46 |
