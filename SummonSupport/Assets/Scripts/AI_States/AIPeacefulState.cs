using UnityEngine;
using System.Collections.Generic;
using UnityEngine.AI;


public class AIPeacefulState : AIState
{
    private const float FOVCheckInterval = .5f;
    private System.Func<float> fovTick;
    private bool canSeeTarget;
    private AIStateHandler stateHandler;
    private AIChaseState chaseState;
    private GameObject player => stateHandler != null ? stateHandler.player : null;
    private Rigidbody rb;
    #region Support ability use handling
    private const float SupportInterval = 5f;
    private System.Func<float> supportTick;
    private LivingBeing peaceStateTarget;
    [field: SerializeField] private float playerFollowRadius = 2f;
    private const float FollowCloseEnough = 2f; // metres: nearer than this to the one it follows, it never walks on
    #endregion
    #region Hostile target selection
    [SerializeField] private float minionTargetWeight = 1.5f; // how many times as likely a minion is to be picked as a player
    [SerializeField] private float proximityFalloff = 8f; // a target this many metres away is half as likely as one right next to us
    [SerializeField] private float retargetInterval = 5f; // seconds a creature sticks with its target before reconsidering
    [SerializeField] private float currentTargetStickiness = 3f; // extra weight the current target gets when reconsidering
    private LivingBeing hostileTarget;
    private float nextRetargetTime;
    private readonly List<LivingBeing> candidates = new();
    private readonly List<(LivingBeing being, float weight)> candidateWeights = new();
    // Shared by every creature: target searches run one at a time on the main thread. Grows when a search fills it.
    private static Collider[] overlapBuffer = new Collider[128];
    #endregion

    #region Guards keeping watch, villagers going about their day
    private GuardStats guard; // null unless this creature is a guard
    private VillagerStats villager; // null unless this creature is a villager
    private AIFleeState fleeState; // a villager's
    private BossStats boss; // null unless this creature is a boss, which waits in its arena
    private Vector3 strollSpot; // where a guard or villager is heading or standing: its post or home, or a spot near it
    private float nextStrollTime;
    private bool atStrollSpot;
    private const float StrollArrivalDistance = 1f;
    private const float StrollSpotSearch = 2f;
    #endregion

    #region Creatures roaming a path
    private Vector3[] route; // an enemy's, set where it roams: a path's centre line (see RoamAlong); null otherwise
    private int routeIndex = -1; // the route point it strolls about now; -1 until it starts
    private int routeStride = 1; // the most route points it moves on by between pauses
    private const float RouteSpread = 3f; // how far from the route's centre line it strolls, in metres
    #endregion

    #region Creatures marching on a village
    private Vector3? marchGoal; // where a storm creature is headed (see MarchOn); null: nowhere
    private const float MarchArrivalDistance = 6f;
    #endregion

    /// <summary>Whether a hostile is in sight right now (checked twice a second).</summary>
    public bool SeesHostile => canSeeTarget;

    private bool started;

    void Awake()
    {
        fovTick = FOVTick;
        supportTick = SupportTick;
    }

    void Start()
    {
        if (!NetworkSession.IsAuthority)
        {
            enabled = false;
            return;
        }
        stateHandler = gameObject.GetComponent<AIStateHandler>();
        chaseState = gameObject.GetComponent<AIChaseState>();
        rb = GetComponent<Rigidbody>();
        guard = GetComponent<GuardStats>();
        villager = GetComponent<VillagerStats>();
        fleeState = GetComponent<AIFleeState>();
        boss = GetComponent<BossStats>();
        if (guard != null) strollSpot = guard.Post;
        else if (villager != null) strollSpot = villager.HomeSpot;
        started = true;
        TickManager.Schedule(fovTick, FOVCheckInterval);
    }

    void OnEnable()
    {
        if (started) TickManager.Schedule(fovTick, FOVCheckInterval);
    }

    void OnDisable()
    {
        TickManager.Cancel(fovTick);
        TickManager.Cancel(supportTick);
    }

    private float FOVTick()
    {
        FieldOfViewCheck();
        return FOVCheckInterval;
    }

    public bool FieldOfViewCheck()
    {
        peaceStateTarget = CheckTargetInRange();
        if (peaceStateTarget != null && !CheckVisionBlocked(peaceStateTarget))
        {
            stateHandler.lastSeenLoc = peaceStateTarget.transform.position;
            canSeeTarget = true;
            return true;
        }
        else
        {
            canSeeTarget = false;
            return false;
        }
    }

    /// <summary>
    /// Picks the hostile this creature fights and makes it the state handler's target.
    /// The choice is weighted-random: closer creatures are more likely and minions are
    /// minionTargetWeight times as likely as players. A chosen target is kept for about
    /// retargetInterval seconds, and gets currentTargetStickiness extra weight when the
    /// choice is reconsidered, so small differences in distance don't cause flip-flopping.
    /// </summary>
    public LivingBeing CheckTargetInRange()
    {
        // A commanded target outranks the autonomous weighted pick.
        if (stateHandler.Order.Kind == MinionOrderKind.Attack && IsAlive(stateHandler.Order.Target) && stateHandler.Order.Target.Targetable)
        {
            hostileTarget = stateHandler.Order.Target;
            stateHandler.SetTarget(hostileTarget);
            return hostileTarget;
        }

        bool currentValid = IsValidHostile(hostileTarget, stateHandler.InterestRadius);
        if (!currentValid)
        {
            // Stop chasing a target that died, left or stopped being hostile; otherwise the chase state would keep
            // heading for where it was last seen.
            if (!ReferenceEquals(hostileTarget, null) && ReferenceEquals(stateHandler.target, hostileTarget)) stateHandler.SetTarget(null);
            hostileTarget = null;
        }
        else if (Time.time < nextRetargetTime)
        {
            stateHandler.SetTarget(hostileTarget);
            return hostileTarget;
        }

        LivingBeing chosen = ChooseWeightedTarget(hostileTarget);
        if (chosen == null) chosen = hostileTarget; // nothing visible: keep chasing the one we had
        if (chosen != null)
        {
            nextRetargetTime = Time.time + retargetInterval * Random.Range(0.75f, 1.25f); // spread re-checks out between creatures
            hostileTarget = chosen;
            stateHandler.SetTarget(chosen);
        }
        return chosen;
    }

    private LivingBeing ChooseWeightedTarget(LivingBeing current)
    {
        candidates.Clear();
        candidateWeights.Clear();
        int hits = Physics.OverlapSphereNonAlloc(transform.position, stateHandler.DetectionRadius, overlapBuffer, Targeting.LivingBeingMask);
        while (hits == overlapBuffer.Length) // full: there may be more, so search again with room for them
        {
            overlapBuffer = new Collider[overlapBuffer.Length * 2];
            hits = Physics.OverlapSphereNonAlloc(transform.position, stateHandler.DetectionRadius, overlapBuffer, Targeting.LivingBeingMask);
        }
        for (int i = 0; i < hits; i++)
        {
            Collider collider = overlapBuffer[i];
            // A creature can have several colliders (e.g. the resurrect trigger), so each counts once.
            if (collider.TryGetComponent(out LivingBeing being) && !candidates.Contains(being)
                && IsValidHostile(being, stateHandler.DetectionRadius) && !CheckVisionBlocked(being))
                candidates.Add(being);
        }
        if (candidates.Count == 0) return null;

        float totalWeight = 0f;
        foreach (LivingBeing being in candidates)
        {
            float distance = Vector3.Distance(transform.position, being.transform.position);
            float weight = proximityFalloff / (proximityFalloff + distance); // 1 when touching, half at proximityFalloff metres
            weight *= KindWeight(being) * FormulaHooks.TargetWeightScale(stateHandler.livingBeing, being);
            if (being == current) weight *= currentTargetStickiness;
            if (weight <= 0f) continue; // never picked, e.g. empty cottages when the balance settings say so
            candidateWeights.Add((being, weight));
            totalWeight += weight;
        }
        if (candidateWeights.Count == 0) return null;

        float roll = Random.value * totalWeight;
        foreach ((LivingBeing being, float weight) in candidateWeights)
        {
            roll -= weight;
            if (roll <= 0f) return being;
        }
        return candidateWeights[candidateWeights.Count - 1].being;
    }

    // How much likelier a kind of being is to be picked than a player at the same distance.
    private float KindWeight(LivingBeing being) => being switch
    {
        HouseStats house => house.TargetWeight,
        VillagerStats => BalanceSettings_SO.Current.VillagerTargetWeight,
        _ => being.CharacterTag == CharacterTag.Minion ? minionTargetWeight : 1f,
    };

    private bool IsValidHostile(LivingBeing being, float range)
    {
        if (!IsAlive(being) || !being.Targetable || being == stateHandler.livingBeing) return false;
        // Invisible beings (light buff) can't be picked.
        if (being.SE_Handler != null && being.SE_Handler.Invisible) return false;
        // Who is hostile comes from Relationships, so charm and madness starting or ending is picked up straight away.
        if (Relationships.Between(stateHandler.livingBeing, being) != Relation.Hostile) return false;
        // A guard keeping watch fights only what comes into its village.
        if (guard != null && !guard.MayFight(being)) return false;
        // A minion stays by its player, who supports it (an attack order never gets here: see CheckTargetInRange).
        if (stateHandler.livingBeing is MinionStats && !NearItsPlayer(being)) return false;
        // A boss fights only what comes into its arena.
        if (boss != null && !boss.MayFight(being)) return false;
        return (being.transform.position - transform.position).sqrMagnitude <= range * range;
    }

    private bool NearItsPlayer(LivingBeing being)
    {
        float distance = BalanceSettings_SO.Current.MinionFightDistance;
        LivingBeing leader = stateHandler.playerStats;
        return distance <= 0f || leader == null || (being.transform.position - leader.transform.position).sqrMagnitude <= distance * distance;
    }

    private static bool IsAlive(LivingBeing being)
    {
        return being != null && !being.Dead;
    }

    /// <summary>
    /// Whether something stands between this creature and the target: the NavMesh ends before the target does. A
    /// building is cut out of the NavMesh itself, so the NavMesh ending at the building's own edge does not hide it.
    /// </summary>
    public bool CheckVisionBlocked(LivingBeing target)
    {
        Vector3 from = stateHandler.navAgent.transform.position;
        if (!NavMesh.Raycast(from, target.transform.position, out NavMeshHit hit, NavMesh.AllAreas)) return false;
        float toEdge = stateHandler.DistanceTo(target);
        return Vector3.Distance(from, hit.position) < toEdge - (stateHandler.navAgent.radius + VisionEdgeTolerance);
    }
    private const float VisionEdgeTolerance = 0.5f;

    public override AIState RunCurrentState()
    {
        if (canSeeTarget)
        {
            TickManager.Cancel(supportTick);
            return villager != null ? fleeState : chaseState; // villagers never fight: they run
        }
        // Minions, hatchlings, and guards going with a player, follow their player (a hatchling its leader) and support them.
        else if (stateHandler.charType == CharacterTag.Minion || guard != null && guard.FollowedPlayer != null)
        {
            stateHandler.SetTarget(stateHandler.playerStats);
            if (player != null) Follow(player.transform);
            // The support loop takes a step straight away, then repeats every SupportInterval.
            if (!TickManager.IsScheduled(supportTick))
                TickManager.Schedule(supportTick, SupportTick());

            return this;
        }
        else if (guard != null)
        {
            TickManager.Cancel(supportTick);
            StayAbout(guard.Post, BalanceSettings_SO.Current.GuardPatrolRadius, hold: guard.OnDuty);
            return this;
        }
        else if (villager != null)
        {
            if (villager.Alarmed) return fleeState;
            villager.SetMood(VillagerMood.Calm);
            StayAbout(villager.HomeSpot, BalanceSettings_SO.Current.VillagerWanderRadius, hold: false);
            return this;
        }
        else if (boss != null)
        {
            StayAbout(boss.ArenaCenter, 0f, hold: true); // it waits at its arena's centre
            return this;
        }
        else if (route != null)
        {
            Roam();
            return this;
        }
        else if (marchGoal.HasValue)
        {
            March(marchGoal.Value);
            return this;
        }
        else return this;
    }

    /// <summary>
    /// Host: from now on, at peace, it marches on <paramref name="goal"/> (the village its storm comes for) and waits
    /// there. It fights what it sees on the way, and then marches on. Set as it is spawned (EnemySpawnHandler).
    /// </summary>
    public void MarchOn(Vector3 goal) => marchGoal = goal;

    private void March(Vector3 goal)
    {
        if (stateHandler.StuckInAbilityAnimation) return;
        Vector3 offset = goal - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude > MarchArrivalDistance * MarchArrivalDistance)
        {
            stateHandler.navAgent.SetDestination(goal);
            stateHandler.AnimateRun();
            return;
        }
        stateHandler.navAgent.ResetPath();
        stateHandler.anim.ChangeAnimation("Idle", .2f);
    }

    /// <summary>Gives up the target it picked: it is not where it was last seen. It may be picked again once it is in sight.</summary>
    public void ForgetTarget()
    {
        hostileTarget = null;
        stateHandler.SetTarget(null);
    }

    /// <summary>
    /// Host: from now on, at peace, it roams along a route (a path's centre line) instead of standing where it is: it
    /// strolls from spot to spot near the route, now farther along it, now back, pausing at each like a patrolling
    /// guard; and after a fight it goes back to the route. Set as it is spawned (EnemySpawnHandler).
    /// </summary>
    public void RoamAlong(Vector3[] points)
    {
        if (points == null || points.Length == 0) return;
        route = points;
        routeIndex = -1;
        float spacing = points.Length > 1 ? Vector3.Distance(points[0], points[1]) : 1f;
        routeStride = Mathf.Max(1, Mathf.RoundToInt(BalanceSettings_SO.Current.PathRoamStride / Mathf.Max(spacing, 0.1f)));
    }

    // One step of roaming: at a spot and done pausing there, it picks the next route point (StayAbout then strolls near it).
    private void Roam()
    {
        if (routeIndex < 0)
        {
            routeIndex = NearestRoutePoint();
            strollSpot = transform.position;
            atStrollSpot = true;
            nextStrollTime = Time.time;
        }
        if (atStrollSpot && Time.time >= nextStrollTime)
            routeIndex = Mathf.Clamp(routeIndex + Random.Range(-routeStride, routeStride + 1), 0, route.Length - 1);
        StayAbout(route[routeIndex], RouteSpread, hold: false);
    }

    private int NearestRoutePoint()
    {
        int nearest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < route.Length; i++)
        {
            float sqrDistance = (route[i] - transform.position).sqrMagnitude;
            if (sqrDistance < best)
            {
                best = sqrDistance;
                nearest = i;
            }
        }
        return nearest;
    }
    // One step of a minion's support loop: pick a friend and help it if an ability fits and reaches.
    private float SupportTick()
    {
        LivingBeing targetStats = SelectFriendlyTarget();
        stateHandler.SetTarget(targetStats);
        Ability ability = stateHandler.abilityHandler.GetAbilityForTarget(targetStats, targetStats == stateHandler.livingBeing);
        if (ability != null)
        {
            chaseState.SetAbilityRange(AIStateHandler.ReachOf(ability));
            if (stateHandler.DistanceTo(targetStats) < chaseState.SelectedAbilityAttackRange)
            {
                stateHandler.abilityHandler.UseAbility(targetStats, ability);
            }
        }
        return SupportInterval;
    }
    // A minion supports its leader and that leader's minions (itself among them); a guard its player and itself.
    private LivingBeing SelectFriendlyTarget()
    {
        friendlies.Clear();
        friendlies.Add(stateHandler.playerStats);
        if (stateHandler.livingBeing is MinionStats) friendlies.AddRange(NetworkCreature.FellowMinionsOf(stateHandler.livingBeing));
        else friendlies.Add(stateHandler.livingBeing);
        friendlies.RemoveAll(friend => !IsAlive(friend)); // support is wasted on the fallen: they need resurrecting
        return friendlies.Count > 0 ? friendlies[Random.Range(0, friendlies.Count)] : null;
    }
    private readonly List<LivingBeing> friendlies = new();

    /// <summary>
    /// One step of following a leader (a minion's or guard's player): it runs to them while they are farther than
    /// its follow distance, or out of reach of the ability it would support them with, and otherwise stands. It never
    /// walks on once within FollowCloseEnough of them, however short that ability's reach, so it doesn't crowd them.
    /// </summary>
    public void Follow(Transform leader)
    {
        if (stateHandler.StuckInAbilityAnimation || leader == null) return;
        float sqrDistance = (leader.position - transform.position).sqrMagnitude;
        float followDistance = stateHandler.navAgent.stoppingDistance + playerFollowRadius;
        float abilityRange = chaseState.SelectedAbilityAttackRange;
        bool closeEnough = sqrDistance <= FollowCloseEnough * FollowCloseEnough;
        if (!closeEnough && (sqrDistance >= followDistance * followDistance || sqrDistance >= abilityRange * abilityRange))
        {
            stateHandler.navAgent.SetDestination(leader.position);
            stateHandler.AnimateRun();
        }
        else
        {
            stateHandler.navAgent.ResetPath();
            stateHandler.anim.ChangeAnimation("Idle", .2f);
        }
    }

    /// <summary>
    /// A guard keeping watch, or a villager going about its day, stays about a spot (its post, or its cottage's door;
    /// for a creature roaming a path, the route point it is at): it walks there, and now and then on to another spot
    /// within radius of it, lingering at each (villagers VillagerWanderPause, the others GuardPatrolPause). Holding (a
    /// guard while its village is under attack), it stays at the spot itself, and its sight (and GuardStats.MayFight)
    /// brings the fight to it.
    /// </summary>
    private void StayAbout(Vector3 spot, float radius, bool hold)
    {
        if (stateHandler.StuckInAbilityAnimation) return;
        BalanceSettings_SO balance = BalanceSettings_SO.Current;
        if (hold) strollSpot = spot;
        else if (atStrollSpot && Time.time >= nextStrollTime) strollSpot = StrollSpot(spot, radius);

        Vector3 offset = strollSpot - transform.position;
        offset.y = 0f;
        float arrival = Mathf.Max(StrollArrivalDistance, stateHandler.navAgent.stoppingDistance);
        if (offset.sqrMagnitude > arrival * arrival)
        {
            atStrollSpot = false;
            stateHandler.navAgent.SetDestination(strollSpot);
            // Strolling about is walking; fleeing (AIFleeState) and chasing run.
            stateHandler.anim.ChangeToWalk(.2f);
            return;
        }

        if (!atStrollSpot)
        {
            atStrollSpot = true;
            // Villagers linger as they go about their day; guards, and creatures roaming a path, as on patrol.
            nextStrollTime = Time.time + (villager != null ? balance.VillagerWanderPause() : balance.GuardPatrolPause());
            stateHandler.navAgent.ResetPath();
        }
        stateHandler.anim.ChangeAnimation("Idle", .2f);
    }

    // A random spot on the NavMesh within radius of a spot; the spot itself if there is none.
    private static Vector3 StrollSpot(Vector3 spot, float radius)
    {
        if (radius <= 0f) return spot;
        Vector2 offset = Random.insideUnitCircle * radius;
        Vector3 near = spot + new Vector3(offset.x, 0f, offset.y);
        return NavMesh.SamplePosition(near, out NavMeshHit hit, StrollSpotSearch, NavMesh.AllAreas) ? hit.position : spot;
    }
}
