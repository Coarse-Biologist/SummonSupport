using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Carries out the orders that are not combat: walking to a point, interacting with something, and following a
/// named player. Attack orders send the brain straight to the chase state; following with no one named is the
/// peaceful state.
/// </summary>
public class AIObedienceState : AIState
{
    private AIStateHandler stateHandler;
    private AIPeacefulState peaceState;
    private MinionInteractionHandler interactionHandler;
    private NavMeshAgent navMesh;
    private AnimationControllerScript anim;

    public void Awake()
    {
        stateHandler = GetComponent<AIStateHandler>();
        peaceState = GetComponent<AIPeacefulState>();
        interactionHandler = GetComponent<MinionInteractionHandler>();
        navMesh = GetComponent<NavMeshAgent>();
        anim = GetComponent<AnimationControllerScript>();
    }

    public override AIState RunCurrentState()
    {
        MinionOrder order = stateHandler.Order;
        switch (order.Kind)
        {
            case MinionOrderKind.MoveTo:
                return MoveTo(order.Destination);
            case MinionOrderKind.Follow:
                return FollowPlayer(order.Target);

            case MinionOrderKind.Interact:
                return Interact(order);

            default:
                stateHandler.ClearOrder();
                return peaceState;
        }
    }

    private AIState MoveTo(Vector3 destination)
    {
        if (HasArrived(destination))
        {
            Arrive();
            stateHandler.ClearOrder();
            return peaceState;
        }

        navMesh.SetDestination(destination);
        anim.ChangeAnimation("Run", .2f);
        return this;
    }

    // Follows the named player as a minion follows its own (AIPeacefulState.Follow). A player who was named and has
    // since left ends the order.
    private AIState FollowPlayer(LivingBeing ownerPlayer)
    {
        if (ownerPlayer == null)
        {
            stateHandler.ClearOrder();
            return peaceState;
        }
        peaceState.Follow(ownerPlayer.transform);
        return this;
    }

    private AIState Interact(MinionOrder order)
    {
        if (!HasArrived(order.Destination))
        {
            navMesh.SetDestination(order.Destination);
            anim.ChangeAnimation("Run", .2f);
            return this;
        }

        Arrive();
        if (interactionHandler != null)
        {
            if (!interactionHandler.TryInteract(order.Destination, order.Interactable))
                Logging.Warning($"{name} arrived to interact but found nothing usable at {order.Destination}.");
        }
        else
        {
            Logging.Error($"{name} was ordered to interact but has no {nameof(MinionInteractionHandler)}.");
        }

        stateHandler.ClearOrder();
        return peaceState;
    }

    private void Arrive()
    {
        anim.ChangeAnimation("Idle", .2f);
        navMesh.ResetPath();
    }

    /// <summary>
    /// How close counts as having arrived at a commanded location. The agent's stopping distance can be tiny
    /// (or 0), which the agent never quite reaches, so arriving also allows its own radius and a small margin.
    /// </summary>
    private bool HasArrived(Vector3 destination)
    {
        Vector3 direction = destination - transform.position;
        direction.y = 0f; // the agent's height above the clicked ground doesn't count
        return direction.magnitude <= ArrivalDistance;
    }

    private float ArrivalDistance => Mathf.Max(navMesh.stoppingDistance, navMesh.radius + ArrivalMargin);
    private const float ArrivalMargin = .5f;
}
