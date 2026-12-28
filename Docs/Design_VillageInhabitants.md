# Village Inhabitants and Bosses: Design

The starting area and every later village have inhabitants: guards who defend the village, villagers who tell its
lore and hide from the storms, and, behind the gate, the village boss. This document says how each works and where
its code lives. Each section is written by the session that built it.

## 1. Guards (done)

### 1.1 Behaviour

- **Keeping watch.** Each guard has a post: one at the mouth of every path into the village (`GuardsPerPath`, side
  by side, facing down the path) and a ring around the village centre (`GuardsAtCenter`). While the village is safe
  it stands at its post and now and then strolls to a spot near it (`GuardPatrolRadius`, pauses between
  `GuardPatrolPauseMin` and `GuardPatrolPauseMax`).
- **Defending.** A guard fights hostiles that come into the village (its radius plus `GuardDefenceMargin`), and
  never chases them down the paths. It heals and supports allies with its abilities as minions do.
- **The alarm.** A village is *under attack* while a storm marches on it or a hostile is inside it (`Village`
  checks twice a second). Every guard of the village is then on duty.
- **Coming along.** A player asks a guard to come along by interacting with it (Z). If the village is safe it
  follows that player, helps them and takes their commands like a minion. If the village is under attack it
  answers "Not while the village is under attack! I'll come once it is safe." and keeps defending; it remembers
  the request and goes to the player when the village is safe. The same happens to a guard already following a
  player when the alarm goes: it drops its orders, runs back to defend, and returns to the player afterwards
  ("they proceed when the village is safe").
- **Sending it back.** Asking again sends it back to its post. Only one player leads a guard at a time; another
  player asking takes it over.
- **Staying home.** Guards belong to their village. When the party travels on, every guard of the village it
  leaves is sent back to its post and the village sleeps (its guards' AI is off) until the party returns.
- **Going down.** A guard is downed like a minion or player, not destroyed. Players can resurrect it (hold the
  interact key on it, as for a minion). If nobody does, it gets back up on its own once its village has been safe
  for `GuardRecoverySeconds`, with `GuardRecoveryHitpoints` of its health.

### 1.2 Code

| Piece | Where | What it does |
|---|---|---|
| `GuardStats` | `Scripts/StatHandlers` | The guard's `LivingBeing`: its village, post and leader, being asked (interaction), the alarm, going down and getting back up. Stats come from the balance settings when its village posts it. |
| `Village` | `Scripts/World` | One village at runtime (host): its gates, guards, size, the alarm, and sleeping while the party is elsewhere. Replaces the old `VillageGates` class inside `WorldGenerator`. Villagers and houses will join it. |
| `I_Downable` | `Scripts/Interfaces` | A being that is downed rather than destroyed and can be resurrected: players, minions, guards. `I_Resurrector` and `NetworkCreature` use it instead of a list of types. |
| AI | `AIStateHandler`, `AIPeacefulState`, `AIChaseState`, `AIObedienceState` | The ordinary creature AI. `AIPeacefulState` keeps watch (patrol around the post) when the guard follows nobody, and treats only hostiles inside the village as targets; with a player to follow it behaves as a minion. `AIStateHandler` gained `Teleport` and `SetAsleep`. |
| Network | `NetworkCreature` (region *Guards*) | Clients see who a guard goes with and whether it is on duty (for the prompt and for commands), ask the host, and get the guard's answer back. |
| Commands | `CommandMinion` | The local player's commands go to their minions and to the guards following them. |
| Spawning | `WorldGenerator.SpawnGuards` | Posts the guards of a village the first time the party gets there, with `guardPrefab`. |
| Prefab | `Prefabs/LivingBeings/Guards/Guard.prefab` | Placeholder: the armoured player model with `Animation/Animators/GuardAnimator.controller`, abilities Slash, Pierce and Heal_Ball. |

### 1.3 Balance settings (`BalanceSettings_SO`, *Village: guards*)

`guardsPerPath`, `guardsAtCenter`, `guardPostInset`, `guardCenterSpread`, `guardSpacing` (where they stand);
`guardHitpoints`, `guardPower`, `guardHealthRegeneration`, `guardPowerRegeneration`, `guardPhysicalResistance`,
`guardMoveSpeed`, `guardLevelsPerVillage` (how strong; hit points and power grow per level as enemies' do);
`guardDetectionRadius`, `guardDefenceMargin`, `guardPatrolRadius`, `guardPatrolPauseMin/Max` (how they watch);
`guardRecoverySeconds`, `guardRecoveryHitpoints` (getting back up).

### 1.4 Putting in the real guard model

`SummonSupport > Creatures > Set Up Creature From Mesh` (formerly *Set Up Enemy From Mesh*) now has a *Kind*:
pick **Guard**, give it the mesh and animations, and it builds a guard prefab in `Prefabs/LivingBeings/Guards` the
same way it builds enemies. Point `WorldGenerator.guardPrefab` (in `generatedMap1`) at it and register it in
`DefaultNetworkPrefabs`. The animator needs the states `Idle`, `Run`, `Melee`, `Projectile`, `SpecialAbility` and
`Death` (as `GuardAnimator` has).

### 1.5 Changes to existing systems

- `AIObedienceState`: any order without a target was turned into a *Move to* its destination. That sent minions
  towards the middle of the world after an order was cleared, and turned *Interact* orders into walking, so minions
  never opened doors or chests when told. Now a Follow order without a target ends the order, and Interact orders
  work again.
- `InteractHandler`: a downed being offers resurrection first (a downed guard is also an interactable for
  asking), and leaving a trigger removes all of its interactables.
- `Editor/EnemyFromMeshSetup` became `Editor/CreatureFromMeshSetup` (enemies and guards).
- Removed: `GuardPriest_1.prefab`, an unused 2D guard built on `EnemyStats`. Its pixel-art sprites in
  `Z_GetThisCornOutOfMyFace/Z_PixelArt/Guard` are still there, unused.

### 1.6 Testing

`MultiplayerSmokeTest -mpTravel` logs a `GUARDS` line with the status (count, awake, on duty, down, following),
asks the nearest guard to come along before the storms end, checks it follows once they do, and that it stays home
when the party travels.

## 2. Villagers and their cottages (done)

Branch: `claude/villager-ai-f284cf` (from the guards' commit on `Crew/12-26/StartClaudeWeek2`).

### 2.1 Behaviour

- **Living in the village.** Every village gets cottages (`HousesPerVillage`) round its centre, each with its
  villagers (`VillagersPerHouse`). They stand as far out as they fit, clear of the paths, gates, guard posts and
  buildings, and no closer to the centre than `HouseRingInset`; where a village has no room for all, fewer are built
  and the log says so. A calm villager strolls about in front of its cottage
  (`VillagerWanderRadius`, pauses between `VillagerWanderPauseMin` and `VillagerWanderPauseMax`).
- **Talking.** A player talks to a calm villager by interacting with it (Z, "Z to talk to *name*"). The conversation
  shows in the dialogue panel of the game UI: the villager's words typed out, the player's answers as buttons, and
  *Goodbye*. The player stands still and has the cursor meanwhile; cancel or pause ends it. A running villager only
  says its busy line ("Not now! Run!"), and ends a conversation that was going on when it starts to run.
  Conversations are local: each player talks on their own machine.
- **Lore.** Who a villager is comes from its village's biomes: `Biome_SO.Villagers` lists the characters (`NPC_SO`,
  each with a `Dialogue_SO`) that live in that element's villages. A village's villagers are taken in turn from the
  biomes of its paths. The characters in `ScriptableObject/Villagers` are **placeholders**, one per biome: every
  line in them says "(Placeholder: ...)". The owner writes the real characters, names and lore there (or adds more
  characters to a biome's list).
- **Fleeing and hiding.** Villagers never fight. When their village is under attack (`Village.UnderAttack`, the same
  alarm the guards answer), each villager, after a moment of its own (up to `VillagerHideDelay`), runs
  (`VillagerFleeSpeed`) to its cottage, or to the nearest cottage whose door still holds, and hides inside: out of
  sight, out of reach. A villager also runs from any hostile it sees within `VillagerFearRadius`, alarm or not. With
  no cottage to hide in, it runs away from the hostile in sight (`VillagerFleeDistance`), or to the village centre,
  where the guards are.
- **Coming out.** Once the village is safe and no hostile has been in sight for a while (between
  `VillagerComeOutDelayMin` and `VillagerComeOutDelayMax`), the villagers come out and go about their day.
- **Cottages under attack.** Cottages are on the villagers' side: enemies pick them as targets like any being, a
  cottage with villagers inside (`ShelterTargetWeight`) more readily than an empty one (`EmptyHouseTargetWeight`).
  A cottage's hit points are its door's and its own together. When it has lost the door's share
  (`HouseDoorHitpoints`), the door is broken: whoever hid inside runs out, and nobody hides in it any more. At 0 it
  collapses into a ruin, which stays. Cottages show their health bar only once hurt.
- **Villagers' bars.** A villager's health bar shows only while the local player is within 5 m of it (*Show Within
  Distance* on the `CreatureHealthBar` of `Villager.prefab`), so a village full of villagers stays uncluttered.
  Villagers have no power bar: they have no abilities (no `AbilityHandler`), and only beings that pay power for
  their abilities show one.
- **Villagers attacked.** Enemies target villagers (`VillagerTargetWeight`) and kill them for good: the body lies
  for `VillagerCorpseSeconds` ("*name* was killed." in golden letters), then is gone.
- **Resurrection hook.** Villagers are `I_Downable`, so the existing resurrection (`Revivable`, `I_Resurrector`,
  `VillagerStats.Resurrect`, the network sync) already works for them, with `VillagerResurrectHitpoints`. It is
  switched off by one line: `VillagerStats.CanBeResurrectedBy` returns false (and `Revivable` then prompts "Beyond
  your skill to bring back"). A future resurrection skill makes that return true for a resurrector who has it.
- **Sleeping villages.** When the party leaves a village, its villagers stop hiding or running, are back home at
  once and sleep with the guards until the party returns. Broken doors and ruins stay as they were left.

### 2.2 Code

| Piece | Where | What it does |
|---|---|---|
| `VillagerStats` | `Scripts/StatHandlers` | The villager's `LivingBeing`: its village, cottage and character (lore), its mood (calm, fleeing, hiding), hiding and coming out, talking (`I_Interactable`), dying for good and the resurrection hook. |
| `HouseStats` | `Scripts/StatHandlers` | A cottage as a `LivingBeing` without abilities that never moves: hit points with the door's share, the villagers hiding inside, the broken door and the ruin. |
| `AIFleeState` | `Scripts/AI_States` | Running to a shelter and hiding, or running away; waiting inside until it may come out. |
| `AIPeacefulState` | `Scripts/AI_States` | A villager strolls about its home (the guards' patrol, generalised as `StayAbout`) and turns to `AIFleeState` instead of `AIChaseState`. Enemies weigh cottages and villagers when they pick a target. |
| `Village` | `Scripts/World` | Gained its cottages and villagers, `NearestShelter`, and tells villagers of the alarm and of sleeping. |
| `WorldGenerator.SpawnHouses` | `Scripts/World` | Places the cottages of a village the first time the party gets there, with `housePrefab` and `villagerPrefab` (see 2.4), and gives each villager its character (`VillagerCharacter`). |
| Conversations | `NPC_Handler`, `NPC_UI_Handler`, `NPC_SO`, `Dialogue_SO` (`Scripts/Quest&NPC/NPC`) | `NPC_Handler` holds who an NPC is (set at runtime for villagers) and whether its quest unlocked more lines; `NPC_UI_Handler` runs the conversation in the game UI (`NPC_Text`, `NPC_Options` in `GamePlayUI.uxml`). |
| Network | `NetworkCreature` (region *Villagers*) | The host runs every villager and cottage. Clients get each villager's character and mood (hidden villagers are hidden on every machine), and hit points and death of both through the usual vitals. |
| Prefabs | `Prefabs/LivingBeings/Villagers/Villager.prefab`, `Prefabs/MapObjects/Cottage.prefab` | Placeholders: the guard's human model without armour (with `GuardAnimator`), and the `CabinandDoor` meshes with a flattened copy as the ruin. Both are in `DefaultNetworkPrefabs`. |

### 2.3 Balance settings (`BalanceSettings_SO`, *Village: villagers*)

`housesPerVillage`, `villagersPerHouse`, `houseRingInset`, `houseClearance` (where cottages stand);
`houseHitpoints`, `houseDoorHitpoints`, `housePhysicalResistance`, `houseLevelsPerVillage` (how sturdy, growing per
level as enemies do); `shelterTargetWeight`, `emptyHouseTargetWeight`, `villagerTargetWeight` (how much enemies want
them); `villagerHitpoints`, `villagerHealthRegeneration`, `villagerLevelsPerVillage`; `villagerWalkSpeed`,
`villagerFleeSpeed`, `villagerFearRadius`, `villagerWanderRadius`, `villagerWanderPauseMin/Max`,
`villagerHideDelay`, `villagerComeOutDelayMin/Max`, `villagerFleeDistance` (how they behave);
`villagerCorpseSeconds`, `villagerResurrectHitpoints` (dying).

### 2.4 Putting in real models and cottages

- **Villager model:** `SummonSupport > Creatures > Set Up Creature From Mesh`, *Kind* **Villager**, builds a villager
  prefab in `Prefabs/LivingBeings/Villagers` from a mesh and its animations, on the placeholder `Villager.prefab`.
  The animator needs `Idle`, `Run` and `Death`. Point `WorldGenerator.villagerPrefab` (in `generatedMap1`) at it and
  register it in `DefaultNetworkPrefabs`.
- **Cottage:** a cottage prefab needs, on its root: a `NetworkObject`, `HouseStats` (tag *Building*), a
  `NetworkCreature`, a `CreatureHealthBar` with *Only When Hurt*, a `BoxCollider` around it, and a `NavMeshObstacle`
  (box, carving) of the same size; the root on the *Minion* layer. `HouseStats` takes the door, the standing house
  and the ruin (three child objects it shows and hides) and the entrance (an empty child in front of the door, where
  villagers go in and come out). The door faces the cottage's forward (+Z): cottages are placed facing the village
  centre. Point `WorldGenerator.housePrefab` at it and register it in `DefaultNetworkPrefabs`.
- **Characters:** add `NPC_SO` assets (with a `Dialogue_SO` each) to a biome's *Villagers* list. The greeting must be
  one of the dialogue's NPC keys for the player's answers to show; each answer is a player key whose value is the
  villager's reply, which again may be an NPC key with more answers.

### 2.5 Changes to existing systems

- `LivingBeing`: `UsesAbilities` (beings without abilities, like cottages and villagers, need no ability handler)
  and `RemainsWhenDead` (clients apply the host's death to downable beings and to cottages, which stay as ruins).
- `I_Downable.CanBeResurrectedBy` and `Revivable`: a downed being can refuse a resurrector (the villagers' hook).
- `CharacterTag`: `Villager` and `Building`, both on the players' side.
- `Targeting.LivingBeingMask`: removed the layer "Guard", which does not exist (guards, villagers and cottages are
  on the *Minion* layer).
- `AIPeacefulState.CheckVisionBlocked`: buildings cut out of the NavMesh counted as blocking the view of themselves;
  now only what ends the NavMesh before the target's edge blocks the view. Its unused angle parameter is gone.
- `AIPeacefulState.ChooseWeightedTarget`: the candidates' weights are cleared before each choice (they piled up),
  and a candidate of weight 0 is never picked.
- `NPC_UI_Handler` was a 2D-era interactable with its own trigger and the pause menu's `PlayerOptions` panel. It is
  now only the conversation; the interaction belongs to whoever owns the NPC (`VillagerStats`). The dialogue has its
  own answers panel, `NPC_Options`, in `GamePlayUI.uxml`.
- `NPC_SO`: the `NPCName` enum is replaced by a free `Name`, plus `BusyLine`.
- `Dialogue_SO.GetPlayerResponses` added unlocked answers to the asset's own list (they piled up in the asset);
  it now returns a copy.
- `CreatureHealthBar`: *Only When Hurt*, and *Show Within Distance*: the bars show only while the local player is
  that close (0: at any distance). Villagers 5 m, enemies 40 m (`Enemy.prefab`; this replaces the unmerged branch
  `claude/enemy-healthbar-range-03b9e4`, which hid enemy bars beyond 40 m on the old per-creature canvas,
  `CreatureHPCanvasHandler`, since removed). Guards, minions, turrets and cottages keep 0.
- `CreatureFromMeshSetup`: the *Villager* kind.
- Removed: `Quest&NPC/Villagertest1/NPC_Prefab.prefab`, the unused 2D test NPC (circle trigger, "Tab to interact").
  `NPC_Test.asset` and `Dialogue_Villager1.asset` stay as examples.

### 2.6 Testing

`MultiplayerSmokeTest` logs a `VILLAGERS` line (count, awake, calm, fleeing, hiding, dead, with a character) and a
`HOUSES` line (count, spawned, doors broken, ruins, lowest health), each with how many enemies are after them (`huntedBy`), with every status. Once a storm's enemies are
about, a host or offline run puts one by a cottage and logs what it goes for and what the cottage lost. At the end it
wrecks a cottage (`HOUSE` lines): it breaks the door of the one with the most villagers inside,
checks they came out, then brings it down and checks the ruin stays.
The `VILLAGERS` line also counts the villagers' bars the local player sees within 5 m and farther away
(`barsNear`, `barsFar`) and their power bars (`powerBars`, always 0). A host or offline run brings a calm villager
next to its player and logs `BAR` lines: the villager's bar before (far, hidden) and after (shown, no power bar),
and an enemy's.

## 3. Bosses (done)

Branch: `claude/boss-ai-1a9e71` (from the villagers' commit on `Crew/12-26/StartClaudeWeek2`).

### 3.1 Behaviour

- **The arena.** Behind every village's gate a passage leads into a round **boss arena** on a level of its own:
  the passage is a ramp up or down (the seed picks, `ArenaHeight`) to the arena's ground. The arena has the look of
  its boss's biome and pools of the boss's element (`WorldShape`, *Boss arenas*). It always has its full
  `ArenaRadius`: where a path or room comes near, the passage grows longer instead (up to `ArenaPassageMax`),
  carrying the arena out past it. Its own gate on
  the far side is the way on: it stays locked until the boss is defeated, and the party travels to the next village
  by gathering in that gate's gateway. The last village's arena has no gate out. Coming back from the next village,
  the party arrives inside the village by its gate, as before.
- **Which boss.** `WorldGenerator.bossPrefabs` lists the bosses. Each village gets one, picked by the village's seed
  among the bosses of the village's elements (or among all of them if none is of its elements), so every machine
  builds the same arena. With no boss prefabs the arenas are empty and their gates open.
- **The fight.** The boss waits at its arena's centre. It fights only hostiles inside the arena (and
  `BossArenaMargin` beyond its edge), and never follows anyone out. The fight starts when it has a foe there: its
  hit points are set for the party's size (`BossHitpoints`, `BossHitpointsPerExtraPlayer`) and it rises with its
  challenge (golden letters on every screen). When no hostile has been in the arena for `BossResetSeconds`, or the
  party leaves the village, the fight is over: it is whole again, its summons go, and it starts again at stage one.
- **Stages.** As its hit points fall below each stage's threshold (`BossStages`, *Starts Below Health*), the boss
  enters that stage, announced on every screen. What it does in a stage is on its Boss asset: its abilities, whether
  it chases or **strafes** round its target, whether it **dodges**, whether it **heals in pools**, and whether the
  stage **summons**. How fast it is, how often it attacks and how many it summons is in the balance settings
  (*Move Speed Scale*, *Attack Interval*, *Summons*). A fight never goes back a stage.
- **Telegraphs.** Its special attacks are *Telegraphed Abilities* (`TelegraphAbility`, on the existing ability
  system): their area shows on the ground (a circle at the target or several scattered round it, a ring round the
  boss, a cone or a line from it), fills up over the wind-up, and then everyone the ability may hit inside it is hit.
  Every machine replays the cast, so every player sees the warning and the hit; only the host applies the harm.
- **Strafing.** In reach of its target, a strafing boss steps round it (`StrafeStepDegrees`) at a distance it can
  hit from (`StrafeRangeShare` of its ability's reach, at least `StrafeMinDistance`), facing it, switching sides
  every few seconds (`StrafeSwitchSecondsMin`/`Max`) or when the way is blocked.
- **Dodging.** A dodging boss watches for hostile projectiles about to pass through it (`DodgeLookAhead`,
  `DodgeMargin`) and hostile telegraphs covering it, and (with `DodgeChance`, at most every `DodgeCooldown`) dashes
  out of the way (`DodgeDistance`, `DodgeSpeedScale` for `DodgeSeconds`), sideways for projectiles and out of the
  area for telegraphs.
- **Healing in pools.** A boss whose stage heals in pools, below `BossPoolHealBelow` of its hit points, walks to the
  nearest pool of its element in its arena and stands in it until it is back at `BossPoolHealUntil`, or gives up
  after `BossPoolHealGiveUp` seconds; then it waits `BossPoolHealCooldown` before it tries again. Pools heal anything
  that thrives on their element (affinity over 100: minions and players too) by `PoolHealPerSecond` of its maximum
  hit points every second; others still take the biome's pool damage.
- **Summons.** A stage that summons calls up creatures of the boss's biome (or the Boss asset's *Summons*) round it,
  through the storms' spawner (`EnemySpawnHandler`, `SpawnLocationInfo`): they go for the nearest player.
- **The bar.** Every player in the game sees the boss bar at the top of the screen while the fight is on: the boss's
  name and epithet, its hit points (the lost part trails behind), a marker where each later stage starts (dimmed once
  passed), the icons of the status effects on it while they last (with their stacks), and the stage it is in. It shows *Defeated* until the boss is gone. A player who joins mid-fight sees it
  at once.
- **Defeat.** The boss drops `BossLootDrops` loot rolls (the usual loot table), the arena's gate unlocks, and its
  defeat is announced on every screen.

### 3.2 Code

| Piece | Where | What it does |
|---|---|---|
| `Boss_SO` (*Create > SummonSupport > Boss*) | `Scripts/Bosses` | What a boss is: name, epithet, element, challenge and defeat lines, its own summons, and its stages (`BossStage`: name, announcement, abilities, movement, dodges, heals in pools, summons). No numbers: those are in the balance settings. |
| `BossStats` | `Scripts/StatHandlers` | The boss's `EnemyStats`: its arena, stats from the balance settings at its village's level, the fight (start, reset, stages by hit points, summons, defeat) and the announcements. `BossStats.FightChanged` tells every machine where a fight stands. |
| `AIChaseState` | `Scripts/AI_States` | Gained `ChaseMovement` (chase or strafe), dodging, and the attack interval as a setting (`SetStyle`). Any creature could use them; only bosses do now. |
| `AIPoolHealState` | `Scripts/AI_States` | Walking to a pool of its element and healing there. |
| `AIPeacefulState` | `Scripts/AI_States` | A boss ignores hostiles outside its arena and, idle, waits at the arena's centre. |
| `TelegraphAbility` (*Create > Abilities > Telegraphed Ability*) | `Scripts/ScriptableObject/Abilities_Scripts` | The telegraphed attacks: where they land, their sizes, wind-up, count and scatter; the hit, and what falls onto their circles (the players' meteors are these too: Design_Meteors.md). |
| `TelegraphIndicator` | `Scripts/Abilities` | The warning on the ground: pooled meshes (circle, cone, line) with `Material/Telegraph/Telegraph.shader` (material `Resources/TelegraphIndicator.mat`), filling over the wind-up; `TelegraphArea` (what it covers). |
| `TerrainPool` | `Scripts/World` | Pools now know their element and heal what thrives on it (and still harm what does not, if the biome says so). `TerrainPool.All` for the bosses to find them. |
| Arena | `WorldLayout.LayOutArena`, `WorldTerrain` (arena region and pools), `WorldGenerator` (region *Bosses*: `BossFor`, `SpawnBoss`; arena ground and walls; the arena's gate) | Lays out, builds and fills the arena; travel onward starts from the arena's gate. |
| `Village` | `Scripts/World` | Its boss and arena gate (`SetUpArena`, `BossDefeated`); a sleeping village's boss is back at its arena's centre. |
| Boss bar | `PlayerUIHandler` (region *Boss bar*), `BossBar` in `GamePlayUI.uxml` | The HUD bar, with the boss's status effects from `StatusEffectHandler.StatusEffectChanged`. |
| Network | `NetworkCreature` (region *Bosses*) | The host runs the boss; every machine gets the fight's stage (`bossFightStage`), hit points through the usual vitals, and its abilities and telegraphs through the usual cast sharing. |
| Assets | `Prefabs/LivingBeings/Bosses/Boss.prefab`, `ScriptableObject/Bosses/Boss_EmberWyrm.asset`, `ScriptableObject/Abilities_SOs/BossAbilities/*_Heat_Boss.asset` | The placeholder boss, see 3.4. |

### 3.3 Balance settings (`BalanceSettings_SO`, *Bosses*)

- *Stats:* `bossHitpoints`, `bossHitpointsPerExtraPlayer` (share added per player after the first), `bossPower`,
  `bossHealthRegeneration`, `bossPowerRegeneration`, `bossPhysicalResistance`, `bossElementAffinity`,
  `bossMoveSpeed`, `bossLevelsPerVillage` (levels scale them as they scale enemies), `bossDetectionRadius`.
- *The fight:* `bossArenaMargin`, `bossResetSeconds`, and `bossStages`: per stage, *Starts Below Health* (the first
  stage's is ignored; each must be lower than the one before), *Move Speed Scale*, *Attack Interval* and *Summons*.
  A Boss asset uses as many stages as both it and this list have.
- *Strafing:* `strafeStepDegrees`, `strafeRangeShare`, `strafeMinDistance`, `strafeSwitchSecondsMin/Max`.
- *Dodging:* `dodgeCheckInterval`, `dodgeChance`, `dodgeCooldown`, `dodgeDistance`, `dodgeSpeedScale`,
  `dodgeSeconds`, `dodgeMargin`, `dodgeLookAhead`.
- *Healing in pools:* `poolHealPerSecond` (all pools, for anything thriving on their element),
  `bossPoolHealBelow`, `bossPoolHealUntil`, `bossPoolHealCooldown`, `bossPoolHealGiveUp`.
- *Summons and rewards:* `bossSummonRadius`, `bossSummonStrength`, `bossLootDrops`.

The arena's size, level and pools are world-shape settings with the rest of the layout (`WorldGenerator` > *Shape* >
*Boss arenas*: `ArenaRadius`, `ArenaHeight`, `ArenaPassageLength` (never so short that the ramp is steeper than 30
degrees), `ArenaPassageMax`, `ArenaPassageWidth`, `ArenaPathClearance`, `ArenaPools`, `ArenaPoolRadius`,
`ArenaPoolDepth`). The telegraphed attacks' damage, cooldown, cost, range, sizes and wind-up are
on their ability assets, as for every ability.

### 3.4 Making a new boss, and putting in real models

- **The placeholder** is the *Ember Wyrm* (Heat): the Wormzard's model at twice its size, with three stages:
  *Smoulder* (chases; Burning Slash, Ember Slam, Meteor Rain), *Blaze* (strafes, dodges, summons; adds Flame Breath)
  and *Inferno* (strafes, dodges, heals in pools, summons; Flame Breath, Flame Lance, Firestorm, Ember Slam). Its
  names and lines are placeholders for the owner to rewrite on `Boss_EmberWyrm.asset`.
- **A new boss:** make a Boss asset (*Create > SummonSupport > Boss*), give it its element, lines and stages, and
  telegraphed abilities (*Create > Abilities > Telegraphed Ability*; any other ability works too). Then run
  `SummonSupport > Creatures > Set Up Creature From Mesh` with *Kind* **Boss** and the Boss asset: it builds a
  variant of `Boss.prefab` in `Prefabs/LivingBeings/Bosses` from the model and its animations, with the Boss asset
  set, registered in the network prefab list. Add it to `WorldGenerator.bossPrefabs` in `generatedMap1`.
- **Animations:** bosses use the creature controller's states (Idle, Run, Melee, Projectile, SpecialAbility);
  telegraphed abilities play *SpecialAbility*.
- `Boss.prefab` has no `CreatureHealthBar`: the HUD bar replaces it, status effect icons included.

### 3.5 Changes to existing systems

- `TerrainPool` no longer switches itself off when its biome's pools are harmless: every pool now heals beings that
  thrive on its element (`PoolHealPerSecond`), players and minions included. `Configure` takes the pool's element.
- `AIChaseState`: its fixed one-second attack interval (`const AttackInterval`) is now a setting (default 1), and it
  first asks `AIPoolHealState` whether to go and heal.
- `AIPeacefulState`: a boss's targets are only those in its arena; idle, it holds the arena's centre.
- `LivingBeing.ThrivesOn` (affinity over `ThrivingAffinity`, 100): one place for what `Ability.HasElementalSynergy`
  checked by itself; pools and bosses use it too.
- `CombatStatHandler.Restore` is public (pools heal with it).
- `StatusEffectHandler.StatusEffectChanged`: raised on every machine when an effect starts or ends on a being, after
  `SufferedStatusEffects` counts it. The boss bar uses it; the creature bars still get their icons through
  `EnemyStats.AddStatusEffectSymbol` and `I_ResourceBar`, which could move to this event.
- `Projectile`: a list of the projectiles in flight (`Projectile.Flying`), with their caster and velocity, for
  dodging.
- `LootSpawnHandler`: a boss rolls `BossLootDrops` times.
- Travel: the way onward is now through the arena. The party gathers behind the **arena's** gate, which opens when
  its boss is defeated (the village's own gate still opens when the storms are cleared, into the arena).
  `WorldGenerator.GatewayCenter(onward)` is the arena's gateway. `WorldShape.Validate` spaces the villages for the
  arena too.
- `CreatureFromMeshSetup`: the *Boss* kind.
- `MultiplayerSmokeTest`: `-mpBoss` (3.6); with `-mpTravel` the host defeats the boss before travelling.

### 3.6 Testing

`MultiplayerSmokeTest -mpBoss` (with `-mpScene generatedMap1`), offline and host + client: the host ends the first
village's storms, opens its gate, and every machine sends its player into the arena. The host gives the players
100000 hit points and keeps them where they stepped in (summoned creatures shove them about, and a player shoved
out of the arena resets the fight), lets the boss fight for 12 seconds, then brings its hit points below each
stage's threshold and shoots at it, forgets its pool-heal cooldown and takes it low enough to want a pool, and at
the end defeats it. Every machine logs a `BOSS` line with each status (stage, hit points, whether the boss bar is
shown and what it says, telegraphs on screen and seen so far, creatures near the boss) and takes one picture of the
last stage (`boss-<role>.png` next to the log); the host or offline game also gets the boss's own `[Boss]` and
`[AI]` lines (`BOSSLOG`: the fight starting, summons, dodges, pool heals, defeat) and the final `BOSS RESULT`.
With `-mpTravel` as well, the party then travels on through the arena's gate and back.

What the runs showed (15 December 2026, placeholder Ember Wyrm, level 1):
- Offline: the fight started against a party of 1 at 4000 hit points; Meteor Rain's circles landed on and around
  the player; the bar showed *Stage 1 of 3: Smoulder*, then *Blaze* and *Inferno* as the stages came, with 3 and 4
  Heat creatures summoned; the boss dodged the player's projectiles in the dodging stages; below 45 % it walked to a
  Heat pool and healed (23 % to 59 % before giving up after 12 s); defeated, its arena's gate unlocked. 32
  telegraphs in the fight. The test also chills the boss twice and poisons it, and checks the bar shows two icons
  and none once they wear off (on the host and the client alike). Raised (+4 m) and lowered (-4 m) arenas were both
  fought through, each with a complete NavMesh path from the village up or down the 12 m ramp to the arena's centre;
  laid out over 40 seeds, 83 arenas came out raised and 77 lowered.
- Host + client: 6400 hit points for a party of 2; the client saw the same telegraphs in the same places, the bar
  with the same stages and hit points, *Defeated*, and the boss gone. No exceptions on either machine.
- Earlier runs found that a player standing still dies to one Meteor Rain at normal hit points (three circles on
  the same spot), which pauses the game for the death menu; hence the test's sturdy players. The damage numbers on
  the placeholder abilities are first guesses for the owner to tune.

Not tested: fighting the boss by hand (real players moving, dodging telegraphs, using their abilities on it),
balance, how the arena looks, a player joining in the middle of a fight, leaving the village mid-fight, and bosses
in villages 2 to 4.
