using UnityEngine;
[CreateAssetMenu(menuName = "Abilities/Dash Ability")]

public class DashAbility : ConjureAbility
{
    public DashAbility() => CastAnimation = CastAnimation.Sprint;

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        CurrentAuraGroup = null;
        Transform originTransform = casterStats.transform;
        Quaternion rotation = originTransform.rotation;
        int extraObjects = ResolvedAbility.For(this, casterStats).ExtraCount;

        for (int i = 0; i <= extraObjects; i++)
        {
            // find backward direction, staggering extra conjured objects behind the caster
            Vector3 spawnPosition = originTransform.position - originTransform.right * (1f + i * .5f);
            //Debug.Log($"spawn position = {spawnPosition}");
            SpawnConjuredObject(casterStats, rotation, spawnPosition);
        }
        return true;
    }
    protected void SpawnConjuredObject(LivingBeing user, Quaternion rotation, Vector3 position)
    {
        Transform auraParent = GetAuraGroup(user);
        GameObject spawnedObject = Instantiate(ObjectToSpawn, position, rotation, auraParent);

        Aura auraInChildren = spawnedObject.GetComponentInChildren<Aura>();
        if (auraInChildren != null)
        {
            auraInChildren.HandleInstantiation(user, null, this);
        }
    }
}
