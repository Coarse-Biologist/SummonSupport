using UnityEngine;

[CreateAssetMenu(menuName = "Status Effects/ Status Effects")]

public class StatusEffects : ScriptableObject
{
    /// <summary>Saves and network messages name the effect by this (see GameCatalog). Given out by GameCatalogSync; -1 until then.</summary>
    [field: SerializeField, HideInInspector] public int Id { get; private set; } = -1;
    [field: SerializeField] public string Name { get; private set; }
    [field: SerializeField] public Sprite Icon { get; private set; }
    [field: SerializeField, Tooltip("What it does. How long it lasts and its numbers are in the balance settings (Status effects).")]
    public StatusEffectType EffectType { get; private set; }
    [field: SerializeField, Tooltip("The element whose abilities the alchemy bench offers it for (see GameCatalog.StatusEffectsFor).")]
    public Element Element { get; private set; }
    [field: SerializeField, Tooltip("What the bench sells it as: a debuff for attack abilities, a buff for support abilities, a brood spawn for both. None: not sold.")]
    public StatusEffectCategory Category { get; private set; }

    /// <summary>Seconds one stack lasts (balance settings).</summary>
    public float Duration => BalanceSettings_SO.Current.StatusEffectDuration(EffectType);

    [field: Header("Brood spawn (only for the BroodSpawn category, e.g. PlantBrood)")]
    [field: SerializeField, Tooltip("Shown where an egg is laid until it hatches, on every machine. Needs no NetworkObject. A HatchlingEgg on it is tinted with the element's colour.")]
    public GameObject Egg { get; private set; }
    [field: SerializeField, Tooltip("What hatches from an egg: a creature with HatchlingStats (and a NetworkObject, registered in the network prefab lists, to work online).")]
    public GameObject Hatchling { get; private set; }

    [field: Header("Visual (spawned by StatusEffectHandler)")]
    [field: SerializeField, Tooltip("Spawned on the creature when the effect lands and it has at least VisualMinStacks stacks. Empty for none. A component of it that is an I_StatusEffectVisual is told which creature it is on.")]
    public GameObject Visual { get; private set; }
    [field: SerializeField, Min(1)] public int VisualMinStacks { get; private set; } = 1;
    [field: SerializeField, Tooltip("Seconds before the visual is removed. 0 leaves removing it to the visual.")]
    public float VisualLifetime { get; private set; } = 5f;
    [field: SerializeField, Tooltip("Keeps one visual on the creature for as long as the effect is on (until its last stack ends), instead of one per application for VisualLifetime seconds. For buffs such as rock armor.")]
    public bool VisualLastsWhileOn { get; private set; }
    [field: SerializeField, Tooltip("Whether the visual moves with the creature or stays where it was spawned.")]
    public bool VisualFollowsCreature { get; private set; } = true;
    [field: SerializeField] public Vector3 VisualOffset { get; private set; }

    [field: SerializeField, Tooltip("Spawned where an enemy dies with at least DeathEffectMinStacks stacks of this effect. Empty for none.")]
    public GameObject DeathEffect { get; private set; }
    [field: SerializeField, Min(1)] public int DeathEffectMinStacks { get; private set; } = 1;
}
