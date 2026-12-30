using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pull of a Void (air; its visual, on the creature that has it): draws the creatures of its side around it in for as
/// long as the effect lasts. Where several Voids overlap only the oldest pulls, so a group struck at once gathers around
/// one creature, and the next Void takes over when that one ends. Bosses are too heavy, and vines hold what they tangle
/// (see StatusEffectHandler.PullTo). Radius, speed and how close: balance settings (Status effects: debuffs).
/// </summary>
public class VoidWell : MonoBehaviour, I_StatusEffectVisual
{
    private const float LookInterval = .2f;
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    // Host or offline: every Void there is, oldest first.
    private static readonly List<VoidWell> wells = new();
    private static readonly Collider[] nearby = new Collider[64];

    private LivingBeing carrier;
    private readonly HashSet<StatusEffectHandler> caught = new();

    public void Begin(LivingBeing being)
    {
        carrier = being;
        if (!NetworkSession.IsAuthority) return; // the host moves creatures; elsewhere this only shows
        wells.Add(this);
        InvokeRepeating(nameof(LookAround), 0f, LookInterval);
    }

    private void OnDestroy() => wells.Remove(this);

    private bool Reaches(LivingBeing being) =>
        carrier != null && !carrier.Dead && (being.transform.position - carrier.transform.position).sqrMagnitude <= Balance.VoidRadius * Balance.VoidRadius;

    private void LookAround()
    {
        caught.Clear();
        if (carrier == null || carrier.Dead) return;
        int count = Physics.OverlapSphereNonAlloc(carrier.transform.position, Balance.VoidRadius, nearby, 1 << carrier.gameObject.layer);
        for (int i = 0; i < count; i++)
        {
            if (!nearby[i].TryGetComponent(out LivingBeing being) || being == carrier || being is BossStats || being.Dead
                || being.CharacterTag != carrier.CharacterTag || being.SE_Handler == null || InOlderVoid(being)) continue;
            caught.Add(being.SE_Handler);
        }
    }

    private bool InOlderVoid(LivingBeing being)
    {
        foreach (VoidWell well in wells)
        {
            if (well == this) return false;
            if (well.Reaches(being)) return true;
        }
        return false;
    }

    private void Update()
    {
        if (caught.Count == 0 || carrier == null) return;
        foreach (StatusEffectHandler creature in caught)
            if (creature != null) creature.PullTo(carrier.transform.position, Balance.VoidPullSpeed * Time.deltaTime, Balance.VoidCoreRadius);
    }
}
