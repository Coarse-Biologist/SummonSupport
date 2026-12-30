using System;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;

/// <summary>
/// What handwritten notes taught the party (NoteLesson): the kinds of ability it can craft, its improvements and its ideas
/// for alchemy tools; and the tools it has made of those ideas, which improve everyone's crafting (AlchemyHandler.ToolBonus).
/// Shared by everyone, the same on every machine, and saved with the game (GameSession.Lessons, ToolsMade).
///
/// The first player to read a note that can teach teaches everyone; later readers read the same. The host decides what it
/// teaches, and makes the tools. A client gets every lesson and tool when it joins, then each new one.
/// It is on the AlchemySystems prefab, one in each level.
/// </summary>
public class PartyLessons : NetworkBehaviour
{
    public static PartyLessons Instance { get; private set; }

    /// <summary>The party had an idea for a tool, or made one.</summary>
    public static event Action ToolsChanged;

    private readonly List<NoteLesson> lessons = new();
    private readonly List<AlchemyTool> toolsMade = new();
    // How often each improvement was taught, by its number: damage and healing ask on every hit.
    private readonly int[] improvementCounts = new int[Enum.GetValues(typeof(PartyImprovement)).Length];
    // Client: the notes the local player is reading, until the host says what they teach.
    private readonly Dictionary<NotePlace, Action<NoteLesson>> notesBeingRead = new();

    private void Awake()
    {
        if (Instance == null) Instance = this;
        SetAll(GameSession.Lessons, GameSession.ToolsMade);
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) RequestLessonsRpc();
    }

    #region What the party knows
    /// <summary>
    /// Whether the party has learned to craft this kind of ability: the one rule for what the bench offers and teaches.
    /// It starts with none. Knowing an ability of a kind is not enough, and combining needs no more than knowing both abilities.
    /// </summary>
    public static bool CanCraft(AbilityCategory category) => Instance != null && Instance.lessons.Exists(lesson => lesson.Category == category);

    /// <summary>How many times the improvement was taught.</summary>
    public static int Count(PartyImprovement improvement) => Instance != null ? Instance.improvementCounts[(int)improvement] : 0;

    /// <summary>How many of the element's notes the party has read; each gives every player knowledge of it, once.</summary>
    public static int ElementNotesRead(Element element) => Instance != null ? Instance.lessons.FindAll(lesson => lesson.Place.Element == element).Count : 0;

    /// <summary>What the improvement multiplies: 1 without it, 1.2 after two lessons of 10%.</summary>
    public static float Multiplier(PartyImprovement improvement) =>
        1f + Count(improvement) * BalanceSettings_SO.Current.ImprovementAmount(improvement) / 100f;

    /// <summary>What the party has from notes, in short: the kinds of ability on one line, then each lasting improvement's total.</summary>
    public static string Describe()
    {
        const string nothing = "Nothing yet. Some handwritten notes teach your whole party.";
        if (Instance == null) return nothing;
        StringBuilder text = new();
        List<string> kinds = new();
        foreach (NoteLesson lesson in Instance.lessons)
            if (lesson.Category != AbilityCategory.None) kinds.Add(lesson.Category.ToString());
        if (kinds.Count > 0) text.AppendLine($"Craftable: {string.Join(", ", kinds)}");
        foreach (PartyImprovement improvement in (PartyImprovement[])Enum.GetValues(typeof(PartyImprovement)))
            if (Count(improvement) > 0 && NoteLesson.DescribeTotal(improvement, Count(improvement)) is string total) text.AppendLine(total);
        return text.Length > 0 ? text.ToString() : nothing;
    }
    #endregion

    #region Reading notes
    /// <summary>
    /// The local player reads this note. onRead gets what it teaches, which may be nothing; for a client, once
    /// the host has answered.
    /// </summary>
    public void ReadNote(NotePlace place, Action<NoteLesson> onRead)
    {
        if (TryGetLesson(place, out NoteLesson lesson)) onRead(lesson);
        else if (NetworkSession.IsAuthority) onRead(TeachFrom(place, NetworkManager.ServerClientId));
        else if (notesBeingRead.TryAdd(place, onRead)) ReadNoteRpc(place);
    }

    private bool TryGetLesson(NotePlace place, out NoteLesson lesson)
    {
        int index = lessons.FindIndex(known => known.Place.Equals(place));
        lesson = index >= 0 ? lessons[index] : default;
        return index >= 0;
    }

    // Host or offline: what the note teaches, taught to everyone if it is new.
    private NoteLesson TeachFrom(NotePlace place, ulong readerClientId)
    {
        if (TryGetLesson(place, out NoteLesson lesson)) return lesson; // two players read it at once
        lesson = place.Research ? DrawIdea(place) : NoteLesson.Draw(GameSession.NoteSeed, place, CanCraft);
        if (!lesson.Teaches) return lesson;

        GameSession.AddLesson(lesson);
        AddLesson(lesson, readerClientId == NetworkManager.ServerClientId);
        if (NetworkSession.IsOnline) LessonRpc(lesson, readerClientId);
        return lesson;
    }

    // The reader sees it in the note; everyone else is told.
    private void AddLesson(NoteLesson lesson, bool readHere)
    {
        if (TryGetLesson(lesson.Place, out _)) return;
        lessons.Add(lesson);
        LessonsChanged();
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (!readHere && box != null) box.Say(lesson, "Your party read a handwritten note", LoreNote.LessonText(lesson));
    }

    private void SetAll(IEnumerable<NoteLesson> allLessons, IEnumerable<AlchemyTool> allToolsMade)
    {
        lessons.Clear();
        lessons.AddRange(allLessons);
        toolsMade.Clear();
        toolsMade.AddRange(allToolsMade);
        LessonsChanged();
    }

    private void LessonsChanged()
    {
        Array.Clear(improvementCounts, 0, improvementCounts.Length);
        foreach (NoteLesson lesson in lessons) improvementCounts[(int)lesson.Improvement]++;
        ToolsChanged?.Invoke();
        if (PlayerStats.Instance == null) return;
        PlayerStats.Instance.Progression.ReceiveSkillPointLessons();
        PlayerStats.Instance.Alchemy.ReceiveElementNotes();
    }
    #endregion

    #region Tools
    /// <summary>How many tools the party has made; each improves everyone's crafting.</summary>
    public static int ToolsMadeCount => Instance != null ? Instance.toolsMade.Count : 0;

    public static bool HasMade(AlchemyTool tool) => Instance != null && Instance.toolsMade.Contains(tool);

    /// <summary>The tools the party has had the idea for and not made yet, simplest first.</summary>
    public static List<AlchemyTool> ToolsToMake()
    {
        List<AlchemyTool> tools = new();
        if (Instance == null) return tools;
        foreach (AlchemyTool tool in AlchemyToolOrder.SimplestFirst)
            if (Instance.HasIdeaFor(tool) && !HasMade(tool)) tools.Add(tool);
        return tools;
    }

    /// <summary>The tools the party has made and those it could make, for the player to read.</summary>
    public static string DescribeTools()
    {
        StringBuilder text = new();
        foreach (AlchemyTool tool in AlchemyToolOrder.SimplestFirst)
            if (HasMade(tool)) text.AppendLine(GeneralFunctions.GetCleanEnumString(tool));
        foreach (AlchemyTool tool in ToolsToMake()) text.AppendLine($"{GeneralFunctions.GetCleanEnumString(tool)} (an idea: create it at an alchemy bench)");
        return text.Length > 0 ? text.ToString() : "None yet. Research notes in the elemental rooms and the boss arenas may inspire you.";
    }

    private bool HasIdeaFor(AlchemyTool tool) => lessons.Exists(lesson => lesson.InspiresTool && lesson.Tool == tool);

    // Whichever research note is read next gives the idea for the simplest tool nobody has thought of yet.
    private NoteLesson DrawIdea(NotePlace place)
    {
        NoteLesson lesson = new() { Place = place };
        foreach (AlchemyTool tool in AlchemyToolOrder.SimplestFirst)
        {
            if (HasIdeaFor(tool) || HasMade(tool)) continue;
            lesson.InspiresTool = true;
            lesson.Tool = tool;
            break;
        }
        return lesson;
    }

    /// <summary>
    /// The local player makes this tool of the party's ideas, for everyone. A client asks the host, and has it once the
    /// host has made it (<see cref="ToolsChanged"/>).
    /// </summary>
    public void MakeTool(AlchemyTool tool)
    {
        if (NetworkSession.IsAuthority) TryMakeTool(tool, NetworkManager.ServerClientId);
        else MakeToolRpc(tool);
    }

    // Two players may ask for the same one at once.
    private void TryMakeTool(AlchemyTool tool, ulong makerClientId)
    {
        if (HasIdeaFor(tool)) GiveTool(tool, makerClientId);
    }

    /// <summary>Host or offline: everyone has this tool from now on, whether they had the idea or not (e.g. a quest's reward).</summary>
    public void GiveTool(AlchemyTool tool, ulong? makerClientId = null)
    {
        if (HasMade(tool)) return;
        GameSession.AddToolMade(tool);
        AddToolMade(tool, makerClientId == NetworkManager.ServerClientId);
        if (NetworkSession.IsOnline) ToolMadeRpc(tool, makerClientId ?? ulong.MaxValue);
    }

    // The maker reads it at the bench; everyone else is told.
    private void AddToolMade(AlchemyTool tool, bool madeHere)
    {
        if (toolsMade.Contains(tool)) return;
        toolsMade.Add(tool);
        ToolsChanged?.Invoke();
        if (!madeHere && FloatingInfoHandler.Instance != null)
            FloatingInfoHandler.Instance.DisplayGoldenLetters($"{GeneralFunctions.GetCleanEnumString(tool)} created!", 2f);
    }
    #endregion

    #region Network
    [Rpc(SendTo.Server)]
    private void MakeToolRpc(AlchemyTool tool, RpcParams rpcParams = default) => TryMakeTool(tool, rpcParams.Receive.SenderClientId);

    [Rpc(SendTo.NotServer)]
    private void ToolMadeRpc(AlchemyTool tool, ulong makerClientId) => AddToolMade(tool, makerClientId == NetworkManager.LocalClientId);

    [Rpc(SendTo.Server)]
    private void ReadNoteRpc(NotePlace place, RpcParams rpcParams = default)
    {
        ulong reader = rpcParams.Receive.SenderClientId;
        NoteReadRpc(place, TeachFrom(place, reader), RpcTarget.Single(reader, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void NoteReadRpc(NotePlace place, NoteLesson lesson, RpcParams rpcParams = default)
    {
        if (notesBeingRead.Remove(place, out Action<NoteLesson> onRead)) onRead(lesson);
    }

    [Rpc(SendTo.NotServer)]
    private void LessonRpc(NoteLesson lesson, ulong readerClientId) => AddLesson(lesson, readerClientId == NetworkManager.LocalClientId);

    [Rpc(SendTo.Server)]
    private void RequestLessonsRpc(RpcParams rpcParams = default)
    {
        AllLessonsRpc(lessons.ToArray(), toolsMade.ToArray(), RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void AllLessonsRpc(NoteLesson[] all, AlchemyTool[] allToolsMade, RpcParams rpcParams = default) => SetAll(all, allToolsMade);
    #endregion
}
