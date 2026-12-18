using System;
using UnityEngine;

/// <summary>
/// A virus infection (Infected): drains the being it is on and spreads to enemies nearby. Radius, victims, drain and how
/// long spread infections last: balance settings (Status effects: debuffs).
/// </summary>
public class SpreadEffectScript : MonoBehaviour, I_StatusEffectVisual
{
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    private LivingBeing[] livingBeings;
    private LivingBeing source;
    private LivingBeing thisBeing;
    private int beingsInfected = 0;

    /// <summary>Infects the being this was spawned on, and from it up to VirusSpreadVictims enemies nearby.</summary>
    public void Begin(LivingBeing being)
    {
        thisBeing = being;
        livingBeings = new LivingBeing[Balance.VirusSpreadVictims];
        // Drains hitpoints every regeneration tick for as long as this infection is on the being.
        thisBeing.Modifiers.Add(StatKey.Regeneration(AttributeType.CurrentHitpoints), -Balance.VirusDrainPerTick, this);
        InvokeRepeating(nameof(InfectArea), 0f, .5f);
    }

    void OnDestroy()
    {
        if (thisBeing != null) thisBeing.Modifiers.RemoveSource(this);
    }
    void InfectArea()
    {
        Debug.Log($"Spreading the effect in an area centered oon {gameObject}");
        Collider[] rangeChecks = Physics.OverlapSphere(transform.position, Balance.VirusSpreadRadius, LayerMask.GetMask("Enemy"));
        foreach (Collider collider in rangeChecks)
        {
            if (beingsInfected >= livingBeings.Length) break;

            if (collider.gameObject.TryGetComponent(out LivingBeing being) && being.CharacterTag == CharacterTag.Enemy)
            {
                if (being == source) continue;
                if (being == thisBeing) continue;
                //bool hasThree = Array.IndexOf(numbers, 3) >= 0;
                if (Array.IndexOf(livingBeings, being) < 0)
                {
                    livingBeings[beingsInfected] = being;
                    beingsInfected += 1;
                    GameObject newEffectInstance = Instantiate(this.gameObject, being.transform.position, Quaternion.identity, being.transform);

                    Destroy(newEffectInstance, Balance.VirusSpreadSeconds);

                    SpreadEffectScript newEffectScript = newEffectInstance.GetComponent<SpreadEffectScript>();
                    newEffectScript.source = thisBeing;
                    newEffectScript.Begin(being);
                }
            }
        }
    }

}
