using UnityEngine;

/// <summary>
/// The terrain of one element's path and room: how it is coloured and shaped, what stands along it, what pools lie in
/// it, which creatures march down it and how many of them come without an element, its room's lore, and the villagers
/// who tell of it. One asset per element, listed on
/// the WorldGenerator; <see cref="WorldTerrain"/> shapes the ground from it.
/// </summary>
[CreateAssetMenu(fileName = "Biome", menuName = "SummonSupport/World/Biome")]
public class Biome_SO : ScriptableObject
{
    [field: SerializeField] public Element Element { get; private set; }

    [field: Header("Look")]
    [field: Tooltip("The colours of the path's and room's floor, spread over it in patches by the ground material (SummonSupport/GradientGround): keep them dark, the lights brighten them.")]
    [field: SerializeField] public Gradient GroundGradient { get; private set; } = new();
    [field: SerializeField] public Color WallColor { get; private set; } = Color.gray;
    [field: Tooltip("Placed along and inside the path: in a band beyond its walls and scattered across the path itself, and over its mountain (with an elevation).")]
    [field: SerializeField] public GameObject[] Props { get; private set; } = new GameObject[0];
    [field: Tooltip("Props per metre of path: each side in the band just outside its walls, and scattered across the path itself. The generator's Prop Density Multiplier multiplies it.")]
    [field: SerializeField, Min(0)] public float PropDensity { get; private set; } = 0.15f;
    [field: Tooltip("Props per 100 square metres of the mountain around the room, outside the walls (with an elevation; 0 leaves it bare). The generator's Prop Density Multiplier multiplies it.")]
    [field: SerializeField, Min(0)] public float MountainPropDensity { get; private set; } = 0.75f;

    [field: Header("Terrain")]
    [field: Tooltip("How high the path climbs to its room, in metres; 0 keeps it level. The outside rises with it into a ridge and a mountain around the room.")]
    [field: SerializeField, Min(0)] public float Elevation { get; private set; }
    [field: Tooltip("How far the mountain around the room rises above the room, in metres (with an elevation).")]
    [field: SerializeField, Min(0)] public float MountainHeight { get; private set; } = 30f;
    [field: Tooltip("How far the mountain's slopes reach from the room, in metres (with an elevation).")]
    [field: SerializeField, Min(10)] public float MountainRadius { get; private set; } = 70f;
    [field: Tooltip("How far the ridge under a climbing path falls away on either side, in metres (with an elevation).")]
    [field: SerializeField, Min(0)] public float HillSpread { get; private set; } = 30f;
    [field: Tooltip("Tints the Ground Gradient on the mountain around the room (with an elevation); white shows it as on the path.")]
    [field: SerializeField] public Color MountainColor { get; private set; } = Color.white;
    [field: Tooltip("How uneven the path's ground is, in metres up and down: dunes, rubble, roots. 0 is level.")]
    [field: SerializeField, Min(0)] public float GroundRoughness { get; private set; }
    [field: Tooltip("Multiplies the generator's wall height along this path and in its room: tall for canyons, low for open plains.")]
    [field: SerializeField, Range(0.25f, 4f)] public float WallHeightMultiplier { get; private set; } = 1f;

    [field: Header("Pools")]
    [field: Tooltip("Pools of liquid (water, lava, acid...) lying in the path, per 100 m of path; 0 for none.")]
    [field: SerializeField, Min(0)] public float PoolsPer100m { get; private set; }
    [field: SerializeField, Min(0.5f)] public float PoolRadiusMin { get; private set; } = 2f;
    [field: SerializeField, Min(0.5f)] public float PoolRadiusMax { get; private set; } = 4f;
    [field: Tooltip("How deep a pool's bowl is dug into the path, in metres.")]
    [field: SerializeField, Min(0.1f)] public float PoolDepth { get; private set; } = 0.5f;
    [field: SerializeField] public Color PoolColor { get; private set; } = new(0.15f, 0.35f, 0.6f);
    [field: Tooltip("How brightly the liquid glows (lava, radiation); 0 does not glow.")]
    [field: SerializeField, Min(0)] public float PoolGlow { get; private set; }
    [field: Tooltip("Damage each second to whoever stands in a pool, of this biome's element, so affinity to it resists it; 0 is harmless.")]
    [field: SerializeField, Min(0)] public float PoolDamagePerSecond { get; private set; }

    [field: Header("Creatures")]
    [field: SerializeField] public GameObject[] Creatures { get; private set; } = new GameObject[0];
    [field: Tooltip("Percentage of this path's creatures that come purely physical, without the element.")]
    [field: SerializeField, Range(0, 100)] public int PhysicalShare { get; private set; } = 25;
    [field: SerializeField] public PhysicalType PhysicalType { get; private set; } = PhysicalType.Bludgeoning;

    [field: Header("Room")]
    [field: Tooltip("Handwritten notes lying about this element's room, one for each.")]
    [field: SerializeField, TextArea(3, 10)] public string[] Notes { get; private set; } = new string[0];

    [field: Header("Villagers")]
    [field: Tooltip("What villagers say of this element in the villages its path leaves from. Each villager there says one line, dealt from these, the lore of the village's other paths and its village's own lines (Lore asset, Villager Lines).")]
    [field: SerializeField, TextArea(2, 6)] public string[] VillagerLore { get; private set; } = new string[0];

    private Texture2D groundRamp;

    /// <summary>The Ground Gradient as a ramp texture for the ground material, made once and kept up to date with it.</summary>
    public Texture2D GroundRamp => groundRamp != null ? groundRamp : groundRamp = GradientRamp.Create($"GroundRamp_{Element}", GroundGradient, Color.gray);

    private void OnValidate()
    {
        PoolRadiusMax = Mathf.Max(PoolRadiusMax, PoolRadiusMin);
        // Floors already built take the edited colours at once.
        if (groundRamp != null) GradientRamp.Fill(groundRamp, GroundGradient, Color.gray);
    }

    private void OnDisable() => GradientRamp.Destroy(groundRamp);
}
