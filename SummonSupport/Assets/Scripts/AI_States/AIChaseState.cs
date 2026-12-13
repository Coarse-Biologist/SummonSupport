using UnityEngine;


public class AIChaseState : AIState
{
    #region Class variables
    private AIStateHandler stateHandler;
    private AIPeacefulState peaceState;
    private CreatureAbilityHandler abilityHandler;
    private bool targetIsInRange;
    private Rigidbody rb;
    private LivingBeing livingBeing;
    [SerializeField] GameObject rotationObject;
    private const float AttackInterval = 1f;
    private System.Func<float> attackTick;
    public float SelectedAbilityAttackRange { private set; get; } = 20f;

    #endregion

    void Awake()
    {
        attackTick = AttackTick;
    }

    void OnDisable()
    {
        EndAttackRoutine();
    }

    void Start()
    {
        stateHandler = gameObject.GetComponent<AIStateHandler>();
        peaceState = gameObject.GetComponent<AIPeacefulState>();

        rb = gameObject.GetComponent<Rigidbody>();
        livingBeing = GetComponent<LivingBeing>();

        abilityHandler = GetComponent<CreatureAbilityHandler>();
    }

    public override AIState RunCurrentState()
    {
        // The dead are no longer worth chasing. A commanded target is already in stateHandler.target
        // (see AIStateHandler.SetOrder and AIPeacefulState.CheckTargetInRange).
        if (stateHandler.target != null && stateHandler.target.Dead) stateHandler.SetTarget(null);

        if (stateHandler.target != null) // still has a target?
        {
            if (peaceState.FieldOfViewCheck() == true) //is target visible?
            {
                //Debug.Log($"Chasing target because field of view check was true. going to target: {stateHandler.target.Name}");
                ChaseVisibleTarget(stateHandler.target);
            }
            else
            {
                EndAttackRoutine();
                // A commanded target that is not in sight yet is followed to where it is now; the last-seen
                // location is only meaningful for targets the creature picked itself.
                Vector3 destination = IsCommandedTarget(stateHandler.target)
                    ? stateHandler.target.transform.position
                    : stateHandler.lastSeenLoc;
                Chase(destination, null);
            }
            return this;
        }
        else
        {
            EndAttackRoutine();
            return peaceState;
        }
    }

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
        if (!stateHandler.StuckInAbilityAnimation)
        {
            if (stateHandler.navAgent.speed == 0) return;

            float sqrDistance = (targetLoc - transform.position).sqrMagnitude;
            float stoppingDistance = stateHandler.navAgent.stoppingDistance;
            bool inAbilityRange = distanceToVisibleTarget.HasValue && distanceToVisibleTarget.Value <= SelectedAbilityAttackRange;
            if (inAbilityRange || sqrDistance <= stoppingDistance * stoppingDistance) // close enough: stop here
            {
                IdleAndResetPath();
            }
            else // still too far
            {
                if (stateHandler.livingBeing.SE_Handler.GetStatusEffectValue(StatusEffectType.Slipping) > 3)
                {
                    SetDestinationandAnimation(transform.position + transform.forward * 2); // if slipping, just keep trying to move forward to simulate slipping
                }
                else SetDestinationandAnimation(targetLoc);
            }
        }
    }
    private void SetDestinationandAnimation(Vector3 targetLoc)
    {
        if (livingBeing.SE_Handler.HasStatusEffect(StatusEffectType.Blinded))
        {
            targetLoc = new Vector3(targetLoc.x + Random.Range(-10, 10), targetLoc.y, targetLoc.z + Random.Range(-10, 10));
        }
        stateHandler.navAgent.SetDestination(targetLoc);


        stateHandler.anim.ChangeAnimation("Run", .2f);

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

        Ability ability = stateHandler.abilityHandler.GetAbilityForTarget(stateHandler.target);
        if (ability != null)
        {
            SetAbilityRange(AIStateHandler.ReachOf(ability));

            if (stateHandler.DistanceTo(stateHandler.target) < SelectedAbilityAttackRange || ability is AuraAbility)
            {
                if (ability is MeleeAbility) stateHandler.anim.ChangeAnimation("Melee");
                else if (ability is ProjectileAbility) stateHandler.anim.ChangeAnimation("Projectile");
                else stateHandler.anim.ChangeAnimation("SpecialAbility");

                abilityHandler.UseAbility(stateHandler.target, ability);
            }
        }
        return AttackInterval;
    }

    public void SetAbilityRange(float range)
    {
        SelectedAbilityAttackRange = range;
    }

}




