using UnityEngine;

/// <summary>A heal on one of the player's minions also reaches the nearest other one, for a part of it.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Shared Dose")]
public class SharedDose : Formula_SO
{
    [SerializeField, Min(0), Tooltip("How near the other minion has to be, in metres.")] private float range = 15f;

    public override void OnHealed(OwnedFormula owned, LivingBeing target, AttributeType pool, float amount, float duration)
    {
        if (target is not MinionStats) return;
        MinionStats other = owned.NearestMinion(target.transform.position, range, except: target);
        if (other == null) return;
        if (duration > 0f) other.Modifiers.Add(StatKey.Regeneration(pool), amount * owned.Share, owned, duration);
        else CombatStatHandler.Restore(other, pool, amount * owned.Share);
    }
}
