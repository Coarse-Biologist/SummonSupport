using UnityEngine;
using UnityEngine.AI;

/// <summary>How a creature moves once its target is within its ability's reach.</summary>
public enum ChaseMovement
{
    /// <summary>It stands and attacks.</summary>
    Chase,
    /// <summary>It circles its target at its ability's reach, now one way, now the other, attacking as it goes.</summary>
    Strafe,
}

/// <summary>
/// A creature fighting its target: it closes in until its chosen ability reaches, and attacks every AttackInterval.
/// Creatures stand while they attack; one set to strafe (bosses, see BossStats) circles its target instead, and one set
/// to dodge sidesteps hostile projectiles and telegraphed attacks coming at it (balance settings: Bosses). A creature
/// that heals in pools (AIPoolHealState) breaks off to do so when hurt.
/// </summary>
public class AIChaseState : AIState
{
    #region Class variables
    private AIStateHandler stateHandler;
    private AIPeacefulState peaceState;
    private CreatureAbilityHandler abilityHandler;
    private Rigidbody rb;
    private LivingBeing livingBeing;
    [SerializeField] GameObject rotationObject;
    private System.Func<float> attackTick;
    public float SelectedAbilityAttackRange { private set; get; } = 20f;
    /// <summary>Seconds between attacks, before the creature's attack speed.</summary>
    public float AttackInterval { get; private set; } = 1f;
    private float AttackDelay => AttackInterval / Mathf.Max(0.1f, livingBeing.movementScript.AttackSpeed);
    public ChaseMovement Movement { get; private set; } = ChaseMovement.Chase;
    /// <summary>Whether it sidesteps hostile projectiles and telegraphed attacks coming at it.</summary>
    public bool Dodges { get; private set; }
    #endregion

    #region Strafing and dodging
    private const float StrafeTurnSpeed = 540f; // degrees per second it turns to face its target while strafing
    private const float StrafeSpotSearch = 2f;
    private const float DodgeSpotSearch = 1.5f;
    private BossStats boss; // null unless this creature is a boss, which stays in its arena
    private AIPoolHealState poolHealState;
    private Collider body;
    private int strafeSide = 1;
    private float strafeSwitchTime;
    private bool strafing;
    private float dodgingUntil;
    private float nextDodgeTime;
    private readonly object dodgeSpeed = new(); // the source of a dodge's burst of speed
    private System.Func<float> dodgeTick;
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;
    #endregion

    void Awake()
    {
        attackTick = AttackTick;
        dodgeTick = DodgeTick;
    }

    void OnEnable()
    {
        if (Dodges && NetworkSession.IsAuthority) TickManager.Schedule(dodgeTick, Balance.DodgeCheckInterval);
    }

    void OnDisable()
    {
        EndAttackRoutine();
        TickManager.Cancel(dodgeTick);
        SetStrafing(false);
    }

    void Start()
    {
        stateHandler = gameObject.GetComponent<AIStateHandler>();
        peaceState = gameObject.GetComponent<AIPeacefulState>();

        rb = gameObject.GetComponent<Rigidbody>();
        livingBeing = GetComponent<LivingBeing>();

        abilityHandler = GetComponent<CreatureAbilityHandler>();
        boss = GetComponent<BossStats>();
        poolHealState = GetComponent<AIPoolHealState>();
        body = GetComponent<Collider>();
    }

    /// <summary>
    /// How it fights: standing or strafing once in reach, whether it dodges, and the seconds between its attacks (a boss
    /// sets these for each stage of its fight).
    /// </summary>
    public void SetStyle(ChaseMovement movement, bool dodges, float attackInterval)
    {
        Movement = movement;
        AttackInterval = Mathf.Max(0.1f, attackInterval);
        if (movement != ChaseMovement.Strafe) SetStrafing(false);
        if (dodges == Dodges) return;
        Dodges = dodges;
        if (dodges && isActiveAndEnabled && NetworkSession.IsAuthority) TickManager.Schedule(dodgeTick, Balance.DodgeCheckInterval);
        else if (!dodges) TickManager.Cancel(dodgeTick);
    }

    public override AIState RunCurrentState()
    {
        // Hurt, it may break off to heal in a pool of its element (it keeps attacking whatever comes in reach).
        if (poolHealState != null && poolHealState.WantsToHeal())
        {
            SetStrafing(false);
            return poolHealState;
        }

        // The dead are no longer worth chasing. A commanded target is already in stateHandler.target
        // (see AIStateHandler.SetOrder and AIPeacefulState.CheckTargetInRange).
        // Nor is a target it picked itself that turned invisible (light buff).
        if (stateHandler.target != null && (stateHandler.target.Dead || IsInvisible(stateHandler.target) && !IsCommandedTarget(stateHandler.target)))
            stateHandler.SetTarget(null);

        if (stateHandler.target != null) // still has a target?
        {
            if (peaceState.FieldOfViewCheck() == true) //is target visible?
            {
                ChaseVisibleTarget(stateHandler.target);
            }
            else
            {
                EndAttackRoutine();
                SetStrafing(false);
                // A commanded target that is not in sight yet is followed to where it is now; the last-seen
                // location is only meaningful for targets the creature picked itself.
                bool commanded = IsCommandedTarget(stateHandler.target);
                if (!commanded && ReachedLastSeen())
                {
                    // Not there any more: it goes back to its player, its post, its path or its march.
                    peaceState.ForgetTarget();
                    IdleAndResetPath();
                    return peaceState;
                }
                Chase(commanded ? stateHandler.target.transform.position : stateHandler.lastSeenLoc, null);
            }
            return this;
        }
        else
        {
            EndAttackRoutine();
            SetStrafing(false);
            return peaceState;
        }
    }

    private bool ReachedLastSeen()
    {
        Vector3 offset = stateHandler.lastSeenLoc - transform.position;
        offset.y = 0f;
        float arrival = Mathf.Max(LastSeenArrivalDistance, stateHandler.navAgent.stoppingDistance);
        return offset.sqrMagnitude <= arrival * arrival;
    }
    private const float LastSeenArrivalDistance = 1.5f;

    private bool IsCommandedTarget(LivingBeing being)
    {
        return stateHandler.Order.Kind == MinionOrderKind.Attack && stateHandler.Order.Target == being;
    }

    /// <summary>
    /// Moves towards a target that is in sight until it is within the selected ability's range, and keeps the attack
    /// loop running.
    /// </summary>
    public void ChaseVisibleTarget(LivingBeing target)
    {
        Chase(target.transform.position, stateHandler.DistanceTo(target));
        if (!TickManager.IsScheduled(attackTick))
            StartAttackRoutine();
    }

    // The attack loop attacks straight away, then every AttackInterval until the target is gone or it is ended.
    private void StartAttackRoutine()
    {
        if (stateHandler.target == null) return;
        stateHandler.anim.ChangeAnimation("Idle", .2f);
        float next = AttackTick();
        if (next >= 0f) TickManager.Schedule(attackTick, next);
    }

    public void EndAttackRoutine()
    {
        TickManager.Cancel(attackTick);
    }

    /// <param name="targetLoc">Where to go: the target, or where it was last seen.</param>
    /// <param name="distanceToVisibleTarget">For a visible target, the distance to the edge of its body
    /// (AIStateHandler.DistanceTo): it is only approached until it is within the selected ability's range.
    /// Null for a last-seen location, which is walked all the way to, so the target can be found again.</param>
    private void Chase(Vector3 targetLoc, float? distanceToVisibleTarget)
    {
        if (!stateHandler.StuckInAbilityAnimation && Time.time >= dodgingUntil)
        {
            float sqrDistance = (targetLoc - transform.position).sqrMagnitude;
            float stoppingDistance = stateHandler.navAgent.stoppingDistance;
            bool inAbilityRange = distanceToVisibleTarget.HasValue && distanceToVisibleTarget.Value <= SelectedAbilityAttackRange;
            if (inAbilityRange && Movement == ChaseMovement.Strafe) // in reach: circle the target
            {
                Strafe(stateHandler.target);
            }
            else if (inAbilityRange || sqrDistance <= stoppingDistance * stoppingDistance) // close enough: stop here
            {
                SetStrafing(false);
                IdleAndResetPath();
            }
            else // still too far
            {
                if (Random.value < stateHandler.livingBeing.SE_Handler.GetStatusEffectValue(StatusEffectType.Slipping) * Balance.SlippingSlideChancePerStack)
                {
                    SetDestinationandAnimation(transform.position + transform.forward * 2); // if slipping, just keep trying to move forward to simulate slipping
                }
                else SetDestinationandAnimation(targetLoc);
                SetStrafing(false);
            }
        }
    }
    private void SetDestinationandAnimation(Vector3 targetLoc)
    {
        if (livingBeing.SE_Handler.HasStatusEffect(StatusEffectType.Blinded))
        {
            float stray = Balance.BlindedStrayDistance;
            targetLoc = new Vector3(targetLoc.x + Random.Range(-stray, stray), targetLoc.y, targetLoc.z + Random.Range(-stray, stray));
        }
        stateHandler.navAgent.SetDestination(targetLoc);


        stateHandler.AnimateRun();

    }
    private void IdleAndResetPath()
    {
        if (stateHandler.navAgent.path != null) stateHandler.navAgent.ResetPath();

        stateHandler.anim.ChangeAnimation("Idle", .2f);

    }

    // One step of the attack loop. Returns -1 (stop) once the attacker is dead or the target is gone.
    private float AttackTick()
    {
        if (stateHandler.Dead || stateHandler.target == null || stateHandler.target.Dead) return -1f;
        if (!livingBeing.SE_Handler.CanAct) return AttackDelay; // frozen or stunned: waits it out

        Ability ability = stateHandler.abilityHandler.GetAbilityForTarget(stateHandler.target);
        if (ability != null)
        {
            SetAbilityRange(AIStateHandler.ReachOf(ability));

            if (stateHandler.DistanceTo(stateHandler.target) < SelectedAbilityAttackRange || ability is AuraAbility)
            {
                if (ability is MeleeAbility) stateHandler.anim.ChangeToMelee();
                else if (ability is ProjectileAbility) stateHandler.anim.ChangeAnimation("Projectile");
                else stateHandler.anim.ChangeAnimation("SpecialAbility");

                abilityHandler.UseAbility(stateHandler.target, ability);
            }
        }
        return AttackDelay;
    }

    public void SetAbilityRange(float range)
    {
        SelectedAbilityAttackRange = range;
    }

    #region Strafing
    // A step round the target, at most its ability's reach away, turning round now and then or where it cannot go on.
    private void Strafe(LivingBeing target)
    {
        if (Time.time >= strafeSwitchTime)
        {
            strafeSide = Random.value < 0.5f ? -1 : 1;
            strafeSwitchTime = Time.time + Balance.StrafeSwitchSeconds();
        }
        Vector3 center = target.transform.position;
        Vector3 offset = transform.position - center;
        offset.y = 0f;
        if (offset.sqrMagnitude < 0.01f) offset = -target.transform.forward;
        float distance = Mathf.Min(SelectedAbilityAttackRange * 0.9f, Mathf.Max(Balance.StrafeMinDistance, SelectedAbilityAttackRange * Balance.StrafeRangeShare));

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Vector3 next = center + Quaternion.Euler(0f, Balance.StrafeStepDegrees * strafeSide, 0f) * offset.normalized * distance;
            if (TryReach(next, StrafeSpotSearch, out Vector3 spot))
            {
                SetStrafing(true);
                SetDestinationandAnimation(spot);
                return;
            }
            strafeSide = -strafeSide; // a wall or the arena's edge: the other way round
            strafeSwitchTime = Time.time + Balance.StrafeSwitchSeconds();
        }
        SetStrafing(false);
        IdleAndResetPath();
    }

    // Strafing, it faces its target rather than the way it walks.
    private void SetStrafing(bool on)
    {
        if (on == strafing || stateHandler == null || stateHandler.navAgent == null) return;
        strafing = on;
        stateHandler.navAgent.updateRotation = !on;
    }

    void Update()
    {
        if (!strafing || stateHandler.target == null || !livingBeing.SE_Handler.CanAct) return;
        Vector3 toTarget = stateHandler.target.transform.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toTarget), StrafeTurnSpeed * Time.deltaTime);
    }

    // A walkable spot near a point that it can walk straight to, and that a boss may go to (its arena).
    private bool TryReach(Vector3 point, float search, out Vector3 spot)
    {
        spot = point;
        if (boss != null && !boss.InArena(point)) return false;
        if (!NavMesh.SamplePosition(point, out NavMeshHit hit, search, NavMesh.AllAreas)) return false;
        if (NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas)) return false;
        spot = hit.position;
        return true;
    }
    #endregion

    #region Dodging
    // Looks for hostile projectiles and telegraphed attacks about to hit it, and now and then sidesteps one.
    private float DodgeTick()
    {
        if (!Dodges) return -1f;
        float interval = Balance.DodgeCheckInterval;
        if (stateHandler == null || stateHandler.Dead || stateHandler.target == null || Time.time < nextDodgeTime) return interval;
        if (stateHandler.StuckInAbilityAnimation || !stateHandler.navAgent.enabled || stateHandler.navAgent.speed == 0) return interval;
        if (!FindThreat(out Vector3 away, out string threat)) return interval;

        nextDodgeTime = Time.time + Balance.DodgeCooldown; // one roll per threat, not one per check
        if (Random.value < Balance.DodgeChance) Dodge(away, threat);
        return interval;
    }

    private float BodyRadius => body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : stateHandler.navAgent.radius;

    private bool FindThreat(out Vector3 away, out string threat)
    {
        Vector3 position = transform.position;
        float reach = BodyRadius + Balance.DodgeMargin;
        foreach (Projectile projectile in Projectile.Flying)
        {
            if (!IsHostile(projectile.Caster)) continue;
            Vector3 velocity = projectile.Velocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude < 0.01f) continue;
            Vector3 from = projectile.transform.position;
            Vector3 offset = position - from;
            offset.y = 0f;
            float time = Vector3.Dot(offset, velocity) / velocity.sqrMagnitude; // when it passes closest
            if (time < 0f || time > Balance.DodgeLookAhead) continue;
            Vector3 miss = offset - velocity * time;
            if (miss.sqrMagnitude > reach * reach) continue;
            // Out of its line, to the side it would pass on (either side if dead on).
            away = miss.sqrMagnitude > 0.01f ? miss.normalized : Vector3.Cross(Vector3.up, velocity.normalized) * (Random.value < 0.5f ? -1f : 1f);
            threat = $"a {projectile.ability?.Name ?? "projectile"}";
            return true;
        }
        foreach (TelegraphIndicator telegraph in TelegraphIndicator.Active)
        {
            if (!IsHostile(telegraph.Caster) || !telegraph.Covers(position, BodyRadius)) continue;
            away = telegraph.WayOut(position);
            threat = $"a telegraphed {telegraph.AbilityName}";
            return true;
        }
        away = Vector3.zero;
        threat = null;
        return false;
    }

    private static bool IsInvisible(LivingBeing being) => being.SE_Handler != null && being.SE_Handler.Invisible;

    private bool IsHostile(LivingBeing other) => other != null && !other.Dead && Relationships.Between(livingBeing, other) == Relation.Hostile;

    // A quick sidestep: the way out, or failing that to either side of it, with a burst of speed.
    private void Dodge(Vector3 away, string threat)
    {
        Vector3 side = Vector3.Cross(Vector3.up, away);
        foreach (Vector3 direction in new[] { away, (away + side).normalized, (away - side).normalized })
        {
            if (!TryReach(transform.position + direction * Balance.DodgeDistance, DodgeSpotSearch, out Vector3 spot)) continue;
            dodgingUntil = Time.time + Balance.DodgeSeconds;
            livingBeing.Modifiers.RemoveSource(dodgeSpeed);
            livingBeing.Modifiers.Add(StatKey.Movement(MovementAttributes.MovementSpeed), livingBeing.movementScript.MovementSpeed * (Balance.DodgeSpeedScale - 1f), dodgeSpeed, Balance.DodgeSeconds);
            stateHandler.navAgent.SetDestination(spot);
            stateHandler.navAgent.velocity = direction * stateHandler.navAgent.speed; // off at once, not after speeding up
            stateHandler.AnimateRun();
            Debug.Log($"[AI] {livingBeing.Name} dodges {threat}.");
            return;
        }
    }
    #endregion

}




