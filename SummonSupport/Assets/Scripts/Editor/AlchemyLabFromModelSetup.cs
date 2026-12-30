using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes or updates the villages' lab prefab (AlchemyLab) from the lab modelled in Blender (AlchemyLab.blend, exported whole
/// as AlchemyLab.fbx). In the model:
///  - every object named as an AlchemyTool is that tool, standing in its place on the tables; it can be examined, and shows once the party has made it,
///    together with what is parented to it (the beakers standing by it),
///  - Tables is solid, and nothing walks on it,
///  - Floor lies just above the ground, so nothing trips over it,
///  - Bench is what the game's bench prefab looks like here: the prefab stands in its place, without its own model.
/// The model stays linked in the prefab, so tools moved in Blender move in the game with the next export. Run this again
/// after adding a tool.
///
/// Menu: SummonSupport > Alchemy > Set Up Lab From Model
/// </summary>
public static class AlchemyLabFromModelSetup
{
    private const string ModelPath = "Assets/Meshes/MapObjects/Alchemy/Tools/AlchemyLab.fbx";
    private const string BenchPath = "Assets/Prefabs/MapObjects/WorkBench/AlchemyBench3D.prefab";
    public const string LabPath = "Assets/Prefabs/MapObjects/WorkBench/AlchemyLab.prefab";
    private const float Scale = 0.7f; // of the bench's own model in its prefab
    private const float FloorHeight = 0.055f; // its highest planks above the ground; the others are 3.5 cm lower
    private const float ExamineReach = 2.2f; // from a tool, over the table, to a player standing at it
    private const int NotWalkable = 1; // Unity's built-in NavMesh area

    [MenuItem("SummonSupport/Alchemy/Set Up Lab From Model")]
    public static void SetUp()
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject benchAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BenchPath);
        if (modelAsset == null || benchAsset == null)
        {
            Debug.LogError($"Not found: {(modelAsset == null ? ModelPath : BenchPath)}");
            return;
        }

        // The NavMesh is built while playing, and can only take in a mesh it may read.
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
            modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        }

        GameObject lab = new("AlchemyLab", typeof(AlchemyLab));
        try
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, lab.transform);
            model.transform.localScale *= Scale;
            Transform Part(string name) => model.transform.Find(name) ?? throw new InvalidOperationException($"{ModelPath} has no object named {name}.");

            model.transform.position += Vector3.up * (FloorHeight - BoundsOf(Part("Floor")).max.y);
            Part("Tables").gameObject.AddComponent<MeshCollider>();
            NavMeshModifier modifier = Part("Tables").gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = NotWalkable;

            Bounds benchPlace = BoundsOf(Part("Bench"));
            GameObject bench = (GameObject)PrefabUtility.InstantiatePrefab(benchAsset, lab.transform);
            bench.transform.position = new Vector3(benchPlace.center.x, FloorHeight, benchPlace.center.z);
            foreach (Renderer own in bench.GetComponentsInChildren<Renderer>()) own.enabled = false;

            List<AlchemyTool> missing = ((AlchemyTool[])Enum.GetValues(typeof(AlchemyTool))).ToList();
            foreach (Transform part in model.transform)
            {
                if (part.name is "Floor" or "Tables" or "Bench") continue;
                if (!Enum.TryParse(part.name, out AlchemyTool tool))
                {
                    Debug.LogWarning($"{part.name} in {ModelPath} is no AlchemyTool; it always stands in the lab.");
                    continue;
                }
                missing.Remove(tool);
                part.gameObject.AddComponent<AlchemyToolProp>().Tool = tool;
                SphereCollider reach = part.gameObject.AddComponent<SphereCollider>();
                reach.isTrigger = true;
                reach.center = Vector3.zero;
                reach.radius = ExamineReach / part.lossyScale.x;
            }
            if (missing.Count > 0) Debug.LogWarning($"{ModelPath} has no object for {string.Join(", ", missing)}: made, they do not show in the lab.");

            PrefabUtility.SaveAsPrefabAsset(lab, LabPath);
            Debug.Log($"Alchemy lab set up: {LabPath}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(lab);
        }
    }

    private static Bounds BoundsOf(Transform part) => part.GetComponent<Renderer>().bounds;
}
