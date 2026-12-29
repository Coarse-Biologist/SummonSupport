using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Turns an imported creature model (an FBX that already holds its animations) into a playable creature of a kind:
/// an enemy (a variant of the base Enemy prefab), a village guard (a variant of the base Guard prefab, see GuardStats) or
/// a villager (a variant of the base Villager prefab, see VillagerStats; its animator needs Idle and Run, and Walk for strolling, plus a
/// Death state added by hand as GuardAnimator has) or a boss (a variant of the base Boss prefab, see BossStats, given
/// the Boss asset that says what it does in each stage of its fight) or a hatchling (a variant of the base HatchlingBase
/// prefab, see HatchlingStats, which keeps the new model instead of taking its element's look; assign it as the
/// Hatchling of a brood status effect, e.g. PlantBrood):
///  - a prefab variant of the kind's base prefab whose model is replaced by the new one,
///  - an Animator on the model with the model's Avatar (the FBX importer is set to Generic / create avatar if needed),
///  - an Animator Controller laid out like the other creature controllers (Idle, Run, Melee, Projectile,
///    SpecialAbility, the three action states falling back to Idle), filled with the FBX's clips,
///  - the hitbox (the root BoxCollider) fitted to the model's renderers (the HP bar sits on top of it: CreatureHealthBar),
///  - the ability spawn point placed at the front of the model, plus a hand-tuned offset and rotation,
///  - ragdoll bodies: a small collider for each piece of the model on the bone that moves it, optionally joined,
///  - the variant registered in the network prefab lists (the project has one: DefaultNetworkPrefabs).
///
/// Running it again on the same model updates the existing variant and controller in place, so their GUIDs,
/// their spawner references and any stats or abilities set on the variant by hand are kept.
///
/// Menu: SummonSupport > Creatures > Set Up Creature From Mesh
/// </summary>
public class CreatureFromMeshSetup : EditorWindow
{
    /// <summary>What the new creature is: which base prefab it is a variant of, and where it is saved.</summary>
    private enum CreatureKind
    {
        Enemy,
        Guard,
        Villager,
        Boss,
        Hatchling,
    }

    private static string BasePrefabPath(CreatureKind kind) => kind switch
    {
        CreatureKind.Guard => "Assets/Prefabs/LivingBeings/Guards/Guard.prefab",
        CreatureKind.Villager => "Assets/Prefabs/LivingBeings/Villagers/Villager.prefab",
        CreatureKind.Boss => "Assets/Prefabs/LivingBeings/Bosses/Boss.prefab",
        CreatureKind.Hatchling => "Assets/Prefabs/LivingBeings/Hatchlings/HatchlingBase.prefab",
        _ => "Assets/Prefabs/LivingBeings/Enemies/Enemy.prefab",
    };

    private static string PrefabFolder(CreatureKind kind) => kind switch
    {
        CreatureKind.Guard => "Assets/Prefabs/LivingBeings/Guards",
        CreatureKind.Villager => "Assets/Prefabs/LivingBeings/Villagers",
        CreatureKind.Boss => "Assets/Prefabs/LivingBeings/Bosses",
        CreatureKind.Hatchling => "Assets/Prefabs/LivingBeings/Hatchlings",
        _ => "Assets/Prefabs/LivingBeings/Enemies",
    };

    private const string AnimatorsFolder = "Assets/Animation/Animators";
    private const string PreviewClipPrefix = "__preview__";
    private const float TransitionDuration = 0.25f;

    // The states the creature scripts play by name (AIChaseState, AIPeacefulState, AIObedienceState, ChargeAbilityMono).
    private static readonly StateSpec[] States =
    {
        new StateSpec("Idle", "idle", loops: true, returnsToIdle: false, "run"),
        new StateSpec("Run", "run", loops: true, returnsToIdle: false, "idle"),
        new StateSpec("Melee", "melee", loops: false, returnsToIdle: true, "projectile", "buff", "idle"),
        new StateSpec("Projectile", "projectile", loops: false, returnsToIdle: true, "melee", "buff", "idle"),
        new StateSpec("SpecialAbility", "buff", loops: false, returnsToIdle: true, "melee", "projectile", "idle"),
        // More swings, picked at random with Melee (AnimationControllerScript.ChangeToMelee); without their own clips they play the melee.
        new StateSpec("Melee2", "melee2", loops: false, returnsToIdle: true, "melee", "idle"),
        new StateSpec("Melee3", "melee3", loops: false, returnsToIdle: true, "melee", "idle"),
        // Strolling (villagers, patrolling guards: AIPeacefulState); without a walk clip it plays the run.
        new StateSpec("Walk", "walk", loops: true, returnsToIdle: false, "run", "idle"),
    };

    [SerializeField] private CreatureKind kind = CreatureKind.Enemy;
    [SerializeField] private Boss_SO bossDefinition; // a boss's: what it does in each stage
    [SerializeField] private GameObject model;
    [SerializeField] private string creatureName = "";
    [SerializeField] private float scale = 1f;
    [SerializeField] private Vector3 modelRotation;
    [SerializeField] private bool groundModel = true;
    [SerializeField] private bool spawnAtModelFront = true;
    [SerializeField] private Vector3 abilitySpawnOffset;
    [SerializeField] private Vector3 abilitySpawnRotation;
    [SerializeField] private bool buildRagdoll = true;
    [SerializeField] private bool jointRagdoll = false; // pieces crumble apart, like the base enemy's ragdoll

    private Vector2 scroll;
    private string lastReport = "";

    private readonly struct StateSpec
    {
        public readonly string State;
        public readonly string ClipKey;
        public readonly bool Loops;
        public readonly bool ReturnsToIdle;
        public readonly string[] Substitutes;

        public StateSpec(string state, string clipKey, bool loops, bool returnsToIdle, params string[] substitutes)
        {
            State = state;
            ClipKey = clipKey;
            Loops = loops;
            ReturnsToIdle = returnsToIdle;
            Substitutes = substitutes;
        }
    }

    [MenuItem("SummonSupport/Creatures/Set Up Creature From Mesh")]
    private static void Open()
    {
        GetWindow<CreatureFromMeshSetup>("Creature From Mesh");
    }

    private string ModelPath => model != null ? AssetDatabase.GetAssetPath(model) : "";
    private string VariantPath => $"{PrefabFolder(kind)}/{creatureName}.prefab";
    private string ControllerPath => $"{AnimatorsFolder}/{creatureName}_Animator.controller";

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("Model", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        kind = (CreatureKind)EditorGUILayout.EnumPopup(new GUIContent("Kind", "Enemy: a variant of the base Enemy prefab. Guard: a variant of the base Guard prefab. Villager: a variant of the base Villager prefab. Boss: a variant of the base Boss prefab; add it to the WorldGenerator's Boss Prefabs to put it in the villages' arenas."), kind);
        if (kind == CreatureKind.Boss)
            bossDefinition = (Boss_SO)EditorGUILayout.ObjectField(new GUIContent("Boss Asset", "What the boss is and does in each stage of its fight (Create > SummonSupport > Boss). Its numbers are in the balance settings (Bosses)."), bossDefinition, typeof(Boss_SO), false);
        GameObject picked = (GameObject)EditorGUILayout.ObjectField("FBX", model, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck())
        {
            if (picked != null && !(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(picked)) is ModelImporter))
                Debug.LogWarning($"{picked.name} is not an imported model (FBX). Pick the model asset itself.");
            else
            {
                model = picked;
                if (model != null) creatureName = DefaultCreatureName(kind, model.name);
            }
        }
        creatureName = EditorGUILayout.TextField("Name", creatureName);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Model Transform (tune by hand)", EditorStyles.boldLabel);
        scale = EditorGUILayout.FloatField(new GUIContent("Scale", "Multiplies the scale the FBX already has (its unit conversion). 1 keeps the size the model was exported at."), scale);
        modelRotation = EditorGUILayout.Vector3Field(new GUIContent("Rotation (facing)", "Added on top of the rotation the FBX already has (its axis conversion). Leave at 0 when the model faces +Z on import."), modelRotation);
        groundModel = EditorGUILayout.Toggle(new GUIContent("Stand On Ground", "Lift or lower the model so its lowest point is at the creature's origin (where the NavMeshAgent stands)."), groundModel);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Ability Spawn (tune by hand)", EditorStyles.boldLabel);
        spawnAtModelFront = EditorGUILayout.Toggle(new GUIContent("Start At Model Front", "Place the spawn point at the front-centre of the model's bounds, then add the offset. Off: the offset is from the creature's origin."), spawnAtModelFront);
        abilitySpawnOffset = EditorGUILayout.Vector3Field("Offset", abilitySpawnOffset);
        abilitySpawnRotation = EditorGUILayout.Vector3Field("Rotation", abilitySpawnRotation);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Ragdoll", EditorStyles.boldLabel);
        buildRagdoll = EditorGUILayout.Toggle(new GUIContent("Piece Colliders", "Give every bone that moves a piece of the model a Rigidbody, and every piece a small BoxCollider on that bone. They stay off until the creature dies (see Ragdoll)."), buildRagdoll);
        using (new EditorGUI.DisabledScope(!buildRagdoll))
            jointRagdoll = EditorGUILayout.Toggle(new GUIContent("Join Pieces", "Hold each piece to the piece of its parent bone with a CharacterJoint, so the body goes limp instead of falling apart."), jointRagdoll);

        EditorGUILayout.Space();
        if (model != null)
        {
            EditorGUILayout.LabelField("Clips", EditorStyles.boldLabel);
            foreach (string line in DescribeClipMapping(MatchClips(LoadClips(ModelPath))))
                EditorGUILayout.LabelField(line, EditorStyles.miniLabel);

            EditorGUILayout.Space();
            bool exists = File.Exists(VariantPath);
            EditorGUILayout.HelpBox(
                $"Prefab: {VariantPath}{(exists ? " (exists, will be updated)" : "")}\nController: {ControllerPath}{(File.Exists(ControllerPath) ? " (exists, will be rebuilt)" : "")}",
                MessageType.None);

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(creatureName) || scale <= 0f || kind == CreatureKind.Boss && bossDefinition == null))
            {
                if (GUILayout.Button(exists ? $"Update {kind}" : $"Create {kind}", GUILayout.Height(28)))
                    lastReport = SetUpCreature();
            }
        }

        if (!string.IsNullOrEmpty(lastReport))
            EditorGUILayout.HelpBox(lastReport, MessageType.Info);

        EditorGUILayout.EndScrollView();
    }

    // A boss's Boss asset: what it is and does in each stage of its fight.
    private void SetBossDefinition(GameObject root, StringBuilder report)
    {
        BossStats boss = root.GetComponent<BossStats>();
        if (boss == null)
        {
            report.AppendLine("The base Boss prefab has no BossStats: no Boss asset set.");
            return;
        }
        SerializedObject serialized = new(boss);
        serialized.FindProperty("definition").objectReferenceValue = bossDefinition;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        report.AppendLine($"Boss asset: {bossDefinition.name}");
    }

    private static string DefaultCreatureName(CreatureKind kind, string modelName)
    {
        return $"{kind}_" + modelName.Trim('_', ' ', '.');
    }

    private string SetUpCreature()
    {
        var report = new StringBuilder();
        string modelPath = ModelPath;

        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath(kind));
        if (basePrefab == null)
        {
            Debug.LogError($"Base {kind} prefab not found at {BasePrefabPath(kind)}.");
            return $"Base {kind} prefab not found.";
        }

        // 1. Importer: a Generic rig with its own Avatar, and looping Idle/Run clips.
        EnsureGenericAvatarImport(modelPath, report);
        Dictionary<string, ClipChoice> clips = MatchClips(LoadClips(modelPath));
        if (clips.Values.All(c => c.Clip == null))
        {
            Debug.LogError($"{model.name} has no animation clips; a creature needs at least one.");
            return "The model has no animation clips.";
        }
        if (EnsureLoopingClips(modelPath, clips, report))
            clips = MatchClips(LoadClips(modelPath)); // the reimport replaced the clip objects
        foreach (string line in DescribeClipMapping(clips))
            report.AppendLine(line);

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();

        // 2. Animator Controller.
        AnimatorController controller = BuildController(ControllerPath, clips);
        report.AppendLine($"Controller: {ControllerPath}");

        // 3. Prefab variant of the kind's base prefab.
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
            BoxCollider hitbox = root.GetComponent<BoxCollider>();
            Animator oldAnimator = root.GetComponentInChildren<Animator>(true);
            AnimatorCullingMode cullingMode = oldAnimator != null ? oldAnimator.cullingMode : AnimatorCullingMode.CullUpdateTransforms;

            GameObject modelInstance = ReplaceModel(root, report);
            if (kind == CreatureKind.Hatchling) KeepOwnLook(root, report);
            Animator animator = SetUpAnimator(modelInstance, controller, avatar, cullingMode, report);

            if (!TryGetModelBounds(root.transform, modelInstance, out Bounds bounds))
                report.AppendLine("No renderers found on the model: hitbox and spawn point were not fitted.");
            else
            {
                if (bounds.min.x > 0f || bounds.max.x < 0f || bounds.min.z > 0f || bounds.max.z < 0f)
                {
                    // Exported away from its scene's origin: the creature would stand and be hit somewhere else than it is seen.
                    Vector3 aside = new(bounds.center.x, 0f, bounds.center.z);
                    modelInstance.transform.localPosition -= aside;
                    bounds.center -= aside;
                    report.AppendLine($"The model was exported {aside.magnitude:F1} away from its origin; moved over it.");
                }
                if (groundModel)
                {
                    modelInstance.transform.localPosition -= new Vector3(0f, bounds.min.y, 0f);
                    bounds.center -= new Vector3(0f, bounds.min.y, 0f);
                }
                FitHitbox(hitbox, bounds, report);
                PlaceAbilitySpawn(root, bounds, report);
            }

            SetUpRagdoll(root, animator, hitbox, modelInstance, report);
            if (kind == CreatureKind.Boss) SetBossDefinition(root, report);

            PrefabUtility.SaveAsPrefabAsset(root, VariantPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        report.AppendLine($"{(created ? "Created" : "Updated")} {VariantPath}");

        // 4. Network registration, so clients can spawn it.
        RegisterNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath), report);

        AssetDatabase.SaveAssets();
        string result = report.ToString().TrimEnd();
        Debug.Log($"{kind} set up from {model.name}:\n{result}", AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath));
        return result;
    }

    #region Import settings

    private static void EnsureGenericAvatarImport(string modelPath, StringBuilder report)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        bool changed = false;
        if (importer.animationType == ModelImporterAnimationType.None || importer.animationType == ModelImporterAnimationType.Legacy)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            changed = true;
        }
        if (importer.avatarSetup == ModelImporterAvatarSetup.NoAvatar)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        if (!changed) return;

        importer.SaveAndReimport();
        report.AppendLine("Model import set to a Generic rig that creates its own Avatar.");
    }

    /// <summary>Idle and Run are played once and left running, so their clips must loop. Returns whether the model was reimported.</summary>
    private static bool EnsureLoopingClips(string modelPath, Dictionary<string, ClipChoice> clips, StringBuilder report)
    {
        var loopingClipNames = new HashSet<string>(States.Where(s => s.Loops && clips[s.State].Clip != null).Select(s => clips[s.State].Clip.name));
        if (loopingClipNames.Count == 0) return false;

        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        ModelImporterClipAnimation[] importClips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
        bool changed = false;
        foreach (ModelImporterClipAnimation importClip in importClips)
        {
            if (!loopingClipNames.Contains(importClip.name) || importClip.loopTime) continue;
            importClip.loopTime = true;
            changed = true;
            report.AppendLine($"Clip '{importClip.name}' set to loop.");
        }
        if (!changed) return false;

        importer.clipAnimations = importClips;
        importer.SaveAndReimport();
        return true;
    }

    #endregion

    #region Clips

    private readonly struct ClipChoice
    {
        public readonly AnimationClip Clip;
        public readonly string SubstitutedFor; // the clip key that was missing, or null when the clip is the state's own

        public ClipChoice(AnimationClip clip, string substitutedFor)
        {
            Clip = clip;
            SubstitutedFor = substitutedFor;
        }
    }

    private static List<AnimationClip> LoadClips(string modelPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith(PreviewClipPrefix))
            .ToList();
    }

    /// <summary>
    /// Finds the clip for a key such as "run": a clip named exactly that (any case) wins over one with a
    /// prefix like "Armature|Run", since the unprefixed clips are the ones set up in the import settings.
    /// </summary>
    private static AnimationClip FindClip(List<AnimationClip> clips, string key)
    {
        AnimationClip exact = clips.FirstOrDefault(c => string.Equals(c.name, key, System.StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;
        return clips.FirstOrDefault(c => string.Equals(StripPrefix(c.name), key, System.StringComparison.OrdinalIgnoreCase));
    }

    private static string StripPrefix(string clipName)
    {
        int separator = clipName.LastIndexOf('|');
        return separator >= 0 ? clipName.Substring(separator + 1).Trim() : clipName.Trim();
    }

    private static Dictionary<string, ClipChoice> MatchClips(List<AnimationClip> clips)
    {
        var result = new Dictionary<string, ClipChoice>();
        foreach (StateSpec spec in States)
        {
            AnimationClip own = FindClip(clips, spec.ClipKey);
            if (own != null)
            {
                result[spec.State] = new ClipChoice(own, null);
                continue;
            }

            AnimationClip substitute = spec.Substitutes.Select(key => FindClip(clips, key)).FirstOrDefault(c => c != null)
                                       ?? clips.FirstOrDefault();
            result[spec.State] = new ClipChoice(substitute, spec.ClipKey);
        }
        return result;
    }

    private static IEnumerable<string> DescribeClipMapping(Dictionary<string, ClipChoice> clips)
    {
        foreach (StateSpec spec in States)
        {
            ClipChoice choice = clips[spec.State];
            if (choice.Clip == null) yield return $"{spec.State}: no clip";
            else if (choice.SubstitutedFor == null) yield return $"{spec.State}: {choice.Clip.name}";
            else yield return $"{spec.State}: {choice.Clip.name} (no '{choice.SubstitutedFor}' clip, substituted)";
        }
    }

    #endregion

    #region Animator

    /// <summary>
    /// The creature controllers (Crabito, Spider, StarSquid, Wormzard) have one layer, no parameters, Idle as the
    /// default state, and an exit-time transition back to Idle from each action state. The scripts switch states
    /// with Animator.CrossFade by name, so nothing else is needed.
    /// A controller that already exists at the path is rebuilt in place to keep its GUID.
    /// </summary>
    private static AnimatorController BuildController(string path, Dictionary<string, ClipChoice> clips)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        while (controller.layers.Length > 1) controller.RemoveLayer(controller.layers.Length - 1);
        foreach (AnimatorControllerParameter parameter in controller.parameters) controller.RemoveParameter(parameter);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState child in machine.states) machine.RemoveState(child.state);
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
        foreach (AnimatorTransition transition in machine.entryTransitions) machine.RemoveEntryTransition(transition);

        var created = new Dictionary<string, AnimatorState>();
        for (int i = 0; i < States.Length; i++)
        {
            StateSpec spec = States[i];
            Vector3 position = spec.ReturnsToIdle ? new Vector3(200f, 240f + 60f * (i - 2), 0f) : new Vector3(480f, 140f + 100f * i, 0f);
            AnimatorState state = machine.AddState(spec.State, position);
            state.motion = clips[spec.State].Clip;
            state.writeDefaultValues = true;
            created[spec.State] = state;
        }

        AnimatorState idle = created[States[0].State];
        machine.defaultState = idle;

        foreach (StateSpec spec in States.Where(s => s.ReturnsToIdle))
        {
            AnimatorStateTransition toIdle = created[spec.State].AddTransition(idle);
            float length = clips[spec.State].Clip != null ? clips[spec.State].Clip.length : 0f;
            toIdle.hasExitTime = true;
            toIdle.hasFixedDuration = true;
            toIdle.duration = TransitionDuration;
            // Start blending into Idle so the blend ends with the clip, as the editor sets it for a new transition.
            toIdle.exitTime = length > TransitionDuration ? 1f - TransitionDuration / length : 0.75f;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private Animator SetUpAnimator(GameObject modelInstance, AnimatorController controller, Avatar avatar, AnimatorCullingMode cullingMode, StringBuilder report)
    {
        Animator animator = modelInstance.GetComponent<Animator>();
        if (animator == null) animator = modelInstance.AddComponent<Animator>();

        if (avatar == null)
        {
            avatar = AvatarBuilder.BuildGenericAvatar(modelInstance, "");
            avatar.name = $"{creatureName}_Avatar";
            string avatarPath = $"{AnimatorsFolder}/{avatar.name}.asset";
            AssetDatabase.CreateAsset(avatar, avatarPath);
            report.AppendLine($"The model has no Avatar; built one at {avatarPath}.");
        }

        animator.runtimeAnimatorController = controller;
        animator.avatar = avatar;
        animator.applyRootMotion = false; // the NavMeshAgent moves the creature
        animator.cullingMode = cullingMode;
        return animator;
    }

    #endregion

    #region Prefab contents

    /// <summary>
    /// Removes the current model (the child holding the Animator: the base prefab's model, or the one an earlier
    /// run of this tool added) and adds the new model as a nested model prefab.
    /// </summary>
    // The base hatchling takes its element's look (ElementalAppearance), which would swap a hatchling's own model for
    // the element's models; a hatchling made from its own model keeps that model.
    private static void KeepOwnLook(GameObject root, StringBuilder report)
    {
        if (!root.TryGetComponent(out ElementalAppearance appearance)) return;
        DestroyImmediate(appearance);
        report.AppendLine("Removed the elemental look (ElementalAppearance): the hatchling keeps its own model.");
    }

    private GameObject ReplaceModel(GameObject root, StringBuilder report)
    {
        var oldModels = new List<GameObject>();
        foreach (Transform child in root.transform)
            if (child.GetComponentInChildren<Animator>(true) != null)
                oldModels.Add(child.gameObject);
        foreach (GameObject old in oldModels)
        {
            report.AppendLine($"Removed old model '{old.name}'.");
            DestroyImmediate(old);
        }

        var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        modelInstance.transform.localPosition = Vector3.zero;
        // On top of the model's own root transform, which holds the exporter's axis and unit conversion.
        modelInstance.transform.localRotation = Quaternion.Euler(modelRotation) * model.transform.localRotation;
        modelInstance.transform.localScale = model.transform.localScale * scale;
        return modelInstance;
    }

    /// <summary>The model's renderer bounds in the creature root's local space.</summary>
    private static bool TryGetModelBounds(Transform root, GameObject modelInstance, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in modelInstance.GetComponentsInChildren<Renderer>(true))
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

    private static void FitHitbox(BoxCollider hitbox, Bounds bounds, StringBuilder report)
    {
        if (hitbox == null)
        {
            report.AppendLine("The creature has no BoxCollider hitbox to fit.");
            return;
        }
        hitbox.center = bounds.center;
        hitbox.size = bounds.size;
        report.AppendLine($"Hitbox fitted: center {bounds.center:F2}, size {bounds.size:F2}.");
    }

    private void PlaceAbilitySpawn(GameObject root, Bounds bounds, StringBuilder report)
    {
        AbilityHandler handler = root.GetComponent<AbilityHandler>();
        if (handler == null || handler.abilitySpawn == null || handler.abilitySpawn == root)
        {
            report.AppendLine("The creature has no ability spawn child to place.");
            return;
        }
        Transform spawn = handler.abilitySpawn.transform;
        Vector3 start = spawnAtModelFront ? new Vector3(bounds.center.x, bounds.center.y, bounds.max.z) : Vector3.zero;
        // The spawn point is a direct child of the root, so root-local bounds are its parent space.
        spawn.localPosition = start + abilitySpawnOffset;
        spawn.localRotation = Quaternion.Euler(abilitySpawnRotation);
        report.AppendLine($"Ability spawn '{spawn.name}' at {spawn.localPosition:F2}.");
    }

    /// <summary>Points the Ragdoll (added if the prefab has none) at the new model's animator and, if asked, at ragdoll bodies built for its pieces.</summary>
    private void SetUpRagdoll(GameObject root, Animator animator, BoxCollider hitbox, GameObject modelInstance, StringBuilder report)
    {
        // Villagers and guards fall as ragdolls too, as enemies and minions do: their base prefabs have no Ragdoll yet.
        Ragdoll ragdoll = root.GetComponent<Ragdoll>();
        if (ragdoll == null)
        {
            if (!buildRagdoll) return;
            ragdoll = root.AddComponent<Ragdoll>();
            report.AppendLine("Added a Ragdoll.");
        }
        ragdoll.animator = animator;
        ragdoll.rigidbodies.Clear();
        ragdoll.colliders.Clear();
        if (ragdoll.mainCollider == null) ragdoll.mainCollider = hitbox;
        if (buildRagdoll) BuildPieceRagdoll(modelInstance, ragdoll, jointRagdoll, report);
        EditorUtility.SetDirty(ragdoll);
    }

    #endregion

    #region Ragdoll pieces

    private const float MinColliderThickness = 0.02f; // metres, so flat pieces still collide
    private const float MinBoneShareOfPiece = 0.1f;

    /// <summary>A piece's vertices that one bone carries more than any other, in world space.</summary>
    private sealed class PieceGroup
    {
        public Transform Bone;
        public readonly List<Vector3> Points = new();
    }

    /// <summary>
    /// Builds ragdoll bodies the way the base Enemy's are set up: on the bones, a Rigidbody that is kinematic and
    /// without gravity, and a BoxCollider that is off, so they follow the animation until Ragdoll.CauseDestruction
    /// turns them on. One Rigidbody per bone that moves a piece; one collider per piece on the bone that moves it,
    /// fitted to the piece's vertices in the saved pose. A piece bent by several bones gets a collider on each of
    /// them, around the vertices that bone moves most.
    /// </summary>
    private static void BuildPieceRagdoll(GameObject modelInstance, Ragdoll ragdoll, bool addJoints, StringBuilder report)
    {
        var groups = new List<PieceGroup>();
        foreach (Renderer renderer in modelInstance.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is SkinnedMeshRenderer skinned) groups.AddRange(SkinnedPieceGroups(skinned));
            else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
            {
                var group = new PieceGroup { Bone = renderer.transform };
                group.Points.AddRange(filter.sharedMesh.vertices.Select(renderer.transform.TransformPoint));
                groups.Add(group);
            }
        }

        var bodies = new Dictionary<Transform, Rigidbody>();
        var bodyVolume = new Dictionary<Rigidbody, float>();
        foreach (PieceGroup group in groups)
        {
            if (!bodies.TryGetValue(group.Bone, out Rigidbody body))
            {
                body = group.Bone.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                bodies[group.Bone] = body;
                bodyVolume[body] = 0f;
                ragdoll.rigidbodies.Add(body);
            }

            BoxCollider collider = group.Bone.gameObject.AddComponent<BoxCollider>();
            FitToPoints(collider, group.Bone, group.Points);
            collider.enabled = false;
            ragdoll.colliders.Add(collider);
            Vector3 metres = Vector3.Scale(collider.size, group.Bone.lossyScale);
            bodyVolume[body] += Mathf.Abs(metres.x * metres.y * metres.z);
        }

        int joints = addJoints ? JoinBodies(bodies, bodyVolume, modelInstance.transform) : 0;
        report.AppendLine($"Ragdoll: {ragdoll.colliders.Count} piece colliders on {bodies.Count} bones{(addJoints ? $", {joints} joints" : "")}.");
    }

    /// <summary>
    /// Joins each body to the body of its nearest ancestor bone. Bodies with none (many models keep their bones
    /// side by side under one armature) join the main body: the one highest in the hierarchy, then the biggest.
    /// </summary>
    private static int JoinBodies(Dictionary<Transform, Rigidbody> bodies, Dictionary<Rigidbody, float> bodyVolume, Transform modelRoot)
    {
        if (bodies.Count < 2) return 0;
        Rigidbody main = bodies
            .OrderBy(pair => Depth(pair.Key, modelRoot))
            .ThenByDescending(pair => bodyVolume[pair.Value])
            .First().Value;

        int joints = 0;
        foreach (var pair in bodies)
        {
            if (pair.Value == main) continue;
            Rigidbody connected = NearestAncestorBody(pair.Key, modelRoot, bodies);
            if (connected == null) connected = main;
            var joint = pair.Key.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = connected;
            joint.enableProjection = true; // keeps a piece from drifting off its joint when hit hard
            joints++;
        }
        return joints;
    }

    private static int Depth(Transform bone, Transform modelRoot)
    {
        int depth = 0;
        for (Transform t = bone; t != null && t != modelRoot; t = t.parent) depth++;
        return depth;
    }

    /// <summary>
    /// Splits a skinned piece by the bone that carries each vertex most. A bone carrying only a small part of
    /// the piece (under <see cref="MinBoneShareOfPiece"/> of its vertices or of its length) doesn't get a collider
    /// of its own; those vertices count for the bone carrying most of the piece.
    /// </summary>
    private static IEnumerable<PieceGroup> SkinnedPieceGroups(SkinnedMeshRenderer renderer)
    {
        Mesh mesh = renderer.sharedMesh;
        if (mesh == null) yield break;
        Vector3[] vertices = mesh.vertices;
        Transform[] bones = renderer.bones;
        BoneWeight[] weights = mesh.boneWeights;

        // Not bound to bones: it moves with its root bone (or its own transform).
        if (bones.Length == 0 || weights.Length != vertices.Length)
        {
            var whole = new PieceGroup { Bone = renderer.rootBone != null ? renderer.rootBone : renderer.transform };
            whole.Points.AddRange(vertices.Select(renderer.transform.TransformPoint));
            yield return whole;
            yield break;
        }

        // Skin each vertex like the GPU does, so the colliders fit the pose the prefab is saved in.
        Matrix4x4[] bindPoses = mesh.bindposes;
        var skin = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            skin[i] = bones[i] != null ? bones[i].localToWorldMatrix * bindPoses[i] : Matrix4x4.zero;

        var byBone = new Dictionary<Transform, PieceGroup>();
        for (int v = 0; v < vertices.Length; v++)
        {
            BoneWeight w = weights[v];
            Transform bone = bones[w.boneIndex0]; // Unity sorts the weights, so index 0 carries the most
            if (bone == null) continue;
            Vector3 world = skin[w.boneIndex0].MultiplyPoint3x4(vertices[v]) * w.weight0
                          + skin[w.boneIndex1].MultiplyPoint3x4(vertices[v]) * w.weight1
                          + skin[w.boneIndex2].MultiplyPoint3x4(vertices[v]) * w.weight2
                          + skin[w.boneIndex3].MultiplyPoint3x4(vertices[v]) * w.weight3;
            if (!byBone.TryGetValue(bone, out PieceGroup group)) byBone[bone] = group = new PieceGroup { Bone = bone };
            group.Points.Add(world);
        }
        if (byBone.Count == 0) yield break;

        PieceGroup largest = byBone.Values.OrderByDescending(g => g.Points.Count).First();
        int total = byBone.Values.Sum(g => g.Points.Count);
        float pieceExtent = Extent(byBone.Values.SelectMany(g => g.Points));
        var kept = new List<PieceGroup>();
        foreach (PieceGroup group in byBone.Values)
        {
            if (group == largest) continue;
            // Low-poly tips are often several copies of one point weighted to another bone: many vertices, no size.
            bool stray = group.Points.Count < total * MinBoneShareOfPiece || Extent(group.Points) < pieceExtent * MinBoneShareOfPiece;
            if (stray) largest.Points.AddRange(group.Points);
            else kept.Add(group);
        }
        kept.Add(largest);
        foreach (PieceGroup group in kept) yield return group;
    }

    /// <summary>The longest side of the points' world-space bounding box.</summary>
    private static float Extent(IEnumerable<Vector3> points)
    {
        Bounds bounds = default;
        bool first = true;
        foreach (Vector3 point in points)
        {
            if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
            else bounds.Encapsulate(point);
        }
        return Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
    }

    /// <summary>Fits a box on the bone around the points, at least <see cref="MinColliderThickness"/> thick.</summary>
    private static void FitToPoints(BoxCollider collider, Transform bone, List<Vector3> worldPoints)
    {
        Bounds local = new Bounds(bone.InverseTransformPoint(worldPoints[0]), Vector3.zero);
        foreach (Vector3 point in worldPoints) local.Encapsulate(bone.InverseTransformPoint(point));

        Vector3 lossy = bone.lossyScale;
        Vector3 size = local.size;
        for (int axis = 0; axis < 3; axis++)
        {
            float metresPerUnit = Mathf.Abs(lossy[axis]);
            if (metresPerUnit > 0f) size[axis] = Mathf.Max(size[axis], MinColliderThickness / metresPerUnit);
        }
        collider.center = local.center;
        collider.size = size;
    }

    private static Rigidbody NearestAncestorBody(Transform bone, Transform modelRoot, Dictionary<Transform, Rigidbody> bodies)
    {
        for (Transform parent = bone.parent; parent != null && parent != modelRoot.parent; parent = parent.parent)
            if (bodies.TryGetValue(parent, out Rigidbody body)) return body;
        return null;
    }

    #endregion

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
}
