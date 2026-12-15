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
- `CreatureHealthBar`: *Only When Hurt*.
- `CreatureFromMeshSetup`: the *Villager* kind.
- Removed: `Quest&NPC/Villagertest1/NPC_Prefab.prefab`, the unused 2D test NPC (circle trigger, "Tab to interact").
  `NPC_Test.asset` and `Dialogue_Villager1.asset` stay as examples.

### 2.6 Testing

`MultiplayerSmokeTest` logs a `VILLAGERS` line (count, awake, calm, fleeing, hiding, dead, with a character) and a
`HOUSES` line (count, spawned, doors broken, ruins, lowest health), each with how many enemies are after them (`huntedBy`), with every status. Once a storm's enemies are
about, a host or offline run puts one by a cottage and logs what it goes for and what the cottage lost. At the end it
wrecks a cottage (`HOUSE` lines): it breaks the door of the one with the most villagers inside,
checks they came out, then brings it down and checks the ruin stays.

## 3. Bosses

*To be written by the boss session.*
