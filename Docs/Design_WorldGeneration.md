# World Generation and Enemy Spawning: Design

Branch: `claude/map-generation-bb56bb` (based on `claude/first11changes`)

This document plans how the world described in the owner's "Overview of goal desired gameplay" is laid
out, generated and populated. It covers villages, elemental paths, locked elemental rooms, bosses and the final
alchemist. Nothing is implemented by this document; section 7 is the proposed order of work, and section 8
lists the questions the owner needs to answer.

## 1. What exists today

| Piece | Where | State |
|---|---|---|
| `MapGenerator` | `Scripts/Other/MapGenerator.cs` | Prototype. Places one random floor prefab and scatters forest props on a grid. `Start` is commented out, so it never runs. It sits on an object in `FirstLevel3D.unity`. It owns the `MapType` enum, which nothing uses. |
| `MapGeneration` | `Scripts/Testing/MapGeneration.cs` | Test dungeon. Builds random rooms and corridors as one plane per tile and one plane per wall, sharing `UnityEngine.Random` global state. Nothing uses it. |
| `EnemySpawnHandler` | `Scripts/EnemySpawnHandler.cs` | Works. On the host, it listens to `EventDeclarer.SpawnEnemies(SpawnLocationInfo)` and spawns waves: picks a random prefab, rolls a level by difficulty, scales stats, adds the element affinity and abilities from `GameCatalog.EnemyAbilitiesFor`, and network-spawns the creature when online. |
| `SpawnLocationInfo` | `Scripts/SpawnLocationInfo.cs` | A spawn point's settings as serialized fields: waves, count, radius, element (`PreferedElement`, or `RandomElement` with `ElementChance`), physical type, prefab list, march target. It can only be set in the Inspector. |
| `SpawnTrigger` | `Scripts/SpawnTrigger.cs` | A trigger collider that fires `SpawnEnemies` once when a player walks in, or on a timer. |
| Enemy prefabs | `Prefabs/LivingBeings/Enemies` | 11 prefabs (Crabito, Frog, Standing Frog, Goose, Grasshopper, Scorpio Grasshopper, Star Squid, Spider, Wormzard, Cone Quadruped, base Enemy). **None has its own affinities**: a creature's element comes entirely from the spawner. So any body can carry any element, and the prefab list per path is a choice about looks. |
| `DoorHandler` | `Scripts/Interactions/DoorHandler.cs` | A networked door with a working element lock. It opens when `Locked` is off, or when the interacting player's affinity in `elementalRequisite` is above `difficulty * 10`. A quest can also unlock it. Open/closed state is a `NetworkVariable`. **The lock settings (`Locked`, `elementalRequisite`, `difficulty`) are plain serialized fields**, so a door spawned at runtime would have default values on clients. |
| `RewardChest` | `Prefabs/MapObjects/Chests` | Model and animation only, with no script. There is no chest that gives loot yet. |
| Loot | `Scripts/Other/LootSpawnHandler.cs` | Drops are rolled on the host when an enemy dies, shown on every machine with ids shared across the network, and picked up through the host. There is a drop path (`RollDrops`, `SpawnDrops`, `NetworkCreature.ShareDefeatLoot`), but it is tied to an `EnemyStats`. |
| Quests / NPCs | `Scripts/Quest&NPC` | `Quest_SO` (rewards, kill and location goals), `QuestHandler`, and `NPC_Handler` with `NPC_SO` and `Dialogue_SO` for talking. `CharacterTag.Guard` already exists. |
| Map1 | `Scenes/Levels/FirstLevel3D/Map1/Map1.unity` | Built by hand: a start cabin set, about 70 low stone walls, trees, bushes, rocks, one `EnemySpawnObject`, a reward chest, an alchemy bench, and two baked `NavMeshSurface`s. It has no Unity Terrain. |
| Navigation | `com.unity.ai.navigation` 2.0.8 | NavMeshes are baked in the editor. Enemy AI runs on the host only (`NetworkCreature`). |

What multiplayer requires: only the host decides things and spawns `NetworkObject`s
(`NetworkSession.IsAuthority`, `NetworkObject.Spawn(destroyWithScene: true)`). Spawned prefabs must be in
`DefaultNetworkPrefabs`. A player who joins later must see the same world, with the same doors open.

## 2. World layout

```
                 N
          NW     |     NE            Village 1 sits at the world origin.
             \   |   /               Its 4 paths leave in 4 of the 8 compass directions.
       W ----[Village 1]---- E       Each path ends in a locked elemental room.
             /   |   \               When all 4 rooms are open, the 4th room's inner door
          SW     |     SE            opens onto the boss arena, and the road beyond the arena
                 S                   leads to Village 2.
```

- **World**: a chain of villages. Each village has up to 4 paths, one element per path. 15 elements across
  villages of 4 gives 4 + 4 + 4 + 3 (see Q1). After the last village comes the final alchemist's workshop.
- **Village**: a clearing about 60 m across, with cottages (`FullCabin`, `CabinandDoor`), the players' spawn
  points (`PlayerSpawnPoint`), an alchemy bench, villagers and guards (in a later step). Village *k + 1* is
  placed beyond village *k*'s boss arena, in the direction of the path that led to it.
- **Directions**: each village picks 4 of its 8 directions (N, NE, E, SE, S, SW, W, NW). It never picks the
  direction it was entered from (except for village 1), and never two neighbouring directions, so paths
  don't overlap. Village 1 therefore uses N/E/S/W or NE/SE/SW/NW, rotated by the seed.
- **Path**: about 120 to 180 m long and 10 to 14 m wide. It is built as a spline with 4 to 6 control points,
  each pushed sideways by a seeded amount from the straight line, so the path winds. Low walls, rocks and
  dense props from the path's terrain line its edges. Along the path are 3 to 5 **encounters**, each a trigger
  zone with a spawn point that gets harder towards the room (section 4).
- **Elemental room**: a small walled building at the end of the path.
  - Its entrance is a `DoorHandler` locked to the path's element. The difficulty rises with the village (Q3).
  - Inside: a loot chest, a quest or lore tablet, and a **sealed door** that can't be opened (the story's way
    to the end boss).
  - In the 4th room of a village, a second inner door leads on to the boss arena. It unlocks once all of the
    village's rooms are open.
- **Boss arena**: a round clearing with a boss spawn point. Beyond it lies the road to the next village.
- **Final alchemist**: after the last village's rooms, its arena is the alchemist's workshop. He retreats when
  defeated, and his crafting station becomes a large loot chest.

## 3. Terrain per element

Each element gets a **`Biome_SO`** (one asset per element) holding:

- the ground material and the fog and light tint;
- the props scattered along the path edges and in the interior, grouped by size as `MapGenerator` did;
- the **creature pool**: which enemy prefabs suit that terrain;
- `PhysicalShare`, the percentage of creatures that spawn purely physical, with no element;
- the `PhysicalType` that physical creatures favour.

Proposed terrains (owner to confirm or change; the creature pools use today's prefabs):

| Element | Terrain | Creatures | Physical type |
|---|---|---|---|
| Cold | Snowfield, ice sheets | Goose, Spider | Bludgeoning |
| Water | Marsh and shoreline, shallow pools | Frog, Standing Frog, Crabito | Bludgeoning |
| Earth | Rocky canyon | Wormzard, Cone Quadruped | Bludgeoning |
| Heat | Ash plain, lava cracks | Wormzard, Scorpio Grasshopper | Slashing |
| Air | Windy highland cliffs | Goose, Grasshopper | Piercing |
| Electricity | Storm plateau, metal pylons | Cone Quadruped, Star Squid | Piercing |
| Poison | Toxic swamp | Frog, Spider | Piercing |
| Acid | Corroded wasteland, acid pools | Crabito, Scorpio Grasshopper | Slashing |
| Bacteria | Rotting bog | Spider, Standing Frog | Bludgeoning |
| Fungi | Mushroom forest | Spider, Grasshopper | Piercing |
| Plant | Dense forest (Map1's trees and bushes) | Grasshopper, Scorpio Grasshopper | Slashing |
| Virus | Blighted forest | Spider, Frog | Piercing |
| Radiation | Glowing crater, crystals | Star Squid, Cone Quadruped | Bludgeoning |
| Light | White crystal desert | Star Squid, Goose | Piercing |
| Psychic | Floating ruins | Star Squid, Wormzard | Slashing |

The ground is generated as a **mesh per region**: the village disc, one strip per path, and the rooms. It is
nearly flat, with gentle seeded noise in height that stays flat near doors and buildings. I am not using
Unity Terrain: it has a single material per terrain object, it is heavy to build at runtime, and its
splat-map painting does not suit narrow paths. Props go onto the ground with a raycast. That is the one part
of `MapGenerator` worth keeping (`FindHighestPointAtLoc`), and it moves into the new generator.

Until there is art for each terrain, a `Biome_SO` can reuse the existing trees, bushes, rocks and walls with
a tinted ground material. The system does not depend on new art.

## 4. Enemy spawning on a path

The current spawner is reused and given two small changes:

1. **`SpawnLocationInfo` can be configured from code.** It gets a `Configure(...)` method, called by the
   generator, which sets the creature prefabs, element, physical type, element chance, waves, count, radius
   and strength. Spawn points placed in the Inspector keep working, and their serialized data is unchanged.
2. **A path element plus purely physical creatures.** Today `PreferedElement` is applied to every creature,
   and `ElementChance` only applies when `RandomElement` is on. I will change `SelectCreatureElement` so that
   `ElementChance` also decides, per creature, between the spawn point's element and none. A path sets
   `ElementChance = 100 - Biome.PhysicalShare`. Creatures without an element keep the physical type and the
   default attack. They already get both today.

Encounter `i` of `n` on a path rises in count and level along the path: `CreaturStrengthScalar` and
`MinimumCreaturesPerWave` grow with `i / n` and with the village index. The difficulty picked at game start
keeps applying through `CurrentDifficulty`. Each encounter is a `SpawnTrigger` with its `SpawnLocationInfo`,
fired once when a player walks in, exactly as in Map1.

All spawning stays on the host: `EnemySpawnHandler` already checks `IsAuthority` and network-spawns creatures.

## 5. Generation and multiplayer

- **`WorldGenerator`** (new; replaces both `MapGenerator` and `Testing/MapGeneration`) is a `NetworkBehaviour`
  placed in the world scene.
  - The host picks a **seed** and shares it in a `NetworkVariable<int>`. Offline, it picks the seed itself.
    A saved game stores its seed (Q6).
  - **Every machine builds the static world itself from the seed**: ground meshes, walls, props and
    buildings. These are not `NetworkObject`s, so nothing heavy crosses the network, and a player who joins
    later builds the same world. All randomness uses a `System.Random(seed)` owned by the generator, never
    `UnityEngine.Random`, so that the same seed gives the same world on every machine whatever else has rolled.
  - **The host alone** then spawns the interactive network prefabs: room doors, loot chests and the boss.
    Encounter triggers are local. They only fire `SpawnEnemies`, and only the host acts on it.
  - The host builds the NavMesh at runtime, once, with `NavMeshSurface.BuildNavMesh()` after the static
    world exists. Clients don't run enemy AI, so they don't need it. (Minions use NavMesh on the host as well,
    so this needs checking during play-testing.)
- **`WorldLayout`** is a plain C# class with no Unity objects. Given a seed and the list of elements, it
  returns the villages, directions, path splines, encounter positions and rooms. It keeps the layout rules
  separate from instantiating, and it can be tested in edit mode.
- **Doors**: `DoorHandler`'s lock settings become synced: `Locked`, `elementalRequisite` and `difficulty`
  get `NetworkVariable`s that the host sets before `Spawn`, initialised from the serialized fields, so doors
  placed in scenes behave as before. Opening a room is reported to the world's progress (below).
- **Loot chest** (new `LootChest`, `NetworkBehaviour`, `I_Interactable`, added to the `RewardChest`
  prefab): opens once and plays the lid animation. On opening, the host rolls a bundle for the room's
  element through `LootSpawnHandler`. Its drop code will be split, so a chest can drop the same kind of loot
  as a defeat, at a given element and strength, without an `EnemyStats`.
- **Quest and lore tablet**: an interactable that shows a `Dialogue_SO` through the existing NPC dialogue UI.
  Each element room has its own tablet text (Q7). It can also complete a `Quest_SO` (for example "Open the
  Plant room") so that `QuestHandler` tracks the progress and rewards.
- **`WorldProgress`** (host-owned, on the `WorldGenerator` object): records which rooms are open, as a
  `NetworkList<int>` of room ids. When every room of a village is open, it unlocks that village's boss door.
  It is saved with the session in a later step.

## 6. What is reused, replaced and removed

- **Reused**:
  - `EnemySpawnHandler`, `SpawnLocationInfo` and `SpawnTrigger`, with the two changes in section 4.
  - `DoorHandler` and its element lock, with synced lock settings.
  - `LootSpawnHandler`'s drop rules.
  - `Quest_SO`, `QuestHandler` and the NPC dialogue UI.
  - The existing prop, wall and cabin prefabs.
  - `PlayerSpawnPoint`, for the players' spawn in village 1.
- **Replaced and removed**: `Scripts/Other/MapGenerator.cs` together with its `MapType` enum, and
  `Scripts/Testing/MapGeneration.cs`. The dead `MapGenerator` object in `FirstLevel3D.unity` is removed with
  it. Both of the old generators' jobs are covered by `WorldGenerator`.
- **Untouched**: Map1 stays the hand-built level. The generated world gets its own scene,
  `Scenes/Levels/Generated/World.unity`, with the same managers as Map1 (network setup, spawn handler, loot
  handler, UI). The owner decides later whether it replaces Map1 (Q8).

## 7. Proposed order of work (one commit each)

1. `WorldLayout` + `Biome_SO` + `WorldGenerator`, building village 1 and its 4 paths (ground, edges, props).
   This step also adds the new scene and removes the old generators.
2. Path encounters: `SpawnLocationInfo.Configure`, the element-or-physical roll per creature, and encounter
   placement and strength along the path.
3. Elemental rooms: synced door lock settings, `LootChest` with split chest drops, the lore tablet, the sealed
   door, and `WorldProgress`.
4. Play-testing in the scene offline and with host and client. Fix what turns up, then push the branch.

Later, once the owner agrees on the order:

5. Villagers: NPCs that enemies target, with story dialogue.
6. Guards: their own AI state, defending the village and ignoring commands until the village is safe.
7. Boss arena and village bosses, and the boss door after the 4th room.
8. Villages 2 to 4, with their next element groups.
9. The final alchemist's fight and his lootable workshop.
10. Saving the seed and progress.

## 8. Open questions for the owner

1. **15 elements, 4 per village**: three villages of 4 and a last one of 3, or another split (for example
   5 villages of 3)?
2. **Element order**: which elements come first? Is it a fixed story order, a few fixed tiers with the order
   shuffled within each tier, or fully random per seed?
3. **Door threshold**: today a door opens above `difficulty * 10` affinity. How much affinity should the rooms
   need per village? Does one player with enough affinity open the door for the whole party (which is how it
   works today), or must each player meet the threshold?
4. **Boss door**: does the boss open after all 4 rooms, through the 4th room's inner door as written? Or does
   the boss arena have its own gate in the village, which would be simpler to read on the map?
5. **Open paths or a march**: is a path a series of encounters that trigger as you walk in (as in Map1), or
   should mobs also march on the village in storms ("horde-rush")? The spawner already supports marching on a
   target.
6. **Seed**: a new world for each new game, with the seed saved in the save slot? Or one fixed world?
7. **Room content**: what loot should a room give (a core, organs and ether of the room's element, knowledge,
   a tool)? Who writes the lore and quest texts? Placeholders for now?
8. **Map1**: should the generated world replace Map1 as the level that play starts in, or stay a separate
   scene for now?
9. **Terrain table** in section 3: are the terrains and creature pools right? Are new enemy models planned
   per terrain?
