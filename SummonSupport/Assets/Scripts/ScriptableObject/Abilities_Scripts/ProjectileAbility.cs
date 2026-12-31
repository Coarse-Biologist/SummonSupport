using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Projectile Ability")]
public class ProjectileAbility : Ability
{
    public ProjectileAbility() => CastAnimation = CastAnimation.AlternatingHands;

    public override AbilityCategory Category => AbilityCategory.Projectile;

    [field: Header("Projectile settings")]
    [field: SerializeField] public float Speed { get; protected set; }
    [field: SerializeField] public GameObject Projectile { get; protected set; }
    [field: SerializeField] public float MaxRange { get; protected set; } = 15;
    [field: SerializeField] public float Lifetime { get; protected set; } = 3;
    [field: SerializeField] public OnHitBehaviour PiercingMode { get; protected set; }
    [field: SerializeField] public int MaxPierce { get; protected set; }
    [field: SerializeField] public int MaxSplit { get; protected set; }
    [field: SerializeField] public int SplitAngleOffset { get; protected set; }
    [field: SerializeField] public GameObject ProjectileParticleSystem { get; protected set; }




    private const float ShotSpreadDegrees = 10f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        return Shoot(casterStats, casterStats.abilityHandler.CastSource.transform.position);
    }

    /// <summary>Shoots the cast's projectiles from <paramref name="origin"/> in the cast's aim direction.</summary>
    protected bool Shoot(LivingBeing casterStats, Vector3 origin)
    {
        Vector3 aimDirection = casterStats.abilityHandler.GetAim().Direction;
        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);
        int shots = 1 + mods.ExtraCount;
        float sizeScale = 1f + mods.SizeBonus / 2f;
        float lifetime = Mathf.Max(.1f, mods.DurationOf(Lifetime));

        for (int i = 0; i < shots; i += 1)
        {
            // Pooled: the projectile puts itself away after its lifetime, or sooner when it ends on a hit.
            Projectile projectileScript = global::Projectile.Spawn(Projectile, origin, lifetime);
            projectileScript.transform.localScale *= sizeScale; // the whole projectile grows, not one axis

            if (ElementTypes.Count != 0)
            {
                Material glowMaterial = ColorChanger.GetGlowStrengthByElement(ElementTypes[0]);
                ColorChanger.ChangeMatByAffinity(projectileScript.GetComponent<Renderer>(), glowMaterial);
            }

            Quaternion rotation = Quaternion.Euler(0, GeneralFunctions.FanAngle(i, shots, ShotSpreadDegrees), 0);
            Vector3 newDirection = rotation * aimDirection;
            projectileScript.SetActive(this, casterStats, mods);
            projectileScript.Ignore(casterStats.abilityHandler.CastSource);
            projectileScript.SetProjectilePhysics(newDirection);
            projectileScript.SetParticleTrailEffects(newDirection);
        }

        return true;
    }


}


