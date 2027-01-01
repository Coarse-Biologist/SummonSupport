using System;
using System.Collections;
using System.Collections.Generic;
using SummonSupportEvents;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// Builds the world: a chain of villages, each with its elemental paths ending in locked rooms, laid out by
/// <see cref="WorldLayout"/> from a seed. A new seed is drawn for each game, unless a fixed seed is set to
/// reproduce one world.
///
/// Every machine builds the ground, walls, props and handwritten notes itself from the seed (online, the host shares
/// it), so none of that crosses the network and a player who joins later builds the same world. The host alone
/// then builds the NavMesh, spawns what is shared (the rooms' doors and chests, the village's gates, guards, cottages
/// and villagers, and the boss in the arena behind its gate), keeps the village's live state (<see cref="Village"/>)
/// and starts the village's storms.
///
/// Behind each village's gate lies its boss arena, with one of <see cref="bossPrefabs"/> in it, picked by the seed
/// (a boss of one of the village's elements if there is one). The arena is of the boss's biome, with pools of its
/// element, and its own gate on its far side opens when the boss is defeated.
///
/// Only the village the party is in is built at first. When the whole party gathers behind the arena's open gate (or
/// the way back), the host
/// sends it to the next village (or back to the previous one): every machine shows the loading screen, builds the
/// village if it has not yet, hides the one left and moves its own player there. Villages left stay built, hidden,
/// up to <see cref="villagesKeptBuilt"/>; their doors, gates, chests, guards, cottages and villagers stay spawned, so
/// they keep their state (the guards asleep at their posts, the villagers at home).
///
/// <see cref="WorldTerrain"/> works out the ground from the layout: a grid of cells, each empty or belonging to the
/// village, a path or a room, with the height of every corner. Each region becomes one ground mesh coloured by its
/// element's biome's Ground Gradient (the village's by Village Ground Gradient), spread over it in patches by the
/// ground material, walls of varying height stand wherever a region meets the outside, climbing paths rise into
/// mountains, pools of liquid lie in the paths whose biomes have them, and fog and particles drift in them
/// (<see cref="PathEffects"/>).
///
/// In the editor, the component's context menu builds a preview of the static world (ground, walls, props, room
/// furniture) without entering play mode; the preview is never saved into the scene.
/// </summary>
[DefaultExecutionOrder(-100)] // generates in Awake, before the offline player is placed (SetupManager)
public class WorldGenerator : NetworkBehaviour
{
    // As Map1's floor: abilities pass over the ground.
    private const string GroundLayer = "AbilityIgnore";
    private const int PoolSides = 20;
    private const float GatherCheckInterval = 0.25f;
    private const float ArrivalInset = 6f;    // how far inside the village's edge the party arrives
    private const float ArrivalSpacing = 2.5f; // between players arriving together
    private const int VillageSeedStep = 1000003;

    [Header("Testing")]
    [Tooltip("Build only a flat, walled plane with the first village's guards, cottages and villagers on it: no paths, rooms, mountains, props, boss arena, gates or storms. For quick playtesting without the large map.")]
    [SerializeField] private bool flatPlaneOnly;
    [Tooltip("Side of the flat test plane, in metres.")]
    [SerializeField, Min(10)] private float flatPlaneSize = 120f;
    [Tooltip("Height of the low wall round the flat test plane, in metres (0: none, and you can walk off the edge).")]
    [SerializeField, Min(0)] private float flatPlaneWallHeight = 1.5f;

    [Header("Seed")]
    [Tooltip("Off: a new world for each game. On: always the world of Fixed Seed, to reproduce or test one world. A world's seed is in the name of its root object.")]
    [SerializeField] private bool useFixedSeed;
    [SerializeField] private int fixedSeed;

    [Tooltip("The layout: villages, paths, rooms and where storms gather.")]
    [SerializeField] private WorldShape shape = new();

    [Header("Grid and walls")]
    [Tooltip("Side of a ground cell, in metres. Smaller cells follow the curves more closely but build more geometry.")]
    [SerializeField, Range(0.25f, 2f)] private float cellSize = 1f;
    [Tooltip("Average height of the walls around the village, paths and rooms, in metres; each biome multiplies it.")]
    [SerializeField, Min(0.5f)] private float wallHeight = 4f;
    [Tooltip("How far walls rise above or sink below their average height along their length, in metres.")]
    [SerializeField, Min(0)] private float wallHeightVariation = 1.5f;
    [Tooltip("How quickly wall heights change along a wall: rises and dips per metre. Small values give long, gentle waves.")]
    [SerializeField, Range(0.01f, 0.5f)] private float wallVariationScale = 0.08f;
    [Tooltip("Outside ground beyond the outermost props, in metres.")]
    [SerializeField, Min(0)] private float outsideMargin = 5f;
    [Tooltip("The longest level stretch of ground built as one quad, in metres; physics handles very large triangles poorly.")]
    [SerializeField, Range(10f, 400f)] private float outsideTileSize = 100f;

    [Header("Look")]
    [Tooltip("A SummonSupport/GradientGround material: each region shows its own gradient with it (a biome's Ground Gradient, or the village's). How large the patches are and how bright the ground is are set on the material, for every region.")]
    [SerializeField] private Material groundMaterial;
    [Tooltip("A URP Lit material; each region tints it with its colour.")]
    [SerializeField] private Material wallMaterial;
    [Tooltip("A URP Lit material with emission on: each pool tints it, and makes it glow, with its biome's Pool Color and Pool Glow.")]
    [SerializeField] private Material liquidMaterial;
    [Tooltip("Metres one repeat of a ground or wall texture covers (the material's own tiling multiplies this).")]
    [SerializeField, Min(0.1f)] private float textureTileMetres = 4f;
    [Tooltip("The colours of the village clearing's floor (and the flat test plane's); also the boss arena's, without a boss.")]
    [SerializeField] private Gradient villageGroundGradient = GroundGradient(new Color(0.16f, 0.2f, 0.11f), new Color(0.22f, 0.24f, 0.13f), new Color(0.25f, 0.2f, 0.13f), new Color(0.19f, 0.15f, 0.1f));
    [SerializeField] private Color villageWallColor = new(0.4f, 0.38f, 0.35f);
    [Tooltip("The colours of the ground outside the paths, under the props.")]
    [SerializeField] private Gradient outsideGroundGradient = GroundGradient(new Color(0.09f, 0.1f, 0.08f), new Color(0.13f, 0.14f, 0.11f), new Color(0.12f, 0.11f, 0.09f));
    [Tooltip("How strongly the walls take their region's colour: 0 shows the material's own colour, 1 the full tint.")]
    [SerializeField, Range(0f, 1f)] private float wallTintStrength = 1f;
    [SerializeField] private Biome_SO[] biomes = new Biome_SO[0];

    [Header("Props")]
    [Tooltip("Multiplies every biome's prop densities: along its path and over its mountain (Prop Density and Mountain Prop Density).")]
    [SerializeField, Min(0)] private float propDensityMultiplier = 1f;
    [Tooltip("Smallest random scale of a prop.")]
    [SerializeField, Min(0.1f)] private float propScaleMin = 1f;
    [Tooltip("Largest random scale of a prop.")]
    [SerializeField, Min(0.1f)] private float propScaleMax = 1f;
    [Tooltip("Least gap between a path's wall and the nearest edge of a prop, in metres.")]
    [SerializeField, Min(0)] private float propClearance = 1f;
    [Tooltip("How deep the band of props beyond the clearance is, in metres.")]
    [SerializeField, Min(0)] private float propSpread = 4f;

    [Header("Path fog and particles")]
    [Tooltip("How far from the camera the fog in the paths is drawn, in metres. What it looks like is set on each biome (Path fog, Path high fog).")]
    [SerializeField, Range(20f, 200f)] private float pathFogDistance = 90f;
    [Tooltip("How far from the camera the particles in the paths are drawn, in metres; at most as far as the fog. What they look like is set on each biome (Path particles).")]
    [SerializeField, Range(10f, 200f)] private float pathParticleDistance = 45f;

    [Header("Room and gate pieces")]
    [Tooltip("Network prefab with a DoorHandler: the rooms' doors and the village gate. Its root is its hinge, at its left edge; it is DoorWidth wide.")]
    [SerializeField] private GameObject doorPrefab;
    [Tooltip("Network prefab with a LootChest.")]
    [SerializeField] private GameObject chestPrefab;
    [Tooltip("Local prefab with a LoreNote: a handwritten note lying on the ground. They are scattered about the rooms (Biome_SO Notes), the villages and the boss arenas (Lore asset).")]
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("loreTabletPrefab")] private GameObject notePrefab;
    [Tooltip("Local prefab: the door at the back of each room that cannot be opened.")]
    [SerializeField] private GameObject sealedDoorPrefab;

    [Header("Village centre")]
    [Tooltip("Local prefab with an AlchemyBenchUI: the lab with the bench at the centre of every village, standing as the prefab is turned. Cottages and notes keep clear of it (Balance, House Ring Inset; NoteVillageCenter).")]
    [SerializeField] private GameObject benchPrefab;
    [Tooltip("Local prefab: the sign by the lab that shows which way north is, the way storms are announced from (\"Storm from the north\"). It is turned so that its arrow points north (+z).")]
    [SerializeField] private GameObject northSignPrefab;
    [Tooltip("Which way the sign's arrow points in the prefab, in degrees clockwise from its forward (blue axis) seen from above: 0 when the arrow points along forward, 90 along its right (red axis).")]
    [SerializeField, Range(-180f, 180f)] private float northSignArrowYaw;
    [Tooltip("Where the sign stands from the village centre, in metres (x east, z north).")]
    [SerializeField] private Vector2 northSignOffset = new(7f, -4.5f);
    [Tooltip("The players' cabin in the scene, its root at its door and turned to look out of it, with what belongs to it (the players' spawn point among them) as its children. Every machine stands it in the first village's clearing, out where no path or gate leaves and as far from them as it can be, with its door towards the centre.")]
    [SerializeField] private Transform startCabin;

    [Header("Village inhabitants")]
    [Tooltip("Network prefab with a GuardStats: the villages' guards. How many there are and their stats are in the balance settings (Village: guards).")]
    [SerializeField] private GameObject guardPrefab;
    [Tooltip("Network prefabs with a HouseStats and a BoxCollider footprint: the villagers' cottages, standing around each village's clearing with their door towards its centre (a prefab's door faces its forward); the seed picks one for each. How many there are and their hitpoints are in the balance settings (Village: villagers).")]
    [SerializeField] private List<GameObject> housePrefabs = new();
    [Tooltip("Network prefab with a VillagerStats: the villagers, living in the cottages. Who each is comes from the biomes' Villagers; how many there are and their stats are in the balance settings (Village: villagers).")]
    [SerializeField] private GameObject villagerPrefab;
    [Tooltip("Network prefabs with a BossStats: the bosses, one in the arena behind each village's gate. Each village's is picked by the seed, among those of the village's elements if there are any. Their stats are in the balance settings (Bosses).")]
    [SerializeField] private GameObject[] bossPrefabs = new GameObject[0];

    [Header("Travel")]
    [Tooltip("How many villages the party has left stay built, hidden, besides the one it is in. Going back to one of them is near-instant; a village beyond this is destroyed when left and rebuilt from its seed on return, behind the loading screen. Lower it to save memory on weaker machines. Doors, gates and chests keep their state either way.")]
    [SerializeField, Min(0)] private int villagesKeptBuilt = 3;

    [Header("Host")]
    [Tooltip("The NavMesh settings. Each village gets a surface of its own with these settings, on its root, built when the party first arrives.")]
    [SerializeField] private NavMeshSurface navMeshSurface;
    [SerializeField] private VillageStorms storms;

    private readonly NetworkVariable<int> sharedSeed = new();
    // The village the party is in. Only the host changes it; every machine travels there when it does.
    private readonly NetworkVariable<int> sharedVillage = new();
    // The village the host has made ready (NavMesh, shared objects, minions): clients keep the loading screen until then.
    private readonly NetworkVariable<int> sharedReadyVillage = new();

    /// <summary>The level's generator (there is one per generated level).</summary>
    public static WorldGenerator Instance { get; private set; }

    public WorldLayout Layout { get; private set; }
    /// <summary>The village this machine shows (while travelling, from the moment its new village is shown).</summary>
    public int CurrentVillage { get; private set; }
    /// <summary>Whether this machine is on its way to another village, behind the loading screen.</summary>
    public bool Travelling { get; private set; }

    /// <summary>A village built on this machine: its root holds everything built for it.</summary>
    private class VillageWorld
    {
        public VillageLayout Layout;
        public Transform Root;
        public WorldTerrain Terrain;
        public NavMeshSurface Surface; // host: made when its NavMesh is first built
        public readonly List<Mesh> Meshes = new(); // generated, so destroyed with the village
        public int LastVisit;
    }

    private readonly Dictionary<int, VillageWorld> builtVillages = new();
    // Host: each village the party has been to, with its gates and guards; kept for the whole game.
    private readonly Dictionary<int, Village> villages = new();
    private int visitCount;
    private float nextGatherCheck;
    private int shownGatherNotice = -1; // the village whose gathering notice the local player was last shown, while standing in a gateway
    private static readonly List<PlayerStats> partyBuffer = new();

    private Texture2D villageGroundRamp;
    private Texture2D outsideGroundRamp;
    private readonly Dictionary<Element, Biome_SO> biomeByElement = new();
    private readonly Dictionary<GameObject, float> propRadius = new();

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    // Before anything starts (the player, their minions), so the NavMesh is there for them.
    private void Awake()
    {
        Instance = this;
        if (!NetworkSession.IsOnline) Generate(SeedForNewWorld());
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) sharedSeed.Value = SeedForNewWorld();
        sharedVillage.OnValueChanged += OnSharedVillageChanged;
        Generate(sharedSeed.Value);
    }

    public override void OnNetworkDespawn() => sharedVillage.OnValueChanged -= OnSharedVillageChanged;

    private int SeedForNewWorld() => useFixedSeed ? fixedSeed : new System.Random().Next();

    private void OnValidate()
    {
        shape.Validate();
        propScaleMax = Mathf.Max(propScaleMax, propScaleMin);
        // The door's passage and the gate's alcove need at least two cells across.
        cellSize = Mathf.Min(cellSize, shape.DoorWidth * 0.5f);
        // Floors already built take the edited colours at once.
        if (villageGroundRamp != null) GradientRamp.Fill(villageGroundRamp, villageGroundGradient, Color.gray);
        if (outsideGroundRamp != null) GradientRamp.Fill(outsideGroundRamp, outsideGroundGradient, Color.gray);
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        DestroyGroundRamps();
        base.OnDestroy();
    }

    // The village the party is in (the first, or for a player who joins later, wherever the party is), built at once.
    private void Generate(int seed)
    {
        if (Layout != null) return;
        LayOut(seed);
        CurrentVillage = NetworkSession.IsOnline ? sharedVillage.Value : 0;
        VillageWorld village = BuildNow(CurrentVillage);
        village.LastVisit = ++visitCount;
        if (!NetworkSession.IsAuthority) return;
        AddNavMeshSurface(village).BuildNavMesh();
        StartCoroutine(SetUpSharedAfterSpawn(village));
    }

    private void LayOut(int seed)
    {
        biomeByElement.Clear();
        foreach (Biome_SO biome in biomes) biomeByElement[biome.Element] = biome;
        Layout = new WorldLayout(seed, transform.position, shape);
    }

    // Each village has its own seed, so it is the same world however often, and in whatever order, it is built.
    private int VillageSeed(int index) => unchecked(Layout.Seed + index * VillageSeedStep);

    private VillageWorld BuildNow(int index)
    {
        IEnumerator build = BuildVillage(index, null);
        while (build.MoveNext()) { }
        return builtVillages[index];
    }

    /// <summary>
    /// What every machine builds itself from the seed: ground, walls, props, room furniture and the village centre's
    /// bench and north sign. One step per frame
    /// when run as a coroutine, so the loading screen keeps drawing; <paramref name="progress"/> hears how far it is.
    /// </summary>
    private IEnumerator BuildVillage(int index, Action<float> progress)
    {
        float started = Time.realtimeSinceStartup;
        int seed = VillageSeed(index);
        VillageWorld village = new() { Layout = Layout.Villages[index] };
        village.Root = new GameObject($"Village {index + 1} (seed {Layout.Seed})").transform;
        village.Root.SetParent(transform, true);
        builtVillages[index] = village;

        if (flatPlaneOnly)
        {
            BuildFlatPlane(village);
            PlaceVillageFurniture(village);
            PlaceNotes(village);
            progress?.Invoke(1f);
            Debug.Log($"[World] built the flat test plane ({flatPlaneSize:F0} m) for village {index + 1}.");
            yield break;
        }

        int steps = 4 + village.Layout.Paths.Count, step = 0;
        float margin = shape.PathWidthMax + shape.RoomSize + propClearance + propSpread + outsideMargin;
        village.Terrain = new WorldTerrain(village.Layout, shape, BiomeFor, BossElement(index), cellSize, margin, transform.position, seed);
        progress?.Invoke(++step / (float)steps);
        yield return null;
        BuildGround(village);
        progress?.Invoke(++step / (float)steps);
        yield return null;
        BuildPools(village);
        BuildPathEffects(village);
        progress?.Invoke(++step / (float)steps);
        yield return null;
        System.Random propRandom = new(seed);
        for (int p = 0; p < village.Layout.Paths.Count; p++)
        {
            PlaceProps(village, village.Layout.Paths[p], p, propRandom);
            progress?.Invoke(++step / (float)steps);
            yield return null;
        }
        PlaceMountainProps(village, propRandom);
        PlaceRoomFurniture(village);
        PlaceVillageFurniture(village);
        PlaceNotes(village);
        progress?.Invoke(1f);

        int vertices = 0;
        foreach (Mesh mesh in village.Meshes) vertices += mesh.vertexCount;
        Debug.Log($"[World] built village {index + 1} in {(Time.realtimeSinceStartup - started) * 1000f:F0} ms: {village.Meshes.Count} ground meshes ({vertices} vertices), {village.Root.GetComponentsInChildren<Transform>(true).Length} objects.");
    }

    // Destroys what was built for a village; it can be built again from its seed. Its shared objects are left as they are.
    private void DestroyVillage(int index)
    {
        VillageWorld village = builtVillages[index];
        builtVillages.Remove(index);
        foreach (Mesh mesh in village.Meshes) Destroy(mesh);
        if (village.Surface != null && village.Surface.navMeshData != null) Destroy(village.Surface.navMeshData);
        Destroy(village.Root.gameObject);
        Debug.Log($"[World] destroyed village {index + 1}; it is rebuilt from its seed if the party returns.");
    }

#if UNITY_EDITOR
    [ContextMenu("Regenerate preview")]
    private void RegeneratePreview()
    {
        ClearPreview();
        LayOut(SeedForNewWorld());
        VillageWorld village = BuildNow(0);
        // Never saved into the scene; the meshes too, as they are not assets (nor are the ground ramps, GradientRamp).
        foreach (Transform part in village.Root.GetComponentsInChildren<Transform>(true)) part.gameObject.hideFlags = HideFlags.DontSave;
        foreach (Mesh mesh in village.Meshes) mesh.hideFlags = HideFlags.DontSave;
        UnityEditor.EditorApplication.playModeStateChanged += ClearPreviewBeforePlay;
        Debug.Log($"World preview built with seed {Layout.Seed}.", this);
    }

    [ContextMenu("Clear preview")]
    private void ClearPreview()
    {
        UnityEditor.EditorApplication.playModeStateChanged -= ClearPreviewBeforePlay;
        Layout = null;
        builtVillages.Clear();
        DestroyGroundRamps();
        // Found by their flag, so a preview survives losing its reference when scripts recompile. Only the generated
        // meshes go: props and furniture show assets (some built in, like the notes' cube, which have the flag too).
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if ((child.hideFlags & HideFlags.DontSave) == 0) continue;
            foreach (PathEffects effects in child.GetComponentsInChildren<PathEffects>(true)) effects.DestroyGenerated();
            foreach (MeshFilter filter in child.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null && (filter.sharedMesh.hideFlags & HideFlags.DontSave) != 0 && !UnityEditor.EditorUtility.IsPersistent(filter.sharedMesh))
                    DestroyImmediate(filter.sharedMesh);
            DestroyImmediate(child);
        }
    }

    private void ClearPreviewBeforePlay(UnityEditor.PlayModeStateChange change)
    {
        if (change == UnityEditor.PlayModeStateChange.ExitingEditMode && this != null) ClearPreview();
    }
#endif

    #region Ground
    private void BuildGround(VillageWorld world)
    {
        WorldTerrain terrain = world.Terrain;
        VillageLayout village = world.Layout;
        int regionCount = terrain.RegionCount;
        MeshBuilder[] grounds = new MeshBuilder[regionCount];
        MeshBuilder[] walls = new MeshBuilder[regionCount];
        for (int r = WorldTerrain.VillageCell; r < regionCount; r++)
        {
            grounds[r] = new MeshBuilder(textureTileMetres);
            walls[r] = new MeshBuilder(textureTileMetres);
        }
        MeshBuilder outside = new(textureTileMetres);
        MeshBuilder[] hills = new MeshBuilder[village.Paths.Count];
        MeshBuilder barrier = new();

        int width = terrain.Width, depth = terrain.Depth;
        for (int z = 0; z < depth; z++)
        {
            // Ground: a level run of cells of the same region along x is one quad; a sloping cell is its own quad.
            int x = 0;
            while (x < width)
            {
                int region = terrain.Cell(x, z);
                bool outsideCell = region == WorldTerrain.EmptyCell;
                if (!IsLevel(terrain, x, z, outsideCell, out float height))
                {
                    MeshBuilder target = outsideCell ? Hill(terrain, hills, x, z) : grounds[region];
                    target.AddQuad(terrain.Corner(x, z, outsideCell), terrain.Corner(x, z + 1, outsideCell), terrain.Corner(x + 1, z + 1, outsideCell), terrain.Corner(x + 1, z, outsideCell));
                    x++;
                    continue;
                }
                int start = x;
                int maxRun = Mathf.Max(1, Mathf.FloorToInt(outsideTileSize / cellSize));
                x++;
                while (x < width && x - start < maxRun && terrain.Cell(x, z) == region && IsLevel(terrain, x, z, outsideCell, out float next) && next == height) x++;
                Vector3 corner = terrain.Corner(start, z, outsideCell);
                (outsideCell ? outside : grounds[region]).AddGroundQuad(corner, (x - start) * cellSize, cellSize);
            }
            // Walls: wherever a region's cell meets the outside.
            for (x = 0; x < width; x++)
            {
                int region = terrain.Cell(x, z);
                if (region == WorldTerrain.EmptyCell) continue;
                if (x == 0 || terrain.Cell(x - 1, z) == WorldTerrain.EmptyCell) AddWall(terrain, walls[region], barrier, region, x, z, x, z + 1);
                if (x == width - 1 || terrain.Cell(x + 1, z) == WorldTerrain.EmptyCell) AddWall(terrain, walls[region], barrier, region, x + 1, z, x + 1, z + 1);
                if (z == 0 || terrain.Cell(x, z - 1) == WorldTerrain.EmptyCell) AddWall(terrain, walls[region], barrier, region, x, z, x + 1, z);
                if (z == depth - 1 || terrain.Cell(x, z + 1) == WorldTerrain.EmptyCell) AddWall(terrain, walls[region], barrier, region, x, z + 1, x + 1, z + 1);
            }
        }

        foreach (PathLayout path in village.Paths) AddBarrierAboveDoor(world, barrier, terrain.DoorCenter(path.DoorPosition, path.DoorFacing), path.DoorFacing);
        void AboveGate(Vector3 edge, int direction) => AddBarrierAboveDoor(world, barrier, terrain.GateDoorCenter(edge, direction), WorldLayout.DirectionVector(direction));
        AboveGate(village.GatePosition, village.GateDirection);
        if (village.HasWayBack) AboveGate(village.EntryPosition, village.EntryDirection);
        if (village.HasArenaExit) AboveGate(village.ArenaExitPosition, village.GateDirection);
        AddBarrier(world, barrier);

        int groundLayer = LayerMask.NameToLayer(GroundLayer);
        AddRegionObject(world, "Outside", outside, groundMaterial, Color.white, groundLayer, OutsideGroundRamp);
        AddRegionObject(world, "Village ground", grounds[WorldTerrain.VillageCell], groundMaterial, Color.white, groundLayer, VillageGroundRamp);
        AddRegionObject(world, "Village walls", walls[WorldTerrain.VillageCell], wallMaterial, Tint(villageWallColor, wallTintStrength), 0);
        for (int p = 0; p < village.Paths.Count; p++)
        {
            Biome_SO biome = BiomeFor(village.Paths[p].Element);
            foreach (int region in new[] { terrain.PathRegion(p), terrain.RoomRegion(p) })
            {
                string place = region == terrain.PathRegion(p) ? "path" : "room";
                AddRegionObject(world, $"{biome.Element} {place} ground", grounds[region], groundMaterial, Color.white, groundLayer, biome.GroundRamp);
                AddRegionObject(world, $"{biome.Element} {place} walls", walls[region], wallMaterial, Tint(biome.WallColor, wallTintStrength), 0);
            }
            if (hills[p] != null) AddRegionObject(world, $"{biome.Element} mountain", hills[p], groundMaterial, biome.MountainColor, groundLayer, biome.GroundRamp);
        }
        // The arena takes its boss's biome; without a boss, the village's look.
        Biome_SO arenaBiome = ArenaBiome(terrain);
        AddRegionObject(world, "Arena ground", grounds[terrain.ArenaRegion], groundMaterial, Color.white, groundLayer, arenaBiome != null ? arenaBiome.GroundRamp : VillageGroundRamp);
        AddRegionObject(world, "Arena walls", walls[terrain.ArenaRegion], wallMaterial, Tint(arenaBiome != null ? arenaBiome.WallColor : villageWallColor, wallTintStrength), 0);
    }

    private Texture2D VillageGroundRamp => villageGroundRamp != null ? villageGroundRamp : villageGroundRamp = GradientRamp.Create("GroundRamp_Village", villageGroundGradient, Color.gray);
    private Texture2D OutsideGroundRamp => outsideGroundRamp != null ? outsideGroundRamp : outsideGroundRamp = GradientRamp.Create("GroundRamp_Outside", outsideGroundGradient, Color.gray);

    private void DestroyGroundRamps()
    {
        GradientRamp.Destroy(villageGroundRamp);
        GradientRamp.Destroy(outsideGroundRamp);
    }

    // A ground gradient of these colours, evenly spaced: the defaults of the village's and the outside's.
    private static Gradient GroundGradient(params Color[] colors)
    {
        GradientColorKey[] keys = new GradientColorKey[colors.Length];
        for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], colors.Length > 1 ? i / (colors.Length - 1f) : 0f);
        Gradient gradient = new();
        gradient.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return gradient;
    }

    // The flat test plane: one square of village ground round the village's centre, with a low wall round it.
    private void BuildFlatPlane(VillageWorld world)
    {
        Vector3 center = world.Layout.Center;
        float half = flatPlaneSize * 0.5f;
        MeshBuilder ground = new(textureTileMetres);
        ground.AddGroundQuad(new Vector3(center.x - half, center.y, center.z - half), flatPlaneSize, flatPlaneSize);
        AddRegionObject(world, "Village ground", ground, groundMaterial, Color.white, LayerMask.NameToLayer(GroundLayer), VillageGroundRamp);
        if (flatPlaneWallHeight <= 0f) return;

        MeshBuilder walls = new(textureTileMetres), barrier = new();
        Vector3 up = Vector3.up * flatPlaneWallHeight, above = up + Vector3.up * BarrierHeight;
        Vector3[] corners =
        {
            new(center.x - half, center.y, center.z - half), new(center.x - half, center.y, center.z + half),
            new(center.x + half, center.y, center.z + half), new(center.x + half, center.y, center.z - half),
        };
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 from = corners[i], to = corners[(i + 1) % corners.Length];
            walls.AddWall(from, from + up, to + up, to);
            barrier.AddWall(from + up, from + above, to + above, to + up);
        }
        AddBarrier(world, barrier);
        AddRegionObject(world, "Plane walls", walls, wallMaterial, Tint(villageWallColor, wallTintStrength), 0);
    }

    private Biome_SO ArenaBiome(WorldTerrain terrain) => terrain.ArenaElement != Element.None ? BiomeFor(terrain.ArenaElement) : null;

    // Whether a cell's four corners stand at one height (of its region's ground, or of the outside), and which.
    private static bool IsLevel(WorldTerrain terrain, int x, int z, bool outside, out float height)
    {
        height = outside ? terrain.OutsideHeight(x, z) : terrain.GroundHeight(x, z);
        return outside
            ? terrain.OutsideHeight(x + 1, z) == height && terrain.OutsideHeight(x, z + 1) == height && terrain.OutsideHeight(x + 1, z + 1) == height
            : terrain.GroundHeight(x + 1, z) == height && terrain.GroundHeight(x, z + 1) == height && terrain.GroundHeight(x + 1, z + 1) == height;
    }

    // The mesh of the mountain an outside cell's slope belongs to.
    private MeshBuilder Hill(WorldTerrain terrain, MeshBuilder[] hills, int x, int z)
    {
        int owner = Mathf.Max(Mathf.Max(terrain.HillOwner(x, z), terrain.HillOwner(x + 1, z)), Mathf.Max(terrain.HillOwner(x, z + 1), terrain.HillOwner(x + 1, z + 1)));
        return hills[owner] ??= new MeshBuilder(textureTileMetres);
    }

    // A wall along one cell edge, from corner a to corner b. It reaches from the lower of the region's ground and the
    // outside up to its own height above the ground, or to the outside ground where a mountain stands higher.
    private void AddWall(WorldTerrain terrain, MeshBuilder walls, MeshBuilder barrier, int region, int ax, int az, int bx, int bz)
    {
        Vector3 a = terrain.Corner(ax, az, false), b = terrain.Corner(bx, bz, false);
        float aOutside = terrain.OutsideHeight(ax, az) + terrain.Origin.y, bOutside = terrain.OutsideHeight(bx, bz) + terrain.Origin.y;
        float multiplier = region == WorldTerrain.VillageCell ? 1f
            : region == terrain.ArenaRegion ? ArenaBiome(terrain)?.WallHeightMultiplier ?? 1f
            : BiomeFor(terrain.Village.Paths[terrain.PathOf(region)].Element).WallHeightMultiplier;
        Vector3 aTop = new(a.x, Mathf.Max(a.y + WallHeightAt(terrain, a, multiplier), aOutside), a.z), bTop = new(b.x, Mathf.Max(b.y + WallHeightAt(terrain, b, multiplier), bOutside), b.z);
        walls.AddWall(new Vector3(a.x, Mathf.Min(a.y, aOutside), a.z), aTop, bTop, new Vector3(b.x, Mathf.Min(b.y, bOutside), b.z));
        barrier.AddWall(aTop, aTop + Vector3.up * BarrierHeight, bTop + Vector3.up * BarrierHeight, bTop);
    }

    private const float BarrierHeight = 12f; // above the walls: more than any player can jump
    private const float DoorHeight = 3f; // the door prefab's

    // The gap above a door, which a player could jump through while it is locked.
    private void AddBarrierAboveDoor(VillageWorld world, MeshBuilder barrier, Vector3 doorCenter, Vector3 through)
    {
        Vector3 top = OnGround(world, doorCenter) + Vector3.up * DoorHeight;
        Vector3 side = new Vector3(through.z, 0f, -through.x) * (shape.DoorWidth * 0.5f);
        barrier.AddWall(top - side, top - side + Vector3.up * BarrierHeight, top + side + Vector3.up * BarrierHeight, top + side);
    }

    // Keeps players who jump higher than the walls (FlyingDashAbility) on the map. Nothing else touches it or sees it.
    private static void AddBarrier(VillageWorld world, MeshBuilder builder)
    {
        GameObject barrier = new("Barrier above the walls") { layer = LayerMask.NameToLayer("Ignore Raycast") };
        barrier.transform.SetParent(world.Root, false);
        Mesh mesh = builder.ToMesh(barrier.name);
        world.Meshes.Add(mesh);
        MeshCollider collider = barrier.AddComponent<MeshCollider>();
        collider.excludeLayers = ~LayerMask.GetMask("Player");
        collider.sharedMesh = mesh;
        barrier.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
    }

    private float WallHeightAt(WorldTerrain terrain, Vector3 corner, float multiplier) =>
        Mathf.Max(0.5f, (wallHeight + wallHeightVariation * terrain.Noise(corner, wallVariationScale, 2)) * multiplier);

    // White leaves the material's own colour.
    private static Color Tint(Color color, float strength) => Color.Lerp(Color.white, color, strength);

    // The ground's regions show their gradient, a ramp (SummonSupport/GradientGround), tinted by the colour; walls
    // only their colour.
    private static void AddRegionObject(VillageWorld world, string name, MeshBuilder builder, Material material, Color color, int layer, Texture2D ramp = null)
    {
        if (builder.IsEmpty) return;
        GameObject region = new(name) { layer = layer };
        region.transform.SetParent(world.Root, false);
        Mesh mesh = builder.ToMesh(name);
        world.Meshes.Add(mesh);
        region.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer meshRenderer = region.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        MaterialPropertyBlock block = new();
        block.SetColor("_BaseColor", color);
        if (ramp != null) block.SetTexture("_RampMap", ramp);
        meshRenderer.SetPropertyBlock(block);
        region.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // Each pool's liquid: a disc at its surface, over the bowl WorldTerrain dug, with a trigger that hurts whoever
    // stands in it if its biome says so. The NavMesh ignores it: creatures walk the bowl's floor.
    private void BuildPools(VillageWorld world)
    {
        WorldTerrain terrain = world.Terrain;
        if (terrain.Pools.Count == 0) return;
        Transform holder = new GameObject("Pools").transform;
        holder.SetParent(world.Root, false);
        int layer = LayerMask.NameToLayer(GroundLayer);
        foreach (PoolLayout pool in terrain.Pools)
        {
            Biome_SO biome = BiomeFor(pool.Element);
            GameObject liquid = new($"{biome.Element} pool") { layer = layer };
            liquid.transform.SetParent(holder, false);
            liquid.transform.position = new Vector3(pool.Center.x, pool.SurfaceHeight, pool.Center.z);

            MeshBuilder disc = new();
            // The liquid reaches where the bowl rises back above its surface.
            float radius = pool.Radius * 0.85f;
            for (int i = 0; i < PoolSides; i++)
            {
                float a0 = i * Mathf.PI * 2f / PoolSides, a1 = (i + 1) * Mathf.PI * 2f / PoolSides;
                disc.AddTriangle(Vector3.zero, new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * radius, new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1)) * radius);
            }
            Mesh discMesh = disc.ToMesh(liquid.name);
            world.Meshes.Add(discMesh);
            liquid.AddComponent<MeshFilter>().sharedMesh = discMesh;
            MeshRenderer meshRenderer = liquid.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = liquidMaterial;
            MaterialPropertyBlock block = new();
            block.SetColor("_BaseColor", biome.PoolColor);
            block.SetColor("_EmissionColor", biome.PoolColor * biome.PoolGlow);
            meshRenderer.SetPropertyBlock(block);

            CapsuleCollider trigger = liquid.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.radius = radius;
            trigger.height = Mathf.Max(2f * radius, 2f);
            liquid.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            liquid.AddComponent<TerrainPool>().Configure(pool.Element, biome.PoolDamagePerSecond, radius);
        }
    }

    // Each path's fog and particles, as its biome has them.
    private void BuildPathEffects(VillageWorld world)
    {
        for (int p = 0; p < world.Layout.Paths.Count; p++)
        {
            PathLayout path = world.Layout.Paths[p];
            Biome_SO biome = BiomeFor(path.Element);
            PathEffects effects = new GameObject($"{biome.Element} path effects").AddComponent<PathEffects>();
            effects.transform.SetParent(world.Root, false);
            effects.Build(biome, path, world.Terrain, world.Terrain.PathRegion(p), VillageSeed(world.Layout.Index) ^ (p + 1), pathFogDistance, pathParticleDistance);
        }
    }

    /// <summary>
    /// Collects quads into one mesh, with texture coordinates in world metres (one repeat every <c>tileMetres</c>):
    /// floors and gentle slopes are mapped from above, walls and steep slopes from the side, so a texture keeps its
    /// size across neighbouring pieces.
    /// </summary>
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> uvs = new();
        private readonly List<int> triangles = new();
        private readonly float tileMetres;

        public MeshBuilder(float tileMetres = 4f) => this.tileMetres = Mathf.Max(0.1f, tileMetres);

        public bool IsEmpty => vertices.Count == 0;

        public void AddGroundQuad(Vector3 corner, float sizeX, float sizeZ) =>
            AddQuad(corner, corner + new Vector3(0f, 0f, sizeZ), corner + new Vector3(sizeX, 0f, sizeZ), corner + new Vector3(sizeX, 0f, 0f));

        // Two-sided, so it shows and blocks from both sides.
        public void AddWall(Vector3 fromBottom, Vector3 fromTop, Vector3 toTop, Vector3 toBottom)
        {
            AddQuad(fromBottom, fromTop, toTop, toBottom);
            AddQuad(toBottom, toTop, fromTop, fromBottom);
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            AddUVs(Vector3.Cross(b - a, c - a), a, b, c);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
        }

        /// <summary>Corners a, b, c, d clockwise as seen from the side it faces.</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            AddUVs(Vector3.Cross(b - a, c - a), a, b, c, d);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        // Seen from above where the face looks mostly up or down; otherwise from its side, along the wall and up it.
        private void AddUVs(Vector3 normal, params Vector3[] corners)
        {
            bool floor = Mathf.Abs(normal.normalized.y) >= 0.7f;
            Vector3 along = floor ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
            foreach (Vector3 corner in corners)
                uvs.Add(floor ? new Vector2(corner.x, corner.z) / tileMetres : new Vector2(Vector3.Dot(corner, along), corner.y) / tileMetres);
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new() { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
    #endregion

    #region Props and furniture
    // Props of a path's biome, scattered in a band just outside its walls and across the path itself.
    private void PlaceProps(VillageWorld world, PathLayout path, int pathIndex, System.Random random)
    {
        WorldTerrain terrain = world.Terrain;
        Biome_SO biome = BiomeFor(path.Element);
        if (biome.Props.Length == 0) return;
        Transform holder = new GameObject($"{biome.Element} props").transform;
        holder.SetParent(world.Root, false);
        float chancePerPoint = biome.PropDensity * propDensityMultiplier * shape.PathSampleSpacing;
        int region = terrain.PathRegion(pathIndex);

        for (int k = 1; k < path.Points.Length; k++)
        {
            Vector3 along = (path.Points[k] - path.Points[k - 1]).normalized;
            Vector3 side = new(-along.z, 0f, along.x); // previously Vector3 side = new(along.z, 0f, -along.x);
            for (int s = -1; s <= 1; s += 2)
            {
                for (float roll = chancePerPoint / 4; roll > 0f; roll--) //Divided by four to decrease outside-path props
                {
                    // Every roll is drawn before anything is skipped, so a seed always gives the same world.
                    if (random.NextDouble() > roll) continue;
                    float outward = propClearance + (float)random.NextDouble() * propSpread;
                    float alongOffset = (float)random.NextDouble() * shape.PathSampleSpacing;
                    GameObject prefab = biome.Props[random.Next(biome.Props.Length)];
                    float yaw = (float)random.NextDouble() * 360f;
                    float scale = propScaleMin + (float)random.NextDouble() * (propScaleMax - propScaleMin);
                    if (prefab == null) continue;

                    // Clear of the wall by the prop's own size, so big rocks don't reach into the path.
                    float radius = PropRadius(prefab) * scale;
                    Vector3 position = path.Points[k] + side * (s * (path.Width * 0.5f + radius + outward)) + along * alongOffset;
                    if (!terrain.ClearOfRegions(position, radius)) continue;
                    position.y = terrain.OutsideHeightAt(position);
                    GameObject prop = Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation, holder);
                    prop.transform.localScale = prefab.transform.localScale * scale;
                }
            }
            // Scattered across the path itself (pools included), clear of its walls by the prop's own size.
            for (float roll = chancePerPoint; roll > 0f; roll--)
            {
                // Every roll is drawn before anything is skipped, so a seed always gives the same world.
                if (random.NextDouble() > roll) continue;
                float alongOffset = (float)random.NextDouble() * shape.PathSampleSpacing;
                float sideways = (float)random.NextDouble() * 2f - 1f;
                GameObject prefab = biome.Props[random.Next(biome.Props.Length)];
                float yaw = (float)random.NextDouble() * 360f;
                float scale = propScaleMin + (float)random.NextDouble() * (propScaleMax - propScaleMin);
                if (prefab == null) continue;

                float radius = PropRadius(prefab) * scale;
                float across = path.Width * 0.5f;// - radius - propClearance;
                //if (across <= 0f) continue;
                Vector3 position = path.Points[k] + side * (sideways * across) + along * alongOffset;
                //if (!terrain.InRegion(position, radius, region)) continue;
                position.y = terrain.GroundHeightAt(position);
                GameObject prop = Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation, holder);
                prop.transform.localScale = prefab.transform.localScale * scale;
            }
        }
    }

    // How far a prefab reaches sideways from where it stands, at any turn about the vertical: from its meshes, so it
    // need not be placed to be measured. Measured once per prefab.
    private float PropRadius(GameObject prefab)
    {
        if (propRadius.TryGetValue(prefab, out float radius)) return radius;
        Vector3 root = prefab.transform.position;
        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds bounds = filter.sharedMesh.bounds;
            Matrix4x4 toRoot = filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 local = bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                Vector3 offset = toRoot.MultiplyPoint3x4(local) - root;
                radius = Mathf.Max(radius, new Vector2(offset.x, offset.z).magnitude);
            }
        }
        propRadius[prefab] = radius;
        return radius;
    }

    // The props of a climbing path's biome, scattered over its mountain.
    private void PlaceMountainProps(VillageWorld world, System.Random random)
    {
        WorldTerrain terrain = world.Terrain;
        foreach (PathLayout path in world.Layout.Paths)
        {
            Biome_SO biome = BiomeFor(path.Element);
            if (biome.Elevation <= 0f || biome.Props.Length == 0) continue;
            Transform holder = new GameObject($"{biome.Element} mountain props").transform;
            holder.SetParent(world.Root, false);
            float area = Mathf.PI * biome.MountainRadius * biome.MountainRadius;
            int count = Mathf.RoundToInt(area * 0.01f * biome.MountainPropDensity * propDensityMultiplier);
            for (int i = 0; i < count; i++)
            {
                // Every roll is drawn before anything is skipped, so a seed always gives the same world.
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Sqrt((float)random.NextDouble()) * biome.MountainRadius;
                GameObject prefab = biome.Props[random.Next(biome.Props.Length)];
                float yaw = (float)random.NextDouble() * 360f;
                float scale = propScaleMin + (float)random.NextDouble() * (propScaleMax - propScaleMin);
                if (prefab == null) continue;

                Vector3 position = path.RoomCenter + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
                if (!terrain.ClearOfRegions(position, PropRadius(prefab) * scale)) continue;
                position.y = terrain.OutsideHeightAt(position);
                GameObject prop = Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation, holder);
                prop.transform.localScale = prefab.transform.localScale * scale;
            }
        }
    }

    // What each machine places in the rooms itself: the sealed door.
    private void PlaceRoomFurniture(VillageWorld world)
    {
        foreach (PathLayout path in world.Layout.Paths)
        {
            Instantiate(sealedDoorPrefab, OnGround(world, path.RoomCenter + path.DoorFacing * (shape.RoomSize * 0.5f - 0.3f)), Quaternion.LookRotation(-path.DoorFacing), world.Root);
        }
    }

    // What each machine places at the village centre itself: the alchemy lab, and the sign whose arrow points north.
    private void PlaceVillageFurniture(VillageWorld world)
    {
        if (world.Layout.Index == 0) PlaceStartCabin(world);
        Vector3 center = world.Layout.Center;
        if (benchPrefab != null) Instantiate(benchPrefab, OnGround(world, center), benchPrefab.transform.rotation, world.Root);
        if (northSignPrefab == null) return;
        Vector3 at = center + new Vector3(northSignOffset.x, 0f, northSignOffset.y);
        // Turned about the vertical on top of the prefab's own rotation (an imported model's stands it upright).
        Quaternion arrowNorth = Quaternion.LookRotation(WorldLayout.DirectionVector(0)) * Quaternion.Euler(0f, -northSignArrowYaw, 0f) * northSignPrefab.transform.rotation;
        Instantiate(northSignPrefab, OnGround(world, at), arrowNorth, world.Root);
    }

    private const float StartCabinWallClearance = 2f; // between the cabin's back corners and the clearing's edge
    private const int StartCabinSeedSalt = 0x5ca61;
    // How far the start cabin reaches to its sides (x) and back from its door (y), measured where the scene first
    // stands it, so that every machine places it the same however often the village is built.
    private Vector2 startCabinFootprint;

    // The players' cabin: out from the centre in the direction freest of paths and gates, as far as its back corners
    // leave room before the clearing's edge, its door towards the centre. The cottages, placed after it, keep clear of it.
    private void PlaceStartCabin(VillageWorld world)
    {
        if (startCabin == null) return;
        if (startCabinFootprint == Vector2.zero)
            foreach (Collider part in startCabin.GetComponentsInChildren<Collider>())
            {
                if (part.isTrigger) continue;
                Bounds bounds = part.bounds;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 point = startCabin.InverseTransformPoint(new Vector3(corner % 2 == 0 ? bounds.min.x : bounds.max.x, 0f, corner < 2 ? bounds.min.z : bounds.max.z));
                    startCabinFootprint = Vector2.Max(startCabinFootprint, new Vector2(Mathf.Abs(point.x), -point.z));
                }
            }
        VillageLayout village = world.Layout;
        Vector3 outward = WorldLayout.DirectionVector(FreestDirection(village));
        float reach = village.Radius - StartCabinWallClearance;
        float doorDistance = Mathf.Sqrt(Mathf.Max(0f, reach * reach - startCabinFootprint.x * startCabinFootprint.x)) - startCabinFootprint.y;
        startCabin.SetPositionAndRotation(OnGround(world, village.Center + outward * doorDistance), Quaternion.LookRotation(-outward));
        Physics.SyncTransforms();
    }

    // Of the directions no path or gate leaves the village by, the one farthest from those that do; the seed picks
    // among equals.
    private int FreestDirection(VillageLayout village)
    {
        System.Random random = new(VillageSeed(village.Index) ^ StartCabinSeedSalt);
        int freest = 0, widest = -1, equals = 0;
        for (int direction = 0; direction < WorldLayout.DirectionCount; direction++)
        {
            int gap = Math.Min(DirectionsApart(direction, village.GateDirection), village.HasWayBack ? DirectionsApart(direction, village.EntryDirection) : int.MaxValue);
            foreach (PathLayout path in village.Paths) gap = Math.Min(gap, DirectionsApart(direction, path.Direction));
            if (gap > widest)
            {
                freest = direction;
                widest = gap;
                equals = 1;
            }
            else if (gap == widest && random.Next(++equals) == 0) freest = direction;
        }
        return freest;
    }

    private static int DirectionsApart(int a, int b)
    {
        int apart = Math.Abs(a - b) % WorldLayout.DirectionCount;
        return Math.Min(apart, WorldLayout.DirectionCount - apart);
    }

    #region Notes
    private const float NoteSpacing = 2.5f;      // least distance between two notes, so their prompts never overlap
    private const float NoteChestClearance = 2f; // in a room, round its chest in the middle
    private const float NoteVillageCenter = 9.5f; // in a village, round the lab and the sign in the middle
    private const float NoteWallClearance = 1f;
    private const int NoteTries = 30;
    private const int NoteSeedSalt = 0x4e07e5;
    private const int StrayNoteSeedSalt = 0x57247;

    // What each machine places itself: the handwritten notes lying about the village (inside its cottages' ring; its own and
    // those of its paths' elements), its rooms (round their chests) and its boss arena (round the boss, out of its
    // pools). Scattered from the village's seed, they lie in the same places for everyone. On the flat test plane, only
    // the village's.
    // Each may teach the party something (PartyLessons). In every room and boss arena there is a research note as well,
    // and one more somewhere in the world (PlaceStrayResearch): one for each alchemy tool.
    private void PlaceNotes(VillageWorld world)
    {
        if (notePrefab == null) return;
        VillageLayout village = world.Layout;
        System.Random random = new(VillageSeed(village.Index) ^ NoteSeedSalt);
        Lore_SO.VillageLore lore = VillageLore(village.Index);
        List<Vector3> inVillage = new();
        float villageReach = village.Radius * Balance.HouseRingInset - NoteWallClearance;
        ScatterNotes(world, lore?.Notes, village.Center, NoteVillageCenter, villageReach, random, NotePlace.Village(village.Index), inVillage);
        foreach (PathLayout path in village.Paths)
            ScatterNotes(world, BiomeFor(path.Element)?.VillageNotes, village.Center, NoteVillageCenter, villageReach, random, NotePlace.ElementVillage(path.Element), inVillage);
        if (world.Terrain == null) return;
        string[] research = { Lore_SO.Current.SpentResearchNote }; // what it says is only known once it is read (LoreNote)
        foreach (PathLayout path in village.Paths)
        {
            List<Vector3> inRoom = new();
            ScatterNotes(world, BiomeFor(path.Element)?.Notes, path.RoomCenter, NoteChestClearance, shape.RoomSize * 0.5f - NoteWallClearance, random, NotePlace.Room(path.Element), inRoom);
            ScatterNotes(world, research, path.RoomCenter, NoteChestClearance, shape.RoomSize * 0.5f - NoteWallClearance, random, NotePlace.Room(path.Element).AsResearch(), inRoom);
        }
        List<Vector3> inArena = new();
        ScatterNotes(world, lore?.ArenaNotes, village.ArenaCenter, village.ArenaRadius * 0.3f, village.ArenaRadius - NoteWallClearance * 3f, random, NotePlace.BossArena(village.Index), inArena);
        ScatterNotes(world, research, village.ArenaCenter, village.ArenaRadius * 0.3f, village.ArenaRadius - NoteWallClearance * 3f, random, NotePlace.BossArena(village.Index).AsResearch(), inArena);
        PlaceStrayResearch(world, research, villageReach, random, inVillage);
    }

    // The one research note that lies in no room or arena. The world's seed picks among all its villages and paths; it is
    // placed if this village, or one of its paths, is the one.
    private void PlaceStrayResearch(VillageWorld world, string[] research, float villageReach, System.Random random, List<Vector3> inVillage)
    {
        VillageLayout village = world.Layout;
        int pick = new System.Random(Layout.Seed ^ StrayNoteSeedSalt).Next(Layout.Villages.Count + WorldLayout.ElementCount);
        if (pick < Layout.Villages.Count)
        {
            if (pick == village.Index) ScatterNotes(world, research, village.Center, NoteVillageCenter, villageReach, random, NotePlace.StrayResearch, inVillage);
            return;
        }
        pick -= Layout.Villages.Count;
        for (int v = 0; v < village.Index; v++) pick -= Layout.Villages[v].Paths.Count;
        if (pick < 0 || pick >= village.Paths.Count) return;

        // Somewhere along the path, out of its pools.
        Vector3[] points = village.Paths[pick].Points;
        List<Vector3> dry = new();
        for (int i = points.Length / 4; i < points.Length * 9 / 10; i++)
            if (FlatDistance(points[i], village.Center) > village.Radius && NoteSpotFree(world, points[i], new())) dry.Add(points[i]);
        Vector3 spot = dry.Count > 0 ? dry[random.Next(dry.Count)] : points[^1]; // a path all pools: at the room's door
        ScatterNotes(world, research, spot, 0f, 0.5f, random, NotePlace.StrayResearch, new());
    }

    // Notes on the ground between two distances from a centre, each at a seeded spot apart from the others (those
    // already placed there, to which it adds them) and out of the pools, turned every which way.
    private void ScatterNotes(VillageWorld world, string[] notes, Vector3 center, float nearest, float farthest, System.Random random, NotePlace place, List<Vector3> placed)
    {
        if (notes == null) return;
        foreach (string note in notes)
        {
            if (string.IsNullOrWhiteSpace(note)) continue;
            bool found = false;
            for (int attempt = 0; attempt < NoteTries && !found; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Sqrt(Mathf.Lerp(nearest * nearest, farthest * farthest, (float)random.NextDouble())); // even over the ring's area
                Vector3 spot = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
                if (!NoteSpotFree(world, spot, placed)) continue;
                placed.Add(spot);
                found = true;
                Quaternion lying = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                Instantiate(notePrefab, OnGround(world, spot), lying, world.Root).GetComponent<LoreNote>().Write(note, place);
            }
            if (!found) Debug.LogWarning($"[World] village {world.Layout.Index + 1}: no room for a note near {center}; it is left out.", this);
            place.Number++;
        }
    }

    private static bool NoteSpotFree(VillageWorld world, Vector3 spot, List<Vector3> placed)
    {
        foreach (Vector3 other in placed)
            if ((other - spot).sqrMagnitude < NoteSpacing * NoteSpacing) return false;
        if (world.Terrain == null) return true;
        foreach (PoolLayout pool in world.Terrain.Pools)
        {
            Vector3 offset = pool.Center - spot;
            offset.y = 0f;
            if (offset.magnitude < pool.Radius + NoteSpacing * 0.5f) return false;
        }
        return true;
    }
    #endregion

    // The point on the ground of the village, path or room under it (see WorldTerrain.GroundHeightAt: inside them only).
    private static Vector3 OnGround(VillageWorld world, Vector3 position) =>
        new(position.x, world.Terrain != null ? world.Terrain.GroundHeightAt(position) : world.Layout.Center.y, position.z);
    #endregion

    #region Host
    // Spawning network objects is left until the generator's own spawn has finished.
    private IEnumerator SetUpSharedAfterSpawn(VillageWorld village)
    {
        yield return null;
        SetUpShared(village);
    }

    // The village's shared objects (the rooms' doors and chests, its gates, guards, cottages and villagers) and its
    // storms, once, on the party's first visit. Its Village is not under the village's root, so it outlives the built village.
    private void SetUpShared(VillageWorld world)
    {
        VillageLayout village = world.Layout;
        Village home = new GameObject($"Village {village.Index + 1}").AddComponent<Village>();
        home.transform.SetParent(transform, false);
        home.transform.position = village.Center;

        if (flatPlaneOnly)
        {
            // Only the village's people: no doors, chests, gates, boss or storms, so nothing locks and nothing marches.
            home.SetUp(village, null, null);
            villages[village.Index] = home;
            home.SetUpArena(null, null);
            SpawnGuards(world, home);
            SpawnHouses(world, home);
            home.SetAwake(true);
            return;
        }

        List<VillageStorms.Storm> villageStorms = new();
        for (int p = 0; p < village.Paths.Count; p++)
        {
            PathLayout path = village.Paths[p];
            Biome_SO biome = BiomeFor(path.Element);
            Vector3[] route = PathRoute(world, path);
            SpawnLocationInfo returnTrip = SpawnReturnTrip(world, home, p, biome, route);
            SpawnShared(doorPrefab, HingePosition(OnGround(world, world.Terrain.DoorCenter(path.DoorPosition, path.DoorFacing)), path.DoorFacing), Quaternion.LookRotation(path.DoorFacing), door => door.GetComponent<DoorHandler>().Configure(true, path.Element));
            SpawnShared(chestPrefab, OnGround(world, path.RoomCenter), Quaternion.LookRotation(-path.DoorFacing), chest => chest.GetComponent<LootChest>().Configure(path.Element, returnTrip));

            // Part of each wave marches on the village; the rest stays on the path, roaming it (Storm Path Share).
            SpawnLocationInfo stormPoint = new GameObject($"{biome.Element} storm").AddComponent<SpawnLocationInfo>();
            stormPoint.transform.SetParent(world.Root, false);
            stormPoint.transform.position = OnGround(world, path.StormSpawn);
            stormPoint.Configure(biome.Creatures, path.Element, 100 - biome.PhysicalShare, biome.PhysicalType,
                Balance.StormWaves, Balance.StormCreaturesPerWave, Balance.StormSecondsPerWave, path.StormRadius, 1f, home.transform);
            stormPoint.SetRoute(route, Balance.StormPathShare);
            stormPoint.SetVanguardSpot(VanguardSpot(village, path, route, stormPoint.transform.position));
            home.AddPathSpawn(stormPoint);
            villageStorms.Add(new VillageStorms.Storm { Point = stormPoint, Direction = path.Direction });
        }

        // Both gates stay locked until the storms are cleared, so the party never leaves a storm half fought. The
        // arena's gate out stays locked until its boss is defeated.
        DoorHandler onward = SpawnGate(world, village.GatePosition, village.GateDirection);
        DoorHandler back = village.HasWayBack ? SpawnGate(world, village.EntryPosition, village.EntryDirection) : null;
        home.SetUp(village, onward, back);
        villages[village.Index] = home;
        DoorHandler arenaGate = village.HasArenaExit ? SpawnGate(world, village.ArenaExitPosition, village.GateDirection) : null;
        home.SetUpArena(SpawnBoss(world, home), arenaGate);

        SpawnGuards(world, home);
        SpawnHouses(world, home);
        home.SetAwake(true);
        storms.Begin(home, villageStorms);
    }

    // Where creatures roam a path: its centre line beyond the village's edge, on the ground.
    private Vector3[] PathRoute(VillageWorld world, PathLayout path)
    {
        VillageLayout village = world.Layout;
        float outside = village.Radius + path.Width * 0.5f;
        List<Vector3> route = new();
        foreach (Vector3 point in path.Points)
            if (FlatDistance(point, village.Center) > outside) route.Add(OnGround(world, point));
        return route.ToArray();
    }

    // Where the creatures of a storm that start close to the village do: on the path, Storm Vanguard Distance outside the village's edge.
    private Vector3 VanguardSpot(VillageLayout village, PathLayout path, Vector3[] route, Vector3 stormSpawn)
    {
        foreach (Vector3 point in route)
        {
            float outside = FlatDistance(point, village.Center) - village.Radius;
            if (outside >= Balance.StormVanguardDistance)
                return FlatDistance(point, village.Center) < FlatDistance(path.StormSpawn, village.Center) ? point : stormSpawn;
        }
        return stormSpawn;
    }

    // The creatures that come onto a path once its room's chest is opened (Return Trip Creatures), so the way back is
    // not empty: they come up from the path's pools and along it, and roam it. Under the village, which outlives its
    // ground; none when the balance settings ask for none.
    private SpawnLocationInfo SpawnReturnTrip(VillageWorld world, Village home, int pathIndex, Biome_SO biome, Vector3[] route)
    {
        if (Balance.ReturnTripCreatures <= 0 || route.Length == 0) return null;
        PathLayout path = world.Layout.Paths[pathIndex];
        List<Vector3> spots = new();
        foreach (PoolLayout pool in world.Terrain.Pools)
            if (pool.Path == pathIndex) spots.Add(OnGround(world, pool.Center));
        for (int quarter = 1; quarter <= 4; quarter++) spots.Add(route[(route.Length - 1) * quarter / 4]);

        SpawnLocationInfo returnTrip = new GameObject($"{biome.Element} return trip").AddComponent<SpawnLocationInfo>();
        returnTrip.transform.SetParent(home.transform, false);
        returnTrip.transform.position = route[route.Length / 2];
        returnTrip.Configure(biome.Creatures, path.Element, 100 - biome.PhysicalShare, biome.PhysicalType,
            1, Balance.ReturnTripCreatures, 0, path.StormRadius, 1f, null);
        returnTrip.SetRoute(route, 1f, spots.ToArray());
        home.AddPathSpawn(returnTrip);
        return returnTrip;
    }

    // How many of something a village has, from min to max, drawn by the village's seed (salted, so the guards' and
    // the villagers' draws differ).
    private int InhabitantCount(VillageLayout village, int min, int max, int salt) =>
        new System.Random(unchecked(VillageSeed(village.Index) + salt)).Next(min, Mathf.Max(min, max) + 1);

    // The village's guards at their posts (World Shape: Guards Min / Max): some side by side where each path leaves
    // the village, the rest around its centre, shared in the proportion of the balance settings' Guards Per Path and
    // Guards At Center, each looking out from the centre.
    private void SpawnGuards(VillageWorld world, Village home)
    {
        if (guardPrefab == null)
        {
            Debug.LogWarning("[World] The WorldGenerator has no guard prefab, so the villages have no guards.", this);
            return;
        }
        VillageLayout village = world.Layout;
        int total = InhabitantCount(village, shape.GuardsMin, shape.GuardsMax, 101);
        int pathCount = flatPlaneOnly ? 0 : village.Paths.Count; // the flat test plane has no paths to guard
        int pathWeight = pathCount * Balance.GuardsPerPath, weight = pathWeight + Balance.GuardsAtCenter;
        int atCenter = pathCount == 0 || weight == 0 ? total : Mathf.RoundToInt(total * Balance.GuardsAtCenter / (float)weight);
        int atPaths = total - atCenter;

        for (int p = 0; p < pathCount; p++)
        {
            int here = atPaths / pathCount + (p < atPaths % pathCount ? 1 : 0);
            Vector3 outward = WorldLayout.DirectionVector(village.Paths[p].Direction);
            Vector3 side = new(outward.z, 0f, -outward.x);
            Vector3 post = village.Center + outward * (village.Radius * Balance.GuardPostInset);
            for (int i = 0; i < here; i++)
                SpawnGuard(world, home, post + side * ((i - (here - 1) * 0.5f) * Balance.GuardSpacing));
        }
        for (int i = 0; i < atCenter; i++)
        {
            float angle = (i + 0.5f) * Mathf.PI * 2f / atCenter;
            SpawnGuard(world, home, village.Center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (village.Radius * Balance.GuardCenterSpread));
        }
        Debug.Log($"[World] village {village.Index + 1}: {total} guards ({atPaths} at the paths, {atCenter} round the centre).");
    }

    private void SpawnGuard(VillageWorld world, Village home, Vector3 post)
    {
        post = OnGround(world, post);
        Vector3 outward = post - home.Center;
        outward.y = 0f;
        Quaternion facing = outward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(outward) : Quaternion.identity;
        GameObject guard = SpawnShared(guardPrefab, post, facing, spawned => spawned.GetComponent<GuardStats>().Configure(home, post));
        home.AddGuard(guard.GetComponent<GuardStats>());
    }

    #region Cottages and villagers
    // Physics layers a cottage must keep clear of: anything standing in the village (the start cabin, the alchemy bench),
    // but neither the ground nor the beings walking about.
    private static int HouseObstacleMask => ~(LayerMask.GetMask(GroundLayer, "Ignore Raycast") | Targeting.LivingBeingMask);
    private static readonly Collider[] houseObstacleBuffer = new Collider[1];

    /// <summary>
    /// Host: the village's cottages, round its centre between HouseRingInset and the village's edge, each with its
    /// door towards the centre and its villagers in front of it. They spread evenly round the village from a seeded
    /// start, each preferring its own seeded ring between HouseRingInset and the edge so they spread through the
    /// village's depth, nudged along its stretch where its spot is taken (paths and gateways with the room to walk in
    /// them, guard posts, the players' spawn points, buildings already standing, other cottages). Cottages that find
    /// no room in their stretch take any spot left; where none is, fewer are built.
    /// Each cottage uses its own footprint and the prefabs are tried in turn, so space is not reserved for the largest.
    /// </summary>
    private void SpawnHouses(VillageWorld world, Village home)
    {
        if (housePrefabs.Count == 0 || housePrefabs.Contains(null) || villagerPrefab == null)
        {
            Debug.LogWarning("[World] The WorldGenerator has no cottage or villager prefab, so the villages have no villagers.", this);
            return;
        }
        VillageLayout village = world.Layout;
        int wanted = Balance.HousesPerVillage;
        if (wanted == 0) return;

        HouseRoom[] rooms = new HouseRoom[housePrefabs.Count];
        for (int i = 0; i < rooms.Length; i++) rooms[i] = MeasureHouse(housePrefabs[i]);

        // Close-set rings from the village's edge to the innermost allowed one; each cottage checks its own outer
        // edge, and the footprint overlap tests keep neighbours apart.
        const float RingStep = 1f;
        float inner = village.Radius * Balance.HouseRingInset;
        int ringCount = Mathf.Max(1, Mathf.CeilToInt((village.Radius - inner) / RingStep));
        List<float> rings = new(ringCount + 1);
        for (int r = 0; r <= ringCount; r++)
            rings.Add(Mathf.Lerp(village.Radius, inner, r / (float)ringCount));

        System.Random random = new(VillageSeed(village.Index));
        float start = (float)random.NextDouble() * 360f;
        int[] firstPrefab = new int[wanted];
        int[] firstRing = new int[wanted];
        for (int i = 0; i < wanted; i++)
        {
            firstPrefab[i] = random.Next(housePrefabs.Count);
            // Each cottage prefers a seeded ring, then searches round the rest if its spot there is taken, so some
            // stand toward the centre instead of every cottage taking the outermost ring that has room.
            firstRing[i] = random.Next(rings.Count);
        }
        PlayerSpawnPoint[] spawnPoints = FindObjectsByType<PlayerSpawnPoint>(FindObjectsSortMode.None);

        // Each cottage's own stretch of the village, searched outward from its middle in small steps.
        const float Step = 3f;
        float stretch = 360f / wanted;
        List<HouseSpot> placed = new();
        List<int> missing = new();
        for (int i = 0; i < wanted; i++)
        {
            float middle = start + i * stretch;
            bool found = false;
            for (int k = 0; k < rings.Count && !found; k++)
            {
                float radius = rings[(firstRing[i] + k) % rings.Count];
                for (float nudge = 0f; nudge <= stretch * 0.5f && !found; nudge += Step)
                    if (TryHouseSpot(world, home, middle + nudge, radius, firstPrefab[i], rooms, spawnPoints, placed) ||
                        nudge > 0f && TryHouseSpot(world, home, middle - nudge, radius, firstPrefab[i], rooms, spawnPoints, placed))
                        found = true;
            }
            if (!found) missing.Add(i);
        }
        // Those that found no room in their stretch take whatever is left elsewhere.
        int took = 0;
        for (float angle = start; angle < start + 360f && took < missing.Count; angle += Step)
        {
            int slot = missing[took];
            for (int k = 0; k < rings.Count; k++)
            {
                float radius = rings[(firstRing[slot] + k) % rings.Count];
                if (TryHouseSpot(world, home, angle, radius, firstPrefab[slot], rooms, spawnPoints, placed))
                {
                    took++;
                    break;
                }
            }
        }

        // The village's villagers (World Shape: Villagers Min / Max), dealt round the cottages built, each with a line of
        // the village's lore.
        int villagerCount = placed.Count > 0 ? InhabitantCount(village, shape.VillagersMin, shape.VillagersMax, 202) : 0;
        int villagerNumber = 0;
        List<VillagerLine> lines = VillagerLines(village, random);
        for (int h = 0; h < placed.Count; h++)
        {
            HouseSpot plan = placed[h];
            Vector3 spot = plan.Spot;
            int living = villagerCount / placed.Count + (h < villagerCount % placed.Count ? 1 : 0);
            Vector3 position = OnGround(world, spot);
            Vector3 towardsCenter = village.Center - spot;
            towardsCenter.y = 0f;
            GameObject housePrefab = housePrefabs[plan.Prefab];
            GameObject houseObject = SpawnShared(housePrefab, position, Quaternion.LookRotation(towardsCenter), spawned => spawned.GetComponent<HouseStats>().Configure(home));
            HouseStats house = houseObject.GetComponent<HouseStats>();
            home.AddHouse(house);

            Vector3 side = Vector3.Cross(Vector3.up, towardsCenter.normalized);
            for (int k = 0; k < living; k++)
            {
                Vector3 standing = OnGround(world, house.Entrance + side * ((k - (living - 1) * 0.5f) * 1.2f));
                SpawnVillager(home, house, standing, lines.Count > 0 ? lines[villagerNumber % lines.Count] : VillagerLine.None);
                villagerNumber++;
            }
        }
        if (placed.Count < wanted)
            Debug.LogWarning($"[World] village {village.Index + 1} has room for {placed.Count} of its {wanted} cottages (Houses Per Village); lower House Ring Inset or House Clearance, use smaller cottages, or widen the village, for more.", this);
        Debug.Log($"[World] village {village.Index + 1}: {placed.Count} cottages, {villagerNumber} villagers.");
    }

    // How much room a cottage takes, from its prefab's BoxCollider.
    private struct HouseRoom
    {
        public Vector3 Size;
        public float HalfWidth; // along its local x, across the way to the centre
        public float HalfDepth; // along its local z, towards the centre
    }

    // A cottage placed in the layout: its spot, its footprint and the prefab that fits there.
    private struct HouseSpot
    {
        public Vector3 Spot;
        public Vector3 Outward;
        public HouseRoom Room;
        public int Prefab;
    }

    private static HouseRoom MeasureHouse(GameObject prefab)
    {
        Vector3 size = Vector3.Scale(prefab.GetComponent<BoxCollider>().size, prefab.transform.localScale);
        return new HouseRoom { Size = size, HalfWidth = size.x * 0.5f, HalfDepth = size.z * 0.5f };
    }

    // Tries the prefabs in turn from firstPrefab, so any that fits the spot can take it.
    private bool TryHouseSpot(VillageWorld world, Village home, float angle, float radius, int firstPrefab,
        HouseRoom[] rooms, PlayerSpawnPoint[] spawnPoints, List<HouseSpot> placed)
    {
        VillageLayout village = world.Layout;
        Vector3 outward = new(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad));
        Vector3 spot = village.Center + outward * radius;
        for (int i = 0; i < rooms.Length; i++)
        {
            int prefab = (firstPrefab + i) % rooms.Length;
            HouseRoom room = rooms[prefab];
            if (!HouseFits(world, home, spot, outward, radius, room, spawnPoints, placed)) continue;
            placed.Add(new HouseSpot { Spot = spot, Outward = outward, Room = room, Prefab = prefab });
            return true;
        }
        return false;
    }

    // Whether a cottage fits at this spot (angle 0 is north, clockwise in degrees) with its door towards the centre.
    private bool HouseFits(VillageWorld world, Village home, Vector3 spot, Vector3 outward, float radius,
        HouseRoom room, PlayerSpawnPoint[] spawnPoints, List<HouseSpot> placed)
    {
        VillageLayout village = world.Layout;
        float clearance = Balance.HouseClearance;
        // The whole footprint, clearance included, stays inside the circular clearing: check its farthest corners.
        float outerDepth = radius + room.HalfDepth + clearance;
        float outerSide = room.HalfWidth + clearance;
        if (outerDepth * outerDepth + outerSide * outerSide > village.Radius * village.Radius) return false;

        Vector3 forward = -outward;
        Vector3 right = new(forward.z, 0f, -forward.x);
        if (!flatPlaneOnly && !ClearOfWalkways(village, spot, forward, right, room)) return false;

        foreach (GuardStats guard in home.Guards)
            if (guard != null && PointDistanceToHouse(spot, forward, right, room, guard.Post) < clearance) return false;
        foreach (PlayerSpawnPoint spawnPoint in spawnPoints)
            if (PointDistanceToHouse(spot, forward, right, room, spawnPoint.transform.position) < clearance + 1f) return false;
        foreach (HouseSpot other in placed)
            if (HousesOverlap(spot, forward, right, room, other, clearance)) return false;

        Vector3 ground = OnGround(world, spot);
        Vector3 halfExtents = room.Size * 0.5f + new Vector3(clearance, 0f, clearance);
        halfExtents.y = Mathf.Max(0.1f, halfExtents.y - 0.25f); // lifted off the ground, which it must not count
        if (Physics.OverlapBoxNonAlloc(ground + Vector3.up * (room.Size.y * 0.5f + 0.25f), halfExtents, houseObstacleBuffer, Quaternion.LookRotation(forward), HouseObstacleMask, QueryTriggerInteraction.Ignore) > 0)
            return false;
        return true;
    }

    private bool ClearOfWalkways(VillageLayout village, Vector3 spot, Vector3 forward, Vector3 right, HouseRoom room)
    {
        float clearance = Balance.HouseClearance;
        Vector2 spot2 = new(spot.x, spot.z);
        Vector2 right2 = new(right.x, right.z), forward2 = new(forward.x, forward.z);
        foreach (PathLayout path in village.Paths)
        {
            // The tread of the path inside the clearing, from its first point to the village's edge. Beyond the path
            // itself the clearing is open to walk round.
            Vector3 direction = WorldLayout.DirectionVector(path.Direction);
            Vector2 along = new(direction.x, direction.z), across = new(-along.y, along.x);
            float start = FlatDistance(village.Center, path.Points[0]);
            if (start >= village.Radius) continue;
            Vector3 center3 = village.Center + direction * ((start + village.Radius) * 0.5f);
            Vector2 center = new(center3.x, center3.z);
            if (BoxesOverlap(spot2, right2, forward2, room.HalfWidth + clearance, room.HalfDepth + clearance,
                center, across, along, path.Width * 0.5f, (village.Radius - start) * 0.5f)) return false;
        }
        float gateway = shape.DoorWidth * 0.5f + clearance;
        if (NearRay(spot, forward, right, room, village.Center, WorldLayout.DirectionVector(village.GateDirection), gateway)) return false;
        if (village.HasWayBack && NearRay(spot, forward, right, room, village.Center, WorldLayout.DirectionVector(village.EntryDirection), gateway)) return false;
        return true;
    }

    // Whether the house's footprint comes within halfWidth of the ray from origin along direction.
    private static bool NearRay(Vector3 spot, Vector3 forward, Vector3 right, HouseRoom room, Vector3 origin, Vector3 direction, float halfWidth)
    {
        Vector2 normal = new(-direction.z, direction.x);
        float reach = Mathf.Abs(Vector2.Dot(normal, new Vector2(right.x, right.z))) * room.HalfWidth
                    + Mathf.Abs(Vector2.Dot(normal, new Vector2(forward.x, forward.z))) * room.HalfDepth;
        return DistanceFromRay(spot, origin, direction) < halfWidth + reach;
    }

    // Distance from a point to the rectangle of a cottage at spot with its local axes forward and right.
    private static float PointDistanceToHouse(Vector3 spot, Vector3 forward, Vector3 right, HouseRoom room, Vector3 point)
    {
        Vector3 offset = point - spot;
        Vector2 local = new(Vector2.Dot(new Vector2(offset.x, offset.z), new Vector2(right.x, right.z)),
                            Vector2.Dot(new Vector2(offset.x, offset.z), new Vector2(forward.x, forward.z)));
        float x = Mathf.Abs(local.x) - room.HalfWidth;
        float z = Mathf.Abs(local.y) - room.HalfDepth;
        return new Vector2(Mathf.Max(x, 0f), Mathf.Max(z, 0f)).magnitude + Mathf.Min(Mathf.Max(x, z), 0f);
    }

    // Whether two cottage footprints, each given HouseClearance of space around it, overlap.
    private static bool HousesOverlap(Vector3 spot, Vector3 forward, Vector3 right, HouseRoom room, HouseSpot other, float clearance)
    {
        Vector3 otherForward = -other.Outward;
        Vector3 otherRight = new(otherForward.z, 0f, -otherForward.x);
        return BoxesOverlap(new Vector2(spot.x, spot.z), new Vector2(right.x, right.z), new Vector2(forward.x, forward.z),
                room.HalfWidth + clearance * 0.5f, room.HalfDepth + clearance * 0.5f,
            new Vector2(other.Spot.x, other.Spot.z), new Vector2(otherRight.x, otherRight.z), new Vector2(otherForward.x, otherForward.z),
                other.Room.HalfWidth + clearance * 0.5f, other.Room.HalfDepth + clearance * 0.5f);
    }

    // Separating-axis test for two rectangles in the ground plane. Axes are unit vectors; each rectangle's half sizes
    // are along its right and forward axes.
    private static bool BoxesOverlap(Vector2 aCenter, Vector2 aRight, Vector2 aForward, float aHalfWidth, float aHalfDepth,
        Vector2 bCenter, Vector2 bRight, Vector2 bForward, float bHalfWidth, float bHalfDepth)
    {
        Vector2 delta = bCenter - aCenter;
        return !SeparatedOnAxis(aRight, delta, aRight, aForward, aHalfWidth, aHalfDepth, bRight, bForward, bHalfWidth, bHalfDepth)
            && !SeparatedOnAxis(aForward, delta, aRight, aForward, aHalfWidth, aHalfDepth, bRight, bForward, bHalfWidth, bHalfDepth)
            && !SeparatedOnAxis(bRight, delta, aRight, aForward, aHalfWidth, aHalfDepth, bRight, bForward, bHalfWidth, bHalfDepth)
            && !SeparatedOnAxis(bForward, delta, aRight, aForward, aHalfWidth, aHalfDepth, bRight, bForward, bHalfWidth, bHalfDepth);
    }

    private static bool SeparatedOnAxis(Vector2 axis, Vector2 delta,
        Vector2 aRight, Vector2 aForward, float aHalfWidth, float aHalfDepth,
        Vector2 bRight, Vector2 bForward, float bHalfWidth, float bHalfDepth)
    {
        float aReach = Mathf.Abs(Vector2.Dot(axis, aRight)) * aHalfWidth + Mathf.Abs(Vector2.Dot(axis, aForward)) * aHalfDepth;
        float bReach = Mathf.Abs(Vector2.Dot(axis, bRight)) * bHalfWidth + Mathf.Abs(Vector2.Dot(axis, bForward)) * bHalfDepth;
        return Mathf.Abs(Vector2.Dot(delta, axis)) >= aReach + bReach;
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // Distance from a point to the ray from origin along direction (heights aside).
    private static float DistanceFromRay(Vector3 point, Vector3 origin, Vector3 direction)
    {
        Vector3 offset = point - origin;
        offset.y = 0f;
        float along = Mathf.Max(0f, Vector3.Dot(offset, direction));
        return (offset - direction * along).magnitude;
    }

    private void SpawnVillager(Village home, HouseStats house, Vector3 position, VillagerLine line)
    {
        Quaternion facing = Quaternion.LookRotation(house.Entrance - house.transform.position);
        GameObject villager = SpawnShared(villagerPrefab, position, facing, spawned => spawned.GetComponent<VillagerStats>().Configure(home, house, line));
        home.AddVillager(villager.GetComponent<VillagerStats>());
    }

    // The lines a village's villagers say, in the order they are dealt: those every village must hear (Lore_SO), shuffled,
    // then the rest, shuffled: its own lines of the story so far and those of any village (Lore_SO), and what its paths'
    // biomes have villagers say of their elements. Its villagers take them in turn, so none repeats until all are said.
    private List<VillagerLine> VillagerLines(VillageLayout village, System.Random random)
    {
        List<VillagerLine> lines = new();
        AddLines(lines, Lore_SO.Current.RequiredVillagerQuotes, VillagerLine.EveryVillage, Element.None);
        int required = lines.Count;
        AddLines(lines, VillageLore(village.Index)?.VillagerLines, village.Index, Element.None);
        AddLines(lines, Lore_SO.Current.AnyVillageLines, VillagerLine.AnyVillage, Element.None);
        foreach (PathLayout path in village.Paths)
            AddLines(lines, BiomeFor(path.Element)?.VillagerLore, village.Index, path.Element);
        Shuffle(lines, 0, required, random);
        Shuffle(lines, required, lines.Count, random);
        return lines;
    }

    private static void AddLines(List<VillagerLine> lines, string[] written, int village, Element source)
    {
        if (written == null) return;
        for (int i = 0; i < written.Length; i++)
            if (!string.IsNullOrWhiteSpace(written[i])) lines.Add(new VillagerLine(village, source, i));
    }

    private static void Shuffle(List<VillagerLine> lines, int from, int to, System.Random random)
    {
        for (int i = to - 1; i > from; i--)
        {
            int j = random.Next(from, i + 1);
            (lines[i], lines[j]) = (lines[j], lines[i]);
        }
    }

    // What the villages say of the story so far is the Lore asset's (Lore_SO.Current); what they say of the elements is the biomes'.
    private static Lore_SO.VillageLore VillageLore(int village) =>
        village >= 0 && village < Lore_SO.Current.Villages.Length ? Lore_SO.Current.Villages[village] : null;

    /// <summary>
    /// Every machine: what a villager says, or null where its line is not written. Read from the lore assets
    /// themselves, so a client knows a villager's line as soon as the villager arrives.
    /// </summary>
    public string VillagerLineText(VillagerLine line)
    {
        if (line.Index < 0) return null;
        string[] lines = null;
        if (line.Source == Element.None && line.Village == VillagerLine.EveryVillage) lines = Lore_SO.Current.RequiredVillagerQuotes;
        else if (line.Source == Element.None && line.Village == VillagerLine.AnyVillage) lines = Lore_SO.Current.AnyVillageLines;
        else if (line.Source == Element.None) lines = VillageLore(line.Village)?.VillagerLines;
        else
            foreach (Biome_SO biome in biomes)
                if (biome != null && biome.Element == line.Source) lines = biome.VillagerLore;
        return lines != null && line.Index < lines.Length && !string.IsNullOrWhiteSpace(lines[line.Index]) ? lines[line.Index] : null;
    }

    /// <summary>Every machine: a villager's name, picked by its looks' seed; null where the lore names none.</summary>
    public string VillagerName(int lookSeed)
    {
        string[] names = Lore_SO.Current.VillagerNames;
        return names.Length > 0 ? names[(int)((uint)lookSeed % (uint)names.Length)] : null;
    }

    /// <summary>Every machine: what a villager running for shelter says when spoken to.</summary>
    public string VillagerBusyLine => !string.IsNullOrEmpty(Lore_SO.Current.BusyLine) ? Lore_SO.Current.BusyLine : "Not now! Run!";
    #endregion

    #region Bosses
    // Every machine: the boss of a village's arena, picked by the village's seed among the bosses of the village's
    // elements, or among all of them if none is of its elements; null if the generator has no bosses.
    private GameObject BossFor(int index)
    {
        List<GameObject> candidates = new();
        VillageLayout village = Layout.Villages[index];
        foreach (GameObject boss in bossPrefabs)
            if (boss != null && village.Paths.Exists(path => path.Element == BossDefinition(boss).Element)) candidates.Add(boss);
        if (candidates.Count == 0)
            foreach (GameObject boss in bossPrefabs)
                if (boss != null) candidates.Add(boss);
        if (candidates.Count == 0) return null;
        return candidates[new System.Random(VillageSeed(index)).Next(candidates.Count)];
    }

    private static Boss_SO BossDefinition(GameObject bossPrefab) => bossPrefab.GetComponent<BossStats>().Definition;

    /// <summary>Every machine: the element of a village's boss, which its arena's look and pools are of; None if it has none.</summary>
    private Element BossElement(int index)
    {
        GameObject boss = BossFor(index);
        return boss != null ? BossDefinition(boss).Element : Element.None;
    }

    // Host: the boss at its arena's centre, facing the way in. It summons creatures of its biome unless its Boss asset names its own.
    private BossStats SpawnBoss(VillageWorld world, Village home)
    {
        GameObject prefab = BossFor(home.Index);
        if (prefab == null)
        {
            Debug.LogWarning("[World] The WorldGenerator has no boss prefabs, so the villages' arenas are empty and their gates open.", this);
            return null;
        }
        VillageLayout village = world.Layout;
        Element element = BossDefinition(prefab).Element;
        GameObject[] summons = BiomeFor(element).Creatures;
        Quaternion facing = Quaternion.LookRotation(-WorldLayout.DirectionVector(village.GateDirection));
        Vector3 center = OnGround(world, village.ArenaCenter);
        GameObject boss = SpawnShared(prefab, center, facing,
            spawned => spawned.GetComponent<BossStats>().Configure(home, center, village.ArenaRadius, summons));
        Debug.Log($"[World] village {village.Index + 1}'s arena: {BossDefinition(prefab).BossName} ({element}), radius {village.ArenaRadius:F0} m, " +
                  $"{Mathf.Abs(village.ArenaHeight):F0} m {(village.ArenaHeight >= 0f ? "above" : "below")} the village, along a {village.ArenaPassageLength:F0} m ramp.");
        return boss.GetComponent<BossStats>();
    }
    #endregion

    // A gate on the edge of the village (or its arena), opening outward; locked until the storms are cleared (the
    // arena's until its boss is defeated).
    private DoorHandler SpawnGate(VillageWorld world, Vector3 edge, int direction)
    {
        Vector3 outward = WorldLayout.DirectionVector(direction);
        return SpawnShared(doorPrefab, HingePosition(OnGround(world, world.Terrain.GateDoorCenter(edge, direction)), outward), Quaternion.LookRotation(outward),
            door => door.GetComponent<DoorHandler>().Configure(true, Element.None)).GetComponent<DoorHandler>();
    }

    // The door prefab's root is its hinge, at its left edge as seen walking through; it is DoorWidth wide. The hinge
    // takes the height of the door's centre: it stands on the passage's edge, where the ground grid has no region.
    private Vector3 HingePosition(Vector3 doorCenter, Vector3 through) => doorCenter - new Vector3(through.z, 0f, -through.x) * (shape.DoorWidth * 0.5f);

    // Configured before it is spawned, so its OnNetworkSpawn shares the settings with every machine.
    private static GameObject SpawnShared(GameObject prefab, Vector3 position, Quaternion rotation, Action<GameObject> configure)
    {
        GameObject instance = Instantiate(prefab, position, rotation);
        configure(instance);
        if (NetworkSession.IsOnline) instance.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        return instance;
    }
    #endregion

    #region Travel
    private void Update()
    {
        if (Layout == null || Travelling) return;
        ShowGatherNotice();
        if (!NetworkSession.IsAuthority || Time.time < nextGatherCheck) return;
        nextGatherCheck = Time.time + GatherCheckInterval;

        // Host: the party travels when every living player stands in the gateway behind an unlocked gate: onward
        // behind the arena's (open once its boss is defeated), or back.
        if (!villages.TryGetValue(CurrentVillage, out Village home)) return;
        VillageLayout village = Layout.Villages[CurrentVillage];
        if (HasVillage(CurrentVillage + 1) && home.ArenaGate != null && !home.ArenaGate.Locked && PartyGathered(village.ArenaExitPosition, village.GateDirection)) SendParty(CurrentVillage + 1);
        else if (village.HasWayBack && !home.GateBack.Locked && PartyGathered(village.EntryPosition, village.EntryDirection)) SendParty(CurrentVillage - 1);
    }

    private bool HasVillage(int index) => index >= 0 && index < Layout.Villages.Count;

    // Host or offline: every machine follows the shared village (OnSharedVillageChanged).
    private void SendParty(int village)
    {
        Debug.Log($"[World] the party travels from village {CurrentVillage + 1} to village {village + 1}.");
        if (IsSpawned) sharedVillage.Value = village;
        else StartCoroutine(Travel(village));
    }

    private void OnSharedVillageChanged(int previous, int next) => StartCoroutine(Travel(next));

    /// <summary>
    /// Every machine: behind the loading screen, builds the village if it isn't built here, hides the one left and
    /// moves the local player there. The host also builds its NavMesh, sets it up on the party's first visit, puts the
    /// village left to sleep and wakes the one arrived at, and brings the minions.
    /// </summary>
    private IEnumerator Travel(int to)
    {
        Travelling = true;
        bool onward = to > CurrentVillage;
        string title = onward ? $"Travelling on to village {to + 1}" : $"Going back to village {to + 1}";
        EventDeclarer.UsingUI?.Invoke(true);
        LoadScreen.Show(title, 0f);
        yield return null; // the screen shows before the work starts

        if (!builtVillages.TryGetValue(to, out VillageWorld village))
        {
            IEnumerator build = BuildVillage(to, progress => LoadScreen.Show(title, progress * 0.7f));
            while (build.MoveNext()) yield return build.Current;
            village = builtVillages[to];
        }
        // Showing a village also brings its NavMesh back (NavMeshSurface.OnEnable); hiding it takes it away.
        village.Root.gameObject.SetActive(true);
        LoadScreen.Show(title, 0.7f);
        // Host: the village left keeps its NavMesh until the minions are moved, so their agents always stand on one.
        if (NetworkSession.IsAuthority && village.Surface == null)
        {
            AsyncOperation navMesh = BuildNavMeshAsync(village);
            while (!navMesh.isDone)
            {
                LoadScreen.Show(title, 0.7f + 0.25f * navMesh.progress);
                yield return null;
            }
        }
        yield return LoadScreen.WaitMinimum(); // before anyone arrives, so nothing happens there unseen
        // Host: the village left goes to sleep while its NavMesh is still there, so its guards walk back to their posts on it.
        if (NetworkSession.IsAuthority && villages.TryGetValue(CurrentVillage, out Village leaving)) leaving.SetAwake(false);
        if (builtVillages.TryGetValue(CurrentVillage, out VillageWorld left)) left.Root.gameObject.SetActive(false);
        village.LastVisit = ++visitCount;
        CurrentVillage = to;

        if (NetworkSession.IsAuthority)
        {
            if (villages.TryGetValue(to, out Village arriving)) arriving.SetAwake(true);
            else SetUpShared(village);
            MoveMinions(village, ArrivalPose(village, onward, 0).position);
            if (IsSpawned) sharedReadyVillage.Value = to;
        }
        // A client arrives once the host has the village ready, so it never sees it without its doors and minions.
        while (IsSpawned && sharedReadyVillage.Value != to) yield return null;

        MoveLocalPlayer(village, onward);
        ForgetVillagesLeftLongAgo();
        LoadScreen.Show(title, 1f);
        yield return null;
        LoadScreen.Hide();
        EventDeclarer.UsingUI?.Invoke(false);
        Travelling = false;
    }

    // Host: the village's own surface, with the settings of the generator's, collecting what is built on its root.
    private NavMeshSurface AddNavMeshSurface(VillageWorld village)
    {
        NavMeshSurface surface = village.Root.gameObject.AddComponent<NavMeshSurface>();
        surface.agentTypeID = navMeshSurface.agentTypeID;
        surface.collectObjects = CollectObjects.Children;
        surface.layerMask = navMeshSurface.layerMask;
        surface.useGeometry = navMeshSurface.useGeometry;
        surface.defaultArea = navMeshSurface.defaultArea;
        surface.ignoreNavMeshAgent = navMeshSurface.ignoreNavMeshAgent;
        surface.ignoreNavMeshObstacle = navMeshSurface.ignoreNavMeshObstacle;
        surface.overrideTileSize = navMeshSurface.overrideTileSize;
        surface.tileSize = navMeshSurface.tileSize;
        surface.overrideVoxelSize = navMeshSurface.overrideVoxelSize;
        surface.voxelSize = navMeshSurface.voxelSize;
        surface.minRegionArea = navMeshSurface.minRegionArea;
        surface.buildHeightMesh = navMeshSurface.buildHeightMesh;
        village.Surface = surface;
        return surface;
    }

    // Host: built on worker threads, so the loading screen keeps drawing.
    private AsyncOperation BuildNavMeshAsync(VillageWorld village)
    {
        NavMeshSurface surface = AddNavMeshSurface(village);
        surface.navMeshData = new NavMeshData(surface.agentTypeID) { name = village.Root.name };
        surface.AddData();
        return surface.UpdateNavMesh(surface.navMeshData);
    }

    /// <summary>
    /// Where a player arrives in a village, inside its edge: by the way back when going on, by the gate onward when
    /// coming back. Players arriving together stand side by side, in rows of three.
    /// </summary>
    private Pose ArrivalPose(VillageWorld world, bool onward, int playerNumber)
    {
        VillageLayout village = world.Layout;
        Vector3 edge = onward ? village.EntryPosition : village.GatePosition;
        Vector3 outward = WorldLayout.DirectionVector(onward ? village.EntryDirection : village.GateDirection);
        Vector3 side = new(outward.z, 0f, -outward.x);
        int row = playerNumber / 3, column = playerNumber % 3 - 1;
        Vector3 position = edge - outward * (ArrivalInset + row * ArrivalSpacing) + side * (column * ArrivalSpacing);
        return new Pose(OnGround(world, position) + Vector3.up * 0.5f, Quaternion.LookRotation(-outward));
    }

    /// <summary>
    /// Host, or offline: where a player appears as the game starts or as they join. In the first village that is by
    /// the level's spawn point, on the village's ground (SpawnPose); past it, where the party arrived.
    /// </summary>
    public bool TryGetStartPose(int playerNumber, out Pose pose)
    {
        pose = default;
        if (Layout == null || !builtVillages.TryGetValue(CurrentVillage, out VillageWorld village)) return false;
        pose = CurrentVillage == 0 ? SpawnPose(village, playerNumber) : ArrivalPose(village, onward: true, playerNumber);
        return true;
    }

    // In the first village: beside each other at the level's spawn point (at the centre without one), facing its way.
    // The seed shapes the land round the clearing, so a spot beyond its edge is brought in to it, and its height is
    // the village ground's.
    private Pose SpawnPose(VillageWorld world, int playerNumber)
    {
        VillageLayout village = world.Layout;
        float reach = village.Radius - ArrivalInset;
        PlayerSpawnPoint point = FindFirstObjectByType<PlayerSpawnPoint>();
        if (point != null && FlatDistance(point.transform.position, village.Center) > reach)
            Debug.LogWarning($"[World] the PlayerSpawnPoint lies {FlatDistance(point.transform.position, village.Center):F0} m from the first village's centre, beyond its clearing's {reach:F0} m; players start at that edge instead.", point);
        Quaternion facing = point != null ? Quaternion.Euler(0f, point.transform.eulerAngles.y, 0f) : Quaternion.identity;
        int row = playerNumber / 3, column = playerNumber % 3 - 1;
        Vector3 spot = (point != null ? point.transform.position : village.Center)
            + facing * new Vector3(column * ArrivalSpacing, 0f, -row * ArrivalSpacing);
        Vector3 fromCenter = spot - village.Center;
        fromCenter.y = 0f;
        if (fromCenter.magnitude > reach) spot = village.Center + fromCenter.normalized * reach;
        return new Pose(OnGround(world, spot) + Vector3.up * 0.5f, facing);
    }

    // Each machine moves its own player: online, the owner has the authority over its position.
    private void MoveLocalPlayer(VillageWorld village, bool onward)
    {
        PlayerStats player = PlayerStats.Instance;
        if (player == null) return;
        int playerNumber = IsSpawned ? (int)(NetworkManager.LocalClientId % 6) : 0;
        Pose pose = ArrivalPose(village, onward, playerNumber);
        player.GetComponent<PlayerMovement>().Teleport(pose.position, pose.rotation);
    }

    // Host: every minion comes along, around where the party arrives. Their AI runs on the host.
    private void MoveMinions(VillageWorld village, Vector3 arrival)
    {
        foreach (MinionStats minion in FindObjectsByType<MinionStats>(FindObjectsSortMode.None))
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * 3f;
            if (minion.TryGetComponent(out AIStateHandler stateHandler))
                stateHandler.Teleport(OnGround(village, arrival + new Vector3(offset.x, 0f, offset.y)));
        }
    }

    // Keeps the villages left most recently, up to villagesKeptBuilt, and destroys the others.
    private void ForgetVillagesLeftLongAgo()
    {
        List<int> left = new();
        foreach (KeyValuePair<int, VillageWorld> built in builtVillages)
            if (built.Key != CurrentVillage) left.Add(built.Key);
        left.Sort((a, b) => builtVillages[b].LastVisit.CompareTo(builtVillages[a].LastVisit));
        for (int i = villagesKeptBuilt; i < left.Count; i++) DestroyVillage(left[i]);
    }

    // Host: the living players (offline, the one player).
    private static List<PlayerStats> Party()
    {
        partyBuffer.Clear();
        if (!NetworkSession.IsOnline)
        {
            if (PlayerStats.Instance != null) partyBuffer.Add(PlayerStats.Instance);
            return partyBuffer;
        }
        foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            if (client.PlayerObject != null && client.PlayerObject.TryGetComponent(out PlayerStats player) && !player.Dead) partyBuffer.Add(player);
        return partyBuffer;
    }

    private bool PartyGathered(Vector3 edge, int direction)
    {
        List<PlayerStats> party = Party();
        if (party.Count == 0) return false;
        foreach (PlayerStats player in party)
            if (!InGateway(player.transform.position, edge, direction)) return false;
        return true;
    }

    /// <summary>Whether a position is in a gate's gateway: in its alcove, beyond the door.</summary>
    private bool InGateway(Vector3 position, Vector3 edge, int direction)
    {
        Vector3 outward = WorldLayout.DirectionVector(direction);
        Vector3 offset = position - edge;
        float along = Vector3.Dot(offset, outward);
        float across = Mathf.Abs(offset.x * outward.z - offset.z * outward.x);
        return along > cellSize + 0.5f && along < shape.GateAlcoveDepth + 1f && across < shape.DoorWidth * 0.5f + 0.5f;
    }

    /// <summary>A point in the current village's gateway, onward (the arena's) or back: where a test sends a player to travel.</summary>
    public Vector3 GatewayCenter(bool onward)
    {
        VillageLayout village = Layout.Villages[CurrentVillage];
        Vector3 edge = onward ? village.ArenaExitPosition : village.EntryPosition;
        Vector3 outward = WorldLayout.DirectionVector(onward ? village.GateDirection : village.EntryDirection);
        float along = (cellSize + 0.5f + shape.GateAlcoveDepth + 1f) * 0.5f;
        return OnGround(builtVillages[CurrentVillage], edge + outward * Mathf.Min(along, shape.GateAlcoveDepth - 0.5f)) + Vector3.up * 0.5f;
    }

    // Online, a player who steps into a gateway alone is told the party must gather there.
    private void ShowGatherNotice()
    {
        PlayerStats player = PlayerStats.Instance;
        if (player == null || !IsSpawned) return;
        VillageLayout village = Layout.Villages[CurrentVillage];
        bool inGateway = HasVillage(CurrentVillage + 1) && InGateway(player.transform.position, village.ArenaExitPosition, village.GateDirection)
            || village.HasWayBack && InGateway(player.transform.position, village.EntryPosition, village.EntryDirection);
        int shown = inGateway ? CurrentVillage : -1;
        if (shown == shownGatherNotice) return;
        shownGatherNotice = shown;
        if (inGateway && FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters("The whole party must gather at the gate to travel.", 3f);
    }
    #endregion

    private Biome_SO BiomeFor(Element element)
    {
        if (biomeByElement.TryGetValue(element, out Biome_SO biome)) return biome;
        throw new MissingReferenceException($"The WorldGenerator has no biome for {element}; add its Biome asset to the generator's list.");
    }
}
