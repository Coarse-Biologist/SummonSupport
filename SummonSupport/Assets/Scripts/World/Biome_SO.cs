using System;
using UnityEngine;

/// <summary>
/// The terrain of one element's path and room: how it is coloured and shaped, what stands along it, what pools lie in
/// it, what fog and particles drift in it (<see cref="PathEffects"/>), which creatures march down it and how many of them come without an element, its room's lore, and the villagers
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

    [field: Header("Path fog")]
    [field: Tooltip("Fog lying in the path, between its walls, from the village's edge to the room. Edits show at once on paths already built.")]
    [field: SerializeField] public bool PathFog { get; private set; }
    [field: Tooltip("A SummonSupport/PathFog material (PathFog); it holds only the noise, every biome can share one.")]
    [field: SerializeField] public Material FogMaterial { get; private set; }
    [field: Tooltip("The fog's colour in daylight; it darkens with the sky. Its alpha thins it.")]
    [field: SerializeField] public Color FogColor { get; private set; } = new(0.75f, 0.8f, 0.85f);
    [field: Tooltip("How thick the fog is at the floor. 0.2 is a haze, 1 hides the floor.")]
    [field: SerializeField, Range(0f, 3f)] public float FogDensity { get; private set; } = 0.4f;
    [field: Tooltip("How high the fog reaches above the floor, in metres; it thins upwards. A creature is about 2 m tall.")]
    [field: SerializeField, Range(0.2f, 5f)] public float FogHeight { get; private set; } = 1.5f;
    [field: Tooltip("The most the fog ever hides, however thick: lower it to keep creatures readable.")]
    [field: SerializeField, Range(0f, 1f)] public float FogMaxOpacity { get; private set; } = 0.6f;
    [field: Tooltip("How far in from the walls the fog fades, as a share of the way to the path's middle.")]
    [field: SerializeField, Range(0f, 1f)] public float FogEdgeFade { get; private set; } = 0.4f;
    [field: Tooltip("0 is an even blanket; 1 breaks into separate drifting patches.")]
    [field: SerializeField, Range(0f, 1f)] public float FogPatchiness { get; private set; } = 0.6f;
    [field: Tooltip("Size of the fog's patches, in metres.")]
    [field: SerializeField, Range(1f, 30f)] public float FogPatchSize { get; private set; } = 6f;
    [field: Tooltip("How fast the patches drift, in metres per second.")]
    [field: SerializeField, Range(0f, 5f)] public float FogDriftSpeed { get; private set; } = 0.4f;
    [field: Tooltip("Light the fog gives off itself, in its own colour; above 0 it also shows at night (lava, radiation).")]
    [field: SerializeField, Range(0f, 3f)] public float FogGlow { get; private set; }

    [field: Header("Path high fog")]
    [field: Tooltip("Fog that fills the path from its floor to far above the walls, so players walk inside it. Works with or without the Path Fog, which lies low on the floor. Edits show at once on paths already built.")]
    [field: SerializeField] public bool HighFog { get; private set; }
    [field: Tooltip("A SummonSupport/PathHighFog material (PathHighFog), shared by every biome; its Steps set how smooth the fog is and what it costs.")]
    [field: SerializeField] public Material HighFogMaterial { get; private set; }
    [field: Tooltip("The fog's colour in daylight; it darkens with the sky. Its alpha thins it.")]
    [field: SerializeField] public Color HighFogColor { get; private set; } = new(0.75f, 0.8f, 0.85f);
    [field: Tooltip("How thick the fog is at the floor. 0.02 is a haze; 0.1 hides what is 30 m away.")]
    [field: SerializeField, Range(0f, 0.5f)] public float HighFogDensity { get; private set; } = 0.05f;
    [field: Tooltip("How high the fog reaches above the floor, in metres. Walls are about 4 m high, the camera up to 6.")]
    [field: SerializeField, Range(2f, 50f)] public float HighFogHeight { get; private set; } = 15f;
    [field: Tooltip("How quickly the fog thins upwards: 0 is as thick at its top as at the floor, 1 lies mostly near the floor.")]
    [field: SerializeField, Range(0f, 1f)] public float HighFogThinning { get; private set; } = 0.35f;
    [field: Tooltip("The most the fog ever hides, however far one looks through it: lower it to keep creatures readable.")]
    [field: SerializeField, Range(0f, 1f)] public float HighFogMaxOpacity { get; private set; } = 0.7f;
    [field: Tooltip("Clear air round the camera, in metres: the fog sets in over this distance. The player stands about 10 m from the camera.")]
    [field: SerializeField, Range(0f, 40f)] public float HighFogClearDistance { get; private set; } = 14f;
    [field: Tooltip("How far in from the walls the fog fades, as a share of the way to the path's middle.")]
    [field: SerializeField, Range(0f, 1f)] public float HighFogEdgeFade { get; private set; } = 0.4f;
    [field: Tooltip("Over how many metres from the village's edge the fog sets in.")]
    [field: SerializeField, Range(1f, 100f)] public float HighFogVillageFade { get; private set; } = 30f;
    [field: Tooltip("0 is an even haze; 1 breaks into separate drifting banks.")]
    [field: SerializeField, Range(0f, 1f)] public float HighFogPatchiness { get; private set; } = 0.4f;
    [field: Tooltip("Size of the fog's banks, in metres.")]
    [field: SerializeField, Range(2f, 60f)] public float HighFogPatchSize { get; private set; } = 12f;
    [field: Tooltip("How fast the banks drift, in metres per second.")]
    [field: SerializeField, Range(0f, 8f)] public float HighFogDriftSpeed { get; private set; } = 0.6f;
    [field: Tooltip("How strongly the sky and the sun or moon light the fog: raise it for pale mist that stands out from the dark ground. It still darkens at night, and never gets brighter than its colour.")]
    [field: SerializeField, Range(0f, 5f)] public float HighFogBrightness { get; private set; } = 2.2f;
    [field: Tooltip("Light the fog gives off itself, in its own colour; above 0 it also shows at night (lava, radiation).")]
    [field: SerializeField, Range(0f, 3f)] public float HighFogGlow { get; private set; }

    [field: Header("Path particles")]
    [field: Tooltip("Small particles drifting about in the path: snow, embers, spores. Edits show at once on paths already built.")]
    [field: SerializeField] public bool PathParticles { get; private set; }
    [field: Tooltip("A SummonSupport/PathParticles material. Biomes can share one (PathParticles); give a biome its own to put a texture on its particles.")]
    [field: SerializeField] public Material ParticleMaterial { get; private set; }
    [field: SerializeField] public PathParticleShape ParticleShape { get; private set; } = PathParticleShape.SoftDot;
    [field: Tooltip("Each particle has a colour between this and Color B. Alpha is its opacity.")]
    [field: SerializeField] public Color ParticleColorA { get; private set; } = Color.white;
    [field: SerializeField] public Color ParticleColorB { get; private set; } = Color.white;
    [field: Tooltip("Light the particles give off themselves, in their own colour: 0 is lit by the sky only; above 1 they bloom (embers, sparks).")]
    [field: SerializeField, Range(0f, 8f)] public float ParticleGlow { get; private set; }
    [field: Tooltip("Particles per 100 square metres of path. A path never has more than 4000.")]
    [field: SerializeField, Range(0f, 100f)] public float ParticlesPer100m2 { get; private set; } = 20f;
    [field: Tooltip("Size of the smallest particle, in metres.")]
    [field: SerializeField, Range(0.01f, 1f)] public float ParticleSizeMin { get; private set; } = 0.05f;
    [field: Tooltip("Size of the largest particle, in metres.")]
    [field: SerializeField, Range(0.01f, 1f)] public float ParticleSizeMax { get; private set; } = 0.12f;
    [field: Tooltip("Up to how high above the floor particles float, in metres.")]
    [field: SerializeField, Range(0.2f, 10f)] public float ParticleHeight { get; private set; } = 3f;
    [field: Tooltip("Seconds from a particle's fading in to its fading out.")]
    [field: SerializeField, Range(0.5f, 20f)] public float ParticleLifetime { get; private set; } = 6f;
    [field: Tooltip("How fast particles rise (or, below 0, fall), in metres per second.")]
    [field: SerializeField, Range(-3f, 3f)] public float ParticleRiseSpeed { get; private set; } = 0.15f;
    [field: Tooltip("How fast particles are blown along the path towards the room (below 0, towards the village), in metres per second.")]
    [field: SerializeField, Range(-5f, 5f)] public float ParticleDriftSpeed { get; private set; }
    [field: Tooltip("How far particles sway from side to side, in metres. They keep this much clearer of the walls.")]
    [field: SerializeField, Range(0f, 3f)] public float ParticleSway { get; private set; } = 0.4f;
    [field: Tooltip("How much particles flicker: 0 steady, 1 on and off.")]
    [field: SerializeField, Range(0f, 1f)] public float ParticleTwinkle { get; private set; }

    [field: Header("Creatures")]
    [field: SerializeField] public GameObject[] Creatures { get; private set; } = new GameObject[0];
    [field: Tooltip("Percentage of this path's creatures that come purely physical, without the element.")]
    [field: SerializeField, Range(0, 100)] public int PhysicalShare { get; private set; } = 25;
    [field: SerializeField] public PhysicalType PhysicalType { get; private set; } = PhysicalType.Bludgeoning;

    [field: Header("Room")]
    [field: Tooltip("Handwritten notes lying about this element's room, one for each. Write only the lore: the game adds what a note teaches, if it does (in purple, e.g. \"You can now craft Aura abilities.\") after it.")]
    [field: SerializeField, TextArea(3, 10)] public string[] Notes { get; private set; } = new string[0];

    [field: Header("Village")]
    [field: Tooltip("Handwritten notes lying about the village this element's path leaves from, one for each, besides the village's own (Lore asset). Write only the lore, as for the room's.")]
    [field: SerializeField, TextArea(3, 10)] public string[] VillageNotes { get; private set; } = new string[0];

    [field: Header("Villagers")]
    [field: Tooltip("What villagers say of this element, and only that, in the villages its path leaves from. Each villager there says one line, dealt from these, the lore of the village's other paths and the Lore asset's lines (its village's Villager Lines, and Any Village Lines for all else).")]
    [field: SerializeField, TextArea(2, 6)] public string[] VillagerLore { get; private set; } = new string[0];

    private Texture2D groundRamp;

    /// <summary>The Ground Gradient as a ramp texture for the ground material, made once and kept up to date with it.</summary>
    public Texture2D GroundRamp => groundRamp != null ? groundRamp : groundRamp = GradientRamp.Create($"GroundRamp_{Element}", GroundGradient, Color.gray);

#if UNITY_EDITOR
    /// <summary>Raised when the biome is edited in the inspector, for the path effects already built from it (<see cref="PathEffects"/>).</summary>
    public event Action Edited;
#endif

    private void OnValidate()
    {
        PoolRadiusMax = Mathf.Max(PoolRadiusMax, PoolRadiusMin);
        ParticleSizeMax = Mathf.Max(ParticleSizeMax, ParticleSizeMin);
#if UNITY_EDITOR
        Edited?.Invoke();
#endif
        // Floors already built take the edited colours at once.
        if (groundRamp != null) GradientRamp.Fill(groundRamp, GroundGradient, Color.gray);
    }

    private void OnDisable() => GradientRamp.Destroy(groundRamp);
}

public enum PathParticleShape
{
    SoftDot,
    Square,
    Star,
    /// <summary>Long and thin, upright.</summary>
    Streak,
}
