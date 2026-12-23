using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The ground of a village, its paths and its boss arena, worked out from the layout, the biomes and the seed alone,
/// with no Unity objects: <see cref="WorldGenerator"/> builds the meshes from it.
///
/// The ground is a grid of cells; each cell is empty (the outside) or belongs to the village, a path, a room or the
/// arena (with the passage into it and the alcove of its gate out). Every
/// cell corner has two heights: the ground of the region that touches it, and the outside ground. Walls stand where a
/// region meets the outside and reach between the two.
///
/// Each path's biome shapes its ground (<see cref="Biome_SO"/>, Terrain and Pools): the path can climb to its room
/// while the outside rises with it into a ridge and a mountain around the room, its ground can be uneven, and it can
/// hold pools of liquid. The arena lies above or below the village (its passage is a ramp), of its boss's biome, with
/// pools of the boss's element.
/// </summary>
public class WorldTerrain
{
    public const int EmptyCell = 0;
    public const int VillageCell = 1;

    // Along a path (0 at the village, 1 at the room): where a climb begins and ends, and where unevenness and pools
    // may lie. All are clear of both ends, so a path's ground meets the village's and the room's.
    private const float ClimbStart = 0.15f, ClimbEnd = 0.85f;
    private const float FeatureStart = 0.2f, FeatureEnd = 0.8f;
    private const float RoughnessScale = 0.07f; // bumps per metre
    private const float MountainRoughness = 0.12f; // share of a mountain's height its slopes vary by
    // Inside this share of its radius a pool is at its full depth; beyond it the bowl rises to the path.
    private const float PoolFlatShare = 0.55f;
    // The share of a pool's depth its liquid stands below the path.
    private const float PoolSurfaceShare = 0.35f;

    public readonly float CellSize;
    /// <summary>The grid's lowest corner; heights are measured from its y.</summary>
    public readonly Vector3 Origin;
    public readonly int Width, Depth;
    public readonly VillageLayout Village;
    public readonly List<PoolLayout> Pools = new();

    /// <summary>The element of the boss in the arena, which its look and pools are of; None for no boss.</summary>
    public readonly Element ArenaElement;

    private readonly WorldShape shape;
    private readonly Func<Element, Biome_SO> biomeFor;
    private readonly int[,] cells;
    private readonly float[,] groundHeights;  // per corner: the ground of the region touching it
    private readonly float[,] outsideHeights; // per corner: the outside ground
    private readonly int[,] hillOwners;       // per corner: the path whose hill rises there, or -1
    private readonly PathCourse[] courses;
    private readonly Vector2[] noiseOffsets = new Vector2[4];

    public WorldTerrain(VillageLayout village, WorldShape shape, Func<Element, Biome_SO> biomeFor, Element arenaElement, float cellSize, float margin, Vector3 origin, int seed)
    {
        Village = village;
        ArenaElement = arenaElement;
        this.shape = shape;
        this.biomeFor = biomeFor;
        CellSize = cellSize;
        System.Random random = new(seed);
        for (int i = 0; i < noiseOffsets.Length; i++) noiseOffsets[i] = new Vector2((float)random.NextDouble() * 1000f, (float)random.NextDouble() * 1000f);

        courses = new PathCourse[village.Paths.Count];
        for (int p = 0; p < courses.Length; p++) courses[p] = new PathCourse(village.Paths[p].Points);

        // The grid reaches past the outermost path, room or arena by the margin, and by any mountain's slopes.
        Vector3 min = village.Center - Vector3.one * village.Radius;
        Vector3 max = village.Center + Vector3.one * village.Radius;
        float arenaReach = village.ArenaRadius + shape.GateAlcoveDepth;
        min = Vector3.Min(min, village.ArenaCenter - Vector3.one * arenaReach);
        max = Vector3.Max(max, village.ArenaCenter + Vector3.one * arenaReach);
        float reach = margin;
        foreach (PathLayout path in village.Paths)
        {
            foreach (Vector3 point in path.Points)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            min = Vector3.Min(min, path.RoomCenter);
            max = Vector3.Max(max, path.RoomCenter);
            reach = Mathf.Max(reach, HillReach(biomeFor(path.Element)) + margin * 0.5f);
        }
        Origin = new Vector3(min.x - reach, origin.y, min.z - reach);
        Width = Mathf.CeilToInt((max.x - min.x + 2 * reach) / cellSize);
        Depth = Mathf.CeilToInt((max.z - min.z + 2 * reach) / cellSize);
        cells = new int[Width, Depth];
        groundHeights = new float[Width + 1, Depth + 1];
        outsideHeights = new float[Width + 1, Depth + 1];
        hillOwners = new int[Width + 1, Depth + 1];

        DrawCells();
        PlacePools(random);
        RaiseGround();
        RaiseHills();
    }

    #region Regions
    public int RegionCount => ArenaRegion + 1;
    public int PathRegion(int path) => VillageCell + 1 + path;
    public int RoomRegion(int path) => VillageCell + 1 + Village.Paths.Count + path;
    /// <summary>The boss arena, with the passage into it and its gate's alcove.</summary>
    public int ArenaRegion => VillageCell + 1 + Village.Paths.Count * 2;

    /// <summary>The path a region belongs to (its path or its room), or -1 for the village and the arena.</summary>
    public int PathOf(int region) => region <= VillageCell || region == ArenaRegion ? -1 : (region - VillageCell - 1) % Village.Paths.Count;

    public int Cell(int x, int z) => cells[x, z];

    public int CellAt(Vector3 position)
    {
        int x = Mathf.FloorToInt((position.x - Origin.x) / CellSize);
        int z = Mathf.FloorToInt((position.z - Origin.z) / CellSize);
        return x >= 0 && z >= 0 && x < Width && z < Depth ? cells[x, z] : EmptyCell;
    }

    /// <summary>Whether a circle around the position lies entirely in cells of a region (the outside for <see cref="EmptyCell"/>).</summary>
    public bool InRegion(Vector3 position, float radius, int region)
    {
        if (CellAt(position) != region) return false;
        for (int i = 0; i < WorldLayout.DirectionCount; i++)
            if (CellAt(position + WorldLayout.DirectionVector(i) * radius) != region) return false;
        return true;
    }

    /// <summary>Whether a circle around the position touches none of the village's, paths' or rooms' cells.</summary>
    public bool ClearOfRegions(Vector3 position, float radius) => InRegion(position, radius, EmptyCell);

    private void DrawCells()
    {
        DrawDisc(Village.Center, Village.Radius, VillageCell);
        DrawAlcove(Village.GatePosition, Village.GateDirection);
        if (Village.HasWayBack) DrawAlcove(Village.EntryPosition, Village.EntryDirection);

        for (int p = 0; p < Village.Paths.Count; p++)
        {
            PathLayout path = Village.Paths[p];
            for (int k = 1; k < path.Points.Length; k++)
                DrawSegment(path.Points[k - 1], path.Points[k], path.Width * 0.5f, PathRegion(p));
            float half = shape.RoomSize * 0.5f;
            DrawRect(path.RoomCenter, path.DoorFacing, half, half, RoomRegion(p));
            // The door's passage, reaching a cell into the path and the room so it joins both.
            DrawRect(DoorCenter(path.DoorPosition, path.DoorFacing), path.DoorFacing, shape.DoorGap * 0.5f + CellSize, DoorHalfOpening(path.DoorFacing), RoomRegion(p));
        }

        // The passage from the gate's alcove into the arena, reaching a cell into both so it joins them, the arena, and
        // the alcove of its gate out.
        Vector3 outward = WorldLayout.DirectionVector(Village.GateDirection);
        DrawRect(Village.ArenaEntrance + outward * (Village.ArenaPassageLength * 0.5f), outward, Village.ArenaPassageLength * 0.5f + CellSize, shape.ArenaPassageWidth * 0.5f, ArenaRegion);
        DrawDisc(Village.ArenaCenter, Village.ArenaRadius, ArenaRegion);
        if (Village.HasArenaExit) DrawAlcove(Village.ArenaExitPosition, Village.GateDirection, ArenaRegion);
    }

    // A gate's alcove, from just inside its region's edge out to its depth, square round its door.
    private void DrawAlcove(Vector3 gatePosition, int direction, int region = VillageCell)
    {
        Vector3 outward = WorldLayout.DirectionVector(direction);
        Vector3 onGrid = GateDoorCenter(gatePosition, direction) - (gatePosition + outward * CellSize);
        float alcoveInside = 0.5f;
        DrawRect(gatePosition + onGrid + outward * ((shape.GateAlcoveDepth - alcoveInside) * 0.5f), outward, (shape.GateAlcoveDepth + alcoveInside) * 0.5f, DoorHalfOpening(outward), region);
    }

    /// <summary>Where the door of a gate on a region's edge stands: a cell out from the edge, on the grid (see <see cref="DoorCenter"/>).</summary>
    public Vector3 GateDoorCenter(Vector3 edge, int direction)
    {
        Vector3 outward = WorldLayout.DirectionVector(direction);
        return DoorCenter(edge + outward * CellSize, outward);
    }

    /// <summary>
    /// Where a door near a position, walked through along <paramref name="through"/>, stands: moved across its way
    /// through on to the grid. A door's passage is carved from whole cells and its walls stand on cell edges, so only
    /// there do they meet the door's ends.
    /// </summary>
    public Vector3 DoorCenter(Vector3 position, Vector3 through)
    {
        // An odd number of cells across the opening centres it on a cell; an even number on a cell edge (square to
        // the grid) or a cell corner (diagonal).
        float offset = DoorCells(IsDiagonal(through)) % 2 == 1 ? 0.5f : 0f;
        if (Mathf.Abs(through.z) > 0.1f) position.x = Origin.x + (Mathf.Round((position.x - Origin.x) / CellSize - offset) + offset) * CellSize;
        if (Mathf.Abs(through.x) > 0.1f) position.z = Origin.z + (Mathf.Round((position.z - Origin.z) / CellSize - offset) + offset) * CellSize;
        return position;
    }

    private static bool IsDiagonal(Vector3 through) => Mathf.Abs(through.x) > 0.1f && Mathf.Abs(through.z) > 0.1f;

    // The cells along a door's line between the walls of its opening: square to the grid, cells side by side; diagonal,
    // cells corner to corner. The opening is never wider than the door, so the door always reaches its walls.
    private int DoorCells(bool diagonal) => Mathf.Max(1, Mathf.FloorToInt(shape.DoorWidth / (diagonal ? CellSize * Mathf.Sqrt(2f) : CellSize) + 0.01f));

    // How far either side of a door's centre line its passage's cells reach. Diagonally the walls step: the cells beside
    // the door's line out to the next one on it stay open, so two walls meet at each of the door's ends.
    private float DoorHalfOpening(Vector3 through)
    {
        bool diagonal = IsDiagonal(through);
        int cells = DoorCells(diagonal);
        return diagonal ? (cells + 0.5f) * CellSize * Mathf.Sqrt(0.5f) : cells * CellSize * 0.5f;
    }

    private Vector3 CellCenter(int x, int z) => Origin + new Vector3((x + 0.5f) * CellSize, 0f, (z + 0.5f) * CellSize);

    // Calls fill for every cell whose centre lies in the box min..max (only x and z count).
    private void ForCellsIn(Vector3 min, Vector3 max, Action<int, int, Vector3> fill)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - Origin.x) / CellSize));
        int z0 = Mathf.Max(0, Mathf.FloorToInt((min.z - Origin.z) / CellSize));
        int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt((max.x - Origin.x) / CellSize));
        int z1 = Mathf.Min(Depth - 1, Mathf.CeilToInt((max.z - Origin.z) / CellSize));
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
    #endregion

    #region Heights
    /// <summary>A corner's position, at its region's ground (or, with <paramref name="outside"/>, the outside ground).</summary>
    public Vector3 Corner(int x, int z, bool outside) =>
        Origin + new Vector3(x * CellSize, outside ? outsideHeights[x, z] : groundHeights[x, z], z * CellSize);

    public float GroundHeight(int x, int z) => groundHeights[x, z];
    public float OutsideHeight(int x, int z) => outsideHeights[x, z];
    /// <summary>The path whose hill rises at a corner, or -1.</summary>
    public int HillOwner(int x, int z) => hillOwners[x, z];

    /// <summary>
    /// The world height of the region's ground under a point inside the village, a path or a room. Only those points:
    /// near a region's edge the cell under a point can have corners that touch no region, which have no ground height.
    /// </summary>
    public float GroundHeightAt(Vector3 position) => Origin.y + Sample(groundHeights, position);

    /// <summary>The world height of the outside ground under a point.</summary>
    public float OutsideHeightAt(Vector3 position) => Origin.y + Sample(outsideHeights, position);

    /// <summary>Seeded noise from -1 to 1, smooth over the world; each channel is its own pattern.</summary>
    public float Noise(Vector3 position, float scale, int channel)
    {
        Vector2 offset = noiseOffsets[channel % noiseOffsets.Length];
        return (Mathf.PerlinNoise(position.x * scale + offset.x, position.z * scale + offset.y) - 0.5f) * 2f;
    }

    // Bilinear between the corners of the cell under the position.
    private float Sample(float[,] heights, Vector3 position)
    {
        float fx = Mathf.Clamp((position.x - Origin.x) / CellSize, 0f, Width - 0.001f);
        float fz = Mathf.Clamp((position.z - Origin.z) / CellSize, 0f, Depth - 0.001f);
        int x = (int)fx, z = (int)fz;
        float tx = fx - x, tz = fz - z;
        return Mathf.Lerp(Mathf.Lerp(heights[x, z], heights[x + 1, z], tx), Mathf.Lerp(heights[x, z + 1], heights[x + 1, z + 1], tx), tz);
    }

    // Each corner touching a region takes that region's height. Where regions meet (village and path, path and
    // room) their heights agree, because a path is level with them at its ends.
    private void RaiseGround()
    {
        for (int x = 0; x <= Width; x++)
        {
            for (int z = 0; z <= Depth; z++)
            {
                int region = EmptyCell;
                for (int dx = -1; dx <= 0; dx++)
                    for (int dz = -1; dz <= 0; dz++)
                    {
                        int cx = x + dx, cz = z + dz;
                        if (cx >= 0 && cz >= 0 && cx < Width && cz < Depth) region = Mathf.Max(region, cells[cx, cz]);
                    }
                if (region != EmptyCell) groundHeights[x, z] = RegionHeight(region, Origin + new Vector3(x * CellSize, 0f, z * CellSize));
            }
        }
    }

    private float RegionHeight(int region, Vector3 point)
    {
        if (region == ArenaRegion) return DigPools(ArenaPath, point, ArenaGround(point));
        int p = PathOf(region);
        if (p < 0) return 0f;
        Biome_SO biome = biomeFor(Village.Paths[p].Element);
        if (region == RoomRegion(p)) return biome.Elevation;
        if (biome.Elevation <= 0f && biome.GroundRoughness <= 0f && biome.PoolsPer100m <= 0f) return 0f;

        courses[p].Locate(point, out float along, out _);
        return DigPools(p, point, PathHeight(p, biome, along, point));
    }

    // The arena's ground: its passage ramps from the village's level (at the alcove) to the arena's, where it stays.
    private float ArenaGround(Vector3 point)
    {
        float along = Vector3.Dot(point - Village.ArenaEntrance, WorldLayout.DirectionVector(Village.GateDirection));
        return Village.ArenaHeight * Smooth(0f, Village.ArenaPassageLength, along);
    }

    // The ground of a path (or the arena) at a point, lowered into the bowls of its pools.
    private float DigPools(int path, Vector3 point, float height)
    {
        foreach (PoolLayout pool in Pools)
        {
            if (pool.Path != path) continue;
            float distance = FlatDistance(point, pool.Center) / pool.Radius;
            if (distance < 1f) height = Mathf.Lerp(height, pool.Center.y - Origin.y - pool.Depth, 1f - Smooth(PoolFlatShare, 1f, distance));
        }
        return height;
    }

    // A path's ground before its pools: its climb plus its unevenness.
    private float PathHeight(int p, Biome_SO biome, float along, Vector3 point)
    {
        float roughness = biome.GroundRoughness * Noise(point, RoughnessScale, 0) * Smooth(0.1f, FeatureStart, along) * (1f - Smooth(FeatureEnd, 0.9f, along));
        return Climb(biome, along) + roughness;
    }

    private static float Climb(Biome_SO biome, float along) => biome.Elevation * Smooth(ClimbStart, ClimbEnd, along);

    private static float HillReach(Biome_SO biome) => biome.Elevation > 0f ? Mathf.Max(biome.HillSpread, biome.MountainRadius) : 0f;

    // Around a climbing path the outside rises with it as a ridge, falling away over HillSpread on either side, and
    // as a mountain around its room, MountainHeight above it.
    private void RaiseHills()
    {
        for (int x = 0; x <= Width; x++)
            for (int z = 0; z <= Depth; z++)
                hillOwners[x, z] = -1;

        for (int p = 0; p < Village.Paths.Count; p++)
        {
            PathLayout path = Village.Paths[p];
            Biome_SO biome = biomeFor(path.Element);
            if (biome.Elevation <= 0f) continue;

            float reach = HillReach(biome);
            Vector3 min = path.RoomCenter, max = path.RoomCenter;
            foreach (Vector3 point in path.Points)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - reach - Origin.x) / CellSize));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((min.z - reach - Origin.z) / CellSize));
            int x1 = Mathf.Min(Width, Mathf.CeilToInt((max.x + reach - Origin.x) / CellSize));
            int z1 = Mathf.Min(Depth, Mathf.CeilToInt((max.z + reach - Origin.z) / CellSize));
            float peak = biome.Elevation + biome.MountainHeight;

            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    Vector3 point = Origin + new Vector3(x * CellSize, 0f, z * CellSize);
                    courses[p].Locate(point, out float along, out float distance);
                    float ridge = Climb(biome, along) * (1f - Smooth(0f, Mathf.Max(biome.HillSpread, 0.01f), distance - path.Width * 0.5f));
                    float mountain = peak * (1f - Smooth(0f, biome.MountainRadius, FlatDistance(point, path.RoomCenter)));
                    float height = Mathf.Max(ridge, mountain);
                    if (height <= 0.01f) continue;
                    height += height * MountainRoughness * Noise(point, RoughnessScale * 0.7f, 1);
                    if (height <= outsideHeights[x, z]) continue;
                    outsideHeights[x, z] = height;
                    hillOwners[x, z] = p;
                }
            }
        }
    }
    #endregion

    #region Pools
    /// <summary>The <see cref="PoolLayout.Path"/> of the arena's pools.</summary>
    public const int ArenaPath = -1;

    // Pools of the path's liquid, inside the path away from its ends, apart from each other and from other regions;
    // then the arena's.
    private void PlacePools(System.Random random)
    {
        for (int p = 0; p < Village.Paths.Count; p++)
        {
            PathLayout path = Village.Paths[p];
            Biome_SO biome = biomeFor(path.Element);
            if (biome.PoolsPer100m <= 0f) continue;

            float expected = courses[p].Length / 100f * biome.PoolsPer100m;
            int count = (int)expected + (random.NextDouble() < expected - (int)expected ? 1 : 0);
            int placed = 0;
            for (int attempt = 0; attempt < count * 4 && placed < count; attempt++)
            {
                float along = Mathf.Lerp(FeatureStart, FeatureEnd, (float)random.NextDouble());
                float radius = Mathf.Min(Mathf.Lerp(biome.PoolRadiusMin, biome.PoolRadiusMax, (float)random.NextDouble()), path.Width * 0.5f);
                float sideways = ((float)random.NextDouble() * 2f - 1f) * (path.Width * 0.5f - radius * 0.5f);
                Vector3 center = courses[p].PointAt(along, out Vector3 forward) + new Vector3(forward.z, 0f, -forward.x) * sideways;
                if (!PoolFits(PathRegion(p), center, radius)) continue;

                center.y = Origin.y + PathHeight(p, biome, along, center);
                Pools.Add(new PoolLayout { Path = p, Element = path.Element, Center = center, Radius = radius, Depth = biome.PoolDepth, SurfaceShare = PoolSurfaceShare });
                placed++;
            }
        }
        PlaceArenaPools(random);
    }

    // Pools of the boss's element round the arena, to the sides of the way across it (gate to gate), so the boss has
    // somewhere to heal and the party a reason to keep it from there.
    private void PlaceArenaPools(System.Random random)
    {
        if (ArenaElement == Element.None || shape.ArenaPools <= 0) return;
        Vector3 outward = WorldLayout.DirectionVector(Village.GateDirection);
        float start = Mathf.Atan2(outward.x, outward.z) + Mathf.PI * 0.5f + ((float)random.NextDouble() - 0.5f) * 0.4f;
        float radius = Mathf.Min(shape.ArenaPoolRadius, Village.ArenaRadius * 0.25f);
        for (int i = 0; i < shape.ArenaPools; i++)
        {
            float angle = start + i * Mathf.PI * 2f / shape.ArenaPools;
            Vector3 center = Village.ArenaCenter + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (Village.ArenaRadius * 0.6f);
            center.y = Origin.y + Village.ArenaHeight;
            if (!PoolFits(ArenaRegion, center, radius)) continue;
            Pools.Add(new PoolLayout { Path = ArenaPath, Element = ArenaElement, Center = center, Radius = radius, Depth = shape.ArenaPoolDepth, SurfaceShare = PoolSurfaceShare });
        }
    }

    private bool PoolFits(int region, Vector3 center, float radius)
    {
        foreach (PoolLayout pool in Pools)
            if (FlatDistance(pool.Center, center) < pool.Radius + radius + 1f) return false;
        bool fits = true;
        Vector3 extent = new(radius, 0f, radius);
        ForCellsIn(center - extent, center + extent, (x, z, c) =>
        {
            if (cells[x, z] != EmptyCell && cells[x, z] != region) fits = false;
        });
        return fits;
    }
    #endregion

    private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector2 p = new(point.x, point.z), s = new(a.x, a.z), e = new(b.x, b.z);
        Vector2 segment = e - s;
        float t = segment.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - s, segment) / segment.sqrMagnitude) : 0f;
        return Vector2.Distance(p, s + segment * t);
    }

    /// <summary>A path's centre line with the distance along it, to find how far along and how far aside a point lies.</summary>
    private class PathCourse
    {
        private readonly Vector3[] points;
        private readonly float[] distances; // from the first point to each point
        public readonly float Length;

        public PathCourse(Vector3[] points)
        {
            this.points = points;
            distances = new float[points.Length];
            for (int i = 1; i < points.Length; i++) distances[i] = distances[i - 1] + FlatDistance(points[i - 1], points[i]);
            Length = Mathf.Max(distances[^1], 0.01f);
        }

        /// <summary>How far along the path (0 to 1) the point nearest to <paramref name="point"/> lies, and how far aside.</summary>
        public void Locate(Vector3 point, out float along, out float distance)
        {
            Vector2 p = new(point.x, point.z);
            distance = float.MaxValue;
            along = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 s = new(points[i - 1].x, points[i - 1].z), e = new(points[i].x, points[i].z);
                Vector2 segment = e - s;
                float t = segment.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - s, segment) / segment.sqrMagnitude) : 0f;
                float d = Vector2.Distance(p, s + segment * t);
                if (d >= distance) continue;
                distance = d;
                along = Mathf.Lerp(distances[i - 1], distances[i], t) / Length;
            }
        }

        /// <summary>The point <paramref name="along"/> the path (0 to 1), and the way the path runs there.</summary>
        public Vector3 PointAt(float along, out Vector3 forward)
        {
            float target = along * Length;
            for (int i = 1; i < points.Length; i++)
            {
                if (distances[i] < target && i < points.Length - 1) continue;
                forward = (points[i] - points[i - 1]).normalized;
                float t = Mathf.InverseLerp(distances[i - 1], distances[i], target);
                return Vector3.Lerp(points[i - 1], points[i], t);
            }
            forward = Vector3.forward;
            return points[0];
        }
    }
}

/// <summary>A pool of liquid lying in a path or the boss arena.</summary>
public class PoolLayout
{
    /// <summary>The path it lies in, or WorldTerrain.ArenaPath for the arena.</summary>
    public int Path;
    public Element Element;
    /// <summary>On the path's ground, before the pool's bowl is dug.</summary>
    public Vector3 Center;
    public float Radius;
    public float Depth;
    public float SurfaceShare;
    /// <summary>Where the liquid's surface stands.</summary>
    public float SurfaceHeight => Center.y - Depth * SurfaceShare;
}
