using UnityEngine;

[CreateAssetMenu(menuName = "Status Effects/ Status Effects")]

public class StatusEffects : ScriptableObject
{
    /// <summary>Saves and network messages name the effect by this (see GameCatalog). Given out by GameCatalogSync; -1 until then.</summary>
    [field: SerializeField, HideInInspector] public int Id { get; private set; } = -1;
    [field: SerializeField] public string Name { get; private set; }
    [field: SerializeField] public Sprite Icon { get; private set; }
    [field: SerializeField] public StatusEffectType EffectType { get; private set; }
    [field: SerializeField] public float Duration { get; private set; }

    [field: Header("Visual (spawned by StatusEffectHandler)")]
    [field: SerializeField, Tooltip("Spawned on the creature when the effect lands and it has at least VisualMinStacks stacks. Empty for none. A component of it that is an I_StatusEffectVisual is told which creature it is on.")]
    public GameObject Visual { get; private set; }
    [field: SerializeField, Min(1)] public int VisualMinStacks { get; private set; } = 1;
    [field: SerializeField, Tooltip("Seconds before the visual is removed. 0 leaves removing it to the visual.")]
    public float VisualLifetime { get; private set; } = 5f;
    [field: SerializeField, Tooltip("Whether the visual moves with the creature or stays where it was spawned.")]
    public bool VisualFollowsCreature { get; private set; } = true;
    [field: SerializeField] public Vector3 VisualOffset { get; private set; }

    [field: SerializeField, Tooltip("Spawned where an enemy dies with at least DeathEffectMinStacks stacks of this effect. Empty for none.")]
    public GameObject DeathEffect { get; private set; }
    [field: SerializeField, Min(1)] public int DeathEffectMinStacks { get; private set; } = 1;
}
