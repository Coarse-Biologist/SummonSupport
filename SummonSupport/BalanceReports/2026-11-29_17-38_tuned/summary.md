# Balance report 2026-11-29 17:39

## Inputs read from the game
- Spawn pool (Assets/Scenes/Levels/FirstLevel3D/Map1/Map1.unity): Wormzard (HP 50, power 100, top affinity 0), Enemy_StarSquid Variant (HP 50, power 100, top affinity 0), Enemy Crabito Variant (HP 50, power 100, top affinity 0), Enemy_Goose Variant (HP 50, power 100, top affinity 0), Enemy_Frog (HP 50, power 100, top affinity 0), Spider_Variant (HP 50, power 100, top affinity 0)
- Wave: minimum 1 creatures every 50s, 99 waves; element chance 100%, preferred element Plant, strength scalar 1
- Balance settings: Assets/Resources/BalanceSettings.asset
- Level scaling: level L creatures get HP x1.50*L; creatures with an element get 10.00 + 15.00*L affinity (x spawn strength)
- Loot chance scale 1, knowledge per lucky defeat 1, crafting knowledge rate 0.03
- New character: knowledge 10 and affinity 10 in the chosen element; potential OrganMass 10, CorePower 10, EtherDensity 10
- **Test overrides are on in the level** (SetupManager): knowledge 0, crafting potential 500. Players in that level start with these; this report models a character without them.
- Starter minion: max power 100, 1 ability slot(s), 100 power per slot

## Income per kill and per minute (spawn-limited)
| Difficulty | Kills/min | Organ/kill | Core/kill | Ether/kill | Knowledge/kill | P(ether) |
|---|---|---|---|---|---|---|
| Novice | 1.43 | 1.32 | 4.79 | 0.65 | 0.257 | 0.130 |
| Apprentice | 1.68 | 1.68 | 4.92 | 0.81 | 0.322 | 0.161 |
| Journeyman | 1.92 | 2.05 | 5.05 | 0.95 | 0.380 | 0.190 |
| Master | 2.28 | 2.76 | 5.18 | 1.16 | 0.470 | 0.233 |
| Legend | 2.52 | 3.14 | 5.31 | 1.33 | 0.530 | 0.265 |

## Milestones for a new character (median kills, 300 runs, capped at 3000)
| Milestone | Novice | Apprentice | Journeyman | Master | Legend |
|---|---|---|---|---|---|
| First ether | 5 | 5 | 4 | 3 | 3 |
| Knowledge over 20 in one element (bench lists its abilities) | 42 | 34 | 29 | 23 | 21 |
| Hoarded ether makes a 50-affinity minion (can slot that element's abilities) | 149 | 119 | 101 | 83 | 73 |
| Core potential for the cheapest elemental library ability | 11 | 11 | 11 | 11 | 10 |
| Core potential for the median elemental library ability | 58 | 57 | 55 | 54 | 53 |
| Core potential 100 (one more minion ability slot when crafted) | 19 | 19 | 18 | 18 | 17 |
| Organ mass 50 (+50 max HP when crafted) | 30 | 24 | 19 | 14 | 13 |
