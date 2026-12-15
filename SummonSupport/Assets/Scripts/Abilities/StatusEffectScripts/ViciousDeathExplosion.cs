using System.Collections.Generic;
using UnityEngine;

public class ViciousDeathExplosion : MonoBehaviour, I_StatusEffectVisual
{
    [field: SerializeField] public float ExplosionDamage { private set; get; } = 30;
    private List<LivingBeing> livingBeings = new();
    /// <summary>Hurts the allies of the creature that died around where it died.</summary>
    public void Begin(LivingBeing deadCreature)
    {
        CharacterTag characterType = deadCreature.CharacterTag;
        Collider[] hits = Physics.OverlapCapsule(transform.position + Vector3.up, transform.position - Vector3.up, 10);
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
                            ExplosionDamage -= ExplosionDamage * livingBeing.GetAffinity(Element.Heat) / 100;
                            livingBeing.ChangeAttribute(AttributeType.CurrentHitpoints, -ExplosionDamage);
                            if (livingBeing.SE_Handler.rigidBody != null) livingBeing.SE_Handler.rigidBody.AddExplosionForce(10, Vector3.up, 5);

                        }
                    }
                }
            }
        }
        Destroy(gameObject);
    }


}
