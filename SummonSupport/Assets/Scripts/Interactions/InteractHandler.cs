using System.Collections.Generic;
using UnityEngine;

public class InteractHandler : MonoBehaviour
{
    // Only the local player's copy interacts: NetworkPlayer disables this on other players' copies.
    // Unity still sends trigger messages and runs Invoke on a disabled component, so each entry point checks enabled.
    private readonly List<I_Interactable> interactablesInRange = new();

    private PlayerInputActions inputActions;

    // The one Interact uses, and whose prompt shows: the nearest in range, so a villager or minion walking past doesn't
    // take the key from the bench the player stands at.
    private I_Interactable current;
    private const float SwitchMargin = 0.5f; // metres nearer another has to be to take over, so two as near don't flicker

    private void ChooseCurrent()
    {
        I_Interactable nearest = IsUsable(current) && interactablesInRange.Contains(current) ? current : null;
        float best = nearest != null ? DistanceTo(nearest) - SwitchMargin : float.MaxValue;
        foreach (I_Interactable interactable in interactablesInRange)
        {
            float distance = IsUsable(interactable) ? DistanceTo(interactable) : float.MaxValue;
            if (distance >= best) continue;
            best = distance;
            nearest = interactable;
        }
        if (ReferenceEquals(nearest, current)) return;
        if (IsUsable(current)) current.HideInteractionOption();
        current = nearest;
        if (current != null) current.ShowInteractionOption();
    }

    private float DistanceTo(I_Interactable interactable)
    {
        Vector3 offset = ((Component)interactable).transform.position - transform.position;
        offset.y = 0f;
        return offset.magnitude;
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
        if (current == null) CancelInvoke(nameof(AttemptInteraction));
    }

    void OnDestroy()
    {
        inputActions?.Dispose();
    }

    private void AttemptInteraction()
    {
        RemoveDestroyed();
        ChooseCurrent();
        if (!enabled || current == null)
        {
            CancelInvoke(nameof(AttemptInteraction));
            return;
        }
        // In a menu the key does nothing: online time goes on there, and holding it would open the bench again and again.
        if (PauseGameHandler.paused) return;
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
