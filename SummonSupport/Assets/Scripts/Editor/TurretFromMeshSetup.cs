using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns a turret model (an FBX or a prefab) into a playable turret, so each element can have its own look:
///  - a prefab variant of the base Turret prefab whose model is replaced by the new one,
///  - the head (turns to face each shot) and barrel (kicks back on each shot) found by name and given to TurretAimRig,
///  - the muzzle (where shots start) found by name, or placed at the front of the barrel (or head), under the head so
///    it turns with it, plus a hand-tuned offset; it becomes the turret's ability spawn,
///  - colliders inside the model removed (the turret's own shots would hit them), the hitbox (the root CapsuleCollider)
///    fitted to the model, and the HP bar moved to the top of it,
///  - the variant registered in the network prefab lists (the project has one: DefaultNetworkPrefabs),
///  - optionally, set as the turret prefab of an element's turret abilities (turret_P_Element, turret_W_Element),
///  - optionally, colored with an element's gradient: models baked in Grayscale mode by the Blender turret baker get
///    that element's material from TurretElementMaterials (one bake, any element).
/// Color Variants (foldout): Turret_Element prefab variants of a finished turret that only swap one material for an
/// element-colored Material Variant of it, e.g. one poison turret whose tank contents are acid, bacteria or virus colored.
///
/// Running it again on the same name updates the existing variant in place, so its GUID and the abilities pointing at
/// it are kept.
///
/// Model requirements are listed in the window (see Requirements).
///
/// Menu: SummonSupport > Turrets > Set Up Turret From Mesh
/// </summary>
public class TurretFromMeshSetup : EditorWindow
{
    // Found by GUID so moving or renaming its folder doesn't break the tool; variants are saved next to it.
    private const string BaseTurretGuid = "c49ee3750403ce64dbcdf2f4a2694c33";
    private const string ModelChildName = "Model";
    private const string MuzzleName = "Muzzle";
    private const string HpCanvasName = "Minion_HP_Canvas";
    private const string HealKey = "Heal";
    private const string DontAssign = "(don't assign)";
    private const string OwnMaterials = "(model's own materials)";
    // Shots fly level from the muzzle, so a high muzzle shoots over small enemies (the player's own shots start about this high).
    private const float MaxGoodMuzzleHeight = 1f;

    private const string Requirements =
        "Model requirements:\n" +
        "• Facing: the turret's front is +Z in Unity, up is +Y (Blender's default FBX export: front -Y, up +Z). Otherwise fix it with Rotation below.\n" +
        "• Head: a separate object (or bone) whose name contains the Head name below. It turns about the up axis around its pivot, so put its origin on the turning axis. Everything that should turn with it (barrel, muzzle...) must be its children.\n" +
        "• Barrel (optional): a child of the head, named with the Barrel name. It slides back along the shot on each shot, so it is fine for its pivot to be anywhere.\n" +
        "• Muzzle (optional): an empty under the head (not under the barrel, which moves when it recoils) named with the Muzzle name, where shots start. Without one, it is placed at the front of the barrel (or head) for you.\n" +
        "• Muzzle height: shots fly level, so keep the muzzle about 0.5–1 m above the ground (the player's own shots start at about 0.8 m), or small enemies are shot over.\n" +
        "• Base: anything else (not under the head) stays still.\n" +
        "• No animations, rig or Animator needed; colliders in the model are removed. Shots fly level, so nothing pitches up or down.\n" +
        "• Without a head the whole turret turns.";

    [SerializeField] private GameObject model;
    [SerializeField] private string turretName = "";
    [SerializeField] private float scale = 1f;
    [SerializeField] private Vector3 modelRotation;
    [SerializeField] private bool groundModel = true;
    [SerializeField] private string headName = "Head";
    [SerializeField] private string barrelName = "Barrel";
    [SerializeField] private string muzzleName = MuzzleName;
    [SerializeField] private Vector3 muzzleOffset;
    [SerializeField] private float recoilDistance = 0.15f;
    [SerializeField] private int useForIndex;
    [SerializeField] private bool assignProjectileTurret = true;
    [SerializeField] private bool assignWaveTurret = true;
    [SerializeField] private int colorIndex;

    // Color variants: Turret_<Element> prefab variants of a finished turret that differ only in one material's color.
    [SerializeField] private GameObject variantSource;
    [SerializeField] private Material variantMaterial;
    [SerializeField] private List<Element> variantElements = new();
    [SerializeField] private float variantGlow;
    [SerializeField] private bool variantAssignAbilities = true;
    private bool showColorVariants;

    private Vector2 scroll;
    private string lastReport = "";
    private bool showRequirements = true;

    [MenuItem("SummonSupport/Turrets/Set Up Turret From Mesh")]
    private static void Open()
    {
        GetWindow<TurretFromMeshSetup>("Turret From Mesh");
    }

    private static string BaseTurretPath => AssetDatabase.GUIDToAssetPath(BaseTurretGuid);
    private static string TurretsFolder
    {
        get
        {
            string basePath = BaseTurretPath;
            return string.IsNullOrEmpty(basePath) ? "Assets" : Path.GetDirectoryName(basePath).Replace('\\', '/');
        }
    }
    private string VariantPath => $"{TurretsFolder}/{turretName}.prefab";

    private static string[] UseForOptions
    {
        get
        {
            List<string> options = new() { DontAssign };
            foreach (Element element in Enum.GetValues(typeof(Element)))
                if (element != Element.None) options.Add(element.ToString());
            options.Add(HealKey);
            return options.ToArray();
        }
    }

    private static string[] ColorOptions
    {
        get
        {
            List<string> options = new() { OwnMaterials };
            foreach (Element element in Enum.GetValues(typeof(Element)))
                if (element != Element.None) options.Add(element.ToString());
            return options.ToArray();
        }
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        showRequirements = EditorGUILayout.Foldout(showRequirements, "Requirements", true);
        if (showRequirements) EditorGUILayout.HelpBox(Requirements, MessageType.None);

        EditorGUILayout.LabelField("Model", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        GameObject picked = (GameObject)EditorGUILayout.ObjectField("Model (FBX or prefab)", model, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck())
        {
            model = picked;
            if (model != null) turretName = DefaultTurretName();
        }
        turretName = EditorGUILayout.TextField("Turret Name", turretName);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Model Transform (tune by hand)", EditorStyles.boldLabel);
        scale = EditorGUILayout.FloatField("Scale", scale);
        modelRotation = EditorGUILayout.Vector3Field("Rotation (facing)", modelRotation);
        groundModel = EditorGUILayout.Toggle(new GUIContent("Stand On Ground", "Lift or lower the model so its lowest point is at the turret's origin (where it is placed on the ground)."), groundModel);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Moving Parts (found by name, ignoring case)", EditorStyles.boldLabel);
        headName = EditorGUILayout.TextField("Head Name", headName);
        barrelName = EditorGUILayout.TextField("Barrel Name", barrelName);
        muzzleName = EditorGUILayout.TextField("Muzzle Name", muzzleName);
        muzzleOffset = EditorGUILayout.Vector3Field(new GUIContent("Muzzle Offset", "Added to the muzzle's position, in the turret's space (+Z forward)."), muzzleOffset);
        recoilDistance = EditorGUILayout.FloatField(new GUIContent("Recoil Distance", "How far the barrel kicks back on each shot, in metres."), recoilDistance);
        if (model != null)
        {
            Transform head = FindPart(model.transform, headName, null);
            Transform barrel = FindPart(head != null ? head : model.transform, barrelName, head);
            Transform muzzle = FindPart(model.transform, muzzleName, null);
            EditorGUILayout.LabelField($"Head: {Describe(head, "none (the whole turret turns)")}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Barrel: {Describe(barrel, head == null ? "none" : "none under the head (no recoil)")}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Muzzle: {Describe(muzzle, "none (placed at the front of the barrel or head)")}", EditorStyles.miniLabel);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Use For", EditorStyles.boldLabel);
        string[] options = UseForOptions;
        EditorGUI.BeginChangeCheck();
        useForIndex = EditorGUILayout.Popup("Element", Mathf.Clamp(useForIndex, 0, options.Length - 1), options);
        if (EditorGUI.EndChangeCheck())
        {
            int matching = Array.IndexOf(ColorOptions, options[useForIndex]);
            if (matching > 0 && matching != colorIndex)
            {
                colorIndex = matching;
                if (model != null) turretName = DefaultTurretName();
            }
        }
        using (new EditorGUI.DisabledScope(useForIndex == 0))
        {
            assignProjectileTurret = EditorGUILayout.Toggle($"turret_P_{options[useForIndex]}", assignProjectileTurret);
            assignWaveTurret = EditorGUILayout.Toggle($"turret_W_{options[useForIndex]}", assignWaveTurret);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Colors", EditorStyles.boldLabel);
        string[] colorOptions = ColorOptions;
        EditorGUI.BeginChangeCheck();
        colorIndex = EditorGUILayout.Popup(new GUIContent("Element Gradient", "Colors a model baked in Grayscale mode with this element's gradient from the GradientLibraryAsset, so one model can make a turret for every element."),
            Mathf.Clamp(colorIndex, 0, colorOptions.Length - 1), colorOptions);
        if (EditorGUI.EndChangeCheck() && model != null) turretName = DefaultTurretName();
        if (model != null && colorIndex > 0)
        {
            Texture2D pattern = TurretElementMaterials.FindPattern(model);
            EditorGUILayout.LabelField(pattern != null
                ? $"Pattern: '{pattern.name}'. Tune brightness on M_..._Pattern in {TurretElementMaterials.MaterialsFolder}."
                : "No _Pattern texture on the model: bake it in Grayscale mode. Its own materials are kept.", EditorStyles.miniLabel);
        }

        EditorGUILayout.Space();
        if (model != null)
        {
            bool exists = File.Exists(VariantPath);
            EditorGUILayout.HelpBox($"Prefab: {VariantPath}{(exists ? " (exists, will be updated)" : "")}", MessageType.None);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(turretName) || scale <= 0f))
            {
                if (GUILayout.Button(exists ? "Update Turret" : "Create Turret", GUILayout.Height(28)))
                    lastReport = SetUpTurret();
            }
        }

        EditorGUILayout.Space();
        showColorVariants = EditorGUILayout.Foldout(showColorVariants, "Color Variants (one turret, more elements)", true);
        if (showColorVariants) DrawColorVariants();

        if (!string.IsNullOrEmpty(lastReport))
            EditorGUILayout.HelpBox(lastReport, MessageType.Info);

        EditorGUILayout.EndScrollView();
    }

    private static string Describe(Transform part, string none) => part != null ? $"'{part.name}'" : none;

    // One model is shared by many elements, so the element is part of the default name: Turret_Model_Element.
    private string DefaultTurretName()
    {
        string name = "Turret_" + model.name.Trim('_', ' ', '.');
        return colorIndex > 0 ? $"{name}_{ColorOptions[colorIndex]}" : name;
    }

    private string SetUpTurret()
    {
        var report = new StringBuilder();
        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseTurretPath);
        if (basePrefab == null)
        {
            Debug.LogError($"Base turret prefab not found at {BaseTurretPath}.");
            return "Base turret prefab not found.";
        }

        // 1. Prefab variant of the base turret.
        bool created = !File.Exists(VariantPath);
        if (created)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            PrefabUtility.SaveAsPrefabAsset(instance, VariantPath);
            DestroyImmediate(instance);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(VariantPath);
        try
        {
            CapsuleCollider hitbox = root.GetComponent<CapsuleCollider>();
            float oldHitboxTop = hitbox != null ? hitbox.center.y + hitbox.height * 0.5f : 0f;

            GameObject modelInstance = ReplaceModel(root, report);
            RemoveColliders(modelInstance, report);
            ApplyElementColors(modelInstance, report);

            bool hasBounds = TryGetBounds(root.transform, modelInstance.GetComponentsInChildren<Renderer>(true), out Bounds bounds);
            if (!hasBounds) report.AppendLine("No renderers found on the model: hitbox, HP bar and muzzle were not fitted.");
            else if (groundModel)
            {
                modelInstance.transform.localPosition -= new Vector3(0f, bounds.min.y, 0f);
                bounds.center -= new Vector3(0f, bounds.min.y, 0f);
            }

            Transform head = FindPart(modelInstance.transform, headName, null);
            Transform barrel = head != null ? FindPart(head, barrelName, head) : null;
            Transform muzzle = PlaceMuzzle(root.transform, modelInstance.transform, head, barrel, hasBounds ? bounds : (Bounds?)null, report);
            SetUpAimRig(root, head, barrel, report);
            SetAbilitySpawn(root, muzzle);
            float muzzleHeight = root.transform.InverseTransformPoint(muzzle.position).y;
            if (muzzleHeight > MaxGoodMuzzleHeight)
                report.AppendLine($"Warning: the muzzle is {muzzleHeight:F2} m up; shots fly level, so small enemies will be shot over. Lower it (Muzzle Offset Y, Scale, or the model) to about 0.5–1 m.");

            if (hasBounds)
            {
                FitHitbox(hitbox, bounds, report);
                MoveHpCanvas(root.transform, bounds.max.y - oldHitboxTop);
            }

            PrefabUtility.SaveAsPrefabAsset(root, VariantPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        report.AppendLine($"{(created ? "Created" : "Updated")} {VariantPath}");

        GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath);
        RegisterNetworkPrefab(variant, report);
        AssignToAbilities(variant, report);

        AssetDatabase.SaveAssets();
        string result = report.ToString().TrimEnd();
        Debug.Log($"Turret set up from {model.name}:\n{result}", variant);
        return result;
    }

    #region Prefab contents

    private GameObject ReplaceModel(GameObject root, StringBuilder report)
    {
        Transform old = root.transform.Find(ModelChildName);
        if (old != null)
        {
            report.AppendLine($"Removed old model.");
            DestroyImmediate(old.gameObject);
        }

        GameObject modelInstance = PrefabUtility.IsPartOfPrefabAsset(model)
            ? (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform)
            : Instantiate(model, root.transform);
        modelInstance.name = ModelChildName;
        modelInstance.transform.localPosition = Vector3.zero;
        modelInstance.transform.localRotation = Quaternion.Euler(modelRotation);
        modelInstance.transform.localScale = Vector3.one * scale;
        return modelInstance;
    }

    /// <summary>Gives every renderer of a Grayscale-baked model the chosen element's gradient material.</summary>
    private void ApplyElementColors(GameObject modelInstance, StringBuilder report)
    {
        if (colorIndex <= 0) return;
        Element element = (Element)Enum.Parse(typeof(Element), ColorOptions[colorIndex]);
        Texture2D pattern = TurretElementMaterials.FindPattern(modelInstance);
        if (pattern == null)
        {
            report.AppendLine($"The model has no _Pattern texture (not baked in Grayscale mode): kept its own materials instead of {element} colors.");
            return;
        }
        Material material = TurretElementMaterials.GetElementMaterial(pattern, element, out string problem);
        if (material == null)
        {
            report.AppendLine($"{problem} Kept the model's own materials.");
            return;
        }
        foreach (Renderer renderer in modelInstance.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            renderer.sharedMaterials = materials;
        }
        report.AppendLine($"Colored with the {element} gradient: {material.name}.");
    }

    // The turret's own shots would hit colliders inside it (only the hitbox is ignored), so the model has none.
    private static void RemoveColliders(GameObject modelInstance, StringBuilder report)
    {
        Collider[] colliders = modelInstance.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders) DestroyImmediate(collider);
        if (colliders.Length > 0) report.AppendLine($"Removed {colliders.Length} collider(s) from the model.");
    }

    /// <summary>
    /// The shallowest transform under <paramref name="searchRoot"/> whose name contains <paramref name="name"/>
    /// (ignoring case), other than <paramref name="exclude"/>; null if there is none or the name is empty.
    /// </summary>
    private static Transform FindPart(Transform searchRoot, string name, Transform exclude)
    {
        if (searchRoot == null || string.IsNullOrWhiteSpace(name)) return null;
        var queue = new Queue<Transform>();
        queue.Enqueue(searchRoot);
        while (queue.Count > 0)
        {
            Transform current = queue.Dequeue();
            if (current != searchRoot && current != exclude && current.name.IndexOf(name.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                return current;
            foreach (Transform child in current) queue.Enqueue(child);
        }
        return null;
    }

    /// <summary>
    /// The model's muzzle if it has one, else a new one at the front-centre of the barrel (or head, or whole model),
    /// parented to the head so it turns with it. The offset is added either way.
    /// </summary>
    private Transform PlaceMuzzle(Transform root, Transform modelRoot, Transform head, Transform barrel, Bounds? modelBounds, StringBuilder report)
    {
        Transform muzzle = FindPart(modelRoot, muzzleName, null);
        if (muzzle != null)
        {
            if (head != null && !muzzle.IsChildOf(head))
                report.AppendLine($"Warning: muzzle '{muzzle.name}' is not under the head, so it won't turn with it.");
            if (muzzleOffset != Vector3.zero) muzzle.position += root.TransformVector(muzzleOffset);
            report.AppendLine($"Muzzle: '{muzzle.name}' from the model.");
            return muzzle;
        }

        Transform front = barrel != null ? barrel : head;
        Vector3 localPoint;
        if (front != null && TryGetBounds(root, front.GetComponentsInChildren<Renderer>(true), out Bounds partBounds))
            localPoint = new Vector3(partBounds.center.x, partBounds.center.y, partBounds.max.z);
        else if (modelBounds.HasValue)
            localPoint = new Vector3(modelBounds.Value.center.x, Mathf.Lerp(modelBounds.Value.min.y, modelBounds.Value.max.y, 0.6f), modelBounds.Value.max.z);
        else
            localPoint = new Vector3(0f, 1f, 0.5f);

        var created = new GameObject(MuzzleName);
        created.transform.SetParent(head != null ? head : modelRoot, false);
        created.transform.position = root.TransformPoint(localPoint + muzzleOffset);
        created.transform.rotation = root.rotation;
        report.AppendLine($"Muzzle placed at {localPoint + muzzleOffset:F2} (front of {(front != null ? $"'{front.name}'" : "the model")}).");
        return created.transform;
    }

    private void SetUpAimRig(GameObject root, Transform head, Transform barrel, StringBuilder report)
    {
        TurretAimRig rig = root.GetComponent<TurretAimRig>();
        if (rig == null) rig = root.AddComponent<TurretAimRig>();
        var serialized = new SerializedObject(rig);
        serialized.FindProperty("head").objectReferenceValue = head;
        serialized.FindProperty("barrel").objectReferenceValue = barrel;
        serialized.FindProperty("recoilDistance").floatValue = Mathf.Max(0f, recoilDistance);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        report.AppendLine(head != null ? $"Head: '{head.name}' turns to face each shot." : $"No part named '{headName}': the whole turret turns.");
        report.AppendLine(barrel != null ? $"Barrel: '{barrel.name}' recoils." : "No barrel under the head: no recoil.");
    }

    private static void SetAbilitySpawn(GameObject root, Transform muzzle)
    {
        var serialized = new SerializedObject(root.GetComponent<TurretAbilityHandler>());
        serialized.FindProperty("<abilitySpawn>k__BackingField").objectReferenceValue = muzzle.gameObject;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>The renderers' bounds in <paramref name="root"/>'s space; false if there are none.</summary>
    private static bool TryGetBounds(Transform root, IEnumerable<Renderer> renderers, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in renderers)
        {
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
            Bounds world = renderer.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = world.center + Vector3.Scale(world.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f,
                    (corner & 2) == 0 ? -1f : 1f,
                    (corner & 4) == 0 ? -1f : 1f));
                Vector3 local = root.InverseTransformPoint(point);
                if (!found)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    found = true;
                }
                else bounds.Encapsulate(local);
            }
        }
        return found;
    }

    private static void FitHitbox(CapsuleCollider hitbox, Bounds bounds, StringBuilder report)
    {
        if (hitbox == null)
        {
            report.AppendLine("The turret has no CapsuleCollider hitbox to fit.");
            return;
        }
        hitbox.direction = 1; // upright
        hitbox.center = bounds.center;
        hitbox.height = bounds.size.y;
        hitbox.radius = Mathf.Min(Mathf.Max(bounds.size.x, bounds.size.z) * 0.5f, bounds.size.y * 0.5f);
        report.AppendLine($"Hitbox fitted: center {bounds.center:F2}, height {hitbox.height:F2}, radius {hitbox.radius:F2}.");
    }

    private static void MoveHpCanvas(Transform root, float topChange)
    {
        Transform canvas = root.Find(HpCanvasName);
        if (canvas != null) canvas.localPosition += new Vector3(0f, topChange, 0f);
    }

    #endregion

    #region Color variants

    private void DrawColorVariants()
    {
        EditorGUILayout.HelpBox(
            "Makes Turret_<Element> prefab variants of a finished turret that differ only in one material's color (the " +
            "element colors in ColorChanger). Each prefab variant stores just that material swap, and each material is a " +
            "Material Variant that stores just its colors, so later changes to the source turret or its material carry " +
            "over to every color. Running it again updates them.", MessageType.None);
        variantSource = (GameObject)EditorGUILayout.ObjectField("Source Turret (prefab)", variantSource, typeof(GameObject), false);
        if (variantSource == null) return;

        Material[] materials = MaterialsOf(variantSource);
        if (materials.Length == 0)
        {
            EditorGUILayout.LabelField("The source turret has no materials.", EditorStyles.miniLabel);
            return;
        }
        int index = Mathf.Max(0, Array.IndexOf(materials, variantMaterial));
        index = EditorGUILayout.Popup("Material To Recolor", index, materials.Select(m => m.name).ToArray());
        variantMaterial = materials[index];
        variantGlow = EditorGUILayout.Slider(new GUIContent("Glow", "0: no glow. Otherwise the element color is also emitted at this strength."), variantGlow, 0f, 3f);

        EditorGUILayout.LabelField("Elements");
        Element[] elements = Enum.GetValues(typeof(Element)).Cast<Element>().Where(e => e != Element.None).ToArray();
        const int columns = 3;
        for (int i = 0; i < elements.Length; i += columns)
        {
            EditorGUILayout.BeginHorizontal();
            for (int j = i; j < Mathf.Min(i + columns, elements.Length); j++)
            {
                bool on = variantElements.Contains(elements[j]);
                if (EditorGUILayout.ToggleLeft(elements[j].ToString(), on, GUILayout.Width(110)) == on) continue;
                if (on) variantElements.Remove(elements[j]);
                else variantElements.Add(elements[j]);
            }
            EditorGUILayout.EndHorizontal();
        }
        variantAssignAbilities = EditorGUILayout.Toggle("Assign turret_P_/W_<Element>", variantAssignAbilities);

        using (new EditorGUI.DisabledScope(variantElements.Count == 0))
        {
            if (GUILayout.Button("Create / Update Color Variants", GUILayout.Height(24)))
                lastReport = CreateColorVariants();
        }
    }

    private static Material[] MaterialsOf(GameObject prefab) =>
        prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();

    private string CreateColorVariants()
    {
        var report = new StringBuilder();
        string sourcePath = AssetDatabase.GetAssetPath(variantSource);
        if (!PrefabUtility.IsPartOfPrefabAsset(variantSource) || variantSource.GetComponent<TurretAbilityHandler>() == null)
            return "Pick a turret prefab (with a TurretAbilityHandler) as the source.";

        // The slots to recolor, found by renderer path so they can be matched in the variants.
        var slots = new List<(string path, int index)>();
        foreach (Renderer renderer in variantSource.GetComponentsInChildren<Renderer>(true))
        {
            Material[] shared = renderer.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
                if (shared[i] == variantMaterial) slots.Add((AnimationUtility.CalculateTransformPath(renderer.transform, variantSource.transform), i));
        }

        // The source turret uses the variants' parent material too, so its own color is edited in that one material.
        Material parent = TurretElementMaterials.GetColorVariantParent(variantMaterial, variantSource.name);
        if (parent != variantMaterial)
        {
            GameObject sourceRoot = PrefabUtility.LoadPrefabContents(sourcePath);
            try
            {
                ApplySlots(sourceRoot, slots, parent);
                PrefabUtility.SaveAsPrefabAsset(sourceRoot, sourcePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(sourceRoot);
            }
            report.AppendLine($"{variantSource.name} now uses {parent.name} (edit it to change {variantSource.name}'s color).");
            variantMaterial = parent;
        }

        foreach (Element element in variantElements.OrderBy(e => e))
        {
            string path = $"{TurretsFolder}/Turret_{element}.prefab";
            if (path == sourcePath)
            {
                report.AppendLine($"Skipped {element}: that is the source turret itself.");
                continue;
            }
            Material material = TurretElementMaterials.GetColorVariantMaterial(variantMaterial, variantSource.name, element, variantGlow);

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && PrefabUtility.GetCorrespondingObjectFromSource(existing) != variantSource)
            {
                if (existing.GetComponent<TurretAbilityHandler>() == null)
                {
                    report.AppendLine($"Skipped {element}: {path} exists and is not a turret.");
                    continue;
                }
                // A separate turret of the same name: replaced by a variant (its abilities are re-pointed below).
                UnregisterNetworkPrefab(existing, report);
                AssetDatabase.DeleteAsset(path);
                report.AppendLine($"Replaced {path}: it was not a variant of {variantSource.name}.");
                existing = null;
            }

            if (existing == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(variantSource);
                ApplySlots(instance, slots, material);
                PrefabUtility.SaveAsPrefabAsset(instance, path);
                DestroyImmediate(instance);
                report.AppendLine($"Created {path} with {material.name}.");
            }
            else
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ApplySlots(root, slots, material);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                report.AppendLine($"Updated {path} with {material.name}.");
            }

            GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            RegisterNetworkPrefab(variant, report);
            if (variantAssignAbilities) AssignToAbilities(variant, element.ToString(), true, true, report);
        }

        AssetDatabase.SaveAssets();
        string result = report.ToString().TrimEnd();
        Debug.Log($"Color variants of {variantSource.name}:\n{result}", variantSource);
        return result;
    }

    private static void ApplySlots(GameObject root, List<(string path, int index)> slots, Material material)
    {
        foreach ((string path, int index) in slots)
        {
            Transform target = string.IsNullOrEmpty(path) ? root.transform : root.transform.Find(path);
            Renderer renderer = target != null ? target.GetComponent<Renderer>() : null;
            if (renderer == null) continue;
            Material[] shared = renderer.sharedMaterials;
            if (index >= shared.Length) continue;
            shared[index] = material;
            renderer.sharedMaterials = shared;
        }
    }

    #endregion

    private void AssignToAbilities(GameObject variant, StringBuilder report)
    {
        if (useForIndex <= 0) return;
        AssignToAbilities(variant, UseForOptions[useForIndex], assignProjectileTurret, assignWaveTurret, report);
    }

    private static void AssignToAbilities(GameObject variant, string key, bool projectile, bool wave, StringBuilder report)
    {
        var targets = new List<string>();
        if (projectile) targets.Add($"turret_P_{key}");
        if (wave) targets.Add($"turret_W_{key}");

        foreach (string abilityName in targets)
        {
            TurretAbility ability = FindTurretAbility(abilityName);
            if (ability == null)
            {
                report.AppendLine($"No turret ability named {abilityName}.");
                continue;
            }
            var serialized = new SerializedObject(ability);
            serialized.FindProperty("<TurretPrefab>k__BackingField").objectReferenceValue = variant;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ability);
            report.AppendLine($"{ability.name} now places {variant.name}.");
        }
    }

    /// <summary>The turret ability asset with exactly this name, wherever it is; null if there is none.</summary>
    private static TurretAbility FindTurretAbility(string abilityName)
    {
        foreach (string guid in AssetDatabase.FindAssets($"{abilityName} t:{nameof(TurretAbility)}"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == abilityName)
                return AssetDatabase.LoadAssetAtPath<TurretAbility>(path);
        }
        return null;
    }

    private static void RegisterNetworkPrefab(GameObject prefab, StringBuilder report)
    {
        if (prefab == null) return;
        foreach (string guid in AssetDatabase.FindAssets("t:NetworkPrefabsList"))
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(guid));
            if (list == null || list.Contains(prefab)) continue;
            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            report.AppendLine($"Registered in {list.name}.");
        }
    }

    private static void UnregisterNetworkPrefab(GameObject prefab, StringBuilder report)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:NetworkPrefabsList"))
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(guid));
            if (list == null) continue;
            foreach (NetworkPrefab entry in list.PrefabList.Where(p => p.Prefab == prefab).ToList())
            {
                list.Remove(entry);
                EditorUtility.SetDirty(list);
                report.AppendLine($"Removed the old {prefab.name} from {list.name}.");
            }
        }
    }
}
