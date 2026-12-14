using UnityEngine;

/// <summary>
/// The terrain of one element's path and room: how it is coloured, what stands along it, which creatures march
/// down it and how many of them come without an element. One asset per element, listed on the WorldGenerator.
/// </summary>
[CreateAssetMenu(fileName = "Biome", menuName = "SummonSupport/World/Biome")]
public class Biome_SO : ScriptableObject
{
    [field: SerializeField] public Element Element { get; private set; }

    [field: Header("Look")]
    [field: SerializeField] public Color GroundColor { get; private set; } = Color.gray;
    [field: SerializeField] public Color WallColor { get; private set; } = Color.gray;
    [field: Tooltip("Placed along the path's edges and in the room's corners.")]
    [field: SerializeField] public GameObject[] Props { get; private set; } = new GameObject[0];
    [field: Tooltip("Props per metre of path edge.")]
    [field: SerializeField, Min(0)] public float PropDensity { get; private set; } = 0.15f;

    [field: Header("Creatures")]
    [field: SerializeField] public GameObject[] Creatures { get; private set; } = new GameObject[0];
    [field: Tooltip("Percentage of this path's creatures that come purely physical, without the element.")]
    [field: SerializeField, Range(0, 100)] public int PhysicalShare { get; private set; } = 25;
    [field: SerializeField] public PhysicalType PhysicalType { get; private set; } = PhysicalType.Bludgeoning;

    [field: Header("Room")]
    [field: Tooltip("Shown by the tablet in this element's room.")]
    [field: SerializeField, TextArea(3, 10)] public string Lore { get; private set; } = "";
}
