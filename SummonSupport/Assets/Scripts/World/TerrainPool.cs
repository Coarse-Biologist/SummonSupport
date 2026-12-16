using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A pool of liquid on the ground (WorldGenerator puts one in each pool WorldTerrain digs). Host or offline, once a
/// second: a being that thrives on the pool's element (LivingBeing.ThrivesOn) regains PoolHealPerSecond of its max
/// hitpoints (balance settings), so a boss heals in pools of its element; every other being takes the pool's damage,
/// reduced by its affinity to the element like any elemental hit. A pool without damage hurts no one.
/// </summary>
[RequireComponent(typeof(Collider))]
public class TerrainPool : MonoBehaviour
{
    private const float TickSeconds = 1f;

    private static readonly List<TerrainPool> all = new();
    /// <summary>Every pool on this machine that is shown.</summary>
    public static IReadOnlyList<TerrainPool> All => all;

    private Element element;
    private float damagePerSecond;
    private float radius;
    private readonly HashSet<LivingBeing> inside = new();
    private readonly List<LivingBeing> standing = new();
    private float nextTick;

    public Element Element => element;
    /// <summary>The middle of the liquid's surface.</summary>
    public Vector3 Center => transform.position;
    /// <summary>How far the liquid reaches from its middle.</summary>
    public float Radius => radius;

    public void Configure(Element poolElement, float damage, float liquidRadius)
    {
        element = poolElement;
        damagePerSecond = damage;
        radius = liquidRadius;
    }

    private void OnEnable() => all.Add(this);

    private void OnDisable()
    {
        all.Remove(this);
        inside.Clear();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<LivingBeing>() is LivingBeing being) inside.Add(being);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<LivingBeing>() is LivingBeing being) inside.Remove(being);
    }

    private void Update()
    {
        if (!NetworkSession.IsAuthority || inside.Count == 0 || Time.time < nextTick) return;
        nextTick = Time.time + TickSeconds;

        standing.Clear();
        standing.AddRange(inside); // healing or harm can end a being, which then leaves the set
        float healShare = BalanceSettings_SO.Current.PoolHealPerSecond * TickSeconds;
        foreach (LivingBeing being in standing)
        {
            if (being == null || being.Dead)
            {
                inside.Remove(being);
                continue;
            }
            if (being.ThrivesOn(element))
            {
                if (healShare > 0f) CombatStatHandler.Restore(being, AttributeType.CurrentHitpoints, being.GetAttribute(AttributeType.MaxHitpoints) * healShare);
            }
            else if (damagePerSecond > 0f) CombatStatHandler.TakeEnvironmentalDamage(being, element, damagePerSecond * TickSeconds);
        }
    }
}
