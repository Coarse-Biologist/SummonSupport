# Balance report 2026-11-29 17:00

## Inputs read from the game
- Spawn pool (Assets/Scenes/Levels/FirstLevel3D/Map1/Map1.unity): Wormzard (HP 50, power 100, top affinity 0), Enemy_StarSquid Variant (HP 50, power 100, top affinity 0), Enemy Crabito Variant (HP 50, power 100, top affinity 0), Enemy_Goose Variant (HP 50, power 100, top affinity 0), Enemy_Frog (HP 50, power 100, top affinity 0), Spider_Variant (HP 50, power 100, top affinity 0)
- Wave: minimum 1 creatures every 50s, 99 waves; element chance 100%, preferred element Plant, strength scalar 1
- Level scaling: level 1 to 3 creatures get HP x1.00 per level and +1.00 affinity per level
- Loot scaler 1, knowledge per lucky kill 1, knowledge gain rate 0.03
- New character: knowledge 10 and affinity 10 in the chosen element; potential OrganMass 10, CorePower 10, EtherDensity 10
- **Test overrides are on in the level** (SetupManager): knowledge 0, crafting potential 500. Players in that level start with these; this report models a character without them.
- Starter minion: max power 100, 1 ability slot(s), 100 power per slot

## Income per kill and per minute (spawn-limited)
| Difficulty | Kills/min | Organ/kill | Core/kill | Ether/kill | Knowledge/kill | P(ether) |
|---|---|---|---|---|---|---|
| Novice | 1.43 | 0.09 | 4.67 | 0.01 | 0.006 | 0.012 |
| Apprentice | 1.68 | 0.20 | 4.80 | 0.01 | 0.012 | 0.014 |
| Journeyman | 1.92 | 0.30 | 4.86 | 0.02 | 0.018 | 0.016 |
| Master | 2.28 | 0.50 | 5.01 | 0.02 | 0.026 | 0.019 |
| Legend | 2.52 | 0.60 | 5.07 | 0.02 | 0.032 | 0.021 |

## Milestones for a new character (median kills, 300 runs, capped at 3000)
| Milestone | Novice | Apprentice | Journeyman | Master | Legend |
|---|---|---|---|---|---|
| First ether | 64 | 51 | 39 | 37 | 32 |
| Knowledge over 20 in one element (bench lists its abilities) | 1871 | 890 | 607 | 405 | 328 |
| Hoarded ether makes a 50-affinity minion (can slot that element's abilities) | >3000 | >3000 | >3000 | 2727 | 2333 |
| Core potential for the cheapest elemental library ability | 12 | 11 | 11 | 11 | 11 |
| Core potential for the median elemental library ability | 60 | 58 | 57 | 56 | 55 |
| Core potential 100 (one more minion ability slot when crafted) | 20 | 19 | 19 | 18 | 18 |
| Organ mass 50 (+50 max HP when crafted) | 449 | 200 | 135 | 78 | 66 |
