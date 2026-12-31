using System.Collections.Generic;
using UnityEngine;

/// <summary>Who an ability may affect, relative to its caster (see Relationships).</summary>
[System.Flags]
public enum TargetFilter
{
    None = 0,
    Self = 1,
    Allies = 2,
    Enemies = 4,
}

public enum TargetShape
{
    /// <summary>Everything within Range of the origin.</summary>
    Sphere,
    /// <summary>Within Range of the origin and within Angle (full width, degrees) of the direction.</summary>
    Cone,
    /// <summary>A box Range long in front of the origin, Radius to each side and up and down.</summary>
    Box,
    /// <summary>Within Radius of the line from the origin, Range long in the direction (like a sphere cast).</summary>
    Line,
}

public enum TargetOrder
{
    Nearest,
    /// <summary>Closest to the aim direction first, seen from above.</summary>
    MostCentral,
    /// <summary>Emptiest first: lowest share of the query's Pool (see LivingBeing.GetPoolShare).</summary>
    LowestPoolShare,
    Random,
}

/// <summary>Where a cast is aimed: from the ability spawn point, along the ground in the aim direction.</summary>
public readonly struct Aim
{
    public readonly Vector3 Origin;
    public readonly Vector3 Direction;
    /// <summary>The point the caster aims at (the screen centre for players, the target for creatures).</summary>
    public readonly Vector3 Point;

    public Aim(Vector3 origin, Vector3 direction, Vector3 point)
    {
        Origin = origin;
        Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
        Direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
        Point = point;
    }
}

/// <summary>What <see cref="Targeting.Find"/> looks for.</summary>
public struct TargetQuery
{
    public Vector3 Origin;
    public Vector3 Direction;
    public TargetShape Shape;
    public float Range;
    public float Radius;
    public float Angle;
    /// <summary>At most this many targets; 0 or less means no limit.</summary>
    public int MaxTargets;
    public TargetOrder Order;
    /// <summary>The pool LowestPoolShare orders by.</summary>
    public AttributeType Pool;
    /// <summary>Leaves out targets that every line from the origin to them is blocked for.</summary>
    public bool RequireLineOfSight;
    /// <summary>With RequireLineOfSight: other beings do not block the view, so one in a crowd can be picked too.</summary>
    public bool SeesPastBeings;
    /// <summary>
    /// The ability picks these particular targets (rather than hitting an area), so online the caster's owner chooses
    /// them and every other machine uses the same ones (see <see cref="Targeting.BeginCast"/>).
    /// </summary>
    public bool Shared;

    public static TargetQuery Line(Aim aim, float range, float radius, int maxTargets) => new()
    {
        Origin = aim.Origin,
        Direction = aim.Direction,
        Shape = TargetShape.Line,
        Range = range,
        Radius = radius,
        MaxTargets = maxTargets,
        Order = TargetOrder.MostCentral,
    };

    public static TargetQuery Sphere(Vector3 origin, float range, int maxTargets = 0) => new()
    {
        Origin = origin,
        Direction = Vector3.forward,
        Shape = TargetShape.Sphere,
        Range = range,
        MaxTargets = maxTargets,
        Order = TargetOrder.Nearest,
    };
}

/// <summary>
/// Finds the beings an ability affects. Every ability and the AI use this instead of their own physics queries, so
/// they all agree on who can be targeted: alive, targetable (LivingBeing.Targetable), not the caster, counted once
/// however many colliders it has, and allowed by the ability (Ability.CanAffect).
/// </summary>
public static class Targeting
{
    private static readonly Collider[] overlapBuffer = new Collider[256];
    private static readonly RaycastHit[] rayBuffer = new RaycastHit[32];
    private static readonly HashSet<LivingBeing> seen = new();
    private static readonly List<LivingBeing> candidates = new();

    private static int livingBeingMask = -1;
    /// <summary>
    /// The layers living beings are on, for queries that only look for beings (AI). Guards, villagers and cottages are
    /// on the Minion layer, with the rest of the players' side.
    /// </summary>
    public static int LivingBeingMask
    {
        get
        {
            if (livingBeingMask == -1) livingBeingMask = LayerMask.GetMask("Player", "Minion", "Enemy");
            return livingBeingMask;
        }
    }

    /// <summary>Fills <paramref name="results"/> with the beings the query finds that the ability can affect, in the query's order.</summary>
    /// <param name="ability">The ability whose CanAffect decides; null accepts every living being.</param>
    public static void Find(LivingBeing caster, Ability ability, in TargetQuery query, List<LivingBeing> results)
    {
        results.Clear();
        if (query.Shared && TryTakePinned(caster, ability, results)) return;

        int count = Overlap(query);
        seen.Clear();
        candidates.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider collider = overlapBuffer[i];
            if (collider == null || !collider.TryGetComponent(out LivingBeing being)) continue;
            if (being == caster || being.Dead || !being.Targetable || !seen.Add(being)) continue;
            if (ability != null && caster != null && !ability.CanAffect(caster, being)) continue;
            if (query.Shape == TargetShape.Cone && !WithinCone(query, being)) continue;
            if (query.RequireLineOfSight && !HasLineOfSight(query.Origin, being, caster, query.SeesPastBeings)) continue;
            candidates.Add(being);
        }

        Order(candidates, query);
        int max = query.MaxTargets > 0 ? Mathf.Min(query.MaxTargets, candidates.Count) : candidates.Count;
        for (int i = 0; i < max; i++) results.Add(candidates[i]);
        candidates.Clear();

        if (query.Shared) Record(results);
    }

    /// <summary>
    /// The one check for something an ability object touched (a projectile, aura or beam hitting a collider): whether it
    /// is a being the ability can affect. False for anything that isn't a being, the caster, the dead and the unaffected.
    /// </summary>
    /// <param name="allowSelf">Whether the caster itself counts (e.g. an aura around it); then the ability's filter decides.</param>
    public static bool TryResolveHit(Collider hit, LivingBeing caster, Ability ability, out LivingBeing target, bool allowSelf = false)
    {
        target = null;
        return hit != null && TryResolveHit(hit.gameObject, caster, ability, out target, allowSelf);
    }

    /// <summary>The same check for a touched GameObject (e.g. a beam particle's collision).</summary>
    public static bool TryResolveHit(GameObject hit, LivingBeing caster, Ability ability, out LivingBeing target, bool allowSelf = false)
    {
        target = null;
        if (hit == null || caster == null || !hit.TryGetComponent(out LivingBeing being)) return false;
        if (being == caster && !allowSelf) return false;
        if (ability != null && !ability.CanAffect(caster, being)) return false;
        target = being;
        return true;
    }

    /// <summary>
    /// Whether the target can be seen from <paramref name="from"/>: true unless every line to its centre, top and sides is
    /// blocked by another collider. Triggers, the viewer's own colliders and the target's colliders don't block,
    /// nor do other beings with <paramref name="pastBeings"/>.
    /// </summary>
    public static bool HasLineOfSight(Vector3 from, LivingBeing target, LivingBeing viewer, bool pastBeings = false)
    {
        Collider body = target.GetComponent<Collider>();
        Bounds bounds = body != null ? body.bounds : new Bounds(target.transform.position, Vector3.one);
        Vector3 centre = bounds.center;
        Vector3 side = Vector3.Cross(Vector3.up, centre - from);
        side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.right;

        if (RayReaches(from, centre, target, viewer, pastBeings)) return true;
        if (RayReaches(from, centre + Vector3.up * bounds.extents.y * .8f, target, viewer, pastBeings)) return true;
        if (RayReaches(from, centre + side * bounds.extents.x * .8f, target, viewer, pastBeings)) return true;
        return RayReaches(from, centre - side * bounds.extents.x * .8f, target, viewer, pastBeings);
    }

    /// <summary>
    /// The nearest being in sight of <paramref name="source"/> that the ability is meant for: hostile for an attack, an ally
    /// for support. For what aims by itself on someone's behalf; <paramref name="source"/> itself never counts.
    /// </summary>
    public static LivingBeing NearestIntended(LivingBeing caster, Ability ability, LivingBeing source, Vector3 from)
    {
        const float LeastRange = 15f; // so that short-ranged abilities at least face the right way
        Find(caster, ability, TargetQuery.Sphere(from, Mathf.Max(LeastRange, ability.Range)), intended);
        Relation wanted = ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget ? Relation.Ally : Relation.Hostile;
        foreach (LivingBeing being in intended)
            if (being != source && Relationships.Between(caster, being) == wanted && HasLineOfSight(from, being, source)) return being;
        return null;
    }
    private static readonly List<LivingBeing> intended = new();

    /// <summary>
    /// The ground under (or a little over) a point, whatever stands there; the point itself if there is none within reach.
    /// </summary>
    public static Vector3 GroundAt(Vector3 point)
    {
        const float Above = 3f, Below = 30f; // from above, so it also finds a slope that rises over the point
        int mask = LayerMask.GetMask("Default", "Map", "AbilityIgnore");
        return Physics.Raycast(point + Vector3.up * Above, Vector3.down, out RaycastHit hit, Above + Below, mask, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }

    private static bool RayReaches(Vector3 from, Vector3 point, LivingBeing target, LivingBeing viewer, bool pastBeings)
    {
        Vector3 toPoint = point - from;
        float distance = toPoint.magnitude;
        if (distance < 0.01f) return true;

        int hits = Physics.RaycastNonAlloc(from, toPoint / distance, rayBuffer, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            LivingBeing owner = rayBuffer[i].collider.GetComponentInParent<LivingBeing>();
            if (owner != null && (pastBeings || owner == target || owner == viewer)) continue;
            return false; // something else is in the way
        }
        return true;
    }

    private static int Overlap(in TargetQuery query)
    {
        Vector3 direction = query.Direction.sqrMagnitude > 0.0001f ? query.Direction.normalized : Vector3.forward;
        switch (query.Shape)
        {
            case TargetShape.Box:
                {
                    float halfLength = Mathf.Max(0f, query.Range) * .5f;
                    Vector3 centre = query.Origin + direction * halfLength;
                    Vector3 halfExtents = new(Mathf.Max(0f, query.Radius), Mathf.Max(0f, query.Radius), halfLength);
                    return Physics.OverlapBoxNonAlloc(centre, halfExtents, overlapBuffer, Quaternion.LookRotation(direction), Physics.DefaultRaycastLayers);
                }
            case TargetShape.Line:
                return Physics.OverlapCapsuleNonAlloc(query.Origin, query.Origin + direction * Mathf.Max(0f, query.Range), Mathf.Max(0.01f, query.Radius), overlapBuffer, Physics.DefaultRaycastLayers);
            default: // Sphere and Cone
                return Physics.OverlapSphereNonAlloc(query.Origin, Mathf.Max(0f, query.Range), overlapBuffer, Physics.DefaultRaycastLayers);
        }
    }

    private static bool WithinCone(in TargetQuery query, LivingBeing being)
    {
        Vector3 toTarget = Vector3.ProjectOnPlane(being.transform.position - query.Origin, Vector3.up);
        if (toTarget.magnitude <= .2f) return true; // point blank counts as in front
        Vector3 facing = Vector3.ProjectOnPlane(query.Direction, Vector3.up);
        return Vector3.Angle(facing, toTarget) <= query.Angle * .5f;
    }

    private static float FlatAngle(Vector3 a, Vector3 b) => Vector3.Angle(Vector3.ProjectOnPlane(a, Vector3.up), Vector3.ProjectOnPlane(b, Vector3.up));

    private static void Order(List<LivingBeing> beings, in TargetQuery query)
    {
        if (beings.Count < 2) return;
        Vector3 origin = query.Origin;
        Vector3 direction = query.Direction;
        switch (query.Order)
        {
            case TargetOrder.Nearest:
                beings.Sort((a, b) => (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));
                break;
            case TargetOrder.MostCentral:
                // Heights aside: aims are level, so counting them would put whoever is farthest away first.
                beings.Sort((a, b) => FlatAngle(direction, a.transform.position - origin).CompareTo(FlatAngle(direction, b.transform.position - origin)));
                break;
            case TargetOrder.LowestPoolShare:
                AttributeType pool = query.Pool;
                beings.Sort((a, b) => a.GetPoolShare(pool).CompareTo(b.GetPoolShare(pool)));
                break;
            case TargetOrder.Random:
                for (int i = beings.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (beings[i], beings[j]) = (beings[j], beings[i]);
                }
                break;
        }
    }

    #region Shared targets of a cast
    // While a cast runs (AbilityHandler.PerformCast), the first query marked Shared is recorded on the caster's owner,
    // or answered with the owner's targets when another machine replays the cast. Only the first one: an ability that
    // triggers a further ability (e.g. a teleport's arrival strike) lets that one look for its own targets.
    private static int castDepth;
    private static List<LivingBeing> pinnedTargets;
    private static bool sharedQueryDone;
    private static List<LivingBeing> recordedTargets;

    /// <param name="pinned">The targets the caster's owner chose (a replay), or null to choose them on this machine.</param>
    /// <param name="record">Receives the targets this machine chooses, or null.</param>
    public static void BeginCast(List<LivingBeing> pinned, List<LivingBeing> record)
    {
        castDepth++;
        if (castDepth > 1) return;
        pinnedTargets = pinned;
        recordedTargets = record;
        recordedTargets?.Clear();
        sharedQueryDone = false;
    }

    /// <summary>Ends a cast. Returns whether it ran a shared query, i.e. whether its targets were recorded.</summary>
    public static bool EndCast()
    {
        castDepth = Mathf.Max(0, castDepth - 1);
        if (castDepth > 0) return false;
        bool shared = sharedQueryDone;
        pinnedTargets = null;
        recordedTargets = null;
        sharedQueryDone = false;
        return shared;
    }

    /// <summary>
    /// For a cast that picks its targets some other way than with a Shared query: shares the owner's
    /// <paramref name="targets"/>, or replaces them by the owner's when this machine replays the cast.
    /// </summary>
    public static void Share(LivingBeing caster, Ability ability, List<LivingBeing> targets)
    {
        if (castDepth == 1 && !sharedQueryDone && pinnedTargets != null) targets.Clear();
        if (!TryTakePinned(caster, ability, targets)) Record(targets);
    }

    private static bool TryTakePinned(LivingBeing caster, Ability ability, List<LivingBeing> results)
    {
        if (castDepth != 1 || sharedQueryDone || pinnedTargets == null) return false;
        sharedQueryDone = true;
        foreach (LivingBeing being in pinnedTargets)
        {
            if (being == null || being == caster || being.Dead) continue;
            if (ability != null && caster != null && !ability.CanAffect(caster, being)) continue;
            results.Add(being);
        }
        return true;
    }

    private static void Record(List<LivingBeing> results)
    {
        if (castDepth != 1 || sharedQueryDone) return;
        sharedQueryDone = true;
        recordedTargets?.AddRange(results);
    }
    #endregion
}
