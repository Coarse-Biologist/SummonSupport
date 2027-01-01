using System.Collections.Generic;
using UnityEngine;
using System;
using Quest;

/// <summary>
/// One save slot: a whole session, so it can hold every player who took part.
/// Written by the host (or the single player) to Saves/SummonSupport_Slot{n}.json.
/// </summary>
[Serializable]
public class SessionSaveData
{
    public const int CurrentVersion = 2;

    public int version = CurrentVersion;
    public string saveTime = "";
    public string sceneName = "";
    public Difficulty difficulty = Difficulty.Novice;
    public List<PlayerSaveRecord> players = new();
    // Quests are shared by everyone in the session (see QuestHandler). Older saves without it start with no progress.
    public QuestProgressData quests = new();
    // What notes taught the party, and from where (see PartyLessons). Older saves without it start with nothing learned.
    public List<NoteLesson> lessons = new();
    /// <summary>The alchemy tools the party has made (see PartyLessons).</summary>
    public List<AlchemyTool> toolsMade = new();
    /// <summary>Decides what this game's notes teach (GameSession.NoteSeed). 0 in older saves: a new one is drawn.</summary>
    public int noteSeed;

    public PlayerSaveRecord HostRecord => players.Find(p => p.isHost);
}

/// <summary>One player's character in a session save. The host's character is the one marked isHost.</summary>
[Serializable]
public class PlayerSaveRecord
{
    public string playerId = "";
    public string playerName = "";
    public bool isHost;
    public string saveTime = "";
    public SaveData data = new();
}

/// <summary>
/// One player's character: built on that player's own machine, which owns its level, abilities,
/// alchemy inventory and minions (see SaveHandler.BuildCharacter).
/// </summary>
[Serializable]
public class SaveData
{
    public PlayerData player = new();
    public List<MinionData> minions = new();
    public AlchemyData alchemy = new();
    public FormulaSaveData formulas = new();
}

[Serializable]
public class LivingBeingData
{
    public string Name;
    public int maxHP;
    public int currentHP;
    public int hpRegen;
    public int powerRegen;

    public int maxPower;
    public int currentPower;
    public List<SS_Structs.ElementAffinity> Affinity = new();
    /// <summary>Base physical resistances. Empty in saves made before they were saved: then the prefab's values stay.</summary>
    public List<PhysicalResistanceData> Physical = new();
    public Vector3 location;
    public Quaternion rotation;
}

[Serializable]
public class PlayerLevelData
{
    public int currentXp;
    public int maxXp;
    public int level;
    public int skillPoints;
    public int skillPointLessonsReceived;
    /// <summary>The element chosen for the character. None in saves made before it was saved.</summary>
    public Element ownElement;
    /// <summary>How many minions the player may control. -1 in saves made before it was saved: then the prefab's value stays.</summary>
    public int controllableMinions = -1;
}

[Serializable]
public struct PhysicalResistanceData
{
    public PhysicalType physicalType;
    public float value;
}

/// <summary>Abilities and status effects are stored by id (GameCatalog), which stays valid between runs.</summary>
[Serializable]
public class AbilityData
{
    public List<SavedAbilitySlot> SlottedAbilities = new();
    public List<int> knownAbilities = new();
}

[Serializable]
public struct SavedAbilitySlot
{
    public int slot;
    public int ability;
}

/// <summary>A minion is saved as the same profile its crafter sends to the host online, plus where it was.</summary>
[Serializable]
public class MinionData
{
    public MinionProfileData profile;
    public Vector3 location;
    public Quaternion rotation;
}

[Serializable]
public class PlayerData
{
    public PlayerLevelData levelData = new();
    public LivingBeingData statData = new();
    public AbilityData abilityData = new();
}

/// <summary>
/// The session's quest progress. Quests are stored by asset name, which stays the same between runs and machines.
/// It is also what the host sends a player who joins (see NetworkPlayer.Quests.cs).
/// </summary>
[Serializable]
public class QuestProgressData
{
    public List<string> activeQuests = new();
    public List<string> completedQuests = new();
    public List<BoolAccomplishments> completedBoolQuests = new();
    public List<QuestCount> counts = new();
    /// <summary>The counts when each active quest started; a quest's progress is the count since then. Empty in older saves (progress then counts from 0).</summary>
    public List<QuestBaseline> baselines = new();
}

[Serializable]
public struct QuestBaseline
{
    public string quest;
    public RepeatableAccomplishments accomplishment;
    public int count;
}

[Serializable]
public struct QuestCount
{
    public RepeatableAccomplishments accomplishment;
    public int count;
}

[Serializable]
public class AlchemyData
{
    public List<SS_Structs.CraftingPotentialDict> PlayerCraftingPotential = new();
    public List<SS_Structs.ElementKnowledge> ElementalKnowledge = new();
    // How many of the party's notes of each element this player has had the knowledge of. Older saves without it: none yet.
    public List<SS_Structs.ElementKnowledge> ElementNotesReceived = new();
    /// <summary>Only in older saves, whose players each knew their own tools: the host's become the party's (SaveHandler.ReadSlot).</summary>
    public List<AlchemyTool> KnownTools = new();
}
