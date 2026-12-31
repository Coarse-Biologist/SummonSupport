# Upgrades: meaningful randomness in each playthrough

**Status (2026-12-30): 95 Formulas are built**: the 15 bold ones and the 15 exploits, with offers, declining, saves and the pause menu page; then all scholars, and four families of one Formula for each element or ability type. See **What is built**, below. It replaces what the later sections proposed wherever the two differ. The rest (combos, other pacts, Grand Formulas, Militia) is still a proposal. All numbers are starting points for playtests.

## Summary

After a storm, a cleared elemental room or a boss, each player is offered **three upgrades and takes one**. What you were offered shapes the run, because upgrades change how you play, not only your numbers.

The recommendation, in short:

1. Call them **Formulas**. Each player drafts their own. A few rare ones (**Grand Formulas**) come from bosses, and the party votes on them.
2. Most Formulas make **minions** better in a specific way. Minions deal the damage; the player supports them.
3. Each kind of behaviour is one small class, called from about a dozen fixed places. Combat, bench and AI code never names an upgrade, which is what keeps this from becoming spaghetti.
4. The host draws every offer from the game's seed, as notes do now. A run's upgrades are saved as a list of ids and stack counts.
5. Build it in seven steps. The first tests the design with three upgrades, the second tests with 15 whether drafting is fun.

## What is built

**For players**

- Every storm, elemental room and boss brings the next offer closer: a storm gives a quarter of one, a room half, a boss a whole. A new character starts at three quarters, so the first storm brings an offer. That comes to about 15 in a run.
- "Formula ready" then shows on the HUD. **R** (left on the D-pad) opens it. Nothing opens by itself.
- An offer has three cards. Take one, decline all of them for core power, or decide later. Each player gets their own offers.
- Declining pays 20 core power for each Common card, 40 for each Rare and 80 for each Epic.
- Each card says whether it affects **the player and their minions**, **the whole party** or **the village** (its guards, villagers and storms). There is no vote: a party Formula works for everyone as long as the player who chose it is in the party, and the others are told who chose it.
- The Stats button in the pause menu has a page with the player's Formulas and the number of offers that wait.

| Formula | Common / Rare / Epic | Affects |
|---|---|---|
| Last Breath | 40 / 60 / 90% of its maximum health as damage, within 5 m | Player |
| Pack Tactics | 10 / 15 / 20% for each other minion on the enemy | Player |
| Bodyguards | 25 / 35 / 50% of the damage, from a minion within 10 m | Player |
| Second Wind | Gets up after 2 s with 30 / 50 / 80% health | Player |
| Hoard Master | 10 / 13 / 17% for each minion beyond two | Player |
| Carry Their Burden | 30 / 40 / 50% faster. Excludes Pack Lightly | Player |
| Shared Dose | 50 / 70 / 100% of the heal | Player |
| Adrenal Resurgence | 40 / 60 / 90% faster attacks for 10 s | **Party** |
| Spite | 30 / 40 / 55% more damage, for 8 s | Player |
| Surplus Yield | Every 5th / 4th use is free. Beams don't count | Player |
| Pack Lightly | 20 / 27 / 35% faster with 3 or fewer abilities | Player |
| Frugal Brewer | 50 / 65 / 80% off the first craft after a storm | **Party** |
| Recycler | Rare only: everything that was paid | Player |
| Investor | 10 / 15 / 20% of the core power held | **Party** |
| Glass Support | 40 / 55 / 70% more minion damage, always 40% less health | Player |
| Exploits | 25 / 33 / 45%; Groundbreaker 50 / 65 / 85%; Corrosion 15 / 20 / 27% | Player |
| Steam Engine | A minion hitting an overheated or slipping enemy moves and attacks 20 / 30 / 45% faster for 3 s | Player |
| Mitosis | Every 4th / 3rd / 2nd level a minion duplicates itself, if there is room. Recycling the copy gives nothing | Player |
| Carnivore | A minion gains 2 / 3 / 4 maximum health for each enemy it strikes down, and loses 15 when it falls (never below 50) | Player |
| Fortified | Guards resist your strongest element by 40 / 60 / 80% of your affinity to it, 90 at most | **Village** |
| Amplified | Guards deal 50 / 75 / 110% more elemental damage for every 100 affinity to your strongest element | **Village** |
| Sociopath | Guards and villagers have 90% less health; one of your abilities, at random, gets 1 / 2 / 3 random mods | **Village** |
| Pure Support | You heal 70 / 100 / 140% more; you can slot only abilities for allies | Player |
| Pure Crafter | Everything you craft costs 40 / 50 / 60% less; you can slot nothing. Excludes Carry Their Burden and Surplus Yield | Player |
| Role Reversal | You can slot only abilities for enemies, minions only those for allies. Minions heal 20 / 40 / 70% more, and one with a free slot gets a Healing Orb that costs no power | Player |

**Families:** one Formula for each element or ability type.

| Family | Common / Rare / Epic | Affects |
|---|---|---|
| Scholars (15, one for each element) | 75 / 100 / 130 affinity and knowledge, once. The prices are in section 5 and are the same in every rarity | Player |
| Specialist, Generalist | All knowledge arrives as 100 / 115 / 130%. Everything becomes 50 / 60 / 70, and affinities stop 10 above that | Player |
| Masteries (9, one for each ability type) | 60 / 90 / 130% more damage and healing, always 30% less cost and 30% shorter cooldowns; nothing else can be slotted | Player |
| Overpopulations (15, one for each element) | 1 / 2 / 3 more waves in the storm on that element's path | **Village** |
| Status specialists (15, one for each element) | One status effect lands 2 / 3 / 4 times at once and lasts 50% longer; your other harmful ones, and broods, no longer land | Player |

- A player can have **one scholar** (Specialist and Generalist count), **one status specialist**, and **one rule about slots**: a mastery, Pure Support, Pure Crafter or Role Reversal. Such a rule empties the slots it forbids. A dash is not slotted, so it always stays, and there is no dash mastery.
- **A family counts as one in the draw**, as likely as the likeliest of its cards; then one of its cards is picked. Weights: exploits 2, masteries and status specialists 1.5, overpopulations 0.6, everything else 1.
- A Village Formula works once, for the player who chose it, and nobody else can take the same one.
- An overpopulation is offered only while its element's path is still ahead, in a later village. A mastery, Pure Support and Role Reversal are offered only to a player who knows at least two abilities they could still slot.
- A mastery helps everything the player casts, because they can slot nothing else: what a charge or a teleport sets off is an ability of another type.

**An exploit appears only once someone can inflict its effect.** Nearly all status effects are bought at the bench as ability mods, so for most elements that means after buying one. Only Gravity Well (Void) and Grasping Vines (Tangled) have theirs from the start.

**The code** (`Scripts/Formulas`, assets in `ScriptableObject/Formulas`)

| Part | Job |
|---|---|
| `Formula_SO` | Base class with the hooks. One small class for each behaviour, one asset for each Formula |
| `OwnedFormula` | One Formula at work for one player: rarity, a counter, a marked enemy. Not saved |
| `PlayerFormulas` | On the player: what they chose, shared with every machine, and what works for them (their own, plus party ones) |
| `FormulaHooks` | The only place the game asks Formulas anything. Adds up bonuses and applies limits |
| `FormulaDraft`, `FormulaOffers` | Draws the cards; keeps, answers and saves the offers |
| `FormulaScreen` | The HUD line and the cards |
| `Scholar`, `SlotRule`, `StatusEffectFormula` | Base classes of the families: what excludes what, which abilities may be slotted, who inflicts an effect |

**Hooks added for the second batch:** `OnTaken` (once, when chosen: what is saved with the character), `OnLevelUp`, `OnHitDealt`, `OnMinionDefeatedEnemy`, `HealingBonus`, `HarmTakenBonus`, `CooldownBonus`, `ExtraStatusStacks`, `StatusDurationBonus`, `BlocksStatus`, `AllowsSlot`, `LimitAffinity`, `ExtraWaves` and `UpdateAbilities`. Prices can now also rise.

**To test:** start a build with `-mpRole offline -mpFormulaEffects`. It gives the player each new Formula in turn and logs what it does as PASS or FAIL. `-mpPlay -mpFormulas` compares host and client.

**To add a Formula:** write a class that overrides the hooks it needs, create its asset, and fill in the texts and amounts. `GameCatalogSync` gives it an id, and it is offered from then on. Numbers of the offers are in the balance settings, under "Formulas".

**Different from the proposal**

- **Offers are drawn on each player's own machine**, not by the host. The player's machine already owns their level, abilities and save. The offers are saved, so reloading does not change an offer that waits; no seed is needed.
- **Stats are looked at twice a second** on the host instead of through events for slots and minions, because those change in many places.
- **The host trusts the owner about a free cast**, because only the owner counts their casts.
- No stacks, no rerolls, and no icons on cards yet.

**Changed elsewhere because of it**

- **A crafted minion had its network component twice**, and so did the Crabito enemy. In a game for two, the host was taken for the owner of everyone's minions as well, so the host's Formulas reached them. The second copy is gone, and `NetworkCreature` no longer allows one.
- **Recycling now returns a share of what was paid.** Before, it was estimated from the minion's stats, which better tools had already raised, so the tools counted twice and a full return would have been endless profit. Minions from older saves still use the estimate.
- **Attack speed now works.** Every creature had the stat, but nothing read it.
- `StatModifiers` has percentages, and `VillageStorms` tells every machine when a storm starts and ends.

**Are the elements even?** What is built: four Formulas for each element (exploit, scholar, overpopulation, status specialist), and Steam Engine for Heat and Water. They become uneven with the proposed pairs, not counting Elemental Infatuation, which gives every element one more:

| Element | Pairs |
|---|---|
| Heat | 3 |
| Air, Plant, Poison, Water | 2 |
| Cold, Earth, Electricity, Virus, Bacteria, Acid, Fungi, Radiation, Light | 1 |
| Psychic | 0, but it is half of all 14 Infatuation cards |

To keep them even, build first the pairs of elements that have one (Magnetite, Pandemic), and leave one of Heat's three for last. No new mechanic is needed.

**Tested on 2026-12-30**

- Offline in the editor: every Formula by its effect on a test enemy, player or minions; all 15 exploits; the draw over 2,000 offers; taking, declining and "decide later"; saving and loading, also from a save without Formulas; the cards and the pause menu page.
- Host and client, two matches of 3 and 4 storms, playing by themselves: both machines agreed at all times on every player's Formulas, health and speed. Party Formulas reached the other player and ended when their owner left. Each player got their own offers. Every fifth cast was free on both machines.
- Repeat it with the smoke test: `-mpPlay -mpFormulas`.
- **Not tested yet:** offers from rooms and bosses online, a player who joins with Formulas from a save, a controller, and whether it is fun or balanced.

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

**Decided on 2026-12-29:** 82 upgrades are in, counting each element's card. **Bold** ones are the 15 of the first version. What was turned down is listed at the end, so it is not suggested again.

### 1. Minions

- **Last Breath**: a minion that falls bursts for damage of its element.
- **Pack Tactics**: minions hitting the same enemy deal more damage for each other minion on it.
- **Bodyguards**: the minion nearest you takes part of the damage you would take.
- **Second Wind**: the first minion to fall in each storm gets up again by itself.
- **Hoard Master**: for every minion beyond two, your minions gain 10% damage and speed. You start with room for two, so offer it once there is room for three. Excludes One True Love.
- **Carry Their Burden**: while all 6 of your slots are filled, minions move 30% faster. Players fill their slots anyway, so check that it is a real choice.
- One True Love: you can have only one minion, but what you put into it counts three times. Offer it only to a player with at most one minion.
- Mitosis: every third time you level up, a minion duplicates itself. Needs free room for a minion.

### 2. Support

- **Shared Dose**: a heal on one minion also reaches the nearest other minion for half.
- **Adrenal Resurgence**: reviving a minion gives it a burst of attack speed.
- **Spite**: an enemy that hits you is marked. Minions prefer it, and it takes 30% more damage from you and your minions.

### 3. Your abilities

- **Surplus Yield**: every fifth ability you use costs no power.
- **Pack Lightly**: with 3 or fewer abilities slotted, you move 20% faster. Player speed is multiplied by itself in `PlayerMovement.HandleMove`, so +20% on the stat would be +44%: use about +9.5%, or fix that first.
- One Trick Pony: you can slot only one ability, but its damage, healing and shields are 4 times as strong. Try 3 times first, so the player does not become the damage dealer.
- Ambitious: when all your abilities are on cooldown, one of them is reset, at most once every 20 seconds. The limit matters with One Trick Pony, which would set it off on every cast.

### 4. Workshop

- **Frugal Brewer**: the first craft after each storm is half price.
- **Recycler**: recycling a minion gives its full cost back.
- **Investor**: when a storm ends, you gain 10% of the core power you hold.

### 5. Scholars: they decide what your run is about

**Built**, with rarities: see **What is built**.

Offer them early, and at most one for each player: each excludes the others.

- Specialist: all your knowledge moves to your highest element. It cannot be undone, so the card shows the result before you choose.
- Generalist: all knowledge and affinities become 60, and affinities can never exceed 70 (knowledge is not limited). It opens every elemental door at once, because a door needs only 10 affinity now.
- One for each element. Each **adds 100** affinity and 100 knowledge in its element, at a price:

| Scholar | Element | Price | How much it hurts |
|---|---|---|---|
| Nuclear Physicist | Radiation | 20% less maximum health | Always |
| Bacteriologist | Bacteria | Half of every other affinity | Always, more so later |
| Dependent Reproduction | Virus | Crafting minions costs 30% more | At the bench |
| Ophthalmologist | Light | Weak to Psychic and Earth | On two paths |
| Cryologist | Cold | You move 10% slower | Always, a little |
| Hydrologist | Water | Weak to Electricity and Cold | On two paths |
| Geologist | Earth | Your dash takes twice as long to recharge | When in danger |
| Pyrotechnician | Heat | Abilities cost 10% more power | Always, a little |
| Meteorologist | Air | You take 15% more physical damage | Against physical enemies |
| Electrical Engineer | Electricity | Cooldowns are 10% longer | Always, a little |
| Toxicologist | Poison | Your health regenerates half as fast; heals work as usual | Between fights |
| Acid Chemist | Acid | Half your armor | Against physical enemies |
| Mycologist | Fungi | Your minions have 10% less health | Always, a little |
| Botanist | Plant | Weak to Heat and Acid | On two paths |
| Neuroscientist | Psychic | 15% less maximum power | Always, a little |

**How the prices are balanced.** A price that always applies is small (10 to 15%). A price that applies only sometimes is large. These are judgements, not measurements.

**What "weak" means.** The affinity can never exceed **25**. This is a limit like Generalist's, so it needs no new mechanic. The limit must stay above what an elemental door needs (10 now): otherwise a player alone could never open that door, and the game would be stuck.

**What +100 means.** At 100 affinity you are immune to an element, and above it, its hits heal you (the maximum is 200). Every elemental scholar is therefore at least immune to their element from the moment they choose. That is strong, and the reason for a price.

### 6. Elements

**Exploits: one for each element.** Your minions deal more damage to enemies suffering that element's status effect. You inflict the effect, your minions use it, so they reward supporting.

| Upgrade | Element | Enemies that are | Minion damage |
|---|---|---|---|
| Shatter | Cold | Chilled | +25% |
| Undertow | Water | Slipping | +25% |
| Groundbreaker | Earth | Knocked back | +50%, because it lasts only 1 second |
| Stoke the Fire | Heat | Overheated | +25% |
| Eye of the Storm | Air | Carrying a Void | +25% |
| Short Circuit | Electricity | Electrified | +25% |
| Lethal Dose | Poison | Poisoned | +25% |
| Corrosion | Acid | Dissolving | +15%, because the effect already lowers armor |
| Opportunistic Infection | Bacteria | Lethargic | +25% |
| Spore Frenzy | Fungi | Mad | +25% |
| Strangleroot | Plant | Tangled | +25% |
| Outbreak | Virus | Infected | +25% |
| Half-Life | Radiation | Ionized | +25% |
| Blind Spot | Light | Blinded | +25% |
| Mind Break | Psychic | Charmed | +25% |

- How long each effect lasts is in the table "How long the effects last", below.
- Stacks of the effect do not raise the bonus. Several exploits add up, so an enemy that is chilled and poisoned takes +50% from a player who owns both.
- Offer one only to a player who, alone or through a minion, has an ability that inflicts the effect. Otherwise it would do nothing.
- They are **one class and 15 assets**: a status effect and an amount.

- Synergy: whenever you gain affinity in one element, you gain half as much in another element you chose. It counts from when you take it.

**Status effect combos.** Most work on enemies that have **both** effects. They are offered once you have **30 affinity in both elements**.

| Combo | Elements | What it does |
|---|---|---|
| Elemental Infatuation | Psychic + one other (14 cards) | A charmed enemy that also has the other element's effect casts for free, and its hits deal extra damage of that element. The extra is 10% at 30 affinity and rises evenly to 81% at 200 (39% at 100), by **your** affinity in that element |
| Magnetite | Earth + Electricity | An electrified enemy that is knocked back electrifies every enemy near where it lands |
| Flash Freeze | Cold + Water | A chilled and slipping enemy freezes solid at once for 2 seconds, instead of needing 5 stacks of chill (which freeze for 3 seconds) |
| Pandemic | Virus + Bacteria | An infection that spreads also makes its new victims lethargic |
| Caustic Burst | Acid + Heat | When an overheated enemy that is also dissolving dies, its explosion dissolves the armor of everyone it hits |
| Toxic Spores | Poison + Fungi | A mad enemy that is also poisoned poisons everything it hits |
| Firestorm | Air + Heat | When an overheated enemy is pulled into a Void, every enemy in that Void overheats |
| Event Horizon | Air + Radiation | Each ability an enemy uses inside a Void makes that Void last 1 second longer, up to 5 seconds more |
| Photosynthesis | Light + Plant | Blinded enemies give off a large, light-coloured aura that heals your minions, by your Plant affinity |

**Other element pairs,** also at 30 affinity in both:

- Bloom (Plant + Poison): poisoned enemies leave a healing plant when they fall.
- Steam Engine (Heat + Water): minions that hit a burning or slipping enemy move and attack 30% faster for 3 seconds.

They ask for affinity, not for "an upgrade of each element" as in Hades: you can have only one scholar, and an exploit is offered only for effects you can already inflict.

**Rules for the combos**

- **Charm is shorter than madness** (done: 10 and 12 seconds) and needs more stacks (4 and 3), because it is stronger. A combo card that charms or maddens must give enough stacks, or say that it only gives one.
- **Minions attack charmed enemies today.** With Infatuation they must leave them alone, or they kill their own helper (`ModifyTargetWeight`). It therefore excludes Mind Break.
- **Madness beats charm** in `Relationships`: an enemy with both attacks your side too. For the Psychic + Fungi card, charm must win.
- **Free casts have a natural price** in the Radiation card: ionized enemies lose health whenever they cast.
- **Photosynthesis cannot hurt a minion**, even one with low Plant affinity, as long as its aura only heals. Affinity is checked for damage, never for healing (`CombatStatHandler.ApplyHeal`). So give it no damage part, unlike the normal Plant aura. Several auras on one minion do not add up.
- **What a combo spreads does not spread again** (rule 5).
- **Families share their chance in the draft.** Otherwise 14 Infatuation cards and 15 exploits would crowd out everything else. A family counts as one upgrade in the draw; then one of its cards is picked, by your affinities.

**Void, Air's status effect** (done, `VoidWell`). The enemy that has it pulls every other enemy within 7 m to it, faster than they walk. Gravity Well is now an Air ability that inflicts it.

- Where Voids overlap only the oldest pulls, so a group struck at once gathers in one place. When it ends or its enemy dies, the next one takes over. A second Void therefore makes the pull last longer, not stronger.
- Bosses are too heavy to be pulled, but can carry a Void. Tangled enemies are held where they are.
- For Event Horizon, each cast inside must lengthen the oldest Void in reach. For Firestorm, `VoidWell` knows who it has caught.

**How the three effects that stop enemies differ** (done)

| Effect | Stops | When | Character |
|---|---|---|---|
| Chilled | Everything | At the 5th stack, for 3 seconds. Then all chill is gone | Slow build-up, one long stop |
| Electrified | Everything, for 1 second | Each time the enemy attacks. The shock jumps to the 2 nearest enemies within 6 m | Punishes attacking, best against groups |
| Tangled | Only the feet | At once, for 5 seconds. Neither knockback nor Void moves it | Holds a place, best against melee |

**How long the effects last** (done: `statusEffectDurations` in the balance settings). The stronger an effect is each second, the shorter it lasts. Charm and madness are the strongest, so instead of being short they **need several stacks**: 4 for charm, 3 for madness. Each stack renews the ones before it, and their icon is faded until they take hold. A charmed or mad enemy takes no more stacks until it is free again.

| Seconds | Effects |
|---|---|
| 1 | Knocked back |
| 5 | Tangled, Void |
| 6 | Overheated, Blinded, Electrified |
| 8 | Poisoned, Lethargic, Infected, Dissolving, Ionized |
| 10 | Charmed (from the 4th stack), Chilled, Slipping |
| 12 | Mad (from the 3rd stack) |

### 7. Village

- Militia: while villagers hide in a cottage, it throws flasks at enemies near it, until its door breaks. See below.
- Fortified: guards share the resistance of your strongest element. **Built.**

**Militia: what it takes** (small to medium, roughly 4 or 5 scripts):

1. `HouseStats` gets an ability and a way to cast it. Today it has none (`UsesAbilities` is off for buildings).
2. The aiming in `TurretAI` works only for turrets. Make it work for any being that stands still, instead of copying it.
3. It fires only while `Occupants` is not empty and `DoorBroken` is false. Both exist already.
4. One new flask ability. The host fires it and the other machines replay it, as they do for turrets.
5. Villager AI and animations stay as they are.

Build it as a normal feature that is switched off. The upgrade only switches it on.

### 8. Pacts: strong, with a price

- **Glass Support**: minions deal 40% more damage, and you have 40% less health.
- Borrowed Time: the next storm is a third larger, and everyone drafts twice after it.
- Early Bell: the next storm starts in 20 seconds, and after it every player gets a better draft (see *Rarity*).

Borrowed Time and Early Bell reach the whole party, so tell everyone who chose it, and give the extra draft to everyone.

### 9. Grand Formulas (after a boss, for the party)

- Portable Lab: the bench can be used from anywhere outside storms.
- Mass Mitosis: each player gets one more minion slot and, in it, a free copy of the minion with the most elemental affinity.

### Turned down

Hoarders, Rearguard, Overflowing Flask, Transfusion, Chain Reaction, Static Dash, Split Vial, Lingering, Echo, Volatile, Conduit, Steam, Unstable Mixture, Philosopher's Stone.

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

*Written before the first version. Names and details changed: see **What is built**.*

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
| `ModifyDamageDealt` | `CombatStatHandler.CreateContext`, where party lessons multiply damage today | Host | Pack Tactics, Glass Support, Hoard Master, Spite. Later: the exploits |
| `ModifyDamageTaken` | `CombatStatHandler.TakeDamage` | Host | Bodyguards, Meteorologist |
| `OnDamageTaken` | `CombatStatHandler.ApplyDamage`, beside `HitDealt` | Host | Spite |
| `OnHealed` | `CombatStatHandler.ApplyHeal` | Host | Shared Dose |
| `OnMinionDown` | `MinionStats.Die`, on the host only: clients run it too | Host | Last Breath, Second Wind |
| `OnMinionRevived` | `MinionStats.Resurrect` | Host | Adrenal Resurgence |
| `OnEnemyDefeated` | `EnemyStats.Die`, on the host only | Host | Later: Bloom |
| `ModifyTargetWeight` | `AIPeacefulState.ChooseWeightedTarget` | Host | Spite |
| `OnAbilityCast`, `ModifyAbilityCost` | `AbilityHandler.CastAbility`, `GetModifiedCost` | Owner and host | Surplus Yield |
| `ModifyCraftCost`, `ModifyRecycleReturn` | `AlchemyHandler` | Owner | Frugal Brewer, Recycler |
| `OnStormStarted`, `OnStormEnded` | `VillageStorms.RunStorms`, told to every machine | All | Second Wind, Frugal Brewer, Investor |
| `OnSlotsChanged`, `OnMinionsChanged` | `PlayerAbilityHandler`, `AlchemyHandler` | All | Pack Lightly, Carry Their Burden, Hoard Master |
| `OnGained`, `OnLost` | `UpgradeInventory`, also after loading | All | `StatUpgrade`, Glass Support |
| `OnTaken` | `UpgradeInventory`, **once**, when the upgrade is chosen | Owner | Later: Specialist and the other scholars |

"Host" includes playing offline. The table covers all 15 upgrades of the first version. Add a hook when the first upgrade needs it, not before.

**`OnTaken` and `OnGained` must stay separate.** Knowledge and base affinity are saved with the character. If Specialist moved them in `OnGained`, every load would do it again. Permanent changes belong in `OnTaken`; everything that lasts as long as you own the upgrade belongs in `OnGained`, as a `StatModifiers` entry.

What the other upgrades need later is in section 8.

### 3. Rules that keep it clean

1. **Combat, bench and AI code never names an upgrade.** It only calls hooks. There is no `Has(PackTactics)` anywhere. To check, search for the class name: it should be found only in its own file. The bot and tests are the exception.
2. **If no hook fits,** add a general one that several upgrades could use, or drop the upgrade. Never add a special case.
3. **Upgrades do not know each other.** They meet only through game state: Bloom asks whether the enemy was poisoned, not what poisoned it.
4. **Order must not matter.** `Modify` hooks add to a bonus, which is applied once at the end. Two upgrades of +10% and +20% always give +30%. **Limits come last and the lowest wins:** Generalist's 70 and One True Love's single minion hold whatever else you own.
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
- **Not everything runs on the host.** Each player's own machine runs its casts, crafting and recycling, so those hooks run there. A counter is changed only on the machine that uses it.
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

**Yes, all 82.** They were sorted by reading the code, not by building them.

| Verdict | Upgrades |
|---|---|
| **Fits the hooks of section 2** (43) | All 15 of the first version. All exploits. Bloom, Specialist, and the scholars for Radiation, Bacteria, Virus, Cold, Earth, Heat, Air, Poison, Acid, Fungi and Psychic |
| **Needs one more general hook or limit** (38) | On the Void: Firestorm, Event Horizon. Affinity limit: Generalist, Ophthalmologist, Hydrologist, Botanist. Minion room and craft results: One True Love, Mass Mitosis. Cooldowns: Electrical Engineer, Ambitious. Slot count and healing: One Trick Pony. Level-up: Mitosis. Affinity gains: Synergy. Storms and drafts: Borrowed Time, Early Bell. When a status effect lands, spreads or ends a life: Elemental Infatuation (14), Magnetite, Flash Freeze, Pandemic, Caustic Burst, Toxic Spores, Photosynthesis. One each: Steam Engine (a minion's hit), Fortified, Portable Lab |
| **Needs a feature the game does not have yet** (1) | Militia |

The scholars for each element are **one class and 15 assets**: the element is a field, and most prices are stats.

**Kinds of upgrade this design does not suit.** They could be forced in, but not cleanly:

- **Upgrades that change other upgrades**, such as "your Pack Tactics also heals" or "copy your last upgrade". They break rule 3. Reading the game is fine: Bloom asks for your affinity, not for another upgrade.
- **Upgrades that depend on the order you took them.** They break rule 4.
- **Upgrades that replace how something works from the ground up**, such as "you now play as one of your minions". That is a game mode, not a hook.
- **Endless chains**, where effects trigger each other without limit. Rule 5 prevents them on purpose. Risk of Rain is built on them; this game would pay with unreadable fights and network traffic.

**The weak point to watch** is `Upgrade_SO` itself: all hooks are in one base class. About 25 is acceptable, because each is one empty line and all are called in one way. If it grows well beyond that, split it into small interfaces such as `IChangesDamage`. Doing that now would be more structure than 15 upgrades need.

### Changes needed in existing code

- **`CombatStatHandler` must pass on more.** `TakeDamage` does not know who hit, and `HitDealt` has no ability or element. Both should get the `Hit`.
- **`StatModifiers` only knows fixed amounts.** "30% less health" must keep following your health as it grows, so it needs percentages as well: base, plus fixed amounts, times (1 + the sum of percentages). Glass Support, Hoard Master and Pack Lightly need this in the first version.
- **Damage over time is not a hit.** It is a change to the target's regeneration, so `ModifyDamageDealt` applies once, when it starts, and its ticks call no hook.
- **`EventDeclarer.MinionDied` cannot be used for "a minion fell".** It is also raised when a living minion is recycled or its level is unloaded (`MinionStats.OnDestroy`), so Last Breath would explode then. Call the hook in `Die`.
- **`VillageStorms` has no storm events.** It needs a start and an end.
- **Crafting spends its cost in three places** (`HandleOrganUse`, `HandleCoreUse`, `HandleEtherUse`) and checks it with `CanAfford`. A different price needs one place for the cost first.
- **A cooldown cannot be ended early** (`AbilityHandler.SetOnCooldown`). Its timer would keep running and end the next cooldown too soon. Ambitious needs it to be stoppable.
- **A status effect does not remember who caused it.** `StatusEffectHandler` gets the caster but does not keep it. The combos need it, to know whose upgrades and affinity count.
- **Infections spread as a real status effect** (done). A victim gets Infected stacks, so it counts as infected, and everyone catches an outbreak at most once (`SpreadEffectScript`). Pandemic can hook in where the victim gets its stacks.
- **Electrified stuns whoever casts** (done), through the new `Stun` status effect (1 second), and shocks the 2 nearest enemies with it.
- **The host checks what a player's cast costs and its cooldown** (`NetworkCombatant.CanCastOnServer`). Surplus Yield and Ambitious must reach the host too, or it rejects the free or early cast.
- **Ability mods can stay as they are.** They belong to the whole party (`AbilityModHandler`), and making them personal would have been the largest change. The upgrades that needed it were turned down.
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
2. **Prove the fun.** Offer screen after storms, offline and online, with 15 upgrades: all the bold ones.
3. **Saves, rarity, rerolls, late joiners.**
4. **Scholars, exploits, and rooms that offer their element.** With the affinity limit.
5. **The status effect combos.**
6. **Pacts and Grand Formulas.** With the hooks each of them needs.
7. **Militia.**

After step 2, ask one question: *did two runs feel different, and could you say why?* If not, change the upgrades before building more system.

## Decisions

**Made on 2026-12-29:** which upgrades to keep; elemental scholars add 100 affinity and knowledge; Mitosis and Ambitious follow a fixed rule instead of a chance; "weak" is an affinity limit.

**Made on 2026-12-29, for the first version:**

1. Each player's own Formulas, plus a few that affect the party. The card says which. No vote.
2. Offers after storms, rooms and bosses.
3. About 15 in a run.
4. One player may decide a pact alone (Borrowed Time, Early Bell). Everyone is told who chose it and gets the extra or better offer.
5. An offer can be declined for core power, by how rare its cards are.
