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

    #region Guards keeping watch
    private GuardStats guard; // null unless this creature is a guard
    private Vector3 watchSpot; // where a guard keeping watch is heading or standing: its post, or a spot near it
    private float nextPatrolTime;
    private bool atWatchSpot;
    private const float WatchArrivalDistance = 1f;
    private const float PatrolSpotSearch = 2f;
    #endregion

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
        if (guard != null) watchSpot = guard.Post;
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
        if (stateHandler.Order.Kind == MinionOrderKind.Attack && IsAlive(stateHandler.Order.Target))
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
        candidateWeights.Clear();
        foreach (LivingBeing being in candidates)
        {
            float distance = Vector3.Distance(transform.position, being.transform.position);
            float weight = proximityFalloff / (proximityFalloff + distance); // 1 when touching, half at proximityFalloff metres
            if (being.CharacterTag == CharacterTag.Minion) weight *= minionTargetWeight;
            if (being == current) weight *= currentTargetStickiness;
            candidateWeights.Add((being, weight));
            totalWeight += weight;
        }

        float roll = Random.value * totalWeight;
        foreach ((LivingBeing being, float weight) in candidateWeights)
        {
            roll -= weight;
            if (roll <= 0f) return being;
        }
        return candidateWeights[candidateWeights.Count - 1].being;
    }

    private bool IsValidHostile(LivingBeing being, float range)
    {
        if (!IsAlive(being) || being == stateHandler.livingBeing) return false;
        // Who is hostile comes from Relationships, so charm and madness starting or ending is picked up straight away.
        if (Relationships.Between(stateHandler.livingBeing, being) != Relation.Hostile) return false;
        // A guard keeping watch fights only what comes into its village.
        if (guard != null && !guard.MayFight(being)) return false;
        return (being.transform.position - transform.position).sqrMagnitude <= range * range;
    }

    private static bool IsAlive(LivingBeing being)
    {
        return being != null && !being.Dead;
    }

    public bool CheckVisionBlocked(LivingBeing target, float angleOffset = 0)
    {
        bool blocked = NavMesh.Raycast(stateHandler.navAgent.transform.position, target.transform.position, out NavMeshHit hit, NavMesh.AllAreas);

        return blocked;

    }

    public override AIState RunCurrentState()
    {
        if (canSeeTarget)
        {
            TickManager.Cancel(supportTick);
            return chaseState;
        }
        // Minions, and guards going with a player, follow their player and support them.
        else if (stateHandler.charType == CharacterTag.Minion || guard != null && guard.FollowedPlayer != null)
        {
            stateHandler.SetTarget(stateHandler.playerStats);
            GoToPlayer();
            // The support loop takes a step straight away, then repeats every SupportInterval.
            if (!TickManager.IsScheduled(supportTick))
                TickManager.Schedule(supportTick, SupportTick());

            return this;
        }
        else if (guard != null)
        {
            TickManager.Cancel(supportTick);
            KeepWatch();
            return this;
        }
        else return this;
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
        return friendlies[Random.Range(0, friendlies.Count)];
    }
    private readonly List<LivingBeing> friendlies = new();

    public void GoToPlayer()
    {
        if (stateHandler.StuckInAbilityAnimation || player == null) return;
        float sqrDistance = (player.transform.position - transform.position).sqrMagnitude;
        float followDistance = stateHandler.navAgent.stoppingDistance + playerFollowRadius;
        float abilityRange = chaseState.SelectedAbilityAttackRange;
        if (sqrDistance >= followDistance * followDistance || sqrDistance >= abilityRange * abilityRange)
        {

            stateHandler.navAgent.SetDestination(player.transform.position);

            stateHandler.anim.ChangeAnimation("Run", .2f);

        }
        else
        {

            stateHandler.navAgent.ResetPath();

            stateHandler.anim.ChangeAnimation("Idle", .2f);

        }
    }

    /// <summary>
    /// A guard keeping watch goes back to its post. While its village is safe it wanders around the post, waiting a
    /// while at each spot; under attack it holds the post, and its sight (and MayFight) brings the fight to it.
    /// </summary>
    private void KeepWatch()
    {
        if (stateHandler.StuckInAbilityAnimation) return;
        BalanceSettings_SO balance = BalanceSettings_SO.Current;
        if (guard.OnDuty) watchSpot = guard.Post;
        else if (atWatchSpot && Time.time >= nextPatrolTime) watchSpot = PatrolSpot(guard.Post, balance.GuardPatrolRadius);

        Vector3 offset = watchSpot - transform.position;
        offset.y = 0f;
        float arrival = Mathf.Max(WatchArrivalDistance, stateHandler.navAgent.stoppingDistance);
        if (offset.sqrMagnitude > arrival * arrival)
        {
            atWatchSpot = false;
            stateHandler.navAgent.SetDestination(watchSpot);
            stateHandler.anim.ChangeAnimation("Run", .2f);
            return;
        }

        if (!atWatchSpot)
        {
            atWatchSpot = true;
            nextPatrolTime = Time.time + balance.GuardPatrolPause();
            stateHandler.navAgent.ResetPath();
        }
        stateHandler.anim.ChangeAnimation("Idle", .2f);
    }

    // A random spot on the NavMesh within radius of the post; the post itself if there is none.
    private static Vector3 PatrolSpot(Vector3 post, float radius)
    {
        if (radius <= 0f) return post;
        Vector2 offset = Random.insideUnitCircle * radius;
        Vector3 spot = post + new Vector3(offset.x, 0f, offset.y);
        return NavMesh.SamplePosition(spot, out NavMeshHit hit, PatrolSpotSearch, NavMesh.AllAreas) ? hit.position : post;
    }
}
