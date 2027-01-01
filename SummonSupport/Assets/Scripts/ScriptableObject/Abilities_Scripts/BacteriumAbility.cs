using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Throws a bacterium that grows to its full size on the way, then lives for Duration seconds and fights beside the caster by
/// itself (BacteriumStats). It is no minion: it takes no slot and no commands. A new cast replaces the caster's earlier ones. The Number
/// mod throws more at once, the Damage mod adds to what each of their bites does.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Bacterium Ability")]
public class BacteriumAbility : Ability
{
    public BacteriumAbility() => CastAnimation = CastAnimation.Throw;

    private const float DegreesApart = 35f;

    [field: Header("Bacterium settings (Range is how far it is thrown)")]
    [field: SerializeField, Tooltip("Needs a BacteriumStats and a NetworkObject, and to be in the network prefab list.")]
    public GameObject BacteriumPrefab { get; private set; }
    [field: SerializeField, Min(0.1f)] public float FlightSeconds { get; private set; } = 0.8f;
    [field: SerializeField, Min(0), Tooltip("Metres it rises above the straight line, halfway.")] public float ArcHeight { get; private set; } = 2f;

    public override bool Activate(CastContext cast)
    {
        // A networked being: the host (or single player) makes it, and the clients get it as it spawns.
        if (!NetworkSession.IsAuthority) return true;
        LivingBeing caster = cast.Caster;
        Aim aim = caster.abilityHandler.GetAim();
        ResolvedAbility mods = ResolvedAbility.For(this, caster);
        BacteriumStats.EndThoseOf(caster);
        int count = 1 + mods.ExtraCount;
        for (int i = 0; i < count; i++)
        {
            Vector3 way = Quaternion.Euler(0f, (i - (count - 1) / 2f) * DegreesApart, 0f) * aim.Direction;
            BacteriumStats.Throw(this, caster, aim.Origin, LandingPlace(caster.abilityHandler.CastSource.transform.position, way), mods);
        }
        return true;
    }

    // Range metres that way, or as far as a creature can walk there.
    private Vector3 LandingPlace(Vector3 from, Vector3 way)
    {
        if (!NavMesh.SamplePosition(from, out NavMeshHit start, 4f, NavMesh.AllAreas)) return from;
        NavMesh.Raycast(start.position, start.position + way * Range, out NavMeshHit end, NavMesh.AllAreas);
        return NavMesh.SamplePosition(end.position, out NavMeshHit ground, 2f, NavMesh.AllAreas) ? ground.position : start.position;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo()
        + $"\nLives {Duration} seconds{(BacteriumPrefab != null && BacteriumPrefab.TryGetComponent(out BacteriumStats bacterium) ? bacterium.Info() : "")}";
}
