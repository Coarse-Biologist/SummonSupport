using UnityEngine;

/// <summary>
/// Lets a minion use one <see cref="I_Interactable"/> on command. This is not a mode: the order state calls
/// <see cref="TryInteract"/> once, the interaction either happens or it does not, and the order ends.
/// </summary>
public class MinionInteractionHandler : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float interactRange = 3f;

    private readonly Collider[] overlapBuffer = new Collider[32];

    /// <summary>
    /// Interacts with the object the player clicked, or with the nearest usable interactable at
    /// <paramref name="point"/> when no specific object was sent (for example from a networked command).
    /// </summary>
    public bool TryInteract(Vector3 point, GameObject interactableObject)
    {
        I_Interactable target = null;
        if (interactableObject != null)
            target = interactableObject.GetComponentInParent<I_Interactable>();

        if (!IsUsable(target))
            target = FindNearest(point);

        if (!IsUsable(target) || !InRange(target)) return false;

        target.Interact(gameObject);
        return true;
    }

    private I_Interactable FindNearest(Vector3 point)
    {
        int count = Physics.OverlapSphereNonAlloc(point, interactRange, overlapBuffer, Physics.AllLayers, QueryTriggerInteraction.Collide);
        I_Interactable nearest = null;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider hit = overlapBuffer[i];
            if (hit == null) continue;

            I_Interactable candidate = hit.GetComponentInParent<I_Interactable>();
            if (!IsUsable(candidate)) continue;

            Component component = candidate as Component;
            float distance = (component.transform.position - point).sqrMagnitude;
            if (distance >= nearestDistance) continue;

            nearestDistance = distance;
            nearest = candidate;
        }

        return nearest;
    }

    private bool InRange(I_Interactable interactable)
    {
        Component component = interactable as Component;
        if (component == null) return false;

        Collider body = component.GetComponentInParent<Collider>();
        Vector3 closest = body != null ? body.bounds.ClosestPoint(transform.position) : component.transform.position;
        return (closest - transform.position).sqrMagnitude <= interactRange * interactRange;
    }

    private static bool IsUsable(I_Interactable interactable)
    {
        if (interactable == null || interactable.Equals(null)) return false;

        Component component = interactable as Component;
        if (component == null) return false;

        // The bench and NPCs open the local player's UI; a minion must not do that.
        if (component.GetComponentInParent<AlchemyHandler>() != null) return false;
        if (component.GetComponentInParent<AlchemyBenchUI>() != null) return false;
        if (component.GetComponentInParent<NPC_UI_Handler>() != null) return false;

        return true;
    }
}
