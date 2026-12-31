using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

/// <summary>The shape on the ground a telegraphed attack hits.</summary>
public enum TelegraphShape
{
    /// <summary>A disc of Radius round Origin.</summary>
    Circle,
    /// <summary>A sector Length long from Origin along Direction, Angle (full width, degrees) wide.</summary>
    Cone,
    /// <summary>A strip Length long from Origin along Direction, Width wide.</summary>
    Line,
}

/// <summary>Where a telegraphed attack lands: a shape on the ground. The same on every machine that replays the cast.</summary>
public readonly struct TelegraphArea
{
    public readonly TelegraphShape Shape;
    public readonly Vector3 Origin;
    public readonly Vector3 Direction;
    /// <summary>The circle's radius, or how far the cone or line reaches.</summary>
    public readonly float Length;
    /// <summary>The cone's full width in degrees, or the line's width in metres; unused for a circle.</summary>
    public readonly float Width;

    public TelegraphArea(TelegraphShape shape, Vector3 origin, Vector3 direction, float length, float width)
    {
        Shape = shape;
        Origin = origin;
        Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
        Direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
        Length = Mathf.Max(0.1f, length);
        Width = Mathf.Max(0.1f, width);
    }

    /// <summary>Whether a point is in the area, or within <paramref name="margin"/> of it (heights aside).</summary>
    public bool Covers(Vector3 point, float margin = 0f)
    {
        Vector3 offset = point - Origin;
        offset.y = 0f;
        switch (Shape)
        {
            case TelegraphShape.Cone:
                float distance = offset.magnitude;
                if (distance > Length + margin) return false;
                if (distance <= margin) return true;
                return Vector3.Angle(Direction, offset) <= Width * 0.5f + Mathf.Rad2Deg * Mathf.Atan2(margin, distance);
            case TelegraphShape.Line:
                float along = Vector3.Dot(offset, Direction);
                float across = Mathf.Abs(Vector3.Dot(offset, Side));
                return along >= -margin && along <= Length + margin && across <= Width * 0.5f + margin;
            default:
                return offset.sqrMagnitude <= (Length + margin) * (Length + margin);
        }
    }

    /// <summary>The quickest way out of the area from a point inside it, along the ground.</summary>
    public Vector3 WayOut(Vector3 point)
    {
        Vector3 offset = point - Origin;
        offset.y = 0f;
        switch (Shape)
        {
            case TelegraphShape.Circle:
                return offset.sqrMagnitude > 0.01f ? offset.normalized : Side;
            default: // out of a cone or a line sideways, to the nearer side
                return Vector3.Dot(offset, Side) >= 0f ? Side : -Side;
        }
    }

    private Vector3 Side => new(Direction.z, 0f, -Direction.x);
}

/// <summary>
/// The warning on the ground before a telegraphed attack (TelegraphAbility) lands: its shape, in the ability's element's
/// colour, filling up from the caster outward (from the middle, for a circle) over the wind-up, then the hit. Every
/// machine shows its own, as every machine replays the cast; the hit only does harm on the host (CombatStatHandler).
///
/// Indicators are pooled, and draw with the TelegraphIndicator material (Resources) on shared meshes: a unit disc and
/// strip scaled to the area, and one sector per cone angle. Creatures that dodge (AIChaseState) step out of the ones
/// their enemies cast, through <see cref="Active"/>.
/// </summary>
public class TelegraphIndicator : MonoBehaviour
{
    public const string MaterialResource = "TelegraphIndicator";
    private const float GroundLift = 0.06f; // above the ground, against flickering
    private const int CircleSides = 48;
    private const int ConeStepsPer90Degrees = 12;
    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

    private static readonly List<TelegraphIndicator> active = new();
    /// <summary>The indicators showing on this machine, their attacks still to land.</summary>
    public static IReadOnlyList<TelegraphIndicator> Active => active;

    private static ObjectPool<TelegraphIndicator> pool;
    private static Transform poolRoot;
    private static Material material;
    private static Mesh circleMesh, lineMesh;
    private static readonly Dictionary<int, Mesh> coneMeshes = new();

    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock block;
    private TelegraphArea area;
    private float startTime, windUp;
    private Action landing;

    /// <summary>Who cast the attack.</summary>
    public LivingBeing Caster { get; private set; }
    public string AbilityName { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
        pool = null;
        poolRoot = null;
        coneMeshes.Clear();
    }

    /// <summary>
    /// Shows the area on the ground filling up over <paramref name="seconds"/>, then runs <paramref name="land"/>
    /// (unless the caster is gone or dead by then) and puts the indicator away.
    /// </summary>
    public static void Show(TelegraphArea area, LivingBeing caster, string abilityName, Color color, float seconds, Action land)
    {
        pool ??= new ObjectPool<TelegraphIndicator>(Create, i => i.gameObject.SetActive(true), i => i.gameObject.SetActive(false),
            i => { if (i != null) Destroy(i.gameObject); }, collectionCheck: false, defaultCapacity: 8, maxSize: 64);
        TelegraphIndicator indicator = pool.Get();
        while (indicator == null) indicator = pool.Get(); // skips any destroyed from outside
        indicator.Begin(area, caster, abilityName, color, seconds, land);
    }

    private static TelegraphIndicator Create()
    {
        if (poolRoot == null)
        {
            GameObject root = new("[Telegraphs]");
            DontDestroyOnLoad(root);
            poolRoot = root.transform;
        }
        if (material == null) material = Resources.Load<Material>(MaterialResource);
        GameObject go = new("Telegraph");
        go.transform.SetParent(poolRoot, false);
        TelegraphIndicator indicator = go.AddComponent<TelegraphIndicator>();
        indicator.meshFilter = go.AddComponent<MeshFilter>();
        indicator.meshRenderer = go.AddComponent<MeshRenderer>();
        indicator.meshRenderer.sharedMaterial = material;
        indicator.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        indicator.meshRenderer.receiveShadows = false;
        indicator.block = new MaterialPropertyBlock();
        return indicator;
    }

    private void Begin(TelegraphArea shownArea, LivingBeing caster, string abilityName, Color color, float seconds, Action land)
    {
        area = shownArea;
        Caster = caster;
        AbilityName = abilityName;
        landing = land;
        windUp = Mathf.Max(0.05f, seconds);
        startTime = Time.time;
        if (caster != null && caster.abilityHandler != null) caster.abilityHandler.WarnedAt = startTime;

        Transform t = transform;
        t.SetPositionAndRotation(area.Origin + Vector3.up * GroundLift, Quaternion.LookRotation(area.Direction));
        switch (area.Shape)
        {
            case TelegraphShape.Cone:
                meshFilter.sharedMesh = ConeMesh(area.Width);
                t.localScale = Vector3.one * area.Length;
                break;
            case TelegraphShape.Line:
                meshFilter.sharedMesh = lineMesh ??= BuildLineMesh();
                t.localScale = new Vector3(area.Width, 1f, area.Length);
                break;
            default:
                meshFilter.sharedMesh = circleMesh ??= BuildCircleMesh();
                t.localScale = Vector3.one * area.Length;
                break;
        }
        block.SetColor(ColorId, color);
        block.SetFloat(FillId, 0f);
        meshRenderer.SetPropertyBlock(block);
        active.Add(this);
    }

    /// <summary>Whether a point is in the area, or within <paramref name="margin"/> of it.</summary>
    public bool Covers(Vector3 point, float margin = 0f) => area.Covers(point, margin);

    /// <summary>The quickest way out of the area from a point inside it.</summary>
    public Vector3 WayOut(Vector3 point) => area.WayOut(point);

    /// <summary>Seconds until it lands.</summary>
    public float SecondsLeft => Mathf.Max(0f, startTime + windUp - Time.time);

    private void Update()
    {
        float fill = Mathf.Clamp01((Time.time - startTime) / windUp);
        block.SetFloat(FillId, fill);
        meshRenderer.SetPropertyBlock(block);
        if (fill < 1f) return;

        Action land = landing;
        LivingBeing caster = Caster;
        End();
        if (caster != null && !caster.Dead) land?.Invoke();
    }

    private void End()
    {
        active.Remove(this);
        landing = null;
        Caster = null;
        pool.Release(this);
    }

    private void OnDestroy() => active.Remove(this);

    #region Meshes
    // uv.x: how far out (0 at the origin, 1 at the far edge); uv.y: across (0 and 1 at the side edges; 0.5 for a circle,
    // which has none). The shader fills up to _Fill along uv.x and outlines the edges.
    private static Mesh BuildCircleMesh()
    {
        List<Vector3> vertices = new() { Vector3.zero };
        List<Vector2> uvs = new() { new Vector2(0f, 0.5f) };
        List<int> triangles = new();
        for (int i = 0; i <= CircleSides; i++)
        {
            float angle = i * Mathf.PI * 2f / CircleSides;
            vertices.Add(new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)));
            uvs.Add(new Vector2(1f, 0.5f));
            if (i > 0) triangles.AddRange(new[] { 0, i, i + 1 });
        }
        return ToMesh("Telegraph circle", vertices, uvs, triangles);
    }

    // From the origin forward along +z, 1 long and 1 wide; scaled to the line.
    private static Mesh BuildLineMesh()
    {
        List<Vector3> vertices = new();
        List<Vector2> uvs = new();
        List<int> triangles = new();
        const int Segments = 8; // so the fill's front edge is drawn along the strip
        for (int i = 0; i <= Segments; i++)
        {
            float along = i / (float)Segments;
            vertices.Add(new Vector3(-0.5f, 0f, along));
            vertices.Add(new Vector3(0.5f, 0f, along));
            uvs.Add(new Vector2(along, 0f));
            uvs.Add(new Vector2(along, 1f));
            if (i == 0) continue;
            int a = (i - 1) * 2;
            triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
        }
        return ToMesh("Telegraph line", vertices, uvs, triangles);
    }

    // A sector of radius 1 round +z, one per angle (whole degrees).
    private static Mesh ConeMesh(float angle)
    {
        int degrees = Mathf.Clamp(Mathf.RoundToInt(angle), 1, 359);
        if (coneMeshes.TryGetValue(degrees, out Mesh mesh) && mesh != null) return mesh;

        int steps = Mathf.Max(2, Mathf.CeilToInt(degrees / 90f * ConeStepsPer90Degrees));
        List<Vector3> vertices = new();
        List<Vector2> uvs = new();
        List<int> triangles = new();
        // A strip from a tiny inner arc to the rim, so uv.y runs 0 to 1 across the sector right down its sides.
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float a = (t - 0.5f) * degrees * Mathf.Deg2Rad;
            Vector3 direction = new(Mathf.Sin(a), 0f, Mathf.Cos(a));
            vertices.Add(direction * 0.01f);
            vertices.Add(direction);
            uvs.Add(new Vector2(0f, t));
            uvs.Add(new Vector2(1f, t));
            if (i == 0) continue;
            int b = (i - 1) * 2;
            triangles.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
        }
        mesh = ToMesh($"Telegraph cone {degrees}", vertices, uvs, triangles);
        coneMeshes[degrees] = mesh;
        return mesh;
    }

    private static Mesh ToMesh(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Mesh mesh = new() { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
    #endregion
}
