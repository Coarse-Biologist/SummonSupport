using UnityEngine;

/// <summary>A minion that strikes an enemy down gains health for good, and one that falls loses some.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Carnivore")]
public class Carnivore : Formula_SO
{
    [SerializeField, Min(0), Tooltip("Max health a minion loses when it falls.")] private float lostOnDeath = 15f;
    [SerializeField, Min(1), Tooltip("Falling never takes a minion's max health below this.")] private float leastHealth = 50f;

    // The machine of the player who crafted the minion decides what it is (MinionProfileData).
    public override void OnMinionDefeatedEnemy(OwnedFormula owned, MinionStats minion) => minion.ChangeAttribute(AttributeType.MaxHitpoints, owned.Amount);

    public override void OnMinionDown(OwnedFormula owned, MinionStats minion)
    {
        if (!owned.IsLocal) return;
        float spare = Mathf.Max(0f, minion.GetBaseAttribute(AttributeType.MaxHitpoints) - leastHealth);
        minion.ChangeAttribute(AttributeType.MaxHitpoints, -Mathf.Min(lostOnDeath, spare));
    }
}
