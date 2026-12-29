# Upgrades: meaningful randomness in each playthrough

**Status: proposal. Nothing here is implemented.** Written 2026-12-28 for `Crew/Week3Main`; system section rewritten 2026-12-29. All numbers are starting points for playtests.

## Summary

After a storm, a cleared elemental room or a boss, each player is offered **three upgrades and takes one**. What you were offered shapes the run, because upgrades change how you play, not only your numbers.

The recommendation, in short:

1. Call them **Formulas**. Each player drafts their own. A few rare ones (**Grand Formulas**) come from bosses, and the party votes on them.
2. Most Formulas make **minions** better in a specific way. Minions deal the damage; the player supports them.
3. Each kind of behaviour is one small class, called from about a dozen fixed places. Combat, bench and AI code never names an upgrade, which is what keeps this from becoming spaghetti.
4. The host draws every offer from the game's seed, as notes do now. A run's upgrades are saved as a list of ids and stack counts.
5. Build it in six steps. The first tests the design with three upgrades, the second tests with 15 whether drafting is fun.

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
- Borrowed Time: the next storm is a third larger, and you draft twice after it.

### 9. Grand Formulas (one after each boss, for the party)

These change a rule. They should be few, and remembered.

- Philosopher's Stone: one element of the party's choice counts as neutral for all resistances.
- Everburning Lab: the bench can be used from anywhere outside storms.
- Homunculus: each player gets one more minion slot, but all minions have a fifth less health.

### 10. Scholars, slots and swarms (your ideas, added 2026-12-29)

**Bold** ones are cheap to build and join the first version. The last column says what to settle or watch for.

**Scholars: they decide what your run is about.** Offer them early, and at most one for each player (each excludes the others).

| Upgrade | What it does | To settle |
|---|---|---|
| Specialist | All your knowledge moves to your highest element | Cannot be undone, so the card must show the result before you choose |
| Generalist | All knowledge and affinities become 60%, and can never exceed 70% | Opens every elemental door at once, because a door needs only 10 affinity now |
| Nuclear Physicist | Radiation affinity and knowledge to the maximum; you lose 30% of your maximum health | |
| Bacteriologist | Bacteria affinity and knowledge to the maximum; you lose half of every other affinity | |
| Dependent Reproduction | Virus affinity and knowledge to the maximum; crafting minions costs 30% more | |
| Ophthalmologist | Light affinity and knowledge to the maximum; you become weak to Psychic and Earth | The game has no weakness yet: affinity below 0 counts as 0. Use `ModifyDamageTaken`, for example +30% |

**What is "100%"?** Affinity goes up to 200, but at 100 you are already immune to the element, and **above 100 its hits heal you**. Knowledge has no maximum; 100 gives full value for ether. Recommended: let 100% mean **100** for both. Otherwise Generalist (60% of 200 = 120) would make you heal from every element.

**Minions**

| Upgrade | What it does | To settle |
|---|---|---|
| One True Love | You can have only one minion, but what you put into it counts three times | Offer it only to a player with at most one minion, or let them choose which to keep |
| **Hoard Master** | For every minion beyond two, your minions gain 10% damage and speed | You start with room for two, so offer it once there is room for three. Excludes One True Love |
| **Carry Their Burden** | While all 6 of your slots are filled, minions move 30% faster | Players fill their slots anyway, so it may be a free bonus. Try it first |
| Mitosis | When you level up, 5% chance that a minion duplicates itself | Each level needs twice the XP of the last, so levels are few: even 10 levels give only a 40% chance that it ever happens. Better: **every third level**, for certain. Needs free room for a minion |

**Ability slots**

| Upgrade | What it does | To settle |
|---|---|---|
| **Pack Lightly** | With 3 or fewer abilities slotted, you move 20% faster | Player speed is multiplied by itself in `PlayerMovement.HandleMove`, so +20% on the stat would be +44%. Use about +9.5%, or fix that first |
| One Trick Pony | You can slot only one ability, but it is 4 times as strong | Say what "strong" covers: damage, healing and shields, not size or duration. A 4 times stronger attack makes the player the damage dealer; for a support player it is excellent. Try 3 times first |
| Ambitious | When all your abilities are on cooldown, 25% chance to reset one of them | Hard to notice as a chance. Better: **always** reset one, at most once every 20 seconds |

**They already form builds.** One Trick Pony always fulfils Pack Lightly, and makes Ambitious trigger on every cast, which is why Ambitious needs its limit. Carry Their Burden pulls the other way: six slots against three.

### What to leave out

- Plain "+x%" upgrades. Skill points, notes and bench mods already give these.
- Upgrades that give the **player** a lot of personal damage. They replace the minions.
- Hidden chances where a fixed rule would do. "15% chance" is hard to notice; "every sixth hit" is not.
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
 game code calls its hooks --> each owned upgrade answers
```

### 1. One small class for each behaviour, one asset for each upgrade

This is how abilities already work here: `ProjectileAbility` and `BeamAbility` are classes, and each ability is an asset of one of them. Upgrades that only change stats all share one class, `StatUpgrade`.

```csharp
public abstract class Upgrade_SO : ScriptableObject
{
    public int Id;                        // stable; assigned by GameCatalogSync like abilities
    public string Title;
    [TextArea] public string Description; // "{0}" is filled in with the amount, so text and numbers cannot disagree
    public Sprite Icon;
    public UpgradeScope Scope;            // Personal, Party
    public float[] Amounts;               // one for each rarity
    public List<Element> Elements;        // empty = neutral
    public List<Upgrade_SO> GoesWith;     // for the offer: "goes with Pack Tactics"
    public List<Upgrade_SO> Excludes;
    public int MaxStacks = 1;
    public float Weight = 1;

    public virtual bool CanOffer(PlayerStats player) => true;

    // The hooks of section 2. Each does nothing unless an upgrade overrides it.
    public virtual void ModifyDamageDealt(ref Hit hit, OwnedUpgrade owned) { }
    public virtual void OnMinionDown(MinionStats minion, OwnedUpgrade owned) { }
    // ...
}
```

A complete upgrade is then this short:

```csharp
/// <summary>Minions deal more damage for each other minion fighting the same enemy.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Upgrades/Pack Tactics")]
public class PackTactics : Upgrade_SO
{
    public override void ModifyDamageDealt(ref Hit hit, OwnedUpgrade owned)
    {
        if (hit.Caster is MinionStats) hit.DamageBonus += owned.Amount * owned.OtherMinionsFighting(hit.Target);
    }
}
```

**Assets hold only fixed data.** An asset is shared by every player on the machine, so anything that changes during a game is in `OwnedUpgrade`: the player who owns it, its rarity, stacks, target, and its counter or cooldown.

### 2. A few fixed hooks

Game code calls a hook at one place, for the upgrades of the player concerned. `UpgradeInventory.Of(being)` finds them: a player's own, or for a minion those of the player who crafted it. Everyone else has none.

| Hook | Called from | Runs on | Used by |
|---|---|---|---|
| `ModifyDamageDealt` | `CombatStatHandler.CreateContext`, where party lessons multiply damage today | Host | Pack Tactics, Glass Heart, Hoard Master |
| `ModifyDamageTaken` | `CombatStatHandler.TakeDamage` | Host | Bodyguards, Ophthalmologist |
| `OnDamageTaken` | `CombatStatHandler.ApplyDamage`, beside `HitDealt` | Host | Spite |
| `OnHealed`, with what was healed and what was too much | `CombatStatHandler.ApplyHeal` | Host | Overflowing Flask, Shared Dose |
| `OnMinionDown` | `MinionStats.Die`, on the host only: clients run it too | Host | Last Breath, Second Wind |
| `OnEnemyDefeated` | `EnemyStats.Die`, on the host only | Host | Chain Reaction |
| `ModifyTargetWeight` | `AIPeacefulState.ChooseWeightedTarget` | Host | Spite |
| `OnDash` | `PlayerMovement.OnUseDash` | Owner | Static Dash |
| `ModifyCraftCost`, `ModifyRecycleReturn` | `AlchemyHandler` | Owner | Frugal Brewer, Recycler |
| `OnStormStarted`, `OnStormEnded` | `VillageStorms.RunStorms`, told to every machine | All | Second Wind, Frugal Brewer |
| `OnSlotsChanged`, `OnMinionsChanged` | `PlayerAbilityHandler`, `AlchemyHandler` | All | Pack Lightly, Carry Their Burden, Hoard Master |
| `OnGained`, `OnLost` | `UpgradeInventory`, also after loading | All | `StatUpgrade`, Glass Heart |
| `OnTaken` | `UpgradeInventory`, **once**, when the upgrade is chosen | Owner | Later: Specialist and the other scholars |

"Host" includes playing offline. The table covers all 15 upgrades of the first version. Add a hook when the first upgrade needs it, not before.

**`OnTaken` and `OnGained` must stay separate.** Knowledge and base affinity are saved with the character. If Specialist moved them in `OnGained`, every load would do it again. Permanent changes belong in `OnTaken`; everything that lasts as long as you own the upgrade belongs in `OnGained`, as a `StatModifiers` entry.

The other upgrades of type 10 later need: a limit for affinity and knowledge (Generalist), minion room and craft results (One True Love), slot count and ability strength (One Trick Pony), `OnAbilityCast` (Ambitious) and `OnLevelUp` (Mitosis).

### 3. Rules that keep it clean

1. **Combat, bench and AI code never names an upgrade.** It only calls hooks. There is no `Has(PackTactics)` anywhere. To check, search for the class name: it should be found only in its own file. The bot and tests are the exception.
2. **If no hook fits,** add a general one that several upgrades could use, or drop the upgrade. Never add a special case.
3. **Upgrades do not know each other.** They meet only through game state: Chain Reaction asks whether the enemy was burning, not which upgrade lit it.
4. **Order must not matter.** `Modify` hooks add to a bonus, which is applied once at the end. Two upgrades of +10% and +20% always give +30%. **Limits come last and the lowest wins:** Generalist's 70% and One True Love's single minion hold whatever else you own.
5. **What an upgrade causes sets off no further `On` hooks**, except deaths. Its hits carry `FromUpgrade`. A creature dies only once, so chains of deaths end by themselves. Reviving is limited for each storm.
6. **Upgrades act through what exists:** `StatModifiers`, `HandleEffectPackage` and `TriggerAbility`. Resistances, sound and network sharing then keep working.
7. **Upgrades never save or send anything.** Only `UpgradeInventory` does, once for all of them.

A hit goes through at most about 15 owned upgrades, most of which do nothing, and `Hit` is a struct, so it should cost little and create no garbage. Measure this in a full storm before optimizing it.

### 4. The draft

`UpgradeDraft` runs on the host and works in fixed steps:

1. **Filter:** scope, `CanOffer`, `Excludes`, `MaxStacks`, already in this offer.
2. **Weigh:** base weight, times 3 for the element of the room, times 1.5 for elements you already own, times the pity bonus.
3. **Draw** three without repeats, with `Random(seed, player, draft number)`.
4. **Guarantee:** at least one fits what you own, and at least one does not. The first makes builds possible, the second keeps runs different.

`NoteLesson` already draws from a game seed (`GameSession.NoteSeed`). Use a separate seed, so adding an upgrade does not change what notes teach. Because the draw is deterministic, reloading a save does not give new offers.

All weights and odds go into `BalanceSettings_SO`, under a new header "Upgrades".

### 5. Ownership, network and saves

- `UpgradeInventory` is a `NetworkBehaviour` on the player, with one more for the party. It follows `PartyLessons`: the host decides, clients are told, and a player who joins late asks for everything. Every machine therefore knows every player's upgrades.
- The client sends only **which of the three** it chose. The host knows the offer, so a client cannot claim an upgrade it was not offered.
- **Not everything runs on the host.** Each player's own machine runs its dash, crafting and recycling, so those hooks run there. A counter is changed only on the machine that uses it.
- Saves hold `(upgradeId, rarity, stacks, targetId)`. Personal ones go in `SaveData`; party ones, the seed and any **unopened** drafts go in `SessionSaveData`. **Do not raise `CurrentVersion`:** `SaveHandler.ReadSlot` treats every other version as an empty slot, so all existing saves would be lost. New lists are simply empty in older saves, as with `lessons`.
- Effects are **never saved**. On load the list is read and `OnGained` runs again. An upgrade you rebalance is then correct in old saves too.

### 6. Interface

- A "Formula ready" prompt near the ability slots. It opens the draft with a key or button, once you are safe.
- Three gold-edged cards, in the style of the note and quest panel: title, element colours, one or two lines, and why it is offered ("goes with Pack Tactics").
- Use `UI_DocHandler.SetMenuOpen`, so the other UI fades as it does for the bench and pause menu.
- An owned list in the pause menu. Ability slots show a small mark if an upgrade changes that ability.

### 7. Tools and tests

- An editor window that simulates 10,000 runs and shows how often each upgrade is offered, and any that never are.
- A validator before each build: missing texts or amounts, upgrades whose conditions cannot be met.
- Automatic tests for what needs no scene: the draft gives the same offer for the same seed, and two upgrades give the same result in either order. The project has no such tests yet.
- `-mpUpgrade <id>` for the smoke test, to give the bot an upgrade and compare its `DAMAGE` lines with and without.

### 8. Can this design carry every upgrade?

**None of the 48 upgrades in this document is impossible.** They were sorted by reading the code, not by building them.

| Verdict | Upgrades |
|---|---|
| **Fits the hooks of section 2** (23) | All 15 of the first version. Rearguard, Investor, Bloom, Specialist, Nuclear Physicist, Bacteriologist, Dependent Reproduction, Ophthalmologist |
| **Needs one more general hook or limit** (18) | Generalist, One True Love, Mitosis, Ambitious, Field Medic, Transfusion, every fifth ability free, Conduit, Attunement, Steam, Magnetite, Unstable Mixture, Fortified, Early Bell, Borrowed Time, Philosopher's Stone, Everburning Lab, Homunculus |
| **Needs a feature the game does not have yet** (7) | Personal ability mods: Split Vial, Lingering, Echo, Volatile, One Trick Pony. New behaviour: Hoarders (minions fetch loot), Militia (villagers throw flasks) |

For the last group, build the feature first as a normal part of the game. The upgrade then only switches it on. Written the other way round, a whole feature would hide inside one upgrade.

**Kinds of upgrade this design does not suit.** They could be forced in, but not cleanly:

- **Upgrades that change other upgrades**, such as "your Pack Tactics also heals" or "copy your last upgrade". They break rule 3. Counting is fine: Conduit asks the inventory how many Heat upgrades you own.
- **Upgrades that depend on the order you took them.** They break rule 4.
- **Upgrades that replace how something works from the ground up**, such as "you now play as one of your minions". That is a game mode, not a hook.
- **Endless chains**, where effects trigger each other without limit. Rule 5 prevents them on purpose. Risk of Rain is built on them; this game would pay with unreadable fights and network traffic.

**The weak point to watch** is `Upgrade_SO` itself: all hooks are in one base class. About 25 is acceptable, because each is one empty line and all are called in one way. If it grows well beyond that, split it into small interfaces such as `IChangesDamage`. Doing that now would be more structure than 15 upgrades need.

### Changes needed in existing code

- **`CombatStatHandler` must pass on more.** `TakeDamage` does not know who hit, and `HitDealt` has no ability or element. Both should get the `Hit`.
- **`StatModifiers` only knows fixed amounts.** "30% less health" must keep following your health as it grows, so it needs percentages as well: base, plus fixed amounts, times (1 + the sum of percentages). Glass Heart, Hoard Master and Pack Lightly need this in the first version.
- **Damage over time is not a hit.** It is a change to the target's regeneration, so `ModifyDamageDealt` applies once, when it starts, and its ticks call no hook.
- **`EventDeclarer.MinionDied` cannot be used for "a minion fell".** It is also raised when a living minion is recycled or its level is unloaded (`MinionStats.OnDestroy`), so Last Breath would explode then. Call the hook in `Die`.
- **`VillageStorms` has no storm events.** It needs a start and an end.
- **Crafting spends its cost in three places** (`HandleOrganUse`, `HandleCoreUse`, `HandleEtherUse`) and checks it with `CanAfford`. A different price needs one place for the cost first.
- **A cooldown cannot be ended early** (`AbilityHandler.SetOnCooldown`). Its timer would keep running and end the next cooldown too soon. Ambitious needs it to be stoppable.
- **Ability mods belong to the whole party** (`AbilityModHandler`). If a personal upgrade used them, one player's Split Vial would change everyone's. `ResolvedAbility` must take the caster into account first. This is the largest change, and only step 5 needs it.
- **Seeing it.** Several players' effects can fill the screen. Give upgrade effects a shared limit.

## Alternatives considered

| Approach | Good | Bad | Verdict |
|---|---|---|---|
| **A small class for each behaviour, with fixed hooks** | Each upgrade is read, debugged and deleted in one place. Same pattern as abilities | A new behaviour needs a short script | **Recommended** |
| Assets put together in the inspector from "when / if / do" parts | Some new upgrades need no code | About half of the first upgrades change a number in the middle of a calculation, which this cannot do, so they become special cases. Hard to debug. Needs `[SerializeReference]`, which can lose data when a class is renamed | No. This was the first version of this proposal |
| Checks where they matter: `if (Has(PackTactics))` | Quickest for the first five | This is how spaghetti starts: every upgrade is spread over many files | No |
| Only stat changes | Simple, works with `StatModifiers` today | Not interesting | Not enough alone; `StatUpgrade` covers it |
| A visual scripting graph | Designers can build anything | Hard to test, slow in large fights | Too much for this |

If many upgrades later turn out to be the same with other numbers, give them one class and several assets. Do this when it happens, not in advance.

**What this is based on:**

- Slay the Spire 2: a relic is a small class that overrides hooks such as `BeforeCombatStart` ([modding tutorial](https://github.com/fresh-milkshake/Modding-Tutorial/blob/HEAD/docs/12-custom-relics.md)). This comes from modders, not the developers.
- Risk of Rain 2: items plug in at a few central places for stats, hits, deaths and damage taken ([modding wiki](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/Assets/Items/)).
- Unity describes ScriptableObjects that hold replaceable behaviour as the strategy pattern ([guide](https://unity.com/how-to/scriptableobjects-delegate-objects)).
- `[SerializeReference]` losing data after a rename ([Unity issue](https://issuetracker.unity3d.com/issues/serializereference-assets-lose-its-data-when-a-class-name-is-changed)). `[MovedFrom]` helps, but has had bugs of its own.

## Suggested order

Each step from the second on can be played, and you can stop after any of them.

1. **Prove the design.** Three very different upgrades, without an offer screen: Pack Tactics (changes a number), Last Breath (reacts to something) and Recycler (bench, on the player's own machine). Test offline and with two players. If one of them needs a special case, change the hooks now.
2. **Prove the fun.** Offer screen after storms, offline and online, with 15 upgrades: all the bold ones except Split Vial, Lingering and Conduit, which need steps 4 and 5.
3. **Saves, rarity, rerolls, late joiners.**
4. **Rooms offer their element.** Add elemental upgrades, up to about 40 in total.
5. **Ability upgrades**, after making ability mods personal.
6. **Grand Formulas, pacts and two-element upgrades**, about 70 in total.

After step 2, ask one question: *did two runs feel different, and could you say why?* If not, change the upgrades before building more system.

## Decisions for you

1. Each player's own upgrades plus a few for the party? (Recommended)
2. Drafts after storms, rooms and bosses, instead of on level-up? (Recommended)
3. Is about 15 upgrades a run right for how long you want a run to be?
4. May pacts affect only the player who takes them, or the party too?
5. Is "Formulas" the right name?
6. Does "100%" affinity and knowledge mean 100 for the scholars? (Recommended)
7. Ambitious and Mitosis: a fixed rule instead of a chance? (Recommended)
