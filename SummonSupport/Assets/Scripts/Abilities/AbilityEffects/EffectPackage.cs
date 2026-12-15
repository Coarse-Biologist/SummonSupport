using System.Collections.Generic;

using UnityEngine;

[System.Serializable]
public class EffectPackage
{
    [field: SerializeField] public string EffectDescription { get; private set; }
    [field: SerializeField] public Heal_AT Heal { get; private set; } = new();//
    [field: SerializeField] public Heal_AT HealOverTime { get; private set; } = new();//
    [field: SerializeField] public Damage_AT Damage { get; private set; } = new();
    [field: SerializeField] public Damage_AT DamageOverTime { get; private set; } = new();
    [field: SerializeField] public List<TempAttrIncrease_AT> AttributeUp { get; private set; } = new();//
    [field: SerializeField] public List<TempAttrDecrease_AT> AttributeDown { get; private set; } = new();//
    [field: SerializeField] public List<StatusEffects> StatusEffects { get; private set; } = new();
    [field: SerializeField] public SpecialAbilityAttribute SpecialAbilityAttribute { get; private set; } = new();

    /// <summary>
    /// The pool this package tops up, so supporters (e.g. a heal turret) know who needs it: the heal's pool
    /// (hitpoints or power), else the overshield it grants, else hitpoints.
    /// </summary>
    public AttributeType RestoredPool()
    {
        if (Heal.Value > 0) return Heal.Resource;
        if (HealOverTime.Value > 0) return HealOverTime.Resource;
        foreach (TempAttrIncrease_AT increase in AttributeUp)
            if (increase.ResourceAttribute == AttributeType.Overshield && increase.Value > 0) return AttributeType.Overshield;
        return AttributeType.CurrentHitpoints;
    }

    public string GetPackageInfo()
    {
        string packageInfo = "";
        if (Heal.Value > 0) packageInfo += $"\nInstantly restores {Heal.Value} of the target's {(Heal.RestoresPower ? "power" : "health")}.";
        if (HealOverTime.Value > 0) packageInfo += $"\nRestores {HealOverTime.Value} of the target's {(HealOverTime.RestoresPower ? "power" : "health")} per second during abilities duration.";
        if (Damage.Value > 0) packageInfo += $"\nDeals {Damage.Value} damage to the target.";
        if (DamageOverTime.Value > 0) packageInfo += $"\nDeals {DamageOverTime.Value} per second during the abilities duration.";
        foreach (TempAttrChange tempBuff in AttributeUp)
        {
            if (tempBuff.Value > 0) packageInfo += $"\nIncreases the target's {GeneralFunctions.GetCleanEnumString(tempBuff.ResourceAttribute)} by {tempBuff.Value} for the duration of the ability.";
        }
        foreach (TempAttrChange tempDebuff in AttributeDown)
        {
            if (tempDebuff.Value > 0) packageInfo += $"\nDecreases the target's {GeneralFunctions.GetCleanEnumString(tempDebuff.ResourceAttribute)} by {tempDebuff.Value} for the duration of the ability.";
        }
        return packageInfo;
    }
    #region  Change Value functions

    #endregion

}




