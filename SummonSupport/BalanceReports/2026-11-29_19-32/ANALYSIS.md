# Balance pass 2: fights, the player as healer, minion sustain, enemy abilities by party level

Made with SummonSupport → Balance → Write Balance Report (`fights.csv` and the "Fights" sections of `summary.md`).
The figures are for Novice on Map1 with a level-1 party unless a row says otherwise.

> **Correction.** An earlier run this session gave simulated creatures only their element's abilities. A play test
> showed they also get their physical type's: every Map1 creature carries plain **Slash** (50 unscaled damage every 3 s)
> as well as Vine Slash. All numbers below include it. The numbers in commit 44daf31's message came from the earlier
> run and are superseded by these.

## How the fights are simulated
- **What it copies from the game:**
  - the creature AI: one attack attempt per second, a random attack that is off cooldown and affordable, power paid
    per cast and regenerated per tick
  - damage and healing over time per tick
  - the game's affinity, resistance and armor formulas
  - creatures built as the spawner builds them: level scaling, their element's abilities and their physical type's
    abilities, with extras limited by the party's level
- **The player as healer (their main role):** heals the most hurt minion below 90% with the strongest ready, affordable
  heal. Two kits:
  - First-Aid (a new character): 10 HP + 5 per tick for 3 s, 5 power, every 2 s
  - First-Aid + Healing Orb: 30 HP, 20 power, every 2 s
- **What it leaves out:** movement, aiming, misses, areas, and First-Aid's 2 m range.
- **Sample sizes:** 1,000 fights per row; 300 runs of 10 waves in a row (one every 50 s, regeneration in between).

## What the player at 100 HP / 250 power means
- **One ordinary creature is lethal to a lone player.** It deals about 23 damage/s (Slash 50 + Vine Slash 20 per 3 s),
  so it kills a player who can't fight back in about 5 s.
- **Fire Ball doesn't change that,** because the player can't out-damage the creature in time. The player survives
  only behind minions.
- **Healing capacity against incoming damage:**
  - First-Aid heals about 10–12 HP/s, half of what *one* ordinary creature deals.
  - First-Aid + Healing Orb heals about 20–22 HP/s, roughly one creature's worth.
  - 250 power keeps First-Aid going for about 165 s, but Orbs for only about 28 s of non-stop casting. **Power is the
    healer's real limit once they have Healing Orb.**

## Where things stand
| Minion | Healer | vs level 2 | vs level 3 | vs 3 level-0 at once | 10 waves: mean (% survive all) |
|---|---|---|---|---|---|
| Starter | none | 0% | 0% | 0% | 4.3 (18%) |
| Starter | First-Aid | 20% | 0% | 0% | 5.0 (27%) |
| Starter | First-Aid + Healing Orb | **100%** | **59%** | 22% | 6.5 (45%) |
| +50 organ +100 core, 50 Cold | First-Aid | 100% | 21% | 15% | 6.2 (40%) |
| +50 organ +100 core, 50 Cold | First-Aid + Healing Orb | 100% | **69%** | 61% | 7.7 (63%) |

**Reading it:**
- **The healer's kit is the biggest lever in the game.** Learning Healing Orb takes the starter minion from 20% to
  100% against level 2 and from 0% to 59% against level 3. That's the right shape for a game where the player's job is
  healing.
- **Crafting stacks on top:** the elemental build adds about 1 wave and beats elites more often.
- **Fighting several creatures at once is the weak spot.** Healing goes to one minion, and three creatures hitting it
  out-damage any healing kit (22% with Orb).

## Changes in this pass (all still supported by the corrected data)
| Change | Was | Now | Why |
|---|---|---|---|
| **Physical resistance per level** (new setting, split from affinity per level) | 15 (tied to affinity since pass 1) | **5** | Elites had 45% armor against minions that only Slash. |
| Hitpoints scale per level | 1.5 | **1.25** | Level 1/2/3: 62/125/187 HP; elites stay tough without needing 5+ hits. |
| **Minion base HP** (Minion3D Variant) | 50 | **100** | With Slash at 50, a 50-HP minion died to a single hit. At 100 it takes two, so a healer has time to act. |
| **Minion power regeneration** (Minion3D Variant) | 1/s | **2/s** | In the long, healed elite fights (13–21 s) the minion still can't attack on 4–13% of its attempts at 2/s, and more often at 1/s. |
| **Enemy extra abilities follow the party's average level** (new setting, on) | any ability of the element | Core Power cost ≤ 100 × (average party level + creature level − 1) | A level-1 party's level-3 elites get balls, waves and jumps, not comets, traps or auras. Those open from party level 3. Verified in play mode. |

## Tested and rejected: a weaker Slash
Slash (50) is both the creatures' strongest hit and the starter minion's only attack. I simulated 30 and 20:

| Starter minion | Slash 50 (today) | Slash 30 | Slash 20 |
|---|---|---|---|
| 10 waves, no healer | 4.3 | 2.4 | 0.8 |
| 10 waves, First-Aid + Orb healer | 6.5 | 5.5 | 5.1 |
| vs level 2, Orb healer | 100% | 0% (stalemate) | 0% (stalemate) |

A weaker Slash slows the minion down as much as the enemies. Fights drag on, healed minions can't finish elites, and
running out of power comes back. **Slash stays at 50.**

## Recommended next levers (not changed yet)
1. **A new healer's first heal.** First-Aid heals about half of one creature's damage per second, and its 2 m range puts
   the healer in melee. Since healing is the player's main role, either start new characters with a ranged heal (Healing
   Orb's numbers turn level-2 fights from 20% to 100%), or raise First-Aid's heal. A simulation row can size it.
2. **Several creatures at once.** Three level-0 creatures beat a healed starter minion (0–22%). A healer needs a way to
   spread healing, like Healing Aura or a cleave for the minion, or Map1's waves should stay small early.
3. **The healer's power** (250, 1/s) supports about 28 s of non-stop Orbs. Tune it once the heal kit is settled; the
   report shows healing per second and heals per fight.
4. **Calibrate against real fights.** The simulation ignores misses, movement and range.
