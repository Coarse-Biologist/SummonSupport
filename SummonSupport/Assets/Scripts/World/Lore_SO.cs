using System;
using UnityEngine;

/// <summary>
/// The story the villages tell, village by village: what their villagers say of the party's progress, the notes lying
/// about the village and its boss arena, and the villagers' names. What villagers say of the elements, and the notes in
/// the elements' rooms, are the biomes' (Biome_SO.VillagerLore, Biome_SO.Notes).
/// A village's villagers each say one line, dealt from its village's lines and the lore of the elements of its paths.
/// </summary>
[CreateAssetMenu(menuName = "World/Lore")]
public class Lore_SO : ScriptableObject
{
    [Serializable]
    public class VillageLore
    {
        [Tooltip("What villagers of this village say of the story so far. Each villager says one line, dealt from these and the Villager Lore of the elements of the village's paths.")]
        [TextArea(2, 6)] public string[] VillagerLines = new string[0];
        [Tooltip("Handwritten notes lying about the village, one for each.")]
        [TextArea(3, 10)] public string[] Notes = new string[0];
        [Tooltip("Handwritten notes lying about the village's boss arena, one for each.")]
        [TextArea(3, 10)] public string[] ArenaNotes = new string[0];
    }

    [field: Tooltip("One per village, in the order the party reaches them: village 1 first.")]
    [field: SerializeField] public VillageLore[] Villages { get; private set; } = new VillageLore[0];

    [field: Tooltip("The villagers' names, picked by each villager's looks.")]
    [field: SerializeField] public string[] VillagerNames { get; private set; } = new string[0];

    [field: Header("Speech")]
    [field: Tooltip("Seconds per letter while what a villager or guard says is written out in the dialogue box.")]
    [field: SerializeField, Min(0)] public float LetterSeconds { get; private set; } = 0.035f;
    [field: Tooltip("Seconds what a villager or guard said stays in the dialogue box once it is written out.")]
    [field: SerializeField, Min(0)] public float StaySeconds { get; private set; } = 3f;

    [field: Tooltip("What a villager running for shelter says when spoken to.")]
    [field: SerializeField] public string BusyLine { get; private set; } = "Not now! Run!";
}
