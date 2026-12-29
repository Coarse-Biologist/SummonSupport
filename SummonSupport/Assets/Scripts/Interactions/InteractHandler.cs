using System.Collections.Generic;
using UnityEngine;

public class InteractHandler : MonoBehaviour
{
    // Only the local player's copy interacts: NetworkPlayer disables this on other players' copies.
    // Unity still sends trigger messages and runs Invoke on a disabled component, so each entry point checks enabled.
    private readonly List<I_Interactable> interactablesInRange = new();

    private PlayerInputActions inputActions;

    // The one Interact uses, and whose prompt shows: of those in range, the one the player is nearest to and faces, so a
    // villager or minion walking past, or standing at the bench too, doesn't take the key from the bench the player looks at.
    private I_Interactable current;
    private const float SwitchMargin = 0.3f; // metres better another has to be to take over, so two as good don't flicker
    private const float BehindPenalty = 4f; // metres farther something straight behind the player counts than something ahead

    private void ChooseCurrent()
    {
        if (PauseGameHandler.paused) return; // in a menu nothing changes hands and no prompt comes up
        I_Interactable nearest = IsUsable(current) && interactablesInRange.Contains(current) ? current : null;
        float best = nearest != null ? Remoteness(nearest) - SwitchMargin : float.MaxValue;
        foreach (I_Interactable interactable in interactablesInRange)
        {
            float distance = IsUsable(interactable) ? Remoteness(interactable) : float.MaxValue;
            if (distance >= best) continue;
            best = distance;
            nearest = interactable;
        }
        if (ReferenceEquals(nearest, current)) return;
        if (IsUsable(current)) current.HideInteractionOption();
        current = nearest;
        if (current != null) current.ShowInteractionOption();
    }

    // How far its body's edge is (a wide bench is nearer than its middle), and more the further round the player would have to turn.
    private float Remoteness(I_Interactable interactable)
    {
        Component thing = (Component)interactable;
        Vector3 here = transform.position;
        Vector3 toMiddle = thing.transform.position - here;
        toMiddle.y = 0f;
        float distance = toMiddle.magnitude;
        foreach (Collider body in thing.GetComponentsInChildren<Collider>())
        {
            if (body.isTrigger || !body.enabled) continue;
            Vector3 toEdge = body.bounds.ClosestPoint(here) - here;
            toEdge.y = 0f;
            distance = Mathf.Min(distance, toEdge.magnitude);
        }
        Vector3 ahead = transform.forward;
        ahead.y = 0f;
        return distance + BehindPenalty * Vector3.Angle(ahead, toMiddle) / 180f;
    }

    void OnEnable()
    {
        inputActions ??= new PlayerInputActions();
        inputActions.Player.Interact.Enable();
    }

    void OnDisable()
    {
        inputActions?.Player.Interact.Disable();
        CancelInvoke(nameof(AttemptInteraction));
        if (IsUsable(current)) current.HideInteractionOption();
        current = null;
        interactablesInRange.Clear();
    }

    void OnTriggerEnter(Collider collision)
    {
        if (!enabled || !TryGetInteractable(collision, out _, out I_Interactable interactable) || interactablesInRange.Contains(interactable)) return;

        // Only the one Interact acts on shows its prompt (a guard's or villager's is its own, over its health bar).
        interactablesInRange.Add(interactable);
        ChooseCurrent();
        if (interactablesInRange.Count == 1) InvokeRepeating(nameof(AttemptInteraction), 0f, .05f);
    }

    void OnTriggerExit(Collider collision)
    {
        if (!enabled || !TryGetInteractable(collision, out GameObject owner, out I_Interactable interactable)) return;
        // Everything the object offers goes out of reach with it (a downed guard offers being resurrected and its own interaction).
        bool removed = false;
        foreach (I_Interactable offered in owner.GetComponents<I_Interactable>())
            removed |= interactablesInRange.Remove(offered);
        if (!removed) return;

        RemoveDestroyed();
        ChooseCurrent();
        if (interactablesInRange.Count == 0) CancelInvoke(nameof(AttemptInteraction));
    }

    void OnDestroy()
    {
        inputActions?.Dispose();
    }

    private void AttemptInteraction()
    {
        RemoveDestroyed();
        ChooseCurrent();
        if (!enabled || interactablesInRange.Count == 0)
        {
            CancelInvoke(nameof(AttemptInteraction));
            return;
        }
        // In a menu the key does nothing: online time goes on there, and holding it would open the bench again and again.
        if (PauseGameHandler.paused || !IsUsable(current)) return;
        // While a note is up the key skips it, and does nothing else until it is let go.
        if (UI_DocHandler.Instance != null && UI_DocHandler.Instance.Dialogue is { TakesInteract: true }) return;
        if (inputActions.Player.Interact.IsPressed()) current.Interact(gameObject);
    }

    // The reach may be the interactable's own trigger or a child's (a guard's or villager's TalkReach, on a layer that
    // ability and AI queries skip): the object offering is the nearest one up from the trigger with an interactable.
    // A being that is down is resurrected before anything else it offers (a guard's or villager's own interaction):
    // its Revivable comes first.
    private static bool TryGetInteractable(Collider trigger, out GameObject owner, out I_Interactable interactable)
    {
        interactable = trigger.GetComponentInParent<I_Interactable>();
        owner = interactable is Component component ? component.gameObject : null;
        if (owner == null) return false;
        if (owner.TryGetComponent(out Revivable revivable)) interactable = revivable;
        return true;
    }

    // An interactable can be destroyed or removed while we stand in it (e.g. a resurrected minion's Revivable).
    private void RemoveDestroyed()
    {
        interactablesInRange.RemoveAll(interactable => !IsUsable(interactable));
    }

    private static bool IsUsable(I_Interactable interactable)
    {
        return interactable != null && !interactable.Equals(null);
    }
}
