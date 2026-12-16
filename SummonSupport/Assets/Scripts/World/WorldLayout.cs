using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where everything in the generated world goes, worked out from a seed alone, so every machine that has the seed
/// gets the same world. Holds no Unity objects: <see cref="WorldGenerator"/> builds what this describes.
///
/// The 15 elements are shuffled and dealt into villages of <see cref="WorldShape.ElementsPerVillage"/> (4, 4, 4 and 3
/// by default, in a seeded order). Each village sends one path per element out in its own compass direction; each
/// path ends in an elemental room. Behind each village's gate a passage, a ramp up or down, leads into its boss arena,
/// a round clearing on its own level with a gate on its far side (none in the last village). Village k + 1 lies <see cref="WorldShape.VillageSpacing"/>
/// beyond village k's gate and is entered from the opposite side, where it has a second gate: the way back.
/// </summary>
public class WorldLayout
{
    public const int DirectionCount = 8;
    /// <summary>Of a village's 8 directions, one may be the way in and one is the gate.</summary>
    public const int MaxPathsPerVillage = DirectionCount - 2;
    public static readonly int ElementCount = Enum.GetValues(typeof(Element)).Length - 1; // all but None

    public readonly int Seed;
    /// <summary>The elements of each village's paths, village by village.</summary>
    public readonly List<Element[]> ElementGroups = new();
    public readonly List<VillageLayout> Villages = new();

    private readonly System.Random random;
    private readonly WorldShape shape;

    public WorldLayout(int seed, Vector3 firstVillageCenter, WorldShape shape)
    {
        Seed = seed;
        this.shape = shape;
        random = new System.Random(seed);
        SplitElements();
        Villages.Add(LayOutVillage(0, firstVillageCenter, entryDirection: -1));
        for (int i = 1; i < ElementGroups.Count; i++)
        {
            VillageLayout previous = Villages[i - 1];
            Vector3 center = previous.Center + DirectionVector(previous.GateDirection) * shape.VillageSpacing;
            Villages.Add(LayOutVillage(i, center, Opposite(previous.GateDirection)));
        }
    }

    /// <summary>The unit vector of a compass direction: 0 is north (+z), counting clockwise in steps of 45 degrees.</summary>
    public static Vector3 DirectionVector(int direction)
    {
        float angle = direction * Mathf.PI * 2f / DirectionCount;
        return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
    }

    public static int Opposite(int direction) => (direction + DirectionCount / 2) % DirectionCount;

    private void SplitElements()
    {
        List<Element> elements = new();
        foreach (Element element in (Element[])Enum.GetValues(typeof(Element)))
            if (element != Element.None) elements.Add(element);
        Shuffle(elements);

        int total = 0;
        foreach (int size in shape.ElementsPerVillage) total += size;
        if (total != elements.Count)
            throw new ArgumentException($"WorldShape.ElementsPerVillage adds up to {total}; it must add up to the {elements.Count} elements.");

        int[] sizes = (int[])shape.ElementsPerVillage.Clone();
        if (shape.ShuffleVillageOrder) Shuffle(sizes);
        int next = 0;
        foreach (int size in sizes)
        {
            ElementGroups.Add(elements.GetRange(next, size).ToArray());
            next += size;
        }
    }

    private VillageLayout LayOutVillage(int index, Vector3 center, int entryDirection)
    {
        VillageLayout village = new() { Index = index, Center = center, Radius = shape.VillageRadius, EntryDirection = entryDirection };
        if (entryDirection >= 0) village.EntryPosition = center + DirectionVector(entryDirection) * village.Radius;
        Element[] elements = ElementGroups[index];

        List<int> directions = new();
        for (int d = 0; d < DirectionCount; d++)
            if (d != entryDirection) directions.Add(d);
        Shuffle(directions);

        for (int i = 0; i < elements.Length; i++)
            village.Paths.Add(LayOutPath(village, elements[i], directions[i]));
        village.GateDirection = GateDirection(directions, elements.Length, entryDirection);
        village.GatePosition = center + DirectionVector(village.GateDirection) * village.Radius;
        LayOutArena(village);
        return village;
    }

    // The boss arena straight out from the gate, beyond its alcove and a passage: a ramp up or down (the seed picks) to
    // the arena's own level. The arena always has its full radius; where a path or room (45 degrees round) comes near,
    // the passage grows longer instead, carrying the arena out past it.
    private void LayOutArena(VillageLayout village)
    {
        Vector3 outward = DirectionVector(village.GateDirection);
        village.ArenaEntrance = village.GatePosition + outward * shape.GateAlcoveDepth;
        village.ArenaRadius = shape.ArenaRadius;
        village.ArenaHeight = random.NextDouble() < 0.5 ? shape.ArenaHeight : -shape.ArenaHeight;
        float passage = shape.ArenaPassageLength;
        while (!ArenaClearOfPaths(village, outward, passage) && passage < shape.ArenaPassageMax) passage += 1f;
        if (!ArenaClearOfPaths(village, outward, passage))
            Debug.LogWarning($"WorldLayout: village {village.Index + 1}'s boss arena still touches a path with a passage of {passage:F0} m (Arena Passage Max). Raise Arena Passage Max or lower Arena Radius.");
        village.ArenaPassageLength = passage;
        village.ArenaCenter = village.ArenaEntrance + outward * (passage + village.ArenaRadius);
        village.ArenaExitPosition = village.ArenaCenter + outward * village.ArenaRadius;
        village.HasArenaExit = village.Index < ElementGroups.Count - 1;
    }

    // Whether the passage of this length and the arena beyond it keep Arena Path Clearance from every path and room.
    private bool ArenaClearOfPaths(VillageLayout village, Vector3 outward, float passage)
    {
        Vector2 entrance = Flat(village.ArenaEntrance);
        Vector2 passageEnd = Flat(village.ArenaEntrance + outward * passage);
        Vector2 center = Flat(village.ArenaEntrance + outward * (passage + village.ArenaRadius));
        float passageHalfWidth = shape.ArenaPassageWidth * 0.5f;
        foreach (PathLayout path in village.Paths)
        {
            float pathGap = path.Width * 0.5f + shape.ArenaPathClearance;
            foreach (Vector3 point in path.Points)
            {
                Vector2 flat = Flat(point);
                if (Vector2.Distance(flat, center) < village.ArenaRadius + pathGap) return false;
                if (DistanceToSegment(flat, entrance, passageEnd) < passageHalfWidth + pathGap) return false;
            }
            float roomGap = shape.RoomSize * 0.71f + shape.ArenaPathClearance; // to the room's corners
            if (Vector2.Distance(Flat(path.RoomCenter), center) < village.ArenaRadius + roomGap) return false;
            if (DistanceToSegment(Flat(path.RoomCenter), entrance, passageEnd) < passageHalfWidth + roomGap) return false;
        }
        return true;
    }

    private static Vector2 Flat(Vector3 v) => new(v.x, v.z);

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(point, a + ab * t);
    }

    // The boss gate takes one of the directions no path uses (directions[pathCount..], already in seeded order).
    private int GateDirection(List<int> directions, int pathCount, int entryDirection)
    {
        if (shape.GatePlacement == GatePlacement.RandomFreeDirection) return directions[pathCount];

        // WidestGap: the free direction farthest from every path and from the way in.
        int best = directions[pathCount], bestGap = -1;
        for (int f = pathCount; f < directions.Count; f++)
        {
            int gap = DirectionCount;
            for (int p = 0; p < pathCount; p++) gap = Mathf.Min(gap, DirectionSteps(directions[f], directions[p]));
            if (entryDirection >= 0) gap = Mathf.Min(gap, DirectionSteps(directions[f], entryDirection));
            if (gap <= bestGap) continue;
            bestGap = gap;
            best = directions[f];
        }
        return best;
    }

    // How many 45 degree steps lie between two directions, the short way round.
    private static int DirectionSteps(int a, int b)
    {
        int steps = Mathf.Abs(a - b) % DirectionCount;
        return Mathf.Min(steps, DirectionCount - steps);
    }

    private PathLayout LayOutPath(VillageLayout village, Element element, int direction)
    {
        Vector3 forward = DirectionVector(direction);
        Vector3 side = new(forward.z, 0f, -forward.x);
        float length = Range(shape.PathLengthMin, shape.PathLengthMax);
        float start = village.Radius * shape.PathStartInset;

        // Control points along the direction, pushed sideways more the further they are from the village,
        // so neighbouring paths (45 degrees apart) never meet.
        int controlCount = shape.PathControlPoints;
        Vector3[] controls = new Vector3[controlCount];
        for (int i = 0; i < controlCount; i++)
        {
            float t = i / (float)(controlCount - 1);
            float wander = i == 0 ? 0f : Range(-1f, 1f) * shape.PathWander * Mathf.Pow(t, shape.PathWanderGrowth);
            controls[i] = village.Center + forward * (start + t * length) + side * wander;
        }

        PathLayout path = new()
        {
            Element = element,
            Direction = direction,
            Width = Range(shape.PathWidthMin, shape.PathWidthMax),
            Points = SampleCurve(controls, shape.PathSampleSpacing, shape.PathCurveTension),
        };

        // The room sits square to the world at the path's end; its door faces the way the path arrives.
        Vector3 end = path.Points[^1];
        Vector3 arrival = (end - path.Points[^2]).normalized;
        path.DoorFacing = Mathf.Abs(arrival.x) > Mathf.Abs(arrival.z) ? new Vector3(Mathf.Sign(arrival.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(arrival.z));
        // The path's rounded end reaches half its width past its last point; the door's passage starts there.
        float pathEnd = path.Width * 0.5f;
        path.DoorPosition = end + path.DoorFacing * (pathEnd + shape.DoorGap * 0.5f);
        path.RoomCenter = end + path.DoorFacing * (pathEnd + shape.DoorGap + shape.RoomSize * 0.5f);
        path.StormSpawn = path.Points[Mathf.RoundToInt((path.Points.Length - 1) * shape.StormSpawnAlongPath)];
        path.StormRadius = path.Width * shape.StormSpawnSpread;
        return path;
    }

    /// <summary>
    /// Points about <paramref name="spacing"/> apart on a cardinal spline through the control points. A tension of 0.5
    /// is the Catmull-Rom curve; 0 joins the control points with straight lines.
    /// </summary>
    private static Vector3[] SampleCurve(Vector3[] controls, float spacing, float tension)
    {
        List<Vector3> points = new() { controls[0] };
        for (int i = 0; i < controls.Length - 1; i++)
        {
            Vector3 p0 = controls[Mathf.Max(i - 1, 0)];
            Vector3 p1 = controls[i];
            Vector3 p2 = controls[i + 1];
            Vector3 p3 = controls[Mathf.Min(i + 2, controls.Length - 1)];
            Vector3 m1 = tension * (p2 - p0), m2 = tension * (p3 - p1);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / spacing));
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                float t2 = t * t, t3 = t2 * t;
                // Cubic Hermite between p1 and p2 with the tangents m1 and m2.
                points.Add((2f * t3 - 3f * t2 + 1f) * p1 + (t3 - 2f * t2 + t) * m1 + (3f * t2 - 2f * t3) * p2 + (t3 - t2) * m2);
            }
        }
        return points.ToArray();
    }

    private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

    private void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}

public class VillageLayout
{
    public int Index;
    public Vector3 Center;
    public float Radius;
    public readonly List<PathLayout> Paths = new();
    public int GateDirection;
    /// <summary>On the village's edge: the way on to the boss arena and the next village.</summary>
    public Vector3 GatePosition;
    /// <summary>Where the passage into the boss arena starts: the outer end of the gate's alcove.</summary>
    public Vector3 ArenaEntrance;
    /// <summary>The length of the passage, a ramp from the village's level to the arena's.</summary>
    public float ArenaPassageLength;
    /// <summary>How far above (positive) or below (negative) the village the arena's ground lies.</summary>
    public float ArenaHeight;
    public Vector3 ArenaCenter;
    public float ArenaRadius;
    /// <summary>On the arena's far edge: its gate on to the next village (see <see cref="HasArenaExit"/>).</summary>
    public Vector3 ArenaExitPosition;
    /// <summary>Whether the arena has a gate on its far side; the last village's arena is where the way ends.</summary>
    public bool HasArenaExit;
    /// <summary>The direction the village is entered from, where its way back stands; -1 for the first village.</summary>
    public int EntryDirection = -1;
    /// <summary>On the village's edge: the way back to the previous village.</summary>
    public Vector3 EntryPosition;
    public bool HasWayBack => EntryDirection >= 0;
}

public class PathLayout
{
    public Element Element;
    public int Direction;
    public float Width;
    /// <summary>The path's centre line, from the village out to the room's door.</summary>
    public Vector3[] Points;
    public Vector3 DoorPosition;
    /// <summary>One of the four world axes: the way through the door into the room.</summary>
    public Vector3 DoorFacing;
    public Vector3 RoomCenter;
    /// <summary>Where this path's storm gathers before it marches on the village.</summary>
    public Vector3 StormSpawn;
    /// <summary>How widely the storm's creatures spread where they gather.</summary>
    public float StormRadius;
}

public enum GatePlacement
{
    /// <summary>Any direction no path uses, picked by the seed.</summary>
    RandomFreeDirection,
    /// <summary>The free direction farthest from the paths and the way in.</summary>
    WidestGap,
}

/// <summary>The sizes and shapes the world is laid out with (set on the WorldGenerator).</summary>
[Serializable]
public class WorldShape
{
    [Header("Villages")]
    [Tooltip("Size of the central village: the radius of its clearing, in metres. Paths start, the gate stands and props keep clear by it. Never less than the room neighbouring paths (45 degrees apart) need to leave the village without touching.")]
    [Min(10)] public float VillageRadius = 30f;
    [Tooltip("How many elemental paths each village has. The 15 elements are shuffled and dealt into villages of these sizes, so they must add up to 15. Each can be 1 to 6: of a village's 8 directions, one is the way in and one the gate.")]
    public int[] ElementsPerVillage = { 4, 4, 4, 3 };
    [Tooltip("Shuffle the village sizes by the seed (the village of 3 can come at any stage), or keep them in the order above.")]
    public bool ShuffleVillageOrder = true;
    [Tooltip("Which of the directions no path uses the gate to the boss arena takes.")]
    public GatePlacement GatePlacement = GatePlacement.RandomFreeDirection;
    [Tooltip("How far the gate's alcove reaches out of the village's edge, in metres. The party gathers there to travel.")]
    [Min(1)] public float GateAlcoveDepth = 4.5f;
    [Tooltip("Distance between the centres of neighbouring villages, in metres. Never less than twice the farthest a village's paths and rooms reach, so villages never overlap; the rest is room for mountains and props.")]
    [Min(100)] public float VillageSpacing = 1500f;

    [Header("Village inhabitants")]
    [Tooltip("Fewest guards a village has. Each village draws its count from Guards Min to Guards Max by its seed; they are shared between the posts where its paths leave it and the posts round its centre, in the proportion of Guards Per Path and Guards At Center (balance settings).")]
    [Min(0)] public int GuardsMin = 4;
    [Tooltip("Most guards a village has.")]
    [Min(0)] public int GuardsMax = 8;
    [Tooltip("Fewest villagers a village has. Each village draws its count from Villagers Min to Villagers Max by its seed; they are dealt round its cottages (Houses Per Village, balance settings).")]
    [Min(0)] public int VillagersMin = 8;
    [Tooltip("Most villagers a village has.")]
    [Min(0)] public int VillagersMax = 14;

    [Header("Boss arenas")]
    [Tooltip("Radius of the round boss arena behind each village's gate, in metres. It is never made smaller: next to a path the passage grows longer instead.")]
    [Min(5)] public float ArenaRadius = 20f;
    [Tooltip("How far above or below the village the arena lies, in metres; the seed picks above or below for each village. The passage is a ramp between the two.")]
    [Min(0)] public float ArenaHeight = 4f;
    [Tooltip("Shortest passage from the gate's alcove into the arena, in metres. Never so short that its ramp is steeper than 30 degrees.")]
    [Min(1)] public float ArenaPassageLength = 12f;
    [Tooltip("Longest the passage grows to carry the arena past nearby paths and rooms, in metres.")]
    [Min(1)] public float ArenaPassageMax = 80f;
    [Tooltip("Width of the passage into the arena, in metres.")]
    [Min(2)] public float ArenaPassageWidth = 5f;
    [Tooltip("Least gap between the arena's edge and a path's, in metres.")]
    [Min(0)] public float ArenaPathClearance = 6f;
    [Tooltip("Pools of the boss's element in its arena, where the boss heals (balance settings: Bosses). They lie to the sides, clear of the way across.")]
    [Range(0, 6)] public int ArenaPools = 2;
    [Tooltip("Radius of each arena pool, in metres.")]
    [Min(1)] public float ArenaPoolRadius = 3.5f;
    [Tooltip("Depth of each arena pool's bowl, in metres.")]
    [Min(0.2f)] public float ArenaPoolDepth = 1f;

    [Header("Paths")]
    [Tooltip("Where paths start, as a share of the village radius from its centre; below 1 so they run into the clearing.")]
    [Range(0.3f, 1f)] public float PathStartInset = 0.8f;
    [Tooltip("Shortest path from the village to its room, in metres.")]
    [Min(10)] public float PathLengthMin = 260f;
    [Tooltip("Longest path from the village to its room, in metres.")]
    [Min(10)] public float PathLengthMax = 380f;
    [Tooltip("Narrowest path, in metres.")]
    [Min(2)] public float PathWidthMin = 10f;
    [Tooltip("Widest path, in metres.")]
    [Min(2)] public float PathWidthMax = 14f;
    [Tooltip("How far a path may wander sideways at its far end, in metres.")]
    [Min(0)] public float PathWander = 35f;
    [Tooltip("How the wander grows from the village to the far end: 1 grows evenly, above 1 keeps paths straight near the village for longer, below 1 lets them bend early.")]
    [Range(0.25f, 4f)] public float PathWanderGrowth = 1f;
    [Tooltip("Points the path's curve passes through, the first at the village; more points give more bends.")]
    [Range(3, 12)] public int PathControlPoints = 7;
    [Tooltip("How round the bends are: 0 joins the control points with straight lines, 0.5 is a smooth Catmull-Rom curve, higher swings wider.")]
    [Range(0f, 1f)] public float PathCurveTension = 0.5f;
    [Tooltip("Distance between the points the curve is drawn with, in metres; smaller is smoother and slower to build.")]
    [Min(0.5f)] public float PathSampleSpacing = 3f;

    [Header("Rooms")]
    [Tooltip("Width of the door into an elemental room and of the village gate; match the door prefab.")]
    [Min(1)] public float DoorWidth = 3f;
    [Tooltip("Length of the passage between a path's end and its room, where the door stands, in metres.")]
    [Min(1)] public float DoorGap = 2f;
    [Tooltip("Side of the square elemental room, in metres.")]
    [Min(4)] public float RoomSize = 12f;

    [Header("Storms")]
    [Tooltip("Where along a path (0 at the village, 1 at the room) its storm gathers.")]
    [Range(0, 1)] public float StormSpawnAlongPath = 0.85f;
    [Tooltip("How widely a storm's creatures spread where they gather, as a share of the path's width.")]
    [Range(0.05f, 0.5f)] public float StormSpawnSpread = 0.3f;

    // The steepest the ramp into an arena may be (the ramp eases in and out, so its middle is 1.5 times its average).
    private const float MaxRampDegrees = 30f;

    /// <summary>Corrects combinations that would break the layout; warns about what it cannot correct.</summary>
    public void Validate()
    {
        ArenaPassageWidth = Mathf.Max(ArenaPassageWidth, DoorWidth);
        ArenaPassageLength = Mathf.Max(ArenaPassageLength, 1.5f * ArenaHeight / Mathf.Tan(MaxRampDegrees * Mathf.Deg2Rad));
        ArenaPassageMax = Mathf.Max(ArenaPassageMax, ArenaPassageLength);
        ArenaPoolRadius = Mathf.Min(ArenaPoolRadius, ArenaRadius * 0.25f);
        PathLengthMax = Mathf.Max(PathLengthMax, PathLengthMin);
        PathWidthMax = Mathf.Max(PathWidthMax, PathWidthMin);
        GuardsMax = Mathf.Max(GuardsMax, GuardsMin);
        VillagersMax = Mathf.Max(VillagersMax, VillagersMin);
        // Neighbouring paths leave the village 45 degrees apart; its edge must have room between them for the widest.
        VillageRadius = Mathf.Max(VillageRadius, PathWidthMax / (2f * Mathf.Sin(Mathf.PI / WorldLayout.DirectionCount)));
        // Each village reaches as far as its longest, widest path wandering sideways, then its door passage and room.
        float villageReach = VillageRadius + PathLengthMax + PathWander + PathWidthMax + DoorGap + RoomSize;
        // Towards the next village it reaches across its boss arena instead.
        float arenaReach = VillageRadius + GateAlcoveDepth + ArenaPassageMax + 2f * ArenaRadius + GateAlcoveDepth;
        VillageSpacing = Mathf.Max(VillageSpacing, villageReach + Mathf.Max(villageReach, arenaReach));
        // A door wider than the narrowest path or the room would cut through their walls.
        DoorWidth = Mathf.Clamp(DoorWidth, 1f, Mathf.Min(PathWidthMin, RoomSize - 2f));

        int total = 0;
        for (int i = 0; i < ElementsPerVillage.Length; i++)
        {
            ElementsPerVillage[i] = Mathf.Clamp(ElementsPerVillage[i], 1, WorldLayout.MaxPathsPerVillage);
            total += ElementsPerVillage[i];
        }
        if (total != WorldLayout.ElementCount)
            Debug.LogWarning($"WorldShape: Elements Per Village adds up to {total}; it must add up to {WorldLayout.ElementCount}, or the world cannot be generated.");
    }
}
