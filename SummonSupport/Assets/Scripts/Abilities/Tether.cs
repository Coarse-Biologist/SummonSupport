using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One tie of a TetherAbility, on every machine that replays the cast. An ally's leads to the caster, who takes a share of
/// its hits (CombatStatHandler asks <see cref="SharerOf"/>); an enemy's leads to the ground where it was caught, and the
/// host keeps the enemy within its length. It ends with its time, or when either of them falls.
/// </summary>
public class Tether : MonoBehaviour
{
    private const float LineWidth = 0.18f;

    private static readonly List<Tether> tied = new();

    private LivingBeing caster;
    private LivingBeing target;
    private TetherAbility ability;
    private bool leashed;
    private Vector3 caughtAt;
    private AIStateHandler brain;
    private VfxLine line;

    /// <summary>Ties the target. A tether the caster already has on it is replaced.</summary>
    public static void Tie(LivingBeing caster, LivingBeing target, TetherAbility ability, float seconds)
    {
        foreach (Tether old in tied)
            if (old.caster == caster && old.target == target) Destroy(old.gameObject);

        Tether tether = new GameObject($"{ability.Name} ({target.Name})").AddComponent<Tether>();
        tether.caster = caster;
        tether.target = target;
        tether.ability = ability;
        tether.leashed = Relationships.Between(caster, target) == Relation.Hostile;
        tether.caughtAt = Targeting.GroundAt(target.transform.position);
        target.TryGetComponent(out tether.brain);
        tether.line = VfxLine.Create(tether.transform, AbilityVfx.PaletteOf(ability), LineWidth);
        if (tether.leashed) AbilityVfx.Area(ability, tether.caughtAt, ability.LeashLength);
        tied.Add(tether);
        Destroy(tether.gameObject, seconds);
    }

    /// <summary>Who takes a share of the hits on this being for it, and how large a share; null if no one does.</summary>
    public static LivingBeing SharerOf(LivingBeing being, out float share)
    {
        foreach (Tether tether in tied)
        {
            if (tether.leashed || tether.target != being || tether.caster == null || tether.caster.Dead) continue;
            share = tether.ability.DamageShare;
            return tether.caster;
        }
        share = 0f;
        return null;
    }

    // After the NavMeshAgent and whatever else moved the target this frame.
    private void LateUpdate()
    {
        if (caster == null || target == null || caster.Dead || target.Dead)
        {
            Destroy(gameObject);
            return;
        }
        if (leashed && brain != null && NetworkSession.IsAuthority) brain.KeepWithin(caughtAt, ability.LeashLength);
        line.Span(leashed ? caughtAt : AbilityVfx.CentreOf(caster), AbilityVfx.CentreOf(target));
    }

    private void OnDestroy() => tied.Remove(this);
}
