using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The virus breaking out (the Infected effect's visual, on a being with enough stacks): infects enemies nearby with the
/// Infected effect, who pass it on in turn. Everyone catches an outbreak at most once, so it dies out by itself. Radius
/// and victims: balance settings (Status effects: debuffs). What the stacks drain: StatusEffectHandler.
/// </summary>
public class SpreadEffectScript : MonoBehaviour, I_StatusEffectVisual
{
    private const float SpreadInterval = .5f;
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    private LivingBeing carrier;
    private int victims;
    // Everyone this outbreak has reached, shared by all who caught it from one another.
    private HashSet<LivingBeing> reached = new();

    public void Begin(LivingBeing being)
    {
        carrier = being;
        reached.Add(being);
        // The host decides status effects (see StatusEffectHandler); elsewhere this only shows.
        if (NetworkSession.IsAuthority) InvokeRepeating(nameof(InfectArea), SpreadInterval, SpreadInterval);
    }

    private void InfectArea()
    {
        if (carrier == null || carrier.Dead) return;
        StatusEffects infected = GameCatalog.StatusEffectOfType(StatusEffectType.Infected);
        foreach (Collider body in Physics.OverlapSphere(transform.position, Balance.VirusSpreadRadius, LayerMask.GetMask("Enemy")))
        {
            if (victims >= Balance.VirusSpreadVictims) return;
            if (!body.TryGetComponent(out LivingBeing being) || being.CharacterTag != CharacterTag.Enemy || being.Dead || being.SE_Handler == null) continue;
            if (!reached.Add(being)) continue;

            int missing = infected.VisualMinStacks - being.SE_Handler.GetStatusEffectValue(StatusEffectType.Infected);
            if (missing <= 0) continue; // has an outbreak of its own
            victims++;
            for (int stack = 0; stack < missing; stack++) being.SE_Handler.AlterStatusEffectList(infected, true, carrier);
            SpreadEffectScript caught = being.GetComponentInChildren<SpreadEffectScript>();
            if (caught != null) caught.reached = reached;
        }
    }
}
