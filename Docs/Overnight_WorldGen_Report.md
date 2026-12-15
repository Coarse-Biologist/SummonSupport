# Overnight report: world generation parameters and online test

Run of 14 December 2026, branch `claude/map-generation-bb56bb`.

## What changed

1. **Tunable generation** (`WorldLayout.cs`, `WorldGenerator.cs`). Every value worth tweaking is now a tooltipped
   field on the `WorldGenerator` in `generatedMap1`. The hard-coded constants it replaces are gone: the 4-4-4-3 split,
   the path start at 0.8 of the radius, the gate alcove sizes, the 10 m margin, the 100 m tile, the props' 1 + 0..4 m
   band and the storm spread of 0.3 of the path width. The table of fields is in
   `Design_WorldGeneration.md`, section 5a.
   - Existing serialized names are unchanged, so the scene's values carry over. New fields default to the old
     behaviour, except that props now stand slightly further out (see below).
   - `OnValidate` corrects maxima below minima, a door wider than the narrowest path or the room, and cells too
     coarse for the door. It warns if the village sizes don't add up to 15.
   - The path curve is now a cardinal spline with a tension setting. A tension of 0.5 gives exactly the old
     Catmull-Rom curve.
   - **Props are measured from their prefab's meshes**, once per prefab, instead of being instantiated, measured and
     destroyed when rejected. The measure covers every turn of the prop, so props stand slightly further from the
     walls than before.
   - **Editor preview**: the component's ⋮ menu has *Regenerate preview* and *Clear preview*. The preview builds the
     static world (ground, walls, props, tablets, sealed doors), is flagged `DontSave`, and is cleared before play.
2. **Players online in any level** (`NetworkPlayerSpawner.cs`). The spawner only spawned players into a scene named
   "Map1", so generatedMap1 had no players online. Every scene a session loads through Netcode is a gameplay level,
   so the spawner's own `gameplaySceneName` was removed, and restarting reloads the active level. The menu's
   `MultiplayerMenuController.gameplaySceneName` still names **Map1**: the main gameplay scene was not changed.
3. **Smoke test** (`MultiplayerSmokeTest.cs`) changes:
   - It takes `-mpScene <scene>` and an `offline` role.
   - `-mpHold` now also applies to the client.
   - In a generated world it logs every 2 s, on each machine: the seed and layout, the doors, chests and enemies,
     and the storm countdown shown on the HUD.
   - In a generated world the host unlocks the doors instead of firing the old manual spawn; the client opens the
     door and the chest nearest to it.
   - `LootChest.Opened` was added for this report, the same way `DoorHandler.Open` is exposed.

Commits: `a33daf7` (parameters and preview), `eff72b2` (spawner and smoke test), and this report.

## Tests

- **Compile**: no new warnings. The only warnings are the two old ones in `AudioHandler` (CS0414).
- **Edit-mode preview** (batch-mode Unity on the worktree, with a temporary editor script since deleted):
  - Seed 12345 built the same world twice: 4 paths, 174 props.
  - Changed settings visibly changed it. With village sizes 6, 5, 4 unshuffled, paths 20 to 24 m wide, tension 0,
    Widest Gap gate, 3× prop density and scale 1.5 to 2, it built 6 paths about 22 m wide, 671 props at about 1.76×
    scale, and a larger outside ground.
  - Not one preview object was saveable. *Clear preview* left nothing behind, and the scene was not marked dirty.
- **Offline play** (player build, `-mpRole offline -mpScene generatedMap1`):
  - The world generated: seed 1250079129, 4 paths, 6 doors, 4 chests.
  - The storm countdown showed; the storm then spawned its waves, and creature AI ran.
  - No exceptions.
- **Online, host plus client** (the same build, two processes on 127.0.0.1):
  - **Same world**: both logged seed 266138929 and identical paths (elements, directions, widths, end points) and
    gate direction.
  - **Doors and chests** are spawned network objects on both: 6 doors (4 rooms, the gate, the cabin's own door)
    and 4 chests. The host's unlocking showed on the client.
  - The client opened a door and a chest, and both machines report them open.
  - **Storms**: "Storm from the north-east in N" counted down on both HUDs in step, and its creatures spawned on
    the host and appeared on the client (4, then 6). AI runs only on the host.
  - Players, the client's minion, its ability mod and the shared pause all reached both machines.
  - Builds: `Builds/Multiplayer_TestBuilds/2026-12-14_10-21_generatedMap1` (online run) and
    `2026-12-14_10-27_generatedMap1` (adds the offline role).

How to repeat (in one PowerShell, from the build folder):

```powershell
.\SummonSupport.exe -screen-fullscreen 0 -mpRole host -mpScene generatedMap1 -mpHold 150 -mpLog mp.log
```

```powershell
.\SummonSupport.exe -screen-fullscreen 0 -mpRole client -mpDelay 8 -mpHold 120 -mpLog mp.log
```

## Open problems and notes

- **The editor could not be driven tonight.** When the run started, Unity had just relaunched and was showing
  **"Recovering Scene Backups"**, so it had crashed or been closed earlier. A scheduled run can't be granted
  control of the screen, and Unity's MCP bridge refused connections all night, so everything was tested with a
  separate batch-mode Unity on the worktree and with player builds.
  - Near the end of the run the dialog closed (not by me). The editor's title then showed generatedMap1 with no
    unsaved changes.
  - The recovery left **`Assets/_Recovery/0 (2).unity` and `Assets/_Recovery/1.unity`** in the main checkout,
    uncommitted. They are your recovered scenes: I left them alone. Look at them, then keep or delete them.
  - I could not confirm play mode through the bridge. The editor had just started and nothing of mine entered
    play mode in it.
  - The main checkout is detached at the branch tip, and your `AGENTS.md` and font changes are untouched.
- The client's door test opened the start cabin's door, the one nearest the player, not a room door. Room doors are
  the same `DoorHandler`, were spawned on both machines and were unlocked from the host, but no player walked into
  a room online.
- The worktree project now has its own `Library` (about 3 GB, copied from the main project, git-ignored), so that
  batch-mode Unity can run on it. Delete it if space matters.
- Only the first village is built, so *Elements Per Village* currently only decides how many paths village 1 gets.

## Shutdown

- The Windows scheduled task "Claude wake 0112" no longer existed when this run tried to delete it, so nothing
  was removed.
- A shutdown was scheduled at the end of the run, then cancelled at 10:32 (`shutdown /a`). Another session passed
  on that you were using the PC and did not want it shut down.
