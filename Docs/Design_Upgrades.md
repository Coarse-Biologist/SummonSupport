# Upgrades: meaningful randomness in each playthrough

**Status: proposal. Nothing here is implemented.** Written 2026-12-28 for `Crew/Week3Main`. All numbers are starting points for playtests.

## Summary

After a storm, a cleared elemental room or a boss, each player is offered **three upgrades and takes one**. What you were offered shapes the run, because upgrades change how you play, not only your numbers.

The recommendation, in short:

1. Call them **Formulas**. Each player drafts their own. A few rare ones (**Grand Formulas**) come from bosses, and the party votes on them.
2. Most Formulas make **minions** better in a specific way. Minions deal the damage; the player supports them.
3. One upgrade is one asset, built from four kinds of reusable effect. A new upgrade is usually a new asset without new code.
4. The host draws every offer from the game's seed, as notes do now. A run's upgrades are saved as a list of ids and stack counts.
5. Build it in five steps. The first is 12 upgrades and tells you whether drafting is fun before the rest is built.

## What the two games teach

| Game | What it does | What to take from it |
|---|---|---|
| Slay the Spire 2 | Pick 1 card of 3 after a fight, or skip | Small, frequent choices. Skipping must be worth something |
| | Enchantments change one card for the rest of the run, often with a downside | An upgrade attached to **one ability** or **one minion** |
| | Ancients give a large choice at the start of an act | A run-defining choice after each boss |
| Hades 2 | Each god has a theme, and you choose which god's door to take | You **steer** the randomness: the path you walk decides the element you are offered |
| | Duo boons need boons from both gods | Two-element upgrades as something to build towards |
| | Rarity raises numbers, while the boon stays the same | Fewer upgrades to design, more variety |

The shared rule: **the game is random before the choice, not after it.** Offers are random; what an upgrade does is written on it.

## What makes an upgrade meaningful here

Test every idea against these. If it fails two, drop it.

- **It changes a decision.** "Your minions explode when they fall" makes you risk minions. "+5% damage" changes nothing.
- **It is better in some runs than in others.** If it is always right, it is not a choice.
- **You can see it work** in a crowded fight, on a small screen.
- **It works with your minions**, or makes supporting them more interesting.
- **It is safe online:** another player can neither lose out nor be interrupted because of it.

## Upgrade types

Each type lists examples. **Bold** examples are candidates for the first versions.

### 1. Minion behaviour (the core, about a third of the pool)

- **Last Breath**: a minion that falls bursts for damage of its element.
- **Pack Tactics**: minions hitting the same enemy deal more damage for each other minion on it.
- **Bodyguards**: the minion nearest you takes part of the damage you would take.
- **Second Wind**: the first minion to fall in each storm gets up again by itself.
- Hoarders: your minions pick up loot and bring it to you.
- Rearguard: minions deal more damage while they stand near a villager.

### 2. Support: rewards for how you help

- **Overflowing Flask**: healing beyond full health becomes overshield.
- **Shared Dose**: a heal on one minion also reaches the nearest other minion for half.
- Field Medic: reviving a minion gives it a burst of attack speed.
- Transfusion: your heals cost health instead of power.

### 3. Triggers: when this happens, do that

- **Chain Reaction**: enemies defeated while burning set fire to others close by.
- **Static Dash**: dashing leaves an electric trail.
- **Spite**: an enemy that hits you is marked, and minions prefer it.
- Every fifth ability costs no power.

### 4. Ability changes (attached to one ability you know)

- **Split Vial**: the projectile splits in two when it hits.
- **Lingering**: the area stays 50% longer, but is 20% smaller.
- Echo: the ability fires again after 2 seconds at 40% strength.
- Volatile: twice the damage, but it hurts your own minions too.

### 5. Elements

- **Conduit**: having 3 upgrades of one element makes status effects of that element stronger.
- Attunement: affinity in this element also counts for half in one other element you choose, which can open doors.
- Two-element upgrades (like duo boons). They need an upgrade of each element first:
  - Fire + Water: *Steam*. Burning enemies that get wet are blinded.
  - Plant + Poison: *Bloom*. Poisoned enemies leave a healing plant when they fall.
  - Earth + Electricity: *Magnetite*. Enemies slowed by earth pull others towards them.

With 15 elements there are 105 pairs. Make 8 to 12 good ones, not all of them.

### 6. Workshop and economy

- **Frugal Brewer**: the first craft after each storm is half price.
- **Recycler**: recycling a minion gives its full cost back.
- Unstable Mixture: crafted minions get one random trait, good or bad.
- Investor: gain 10% of the core power you hold when a storm ends.

### 7. Village

- Militia: villagers throw flasks at enemies near their houses.
- Fortified: guards share your strongest elemental resistance.
- Early Bell: readying up early gives a better draft (see *Rarity*).

### 8. Pacts: strong, with a price

- **Glass Heart**: minions deal 40% more damage, and you have 40% less health.
- One True Creation: you control only one minion, but it has the strength of three.
- Borrowed Time: the next storm is a third larger, and you draft twice after it.

### 9. Grand Formulas (one after each boss, for the party)

These change a rule. They should be few, and remembered.

- Philosopher's Stone: one element of the party's choice counts as neutral for all resistances.
- Everburning Lab: the bench can be used from anywhere outside storms.
- Homunculus: each player gets one more minion slot, but all minions have a fifth less health.

### What to leave out

- Plain "+x%" upgrades. Skill points, notes and bench mods already give these.
- Upgrades that give the **player** a lot of personal damage. They replace the minions.
- Effects with a hidden chance. "15% chance" is hard to notice; "every sixth hit" is not.
- Anything that pauses or takes over another player's screen.

## Options to decide

| Question | Options | Recommendation |
|---|---|---|
| Whose upgrade is it? | A: each player's own. B: the party's. C: own, plus rare party ones | **C.** Everyone gets a build, and the party still shares something |
| When do you draft? | A: on level-up. B: after storms, rooms and bosses. C: bought at the bench | **B**, plus rerolls at the bench. Level-ups come in the middle of fights |
| How does the draft appear? | A: opens by itself. B: waits as a "1 formula ready" prompt until you open it | **B.** Online, time does not stop, so opening by itself could get you killed |
| How do you steer it? | A: purely random. B: elemental rooms offer that room's element. C: choose the element | **B.** Your four paths become the doors of Hades |
| How many per run? | About 8, 15 or 30 | **About 15**: 3 or 4 for each village. Enough to combine, few enough to remember |
| Upgrades you skip | A: nothing. B: core power. C: a reroll for later | **B or C.** Skipping should be a real choice |
| Do upgrades last after the run? | A: no. B: unlock new ones for the pool | **A first.** B later, if you want progress between runs |

### Rarity

Common, Rare, Epic, using the same upgrade with larger numbers, plus separate Grand Formulas. Bosses, difficult rooms and readying up early improve the odds. Each draft without an Epic raises the chance of the next one, so nobody has an unlucky run throughout.

## How it fits with what exists

Keep a separate job for each system, or they will compete:

| System | Its job |
|---|---|
| Skill points | Reliable growth: health, power, affinity |
| Notes | **Which kinds** of ability the party can craft |
| Bench mods | Planned tuning of one ability, paid for |
| **Formulas** | Unplanned changes to **how** things behave |

## System proposal

### Overview

```
 storm / room / boss ends          (host)
        |
        v
 UpgradeDraft  -- draws from -->  UpgradePool (filters, weights, seed)
        |  offer: 3 ids + rarity
        v
 player chooses  -- index -->  host checks it, records it
        |
        v
 UpgradeInventory (id, rarity, stacks, target)  -- replicated, saved
        |
        v
 effects switched on: stats | ability mods | triggers | rules
```

### 1. The definition: one asset for each upgrade

```csharp
[CreateAssetMenu(menuName = "SummonSupport/Upgrade")]
public class Upgrade_SO : ScriptableObject
{
    public int Id;                        // stable; assigned by GameCatalogSync like abilities
    public string Title;
    [TextArea] public string Description; // "{0}" is filled in from the effects, so text and numbers cannot disagree
    public Sprite Icon;
    public UpgradeScope Scope;            // Personal, Party
    public UpgradeTarget Target;          // None, OneAbility, OneMinion
    public List<Element> Elements;        // empty = neutral
    public List<UpgradeTag> Tags;         // Minion, Heal, Dash, Pact...
    public int MaxStacks = 1;
    public float Weight = 1;
    public UpgradeCondition Offered;      // owns X, has a heal, two minions...
    public List<Upgrade_SO> Excludes;
    [SerializeReference] public List<UpgradeEffect> Effects;
}
```

`[SerializeReference]` lets one list hold different kinds of effect. It needs a small custom inspector to pick the kind.

### 2. Four kinds of effect

| Kind | What it does | Existing code it uses |
|---|---|---|
| `StatEffect` | Adds a stat for as long as you own the upgrade | `StatModifiers.Add(key, value, source)` and `RemoveSource` |
| `AbilityEffect` | Changes one ability, or all with a tag | `AbilityModHandler` / `ResolvedAbility` (see the warning below) |
| `TriggerEffect` | **When** something happens, **if** a condition holds, **do** an action | A new `CombatEvents` hub, fed by `CombatStatHandler.HitDealt` and `EventDeclarer` |
| `RuleEffect` | Switches on a named rule that code asks about | `Upgrades.Has(rule)`, like `PartyLessons.CanCraft` today |

Prefer them in that order. `RuleEffect` is the escape hatch: each needs code in one place, so use it for upgrades that cannot be put together from the other three.

A trigger is assembled in the inspector:

```
Last Breath   When:   MinionDied (mine)
              If:     -
              Do:     AreaDamage(element of the minion, 20% of its max health, radius 4)
              Limit:  none
```

Actions reuse existing abilities and `EffectPackage`s wherever possible, so resistance, sound and network sharing keep working.

**Safeguards for triggers.** These prevent most of the bugs this kind of system has:

- Every action carries its origin and depth. An effect caused by an upgrade does not trigger the same upgrade, and chains stop at depth 3.
- Every trigger has a cooldown or a limit for each storm.
- Only the host evaluates triggers that deal damage. Clients only show them.

### 3. The draft

`UpgradeDraft` runs on the host and works in fixed steps:

1. **Filter:** scope, `Offered`, `Excludes`, `MaxStacks`, already in this offer.
2. **Weigh:** base weight, times 3 for the element of the room, times 1.5 for elements you already own, times the pity bonus.
3. **Draw** three without repeats, with `Random(seed, player, draft number)`.
4. **Guarantee:** at least one fits what you own, and at least one does not. The first makes builds possible, the second keeps runs different.

`NoteLesson` already draws from a game seed (`GameSession.NoteSeed`). Use a separate seed, so adding an upgrade does not change what notes teach. Because the draw is deterministic, reloading a save does not give new offers.

All weights and odds go into `BalanceSettings_SO`, under a new header "Upgrades".

### 4. Ownership, network and saves

- `UpgradeInventory` is a `NetworkBehaviour` on the player, with one more for the party. It follows `PartyLessons`: the host decides, clients are told, and a player who joins late asks for everything.
- The client sends only **which of the three** it chose. The host knows the offer, so a client cannot claim an upgrade it was not offered.
- Saves hold `(upgradeId, rarity, stacks, targetId)`. Personal ones go in `SaveData`, party ones and the seed in `SessionSaveData`, along with any **unopened** drafts. Raise `CurrentVersion`; older saves start with no upgrades.
- Effects are **never saved**. On load the list is read and each effect is switched on again. An upgrade you rebalance is then correct in old saves too.

### 5. Interface

- A "Formula ready" prompt near the ability slots. It opens the draft with a key or button, once you are safe.
- Three gold-edged cards, in the style of the note and quest panel: title, element colours, one or two lines, and why it is offered ("goes with Pack Tactics").
- Use `UI_DocHandler.SetMenuOpen`, so the other UI fades as it does for the bench and pause menu.
- An owned list in the pause menu. Ability slots show a small mark if an upgrade changes that ability.

### 6. Tools and tests

- An editor window that simulates 10,000 runs and shows how often each upgrade is offered, and any that never are.
- A validator before each build: missing texts, unused tags, upgrades whose conditions cannot be met.
- `-mpUpgrade <id>` for the smoke test, to give the bot an upgrade and compare its `DAMAGE` lines with and without.

### Risks in the current code

- **Ability mods belong to the whole party** (`AbilityModHandler`). If a personal upgrade used them, one player's Split Vial would change everyone's. `ResolvedAbility` must take the caster into account first. This is the largest change to existing code.
- **`HitDealt` has no ability or element.** Triggers such as "when fire damage lands" need that, so it should pass its context.
- **Knowing whose minion fell.** `MinionDied` passes only a `GameObject`; triggers need its owner.
- **Seeing it.** Several players with triggers can fill the screen. Give upgrade effects a shared limit.

## Alternatives considered

| Approach | Good | Bad | Verdict |
|---|---|---|---|
| A class for each upgrade | Full freedom, quick for the first 10 | 100 upgrades are 100 scripts, and network and save bugs repeat | No |
| Only stat changes | Simple, works with `StatModifiers` today | Not interesting | Not enough alone |
| **Assets made of four effect kinds** | New upgrades need little code; one place for network and saves | More work before the first upgrade; needs an inspector | **Recommended** |
| A visual scripting graph | Designers can build anything | Hard to test, slow in large fights | Too much for this |

## Suggested order

Each step can be played, and you can stop after any of them.

1. **Prove the fun.** Offer screen after storms, offline and online, with 12 upgrades: all the bold ones except Split Vial, Lingering and Conduit, which need steps 3 and 4.
2. **Saves, rarity, rerolls, late joiners.**
3. **Rooms offer their element.** Add elemental upgrades, up to about 40 in total.
4. **Ability upgrades**, after making ability mods personal.
5. **Grand Formulas, pacts and two-element upgrades**, about 70 in total.

After step 1, ask one question: *did two runs feel different, and could you say why?* If not, change the upgrades before building more system.

## Decisions for you

1. Each player's own upgrades plus a few for the party? (Recommended)
2. Drafts after storms, rooms and bosses, instead of on level-up? (Recommended)
3. Is about 15 upgrades a run right for how long you want a run to be?
4. May pacts affect only the player who takes them, or the party too?
5. Is "Formulas" the right name?
