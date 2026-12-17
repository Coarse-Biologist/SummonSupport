# Project Instructions

## Project
- Unity 6, URP.
- Multiplayer looter / crafter / horde-rush / survival roguelike.
- Craft minions
- Fight with friends against mob storms
- Support allies and summons
- Loot and craft stronger minions and abilities
- Mod and upgrade minions and abilities and player stats
- C#.
- Project path: C:\Users\crew3\Desktop\Crew\SummonSupportRepo\SummonSupport\SummonSupport
- Tools: GitHub Desktop, Unity, Blender.

## Coding Rules
- Do not code ugly temporary band-aid fixes.
- Solve root causes, not symptoms
- Follow existing project architecture and naming conventions.
- Prefer modifying existing scripts over creating duplicate systems.
- Avoid unnecessary abstractions and dependencies.
- Don't modify unrelated files.
- Inspect relevant scripts before implementing changes.
- Explain significant architectural changes before making them.

## Architecture Preferences
- Large changes are welcome when they improve the logic, cleanliness or efficiency of the codebase.
- Prefer simplifying rearrangements and moving functions/behaviour to where they belong over adding new code.
- Functions live where they logically belong. No classes or functions that only delegate to another place.
- When a change or addition leaves a previous system partially or entirely unused, tell the user which system it is.
- Remove old unused or partially unused systems entirely rather than leaving them in place.

## Creating builds
- builds will be added to the "C:\Users\crew3\Desktop\Crew\SummonSupportRepo\SummonSupport\SummonSupport\Builds\Multiplayer_TestBuilds" folder and be given names with date and time of creation

## Version Control
- Treat the branch `Crew/12-26/StartClaudeWeek2` as "Main": create branches from it, and pull and commit to it.
- "Push to week2", "pull from week2" and "commit to week2" all refer to `Crew/12-26/StartClaudeWeek2`.
- When a task in a worktree session is finished, ask whether to commit it (and fast-forward week2 to it) or leave it uncommitted. Sessions are archived after 1 day of inactivity, which removes their worktree: work that is neither committed nor merged into week2 by then can be lost.

## Unity
- Use Unity 6-compatible APIs.
- Preserve serialization compatibility.
- Avoid deprecated Unity APIs.
- Consider performance and garbage allocation.

-#Overview of goal desired gameplay

- The starting area will have a village with lots of inhabitants and little cottages (including the players and some guards.) the guards defend the villages and can help the player but do not listen to commands or follow the player unless the village is safe (they proceed when the village is safe). From the village there will be four paths, from 8 possible directions (N, W, E, S, NW, NE, SW, SE). Each path will have a different terrain type and will spawn creatures of an element matching that terrain + some that are purely physical. the paths will all lead To a barred/locked door. Inside the room which can only be opened with sufficient affinity of the matching element, there will be some loot and quest progress info - additionally there will be an unopenable door (which for plot would lead to the end-boss work station). After the fourth path has been cleared and opened, the room will lead to a boss fight and more quest info and a new village. In village two where there will similarly be guards and villagers, from another set of directions will come another (different) four elements of paths and creatures. This will repeat until all 15 elements will have had a path and loot/ quest info room.

-Villagers (which enemies can target and kill) will have more quest info which will mostly be for story telling.

-When all elemental paths have been cleared, there will be a boss-encounter. He will be an alchemist/crafter like the player but will be evil and producing the monsters which have been attacking everyone. Defeating him, he will retreat and his crafting station will be full of lootable benefits.