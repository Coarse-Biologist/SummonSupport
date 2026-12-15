using UnityEngine;

/// <summary>
/// On a downed player, minion or guard (an I_Downable) while it can be brought back: a living player or a commanded minion that
/// stays close for a few seconds resurrects it (see I_Resurrector). Lives exactly as long as the being is down, so
/// interactions (which go by the component being there) end when it comes back.
/// </summary>
public class Revivable : MonoBehaviour, I_Interactable
{
    private const float ReachRadius = 2.5f;

    public bool resurrecting { private set; get; } = false;
    private SphereCollider reachTrigger;

    /// <summary>Marks a being as down (it can be resurrected) or back up. Doing the same one twice does nothing.</summary>
    public static void SetDown(LivingBeing being, bool down)
    {
        bool isDown = being.TryGetComponent(out Revivable revivable);
        if (down && !isDown) being.gameObject.AddComponent<Revivable>();
        else if (!down && isDown) Destroy(revivable);
    }

    // The living reach the fallen through this trigger; a being's AI stops while it is down.
    private void Awake()
    {
        reachTrigger = gameObject.AddComponent<SphereCollider>();
        reachTrigger.isTrigger = true;
        reachTrigger.radius = ReachRadius;
        if (TryGetComponent(out AIStateHandler stateHandler)) stateHandler.SetDead(true);
    }

    private void OnDestroy()
    {
        if (reachTrigger != null) Destroy(reachTrigger);
        if (TryGetComponent(out AIStateHandler stateHandler)) stateHandler.SetDead(false);
    }

    public void HideInteractionOption()
    {
        FloatingInfoHandler.Instance.HideInteractionOption();
    }

    public void Interact(GameObject interactor)
    {
        if (resurrecting || !CanResurrect(interactor)) return;
        if (interactor.TryGetComponent(out I_Resurrector resurrector))
        {
            SetResurrecting(true);
            FloatingInfoHandler.Instance.DisplayIncrementalText(transform, "Resurrecting...", resurrector.ResurrectTime);
            resurrector.Resurrect(gameObject, this);
        }
    }

    // A living player resurrects from their own machine; a minion where its AI runs (the host, or offline).
    private bool CanResurrect(GameObject interactor)
    {
        if (interactor == gameObject) return false;
        if (!interactor.TryGetComponent(out LivingBeing being) || being.Dead) return false;
        if (being is PlayerStats) return being == PlayerStats.Instance;
        return NetworkSession.IsAuthority;
    }

    public void ShowInteractionOption()
    {
        if (!resurrecting)
            FloatingInfoHandler.Instance.ShowInteractionOption(transform.position, "Z to resurrect");
    }

    public void SetResurrecting(bool isResurrecting)
    {
        resurrecting = isResurrecting;
    }

}
