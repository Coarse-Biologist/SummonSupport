using System.Collections.Generic;
using UnityEngine;

/// <summary>The explosion of a creature dying overheated. Damage and radius: balance settings (Status effects: debuffs).</summary>
public class ViciousDeathExplosion : MonoBehaviour, I_StatusEffectVisual
{
    private List<LivingBeing> livingBeings = new();
    /// <summary>Hurts the allies of the creature that died around where it died; each one's heat affinity lowers its damage.</summary>
    public void Begin(LivingBeing deadCreature)
    {
        BalanceSettings_SO balance = BalanceSettings_SO.Current;
        CharacterTag characterType = deadCreature.CharacterTag;
        Collider[] hits = Physics.OverlapCapsule(transform.position + Vector3.up, transform.position - Vector3.up, balance.OverheatExplosionRadius);
        foreach (Collider hitObject in hits)
        {
            if (hitObject.TryGetComponent(out LivingBeing livingBeing))
            {
                if (!livingBeings.Contains(livingBeing))
                {
                    livingBeings.Add(livingBeing);
                    if (livingBeing.CharacterTag == characterType)
                    {
                        if (livingBeing.GetAttribute(AttributeType.CurrentHitpoints) > 0)
                        {
                            float damage = balance.OverheatExplosionDamage * (1f - livingBeing.GetAffinity(Element.Heat) / 100f);
                            livingBeing.ChangeAttribute(AttributeType.CurrentHitpoints, -damage);
                            if (livingBeing.SE_Handler.rigidBody != null) livingBeing.SE_Handler.rigidBody.AddExplosionForce(10, Vector3.up, 5);

                        }
                    }
                }
            }
        }
        Destroy(gameObject);
    }


}
