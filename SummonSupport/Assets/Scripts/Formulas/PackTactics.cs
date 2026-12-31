using UnityEngine;

/// <summary>Minions deal more damage for each other of the player's minions fighting the same enemy.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Pack Tactics")]
public class PackTactics : Formula_SO
{
    public override float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability)
    {
        if (caster is not MinionStats) return 0f;
        int others = 0;
        foreach (MinionStats minion in owned.StandingMinions())
            if (minion != caster && minion.TryGetComponent(out AIStateHandler ai) && ai.target == target) others++;
        return owned.Share * others;
    }
}
