using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The fog, high fog and drifting particles of one elemental path, as its biome sets them (<see cref="Biome_SO"/>, Path
/// fog, Path high fog and Path particles). WorldGenerator makes one for each path; every machine builds its own from the village's seed,
/// so nothing of it crosses the network.
///
/// The low fog and the particles are meshes that follow the path's floor from the village's edge to the room's door and stay between its walls:
/// the fog a lid over the floor (SummonSupport/PathFog), the particles quads the graphics card moves
/// (SummonSupport/PathParticles). The high fog is one box round the whole path that its shader looks through
/// (SummonSupport/PathHighFog), with a map of where in it the path runs. There is nothing to update: a CullingGroup tells when a stretch of path comes near
/// the camera or leaves it, and only the near ones are drawn.
/// </summary>
public class PathEffects : MonoBehaviour
{
    private const int PointsPerStretch = 12;   // of the path's points, in one piece of fog and particles
    private const float VillageFade = 12f;     // metres over which the effects set in from the village's edge
    private const float RoomFade = 8f;         // and fade out before the room's door
    private const float WallClearance = 1f;    // between a particle's floating space and the walls
    private const float FloorSampleReach = 0.8f; // how far out to a wall the floor is measured, as a share
    private const int MaxParticlesPerPath = 4000;
    private const float MapCell = 2f;          // metres of path a pixel of the high fog's map covers
    private const float ThinningAtMost = 8f;   // at a High Fog Thinning of 1, fog falls to e^-8 over its height
    // Across the path: -1 and 1 at its walls.
    private static readonly float[] Columns = { -1f, -0.5f, 0f, 0.5f, 1f };
    private static readonly Vector2[] Corners = { new(-1f, -1f), new(-1f, 1f), new(1f, 1f), new(1f, -1f) };

    private Biome_SO biome;
    private PathLayout path;
    private WorldTerrain terrain;
    private int region;
    private int seed;
    private float fogDistance, particleDistance;

    // Per stretch: where it lies, and what is drawn there (null where the biome has none).
    private BoundingSphere[] stretches;
    private MeshRenderer[] fog, particles;
    private MeshRenderer highFog;
    private bool[] near; // per stretch: near enough for its fog; the high fog is drawn while any is
    // The meshes and the map made for this path. Serialized, so the editor's preview can still destroy them after
    // scripts recompile.
    [SerializeField, HideInInspector] private List<Object> generated = new();
    private CullingGroup culling;

    /// <summary>Builds the biome's fog and particles along a path. They are drawn up to these distances from the camera.</summary>
    public void Build(Biome_SO biome, PathLayout path, WorldTerrain terrain, int region, int seed, float fogDistance, float particleDistance)
    {
        this.biome = biome;
        this.path = path;
        this.terrain = terrain;
        this.region = region;
        this.seed = seed;
        this.fogDistance = fogDistance;
        this.particleDistance = Mathf.Min(particleDistance, fogDistance);
#if UNITY_EDITOR
        biome.Edited -= RebuildSoon;
        biome.Edited += RebuildSoon;
#endif
        BuildStretches();
    }

    private void OnEnable() => StartCulling();

    private void OnDisable()
    {
        culling?.Dispose();
        culling = null;
    }

    private void OnDestroy()
    {
#if UNITY_EDITOR
        if (biome != null) biome.Edited -= RebuildSoon;
#endif
        DestroyGenerated();
    }

    #region Building
    private void BuildStretches()
    {
        // The path starts inside the village's clearing; its own ground, and its effects, from where it leaves that.
        Vector3[] points = path.Points;
        int first = 0;
        while (first < points.Length - 1 && terrain.CellAt(points[first]) != region) first++;
        float[] distances = new float[points.Length];
        for (int i = first + 1; i < points.Length; i++) distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);

        int count = Mathf.CeilToInt((points.Length - 1 - first) / (float)PointsPerStretch);
        stretches = new BoundingSphere[count];
        fog = new MeshRenderer[count];
        particles = new MeshRenderer[count];
        near = new bool[count];
        MaterialPropertyBlock fogBlock = biome.PathFog && biome.FogMaterial != null ? FogBlock() : null;
        MaterialPropertyBlock particleBlock = biome.PathParticles && biome.ParticleMaterial != null ? ParticleBlock() : null;
        System.Random random = new(seed);
        for (int s = 0; s < count; s++)
        {
            int from = first + s * PointsPerStretch, to = Mathf.Min(from + PointsPerStretch, points.Length - 1);
            Bounds bounds = new(OnFloor(points[from], Vector3.zero), Vector3.zero);
            for (int k = from; k <= to; k++) bounds.Encapsulate(OnFloor(points[k], Vector3.zero));
            // Room for the whole width, the floor's unevenness, and what stands or moves above it.
            bounds.Expand(new Vector3(path.Width, 2f * (1f + Mathf.Max(biome.FogHeight, biome.ParticleHeight + Mathf.Abs(biome.ParticleRiseSpeed) * biome.ParticleLifetime)), path.Width));
            stretches[s] = new BoundingSphere(bounds.center, bounds.extents.magnitude);
            if (fogBlock != null) fog[s] = AddRenderer("Fog", FogMesh(from, to, distances), biome.FogMaterial, fogBlock, bounds);
            if (particleBlock != null) particles[s] = AddRenderer("Particles", ParticleMesh(from, to, distances, random), biome.ParticleMaterial, particleBlock, bounds);
        }
        highFog = biome.HighFog && biome.HighFogMaterial != null ? BuildHighFog(first, distances) : null;
        StartCulling();
    }

    // One box round the path, from its lowest floor to the fog's top above its highest, turned the way the path runs,
    // and the map of the path in it, looked at from above.
    private MeshRenderer BuildHighFog(int first, float[] distances)
    {
        Vector3[] points = path.Points;
        Vector3 forward = WorldLayout.DirectionVector(path.Direction);
        Vector3 side = Side(forward);
        float halfWidth = path.Width * 0.5f;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int k = first; k < points.Length; k++)
        {
            Vector2 flat = new(Vector3.Dot(points[k], forward), Vector3.Dot(points[k], side));
            min = Vector2.Min(min, flat);
            max = Vector2.Max(max, flat);
        }
        // A pixel to spare all round, so the map's border lies outside the path.
        min -= Vector2.one * (halfWidth + MapCell);
        max += Vector2.one * (halfWidth + MapCell);
        int length = Mathf.CeilToInt((max.x - min.x) / MapCell), width = Mathf.CeilToInt((max.y - min.y) / MapCell);

        Color[] pixels = new Color[length * width];
        float lowest = float.MaxValue, highest = float.MinValue;
        for (int z = 0; z < width; z++)
        {
            for (int x = 0; x < length; x++)
            {
                Vector3 position = forward * (min.x + (x + 0.5f) * MapCell) + side * (min.y + (z + 0.5f) * MapCell);
                NearestOnPath(position, first, distances, out Vector3 nearest, out float distance);
                Vector3 offset = position - nearest;
                offset.y = 0f;
                float floor = OnFloor(nearest, offset).y;
                lowest = Mathf.Min(lowest, floor);
                highest = Mathf.Max(highest, floor);
                pixels[z * length + x] = new Color(1f - offset.magnitude / halfWidth, floor, EndFade(distance, distances[^1], biome.HighFogVillageFade), 1f);
            }
        }
        for (int i = 0; i < pixels.Length; i++) pixels[i].g -= lowest;
        Texture2D map = new(length, width, TextureFormat.RGBAHalf, false, true)
        {
            name = $"{biome.Element} path map",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        map.SetPixels(pixels);
        map.Apply(false, true);
        generated.Add(map);

        Vector3 origin = forward * min.x + side * min.y + Vector3.up * lowest;
        Vector3 along = forward * (length * MapCell), across = side * (width * MapCell), up = Vector3.up * (highest - lowest + biome.HighFogHeight);
        Vector3[] corners = { origin, origin + along, origin + along + across, origin + across, origin + up, origin + along + up, origin + along + across + up, origin + across + up };
        Mesh box = new() { vertices = corners, triangles = BoxTriangles };
        box.RecalculateBounds();
        return AddRenderer("High fog", box, biome.HighFogMaterial, HighFogBlock(map, origin, along, across, up.y), box.bounds);
    }

    // Faces outwards: along, across and up are forward, right and up.
    private static readonly int[] BoxTriangles =
    {
        0, 2, 1, 0, 3, 2, // bottom
        4, 5, 6, 4, 6, 7, // top
        0, 1, 5, 0, 5, 4, // left
        3, 6, 2, 3, 7, 6, // right
        0, 7, 3, 0, 4, 7, // back
        1, 6, 5, 1, 2, 6, // front
    };

    // The point of the path's centre line nearest to a position, seen from above, and how far along the path it lies.
    private void NearestOnPath(Vector3 position, int first, float[] distances, out Vector3 nearest, out float distance)
    {
        nearest = path.Points[first];
        distance = 0f;
        float best = float.MaxValue;
        for (int k = first + 1; k < path.Points.Length; k++)
        {
            Vector3 a = path.Points[k - 1], b = path.Points[k];
            float abX = b.x - a.x, abZ = b.z - a.z;
            float t = Mathf.Clamp01(((position.x - a.x) * abX + (position.z - a.z) * abZ) / Mathf.Max(abX * abX + abZ * abZ, 0.0001f));
            float dx = position.x - a.x - abX * t, dz = position.z - a.z - abZ * t;
            float square = dx * dx + dz * dz;
            if (square >= best) continue;
            best = square;
            nearest = Vector3.Lerp(a, b, t);
            distance = Mathf.Lerp(distances[k - 1], distances[k], t);
        }
    }

    private MeshRenderer AddRenderer(string name, Mesh mesh, Material material, MaterialPropertyBlock block, Bounds bounds)
    {
        if (mesh == null) return null;
        mesh.name = $"{biome.Element} path {name}";
        mesh.hideFlags = HideFlags.DontSave;
        mesh.bounds = bounds; // the shaders move the vertices
        mesh.UploadMeshData(true);
        generated.Add(mesh);
        GameObject part = new(name) { hideFlags = gameObject.hideFlags };
        part.transform.SetParent(transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer meshRenderer = part.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        meshRenderer.SetPropertyBlock(block);
        return meshRenderer;
    }

    // The path's floor from one of its points to another, a row of vertices at each.
    private Mesh FogMesh(int from, int to, float[] distances)
    {
        List<Vector3> vertices = new();
        List<Vector3> normals = new();
        List<Vector2> uvs = new();
        List<int> triangles = new();
        for (int k = from; k <= to; k++)
        {
            Vector3 side = Side(Along(k));
            // The floor's slope, which the fog's thickness along a line of sight depends on.
            Vector3 climb = OnFloor(path.Points[Mathf.Min(k + 1, path.Points.Length - 1)], Vector3.zero) - OnFloor(path.Points[Mathf.Max(k - 1, 0)], Vector3.zero);
            Vector3 normal = Vector3.Cross(climb, side).normalized;
            float endFade = EndFade(distances[k], distances[^1], VillageFade);
            foreach (float across in Columns)
            {
                vertices.Add(OnFloor(path.Points[k], side * (across * path.Width * 0.5f)));
                normals.Add(normal);
                uvs.Add(new Vector2(across, endFade));
            }
            if (k == from) continue;
            int row = vertices.Count - Columns.Length, before = row - Columns.Length;
            for (int c = 0; c < Columns.Length - 1; c++)
            {
                triangles.Add(before + c);
                triangles.Add(row + c);
                triangles.Add(row + c + 1);
                triangles.Add(before + c);
                triangles.Add(row + c + 1);
                triangles.Add(before + c + 1);
            }
        }
        Mesh mesh = new();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        return mesh;
    }

    // Particles scattered evenly over a stretch of the path, each a quad with its corners all at the particle's middle:
    // the shader spreads them. Null if none fall here.
    private Mesh ParticleMesh(int from, int to, float[] distances, System.Random random)
    {
        float perMetre = Mathf.Min(biome.ParticlesPer100m2 * 0.01f * path.Width, MaxParticlesPerPath / Mathf.Max(distances[^1], 1f));
        // Clear of the walls by as far as it sways.
        float reach = path.Width * 0.5f - WallClearance - biome.ParticleSway;
        if (reach <= 0f) reach = path.Width * 0.1f;
        List<Vector3> vertices = new();
        List<Vector3> alongs = new();
        List<Vector3> corners = new();
        List<Vector4> randoms = new();
        List<int> triangles = new();
        for (int k = from + 1; k <= to; k++)
        {
            Vector3 along = Along(k);
            Vector3 side = Side(along);
            float expected = perMetre * (distances[k] - distances[k - 1]);
            for (; expected > 0f; expected--)
            {
                if (random.NextDouble() > expected) continue;
                float t = (float)random.NextDouble();
                float sideways = ((float)random.NextDouble() * 2f - 1f) * reach;
                float height = Mathf.Lerp(0.1f, biome.ParticleHeight, (float)random.NextDouble());
                Vector4 numbers = new((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                if (random.NextDouble() > EndFade(Mathf.Lerp(distances[k - 1], distances[k], t), distances[^1], VillageFade)) continue; // thins out at the ends
                Vector3 middle = OnFloor(Vector3.Lerp(path.Points[k - 1], path.Points[k], t), side * sideways);
                // The way the floor runs, so a drifting particle climbs with it.
                Vector3 slope = (OnFloor(path.Points[k], side * sideways) - OnFloor(path.Points[k - 1], side * sideways)).normalized;
                middle.y += height;
                int corner = vertices.Count;
                foreach (Vector2 offset in Corners)
                {
                    vertices.Add(middle);
                    alongs.Add(slope);
                    corners.Add(new Vector3(offset.x, offset.y, height));
                    randoms.Add(numbers);
                }
                triangles.Add(corner);
                triangles.Add(corner + 1);
                triangles.Add(corner + 2);
                triangles.Add(corner);
                triangles.Add(corner + 2);
                triangles.Add(corner + 3);
            }
        }
        if (vertices.Count == 0) return null;
        Mesh mesh = new();
        mesh.SetVertices(vertices);
        mesh.SetNormals(alongs);
        mesh.SetUVs(0, corners);
        mesh.SetUVs(1, randoms);
        mesh.SetTriangles(triangles, 0);
        return mesh;
    }

    private MaterialPropertyBlock FogBlock()
    {
        MaterialPropertyBlock block = new();
        block.SetColor("_BaseColor", biome.FogColor);
        block.SetFloat("_Density", biome.FogDensity);
        block.SetFloat("_Height", biome.FogHeight);
        block.SetFloat("_MaxOpacity", biome.FogMaxOpacity);
        block.SetFloat("_EdgeFade", biome.FogEdgeFade);
        block.SetFloat("_Patchiness", biome.FogPatchiness);
        block.SetFloat("_PatchSize", biome.FogPatchSize);
        block.SetFloat("_DriftSpeed", biome.FogDriftSpeed);
        block.SetFloat("_Glow", biome.FogGlow);
        block.SetFloat("_ViewDistance", fogDistance);
        return block;
    }

    private MaterialPropertyBlock HighFogBlock(Texture2D map, Vector3 origin, Vector3 along, Vector3 across, float height)
    {
        MaterialPropertyBlock block = new();
        block.SetTexture("_PathMap", map);
        block.SetVector("_BoxOrigin", new Vector4(origin.x, origin.y, origin.z, height));
        // Over their squared lengths, so a position's share of the box is one dot product.
        along /= along.sqrMagnitude;
        across /= across.sqrMagnitude;
        block.SetVector("_BoxAxes", new Vector4(along.x, along.z, across.x, across.z));
        block.SetColor("_BaseColor", biome.HighFogColor);
        block.SetFloat("_Density", biome.HighFogDensity);
        block.SetFloat("_Height", biome.HighFogHeight);
        block.SetFloat("_Thinning", biome.HighFogThinning * ThinningAtMost / biome.HighFogHeight);
        block.SetFloat("_MaxOpacity", biome.HighFogMaxOpacity);
        block.SetFloat("_EdgeFade", biome.HighFogEdgeFade);
        block.SetFloat("_Patchiness", biome.HighFogPatchiness);
        block.SetFloat("_PatchSize", biome.HighFogPatchSize);
        block.SetFloat("_DriftSpeed", biome.HighFogDriftSpeed);
        block.SetFloat("_Brightness", biome.HighFogBrightness);
        block.SetFloat("_Glow", biome.HighFogGlow);
        block.SetFloat("_ClearDistance", biome.HighFogClearDistance);
        block.SetFloat("_ViewDistance", fogDistance);
        return block;
    }

    private MaterialPropertyBlock ParticleBlock()
    {
        MaterialPropertyBlock block = new();
        block.SetColor("_ColorA", biome.ParticleColorA);
        block.SetColor("_ColorB", biome.ParticleColorB);
        block.SetVector("_SizeLife", new Vector4(biome.ParticleSizeMin, biome.ParticleSizeMax, biome.ParticleLifetime, biome.ParticleGlow));
        block.SetVector("_Motion", new Vector4(biome.ParticleRiseSpeed, biome.ParticleDriftSpeed, biome.ParticleSway, biome.ParticleTwinkle));
        block.SetFloat("_Shape", (float)biome.ParticleShape);
        block.SetFloat("_ViewDistance", particleDistance);
        return block;
    }

    // The way the path runs through one of its points.
    private Vector3 Along(int k) => (path.Points[Mathf.Min(k + 1, path.Points.Length - 1)] - path.Points[Mathf.Max(k - 1, 0)]).normalized;

    private static Vector3 Side(Vector3 along) => new(along.z, 0f, -along.x);

    // Beside a point of the path, on its floor. By the walls the terrain has no floor height (GroundHeightAt), so
    // there it is the height a little further in.
    private Vector3 OnFloor(Vector3 point, Vector3 offset)
    {
        float reach = path.Width * 0.5f * FloorSampleReach;
        float height = terrain.GroundHeightAt(point + Vector3.ClampMagnitude(offset, reach));
        Vector3 position = point + offset;
        position.y = height;
        return position;
    }

    private static float EndFade(float distance, float length, float villageFade) =>
        Mathf.SmoothStep(0f, 1f, distance / villageFade) * Mathf.SmoothStep(0f, 1f, (length - distance) / RoomFade);

    /// <summary>Destroys the meshes and the map made for this path; the editor's preview calls it, as nothing else there does.</summary>
    public void DestroyGenerated()
    {
        foreach (Object made in generated)
        {
            if (made == null) continue;
            if (Application.isPlaying) Destroy(made);
            else DestroyImmediate(made);
        }
        generated.Clear();
    }
    #endregion

    #region Distance
    // Shows only the stretches near the camera, told by the engine when one comes near or leaves.
    private void StartCulling()
    {
        if (stretches == null || !Application.isPlaying) return; // the editor's preview shows them all
        culling?.Dispose();
        culling = null;
        Camera camera = Camera.main;
        if (camera == null) return;
        culling = new CullingGroup { targetCamera = camera, onStateChanged = OnStretchChanged };
        culling.SetBoundingSpheres(stretches);
        culling.SetBoundingSphereCount(stretches.Length);
        culling.SetBoundingDistances(new[] { particleDistance, fogDistance });
        culling.SetDistanceReferencePoint(camera.transform);
        for (int s = 0; s < stretches.Length; s++)
        {
            float distance = Vector3.Distance(camera.transform.position, stretches[s].position) - stretches[s].radius;
            Show(s, distance <= particleDistance ? 0 : distance <= fogDistance ? 1 : 2);
        }
    }

    private void OnStretchChanged(CullingGroupEvent change) => Show(change.index, change.currentDistance);

    // Band 0 is near enough for the particles, 1 for the fog, 2 for neither.
    private void Show(int stretch, int band)
    {
        if (fog[stretch] != null) fog[stretch].enabled = band <= 1;
        if (particles[stretch] != null) particles[stretch].enabled = band == 0;
        near[stretch] = band <= 1;
        if (highFog != null) highFog.enabled = System.Array.IndexOf(near, true) >= 0;
    }
    #endregion

#if UNITY_EDITOR
    // The biome was edited in the inspector: paths already built take it at once. Not inside OnValidate, where no
    // objects may be made.
    private void RebuildSoon()
    {
        UnityEditor.EditorApplication.delayCall -= Rebuild;
        UnityEditor.EditorApplication.delayCall += Rebuild;
    }

    private void Rebuild()
    {
        if (this == null) return;
        for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
        DestroyGenerated();
        BuildStretches();
    }
#endif
}
