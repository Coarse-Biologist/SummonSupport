using System.Collections;
using UnityEngine;

/// <summary>
/// On a downed player, minion, guard or villager (an I_Downable) while it can be brought back: a living player or a
/// commanded minion that stays close for a few seconds resurrects it (see I_Resurrector), if the being accepts them
/// (I_Downable.CanBeResurrectedBy: a villager only accepts those with the skill for it). Lives exactly as long as the
/// being is down, so interactions (which go by the component being there) end when it comes back.
/// </summary>
public class Revivable : MonoBehaviour, I_Interactable
{
    private const float ReachRadius = 2.5f;
    private const string ProgressText = "Reviving...";
    // The prompt's place over a being without bars of its own (a player); one with bars has it over them.
    private static readonly Vector3 PromptOffset = Vector3.up * 2f;

    public bool resurrecting { private set; get; } = false;
    private SphereCollider reachTrigger;
    private Coroutine progress;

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
        HideInteractionOption();
        if (TryGetComponent(out AIStateHandler stateHandler)) stateHandler.SetDead(false);
    }

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    public void Interact(GameObject interactor)
    {
        if (resurrecting || !CanResurrect(interactor)) return;
        if (interactor.TryGetComponent(out I_Resurrector resurrector))
        {
            SetResurrecting(true);
            progress = StartCoroutine(ShowProgress(resurrector.ResurrectTime));
            resurrector.Resurrect(gameObject, this);
        }
    }

    // A living player resurrects from their own machine; a minion where its AI runs (the host, or offline).
    private bool CanResurrect(GameObject interactor)
    {
        if (interactor == gameObject) return false;
        if (!interactor.TryGetComponent(out LivingBeing being) || being.Dead || !Accepts(being)) return false;
        if (being is PlayerStats) return being == PlayerStats.Instance;
        return NetworkSession.IsAuthority;
    }

    private bool Accepts(LivingBeing resurrector) => !TryGetComponent(out I_Downable downable) || downable.CanBeResurrectedBy(resurrector);

    public void ShowInteractionOption()
    {
        if (resurrecting) return;
        bool accepted = PlayerStats.Instance == null || Accepts(PlayerStats.Instance);
        CreatureBarOverlay.ShowPrompt(transform, PromptOffset, accepted ? "{Interact}: Revive" : "Can't revive");
    }

    /// <summary>Whether it is being resurrected; an interrupted resurrection takes its progress away.</summary>
    public void SetResurrecting(bool isResurrecting)
    {
        resurrecting = isResurrecting;
        if (isResurrecting || progress == null) return;
        StopCoroutine(progress);
        progress = null;
        HideInteractionOption();
    }

    // The prompt spells out "Reviving..." over the resurrection's time, so it shows how far along it is.
    private IEnumerator ShowProgress(float seconds)
    {
        WaitForSeconds step = new(seconds / ProgressText.Length);
        for (int shown = 1; shown <= ProgressText.Length; shown++)
        {
            CreatureBarOverlay.ShowPrompt(transform, PromptOffset, ProgressText.Substring(0, shown));
            yield return step;
        }
        progress = null;
        HideInteractionOption();
    }

}
