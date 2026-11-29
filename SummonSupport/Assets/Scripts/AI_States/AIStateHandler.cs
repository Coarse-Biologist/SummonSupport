using UnityEngine;
using System.Collections;
using UnityEngine.AI;

public class AIStateHandler : MonoBehaviour
{
    #region creature behavior settings
    [field: SerializeField] public int FollowRadius = 5; // The distance a summon follows behind a player
    [field: SerializeField] public int DetectionRadius = 50; // the radius in which summons will recognize and try to chase or attack
    [field: SerializeField] public int AngleOfSight = 360;
    [field: SerializeField] public int InterestRadius = 80; // radius beyond which a summon will lose interest in attacking
    [field: SerializeField] public int Cowardice = 0; // At what HP percentage a summon may try to retreat
    #endregion 
    [field: SerializeField] public bool Dead = false; // is creature dead?

    public bool StuckInAbilityAnimation { private set; get; } = false;
    public NavMeshAgent navAgent { private set; get; }

    #region states
    public AIState currentState { get; private set; }
    //[SerializeField] public AI_CC_State ccState;
    [SerializeField] public AIState peaceState { private set; get; }
    [SerializeField] public AIState chaseState { private set; get; }
    [SerializeField] public AIState obedienceState { private set; get; }
    #endregion
    [SerializeField] public LivingBeing livingBeing { private set; get; }
    public MovementScript movementScript { get; private set; }
    private StatusEffectHandler statusEffects;
    [SerializeField] public MinionStats minionStats { private set; get; }
    public CreatureAbilityHandler abilityHandler { private set; get; }
    // A minion follows and protects the player who crafted it (see NetworkEnemy.LeaderOf).
    public GameObject player => playerStats != null ? playerStats.gameObject : null;
    public LivingBeing playerStats => livingBeing is MinionStats ? NetworkEnemy.LeaderOf(livingBeing) : PlayerStats.Instance;
    public LivingBeing target { protected set; get; }
    public CharacterTag charType { protected set; get; }

    public Vector3 lastSeenLoc;
    public AnimationControllerScript anim;
    public WaitForSeconds stateMachineSpeed1 = new WaitForSeconds(.5f);
    public WaitForSeconds stateMachineSpeed2 = new WaitForSeconds(1.3f);
    public WaitForSeconds stateMachineSpeed3 = new WaitForSeconds(1.6f);
    public WaitForSeconds stateMachineSpeed4 = new WaitForSeconds(1.9f);
    public WaitForSeconds stateMachineSpeed5 = new WaitForSeconds(2.2f);
    public WaitForSeconds stateMachineDead = new WaitForSeconds(5f);

    public WaitForSeconds currentMachineSpeed { private set; get; }


    public void SetCurrentState(AIState state)
    {
        currentState = state;
    }
    public void SetStuckInAbilityAnimation(bool stuck)
    {
        StuckInAbilityAnimation = stuck;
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
        //ccState = GetComponent<AI_CC_State>();
        abilityHandler = GetComponent<CreatureAbilityHandler>();

        SetCharType(livingBeing.CharacterTag);

        anim = GetComponent<AnimationControllerScript>();
        currentMachineSpeed = stateMachineSpeed1;
        if (NetworkSession.IsAuthority) StartCoroutine(RunStateMachine());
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
    void OnDestroy()
    {
        if (movementScript != null) movementScript.MovementChanged -= RefreshMoveSpeed;
    }

    public void SetTarget(LivingBeing newlyAssignedTarget)
    {
        //Debug.Log($"Setting target to {newlyAssignedTarget.Name}");
        target = newlyAssignedTarget;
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
    /// what its status effects allow (chill slows, frozen stops), and 0 while dead.
    /// </summary>
    public void RefreshMoveSpeed()
    {
        if (navAgent == null || movementScript == null) return;
        float statusFactor = statusEffects != null ? statusEffects.MovementFactor : 1f;
        navAgent.speed = Dead ? 0 : movementScript.MovementSpeed * statusFactor;
    }

    public void SetDead(bool dead)
    {
        Dead = dead;
        RefreshMoveSpeed();
    }

    public void SetStateMachineSpeed(int speed)
    {
        switch (speed)
        {
            case 1:
                currentMachineSpeed = stateMachineSpeed1;
                break;
            case 2:
                currentMachineSpeed = stateMachineSpeed2;
                break;
            case 3:
                currentMachineSpeed = stateMachineSpeed3;
                break;
            case 4:
                currentMachineSpeed = stateMachineSpeed4;
                break;
            case 5:
                currentMachineSpeed = stateMachineSpeed5;
                break;
            default:
                currentMachineSpeed = stateMachineSpeed1;
                break;
        }
    }

    public IEnumerator RunStateMachine()
    {
        while (true)
        {

            if (Dead) yield return stateMachineDead;
            else
            {
                yield return currentMachineSpeed;

                AIState stateToRun;
                if (minionStats == null || minionStats.CurrentCommand == MinionCommands.None) stateToRun = currentState;
                else stateToRun = charType == CharacterTag.Minion ? obedienceState : peaceState;
                RunState(stateToRun);
            }
        }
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


