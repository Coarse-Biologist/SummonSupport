using UnityEngine;

/// <summary>The minion nearest the player takes part of every hit on them.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Bodyguards")]
public class Bodyguards : Formula_SO
{
    [SerializeField, Min(0), Tooltip("How near the minion has to be, in metres.")] private float range = 10f;

    public override float HarmTakenOver(OwnedFormula owned, float harm)
    {
        MinionStats guard = owned.NearestMinion(owned.Player.transform.position, range);
        if (guard == null) return 0f;
        float part = harm * owned.Share;
        CombatStatHandler.TakeEnvironmentalDamage(guard, Element.None, part);
        return part;
    }
}
