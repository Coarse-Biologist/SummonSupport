using System;
using UnityEngine;

/// <summary>
/// The story the villages tell: what villagers of every village must say, what those of any village may say, and village
/// by village what they say of the party's progress and the notes lying about the village and its boss arena; and the
/// villagers' names. What villagers say of the elements, and the notes in the elements' rooms, are the biomes'
/// (Biome_SO.VillagerLore, Biome_SO.Notes).
/// A village's villagers each say one line: the required quotes first, the rest dealt from its village's lines, the
/// lines of any village and the lore of the elements of its paths.
/// It also holds, for each alchemy tool, the research note that inspires it (LoreNote) and what it says when it is examined (AlchemyToolProp), and sets how fast whatever is said in the dialogue box is written out (DialogueBox.Say).
/// </summary>
[CreateAssetMenu(fileName = ResourceName, menuName = "World/Lore")]
public class Lore_SO : ScriptableObject
{
    public const string ResourceName = "Lore";

    private static Lore_SO current;

    /// <summary>The project's lore (Resources/Lore), or an empty one if there is no such asset.</summary>
    public static Lore_SO Current
    {
        get
        {
            if (current != null) return current;
            current = Resources.Load<Lore_SO>(ResourceName);
            if (current == null)
            {
                Debug.LogWarning($"[Lore] No Resources/{ResourceName} asset; villagers say nothing and the dialogue box uses the default speech timing.");
                current = CreateInstance<Lore_SO>();
            }
            return current;
        }
    }

    [Serializable]
    public class VillageLore
    {
        [Tooltip("What villagers of this village say of the story so far. Each villager says one line, dealt from these, the Any Village Lines and the Villager Lore of the elements of the village's paths.")]
        [TextArea(2, 6)] public string[] VillagerLines = new string[0];
        [Tooltip("Handwritten notes lying about the village, one for each. Write only the lore: the game adds what a note teaches, if it does (in purple, e.g. \"You can now craft Aura abilities.\") after it.")]
        [TextArea(3, 10)] public string[] Notes = new string[0];
        [Tooltip("Handwritten notes lying about the village's boss arena, one for each. Write only the lore, as for the village's.")]
        [TextArea(3, 10)] public string[] ArenaNotes = new string[0];
    }

    [Serializable]
    public class ToolLore
    {
        public AlchemyTool Tool;
        [Tooltip("The research note that gives the player the idea for the tool. It discusses something that leads there, and does not name the tool: the game adds the idea (in blue) after it.")]
        [TextArea(3, 10)] public string Inspiration = "";
        [Tooltip("What the player reads when they examine the tool.")]
        [TextArea(2, 6)] public string Message = "";
    }

    [field: Tooltip("One per village, in the order the party reaches them: village 1 first.")]
    [field: SerializeField] public VillageLore[] Villages { get; private set; } = new VillageLore[0];

    [field: Tooltip("What must be said in every village: its villagers are dealt these before any other line. Each villager says one line, so keep them fewer than a village has villagers (Balance, World Shape: Villagers Min).")]
    [field: SerializeField, TextArea(2, 6)] public string[] RequiredVillagerQuotes { get; private set; } = new string[0];

    [field: Tooltip("What villagers may say in any village, whatever the party has done and whichever elements are about. Dealt together with the village's own lines and those of its paths' elements.")]
    [field: SerializeField, TextArea(2, 6)] public string[] AnyVillageLines { get; private set; } = new string[0];

    [field: Tooltip("The villagers' names, picked by each villager's looks.")]
    [field: SerializeField] public string[] VillagerNames { get; private set; } = new string[0];

    [Tooltip("For each alchemy tool, the research note that inspires it, and what it says when a player examines it on the lab's tables.")]
    [SerializeField] private ToolLore[] toolMessages = new ToolLore[0];

    [field: Tooltip("What a research note says once the party has thought of every tool.")]
    [field: SerializeField, TextArea(2, 6)] public string SpentResearchNote { get; private set; } = "Someone's research notes...\n\nThere is nothing in here you have not thought of yourself.";

    /// <summary>What is written of the tool, or null.</summary>
    public ToolLore LoreOf(AlchemyTool tool)
    {
        foreach (ToolLore lore in toolMessages)
            if (lore.Tool == tool) return lore;
        return null;
    }

    [field: Header("Speech")]
    [field: Tooltip("Seconds per letter while what is said (villagers, guards, notes, the player, finished quests) is written out in the dialogue box.")]
    [field: SerializeField, Min(0)] public float LetterSeconds { get; private set; } = 0.035f;
    [field: Tooltip("Seconds what was said stays in the dialogue box once it is written out.")]
    [field: SerializeField, Min(0)] public float StaySeconds { get; private set; } = 3f;

    [field: Tooltip("What a villager running for shelter says when spoken to.")]
    [field: SerializeField] public string BusyLine { get; private set; } = "Not now! Run!";
}
