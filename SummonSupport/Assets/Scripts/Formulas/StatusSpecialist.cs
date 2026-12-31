using UnityEngine;

/// <summary>
/// One status effect of the player, their minions and turrets lands several times at once and lasts longer; none of the others that
/// hinder an enemy, and no broods, land any more.
/// </summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Status Specialist")]
public class StatusSpecialist : StatusEffectFormula
{
    [SerializeField, Min(0), Tooltip("How much longer the effect lasts (0.5 = 50% longer). Some effects gain nothing from more stacks.")]
    private float longer = 0.5f;

    protected override bool Excludes(Formula_SO other) => other is StatusSpecialist || base.Excludes(other);

    public override int ExtraStatusStacks(OwnedFormula owned, StatusEffects status) => status == effect ? Mathf.RoundToInt(owned.Amount) - 1 : 0;
    public override float StatusDurationBonus(OwnedFormula owned, StatusEffects status) => status == effect ? longer : 0f;
    public override bool BlocksStatus(OwnedFormula owned, StatusEffects status) => status != effect && status.Category != StatusEffectCategory.Buff;
}
