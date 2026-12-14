using UnityEngine;
[System.Serializable]
public class Heal_AT
{
    [field: SerializeField] public float Value { get; private set; } = 0f;
    [field: SerializeField] public ValueType ValueType { get; private set; } = 0f;
    [field: Tooltip("The pool this heal refills: CurrentHitpoints (a heal) or CurrentPower (a power heal).")]
    [field: SerializeField] public AttributeType Resource { get; private set; } = AttributeType.CurrentHitpoints;

    /// <summary>True if this heal refills power rather than hitpoints.</summary>
    public bool RestoresPower => Resource == AttributeType.CurrentPower;
}
