using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns imported meshes into alchemy tools players can find and examine. A model (FBX) may hold one tool or many: every object
/// directly under its root is a tool. For each, this makes or updates:
///  - a prefab variant of the base ToolPrefab (LootableTool, reach trigger, and a kinematic Rigidbody, so it stays where it stands), showing the mesh instead of the sprite,
///  - the mesh scaled so its longest side is a share of the player's height (half, unless changed), standing on the prefab's origin,
///  - a solid box fitted to the mesh, and the trigger reaching a little past it, where a player finds the tool and can examine it (its message is in the Lore asset),
///  - its entry in the GameCatalog, which is where an elemental room's chest finds the tools it drops (LootSpawnHandler).
///
/// Which AlchemyTool a mesh is follows from its name; the window shows the match and lets it be changed, and a mesh that
/// already has a prefab keeps the tool it was given there. A tool that is
/// not in the AlchemyTool enum yet has to be added at the end of the enum first (saves store tools by number).
///
/// Running it again on the same model updates the existing prefabs in place, so their GUIDs are kept.
///
/// Menu: SummonSupport > Alchemy > Set Up Tools From Meshes
/// </summary>
public class AlchemyToolFromMeshSetup : EditorWindow
{
    public const string PrefabFolder = "Assets/Prefabs/LootPrefabs/Tools";
    private const string BasePrefabPath = "Assets/Prefabs/LootPrefabs/ToolPrefab.prefab";
    private const string PlayerPrefabPath = "Assets/Prefabs/LivingBeings/PlayerPrefab/3DPlayer.prefab";
    private const string ModelsFolder = "Assets/Meshes/MapObjects/Alchemy/Tools";
    private const string ModelObjectName = "Model";
    private const string SpriteObjectName = "ToolSprite";
    private const float DefaultShareOfPlayer = 0.5f;
    private const float PickupReach = 0.6f; // how far the reach trigger goes past the solid box
    private const float MinimumBoxSide = 0.1f;
    private const int MostTypos = 2;

    // Mesh names that are neither the tool's name nor a typo of it.
    private static readonly Dictionary<string, AlchemyTool> OtherNames = new()
    {
        { "accuratescales", AlchemyTool.AccurateWeights },
        { "scales", AlchemyTool.AccurateWeights },
    };

    /// <summary>One mesh object of a model and the tool it becomes (null: none, it is skipped).</summary>
    public class Piece
    {
        public GameObject Source;
        public AlchemyTool? Tool;
    }

    private GameObject model;
    private List<Piece> pieces = new();
    private float shareOfPlayer = DefaultShareOfPlayer;
    private string lastReport;
    private Vector2 scroll;

    #region Window
    [MenuItem("SummonSupport/Alchemy/Set Up Tools From Meshes")]
    private static void Open() => GetWindow<AlchemyToolFromMeshSetup>("Alchemy Tools");

    private void OnEnable()
    {
        if (model != null || !AssetDatabase.IsValidFolder(ModelsFolder)) return;
        string first = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder }).Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(path => path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));
        if (first != null) SetModel(AssetDatabase.LoadAssetAtPath<GameObject>(first));
    }

    private void SetModel(GameObject picked)
    {
        model = picked;
        pieces = model != null ? FindPieces(model) : new List<Piece>();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUI.BeginChangeCheck();
        GameObject picked = (GameObject)EditorGUILayout.ObjectField(new GUIContent("FBX", "A model with one tool or many: every object directly under its root is a tool."), model, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck()) SetModel(picked);
        // A reimport replaces the model's objects.
        if (model != null && pieces.Any(piece => piece.Source == null)) SetModel(model);

        shareOfPlayer = EditorGUILayout.Slider(new GUIContent("Share Of Player Height", "The longest side of every tool, as a share of the player's height."), shareOfPlayer, 0.1f, 1f);

        EditorGUILayout.Space();
        if (model != null)
        {
            EditorGUILayout.LabelField("Meshes", EditorStyles.boldLabel);
            foreach (Piece piece in pieces) DrawPiece(piece);

            string problem = Problem(pieces);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);

            using (new EditorGUI.DisabledScope(problem != null || pieces.All(piece => piece.Tool == null)))
                if (GUILayout.Button("Create / Update Tools", GUILayout.Height(28)))
                    lastReport = SetUpTools(pieces, shareOfPlayer);
        }
        if (!string.IsNullOrEmpty(lastReport)) EditorGUILayout.HelpBox(lastReport, MessageType.Info);

        EditorGUILayout.EndScrollView();
    }

    private static void DrawPiece(Piece piece)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            bool use = EditorGUILayout.ToggleLeft(piece.Source.name, piece.Tool != null);
            if (!use) piece.Tool = null;
            else piece.Tool ??= default(AlchemyTool);

            if (piece.Tool != null) piece.Tool = (AlchemyTool)EditorGUILayout.EnumPopup(piece.Tool.Value);
            else EditorGUILayout.LabelField("(no tool of this name)");
        }
    }

    private static string Problem(List<Piece> pieces)
    {
        IGrouping<AlchemyTool, Piece> twice = pieces.Where(piece => piece.Tool != null).GroupBy(piece => piece.Tool.Value).FirstOrDefault(group => group.Count() > 1);
        return twice == null ? null : $"{string.Join(" and ", twice.Select(piece => piece.Source.name))} are both set to {twice.Key}.";
    }
    #endregion

    #region Matching meshes to tools
    /// <summary>The model's tools, each with the AlchemyTool its name matches.</summary>
    public static List<Piece> FindPieces(GameObject model)
    {
        // A model of a single object is imported without a parent around it: the root is the tool.
        IEnumerable<GameObject> sources = model.GetComponent<Renderer>() != null
            ? new[] { model }
            : model.transform.Cast<Transform>().Select(child => child.gameObject).Where(child => child.GetComponentInChildren<Renderer>() != null);
        return sources.Select(source => new Piece { Source = source, Tool = ToolSetUpBefore(source) ?? MatchTool(source.name) }).ToList();
    }

    // The tool whose prefab shows this mesh already, so a match made by hand isn't lost.
    private static AlchemyTool? ToolSetUpBefore(GameObject source)
    {
        MeshFilter mesh = source.GetComponentInChildren<MeshFilter>();
        if (mesh == null || !AssetDatabase.IsValidFolder(PrefabFolder)) return null;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
        {
            LootableTool prefab = AssetDatabase.LoadAssetAtPath<LootableTool>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null && prefab.GetComponentsInChildren<MeshFilter>().Any(filter => filter.sharedMesh == mesh.sharedMesh)) return prefab.tool;
        }
        return null;
    }

    private static AlchemyTool? MatchTool(string meshName)
    {
        string name = Plain(meshName);
        if (OtherNames.TryGetValue(name, out AlchemyTool other)) return other;

        AlchemyTool[] tools = (AlchemyTool[])Enum.GetValues(typeof(AlchemyTool));
        AlchemyTool closest = tools.OrderBy(tool => Typos(name, Plain(tool.ToString()))).First();
        return Typos(name, Plain(closest.ToString())) <= MostTypos ? closest : null;
    }

    private static string Plain(string name) => new(name.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

    // The edit distance: how many letters to add, remove or change to turn one name into the other.
    private static int Typos(string a, string b)
    {
        int[,] distance = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) distance[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) distance[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                distance[i, j] = Mathf.Min(distance[i - 1, j] + 1, distance[i, j - 1] + 1, distance[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return distance[a.Length, b.Length];
    }
    #endregion

    #region Building the prefabs
    /// <summary>Makes or updates the prefab of every piece that has a tool, and lists them in the GameCatalog. Returns a report.</summary>
    public static string SetUpTools(List<Piece> pieces, float shareOfPlayer = DefaultShareOfPlayer)
    {
        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (basePrefab == null || player == null)
        {
            string missing = $"Prefab not found: {(basePrefab == null ? BasePrefabPath : PlayerPrefabPath)}";
            Debug.LogError(missing);
            return missing;
        }

        float size = PlayerHeight(player) * shareOfPlayer;
        StringBuilder report = new();
        report.AppendLine($"Longest side of each tool: {size:F2} m");
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(PrefabFolder).Replace('\\', '/'), Path.GetFileName(PrefabFolder));

        foreach (Piece piece in pieces)
        {
            if (piece.Tool == null)
            {
                report.AppendLine($"{piece.Source.name}: skipped, no tool of this name");
                continue;
            }
            LootableTool prefab = SetUpTool(basePrefab, piece.Source, piece.Tool.Value, size, report);
            ListInCatalog(prefab);
        }

        AssetDatabase.SaveAssets();
        string result = report.ToString().TrimEnd();
        Debug.Log($"Alchemy tools set up:\n{result}");
        return result;
    }

    private static LootableTool SetUpTool(GameObject basePrefab, GameObject source, AlchemyTool tool, float size, StringBuilder report)
    {
        string path = $"{PrefabFolder}/Tool_{tool}.prefab";
        bool created = !File.Exists(path);
        if (created)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            instance.transform.position = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(instance, path);
            DestroyImmediate(instance);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.GetComponent<LootableTool>().tool = tool;
            Bounds bounds = ReplaceModel(root.transform, source, size);
            FitColliders(root, bounds);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            report.AppendLine($"{source.name}: {(created ? "created" : "updated")} {path}, {bounds.size.x:F2} x {bounds.size.y:F2} x {bounds.size.z:F2} m");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return AssetDatabase.LoadAssetAtPath<LootableTool>(path);
    }

    // The mesh in place of the sprite (or of the mesh of an earlier run), scaled and standing on the origin. Returns its bounds.
    private static Bounds ReplaceModel(Transform root, GameObject source, float size)
    {
        foreach (string old in new[] { SpriteObjectName, ModelObjectName })
        {
            Transform child = root.Find(old);
            if (child != null) DestroyImmediate(child.gameObject);
        }

        // A copy of the model's object: it uses the FBX's own mesh and materials, and keeps the rotation of its axis conversion.
        GameObject copy = Instantiate(source, root);
        copy.name = ModelObjectName;
        copy.transform.localPosition = Vector3.zero;

        Vector3 unscaled = RendererBounds(copy).size;
        copy.transform.localScale *= size / Mathf.Max(unscaled.x, unscaled.y, unscaled.z);
        Bounds bounds = RendererBounds(copy);
        Vector3 toOrigin = root.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        copy.transform.position += toOrigin;
        bounds.center += toOrigin - root.position;
        return bounds;
    }

    // The base's solid capsule would let a tool roll, so tools get a box; its trigger capsule is where players find and examine it.
    private static void FitColliders(GameObject root, Bounds bounds)
    {
        foreach (CapsuleCollider capsule in root.GetComponents<CapsuleCollider>())
        {
            if (!capsule.isTrigger)
            {
                DestroyImmediate(capsule);
                continue;
            }
            capsule.direction = 1;
            capsule.center = bounds.center;
            capsule.radius = new Vector2(bounds.extents.x, bounds.extents.z).magnitude + PickupReach;
            capsule.height = bounds.size.y + 2f * capsule.radius;
        }

        if (!root.TryGetComponent(out BoxCollider box)) box = root.AddComponent<BoxCollider>();
        box.size = Vector3.Max(bounds.size, Vector3.one * MinimumBoxSide);
        box.center = new Vector3(bounds.center.x, box.size.y * 0.5f, bounds.center.z);
    }

    private static void ListInCatalog(LootableTool prefab)
    {
        GameCatalog catalog = GameCatalog.Current;
        if (catalog == null) return;
        SerializedObject serialized = new(catalog);
        SerializedProperty list = serialized.FindProperty("toolPrefabs");
        for (int i = list.arraySize - 1; i >= 0; i--)
        {
            UnityEngine.Object listed = list.GetArrayElementAtIndex(i).objectReferenceValue;
            if (listed == prefab) return;
            if (listed == null) list.DeleteArrayElementAtIndex(i); // its prefab was deleted
        }
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = prefab;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
    #endregion

    #region Measuring
    private static float PlayerHeight(GameObject playerPrefab)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(playerPrefab));
        try
        {
            return RendererBounds(contents).size.y;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // Around the meshes only: particle systems and lines have bounds of their own.
    private static Bounds RendererBounds(GameObject target)
    {
        Bounds? bounds = null;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
            if (bounds is not Bounds sum) bounds = renderer.bounds;
            else
            {
                sum.Encapsulate(renderer.bounds);
                bounds = sum;
            }
        }
        return bounds ?? new Bounds(target.transform.position, Vector3.one);
    }
    #endregion
}
