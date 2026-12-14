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
/// The layout is drawn into a grid of cells: each cell is empty or belongs to the village, a path or a room. Each
/// region becomes one ground mesh coloured by its element's biome, and walls stand wherever a region meets empty
/// cells.
///
/// In the editor, the component's context menu builds a preview of the static world (ground, walls, props, room
/// furniture) without entering play mode; the preview is never saved into the scene.
/// </summary>
public class WorldGenerator : NetworkBehaviour
{
    // As Map1's floor: abilities pass over the ground.
    private const string GroundLayer = "AbilityIgnore";
    private const int EmptyCell = 0;
    private const int VillageCell = 1;

    [Header("Seed")]
    [Tooltip("Off: a new world for each game. On: always the world of Fixed Seed, to reproduce or test one world. A world's seed is in the name of its root object.")]
    [SerializeField] private bool useFixedSeed;
    [SerializeField] private int fixedSeed;

    [Tooltip("The layout: villages, paths, rooms and where storms gather.")]
    [SerializeField] private WorldShape shape = new();

    [Header("Grid and walls")]
    [Tooltip("Side of a ground cell, in metres. Smaller cells follow the curves more closely but build more geometry.")]
    [SerializeField, Range(0.25f, 2f)] private float cellSize = 1f;
    [Tooltip("Height of the walls around the village, paths and rooms, in metres.")]
    [SerializeField, Min(0.5f)] private float wallHeight = 4f;
    [Tooltip("Outside ground beyond the outermost props, in metres.")]
    [SerializeField, Min(0)] private float outsideMargin = 5f;
    [Tooltip("The outside ground is built from square tiles this wide, in metres; physics handles very large triangles poorly.")]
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
    private int[,] cells;
    private Vector3 gridOrigin;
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
        DrawCells(village);
        BuildRegions(village);
        PlaceProps(village, new System.Random(seed));
        PlaceRoomFurniture(village);
    }

#if UNITY_EDITOR
    [ContextMenu("Regenerate preview")]
    private void RegeneratePreview()
    {
        ClearPreview();
        BuildStaticWorld(SeedForNewWorld());
        // Never saved into the scene; the meshes too, as they are not assets.
        foreach (Transform part in worldRoot.GetComponentsInChildren<Transform>(true)) part.gameObject.hideFlags = HideFlags.DontSave;
        foreach (MeshFilter filter in worldRoot.GetComponentsInChildren<MeshFilter>(true))
            if (!UnityEditor.AssetDatabase.Contains(filter.sharedMesh)) filter.sharedMesh.hideFlags = HideFlags.DontSave;
        UnityEditor.EditorApplication.playModeStateChanged += ClearPreviewBeforePlay;
        Debug.Log($"World preview built with seed {Layout.Seed}.", this);
    }

    [ContextMenu("Clear preview")]
    private void ClearPreview()
    {
        UnityEditor.EditorApplication.playModeStateChanged -= ClearPreviewBeforePlay;
        Layout = null;
        worldRoot = null;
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
        float margin = shape.PathWidthMax + shape.RoomSize + propClearance + propSpread + outsideMargin;
        gridOrigin = new Vector3(min.x - margin, transform.position.y, min.z - margin);
        cells = new int[Mathf.CeilToInt((max.x - min.x + 2 * margin) / cellSize), Mathf.CeilToInt((max.z - min.z + 2 * margin) / cellSize)];

        DrawDisc(village.Center, village.Radius, VillageCell);
        // The gate's alcove, from just inside the village's edge out to its depth.
        Vector3 gateOut = WorldLayout.DirectionVector(village.GateDirection);
        float alcoveInside = 0.5f;
        DrawRect(village.GatePosition + gateOut * ((shape.GateAlcoveDepth - alcoveInside) * 0.5f), gateOut, (shape.GateAlcoveDepth + alcoveInside) * 0.5f, shape.DoorWidth * 0.5f, VillageCell);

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
        for (float x = 0f; x < width * cellSize; x += outsideTileSize)
            for (float z = 0f; z < depth * cellSize; z += outsideTileSize)
                outside.AddGroundQuad(gridOrigin + new Vector3(x, -0.05f, z), Mathf.Min(outsideTileSize, width * cellSize - x), Mathf.Min(outsideTileSize, depth * cellSize - z));
        int groundLayer = LayerMask.NameToLayer(GroundLayer);
        AddRegionObject("Outside", outside, groundMaterial, Tint(outsideGroundColor, groundTintStrength), groundLayer);

        AddRegionObject("Village ground", grounds[VillageCell], groundMaterial, Tint(villageGroundColor, groundTintStrength), groundLayer);
        AddRegionObject("Village walls", walls[VillageCell], wallMaterial, Tint(villageWallColor, wallTintStrength), 0);
        for (int p = 0; p < village.Paths.Count; p++)
        {
            Biome_SO biome = BiomeFor(village.Paths[p].Element);
            foreach (int region in new[] { PathRegion(p), RoomRegion(village, p) })
            {
                string place = region == PathRegion(p) ? "path" : "room";
                AddRegionObject($"{biome.Element} {place} ground", grounds[region], groundMaterial, Tint(biome.GroundColor, groundTintStrength), groundLayer);
                AddRegionObject($"{biome.Element} {place} walls", walls[region], wallMaterial, Tint(biome.WallColor, wallTintStrength), 0);
            }
        }
    }

    private Vector3 CellCorner(int x, int z) => gridOrigin + new Vector3(x * cellSize, 0f, z * cellSize);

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
                        if (!ClearOfRegions(position, radius)) continue;
                        position.y = transform.position.y;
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
                Balance.StormWaves, Balance.StormCreaturesPerWave, Balance.StormSecondsPerWave, path.StormRadius, 1f, villageCenter);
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
