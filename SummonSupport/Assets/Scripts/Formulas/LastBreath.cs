using System.Collections.Generic;
using UnityEngine;

/// <summary>A minion that falls bursts, for a share of its maximum health as damage of its element to the enemies around it.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Last Breath")]
public class LastBreath : Formula_SO
{
    [SerializeField, Min(0), Tooltip("How far the burst reaches, in metres.")] private float radius = 5f;

    public override void OnMinionDown(OwnedFormula owned, MinionStats minion)
    {
        Element element = minion.GetHighestAffinity(out _);
        AbilityVfx.Area(GameCatalog.Current.MeleeAbilityFor(element) ?? GameCatalog.Current.defaultAttack, minion.transform.position, radius);
        if (!NetworkSession.IsAuthority) return;

        float damage = minion.GetAttribute(AttributeType.MaxHitpoints) * owned.Share;
        // Everyone is found before anyone is hurt: a being that dies can take its colliders with it.
        HashSet<LivingBeing> hit = new();
        foreach (Collider body in Physics.OverlapSphere(minion.transform.position, radius, Targeting.LivingBeingMask))
            if (body.TryGetComponent(out LivingBeing being) && !being.Dead && Relationships.Between(minion, being) == Relation.Hostile) hit.Add(being);
        foreach (LivingBeing being in hit) CombatStatHandler.TakeEnvironmentalDamage(being, element, damage);
    }
}
