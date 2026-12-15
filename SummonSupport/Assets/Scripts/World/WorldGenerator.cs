using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the world: a village and its elemental paths, each ending in a locked room, laid out by
/// <see cref="WorldLayout"/> from a seed. A new seed is drawn for each game, unless a fixed seed is set to
/// reproduce one world.
///
/// Every machine builds the ground, walls, props and lore tablets itself from the seed (online, the host shares
/// it), so none of that crosses the network and a player who joins later builds the same world. The host alone
/// then builds the NavMesh, spawns what is shared (the rooms' doors and chests, the village gate) and starts the
/// village's storms.
///
/// <see cref="WorldTerrain"/> works out the ground from the layout: a grid of cells, each empty or belonging to the
/// village, a path or a room, with the height of every corner. Each region becomes one ground mesh coloured by its
/// element's biome, walls of varying height stand wherever a region meets the outside, climbing paths rise into
/// mountains, and pools of liquid lie in the paths whose biomes have them.
///
/// In the editor, the component's context menu builds a preview of the static world (ground, walls, props, room
/// furniture) without entering play mode; the preview is never saved into the scene.
/// </summary>
public class WorldGenerator : NetworkBehaviour
{
    // As Map1's floor: abilities pass over the ground.
    private const string GroundLayer = "AbilityIgnore";
    private const int PoolSides = 20;
    private const float MountainPropShare = 0.05f; // props per square metre of mountain, as a share of a biome's per metre of path edge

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
    [Tooltip("A URP Lit material; each region tints it with its biome's colours.")]
    [SerializeField] private Material groundMaterial;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Color villageGroundColor = new(0.45f, 0.5f, 0.35f);
    [SerializeField] private Color villageWallColor = new(0.4f, 0.38f, 0.35f);
    [Tooltip("The ground outside the paths, under the props.")]
    [SerializeField] private Color outsideGroundColor = new(0.15f, 0.16f, 0.14f);
    [Tooltip("How strongly the ground takes its region's colour: 0 shows the material's own colour, 1 the full tint.")]
    [SerializeField, Range(0f, 1f)] private float groundTintStrength = 1f;
    [Tooltip("How strongly the walls take their region's colour: 0 shows the material's own colour, 1 the full tint.")]
    [SerializeField, Range(0f, 1f)] private float wallTintStrength = 1f;
    [SerializeField] private Biome_SO[] biomes = new Biome_SO[0];

    [Header("Props")]
    [Tooltip("Multiplies every biome's prop density.")]
    [SerializeField, Min(0)] private float propDensityMultiplier = 1f;
    [Tooltip("Smallest random scale of a prop.")]
    [SerializeField, Min(0.1f)] private float propScaleMin = 1f;
    [Tooltip("Largest random scale of a prop.")]
    [SerializeField, Min(0.1f)] private float propScaleMax = 1f;
    [Tooltip("Least gap between a path's wall and the nearest edge of a prop, in metres.")]
    [SerializeField, Min(0)] private float propClearance = 1f;
    [Tooltip("How deep the band of props beyond the clearance is, in metres.")]
    [SerializeField, Min(0)] private float propSpread = 4f;

    [Header("Room and gate pieces")]
    [Tooltip("Network prefab with a DoorHandler: the rooms' doors and the village gate. Its root is its hinge, at its left edge; it is DoorWidth wide.")]
    [SerializeField] private GameObject doorPrefab;
    [Tooltip("Network prefab with a LootChest.")]
    [SerializeField] private GameObject chestPrefab;
    [Tooltip("Local prefab with a LoreTablet.")]
    [SerializeField] private GameObject loreTabletPrefab;
    [Tooltip("Local prefab: the door at the back of each room that cannot be opened.")]
    [SerializeField] private GameObject sealedDoorPrefab;

    [Header("Host")]
    [SerializeField] private NavMeshSurface navMeshSurface;
    [SerializeField] private VillageStorms storms;

    private readonly NetworkVariable<int> sharedSeed = new();

    public WorldLayout Layout { get; private set; }

    private Transform worldRoot;
    private WorldTerrain terrain;
    private Material liquidMaterial; // made from the ground material, glowing where a pool's biome says so
    private readonly Dictionary<Element, Biome_SO> biomeByElement = new();
    private readonly Dictionary<GameObject, float> propRadius = new();

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    // Before anything starts (the player, their minions), so the NavMesh is there for them.
    private void Awake()
    {
        if (!NetworkSession.IsOnline) Generate(SeedForNewWorld());
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) sharedSeed.Value = SeedForNewWorld();
        Generate(sharedSeed.Value);
    }

    private int SeedForNewWorld() => useFixedSeed ? fixedSeed : new System.Random().Next();

    private void OnValidate()
    {
        shape.Validate();
        propScaleMax = Mathf.Max(propScaleMax, propScaleMin);
        // The door's passage and the gate's alcove need at least two cells across.
        cellSize = Mathf.Min(cellSize, shape.DoorWidth * 0.5f);
    }

    public override void OnDestroy()
    {
        if (liquidMaterial != null) Destroy(liquidMaterial);
        base.OnDestroy();
    }

    private void Generate(int seed)
    {
        if (Layout != null) return;
        BuildStaticWorld(seed);
        if (!NetworkSession.IsAuthority) return;
        navMeshSurface.BuildNavMesh();
        StartCoroutine(SetUpShared(Layout.Villages[0]));
    }

    // What every machine builds itself from the seed: ground, walls, props and room furniture.
    private void BuildStaticWorld(int seed)
    {
        biomeByElement.Clear();
        foreach (Biome_SO biome in biomes) biomeByElement[biome.Element] = biome;
        Layout = new WorldLayout(seed, transform.position, shape);
        worldRoot = new GameObject($"World (seed {seed})").transform;
        worldRoot.SetParent(transform, true);

        VillageLayout village = Layout.Villages[0];
        float margin = shape.PathWidthMax + shape.RoomSize + propClearance + propSpread + outsideMargin;
        terrain = new WorldTerrain(village, shape, BiomeFor, cellSize, margin, transform.position, seed);
        BuildGround(village);
        BuildPools();
        System.Random propRandom = new(seed);
        PlaceProps(village, propRandom);
        PlaceMountainProps(village, propRandom);
        PlaceRoomFurniture(village);
    }

#if UNITY_EDITOR
    [ContextMenu("Regenerate preview")]
    private void RegeneratePreview()
    {
        ClearPreview();
        BuildStaticWorld(SeedForNewWorld());
        // Never saved into the scene; the meshes and the liquid material too, as they are not assets.
        foreach (Transform part in worldRoot.GetComponentsInChildren<Transform>(true)) part.gameObject.hideFlags = HideFlags.DontSave;
        foreach (MeshFilter filter in worldRoot.GetComponentsInChildren<MeshFilter>(true))
            if (!UnityEditor.AssetDatabase.Contains(filter.sharedMesh)) filter.sharedMesh.hideFlags = HideFlags.DontSave;
        if (liquidMaterial != null) liquidMaterial.hideFlags = HideFlags.DontSave;
        UnityEditor.EditorApplication.playModeStateChanged += ClearPreviewBeforePlay;
        Debug.Log($"World preview built with seed {Layout.Seed}.", this);
    }

    [ContextMenu("Clear preview")]
    private void ClearPreview()
    {
        UnityEditor.EditorApplication.playModeStateChanged -= ClearPreviewBeforePlay;
        Layout = null;
        worldRoot = null;
        terrain = null;
        if (liquidMaterial != null) DestroyImmediate(liquidMaterial);
        // Found by their flag, so a preview survives losing its reference when scripts recompile.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if ((child.hideFlags & HideFlags.DontSave) == 0) continue;
            foreach (MeshFilter filter in child.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null && (filter.sharedMesh.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(filter.sharedMesh);
            DestroyImmediate(child);
        }
    }

    private void ClearPreviewBeforePlay(UnityEditor.PlayModeStateChange change)
    {
        if (change == UnityEditor.PlayModeStateChange.ExitingEditMode && this != null) ClearPreview();
    }
#endif

    #region Ground
    private void BuildGround(VillageLayout village)
    {
        int regionCount = terrain.RegionCount;
        MeshBuilder[] grounds = new MeshBuilder[regionCount];
        MeshBuilder[] walls = new MeshBuilder[regionCount];
        for (int r = WorldTerrain.VillageCell; r < regionCount; r++)
        {
            grounds[r] = new MeshBuilder();
            walls[r] = new MeshBuilder();
        }
        MeshBuilder outside = new();
        MeshBuilder[] hills = new MeshBuilder[village.Paths.Count];

        int width = terrain.Width, depth = terrain.Depth;
        for (int z = 0; z < depth; z++)
        {
            // Ground: a level run of cells of the same region along x is one quad; a sloping cell is its own quad.
            int x = 0;
            while (x < width)
            {
                int region = terrain.Cell(x, z);
                bool outsideCell = region == WorldTerrain.EmptyCell;
                if (!IsLevel(x, z, outsideCell, out float height))
                {
                    MeshBuilder target = outsideCell ? Hill(hills, x, z) : grounds[region];
                    target.AddQuad(terrain.Corner(x, z, outsideCell), terrain.Corner(x, z + 1, outsideCell), terrain.Corner(x + 1, z + 1, outsideCell), terrain.Corner(x + 1, z, outsideCell));
                    x++;
                    continue;
                }
                int start = x;
                int maxRun = Mathf.Max(1, Mathf.FloorToInt(outsideTileSize / cellSize));
                x++;
                while (x < width && x - start < maxRun && terrain.Cell(x, z) == region && IsLevel(x, z, outsideCell, out float next) && next == height) x++;
                Vector3 corner = terrain.Corner(start, z, outsideCell);
                (outsideCell ? outside : grounds[region]).AddGroundQuad(corner, (x - start) * cellSize, cellSize);
            }
            // Walls: wherever a region's cell meets the outside.
            for (x = 0; x < width; x++)
            {
                int region = terrain.Cell(x, z);
                if (region == WorldTerrain.EmptyCell) continue;
                if (x == 0 || terrain.Cell(x - 1, z) == WorldTerrain.EmptyCell) AddWall(walls[region], region, x, z, x, z + 1);
                if (x == width - 1 || terrain.Cell(x + 1, z) == WorldTerrain.EmptyCell) AddWall(walls[region], region, x + 1, z, x + 1, z + 1);
                if (z == 0 || terrain.Cell(x, z - 1) == WorldTerrain.EmptyCell) AddWall(walls[region], region, x, z, x + 1, z);
                if (z == depth - 1 || terrain.Cell(x, z + 1) == WorldTerrain.EmptyCell) AddWall(walls[region], region, x, z + 1, x + 1, z + 1);
            }
        }

        int groundLayer = LayerMask.NameToLayer(GroundLayer);
        AddRegionObject("Outside", outside, groundMaterial, Tint(outsideGroundColor, groundTintStrength), groundLayer);
        AddRegionObject("Village ground", grounds[WorldTerrain.VillageCell], groundMaterial, Tint(villageGroundColor, groundTintStrength), groundLayer);
        AddRegionObject("Village walls", walls[WorldTerrain.VillageCell], wallMaterial, Tint(villageWallColor, wallTintStrength), 0);
        for (int p = 0; p < village.Paths.Count; p++)
        {
            Biome_SO biome = BiomeFor(village.Paths[p].Element);
            foreach (int region in new[] { terrain.PathRegion(p), terrain.RoomRegion(p) })
            {
                string place = region == terrain.PathRegion(p) ? "path" : "room";
                AddRegionObject($"{biome.Element} {place} ground", grounds[region], groundMaterial, Tint(biome.GroundColor, groundTintStrength), groundLayer);
                AddRegionObject($"{biome.Element} {place} walls", walls[region], wallMaterial, Tint(biome.WallColor, wallTintStrength), 0);
            }
            if (hills[p] != null) AddRegionObject($"{biome.Element} mountain", hills[p], groundMaterial, Tint(biome.MountainColor, groundTintStrength), groundLayer);
        }
    }

    // Whether a cell's four corners stand at one height (of its region's ground, or of the outside), and which.
    private bool IsLevel(int x, int z, bool outside, out float height)
    {
        height = outside ? terrain.OutsideHeight(x, z) : terrain.GroundHeight(x, z);
        return outside
            ? terrain.OutsideHeight(x + 1, z) == height && terrain.OutsideHeight(x, z + 1) == height && terrain.OutsideHeight(x + 1, z + 1) == height
            : terrain.GroundHeight(x + 1, z) == height && terrain.GroundHeight(x, z + 1) == height && terrain.GroundHeight(x + 1, z + 1) == height;
    }

    // The mesh of the mountain an outside cell's slope belongs to.
    private MeshBuilder Hill(MeshBuilder[] hills, int x, int z)
    {
        int owner = Mathf.Max(Mathf.Max(terrain.HillOwner(x, z), terrain.HillOwner(x + 1, z)), Mathf.Max(terrain.HillOwner(x, z + 1), terrain.HillOwner(x + 1, z + 1)));
        return hills[owner] ??= new MeshBuilder();
    }

    // A wall along one cell edge, from corner a to corner b. It reaches from the lower of the region's ground and the
    // outside up to its own height above the ground, or to the outside ground where a mountain stands higher.
    private void AddWall(MeshBuilder walls, int region, int ax, int az, int bx, int bz)
    {
        Vector3 a = terrain.Corner(ax, az, false), b = terrain.Corner(bx, bz, false);
        float aOutside = terrain.OutsideHeight(ax, az) + terrain.Origin.y, bOutside = terrain.OutsideHeight(bx, bz) + terrain.Origin.y;
        float multiplier = region == WorldTerrain.VillageCell ? 1f : BiomeFor(Layout.Villages[0].Paths[terrain.PathOf(region)].Element).WallHeightMultiplier;
        walls.AddWall(
            new Vector3(a.x, Mathf.Min(a.y, aOutside), a.z), new Vector3(a.x, Mathf.Max(a.y + WallHeightAt(a, multiplier), aOutside), a.z),
            new Vector3(b.x, Mathf.Max(b.y + WallHeightAt(b, multiplier), bOutside), b.z), new Vector3(b.x, Mathf.Min(b.y, bOutside), b.z));
    }

    private float WallHeightAt(Vector3 corner, float multiplier) =>
        Mathf.Max(0.5f, (wallHeight + wallHeightVariation * terrain.Noise(corner, wallVariationScale, 2)) * multiplier);

    // White leaves the material's own colour.
    private static Color Tint(Color color, float strength) => Color.Lerp(Color.white, color, strength);

    private void AddRegionObject(string name, MeshBuilder builder, Material material, Color color, int layer)
    {
        if (builder.IsEmpty) return;
        GameObject region = new(name) { layer = layer };
        region.transform.SetParent(worldRoot, false);
        Mesh mesh = builder.ToMesh(name);
        region.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer meshRenderer = region.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        MaterialPropertyBlock block = new();
        block.SetColor("_BaseColor", color);
        meshRenderer.SetPropertyBlock(block);
        region.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // Each pool's liquid: a disc at its surface, over the bowl WorldTerrain dug, with a trigger that hurts whoever
    // stands in it if its biome says so. The NavMesh ignores it: creatures walk the bowl's floor.
    private void BuildPools()
    {
        if (terrain.Pools.Count == 0) return;
        if (liquidMaterial == null)
        {
            liquidMaterial = new Material(groundMaterial) { name = "Liquid (generated)" };
            liquidMaterial.EnableKeyword("_EMISSION");
            liquidMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            liquidMaterial.SetFloat("_Smoothness", 0.9f);
        }
        Transform holder = new GameObject("Pools").transform;
        holder.SetParent(worldRoot, false);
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
            liquid.AddComponent<MeshFilter>().sharedMesh = disc.ToMesh(liquid.name);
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
            liquid.AddComponent<TerrainPool>().Configure(pool.Element, biome.PoolDamagePerSecond);
        }
    }

    /// <summary>Collects quads into one mesh.</summary>
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> triangles = new();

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
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new() { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
    #endregion

    #region Props and furniture
    // Props of each path's biome, scattered in a band just outside its walls.
    private void PlaceProps(VillageLayout village, System.Random random)
    {
        foreach (PathLayout path in village.Paths)
        {
            Biome_SO biome = BiomeFor(path.Element);
            if (biome.Props.Length == 0) continue;
            Transform holder = new GameObject($"{biome.Element} props").transform;
            holder.SetParent(worldRoot, false);
            float chancePerPoint = biome.PropDensity * propDensityMultiplier * shape.PathSampleSpacing;

            for (int k = 1; k < path.Points.Length; k++)
            {
                Vector3 along = (path.Points[k] - path.Points[k - 1]).normalized;
                Vector3 side = new(along.z, 0f, -along.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    for (float roll = chancePerPoint; roll > 0f; roll--)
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
    private void PlaceMountainProps(VillageLayout village, System.Random random)
    {
        foreach (PathLayout path in village.Paths)
        {
            Biome_SO biome = BiomeFor(path.Element);
            if (biome.Elevation <= 0f || biome.Props.Length == 0) continue;
            Transform holder = new GameObject($"{biome.Element} mountain props").transform;
            holder.SetParent(worldRoot, false);
            float area = Mathf.PI * biome.MountainRadius * biome.MountainRadius;
            int count = Mathf.RoundToInt(area * biome.PropDensity * propDensityMultiplier * MountainPropShare);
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

    // What each machine places in the rooms itself: the lore tablet and the sealed door.
    private void PlaceRoomFurniture(VillageLayout village)
    {
        foreach (PathLayout path in village.Paths)
        {
            Biome_SO biome = BiomeFor(path.Element);
            Vector3 side = new(path.DoorFacing.z, 0f, -path.DoorFacing.x);
            float inside = shape.RoomSize * 0.5f - 1f;

            GameObject tablet = Instantiate(loreTabletPrefab, OnGround(path.RoomCenter + side * inside), Quaternion.LookRotation(-side), worldRoot);
            tablet.GetComponent<LoreTablet>().SetLore(string.IsNullOrEmpty(biome.Lore) ? $"The {biome.Element} room. (Its lore is still to be written.)" : biome.Lore);

            Instantiate(sealedDoorPrefab, OnGround(path.RoomCenter + path.DoorFacing * (shape.RoomSize * 0.5f - 0.3f)), Quaternion.LookRotation(-path.DoorFacing), worldRoot);
        }
    }

    // The point on the ground of the village, path or room under it (see WorldTerrain.GroundHeightAt: inside them only).
    private Vector3 OnGround(Vector3 position) => new(position.x, terrain.GroundHeightAt(position), position.z);
    #endregion

    #region Host
    private IEnumerator SetUpShared(VillageLayout village)
    {
        // Spawning network objects is left until the generator's own spawn has finished.
        yield return null;

        Transform villageCenter = new GameObject("Village center").transform;
        villageCenter.SetParent(worldRoot, false);
        villageCenter.position = village.Center;

        List<VillageStorms.Storm> villageStorms = new();
        foreach (PathLayout path in village.Paths)
        {
            Biome_SO biome = BiomeFor(path.Element);
            SpawnShared(doorPrefab, HingePosition(OnGround(path.DoorPosition), path.DoorFacing), Quaternion.LookRotation(path.DoorFacing), door => door.GetComponent<DoorHandler>().Configure(true, path.Element));
            SpawnShared(chestPrefab, OnGround(path.RoomCenter), Quaternion.LookRotation(-path.DoorFacing), chest => chest.GetComponent<LootChest>().Configure(path.Element));

            SpawnLocationInfo stormPoint = new GameObject($"{biome.Element} storm").AddComponent<SpawnLocationInfo>();
            stormPoint.transform.SetParent(worldRoot, false);
            stormPoint.transform.position = OnGround(path.StormSpawn);
            stormPoint.Configure(biome.Creatures, path.Element, 100 - biome.PhysicalShare, biome.PhysicalType,
                Balance.StormWaves, Balance.StormCreaturesPerWave, Balance.StormSecondsPerWave, path.StormRadius, 1f, villageCenter);
            villageStorms.Add(new VillageStorms.Storm { Point = stormPoint, Direction = path.Direction });
        }

        Vector3 gateOut = WorldLayout.DirectionVector(village.GateDirection);
        DoorHandler gate = SpawnShared(doorPrefab, HingePosition(OnGround(village.GatePosition + gateOut * cellSize), gateOut), Quaternion.LookRotation(gateOut),
            door => door.GetComponent<DoorHandler>().Configure(true, Element.None)).GetComponent<DoorHandler>();

        storms.Begin(villageStorms, gate);
    }

    // The door prefab's root is its hinge, at its left edge as seen walking through; it is DoorWidth wide. The hinge
    // takes the height of the door's centre: it stands on the passage's edge, where the ground grid has no region.
    private Vector3 HingePosition(Vector3 doorCenter, Vector3 through) => doorCenter - new Vector3(through.z, 0f, -through.x) * (shape.DoorWidth * 0.5f);

    // Configured before it is spawned, so its OnNetworkSpawn shares the settings with every machine.
    private static GameObject SpawnShared(GameObject prefab, Vector3 position, Quaternion rotation, System.Action<GameObject> configure)
    {
        GameObject instance = Instantiate(prefab, position, rotation);
        configure(instance);
        if (NetworkSession.IsOnline) instance.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        return instance;
    }
    #endregion

    private Biome_SO BiomeFor(Element element)
    {
        if (biomeByElement.TryGetValue(element, out Biome_SO biome)) return biome;
        throw new MissingReferenceException($"The WorldGenerator has no biome for {element}; add its Biome asset to the generator's list.");
    }
}
