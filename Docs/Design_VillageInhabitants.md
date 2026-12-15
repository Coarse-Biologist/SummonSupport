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

## 2. Villagers

*To be written by the villager session.*

## 3. Bosses

*To be written by the boss session.*
