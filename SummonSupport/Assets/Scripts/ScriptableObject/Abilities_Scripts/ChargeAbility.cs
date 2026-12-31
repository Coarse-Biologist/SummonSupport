using UnityEngine;
[CreateAssetMenu(menuName = "Abilities/Charge Ability")]

public class ChargeAbility : Ability
{
    public override AbilityCategory Category => AbilityCategory.Charge;
    public override bool FiresFromLink => false;

    [field: SerializeField] public Ability ActivateOnHit { private set; get; }
    //[field: SerializeField] public float range { private set; get; }
    [field: SerializeField] public GameObject chargeMonoObject { private set; get; } // object which will handleMonoBehaviors for the charge
    [field: SerializeField] public GameObject chargeTrail { private set; get; }



    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        if (casterStats.abilityHandler.Charging) return false; // one charge at a time
        GameObject instance = Instantiate(chargeMonoObject, casterStats.transform.position, Quaternion.identity, casterStats.transform);
        instance.GetComponent<ChargeAbilityMono>().Charge(casterStats, this, cast.Arrived);
        return true;
    }
}

