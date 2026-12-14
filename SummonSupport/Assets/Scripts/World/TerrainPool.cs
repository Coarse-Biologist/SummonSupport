using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A pool of liquid lying in a path, built by the <see cref="WorldGenerator"/> on every machine. Water is harmless;
/// lava, acid and the like hurt whoever stands in it once a second, by the pool's element, so affinity to that element
/// resists it as it resists abilities. The host (or the offline game) decides the harm.
/// </summary>
[RequireComponent(typeof(Collider))]
public class TerrainPool : MonoBehaviour
{
    private const float TickSeconds = 1f;

    private Element element;
    private float damagePerSecond;
    private readonly HashSet<LivingBeing> inside = new();
    private readonly List<LivingBeing> hurting = new(); // reused each tick, as taking damage can end a being
    private float nextTick;

    public void Configure(Element poolElement, float damage)
    {
        element = poolElement;
        damagePerSecond = damage;
        enabled = damage > 0f;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (enabled && other.GetComponentInParent<LivingBeing>() is LivingBeing being) inside.Add(being);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<LivingBeing>() is LivingBeing being) inside.Remove(being);
    }

    private void Update()
    {
        if (inside.Count == 0 || Time.time < nextTick || !NetworkSession.IsAuthority) return;
        nextTick = Time.time + TickSeconds;
        hurting.Clear();
        foreach (LivingBeing being in inside)
            if (being != null && !being.Dead) hurting.Add(being);
        inside.RemoveWhere(being => being == null || being.Dead);
        foreach (LivingBeing being in hurting) CombatStatHandler.TakeEnvironmentalDamage(being, element, damagePerSecond * TickSeconds);
    }
}
