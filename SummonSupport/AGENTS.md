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

## Unity
- Use Unity 6-compatible APIs.
- Preserve serialization compatibility.
- Avoid deprecated Unity APIs.
- Consider performance and garbage allocation.