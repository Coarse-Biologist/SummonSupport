using UnityEngine;

/// <summary>The player can slot only one type of ability, and is far better with it. One asset for each type.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Ability Mastery")]
public class AbilityMastery : SlotRule
{
    [SerializeField] private AbilityCategory type;
    [SerializeField, Range(0, 1), Tooltip("How much less power their abilities cost.")] private float costLess = 0.3f;
    [SerializeField, Range(0, 1), Tooltip("How much sooner their abilities are ready again.")] private float cooldownLess = 0.3f;

    public override bool CanOffer(PlayerStats player) => LeavesEnough(player);

    protected override bool Allows(LivingBeing being, Ability ability) => being is not PlayerStats || IsOfType(ability);

    private bool IsOfType(Ability ability) =>
        ability is CombinedAbility combo ? IsOfType(combo.First) && IsOfType(combo.Second) : ability.Category == type;

    // These don't look at the ability's type: the player has no other to use, and what a charge or a teleport sets off
    // is an ability of its own, of another type.
    public override float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability) => IsPlayers(caster) ? owned.Share : 0f;
    public override float HealingBonus(OwnedFormula owned, LivingBeing healer, Ability ability) => IsPlayers(healer) ? owned.Share : 0f;
    public override float CastDiscount(OwnedFormula owned, LivingBeing caster, Ability ability) => caster is PlayerStats ? costLess : 0f;
    public override float CooldownBonus(OwnedFormula owned, Ability ability) => -cooldownLess;

    private static bool IsPlayers(LivingBeing caster) => caster is PlayerStats or TurretStats { Placer: PlayerStats };
}
