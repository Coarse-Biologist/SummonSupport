using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where everything in the generated world goes, worked out from a seed alone, so every machine that has the seed
/// gets the same world. Holds no Unity objects: <see cref="WorldGenerator"/> builds what this describes.
///
/// The 15 elements are shuffled and split into villages of 4, 4, 4 and 3 (the village of 3 at a random stage).
/// Each village sends one path per element out in its own compass direction; each path ends in an elemental room.
/// </summary>
public class WorldLayout
{
    public const int DirectionCount = 8;
    private static readonly int[] VillageSizes = { 4, 4, 4, 3 };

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
        // Later villages are laid out once the boss arena that leads to them exists.
        Villages.Add(LayOutVillage(0, firstVillageCenter, entryDirection: -1));
    }

    /// <summary>The unit vector of a compass direction: 0 is north (+z), counting clockwise in steps of 45 degrees.</summary>
    public static Vector3 DirectionVector(int direction)
    {
        float angle = direction * Mathf.PI * 2f / DirectionCount;
        return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
    }

    private void SplitElements()
    {
        List<Element> elements = new();
        foreach (Element element in (Element[])Enum.GetValues(typeof(Element)))
            if (element != Element.None) elements.Add(element);
        Shuffle(elements);

        int[] sizes = (int[])VillageSizes.Clone();
        Shuffle(sizes);
        int next = 0;
        foreach (int size in sizes)
        {
            ElementGroups.Add(elements.GetRange(next, size).ToArray());
            next += size;
        }
    }

    private VillageLayout LayOutVillage(int index, Vector3 center, int entryDirection)
    {
        VillageLayout village = new() { Index = index, Center = center, Radius = shape.VillageRadius };
        Element[] elements = ElementGroups[index];

        List<int> directions = new();
        for (int d = 0; d < DirectionCount; d++)
            if (d != entryDirection) directions.Add(d);
        Shuffle(directions);

        for (int i = 0; i < elements.Length; i++)
            village.Paths.Add(LayOutPath(village, elements[i], directions[i]));
        // The boss gate takes one of the directions no path uses.
        village.GateDirection = directions[elements.Length];
        village.GatePosition = center + DirectionVector(village.GateDirection) * shape.VillageRadius;
        return village;
    }

    private PathLayout LayOutPath(VillageLayout village, Element element, int direction)
    {
        Vector3 forward = DirectionVector(direction);
        Vector3 side = new(forward.z, 0f, -forward.x);
        float length = Range(shape.PathLengthMin, shape.PathLengthMax);
        float start = village.Radius * 0.8f;

        // Control points along the direction, pushed sideways more the further they are from the village,
        // so neighbouring paths (45 degrees apart) never meet.
        int controlCount = shape.PathControlPoints;
        Vector3[] controls = new Vector3[controlCount];
        for (int i = 0; i < controlCount; i++)
        {
            float t = i / (float)(controlCount - 1);
            float wander = i == 0 ? 0f : Range(-1f, 1f) * shape.PathWander * t;
            controls[i] = village.Center + forward * (start + t * length) + side * wander;
        }

        PathLayout path = new()
        {
            Element = element,
            Direction = direction,
            Width = Range(shape.PathWidthMin, shape.PathWidthMax),
            Points = SampleCatmullRom(controls, shape.PathSampleSpacing),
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
        return path;
    }

    /// <summary>Points about <paramref name="spacing"/> apart on a Catmull-Rom curve through the control points.</summary>
    private static Vector3[] SampleCatmullRom(Vector3[] controls, float spacing)
    {
        List<Vector3> points = new() { controls[0] };
        for (int i = 0; i < controls.Length - 1; i++)
        {
            Vector3 p0 = controls[Mathf.Max(i - 1, 0)];
            Vector3 p1 = controls[i];
            Vector3 p2 = controls[i + 1];
            Vector3 p3 = controls[Mathf.Min(i + 2, controls.Length - 1)];
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / spacing));
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                float t2 = t * t, t3 = t2 * t;
                points.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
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
}

/// <summary>The sizes the world is laid out with (set on the WorldGenerator).</summary>
[Serializable]
public class WorldShape
{
    [Min(10)] public float VillageRadius = 30f;
    [Min(10)] public float PathLengthMin = 120f;
    [Min(10)] public float PathLengthMax = 180f;
    [Min(2)] public float PathWidthMin = 10f;
    [Min(2)] public float PathWidthMax = 14f;
    [Tooltip("How far a path may wander sideways at its far end.")]
    [Min(0)] public float PathWander = 20f;
    [Min(3)] public int PathControlPoints = 5;
    [Min(0.5f)] public float PathSampleSpacing = 3f;
    [Tooltip("Width of the door into an elemental room; match the door prefab.")]
    [Min(1)] public float DoorWidth = 3f;
    [Tooltip("Length of the passage between a path's end and its room, where the door stands.")]
    [Min(1)] public float DoorGap = 2f;
    [Min(4)] public float RoomSize = 12f;
    [Tooltip("Where along a path (0 at the village, 1 at the room) its storm gathers.")]
    [Range(0, 1)] public float StormSpawnAlongPath = 0.85f;
}
