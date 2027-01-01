using System;
using UnityEngine;

/// <summary>
/// A glowing drop of the ability kit that flies to a being in an arc and follows it if it moves (see DissolveAbility). Every
/// machine shows its own. If the being is gone meanwhile, the drop arrives where it last was.
/// </summary>
public class FlyingDrop : MonoBehaviour
{
    private Ability ability;
    private LivingBeing target;
    private Vector3 from, to;
    private float startTime, seconds, arc, scale;
    private bool flying;
    private Action<Vector3> arrived;

    /// <param name="arc">Metres it rises above the straight line, halfway.</param>
    /// <param name="arrived">Called with the place it arrived at.</param>
    public static void Send(Ability ability, float scale, Vector3 from, LivingBeing target, float seconds, float arc, float delay = 0f, Action<Vector3> arrived = null)
    {
        FlyingDrop drop = new GameObject($"{ability.Name} drop").AddComponent<FlyingDrop>();
        drop.transform.position = from;
        drop.ability = ability;
        drop.scale = scale;
        drop.from = from;
        drop.target = target;
        drop.to = AbilityVfx.CentreOf(target);
        drop.seconds = Mathf.Max(0.05f, seconds);
        drop.arc = arc;
        drop.startTime = Time.time + delay;
        drop.arrived = arrived;
    }

    private void Update()
    {
        if (target != null && !target.Dead) to = AbilityVfx.CentreOf(target);
        float flown = (Time.time - startTime) / seconds;
        if (flown < 0f) return;
        if (flown >= 1f)
        {
            Destroy(gameObject);
            arrived?.Invoke(to);
            return;
        }
        if (!flying)
        {
            flying = true;
            AbilityVfx.AttachProjectile(ability, transform, scale);
        }
        transform.position = Vector3.Lerp(from, to, flown) + Vector3.up * (4f * arc * flown * (1f - flown));
    }
}
