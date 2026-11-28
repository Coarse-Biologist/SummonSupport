using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Elemental Visuals: creates a visual library with one profile per element (filled from the colors,
/// gradients and glow materials the game already uses) and adds the elemental components to creature prefabs.
/// Running it again never overwrites profiles you have edited; it only adds what is missing.
/// </summary>
public static class ElementalVisualsSetup
{
    private const string DefaultFolder = "Assets/Art/Elementals/Minion";
    private const string DefaultLibraryName = "MinionVisuals";
    // The prefab the alchemy bench crafts (AlchemyBench3D.minionPrefab). It replaces Minion3D's dog model with BaseElemental.
    private const string MinionPrefabPath = "Assets/Prefabs/LivingBeings/Minions/Minion3D Variant.prefab";
    // The glow materials SetupManager uses, in its order. Only used when no SetupManager is in an open scene.
    private static readonly string[] FallbackGlowMaterialNames =
        { "MT Ability Glow High", "MT Ability Glow MediumHigh", "MT Ability Glow Medium", "MT Ability Glow Low" };

    #region Menu items
    [MenuItem("Tools/Elemental Visuals/Create Minion Library")]
    public static void CreateMinionLibrary()
    {
        string folder = AskForFolder();
        if (folder == null) return;

        StringBuilder report = new();
        ElementalVisualLibrary library = CreateOrUpdateLibrary(folder, DefaultLibraryName, report);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(MinionPrefabPath) != null &&
            EditorUtility.DisplayDialog("Elemental Visuals",
                $"Library created.\n\nAlso set up {Path.GetFileName(MinionPrefabPath)} (the minion the alchemy bench crafts) to use it?",
                "Set up minion prefab", "Not now"))
        {
            SetUpPrefab(MinionPrefabPath, library, report);
        }

        AssetDatabase.SaveAssets();
        Selection.activeObject = library;
        EditorGUIUtility.PingObject(library);
        Finish(report);
    }

    [MenuItem("Tools/Elemental Visuals/Set Up Selected Creature Prefabs")]
    public static void SetUpSelectedPrefabs()
    {
        ElementalVisualLibrary library = FindLibrary();
        if (library == null)
        {
            EditorUtility.DisplayDialog("Elemental Visuals", "No ElementalVisualLibrary found. Run 'Create Minion Library' first, or select a library together with the prefabs.", "OK");
            return;
        }

        StringBuilder report = new();
        foreach (GameObject selected in Selection.gameObjects)
        {
            string path = AssetDatabase.GetAssetPath(selected);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab")) SetUpPrefab(path, library, report);
        }
        AssetDatabase.SaveAssets();
        Finish(report);
    }

    [MenuItem("Tools/Elemental Visuals/Set Up Selected Creature Prefabs", true)]
    private static bool CanSetUpSelectedPrefabs()
    {
        foreach (GameObject selected in Selection.gameObjects)
            if (AssetDatabase.GetAssetPath(selected).EndsWith(".prefab")) return true;
        return false;
    }
    #endregion

    #region Library and profiles
    private static ElementalVisualLibrary CreateOrUpdateLibrary(string folder, string libraryName, StringBuilder report)
    {
        EnsureFolder(folder);
        GradientLibraryAsset gradients = FindGradientLibrary(report);
        Material[] glowMaterials = FindGlowMaterials(report);

        List<ElementalVisualProfile> profiles = new();
        createdProfiles = 0;
        foreach (Element element in Enum.GetValues(typeof(Element)))
        {
            if (element == Element.None) continue;
            profiles.Add(CreateProfileIfMissing(folder, element, gradients, glowMaterials));
        }
        report.AppendLine($"Element profiles: {createdProfiles} created, {profiles.Count - createdProfiles} already existed (left unchanged).");

        string libraryPath = $"{folder}/{libraryName}.asset";
        ElementalVisualLibrary library = AssetDatabase.LoadAssetAtPath<ElementalVisualLibrary>(libraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<ElementalVisualLibrary>();
            AssetDatabase.CreateAsset(library, libraryPath);
            report.AppendLine($"Created {libraryPath}");
        }
        else report.AppendLine($"Updated {libraryPath}");

        // Keep any profiles already in the library and add the missing ones.
        SerializedObject so = new(library);
        SerializedProperty list = so.FindProperty("profiles");
        HashSet<UnityEngine.Object> present = new();
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue is UnityEngine.Object o && o != null) present.Add(o);
        foreach (ElementalVisualProfile profile in profiles)
        {
            if (present.Contains(profile)) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = profile;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
        return library;
    }

    private static int createdProfiles;

    private static ElementalVisualProfile CreateProfileIfMissing(string folder, Element element, GradientLibraryAsset gradients,
                                                                 Material[] glowMaterials)
    {
        string elementFolder = $"{folder}/{element}";
        EnsureFolder(elementFolder);
        string path = $"{elementFolder}/{element}_Profile.asset";

        ElementalVisualProfile profile = AssetDatabase.LoadAssetAtPath<ElementalVisualProfile>(path);
        if (profile != null) return profile; // never overwrite a profile that may have been tuned by hand

        profile = ScriptableObject.CreateInstance<ElementalVisualProfile>();
        AssetDatabase.CreateAsset(profile, path);

        SerializedObject so = new(profile);
        so.FindProperty(BackingField(nameof(ElementalVisualProfile.Element))).intValue = (int)element;
        if (ColorChanger.DefaultElementColors.TryGetValue(element, out Color color))
            so.FindProperty(BackingField(nameof(ElementalVisualProfile.PrimaryColor))).colorValue = color;

        Gradient gradient = gradients != null ? gradients.GetGradientByElement(element) : null;
        if (gradient != null)
        {
            so.FindProperty(BackingField(nameof(ElementalVisualProfile.ColorVariation))).gradientValue = gradient;
            so.FindProperty(BackingField(nameof(ElementalVisualProfile.UseColorVariation))).boolValue = true;
        }

        if (glowMaterials != null)
            so.FindProperty(BackingField(nameof(ElementalVisualProfile.TintMaterial))).objectReferenceValue =
                glowMaterials[ColorChanger.GetGlowGroup(element)];

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(profile);
        createdProfiles++;
        return profile;
    }
    #endregion

    #region Prefabs
    private static void SetUpPrefab(string path, ElementalVisualLibrary library, StringBuilder report)
    {
        using PrefabUtility.EditPrefabContentsScope scope = new(path);
        GameObject root = scope.prefabContentsRoot;

        if (root.GetComponent<LivingBeing>() == null)
        {
            report.AppendLine($"Skipped {path}: no LivingBeing on its root.");
            return;
        }

        // The model is whatever holds the Animator (for imported FBX models, the FBX instance).
        Animator animator = root.GetComponentInChildren<Animator>(true);
        if (animator == null || animator.gameObject == root)
        {
            report.AppendLine($"Skipped {path}: the model (with its Animator) must be a child of the root, so it can be swapped.");
            return;
        }

        GameObject modelObject = animator.gameObject;
        if (!modelObject.TryGetComponent(out ElementalModel model)) model = modelObject.AddComponent<ElementalModel>();
        model.AutoDetectTintSlots();
        model.CollectParts();

        if (!root.TryGetComponent(out ElementalAppearance appearance)) appearance = root.AddComponent<ElementalAppearance>();
        SerializedObject so = new(appearance);
        so.FindProperty("library").objectReferenceValue = library;
        so.FindProperty("baseModel").objectReferenceValue = model;
        so.ApplyModifiedPropertiesWithoutUndo();

        report.AppendLine($"Set up {path}: model '{modelObject.name}' with {model.TintSlots.Count} tint slot(s).");
        if (model.TintSlots.Count == 0)
            report.AppendLine("  No tint slots found. Name material slots ElementalIndicator / Elemental_0.. / ElementalBlend in Blender, then run Auto-Detect Tint Slots on the ElementalModel.");
    }
    #endregion

    #region Lookups
    private static GradientLibraryAsset FindGradientLibrary(StringBuilder report)
    {
        SetupManager setup = UnityEngine.Object.FindFirstObjectByType<SetupManager>(FindObjectsInactive.Include);
        if (setup != null && setup.colorGradientLibrary != null) return setup.colorGradientLibrary;

        string[] guids = AssetDatabase.FindAssets("t:GradientLibraryAsset");
        if (guids.Length > 0) return AssetDatabase.LoadAssetAtPath<GradientLibraryAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));

        report.AppendLine("No GradientLibraryAsset found; profiles were made without color gradients.");
        return null;
    }

    private static Material[] FindGlowMaterials(StringBuilder report)
    {
        SetupManager setup = UnityEngine.Object.FindFirstObjectByType<SetupManager>(FindObjectsInactive.Include);
        if (setup != null && setup.GlowMaterials != null && setup.GlowMaterials.Length == 4) return setup.GlowMaterials;

        Material[] found = new Material[FallbackGlowMaterialNames.Length];
        for (int i = 0; i < found.Length; i++)
        {
            foreach (string guid in AssetDatabase.FindAssets($"\"{FallbackGlowMaterialNames[i]}\" t:Material"))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(assetPath) != FallbackGlowMaterialNames[i]) continue;
                found[i] = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                break;
            }
            if (found[i] == null)
            {
                report.AppendLine("Couldn't find the glow materials; set each profile's Tint Material by hand (or open the level scene with the SetupManager and run this again).");
                return null;
            }
        }
        return found;
    }

    private static ElementalVisualLibrary FindLibrary()
    {
        foreach (UnityEngine.Object o in Selection.objects)
            if (o is ElementalVisualLibrary selected) return selected;

        ElementalVisualLibrary atDefault = AssetDatabase.LoadAssetAtPath<ElementalVisualLibrary>($"{DefaultFolder}/{DefaultLibraryName}.asset");
        if (atDefault != null) return atDefault;

        string[] guids = AssetDatabase.FindAssets("t:ElementalVisualLibrary");
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<ElementalVisualLibrary>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }
    #endregion

    #region Helpers
    private static string AskForFolder()
    {
        int choice = EditorUtility.DisplayDialogComplex("Elemental Visuals",
            $"Where should the library and the 15 element profiles go?\n\nDefault: {DefaultFolder}",
            "Use default", "Cancel", "Choose folder...");
        if (choice == 0) return DefaultFolder;
        if (choice == 1) return null;

        string absolute = EditorUtility.SaveFolderPanel("Folder for the elemental visual library", Application.dataPath, "Minion");
        if (string.IsNullOrEmpty(absolute)) return null;
        absolute = absolute.Replace('\\', '/');
        string dataPath = Application.dataPath.Replace('\\', '/');
        if (!absolute.StartsWith(dataPath))
        {
            EditorUtility.DisplayDialog("Elemental Visuals", "The folder has to be inside the project's Assets folder.", "OK");
            return null;
        }
        return "Assets" + absolute.Substring(dataPath.Length);
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        // The folder can exist on disk without Unity knowing it yet (e.g. made with "New Folder" in the
        // folder picker). CreateFolder would then make a renamed copy ("Folder 1"), so import it instead.
        if (Directory.Exists(folder))
        {
            AssetDatabase.ImportAsset(folder, ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.IsValidFolder(folder)) return;
        }

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(folder))) || !AssetDatabase.IsValidFolder(folder))
            throw new IOException($"Could not create the folder {folder}.");
    }

    private static string BackingField(string propertyName) => $"<{propertyName}>k__BackingField";

    private static void Finish(StringBuilder report)
    {
        Debug.Log("[Elemental Visuals]\n" + report);
        EditorUtility.DisplayDialog("Elemental Visuals", report.Length > 0 ? report.ToString() : "Nothing to do.", "OK");
    }
    #endregion
}
