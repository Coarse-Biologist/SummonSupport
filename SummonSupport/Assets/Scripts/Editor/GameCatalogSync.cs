using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Keeps the GameCatalog holding every Ability, StatusEffects and Formula_SO asset in the project, and gives each one an id.
///
/// Saves and network messages name abilities, status effects and Formulas by id (see GameCatalog), so every asset needs one and
/// the catalog must list it for a build to find it. Runs:
///  - after such assets are created, duplicated, imported or deleted;
///  - before entering Play mode and before a build;
///  - from the menu: SummonSupport > Refresh Game Catalog.
///
/// An asset keeps its id forever. A new asset, or a duplicate that copied another's id, gets the catalog's next id;
/// ids of deleted assets are never given out again.
/// </summary>
public class GameCatalogSync : AssetPostprocessor, IPreprocessBuildWithReport
{
    private const string IdProperty = "<Id>k__BackingField";
    private static bool syncQueued;

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) => Sync();

    [InitializeOnLoadMethod]
    private static void HookPlayMode()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Sync();
        };
    }

    [MenuItem("SummonSupport/Refresh Game Catalog")]
    private static void RefreshFromMenu()
    {
        int changed = Sync();
        Debug.Log($"Game catalog refreshed: {changed} changes.");
    }

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (syncQueued) return;
        bool relevant = deleted.Any(path => path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            || imported.Any(IsCatalogContent);
        if (!relevant) return;

        // Not during the import itself: changing assets there would import them again inside this callback.
        syncQueued = true;
        EditorApplication.delayCall += () =>
        {
            syncQueued = false;
            Sync();
        };
    }

    private static bool IsCatalogContent(string path)
    {
        if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) return false;
        Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
        return type != null && (typeof(Ability).IsAssignableFrom(type) || typeof(StatusEffects).IsAssignableFrom(type)
            || typeof(Formula_SO).IsAssignableFrom(type));
    }

    /// <summary>Returns how many ids and list entries changed.</summary>
    public static int Sync()
    {
        GameCatalog catalog = Resources.Load<GameCatalog>(GameCatalog.ResourceName);
        if (catalog == null)
        {
            Debug.LogWarning($"GameCatalogSync: there is no Resources/{GameCatalog.ResourceName} asset.");
            return 0;
        }

        SerializedObject serializedCatalog = new SerializedObject(catalog);
        int changes = SyncList<Ability>(serializedCatalog, "abilities", "nextAbilityId")
                    + SyncList<StatusEffects>(serializedCatalog, "statusEffects", "nextStatusEffectId")
                    + SyncList<Formula_SO>(serializedCatalog, "formulas", "nextFormulaId");
        if (changes == 0) return 0;

        serializedCatalog.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return changes;
    }

    private static int SyncList<T>(SerializedObject serializedCatalog, string listName, string nextIdName) where T : ScriptableObject
    {
        SerializedProperty list = serializedCatalog.FindProperty(listName);
        SerializedProperty nextId = serializedCatalog.FindProperty(nextIdName);

        HashSet<T> listed = new();
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue is T asset) listed.Add(asset);

        List<T> assets = AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<T>)
            .Where(asset => asset != null)
            .ToList();

        int changes = 0;
        int next = Mathf.Max(nextId.intValue, assets.Select(ReadId).DefaultIfEmpty(-1).Max() + 1);

        // Ids already in the catalog keep their owner; of two assets with one id, the one not yet listed is the copy.
        Dictionary<int, T> owners = new();
        foreach (T asset in assets.OrderBy(asset => listed.Contains(asset) ? 0 : 1))
        {
            int id = ReadId(asset);
            if (id >= 0 && !owners.ContainsKey(id))
            {
                owners[id] = asset;
                continue;
            }
            id = next++;
            WriteId(asset, id);
            owners[id] = asset;
            changes++;
        }

        List<T> ordered = owners.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToList();
        bool listChanged = list.arraySize != ordered.Count;
        for (int i = 0; !listChanged && i < ordered.Count; i++)
            listChanged = list.GetArrayElementAtIndex(i).objectReferenceValue != ordered[i];
        if (listChanged)
        {
            list.arraySize = ordered.Count;
            for (int i = 0; i < ordered.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = ordered[i];
            changes++;
        }
        if (nextId.intValue != next)
        {
            nextId.intValue = next;
            changes++;
        }
        return changes;
    }

    private static int ReadId(ScriptableObject asset) => new SerializedObject(asset).FindProperty(IdProperty).intValue;

    private static void WriteId(ScriptableObject asset, int id)
    {
        SerializedObject serialized = new SerializedObject(asset);
        serialized.FindProperty(IdProperty).intValue = id;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }
}
