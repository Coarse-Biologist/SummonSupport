
using MCPForUnity.Editor.Models;
using UnityEngine;
using UnityEngine.AI;

public class AIObedienceState : AIState
{
    private AIStateHandler stateHandler;
    private AIChaseState chaseState;
    private AIPeacefulState peaceState;
    private Rigidbody rb;
    public MinionCommands currentCommand;
    public Vector3 commandLoc { private set; get; }
    public LivingBeing commandTarget { private set; get; }
    private MinionStats minionStats;
    //can be command + game object, command + location
    private NavMeshAgent navMesh;
    private AnimationControllerScript anim;
    private PlayerStats OwnerPlayer = null;

    public void Awake()
    {
        stateHandler = GetComponent<AIStateHandler>();
        chaseState = GetComponent<AIChaseState>();
        peaceState = GetComponent<AIPeacefulState>();
        minionStats = GetComponent<MinionStats>();
        navMesh = GetComponent<NavMeshAgent>();

        rb = GetComponent<Rigidbody>();
        anim = GetComponent<AnimationControllerScript>();

        OwnerPlayer = PlayerStats.Instance;
    }

    public override AIState RunCurrentState()
    {
        currentCommand = minionStats.CurrentCommand;
        States state = ObeyCommand(currentCommand);

        if (state == States.Obedience) return this;
        if (state == States.Peace) return peaceState;
        if (state == States.Chase) return chaseState;

        else return this;
    }

    private States ObeyCommand(MinionCommands command)
    {
        if (command == MinionCommands.GoTo)
        {
            chaseState.EndAttackRoutine(); // walking somewhere, not fighting
            return GoToLocation();
        }

        if (command == MinionCommands.FocusTarget && commandTarget != null && !commandTarget.Dead)
            return FocusTarget();
        if (command == MinionCommands.Follow)
        {
            FollowPlayer();
            return States.Obedience;
        }
        currentCommand = MinionCommands.None;
        minionStats.SetCommand(MinionCommands.None);
        return States.Peace;
    }

    /// <summary>
    /// Fights the commanded target until it dies. This state only decides who the target is: once the minion can see
    /// it, the chase state moves to it and attacks with its abilities' ranges. Until then the minion walks to it.
    /// The command stays active the whole time, so the peaceful and chase states keep this target too.
    /// </summary>
    private States FocusTarget()
    {
        stateHandler.SetTarget(commandTarget);
        if (peaceState.FieldOfViewCheck())
        {
            chaseState.ChaseVisibleTarget(commandTarget);
            return States.Chase;
        }

        chaseState.EndAttackRoutine();
        commandLoc = commandTarget.transform.position;
        navMesh.SetDestination(commandLoc);
        anim.ChangeAnimation("Run", .2f);
        return States.Obedience;
    }

    public void SetCommandLoc(Vector3 loc)
    {
        //Instantiate(minionStats.locSphere, loc, Quaternion.identity);
        commandLoc = loc;
    }
    public void SetCommandFollow()
    {
        currentCommand = MinionCommands.Follow;
    }
    public void SetCommandTarget(LivingBeing target)
    {
        commandTarget = target;
    }

    public void FollowPlayer()
    {

        if (OwnerPlayer != null)
            navMesh.SetDestination(OwnerPlayer.transform.position);
    }

    /// <summary>
    /// How close counts as having arrived at a commanded location. The agent's stopping distance can be tiny (or 0),
    /// which the agent never quite reaches, so arriving also allows its own radius and a small margin.
    /// </summary>
    private float ArrivalDistance => Mathf.Max(navMesh.stoppingDistance, navMesh.radius + ArrivalMargin);
    private const float ArrivalMargin = .5f;

    private States GoToLocation()
    {
        Vector3 direction = commandLoc - transform.position;
        direction.y = 0f; // the agent's height above the clicked ground doesn't count
        if (direction.magnitude > ArrivalDistance)
        {
            //Debug.Log($"traveling to commanded loc {commandLoc}. distance to target = {direction.sqrMagnitude}");
            navMesh.SetDestination(commandLoc);
            anim.ChangeAnimation("Run", .2f);

            return States.Obedience;
        }

        anim.ChangeAnimation("Idle", .2f);
        navMesh.ResetPath();
        minionStats.SetCommand(MinionCommands.None);
        stateHandler.SetTarget(null);
        return States.Peace;
    }
    private enum States
    {
        None,
        Obedience,
        Peace,
        Chase,
    }

}

