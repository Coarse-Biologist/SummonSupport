using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using Quest;
using SummonSupportEvents;
using Unity.Netcode;

/// <summary>
/// The quests of the game, shared by everyone in it. The host (or the single player) decides them:
/// - progress made on a client (collecting, crafting) is sent to the host, which counts it (IncrementIntQuest);
/// - the host tells every client when a quest starts or completes and how far each count has got;
/// - each machine gives its own player a completed quest's rewards;
/// - a joining player is sent the whole state, and the state is saved with the session (QuestProgressData).
/// </summary>
public class QuestHandler : NetworkBehaviour
{
    [field: SerializeField] public Quest_SO sceneStartingQuest;
    [field: SerializeField] public List<Questline_Pair> Questline_Chain;

    [field: SerializeField] public List<Quest_LocationGoal> QuestGoalLocDict;

    public static QuestHandler Instance;
    public static List<Quest_SO> CompletedQuests = new List<Quest_SO>();
    public static List<BoolAccomplishments> CompletedBoolQuests = new();
    public static List<Quest_SO> ActiveQuests = new List<Quest_SO>();
    public static Dictionary<RepeatableAccomplishments, int> QuestRepTracker = new Dictionary<RepeatableAccomplishments, int>()

    {
        {RepeatableAccomplishments.EnemiesDefeated, 0},
        {RepeatableAccomplishments.KnowledgeGained, 0},
        {RepeatableAccomplishments.MinionsCrafted, 0},
        {RepeatableAccomplishments.CoresCollected, 0},
        {RepeatableAccomplishments.OrgansCollected, 0},
        {RepeatableAccomplishments.EtherCollected, 0},
        {RepeatableAccomplishments.CorePowerUsed, 0},
        {RepeatableAccomplishments.OrganMassUsed, 0},
        {RepeatableAccomplishments.EtherDensityUsed, 0},
    };
    public Dictionary<RepeatableAccomplishments, int> TotalRepTracker = new Dictionary<RepeatableAccomplishments, int>()
    {
        {RepeatableAccomplishments.EnemiesDefeated, 0},
        {RepeatableAccomplishments.KnowledgeGained, 0},
        {RepeatableAccomplishments.MinionsCrafted, 0},
        {RepeatableAccomplishments.CoresCollected, 0},
        {RepeatableAccomplishments.OrgansCollected, 0},
        {RepeatableAccomplishments.EtherCollected, 0},
        {RepeatableAccomplishments.CorePowerUsed, 0},
        {RepeatableAccomplishments.OrganMassUsed, 0},
        {RepeatableAccomplishments.EtherDensityUsed, 0},

    };
    // The counts when each active quest started, so a quest only counts what was done while it was active.
    private static readonly Dictionary<Quest_SO, Dictionary<RepeatableAccomplishments, int>> questBaselines = new();
    // Quests from a save or the host that aren't loaded here (e.g. another level's), kept so saving doesn't lose them.
    private static readonly List<string> unknownActiveQuests = new();
    private static readonly List<string> unknownCompletedQuests = new();
    private static Dictionary<string, Quest_SO> questsByName;

    void Awake()
    {
        Instance = this;
    }
    void Start()
    {
        if (!NetworkSession.IsAuthority) return;
        QuestProgressData saved = GameSession.TakeQuestProgress();
        if (saved != null)
        {
            ApplyProgress(saved);
            BroadcastProgress(); // e.g. a restart: everyone goes back to the saved quests
        }
        if (sceneStartingQuest != null && !HasActiveQuest(sceneStartingQuest) && !HasCompletedQuest(sceneStartingQuest))
            EventDeclarer.QuestStarted?.Invoke(sceneStartingQuest);
    }

    void OnEnable()
    {
        EventDeclarer.RepeatableQuestCompleted.AddListener(IncrementIntQuest);
        EventDeclarer.BoolQuestCompleted?.AddListener(CompleteBoolQuest);
        EventDeclarer.EnemyDefeated?.AddListener(IncrementEnemyDefeated);
        EventDeclarer.QuestStarted?.AddListener(AddActiveQuest);
        EventDeclarer.QuestCompleted?.AddListener(HandleQuestCompleted);


    }
    void OnDisable()
    {
        EventDeclarer.RepeatableQuestCompleted?.RemoveListener(IncrementIntQuest);
        EventDeclarer.BoolQuestCompleted?.RemoveListener(CompleteBoolQuest);
        EventDeclarer.EnemyDefeated?.RemoveListener(IncrementEnemyDefeated);
        EventDeclarer.QuestStarted?.RemoveListener(AddActiveQuest);
        EventDeclarer.QuestCompleted?.RemoveListener(HandleQuestCompleted);
    }
    public static bool HasActiveQuest(Quest_SO quest) => ActiveQuests.Contains(quest);
    public static bool HasCompletedQuest(Quest_SO quest) => CompletedQuests.Contains(quest);
    public static bool HasActiveLocationQuest(out Transform goalTransform)
    {
        goalTransform = null;
        foreach (Quest_SO q in ActiveQuests)
        {
            if (!q.HasGoalLocation) continue;

            foreach (Quest_LocationGoal kvp in Instance.QuestGoalLocDict)
            {
                if (kvp.quest == q)
                {
                    goalTransform = kvp.GoalLocation;
                    return true;
                }
            }
        }
        return false;

    }

    public bool CheckQuestCompletion(Quest_SO activeQuest)
    {
        bool complete = true;
        if (activeQuest.IntQuestReqs.Count == 0 && activeQuest.BoolQuestReqs.Count == 0) return false;
        foreach (RepeatableQuestDict intQuest in activeQuest.IntQuestReqs)
        {
            if (GetQuestProgress(activeQuest, intQuest.quest) >= intQuest.reps)
            {
                continue;
            }
            else
            {
                return false;
            }
        }
        foreach (BoolAccomplishments boolQuest in activeQuest.BoolQuestReqs)
        {
            if (CompletedBoolQuests.Contains(boolQuest))
            {
                continue;
            }
            else
            {
                return false;
            }
        }
        return complete;
    }
    // On a client this only hears quests the host started (see QuestStartedRpc).
    public void AddActiveQuest(Quest_SO quest)
    {
        if (quest == null) throw new System.Exception("QuestHandler: AddActiveQuest called with null quest");
        //debuf.Log($"Active quest added {quest.QuestName}");
        if (!ActiveQuests.Contains(quest))
        {
            ActiveQuests.Add(quest);
            RecordBaseline(quest);
            if (SendsToClients) QuestStartedRpc(quest.name);
        }
        ShowQuest(quest);
    }

    public void HandleQuestCompleted(Quest_SO quest)
    {
        if (ActiveQuests.Contains(quest)) // if this quest was even something the player was allowed to be striving after
        {
            Debug.Log($"This quest was completeded: {quest}");
            ActiveQuests.Remove(quest);
            questBaselines.Remove(quest);
            if (!CompletedQuests.Contains(quest)) CompletedQuests.Add(quest);
            if (SendsToClients) QuestCompletedRpc(quest.name);
            GrantCompletionRewards(quest);
            ShowCompleted(quest);
        }
    }
    /// <summary>Shows a quest and how far along it is in the dialogue box, for a while. The pause menu always has it.</summary>
    public static void ShowQuest(Quest_SO quest) => ShowInBox(quest, "Quest", GetQuestInfo(quest).TrimEnd());

    // The finished quest in the dialogue box: its name, and what its completion says.
    private static void ShowCompleted(Quest_SO quest)
    {
        string text = string.IsNullOrWhiteSpace(quest.CompletionString) ? quest.QuestName : $"{quest.QuestName}\n{quest.CompletionString}";
        ShowInBox(quest, "Quest completed", text);
    }

    // Newer news of a quest takes the place of older.
    private static void ShowInBox(Quest_SO quest, string title, string text)
    {
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (box != null) box.SayLatest(quest, title, text);
    }

    // Runs on every machine for its own player, so everyone in the game gets the rewards.
    public void GrantCompletionRewards(Quest_SO quest)
    {
        Debug.Log($"Granting rewards for quest: {quest.QuestName}");
        for (int i = 0; i < quest.BenefittedElements.Count; i++)
        {
            AlchemyInventory.Local.IncrementElementalKnowledge(quest.BenefittedElements[i], quest.KnowledgeReward);
        }
        if (quest.RewardsTool && NetworkSession.IsAuthority) PartyLessons.Instance.GiveTool(quest.AlchemyToolReward); // the host's gives it to everyone
        foreach (AlchemyLoot ingredient in quest.AlchemyLootReward)
        {
            AlchemyInventory.Local.ConvertIngredientsToPotential(ingredient, quest.AlchemyLootNum);
        }
        FloatingInfoHandler.Instance.DisplayXPGain(quest.XP_Reward);
        if (PlayerStats.Instance != null) PlayerStats.Instance.Progression.GainXP(quest.XP_Reward);
    }
    public void IncrementIntQuest(RepeatableAccomplishments intQuest, int value = 1)
    {
        if (!NetworkSession.IsAuthority)
        {
            // Done on this client (collecting, crafting): the host counts it for everyone.
            if (value != 0 && IsSpawned) ReportProgressRpc(intQuest, value);
            return;
        }
        //Debug.Log($"Increment func called for {intQuest}. change value  = {value}");


        if (QuestRepTracker.TryGetValue(intQuest, out int reps))
        {

            QuestRepTracker[intQuest] += value;

            // Debug.Log($"quest: {intQuest} increased by {value} Current total num = {reps + value}");
        }
        else
        {
            QuestRepTracker.Add(intQuest, value);
            // Debug.Log($"quest: {intQuest} increased by {value}. Current total num = {value}");
        }
        if (SendsToClients) QuestCountRpc(intQuest, QuestRepTracker[intQuest]);
        CheckQuestCompletionsForActiveQuests(intQuest);
    }
    private void CheckQuestCompletionsForActiveQuests(RepeatableAccomplishments updatedQuest)
    {
        foreach (Quest_SO activeQuest in ActiveQuests.ToList())
        {
            bool complete = CheckQuestCompletion(activeQuest);
            if (complete)
            {
                EventDeclarer.QuestCompleted?.Invoke(activeQuest);
                CheckForNextQuest(activeQuest);
            }
            else if (Counts(activeQuest, updatedQuest)) ShowQuest(activeQuest);
        }
    }
    private static bool Counts(Quest_SO quest, RepeatableAccomplishments accomplishment) => quest.IntQuestReqs.Exists(req => req.quest == accomplishment);

    private void CheckForNextQuest(Quest_SO completedQuest)
    {
        foreach (Questline_Pair pair in Questline_Chain)
        {
            if (pair.CompletedQuest == completedQuest)
            {
                if (pair.NextQuest != null) EventDeclarer.QuestStarted?.Invoke(pair.NextQuest);
                break; //#TODO are you sure about this? Limits possibility of quest branching
            }
        }
    }
    public void IncrementEnemyDefeated(LivingBeing livingBeing)
    {
        if (!NetworkSession.IsAuthority) return;
        QuestRepTracker[RepeatableAccomplishments.EnemiesDefeated]++;
        TotalRepTracker[RepeatableAccomplishments.EnemiesDefeated]++;
        if (SendsToClients) QuestCountRpc(RepeatableAccomplishments.EnemiesDefeated, QuestRepTracker[RepeatableAccomplishments.EnemiesDefeated]);
        CheckQuestCompletionsForActiveQuests(RepeatableAccomplishments.EnemiesDefeated);

    }
    public static string GetQuestCompletionStats()
    {
        string stats = "";
        foreach (KeyValuePair<RepeatableAccomplishments, int> kvp in QuestRepTracker)
        {
            if (kvp.Value != 99)
            {
                stats += $"{GeneralFunctions.GetCleanEnumString(kvp.Key)}: {kvp.Value}\n";
            }
        }
        return stats;
    }
    public static string GetQuestInfo(Quest_SO quest)
    {
        string info = $"{quest.QuestName}\n";
        if (quest.PresentationString != quest.QuestName) info += $"{quest.PresentationString}\n";
        foreach (var req in quest.IntQuestReqs)
        {
            info += $"{GeneralFunctions.GetCleanEnumString<RepeatableAccomplishments>(req.quest)}: {GetQuestProgress(quest, req.quest)}/{req.reps}\n";
        }
        foreach (var req in quest.BoolQuestReqs)
        {
            info += $"{GeneralFunctions.GetCleanEnumString<BoolAccomplishments>(req)}: {(CompletedBoolQuests.Contains(req) ? "done" : "not yet")}\n";
        }
        return info;
    }




    #region Shared state: saves, joining players and the host's messages

    /// <summary>Forgets all quest progress, e.g. when a game ends or is reloaded from its save.</summary>
    public static void ResetProgress()
    {
        ActiveQuests.Clear();
        CompletedQuests.Clear();
        CompletedBoolQuests.Clear();
        questBaselines.Clear();
        unknownActiveQuests.Clear();
        unknownCompletedQuests.Clear();
        foreach (RepeatableAccomplishments accomplishment in QuestRepTracker.Keys.ToList())
            QuestRepTracker[accomplishment] = 0;
    }

    private static void RecordBaseline(Quest_SO quest)
    {
        questBaselines[quest] = new Dictionary<RepeatableAccomplishments, int>(QuestRepTracker);
    }

    /// <summary>How many times the accomplishment happened since the quest started.</summary>
    public static int GetQuestProgress(Quest_SO quest, RepeatableAccomplishments accomplishment)
    {
        QuestRepTracker.TryGetValue(accomplishment, out int total);
        int baseline = 0;
        if (questBaselines.TryGetValue(quest, out Dictionary<RepeatableAccomplishments, int> counts)) counts.TryGetValue(accomplishment, out baseline);
        return Mathf.Max(0, total - baseline);
    }

    /// <summary>Host side (or offline): a one-time accomplishment happened. Everyone is told, and active quests needing it may complete.</summary>
    public void CompleteBoolQuest(BoolAccomplishments accomplishment)
    {
        if (!NetworkSession.IsAuthority || CompletedBoolQuests.Contains(accomplishment)) return;
        CompletedBoolQuests.Add(accomplishment);
        BroadcastProgress();
        foreach (Quest_SO activeQuest in ActiveQuests.ToList())
        {
            if (!activeQuest.BoolQuestReqs.Contains(accomplishment)) continue;
            if (!CheckQuestCompletion(activeQuest))
            {
                ShowQuest(activeQuest);
                continue;
            }
            EventDeclarer.QuestCompleted?.Invoke(activeQuest);
            CheckForNextQuest(activeQuest);
        }
    }

    #region Keeping clients in step

    private bool SendsToClients => NetworkSession.IsHost && IsSpawned;

    // A joining player is sent the whole state.
    public override void OnNetworkSpawn()
    {
        if (!IsServer) RequestProgressRpc();
    }

    [Rpc(SendTo.Server)]
    private void RequestProgressRpc(RpcParams rpcParams = default)
    {
        ProgressRpc(JsonUtility.ToJson(BuildProgress()), RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    /// <summary>Host side: sends every client the whole quest state, e.g. after going back to a save.</summary>
    public void BroadcastProgress()
    {
        if (SendsToClients) ProgressRpc(JsonUtility.ToJson(BuildProgress()), RpcTarget.NotServer);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void ProgressRpc(string progressJson, RpcParams rpcParams)
    {
        ApplyProgress(JsonUtility.FromJson<QuestProgressData>(progressJson));
    }

    // Progress made on a client (collecting, crafting), for the host to count.
    [Rpc(SendTo.Server)]
    private void ReportProgressRpc(RepeatableAccomplishments accomplishment, int value)
    {
        IncrementIntQuest(accomplishment, value);
    }

    // The host has already applied these itself, so each one is for the clients only.

    [Rpc(SendTo.NotServer)]
    private void QuestStartedRpc(string questName) => ApplyQuestStarted(questName);

    [Rpc(SendTo.NotServer)]
    private void QuestCompletedRpc(string questName) => ApplyQuestCompleted(questName);

    [Rpc(SendTo.NotServer)]
    private void QuestCountRpc(RepeatableAccomplishments accomplishment, int count) => ApplyQuestCount(accomplishment, count);

    #endregion

    public static QuestProgressData BuildProgress()
    {
        QuestProgressData progress = new();
        progress.activeQuests.AddRange(ActiveQuests.Where(q => q != null).Select(q => q.name));
        progress.activeQuests.AddRange(unknownActiveQuests);
        progress.completedQuests.AddRange(CompletedQuests.Where(q => q != null).Select(q => q.name));
        progress.completedQuests.AddRange(unknownCompletedQuests);
        progress.completedBoolQuests.AddRange(CompletedBoolQuests);
        foreach (KeyValuePair<RepeatableAccomplishments, int> kvp in QuestRepTracker)
            progress.counts.Add(new QuestCount { accomplishment = kvp.Key, count = kvp.Value });
        foreach (KeyValuePair<Quest_SO, Dictionary<RepeatableAccomplishments, int>> quest in questBaselines)
        {
            if (quest.Key == null || !ActiveQuests.Contains(quest.Key)) continue;
            foreach (KeyValuePair<RepeatableAccomplishments, int> count in quest.Value)
                progress.baselines.Add(new QuestBaseline { quest = quest.Key.name, accomplishment = count.Key, count = count.Value });
        }
        return progress;
    }

    /// <summary>
    /// Replaces the quest progress with a saved or sent one. Doors, NPCs and the quest display are told about
    /// each quest again so they catch up; that grants no rewards, as those quests are already done or still going.
    /// </summary>
    public static void ApplyProgress(QuestProgressData progress)
    {
        ResetProgress();
        if (progress == null) return;

        foreach (string questName in progress.completedQuests)
        {
            Quest_SO quest = FindQuest(questName);
            if (quest == null) { if (!unknownCompletedQuests.Contains(questName)) unknownCompletedQuests.Add(questName); }
            else if (!CompletedQuests.Contains(quest)) CompletedQuests.Add(quest);
        }
        foreach (string questName in progress.activeQuests)
        {
            Quest_SO quest = FindQuest(questName);
            if (quest == null) { if (!unknownActiveQuests.Contains(questName)) unknownActiveQuests.Add(questName); }
            else if (!CompletedQuests.Contains(quest) && !ActiveQuests.Contains(quest)) ActiveQuests.Add(quest);
        }
        foreach (BoolAccomplishments accomplishment in progress.completedBoolQuests)
            if (!CompletedBoolQuests.Contains(accomplishment)) CompletedBoolQuests.Add(accomplishment);
        foreach (QuestCount count in progress.counts)
            QuestRepTracker[count.accomplishment] = count.count;
        if (progress.baselines != null)
        {
            foreach (QuestBaseline baseline in progress.baselines)
            {
                Quest_SO quest = FindQuest(baseline.quest);
                if (quest == null) continue;
                if (!questBaselines.TryGetValue(quest, out Dictionary<RepeatableAccomplishments, int> counts))
                    questBaselines[quest] = counts = new Dictionary<RepeatableAccomplishments, int>();
                counts[baseline.accomplishment] = baseline.count;
            }
        }

        foreach (Quest_SO quest in CompletedQuests.ToList()) EventDeclarer.QuestCompleted?.Invoke(quest);
        foreach (Quest_SO quest in ActiveQuests.ToList()) EventDeclarer.QuestStarted?.Invoke(quest);
    }

    /// <summary>Client side: the host started a quest.</summary>
    public static void ApplyQuestStarted(string questName)
    {
        Quest_SO quest = FindQuest(questName);
        if (quest == null) return;
        if (Instance != null) EventDeclarer.QuestStarted?.Invoke(quest);
        else if (!ActiveQuests.Contains(quest))
        {
            ActiveQuests.Add(quest);
            RecordBaseline(quest);
        }
    }

    /// <summary>Client side: the host completed a quest. Its rewards go to this machine's player.</summary>
    public static void ApplyQuestCompleted(string questName)
    {
        Quest_SO quest = FindQuest(questName);
        if (quest == null) return;
        if (Instance != null) EventDeclarer.QuestCompleted?.Invoke(quest);
        else
        {
            ActiveQuests.Remove(quest);
            questBaselines.Remove(quest);
            if (!CompletedQuests.Contains(quest)) CompletedQuests.Add(quest);
        }
    }

    /// <summary>Client side: the host's count for an accomplishment.</summary>
    public static void ApplyQuestCount(RepeatableAccomplishments accomplishment, int count)
    {
        QuestRepTracker[accomplishment] = count;
        foreach (Quest_SO quest in ActiveQuests)
            if (Counts(quest, accomplishment)) ShowQuest(quest);
    }

    // Every quest a level uses is loaded with it, because the level's objects refer to it.
    public static Quest_SO FindQuest(string questName)
    {
        if (string.IsNullOrEmpty(questName)) return null;
        if (questsByName != null && questsByName.TryGetValue(questName, out Quest_SO known) && known != null) return known;

        questsByName = new Dictionary<string, Quest_SO>();
        foreach (Quest_SO quest in Resources.FindObjectsOfTypeAll<Quest_SO>())
        {
            if (questsByName.TryGetValue(quest.name, out Quest_SO other) && other != quest)
                Debug.LogWarning($"Two quests are named {quest.name}; online and in saves only one of them is used.");
            else questsByName[quest.name] = quest;
        }
        return questsByName.TryGetValue(questName, out Quest_SO found) ? found : null;
    }

    #endregion
}

