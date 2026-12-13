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

}