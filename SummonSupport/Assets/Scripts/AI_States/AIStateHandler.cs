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
    #region masks
    public LayerMask targetMask { private set; get; }
    public LayerMask enemyMask { private set; get; }
    public LayerMask friendlyMask { private set; get; }
    public LayerMask belligerantMask { private set; get; }
    #endregion    \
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

        currentState = GetComponentInChildren<AIPeacefulState>();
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

        SetMasks();
        RefreshTargetMask();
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
    private void SetMasks()
    {
        belligerantMask = LayerMask.GetMask("Enemy", "Player", "Minion", "Guard");      // used for madness
        enemyMask = LayerMask.GetMask("Enemy");                                         // used by allies or charmed enemies
        friendlyMask = LayerMask.GetMask("Player", "Minion");                           // used by enemies
    }
    private void SetCharType(CharacterTag tag)
    {
        charType = tag;
    }


    /// <summary>
    /// Who this creature fights, from the status effects it has right now: madness makes it fight everyone,
    /// and charm turns it against its own side.
    /// </summary>
    public void RefreshTargetMask()
    {
        bool mad = statusEffects != null && statusEffects.HasStatusEffect(StatusEffectType.Madness);
        bool charmed = statusEffects != null && statusEffects.HasStatusEffect(StatusEffectType.Charmed);
        if (mad)
        {
            targetMask = belligerantMask;
            return;
        }
        CharacterTag tag = livingBeing.CharacterTag;
        if (tag == CharacterTag.Minion && !charmed || tag == CharacterTag.Enemy && charmed || tag == CharacterTag.Guard && !charmed) targetMask = enemyMask;
        else targetMask = friendlyMask;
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

                if (minionStats == null || minionStats.CurrentCommand == MinionCommands.None)
                {
                    AIState nextState = currentState?.RunCurrentState();
                    if (nextState != null)
                    {
                        SwitchToNextState(nextState);
                    }
                    else throw new System.Exception("nextState state was null");
                }
                else
                {
                    if (charType == CharacterTag.Minion)
                    {
                        //Debug.Log("I will run yee old obedience state");
                        AIState nextState = obedienceState.RunCurrentState();
                        SwitchToNextState(nextState);
                    }
                    else
                    {
                        AIState nextState = peaceState.RunCurrentState();
                        SwitchToNextState(nextState);
                    }
                    //else Debug.Log("next state was null");

                }
            }
        }
    }

    private void SwitchToNextState(AIState nextState)
    {
        currentState = nextState;
    }

}


