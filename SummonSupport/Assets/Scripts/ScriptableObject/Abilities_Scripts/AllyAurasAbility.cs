using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts an aura on allies in front of the caster, from afar. The auras are the caster's, so the caster's affinity decides
/// how strong they are. The Number mod adds allies; the other mods are the aura's (AbilityModHandler.GetModTarget), so the
/// aura should be this ability's own.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Ally Auras Ability")]
public class AllyAurasAbility : Ability
{
    public AllyAurasAbility() => CastAnimation = CastAnimation.Throw;

    [field: Header("Ally aura settings")]
    [field: SerializeField, Min(1)] public int MaxAllies { get; private set; } = 3;
    [field: SerializeField, Min(0), Tooltip("Metres beside the aim they may stand.")] public float AimRadius { get; private set; } = 6f;
    [field: SerializeField, Tooltip("What each ally gets.")] public AuraAbility AllyAura { get; private set; }

    public override bool CanAffect(LivingBeing caster, LivingBeing target) =>
        base.CanAffect(caster, target) && target.CharacterTag is CharacterTag.Player or CharacterTag.Minion or CharacterTag.Guard;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        TargetQuery query = TargetQuery.Line(caster.abilityHandler.GetAim(), Range, AimRadius, MaxAllies + ResolvedAbility.For(this, caster).ExtraCount);
        query.Shared = true;
        List<LivingBeing> allies = new();
        Targeting.Find(caster, this, query, allies);
        foreach (LivingBeing ally in allies)
        {
            AllyAura.PutOn(ally, caster);
            AbilityVfx.HitBeing(this, ally, caster);
        }
        return allies.Count > 0;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\nUp to {MaxAllies} allies";
}
