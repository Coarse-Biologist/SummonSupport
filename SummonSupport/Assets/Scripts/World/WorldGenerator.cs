using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the world: a village and its elemental paths, each ending in a locked room, laid out by
/// <see cref="WorldLayout"/> from a seed. A new seed is drawn for each game.
///
/// Every machine builds the ground, walls, props and lore tablets itself from the seed (online, the host shares
/// it), so none of that crosses the network and a player who joins later builds the same world. The host alone
/// then builds the NavMesh, spawns what is shared (the rooms' doors and chests, the village gate) and starts the
/// village's storms.
///
/// The layout is drawn into a grid of cells: each cell is empty or belongs to the village, a path or a room. Each
/// region becomes one ground mesh coloured by its element's biome, and walls stand wherever a region meets empty
/// cells.
/// </summary>
public class WorldGenerator : NetworkBehaviour
{
    // As Map1's floor: abilities pass over the ground.
    private const string GroundLayer = "AbilityIgnore";
    private const int EmptyCell = 0;
    private const int VillageCell = 1;

    [SerializeField] private WorldShape shape = new();
    [SerializeField, Min(0.25f)] private float cellSize = 1f;
    [SerializeField, Min(0.5f)] private float wallHeight = 4f;

    [Header("Look")]
    [Tooltip("A URP Lit material; each region tints it with its biome's colours.")]
    [SerializeField] private Material groundMaterial;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Color villageGroundColor = new(0.45f, 0.5f, 0.35f);
    [SerializeField] private Color villageWallColor = new(0.4f, 0.38f, 0.35f);
    [Tooltip("The ground outside the paths, under the props.")]
    [SerializeField] private Color outsideGroundColor = new(0.15f, 0.16f, 0.14f);
    [SerializeField] private Biome_SO[] biomes = new Biome_SO[0];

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
    private int[,] cells;
    private Vector3 gridOrigin;
    private readonly Dictionary<Element, Biome_SO> biomeByElement = new();

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    // Before anything starts (the player, their minions), so the NavMesh is there for them.
    private void Awake()
    {
        if (!NetworkSession.IsOnline) Generate(NewSeed());
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) sharedSeed.Value = NewSeed();
        Generate(sharedSeed.Value);
    }

    private static int NewSeed() => new System.Random().Next();

    private void Generate(int seed)
    {
        if (Layout != null) return;
        foreach (Biome_SO biome in biomes) biomeByElement[biome.Element] = biome;
        Layout = new WorldLayout(seed, transform.position, shape);
        worldRoot = new GameObject($"World (seed {seed})").transform;
        worldRoot.SetParent(transform, true);

        VillageLayout village = Layout.Villages[0];
        DrawCells(village);
        BuildRegions(village);
        PlaceProps(village, new System.Random(seed));
        PlaceRoomFurniture(village);

        if (!NetworkSession.IsAuthority) return;
        navMeshSurface.BuildNavMesh();
        StartCoroutine(SetUpShared(village));
    }

    #region Grid
    private int PathRegion(int path) => VillageCell + 1 + path;
    private int RoomRegion(VillageLayout village, int path) => VillageCell + 1 + village.Paths.Count + path;

    private void DrawCells(VillageLayout village)
    {
        Vector3 min = village.Center - Vector3.one * village.Radius;
        Vector3 max = village.Center + Vector3.one * village.Radius;
        foreach (PathLayout path in village.Paths)
        {
            foreach (Vector3 point in path.Points)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            min = Vector3.Min(min, path.RoomCenter);
            max = Vector3.Max(max, path.RoomCenter);
        }
        float margin = shape.PathWidthMax + shape.RoomSize + 10f;
        gridOrigin = new Vector3(min.x - margin, transform.position.y, min.z - margin);
        cells = new int[Mathf.CeilToInt((max.x - min.x + 2 * margin) / cellSize), Mathf.CeilToInt((max.z - min.z + 2 * margin) / cellSize)];

        DrawDisc(village.Center, village.Radius, VillageCell);
        // The gate's alcove, just out of the village's edge.
        Vector3 gateOut = WorldLayout.DirectionVector(village.GateDirection);
        DrawRect(village.GatePosition + gateOut * 2f, gateOut, 2.5f, shape.DoorWidth * 0.5f, VillageCell);

        for (int p = 0; p < village.Paths.Count; p++)
        {
            PathLayout path = village.Paths[p];
            for (int k = 1; k < path.Points.Length; k++)
                DrawSegment(path.Points[k - 1], path.Points[k], path.Width * 0.5f, PathRegion(p));
            float half = shape.RoomSize * 0.5f;
            DrawRect(path.RoomCenter, path.DoorFacing, half, half, RoomRegion(village, p));
            // The door's passage, reaching a cell into the path and the room so it joins both.
            DrawRect(path.DoorPosition, path.DoorFacing, shape.DoorGap * 0.5f + cellSize, shape.DoorWidth * 0.5f, RoomRegion(village, p));
        }
    }

    private Vector3 CellCenter(int x, int z) => gridOrigin + new Vector3((x + 0.5f) * cellSize, 0f, (z + 0.5f) * cellSize);

    private int CellAt(Vector3 position)
    {
        int x = Mathf.FloorToInt((position.x - gridOrigin.x) / cellSize);
        int z = Mathf.FloorToInt((position.z - gridOrigin.z) / cellSize);
        return x >= 0 && z >= 0 && x < cells.GetLength(0) && z < cells.GetLength(1) ? cells[x, z] : EmptyCell;
    }

    // Calls fill for every cell whose centre lies in the box min..max (only x and z count).
    private void ForCellsIn(Vector3 min, Vector3 max, System.Action<int, int, Vector3> fill)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - gridOrigin.x) / cellSize));
        int z0 = Mathf.Max(0, Mathf.FloorToInt((min.z - gridOrigin.z) / cellSize));
        int x1 = Mathf.Min(cells.GetLength(0) - 1, Mathf.CeilToInt((max.x - gridOrigin.x) / cellSize));
        int z1 = Mathf.Min(cells.GetLength(1) - 1, Mathf.CeilToInt((max.z - gridOrigin.z) / cellSize));
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                fill(x, z, CellCenter(x, z));
    }

    private void DrawDisc(Vector3 center, float radius, int region)
    {
        Vector3 extent = new(radius, 0f, radius);
        ForCellsIn(center - extent, center + extent, (x, z, c) =>
        {
            if (cells[x, z] == EmptyCell && FlatDistance(c, center) <= radius) cells[x, z] = region;
        });
    }

    private void DrawSegment(Vector3 a, Vector3 b, float halfWidth, int region)
    {
        Vector3 extent = new(halfWidth, 0f, halfWidth);
        ForCellsIn(Vector3.Min(a, b) - extent, Vector3.Max(a, b) + extent, (x, z, c) =>
        {
            if (cells[x, z] == EmptyCell && DistanceToSegment(c, a, b) <= halfWidth) cells[x, z] = region;
        });
    }

    // A rectangle facing along forward; it takes its cells from whatever was there.
    private void DrawRect(Vector3 center, Vector3 forward, float halfLength, float halfWidth, int region)
    {
        Vector3 side = new(forward.z, 0f, -forward.x);
        float reach = halfLength + halfWidth;
        Vector3 extent = new(reach, 0f, reach);
        ForCellsIn(center - extent, center + extent, (x, z, c) =>
        {
            Vector3 offset = c - center;
            offset.y = 0f;
            if (Mathf.Abs(Vector3.Dot(offset, forward)) <= halfLength && Mathf.Abs(Vector3.Dot(offset, side)) <= halfWidth) cells[x, z] = region;
        });
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector2 p = new(point.x, point.z), s = new(a.x, a.z), e = new(b.x, b.z);
        Vector2 segment = e - s;
        float t = segment.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - s, segment) / segment.sqrMagnitude) : 0f;
        return Vector2.Distance(p, s + segment * t);
    }
    #endregion

    #region Meshes
    private void BuildRegions(VillageLayout village)
    {
        int regionCount = VillageCell + 1 + village.Paths.Count * 2;
        MeshBuilder[] grounds = new MeshBuilder[regionCount];
        MeshBuilder[] walls = new MeshBuilder[regionCount];
        for (int r = VillageCell; r < regionCount; r++)
        {
            grounds[r] = new MeshBuilder();
            walls[r] = new MeshBuilder();
        }

        int width = cells.GetLength(0), depth = cells.GetLength(1);
        for (int z = 0; z < depth; z++)
        {
            // Ground: one quad per run of cells of the same region along x.
            int x = 0;
            while (x < width)
            {
                int region = cells[x, z];
                int start = x;
                while (x < width && cells[x, z] == region) x++;
                if (region != EmptyCell) grounds[region].AddGroundQuad(CellCorner(start, z), (x - start) * cellSize, cellSize);
            }
            // Walls: wherever a region's cell meets an empty one.
            for (x = 0; x < width; x++)
            {
                int region = cells[x, z];
                if (region == EmptyCell) continue;
                if (x == 0 || cells[x - 1, z] == EmptyCell) walls[region].AddWall(CellCorner(x, z), CellCorner(x, z + 1), wallHeight);
                if (x == width - 1 || cells[x + 1, z] == EmptyCell) walls[region].AddWall(CellCorner(x + 1, z), CellCorner(x + 1, z + 1), wallHeight);
                if (z == 0 || cells[x, z - 1] == EmptyCell) walls[region].AddWall(CellCorner(x, z), CellCorner(x + 1, z), wallHeight);
                if (z == depth - 1 || cells[x, z + 1] == EmptyCell) walls[region].AddWall(CellCorner(x, z + 1), CellCorner(x + 1, z + 1), wallHeight);
            }
        }

        // The ground outside, a little lower, under the props that stand there.
        MeshBuilder outside = new();
        // In tiles: physics handles triangles over 500 m across poorly.
        const float tile = 100f;
        for (float x = 0f; x < width * cellSize; x += tile)
            for (float z = 0f; z < depth * cellSize; z += tile)
                outside.AddGroundQuad(gridOrigin + new Vector3(x, -0.05f, z), Mathf.Min(tile, width * cellSize - x), Mathf.Min(tile, depth * cellSize - z));
        AddRegionObject("Outside", outside, groundMaterial, outsideGroundColor, LayerMask.NameToLayer(GroundLayer));

        int groundLayer = LayerMask.NameToLayer(GroundLayer);
        AddRegionObject("Village ground", grounds[VillageCell], groundMaterial, villageGroundColor, groundLayer);
        AddRegionObject("Village walls", walls[VillageCell], wallMaterial, villageWallColor, 0);
        for (int p = 0; p < village.Paths.Count; p++)
        {
            Biome_SO biome = BiomeFor(village.Paths[p].Element);
            foreach (int region in new[] { PathRegion(p), RoomRegion(village, p) })
            {
                string place = region == PathRegion(p) ? "path" : "room";
                AddRegionObject($"{biome.Element} {place} ground", grounds[region], groundMaterial, biome.GroundColor, groundLayer);
                AddRegionObject($"{biome.Element} {place} walls", walls[region], wallMaterial, biome.WallColor, 0);
            }
        }
    }

    private Vector3 CellCorner(int x, int z) => gridOrigin + new Vector3(x * cellSize, 0f, z * cellSize);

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

    /// <summary>Collects quads into one mesh.</summary>
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> triangles = new();

        public bool IsEmpty => vertices.Count == 0;

        public void AddGroundQuad(Vector3 corner, float sizeX, float sizeZ) =>
            AddQuad(corner, corner + new Vector3(0f, 0f, sizeZ), corner + new Vector3(sizeX, 0f, sizeZ), corner + new Vector3(sizeX, 0f, 0f));

        // Two-sided, so it shows and blocks from both sides.
        public void AddWall(Vector3 from, Vector3 to, float height)
        {
            Vector3 up = Vector3.up * height;
            AddQuad(from, from + up, to + up, to);
            AddQuad(to, to + up, from + up, from);
        }

        private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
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
            float chancePerPoint = biome.PropDensity * shape.PathSampleSpacing;

            for (int k = 1; k < path.Points.Length; k++)
            {
                Vector3 along = (path.Points[k] - path.Points[k - 1]).normalized;
                Vector3 side = new(along.z, 0f, -along.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    for (float roll = chancePerPoint; roll > 0f; roll--)
                    {
                        if (random.NextDouble() > roll) continue;
                        float outward = 1f + (float)random.NextDouble() * 4f;
                        float alongOffset = (float)random.NextDouble() * shape.PathSampleSpacing;
                        GameObject prefab = biome.Props[random.Next(biome.Props.Length)];
                        float yaw = (float)random.NextDouble() * 360f;
                        if (prefab == null) continue;

                        // Clear of the wall by the prop's own size, so big rocks don't reach into the path.
                        GameObject prop = Instantiate(prefab, Vector3.zero, Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation, holder);
                        float radius = PropRadius(prop);
                        Vector3 position = path.Points[k] + side * (s * (path.Width * 0.5f + radius + outward)) + along * alongOffset;
                        if (!ClearOfRegions(position, radius))
                        {
                            Destroy(prop);
                            continue;
                        }
                        position.y = transform.position.y;
                        prop.transform.position = position;
                    }
                }
            }
        }
    }

    // How far a prop reaches sideways from where it stands.
    private static float PropRadius(GameObject prop)
    {
        Renderer[] renderers = prop.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0f;
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        Vector3 offset = bounds.center - prop.transform.position;
        return Mathf.Max(Mathf.Abs(offset.x) + bounds.extents.x, Mathf.Abs(offset.z) + bounds.extents.z);
    }

    // Whether a circle around the position touches none of the village's, paths' or rooms' cells.
    private bool ClearOfRegions(Vector3 position, float radius)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector3 edge = position + WorldLayout.DirectionVector(i) * radius;
            if (CellAt(edge) != EmptyCell) return false;
        }
        return CellAt(position) == EmptyCell;
    }

    // What each machine places in the rooms itself: the lore tablet and the sealed door.
    private void PlaceRoomFurniture(VillageLayout village)
    {
        foreach (PathLayout path in village.Paths)
        {
            Biome_SO biome = BiomeFor(path.Element);
            Vector3 side = new(path.DoorFacing.z, 0f, -path.DoorFacing.x);
            float inside = shape.RoomSize * 0.5f - 1f;

            GameObject tablet = Instantiate(loreTabletPrefab, path.RoomCenter + side * inside, Quaternion.LookRotation(-side), worldRoot);
            tablet.GetComponent<LoreTablet>().SetLore(string.IsNullOrEmpty(biome.Lore) ? $"The {biome.Element} room. (Its lore is still to be written.)" : biome.Lore);

            Instantiate(sealedDoorPrefab, path.RoomCenter + path.DoorFacing * (shape.RoomSize * 0.5f - 0.3f), Quaternion.LookRotation(-path.DoorFacing), worldRoot);
        }
    }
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
            SpawnShared(doorPrefab, HingePosition(path.DoorPosition, path.DoorFacing), Quaternion.LookRotation(path.DoorFacing), door => door.GetComponent<DoorHandler>().Configure(true, path.Element));
            SpawnShared(chestPrefab, path.RoomCenter, Quaternion.LookRotation(-path.DoorFacing), chest => chest.GetComponent<LootChest>().Configure(path.Element));

            SpawnLocationInfo stormPoint = new GameObject($"{biome.Element} storm").AddComponent<SpawnLocationInfo>();
            stormPoint.transform.SetParent(worldRoot, false);
            stormPoint.transform.position = path.StormSpawn;
            stormPoint.Configure(biome.Creatures, path.Element, 100 - biome.PhysicalShare, biome.PhysicalType,
                Balance.StormWaves, Balance.StormCreaturesPerWave, Balance.StormSecondsPerWave, path.Width * 0.3f, 1f, villageCenter);
            villageStorms.Add(new VillageStorms.Storm { Point = stormPoint, Direction = path.Direction });
        }

        Vector3 gateOut = WorldLayout.DirectionVector(village.GateDirection);
        DoorHandler gate = SpawnShared(doorPrefab, HingePosition(village.GatePosition + gateOut * cellSize, gateOut), Quaternion.LookRotation(gateOut),
            door => door.GetComponent<DoorHandler>().Configure(true, Element.None)).GetComponent<DoorHandler>();

        storms.Begin(villageStorms, gate);
    }

    // The door prefab's root is its hinge, at its left edge as seen walking through; it is DoorWidth wide.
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
