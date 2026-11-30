# Balance pass 1: changes, reasons and data

All tunable values now live in one asset, **Assets/Resources/BalanceSettings.asset**
(menu: SummonSupport → Balance → Select Balance Settings). Every field has a tooltip.
Before: `../2026-11-29_17-00_before/`. After: this folder. Both were made with
SummonSupport → Balance → Write Balance Report. The figures are for a new character on Map1 without the SetupManager test
override, at Map1's spawn rate (Novice about 1.4 kills/min).

## Targets this pass aimed for (Novice)
| Milestone | Before | Target | After |
|---|---|---|---|
| First ether | 64 kills (45 min) | a few minutes | **5 kills (3.5 min)** |
| Bench lists your element's abilities (knowledge > 20) | 1,871 kills (22 h) | 30–45 min | **42 kills (29 min)** |
| Enough ether for a 50-affinity minion (can slot elemental abilities) | never within 3,000 kills | 1.5–2 h | **149 kills (1 h 45)** |
| 50 organ mass (+50 minion HP) | 449 kills (5 h) | under 45 min | **30 kills (21 min)** |
| 100 core power (one more minion ability slot) | 20 kills | unchanged | 19 kills |
| Median elemental ability learnable | 60 kills | unchanged | 58 kills |

Higher difficulties still progress faster (Legend: bench at 21 kills, elemental minion at 73), which rewards the harder
setting.

## Changes and why

### Creatures (BalanceSettings → Spawned creatures)
| Setting | Was | Now | Why |
|---|---|---|---|
| Affinity per level | 1 (Map1 override; the code default was 25) | **15** | Drop chances for ether and knowledge equal the creature's affinity in %. At 1 per level, a level-3 creature had a 3% chance, so knowledge and ether were effectively missing. 15 gives 25/40/55% at levels 1–3. |
| Base element affinity (new) | 0 | **10** | Most spawns are level 0 (90% on Novice), and they had no affinity at all, so the commonest enemy never taught anything. 10 gives them a 10% ether / 10% knowledge chance. |
| Hitpoints scale per level | 1 (Map1 override) | **1.5** (the code default) | At 1, a level-1 creature had exactly the same HP as a level-0 one. 1.5 gives 75/150/225 HP at levels 1–3, so levels mean something and bigger creatures drop bigger organs. |
| Power scale per level | 1 (Map1 override) | **1.5** (the code default) | Same reasoning; higher power also means better cores. |

Combat side effect, kept small on purpose: a level-3 elemental creature now has 55 affinity. Its elemental attacks deal
0.55× rather than 0.4×, and it resists its own element by 55%. Level-0 creatures (10 affinity) still hit at the 0.4×
floor.

### Loot (BalanceSettings → Loot)
| Setting | Was | Now | Why |
|---|---|---|---|
| Organs above HP | 50 | **0** | Every Map1 creature has 50 HP, and "above 50" meant small creatures **never** dropped organs (0.09 organ mass per kill). Now they have a 50% chance of Wretched Organs. |
| Organ potential (Wretched / Functional / Hulking) | 1 / 2 / 4 | **2 / 4 / 8** | Puts organ income (1.3 per kill) in the same range as cores (4.8 per kill); +50 minion HP now takes about 20 min, not 5 h. The starter minion was dying within seconds in play tests, so health is where minions most need help. |
| Ether potential (Faint / Pure / Intense) | 1 / 2 / 4 | **5 / 10 / 20** | A minion's affinity is ether × knowledge / 100, so with starting knowledge 10, 50 affinity took 500 ether. At about 0.13 ethers per kill, ×5 makes an elemental minion a roughly 1.5 h goal instead of an unreachable one. |
| Ether drop check | `affinity >= roll` | **`affinity > roll`** | A creature with 0 affinity still had a 1% chance to drop ether that had no element and taught nothing. Organs and cores already used `>`. |
| Core roll thresholds | gaps at exactly 80/120/160 | contiguous | Rolls landing exactly on a boundary dropped nothing (about 1.5% of cores lost). |

### Knowledge (BalanceSettings → Knowledge)
- **Crafting knowledge is now rounded once over the whole craft** (code change in `AlchemyInventory.KnowledgeFromCraft`).
  Rounding each kind of potential down meant any craft using fewer than 34 of a kind taught nothing; a 10/10/10 craft
  taught 0. It now teaches 1, and a 250-potential craft teaches 8. The rate stays 0.03.

### Learning abilities (BalanceSettings → Learning abilities)
- **The bench now filters by the player's level** (code fix in `AlchemyBenchUI`). It used to pass 100 as the level, so
  every ability was listed at any level. With 100 core per level and XP doubling per level (5 XP per kill), the bench now
  offers:
  - level 1: balls, slashes, beams
  - level 2 (about 20 kills): waves
  - level 3 (about 60 kills): portals and assassinations
  - level 4 (about 140 kills): traps and charges
  - level 5 (about 300 kills): meteors and auras

  Core income (about 4.8 per kill) affords each ability well before its level is reached, so the level and knowledge
  gates set the pace, not core.

### Elemental combat (BalanceSettings → Combat), kept weak at low affinity as asked
- **Unchanged:** elemental damage is max(0.4, affinity / 100). A new character's elemental hits deal 40%, full damage
  at 100 affinity, double at 200. Elements make up for it with range, area, status effects and the healing below.
- **Absorbing (code change in `CombatStatHandler`):** a target with over 100 affinity in an element is now *healed* by
  direct hits of that element. Damage over time already did this; direct hits used to do nothing. In a play-mode check,
  Vine Slash healed a 150-Plant target by 10. This is what the minion AI already assumes when it uses an element on an
  ally that thrives on it (`HasElementalSynergy`).
- **Armor never heals:** physical resistance above 100 now stops a hit completely instead of turning negative. A second
  element on the same ability can't flip a heal back into damage.

## Not changed yet, with data for the next pass
1. **Minion power starvation.** The starter minion has 100 power and regenerates 1/s. Slash costs 20 every 3 s (about
   6.7/s), so it runs dry after about 17 s of combat, then attacks about once every 20 s. Options:
   - raise the minion prefab's power regeneration
   - let Core Power give power regeneration: today `HandleCoreUse` adds *health* regen per 100 core, which looks like
     it was meant to be power
   - make the AI wait for enough power

   A fight simulation should decide between these.
2. **Spawn rate.** Map1 sends 1 creature (+ a level roll) every 50 s. Every time in this report scales with that; if
   waves are meant to be bigger, all the minute figures shrink.
3. **Map1 test override.** SetupManager gives every new character 500 potential, which hides all of the above in play
   tests. Turn it off for balance play-tests.
4. **Duplicate ability names** (33), some with different costs.
