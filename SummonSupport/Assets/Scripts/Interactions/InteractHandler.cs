using System.Collections.Generic;
using UnityEngine;

public class InteractHandler : MonoBehaviour
{
    // Only the local player's copy interacts: NetworkPlayer disables this on other players' copies.
    // Unity still sends trigger messages and runs Invoke on a disabled component, so each entry point checks enabled.
    private readonly List<I_Interactable> interactablesInRange = new();

    private PlayerInputActions inputActions;

    // The one entered last is the one Interact uses.
    private I_Interactable Current => interactablesInRange.Count > 0 ? interactablesInRange[interactablesInRange.Count - 1] : null;

    void OnEnable()
    {
        inputActions ??= new PlayerInputActions();
        inputActions.Player.Interact.Enable();
    }

    void OnDisable()
    {
        inputActions?.Player.Interact.Disable();
        CancelInvoke(nameof(AttemptInteraction));
        if (IsUsable(Current)) Current.HideInteractionOption();
        interactablesInRange.Clear();
    }

    void OnTriggerEnter(Collider collision)
    {
        if (!enabled || !TryGetInteractable(collision, out _, out I_Interactable interactable) || interactablesInRange.Contains(interactable)) return;

        // Only the one Interact acts on shows its prompt (a guard's or villager's is its own, over its health bar).
        if (IsUsable(Current)) Current.HideInteractionOption();
        interactablesInRange.Add(interactable);
        interactable.ShowInteractionOption();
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

        interactable.HideInteractionOption();
        RemoveDestroyed();
        if (Current != null) Current.ShowInteractionOption();
        else CancelInvoke(nameof(AttemptInteraction));
    }

    void OnDestroy()
    {
        inputActions?.Dispose();
    }

    private void AttemptInteraction()
    {
        RemoveDestroyed();
        if (!enabled || Current == null)
        {
            CancelInvoke(nameof(AttemptInteraction));
            return;
        }
        // In a menu the key does nothing: online time goes on there, and holding it would open the bench again and again.
        if (PauseGameHandler.paused) return;
        if (inputActions.Player.Interact.IsPressed()) Current.Interact(gameObject);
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
