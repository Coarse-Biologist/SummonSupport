using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A chain beam while it is on: every tick it looks for the being in front and those it can jump to from there, and
/// hits them all; between ticks its arcs follow them. Runs on every machine, like all beams; only the host's hits count
/// (CombatStatHandler). Destroying it switches the beam off.
/// </summary>
public class ChainLightning : MonoBehaviour
{
    private const float ArcWidth = 0.35f;
    private const float ArcJag = 0.35f;

    private LivingBeing caster;
    private ChainBeamAbility ability;
    private int jumps;
    private float tickSeconds, range;
    private float nextTick;

    private readonly List<LivingBeing> chain = new();
    private readonly List<LivingBeing> found = new();
    private readonly List<VfxLine> arcs = new();
    // When each being can next get the ability's status effects.
    private readonly Dictionary<LivingBeing, float> nextStackTime = new();

    public void Begin(LivingBeing caster, ChainBeamAbility ability, int jumps)
    {
        this.caster = caster;
        this.ability = ability;
        this.jumps = jumps;
        ResolvedAbility mods = ResolvedAbility.For(ability, caster);
        tickSeconds = Mathf.Max(.05f, ability.TickRate - mods.Speed * .05f);
        range = ability.Range + mods.Size;
    }

    private void Update()
    {
        if (Time.time < nextTick) return;
        nextTick = Time.time + tickSeconds;
        FindChain();
        foreach (LivingBeing target in chain) Strike(target);
    }

    private void FindChain()
    {
        chain.Clear();
        TargetQuery first = TargetQuery.Line(new Aim(transform.position, transform.forward, transform.position), range, ability.AimRadius, 0);
        LivingBeing next = Next(first, transform.position);
        while (next != null)
        {
            chain.Add(next);
            if (chain.Count > jumps) return;
            Vector3 from = AbilityVfx.CentreOf(next);
            next = Next(TargetQuery.Sphere(from, ability.JumpRange), from);
        }
    }

    // The query's first being the lightning isn't on yet and no wall stands in the way of; it passes other beings.
    private LivingBeing Next(TargetQuery query, Vector3 from)
    {
        Targeting.Find(caster, ability, query, found);
        foreach (LivingBeing being in found)
            if (!chain.Contains(being) && Targeting.HasLineOfSight(from, being, null, pastBeings: true)) return being;
        return null;
    }

    private void Strike(LivingBeing target)
    {
        AbilityVfx.PlayPrefab(ability.OnHitEffect, target.transform.position, Quaternion.identity, target.transform, 5f);
        AbilityVfx.HitBeing(ability, target, caster, ticking: true);
        bool addStacks = !nextStackTime.TryGetValue(target, out float stackAt) || Time.time >= stackAt;
        if (addStacks) nextStackTime[target] = Time.time + BalanceSettings_SO.Current.BeamStatusEffectSeconds;
        CombatStatHandler.HandleEffectPackage(ability, caster, target, ability.TargetEffects, applyStatusEffects: addStacks);
    }

    private void LateUpdate()
    {
        Vector3 from = transform.position;
        int used = 0;
        foreach (LivingBeing being in chain)
        {
            if (being == null || being.Dead) break; // the chain is broken there until the next tick
            Vector3 to = AbilityVfx.CentreOf(being);
            Arc(used++).Span(from, to);
            from = to;
        }
        if (used == 0) Arc(used++).Span(from, EndOfReach()); // it hits no one
        for (int i = 0; i < arcs.Count; i++) arcs[i].gameObject.SetActive(i < used);
    }

    private Vector3 EndOfReach()
    {
        Vector3 forward = transform.forward;
        return Physics.Raycast(transform.position, forward, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point : transform.position + forward * range;
    }

    private VfxLine Arc(int index)
    {
        while (arcs.Count <= index) arcs.Add(VfxLine.Create(transform, AbilityVfx.PaletteOf(ability), ArcWidth, ArcJag));
        return arcs[index];
    }
}
