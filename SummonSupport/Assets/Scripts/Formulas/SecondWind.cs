using System.Collections;
using UnityEngine;

/// <summary>The first of the player's minions to fall in each storm gets up again by itself.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Second Wind")]
public class SecondWind : Formula_SO
{
    private const int RisesPerStorm = 1;
    [SerializeField, Min(0), Tooltip("Seconds it lies before it gets up.")] private float delay = 2f;

    public override void OnStormStarted(OwnedFormula owned) => owned.Counter = RisesPerStorm;
    public override void OnStormEnded(OwnedFormula owned) => owned.Counter = 0;

    public override void OnMinionDown(OwnedFormula owned, MinionStats minion)
    {
        if (!NetworkSession.IsAuthority || owned.Counter <= 0) return;
        owned.Counter--;
        minion.StartCoroutine(Rise(minion, owned.Share));
    }

    private IEnumerator Rise(MinionStats minion, float healthShare)
    {
        yield return new WaitForSeconds(delay);
        if (!minion.Dead) yield break; // someone was quicker
        minion.Resurrect();
        minion.SetAttribute(AttributeType.CurrentHitpoints, minion.GetAttribute(AttributeType.MaxHitpoints) * healthShare);
    }
}
