using UnityEngine;
using System.Collections;
using Unity.Netcode.Components;
using UnityEngine.AI;

public class AIStateHandler : MonoBehaviour
{
    #region creature behavior settings
    [field: SerializeField] public int DetectionRadius = 50; // the radius in which summons will recognize and try to chase or attack
    [field: SerializeField] public int InterestRadius = 80; // radius beyond which a summon will lose interest in attacking
    #endregion 
    [field: SerializeField] public bool Dead = false; // is creature dead?

    /// <summary>Whether an ability holds the creature where it is, so its states don't move it.</summary>
    public bool StuckInAbilityAnimation => stuckInAbility || Time.time < standsUntil;
    private bool stuckInAbility;
    private float standsUntil;
    public NavMeshAgent navAgent { private set; get; }

    #region states
    public AIState currentState { get; private set; }
    //[SerializeField] public AI_CC_State ccState;
    [SerializeField] public AIPeacefulState peaceState { private set; get; }
    [SerializeField] public AIChaseState chaseState { private set; get; }
    [SerializeField] public AIObedienceState obedienceState { private set; get; }
    #endregion

    /// <summary>The order this minion is carrying out. Replaced as a whole through <see cref="SetOrder"/>.</summary>
    public MinionOrder Order { get; private set; } = MinionOrder.Follow;
    [SerializeField] public LivingBeing livingBeing { private set; get; }
    public MovementScript movementScript { get; private set; }
    private StatusEffectHandler statusEffects;
    [SerializeField] public MinionStats minionStats { private set; get; }
    public CreatureAbilityHandler abilityHandler { private set; get; }
    // A minion follows and protects the player who crafted it (see NetworkCreature.LeaderOf); a guard the player it goes
    // with, while its village is safe (GuardStats.FollowedPlayer), and nobody otherwise.
    public GameObject player => playerStats != null ? playerStats.gameObject : null;
    public LivingBeing playerStats => livingBeing switch
    {
        MinionStats => NetworkCreature.LeaderOf(livingBeing),
        GuardStats guard => guard.FollowedPlayer,
        HatchlingStats hatchling => hatchling.Leader,
        _ => PlayerStats.Instance,
    };
    public LivingBeing target { protected set; get; }
    public CharacterTag charType { protected set; get; }

    public Vector3 lastSeenLoc;
    public AnimationControllerScript anim;
    // Seconds between state machine ticks; poison slows the brain down (see SetStateMachineSpeed).
    private const float ThinkSeconds = .5f;
    public float currentMachineSpeed { private set; get; } = ThinkSeconds;
    private System.Func<float> stateMachineTick;


    public void SetCurrentState(AIState state)
    {
        currentState = state;
    }
    public void SetStuckInAbilityAnimation(bool stuck)
    {
        stuckInAbility = stuck;
    }

    /// <summary>Host or offline: the creature stops and stands for this long (an attack winding up).</summary>
    public void StandFor(float seconds)
    {
        standsUntil = Mathf.Max(standsUntil, Time.time + seconds);
        if (navAgent.enabled && navAgent.isOnNavMesh) navAgent.ResetPath();
    }

    /// <summary>Host or offline: brings the creature back to the edge of a circle it has left. Whatever moved it, and wherever it was going.</summary>
    public void KeepWithin(Vector3 centre, float radius)
    {
        Vector3 offset = Vector3.ProjectOnPlane(transform.position - centre, Vector3.up);
        if (offset.sqrMagnitude <= radius * radius) return;
        Vector3 edge = centre + offset.normalized * radius;
        edge.y = transform.position.y;
        const float Jump = 1f; // farther out than this it did not walk there, so it is put back rather than pushed
        if (offset.magnitude > radius + Jump) Teleport(Targeting.GroundAt(edge));
        else if (navAgent.enabled && navAgent.isOnNavMesh) navAgent.Move(edge - transform.position);
        else transform.position = edge;
    }


    public void Awake()
    {
        navAgent = GetComponent<NavMeshAgent>();

        peaceState = GetComponentInChildren<AIPeacefulState>();
        currentState = peaceState;
        obedienceState = GetComponent<AIObedienceState>();
        chaseState = GetComponent<AIChaseState>();

        livingBeing = GetComponent<LivingBeing>();
        statusEffects = GetComponent<StatusEffectHandler>();
        movementScript = GetComponent<MovementScript>();
        // The agent's speed set on the prefab is the creature's base movement speed; from here on the agent's speed is
        // worked out from it (see RefreshMoveSpeed).
        movementScript.SetMovementAttribute(MovementAttributes.MovementSpeed, navAgent.speed);
        movementScript.MovementChanged += RefreshMoveSpeed;
        minionStats = GetComponent<MinionStats>();
        abilityHandler = GetComponent<CreatureAbilityHandler>();

        SetCharType(livingBeing.CharacterTag);

        anim = GetComponent<AnimationControllerScript>();
        stateMachineTick = StateMachineTick;
        if (anim == null) throw new System.Exception($"The animator does not exist on {gameObject}");


    }
    void Start()
    {
        if (!NetworkSession.IsAuthority)
        {
            enabled = false;
            return;
        }

    }
    void OnEnable()
    {
        // Only the host (or single player) runs creature brains.
        if (NetworkSession.IsAuthority) TickManager.Schedule(stateMachineTick, currentMachineSpeed);
    }
    void OnDisable()
    {
        TickManager.Cancel(stateMachineTick);
    }
    void OnDestroy()
    {
        if (movementScript != null) movementScript.MovementChanged -= RefreshMoveSpeed;
    }

    public void SetTarget(LivingBeing newlyAssignedTarget)
    {
        target = newlyAssignedTarget;
    }

    /// <summary>
    /// Replaces this minion's order and points the brain at the state that carries it out. Attack goes
    /// straight to the chase state; walking, interacting and following a named player use the obedience state;
    /// following with no one named is the creature's usual behaviour, which the peaceful state carries out.
    /// </summary>
    public void SetOrder(MinionOrder order)
    {
        Order = order;

        if (order.Kind == MinionOrderKind.Attack)
        {
            if (order.Target == null)
            {
                ClearOrder();
                return;
            }

            SetTarget(order.Target);
            if (chaseState != null) currentState = chaseState;
            return;
        }

        // Anything that is not an attack stops the attack loop and forgets the old target.
        if (chaseState != null) chaseState.EndAttackRoutine();
        SetTarget(null);

        bool followsNamedPlayer = order.Kind == MinionOrderKind.Follow && order.Target != null;
        if (order.Kind == MinionOrderKind.MoveTo || followsNamedPlayer || order.Kind == MinionOrderKind.Interact)
        {
            if (obedienceState != null) currentState = obedienceState;
            else ClearOrder();
            return;
        }

        currentState = peaceState;
    }

    /// <summary>Returns the minion to following its leader (a guard: to what it does unless told otherwise).</summary>
    public void ClearOrder()
    {
        SetOrder(MinionOrder.Follow);
    }

    // A commanded target that died, or that can't be targeted (a boss behind its shut gate), ends the order; the minion
    // goes back to following.
    private void TickOrder()
    {
        if (Order.Kind == MinionOrderKind.Attack && (Order.Target == null || Order.Target.Dead || !Order.Target.Targetable))
            ClearOrder();
    }

    private void SetCharType(CharacterTag tag)
    {
        charType = tag;
    }

    /// <summary>
    /// How close a target has to be for a creature to use the ability on it: the ability's range, except that an
    /// object conjured at the caster's own feet (range 0, e.g. an on-self trap) is put down once the target is close
    /// enough to walk into it.
    /// </summary>
    public static float ReachOf(Ability ability)
    {
        if (ability is ConjureAbility { SpawnsOnTarget: false } && ability.Range < MinConjureReach) return MinConjureReach;
        return ability.Range;
    }
    private const float MinConjureReach = 4f;

    /// <summary>
    /// How far a being is from this creature, measured to the edge of its body rather than its centre. Ability ranges
    /// and "arrived at the target" use this, so a creature counts as in reach once it touches the side of a large one
    /// (two bodies can never get closer than the sum of their radii centre to centre).
    /// </summary>
    public float DistanceTo(LivingBeing being)
    {
        if (being == null) return float.MaxValue;
        if (being == livingBeing) return 0f;

        Vector3 from = transform.position;
        Collider body = being.GetComponent<Collider>();
        if (body == null || !body.enabled) return Vector3.Distance(from, being.transform.position);

        // ClosestPoint only supports primitive and convex mesh colliders.
        Vector3 closest = body is MeshCollider { convex: false } ? body.bounds.ClosestPoint(from) : body.ClosestPoint(from);
        return Vector3.Distance(from, closest);
    }


    /// <summary>
    /// The agent's speed: the creature's movement speed right now (with slows and other temporary changes), times
    /// what its status effects allow (chill slows; frozen, stunned, tangled and knocked back stop), and 0 while dead.
    /// </summary>
    public void RefreshMoveSpeed()
    {
        if (navAgent == null || movementScript == null) return;
        float statusFactor = statusEffects != null ? statusEffects.MovementFactor : 1f;
        navAgent.speed = Dead ? 0 : movementScript.MovementSpeed * statusFactor;
    }

    /// <summary>Plays the run, or the idle while something holds the creature in place (tangled, knocked back).</summary>
    public void AnimateRun() => anim.ChangeAnimation(navAgent.speed > 0f ? "Run" : "Idle", .2f);

    /// <summary>Host or offline: moves the creature at once, without walking or interpolating (e.g. along with the party).</summary>
    public void Teleport(Vector3 position)
    {
        if (TryGetComponent(out NetworkTransform networkTransform) && networkTransform.IsSpawned)
            networkTransform.Teleport(position, transform.rotation, transform.localScale);
        else transform.position = position;
        if (navAgent.enabled) navAgent.Warp(position);
        if (TryGetComponent(out Rigidbody body)) body.position = position;
    }

    /// <summary>
    /// Host or offline: puts the creature to sleep, or wakes it. Asleep it neither thinks nor moves: its states and
    /// its NavMeshAgent are off, e.g. for a village's guards while the party is in another village, whose NavMesh is
    /// gone meanwhile. Waking puts the agent back on the NavMesh where the creature stands.
    /// </summary>
    public void SetAsleep(bool asleep)
    {
        foreach (AIState state in GetComponents<AIState>()) state.enabled = !asleep;
        enabled = !asleep;
        navAgent.enabled = !asleep;
    }

    public void SetDead(bool dead)
    {
        Dead = dead;
        RefreshMoveSpeed();
    }

    /// <summary>Sets how often the brain thinks from the creature's poison stacks (balance settings: Poisoned think seconds).</summary>
    public void SetStateMachineSpeed(int poisonStacks)
    {
        currentMachineSpeed = poisonStacks > 0 ? BalanceSettings_SO.Current.PoisonedThinkSeconds(poisonStacks) : ThinkSeconds;
    }

    // One state machine step, run by the TickManager every currentMachineSpeed seconds. The dead think nothing.
    private float StateMachineTick()
    {
        if (!Dead)
        {
            TickOrder();
            RunState(currentState);
        }
        return currentMachineSpeed;
    }

    // Runs one tick of a state. A state that fails or names no next state leaves the creature in the state it is in
    // (or back at peace), so one bad tick never stops the state machine for good.
    private void RunState(AIState state)
    {
        if (state == null) state = peaceState;
        if (state == null) return;

        AIState nextState = null;
        try
        {
            nextState = state.RunCurrentState();
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }

        if (nextState != null) SwitchToNextState(nextState);
        else if (!reportedMissingState)
        {
            reportedMissingState = true;
            Debug.LogWarning($"{name}: {state.GetType().Name} gave no next state; staying in {currentState?.GetType().Name}.", this);
        }
    }
    private bool reportedMissingState;

    private void SwitchToNextState(AIState nextState)
    {
        currentState = nextState;
    }

}


