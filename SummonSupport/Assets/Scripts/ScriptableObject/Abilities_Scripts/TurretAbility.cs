using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Places a stationary turret near the caster that shoots this ability's projectiles (balls, waves...) at whatever
/// the ability may affect within its Range, for <see cref="TurretDuration"/> seconds.
///
/// A turret is a projectile ability: its projectile settings and effects are the shots, so every projectile mod
/// (number, size, pierce, split, damage, heal...) applies to them, and the speed mod also raises the rate of fire.
/// The turret itself is a being (TurretStats) with the caster's max hitpoints and affinities, so its elemental
/// damage scales with the caster's affinity and enemies can attack it.
///
/// Casting this ability does one of two things, by who casts it:
///  - a caster that isn't a turret places a turret (online, only the host spawns it; it is a networked being);
///  - a turret casting it fires one shot (see TurretAI); every machine replays the shot like any cast.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Turret Ability")]
public class TurretAbility : ProjectileAbility
{
    public TurretAbility() => CastAnimation = CastAnimation.Throw;

    public override AbilityCategory Category => AbilityCategory.Turret;

    [field: Header("Turret settings")]
    [field: SerializeField, Tooltip("Needs TurretStats, TurretAbilityHandler and TurretAI (and a NetworkObject and NetworkCreature to work online).")]
    public GameObject TurretPrefab { get; protected set; }
    [field: SerializeField, Min(0), Tooltip("The turret is placed at most this far from the caster, towards the aim.")]
    public float PlacementDistance { get; protected set; } = 3f;
    [field: SerializeField, Min(1), Tooltip("Seconds the turret stands; duration mods add to it.")]
    public float TurretDuration { get; protected set; } = 20f;
    [field: SerializeField, Min(0.05f), Tooltip("Seconds between shots before speed mods.")]
    public float FireInterval { get; protected set; } = 1f;
    [field: SerializeField, Min(0), Tooltip("Each point of the speed mod fires this much faster (0.1 = 10% more shots per second).")]
    public float FireRatePerSpeedMod { get; protected set; } = 0.1f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        if (caster is TurretStats turret) return Fire(turret);
        return PlaceTurrets(caster);
    }

    /// <summary>Seconds between a turret's shots, with the speed mod.</summary>
    public float GetFireInterval(ResolvedAbility mods) => FireInterval / (1f + mods.SpeedBonus * FireRatePerSpeedMod);

    /// <summary>Seconds a turret stands, with the duration mod.</summary>
    public float GetTurretDuration(ResolvedAbility mods) => Mathf.Max(1f, mods.DurationOf(TurretDuration));

    /// <summary>Metres within which a turret finds whom to attack.</summary>
    public virtual float GetReach(ResolvedAbility mods) => Range;

    // The turret turns its head to where the shot goes (on every machine, since every machine replays the shot), then
    // shoots from its ability spawn point (the muzzle, which turns with the head), not from its feet.
    private bool Fire(TurretStats turret)
    {
        Aim aim = turret.abilityHandler.GetAim();
        if (turret.AimRig != null) turret.AimRig.AimAndFire(aim.Direction);
        else turret.transform.rotation = Quaternion.LookRotation(aim.Direction, Vector3.up);
        return Attack(turret, aim);
    }

    /// <summary>What the turret does to whom it has turned to: it shoots.</summary>
    protected virtual bool Attack(TurretStats turret, Aim aim)
    {
        GameObject muzzle = turret.abilityHandler.abilitySpawn;
        return Shoot(turret, muzzle != null ? muzzle.transform.position : aim.Origin);
    }

    /// <summary>Places what one cast places: one turret, where the caster aims.</summary>
    protected virtual bool PlaceTurrets(LivingBeing caster) => PlaceTurret(caster, Vector3.zero);

    /// <param name="offset">Metres from the spot the caster aims at.</param>
    protected bool PlaceTurret(LivingBeing caster, Vector3 offset)
    {
        // Every machine replays the cast, but the turret is a networked being: only the host (or single player) makes it,
        // and the clients get it when the host spawns it.
        if (!NetworkSession.IsAuthority) return true;
        if (TurretPrefab == null)
        {
            Debug.LogError($"{name} has no turret prefab.", this);
            return false;
        }

        Aim aim = caster.abilityHandler.GetAim();
        Vector3 position = GetPlacement(caster, aim, offset);
        GameObject turretObject = Instantiate(TurretPrefab, position, Quaternion.LookRotation(aim.Direction, Vector3.up));
        if (!turretObject.TryGetComponent(out TurretStats turret))
        {
            Destroy(turretObject);
            throw new System.Exception($"{TurretPrefab.name} needs a TurretStats to be placed by {name}.");
        }
        turret.Setup(caster, this, ResolvedAbility.For(this, caster));

        if (NetworkSession.IsOnline)
        {
            if (!turretObject.TryGetComponent(out NetworkObject networkObject))
            {
                Destroy(turretObject);
                throw new System.Exception($"{TurretPrefab.name} needs a NetworkObject to be placed online.");
            }
            networkObject.Spawn(destroyWithScene: true);
        }
        return true;
    }

    /// <summary>Towards the aimed point, at most PlacementDistance from the caster, on the walkable ground there.</summary>
    private Vector3 GetPlacement(LivingBeing caster, Aim aim, Vector3 offset)
    {
        Vector3 origin = caster.abilityHandler.CastSource.transform.position;
        Vector3 toPoint = Vector3.ProjectOnPlane(aim.Point - origin, Vector3.up);
        float distance = Mathf.Min(PlacementDistance, toPoint.magnitude);
        Vector3 position = origin + aim.Direction * distance + offset;

        if (NavMesh.SamplePosition(position, out NavMeshHit hit, PlacementDistance + 1f, NavMesh.AllAreas)) return hit.position;
        return position;
    }
}
