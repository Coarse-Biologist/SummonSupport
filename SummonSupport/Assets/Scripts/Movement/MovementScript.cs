using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// A being's movement stats. The serialized values are the base; the properties are the stats right now,
/// including temporary changes from the being's StatModifiers (e.g. a slow).
/// </summary>
public class MovementScript : MonoBehaviour
{
    [SerializeField, FormerlySerializedAs("<MovementSpeed>k__BackingField")] private float baseMovementSpeed = .5f;
    [SerializeField, FormerlySerializedAs("<AttackSpeed>k__BackingField")] private float baseAttackSpeed = 1f;
    [SerializeField, FormerlySerializedAs("<DashBoost>k__BackingField")] private float baseDashBoost = 10f;
    [SerializeField, FormerlySerializedAs("<DashCoolDown>k__BackingField")] private float baseDashCoolDown = 1f;
    [SerializeField, FormerlySerializedAs("<DashDuration>k__BackingField")] private float baseDashDuration = .1f;
    [SerializeField, FormerlySerializedAs("<Weight>k__BackingField")] private float baseWeight = .1f;

    private LivingBeing livingBeing;
    private bool livingBeingLookedUp;

    /// <summary>Raised when a movement stat changes, its base or a temporary change.</summary>
    public event Action MovementChanged;

    public float MovementSpeed => GetMovementAttribute(MovementAttributes.MovementSpeed);
    public float AttackSpeed => GetMovementAttribute(MovementAttributes.AttackSpeed);
    public float DashBoost => GetMovementAttribute(MovementAttributes.DashBoost);
    public float DashCoolDown => GetMovementAttribute(MovementAttributes.DashCooldown);
    public float DashDuration => GetMovementAttribute(MovementAttributes.DashDuration);
    public float Weight => GetMovementAttribute(MovementAttributes.Weight);

    /// <summary>Sets a movement stat's base value.</summary>
    public void SetMovementAttribute(MovementAttributes attribute, float newValue)
    {
        newValue = Mathf.Max(newValue, 0);
        switch (attribute)
        {
            case MovementAttributes.MovementSpeed:
                baseMovementSpeed = newValue;
                break;
            case MovementAttributes.DashBoost:
                baseDashBoost = newValue;
                break;
            case MovementAttributes.DashCooldown:
                baseDashCoolDown = newValue;
                break;
            case MovementAttributes.DashDuration:
                baseDashDuration = newValue;
                break;
            case MovementAttributes.AttackSpeed:
                baseAttackSpeed = newValue;
                break;
            case MovementAttributes.Weight:
                baseWeight = newValue;
                break;
            default:
                return;
        }
        MovementChanged?.Invoke();
    }

    /// <summary>A movement stat without temporary changes.</summary>
    public float GetBaseMovementAttribute(MovementAttributes attribute)
    {
        return attribute switch
        {
            MovementAttributes.MovementSpeed => baseMovementSpeed,
            MovementAttributes.DashBoost => baseDashBoost,
            MovementAttributes.DashCooldown => baseDashCoolDown,
            MovementAttributes.DashDuration => baseDashDuration,
            MovementAttributes.AttackSpeed => baseAttackSpeed,
            MovementAttributes.Weight => baseWeight,
            _ => 0f
        };
    }

    /// <summary>A movement stat right now, including temporary changes. Never below 0.</summary>
    public float GetMovementAttribute(MovementAttributes attribute)
    {
        float value = GetBaseMovementAttribute(attribute);
        LivingBeing being = GetLivingBeing();
        if (being != null) value = being.Modifiers.Apply(StatKey.Movement(attribute), value);
        return Mathf.Max(value, 0);
    }

    /// <summary>Called by the LivingBeing when a temporary change to a movement stat starts or ends.</summary>
    public void NotifyModifiersChanged()
    {
        MovementChanged?.Invoke();
    }

    private LivingBeing GetLivingBeing()
    {
        if (!livingBeingLookedUp)
        {
            livingBeing = GetComponent<LivingBeing>();
            livingBeingLookedUp = true;
        }
        return livingBeing;
    }
}
