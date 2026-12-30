# World Generation and Enemy Spawning: Design

Branch: `claude/map-generation-bb56bb` (based on `claude/first11changes`)

This document describes how the world from the owner's "Overview of goal desired gameplay" is laid out,
generated and populated: villages, elemental paths, storms, locked elemental rooms, bosses and the final
alchemist. Sections 1 to 3 are the survey and plan; sections 4 to 6 describe what is built; section 7 is the
order of work and section 8 the owner's decisions.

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
| `RewardChest` | `Prefabs/MapObjects/Chests` | Model and animation only, with no script (Map1). The chest that gives loot is `RoomChest`. |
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
             /   |   \               Storms march in along the paths, one direction at a time.
          SW     |     SE            After the last storm, the boss gate opens onto the boss
                 S                   arena and the road to Village 2.
```

- **World**: a chain of villages. Each village has up to 4 paths, one element per path. The 15 elements are
  shuffled by the seed and split 4 + 4 + 4 + 3, with the village of 3 placed at a random stage (both editable:
  section 5a). After the last
  village comes the final alchemist's workshop.
- **Village**: a clearing about 60 m across, with cottages (`FullCabin`, `CabinandDoor`), the players' spawn
  points (`PlayerSpawnPoint`), an alchemy bench, villagers and guards (in a later step). Village *k + 1* is
  placed beyond village *k*'s boss arena, in the direction of the path that led to it.
- **Directions**: each village picks as many of its 8 directions (N, NE, E, SE, S, SW, W, NW) as it has
  elements, never the direction it was entered from. Neighbouring directions are 45 degrees apart. A path's
  sideways wander grows with distance from the village, so paths that leave next to each other still
  separate cleanly.
- **Path**: about 260 to 380 m long and 10 to 14 m wide. It is built as a spline with 7 control points,
  each pushed sideways by a seeded amount from the straight line, so the path winds. Low walls, rocks and
  dense props from the path's terrain line its edges. The ground is coloured by the path's element. Each path
  has a **storm spawn point** near its room, from which its storm marches on the village (section 4). Some
  terrains will be tunnels and others open-air. The owner is designing the terrains, props and art; the
  generator uses cheap placeholders until then.
- **Elemental room**: a small walled building at the end of the path.
  - Its entrance is a `DoorHandler` locked to the path's element. It opens for a player whose affinity
    in that element reaches `ElementalDoorAffinity` in the balance settings (50 by default).
  - Inside: a loot chest, a lore tablet, and a **sealed door** that can't be opened (the story's way
    to the end boss).
- **Boss gate**: the way to the boss arena and the next village. It is a gate on the village edge that can be
  opened or destroyed once the last enemy of the village's last storm is defeated (section 4).
- **Boss arena**: a round clearing with a boss spawn point, on a level of its own above or below the village, reached
  by a ramp. Beyond it lies the road to the next village.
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

The ground is drawn into a **grid of 1 m cells** (`WorldTerrain`). Each cell is empty (the outside) or belongs to
the village, a path or a room, and every cell corner has a height: the region's ground, and separately the outside
ground. Each region becomes one ground mesh, tinted with its biome's colour through a `MaterialPropertyBlock`;
level stretches are merged into long quads and sloping cells are quads of their own. Walls stand wherever a region
meets the outside, and the biome's props stand on the outside ground in a band just beyond them. Unity Terrain is
not used: it has one material per terrain object, it is slow to build at runtime, and it does not suit narrow
winding paths. Tunnels can later be added as a biome setting that roofs a path.

### Terrain features per biome

Each `Biome_SO` shapes its path under *Terrain* and *Pools*:

- **Climb and mountain** (`Elevation`, `MountainHeight`, `MountainRadius`, `HillSpread`, `MountainColor`): the path
  climbs smoothly to its room, which stands `Elevation` above the village. The climb runs from 15 % to 85 % of the
  path. The outside rises with it as a ridge, falling away over `HillSpread` on either side, and as a mountain
  around the room, `MountainHeight` higher still. Its slopes are bumpy, take the biome's props
  (`MountainPropDensity` per 100 m², see *Props outside the walls*), and are coloured `MountainColor`. The room is cut into the mountain, its walls rising to the slopes.
- **Uneven ground** (`GroundRoughness`): seeded bumps in the path, as dunes, rubble or roots. They fade out
  towards the village and the room, so the path meets both level.
- **Walls** (`WallHeightMultiplier`): multiplies the generator's wall height along the path and in its room,
  making tall canyons or low edges. Every wall also rises and dips along its length (*Wall Height Variation* and
  *Wall Variation Scale* on the generator).
- **Pools** (`PoolsPer100m`, radius, depth, colour, glow, damage): bowls dug into the path, away from its ends and
  from each other, holding a disc of liquid.
  - A pool with `PoolDamagePerSecond` hurts whoever stands in it, once a second (`TerrainPool`, host or offline).
    The damage is of the biome's element, so affinity resists it, through
    `CombatStatHandler.TakeEnvironmentalDamage`.
  - The NavMesh ignores the liquid, so creatures wade through the bowl.

| Biome | Terrain features |
|---|---|
| Cold | Climbs 30 m to a snowy mountain 35 m above the room |
| Air | Climbs 14 m on a windy ridge to a hill; low walls |
| Psychic | Climbs 8 m to a lilac rise; tall, wavering walls |
| Earth | Canyon: walls 2.2 times as tall; rubble |
| Light | Dunes (the most uneven ground); low walls |
| Water | Many harmless pools and puddles; lower walls |
| Heat | Glowing lava pools (8 damage a second) |
| Acid | Acid pools (6) |
| Radiation | Glowing green pools (5) |
| Electricity | Charged puddles (4); taller walls |
| Poison | Toxic pools (4) |
| Bacteria | Many shallow, rotting puddles (2); uneven |
| Fungi | Faintly glowing spore puddles (2); uneven, taller walls |
| Virus | Purple pools (3) |
| Plant | Harmless forest ponds; tall walls |

Until the owner's art exists, the 15 `Biome_SO` assets reuse Map1's trees, bushes and rocks, with a tinted
URP Lit ground. The system does not depend on new art.

## 4. Storms: enemy spawning on the paths

Enemies **march on the village along the paths, one direction at a time** (`VillageStorms`, run by the host):

1. The storms' order is shuffled. After `FirstStormDelay` (balance settings), the first path's storm gathers
   near its room (`PathLayout.StormSpawn`) and marches on the village in waves. A creature fights what it meets on
   the way and then marches on (`AIPeacefulState.MarchOn`), so a storm always reaches the village.
   A few creatures (`StormVanguard`, 3) start `StormVanguardDistance` (45 m) outside the village's edge instead, so the
   fight begins soon. Each storm's waves have `StormGrowthPerStorm` (1) more creatures than those of the storm before
   it, and `StormGrowthPerVillage` (1) more for every earlier village. On Master and Legend the first village's first
   storm has 2 fewer in each wave and 2 fewer starting close, its second 1 fewer (`StormEase`).
2. When every creature of that storm is defeated, a quiet countdown appears at the top of the screen
   ("Storm from the north-east in 23"), lasting `StormCountdown`. Then the next direction marches.
   With `StormPowerRestoreCountdown` seconds left (30), and when every player has pressed "All ready", all living players,
   minions and guards get `StormPowerRestore` (1 = 100 %) of their maximum power back and play the blue power effect.
3. With more players or a higher difficulty, several directions can march at once:
   `StormDirectionsPerExtraPlayer` and `StormDirectionsPerDifficulty` in the balance settings. Both default to 0.
4. When the last storm is cleared, the **village gate** unlocks and everyone is told.

The existing spawner does the spawning, with three changes:

1. **`SpawnLocationInfo.Configure(...)`** sets up a spawn point from code: creatures, element, element chance,
   physical type, waves, count, radius, strength and march target. Spawn points placed in the Inspector are
   unchanged.
2. **A spawn point knows when it is cleared.** `EnemySpawnHandler` records each wave on its spawn point, and
   the point removes creatures as they are defeated (`EventDeclarer.EnemyDefeated`).
3. **A path element plus purely physical creatures.** `ElementChance` now always decides whether a creature has
   an element. When it has one, the element is random if `RandomElement` is set, and otherwise it is the spawn
   point's `PreferedElement`. Before this change, `ElementChance` was ignored unless `RandomElement` was on. A
   path sets `ElementChance = 100 - Biome.PhysicalShare`. Creatures without an element keep the physical type
   and the default attack.

Storm sizes come from the balance settings (`StormWaves`, `StormCreaturesPerWave`, `StormSecondsPerWave`).
The difficulty picked at game start still adds creatures and levels, as before.

## 5. Generation and multiplayer

- **`WorldGenerator`** (`Scripts/World`) is a `NetworkBehaviour` in the scene. It replaces both old generators.
  - A **new seed is drawn for each game**, unless *Use Fixed Seed* is on. Online, the host shares it in a
    `NetworkVariable<int>`. The seed is in the name of the world's root object (`World (seed N)`).
  - **Every machine builds the static world itself from the seed**: ground, walls, props and handwritten notes.
    None of that is a `NetworkObject`, so nothing heavy crosses the network, and a player who joins later
    builds the same world. Layout and props use their own `System.Random(seed)`, never `UnityEngine.Random`,
    so the same seed gives the same world on every machine.
  - **The host alone** then builds the NavMesh at runtime (`NavMeshSurface.BuildNavMesh`, from physics
    colliders) and spawns the shared network prefabs: each room's door and chest, and the village gate. Each is
    configured before it is spawned. Finally it starts the storms.
- **`WorldLayout`** is a plain C# class with no Unity objects. It shuffles and splits the elements, picks the
  directions, and lays out the paths (a Catmull-Rom curve through seeded control points), the rooms, the door
  positions, the storm points and the gate.
- **`Biome_SO`**: one asset per element (`Assets/ScriptableObject/Biomes`) holding colours, props, creatures,
  the physical share and type, and the room's lore text.
- **Doors** (`DoorHandler`):
  - A locked door opens for a player whose affinity in its element is at least `ElementalDoorAffinity` in the
    balance settings (50 by default). This replaces the per-door `difficulty * 10`.
  - A locked door without an element stays shut until it is unlocked, by its quest or by the host. Before
    this change, such a door opened for anyone.
  - Whether a door is locked, and its element, are shared from the host, so doors made at runtime are locked
    alike on every machine.
  - The prompt says what the door needs.
  - Opening now swings the door a quarter turn from the way it was placed. Before, it was set to a fixed world
    rotation, which was wrong for doors placed at any other rotation.
- **`LootChest`** (on the `RoomChest` prefab: the `LootChest.fbx` model, whose own Open animation
  `LootChestAnimator` plays) opens once, for everyone:
  - The host drops `RoomLootDrops` rolls of ether, organs and cores of the room's element through
    `LootSpawnHandler.DropLoot`. Defeat loot now goes through the same method.
  - Every player present gets their own random rewards: `RoomUpgrades` bench upgrades and `RoomAbilityMods`
    ability mods on their own abilities.
- **`LoreNote`** (it replaced the lore tablets): handwritten notes lying in the villages, the elemental rooms and the
  boss arenas, read in the dialogue box. Every machine places its own from the seed. The owner writes their text:
  `Notes` (rooms) and `VillageNotes` (the village the element's path leaves from) on each `Biome_SO`, and `Notes` and `ArenaNotes` per village in `Resources/Lore`.
- **What notes teach** (`PartyLessons` on the AlchemySystems prefab, `NoteLesson`). All numbers are in the balance
  settings, under *Notes*.
  - Every note rolls for itself: a chance to teach the whole party a kind of ability (`noteAbilityChances`), a chance to
    give it an improvement (`noteImprovementChances`), each 20% and set per sort of place (room, boss arena, village, element's village note).
    The rest are only lore. A note that teaches says what in purple after its text. More written notes mean more chances.
    The first village's first note always teaches a kind of ability (`firstNoteTeachesAbility`).
  - Every element's note (in its room or its village) also gives each player `elementNoteKnowledge` (20) knowledge of the
    element, once per game, late joiners included (`AlchemyInventory.ReceiveElementNotes`).
  - **Kinds of ability.** A new character knows only First-Aid, and the party can craft no kind of ability, Melee
    included (`AbilityCategory`, 10 kinds, one for each ability class). A note teaches a kind nobody can craft yet; the
    chance of each is 1 / (average `AbilityStrength` of the kind) ^ `strongCategoryRarity`. The bench offers only what
    the party can craft and names the rest; `AlchemyHandler.ConcoctAbility` refuses them.
  - **Improvements** (`PartyImprovement`): ether, organ and core efficiency, knowledge gain, damage, healing and skill
    points. They add up each time they are taught. A
    note that would teach a kind of ability gives one instead once every kind is known. `improvementAmounts` and `improvementWeights` set what each gives and how likely it is.
    Whatever an improvement changes asks `PartyLessons.Multiplier`. Damage and healing count for the whole players' side
    (players, minions, guards), as ability mods do. Skill points go to each player once, also to those who join later.
  - **Once per game.** A lesson belongs to its note (`NotePlace`: the Heat room's first, village 2's second...), not to the world. Each
    teaches once per save, though a loaded game has a new world; read again, it says the same. The rolls come from the
    game's own saved seed (`GameSession.NoteSeed`), so loading does not roll them again.
  - The host decides and tells every machine; players who join later get everything. It is saved with the session
    (`SessionSaveData.lessons`). Older saves start with nothing learned; their players keep the abilities they know.
  - The pause menu's Inventory has a page of what was learned: the kinds of ability, and each improvement's total.
  - Tested online by `MultiplayerSmokeTest -mpNotes`: the host reads one note and a client another; a late client gets both.
- **Alchemy tools** (`PartyLessons`, `AlchemyLab`). Tools are not found lying about: the party has the idea for one, and makes it.
  - A *research note* lies in every elemental room and boss arena, beside the other notes, and one more in a village or
    along a path, picked by the world's seed (`WorldGenerator.PlaceStrayResearch`): 20 notes for the 20 tools.
  - The note does not name a tool. It discusses something that gives the player the idea (`Resources/Lore`, *Tool
    Messages*: `Inspiration`), which the game adds in blue. Whichever note is read next inspires the simplest tool
    nobody has thought of (`AlchemyToolOrder.SimplestFirst`).
  - While there are ideas nobody has used, the bench's main menu has *Create new tools* (`ToolCreateScreen`). It is free.
    One player makes a tool for everyone: each gives the whole party `toolBonusPerTool` (`AlchemyHandler.ToolBonus`).
  - Every village's bench stands in a lab (`AlchemyLab` prefab) with a place for each tool on its tables. A tool shows
    once it is made, with the beakers beside it (its children in the model), and can be examined. The lab is modelled in `AlchemyLab.blend` and exported whole to `AlchemyLab.fbx`;
    *SummonSupport > Alchemy > Set Up Lab From Model* makes the prefab.
  - Ideas and tools are saved with the session (`lessons`, `toolsMade`). In older saves the host's own tools become the party's.
  - Tested by `MultiplayerSmokeTest -mpTools`.

## 5a. Tuning the generation

Everything below is set on the `WorldGenerator` object in `generatedMap1`, with a tooltip on each field. All of it
is deterministic from the seed: the same seed and the same settings give the same world on every machine.
`OnValidate` corrects combinations that would break the layout (maximum below minimum, a door wider than the
narrowest path or the room, cells too coarse for the door) and warns when the village sizes do not add up to 15.

| Group | Field | What it does |
|---|---|---|
| Seed | Use Fixed Seed, Fixed Seed | A new world each game, or always the world of one seed. |
| Shape / Villages | Village Radius | Size of the village clearing. |
| | Elements Per Village | How the 15 elements are dealt into villages (default 4, 4, 4, 3; each 1 to 6, adding up to 15). |
| | Shuffle Village Order | Whether the village sizes are shuffled by the seed. |
| | Gate Placement | Random Free Direction, or Widest Gap (the free direction farthest from the paths and the way in). |
| | Gate Alcove Depth | How far the gate's alcove reaches out of the village. |
| Shape / Paths | Path Start Inset | Where paths start, as a share of the village radius. |
| | Path Length Min/Max, Path Width Min/Max | Ranges each path's length and width are drawn from. |
| | Path Wander, Path Wander Growth | How far paths swing sideways at the far end, and how fast the swing grows from the village. |
| | Path Control Points | How many points the curve passes through (more bends). |
| | Path Curve Tension | 0: straight lines between the points; 0.5: Catmull-Rom; higher: wider swings. |
| | Path Sample Spacing | Distance between the points the curve is drawn with. |
| Shape / Rooms | Door Width, Door Gap, Room Size | The door (and gate) width, the passage before the room, the room's side. |
| Shape / Storms | Storm Spawn Along Path, Storm Spawn Spread | Where along the path a storm gathers, and how widely it spreads there. |
| Grid and walls | Cell Size, Wall Height | Ground cell size (finer follows curves closer) and average wall height. |
| | Wall Height Variation, Wall Variation Scale | How far walls rise and dip along their length, and how quickly. |
| | Outside Margin, Outside Tile Size | Ground beyond the outermost props, and the longest level quad. |
| Look | Materials, village and outside colours | As before. |
| | Ground / Wall Tint Strength | How strongly regions take their colour (0: the material's own colour). |
| Props | Prop Density Multiplier | Multiplies every biome's prop densities (along the walls and on the mountains). |
| | Prop Scale Min/Max | Random scale of each prop. |
| | Prop Clearance, Prop Spread | Gap between a path's wall and the nearest prop, and the depth of the band of props. |

A prop's size comes from its prefab's meshes (measured once per prefab), so a prop that would reach into a path is
skipped before it is ever placed.

**Props outside the walls.** Everything beyond the walls is the outside; a biome's props (`Biome_SO.Props`) stand
there in two places, each with its own density on the biome, both multiplied by the generator's *Prop Density
Multiplier*:

| Where | Biome setting | Default |
|---|---|---|
| A band along both sides of the path, just outside its walls (*Prop Clearance*, *Prop Spread*) | `PropDensity`: props per metre of path edge, each side | 0.15 |
| Over the mountain around the room (biomes with an `Elevation`) | `MountainPropDensity`: props per 100 m² of mountain | 0.75 |

`MountainPropDensity` replaced a constant in `WorldGenerator` (the mountain took 5 % of `PropDensity` per m²); its
default gives the same number of props as before. Props that would stand in a region (path, room, village) are
skipped, so the count actually built is a little lower. The smoke test's `PROPS` line counts what was built, per
holder (`<Element> props`, `<Element> mountain props`).

**Preview in the editor.** The generator's context menu (the ⋮ of the component) has *Regenerate preview*, which
builds the ground, walls, mountains, pools, props and room furniture in edit mode with the current settings (the fixed seed if one is
set, otherwise a new one, logged), and *Clear preview*. The preview is flagged `DontSave`, so it is never written
into the scene, and it is cleared before play mode starts. Doors, chests, storms and the NavMesh are not previewed:
they exist only in play.

## 6. What is reused, replaced and removed

- **Reused**:
  - `EnemySpawnHandler` and `SpawnLocationInfo`, with the changes in section 4.
  - `DoorHandler`.
  - `LootSpawnHandler`'s drop rules, the bench upgrades (`PlayerProgression.GainLevelRewards`), ability mods
    (`AbilityModHandler`) and tools (`PartyLessons`).
  - Map1's managers and props, `PlayerSpawnPoint`, the 3D door and the reward chest.
- **Removed**: `Scripts/Other/MapGenerator.cs` (with its unused `MapType` enum), `Scripts/Testing/MapGeneration.cs`,
  and the dead `MapGenerator` object in `FirstLevel3D.unity`.
- **Players online**: `NetworkPlayerSpawner` spawns players into whichever level the host loads through Netcode
  (every such load is a gameplay level), so its own `gameplaySceneName` is gone; restarting reloads the active
  level. The level the menu starts is `MultiplayerMenuController.gameplaySceneName` (generatedMap1, as in single player: Map1 has no
  handwritten notes, so a party there could never learn to craft an ability).
- **Testing online**: `MultiplayerSmokeTest` takes `-mpScene generatedMap1`; in a generated world it logs the seed
  and layout on each machine, the doors, chests, enemies and the storm countdown every 2 seconds.
- **Scenes**: `Scenes/Levels/FirstLevel3D/generatedMap1/generatedMap1.unity` is a copy of Map1, the scene for
  testing and further work. Its hand-placed ground, walls, plants, rocks, test enemies and test quests are
  removed, and the generator builds the world around the start cabin. Map1 itself is untouched.

## 7. Order of work

Done on this branch, one commit each:

1. Spawn points configurable from code, aware of when they are cleared, and the element-or-physical roll.
2. Elemental rooms: the door lock from the balance settings and shared over the network, `LootChest`,
   `LoreTablet`, and the split loot drops.
3. Storms: `VillageStorms` and the countdown on the HUD.
4. `WorldLayout`, `Biome_SO` and `WorldGenerator`, building village 1 and its paths and rooms; the old
   generators removed.
5. `generatedMap1`, the biome assets and the placeholder prefabs, then play-testing.

Next, in an order the owner picks:

6. Villagers: *done*, with their cottages, see `Design_VillageInhabitants.md` section 2.
7. Guards: *done*, see `Design_VillageInhabitants.md`.
8. The boss arena behind the village gate, the village bosses, and the road to the next village. *Done: every
   village's gate leads into its boss arena, whose own gate opens onto the road on once its boss is defeated, see
   `Design_VillageInhabitants.md` section 3.*
9. Villages 2 to 4, with their element groups. *Done: the party travels between them (section 9), with guards,
   cottages and villagers in every village.*
10. The final alchemist's fight and his lootable workshop.
11. Saving the seed and progress in the save slot.
12. Terrain art and tunnels, once the owner's concepts exist; uneven ground.

## 8. Owner decisions (answered)

1. Villages of 4, 4, 4 and 3 elements; the village of 3 can come at any stage.
2. The order of the elements is random per seed.
3. Every room door opens by the element of its path, at about 50 affinity, editable in the balance settings.
4. The way to the boss and the next village opens once the last enemy is defeated.
5. Enemies march from one direction at a time, with a quiet countdown after each direction is cleared. A
   balance option lets them come from several directions with more players or a higher difficulty.
6. A new world for each new game; limit it if that proves too costly.
7. The owner writes the lore. Rooms hold lore, random normal loot, random upgrades, ability mods and tools.
8. A copy of Map1 named generatedMap1 is the scene for testing and further work.
9. The terrains and creature pools in section 3 are right. The owner will make the props and terrain concepts;
   cheap placeholders are fine meanwhile. Some terrains will be tunnels, others open-air. Besides props,
   colouring and texturing will make areas elemental.

## 9. Travelling between villages

Branch: `claude/village-travel` (from `Crew/12-26/StartClaudeWeek2`).

Goal: once a village's storms are cleared and the party goes through its gate, every machine shows a loading screen
while the next village is made ready, then the party arrives there. The party can go back to earlier villages, and
finds them as it left them: storms cleared, doors and gates open, chests opened.

### 9.1 Options weighed

**A. A scene per village, loaded through `NetworkSceneManager`.**

- *Single* mode unloads the old scene and despawns every `NetworkObject` with `DestroyWithScene` set, so the doors,
  gate and chests of the village left behind are gone. Coming back would need their state recorded by the host and
  restored by hand, and the whole level (managers, sky, UI, `EnemySpawnHandler`) would load again each trip. Player
  objects survive (they are spawned with `destroyWithScene: false`).
- *Additive* mode keeps a core scene with the managers and loads villages beside it. Netcode then synchronises the
  loaded scenes with late joiners, and its scene events (`OnLoad`, `OnLoadEventCompleted`) are the usual hook for a
  loading screen. But our villages are not authored scenes: they are generated from the seed. Every village would
  be the same empty scene file loaded several times, which Netcode handles only with care (scene handles, duplicate
  scenes), and keeping a village's state still means keeping its scene loaded.
- Either way, loading the scene file is the cheap part. The cost is generating the village (ground, walls, props,
  NavMesh), which happens after the scene loads and gains nothing from scene loading.

**B. One scene; each village is generated at its own place in the world, and the party is moved there (chosen).**

- `WorldLayout` already intends this: village *k + 1* lies beyond village *k*'s gate.
- **State for free.** The doors, gates and chests of every village are network objects that simply stay spawned.
  Their `NetworkVariable`s keep their state while the party is away, and Netcode sends them to late joiners. Nothing
  has to be saved and restored.
- **Late joiners**: the host shares the seed and the village the party is in. A joining client builds that village
  only, and the host spawns its player there.
- **Loading screen**: no scene event is involved. The host changes a shared value (the party's village); every
  machine sees the change, shows the screen, builds what it is missing, moves its own player, and hides the screen
  when it is done. The host also builds the NavMesh and moves the minions.
- **Cost**: villages already visited can be kept in memory, hidden. See 9.4.

Netcode references: `NetworkSceneManager` (Single and Additive, `DestroyWithScene`, client synchronisation mode),
`NetworkTransform.Teleport` (moves an object without interpolating; only its authority may call it, which is the
owner for players and the host for creatures). Navigation references: `NavMeshSurface.UpdateNavMesh` (builds
asynchronously, returning an `AsyncOperation`), `AddData` / `RemoveData` (a surface adds its NavMesh when enabled and
removes it when disabled).

### 9.2 Design

- **Layout.** `WorldLayout` lays out all villages at once (it is only arithmetic). Village *k + 1* sits
  `VillageSpacing` metres beyond village *k* in the direction of *k*'s gate, and is entered from the opposite
  direction, which none of its paths uses. Each later village has a second gate there, **the way back**. The spacing
  is checked against the farthest a village's paths, rooms and props can reach, and towards the next village
  against its boss arena, so villages never overlap. Behind the gate lies the village's boss arena (section 7,
  item 8): the party travels from the arena's own gate, which opens once its boss is defeated. The arena lies
  `ArenaHeight` above or below the village (the seed picks), up or down a ramp passage. It is never made smaller:
  where a path or room comes near, the passage grows longer (up to `ArenaPassageMax`) and carries the arena past it.
- **Gateways.** Behind each gate, in its alcove, is a gateway. When the gate is open and **every living player
  stands in the gateway**, the host sends the party through. A player standing there is told that the party must
  gather. Onward, the gateway is behind the boss arena's gate; the village's own gate only leads into the arena.
  The last village's arena has no gate out (the final alchemist, item 10).
- **Gates during storms.** A village's gate into the arena and its way back are both locked while its storms run,
  and unlock together when the last storm is cleared. So the party never leaves a storm half fought. The arena's
  gate unlocks when its boss is defeated.
- **Travel, on every machine.** `WorldGenerator` holds the party's village as a `NetworkVariable<int>` (offline, a
  field). When it changes:
  1. The loading screen shows (in `GamePlayUI.uxml`) with the destination and a progress bar, and the player's
     controls are off (`EventDeclarer.UsingUI`).
  2. If the destination is not built on this machine, it is built from the seed, step by step across frames (terrain,
     ground, pools, props per path, furniture) so the screen keeps drawing and the bar moves.
  3. The village left is hidden (its root deactivated, which also removes its NavMesh), the destination shown.
  4. The host, on the first visit: builds the destination's NavMesh asynchronously (its own `NavMeshSurface` on the
     village's root, with the settings of the generator's surface), spawns its doors, chests and gates, and starts
     its storms. On every visit: it moves the minions to the party (`NavMeshAgent.Warp`, `NetworkTransform.Teleport`).
  5. The host then marks the village ready (a second `NetworkVariable<int>`). A client that finished building first
     waits behind its loading screen for that, so nobody sees the village before its doors and minions are there.
  6. Each machine moves its own player to the arrival point: inside the village, by the way back when going on, by
     the gate onward when coming back. Players stand a little apart. The camera is told the player warped.
  7. The screen hides and the controls come back.
- **Determinism.** Each village is built from its own seed derived from the world's seed (village 0 keeps the world
  seed), so rebuilding a village gives exactly the same world.
- **Late joiners.** They build the party's village on joining and are spawned at its arrival point.
- **Saves.** Saving the world (seed and village progress) is still item 11. Until then a loaded character is placed at
  the spawn point of a generated world rather than at its saved position, which belonged to another world.

### 9.3 Owner decisions (asked 14 December 2026)

1. Keep visited villages in memory, unless that is too costly on weaker machines (9.4).
2. The party travels when every living player stands at the gate.
3. The way back is shut while the village's storms run.
4. The loading screen is a simple full screen with the destination and a progress bar.

### 9.4 Memory and loading time

A village's generated meshes, colliders, props and NavMesh are kept while hidden, up to `Villages Kept Built` (on the
generator; 3 by default, so all four villages stay built) villages besides the one the party is in. A village beyond
that is destroyed when left, and rebuilt from its seed behind the loading screen on return; its shared objects (doors,
gates, chests) are never destroyed, so its state is kept either way. A hidden village costs nothing to draw or
simulate: its root is inactive.

Measured in player builds (three game instances on one PC, so the times are pessimistic):

| | Village 1 (3 paths) | Village 2 (4 paths) |
|---|---|---|
| Ground meshes / vertices | 23 / 88 000 | 40 / 168 000 |
| Objects (ground, props, furniture) | 381 | 524 |
| Built on arrival (spread over frames) | 0.4 to 0.8 s | 2.3 s (host, NavMesh included) to 4.4 s |
| Managed and native memory after building it | about 170 MB in all | about +5 to 10 MB |

So keeping every village built costs a few tens of megabytes at most, well within weaker machines; the setting stays
for the day villages carry much heavier art.

### 9.5 What was built and tested

- `WorldLayout` lays out all four villages; later ones get `EntryDirection` and `EntryPosition` (the way back), and
  `WorldShape.VillageSpacing` (1500 m, never less than twice a village's reach) sets how far apart they are.
  `WorldTerrain` draws an alcove for each gate.
- `WorldGenerator` builds villages by index, each on its own root and from its own seed, as a coroutine (run to the
  end at once at game start). It holds the party's village (`NetworkVariable<int>`), checks on the host whether the
  party has gathered in a gateway, and runs the trip on every machine. Each village gets its own `NavMeshSurface`
  with the settings of the generator's surface, which no longer builds anything itself.
- `VillageStorms.Begin` takes the gates to unlock (both of a later village). `EndStorms` ends the storms at once, for
  testing; it uses `EnemySpawnHandler.StopSpawning` and `SpawnLocationInfo.RemoveCreatures`.
- `PlayerMovement.Teleport` moves the player at once, through `NetworkTransform.Teleport` online, and tells the
  camera. It replaces `SaveHandler`'s private `MovePlayer`. A loaded character is no longer moved to its saved
  position in a generated world (see 9.2, Saves).
- The load screen (`LoadScreen`), which every level load also uses; its tips and pictures are in `LoadScreenHints.asset`.
- `NetworkPlayerSpawner` spawns a player who joins past the first village where the party is (`TryGetJoinPose`).
- `MultiplayerSmokeTest` has `-mpTravel` and `-mpTravelHold`: the host (or offline game) ends the storms, opens the
  gate, every machine steps into the gateway, the party travels to village 2, waits, and comes back through the way
  back; each machine logs where it arrived, which villages it has built, the memory, how many minions came along, and
  the first village's chests and doors before leaving and after returning.

Tests (build `Builds/Multiplayer_TestBuilds/2026-12-14_19-43_villageTravel`, repeated on three earlier builds):

- **Offline**: village 1 → village 2 → village 1. Village 1 was as left (4 chests, 1 opened; 6 doors, 2 open, 4
  locked). The minion came along both ways. No errors.
- **Online, host and two clients**, the second joining while the party was in village 2:
  - All three logged the same seed and arrived side by side at the same place in village 2 (about 1450 m away, here
    to the south-west), the late joiner there directly, having built only village 2.
  - Each client arrived with village 2's doors, chests and minions already there (it waits for the host's "ready").
  - Back in village 1, all three report it exactly as left, including the late joiner, which built village 1 for the
    first time on the way back.
  - The minions (the clients' included) arrived with the party each time.
  - The only warnings are the clients' old "Failed to create agent because there is no valid NavMesh" when a creature
    spawns (clients have no NavMesh; the agent is turned off right after).

Not covered by the automated test: destroying and rebuilding a village beyond `Villages Kept Built` (set it to 0 to
try), and walking through the gates by hand (the test places players in the gateway).

