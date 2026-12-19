using System;
using UnityEngine;

/// <summary>
/// The story the villages tell, village by village: what their villagers say of the party's progress, and the
/// villagers' names. What villagers say of the elements is the biomes' (Biome_SO.VillagerLore).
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
    }

    [Tooltip("One per village, in the order the party reaches them: village 1 first.")]
    [field: SerializeField] public VillageLore[] Villages { get; private set; } = new VillageLore[0];

    [Tooltip("The villagers' names, picked by each villager's looks.")]
    [field: SerializeField] public string[] VillagerNames { get; private set; } = new string[0];

    [Tooltip("What a villager running for shelter says when spoken to.")]
    [field: SerializeField] public string BusyLine { get; private set; } = "Not now! Run!";
}
