using UnityEngine;
using System;
using UnityEngine.Splines;
using System.Collections.Generic;

[CreateAssetMenu(menuName = "Abilities/Melee Ability")]

public class MeleeAbility : Ability
{
    [Header("Melee Ability settings")]


    [field: Tooltip("Cone shape only: the full width of the cone in degrees, centred on the caster's facing.")]
    [field: SerializeField] public float Angle { get; private set; }
    [field: SerializeField] public float Width { get; private set; }
    [field: SerializeField] public EffectSpawnLoc SpawnLocEnum { get; private set; }

    [field: SerializeField] public AreaOfEffectShape Shape { get; private set; }
    [field: SerializeField] public GameObject MeleeParticleSystem { get; protected set; }

    public override bool Activate(LivingBeing casterStats)
    {
        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);
        Aim aim = casterStats.abilityHandler.GetAim();

        List<LivingBeing> targets = new();
        Targeting.Find(casterStats, this, BuildQuery(aim, mods), targets);
        if (targets.Count == 0) return false;

        int swings = 1 + mods.ExtraCount;
        for (int swing = 0; swing < swings; swing++)
        {
            foreach (LivingBeing target in targets)
            {
                SetEffects(casterStats, target, aim, mods);
                CombatStatHandler.HandleEffectPackage(this, casterStats, target, TargetEffects);
                SpawnHitEffect(target);
            }
        }
        return true;
    }

    /// <summary>
    /// The area the swing hits, from the ability spawn point in the aim direction. Speed mods add reach, size mods add
    /// reach and width (and widen a cone by a degree each).
    /// </summary>
    private TargetQuery BuildQuery(Aim aim, ResolvedAbility mods)
    {
        TargetQuery query = new()
        {
            Origin = aim.Origin,
            Direction = aim.Direction,
            Range = Range + mods.SpeedBonus * .5f + mods.SizeBonus,
            Order = TargetOrder.Nearest,
        };
        switch (Shape)
        {
            case AreaOfEffectShape.Cone:
                query.Shape = TargetShape.Cone;
                query.Angle = Angle + mods.SizeBonus;
                break;
            case AreaOfEffectShape.Rectangle:
                query.Shape = TargetShape.Box;
                query.Radius = Width + mods.SizeBonus;
                break;
            default:
                query.Shape = TargetShape.Sphere;
                break;
        }
        return query;
    }

    private void SpawnHitEffect(LivingBeing targetLivingBeing)
    {
        GameObject instance;

        if (OnHitEffect != null)
        {
            instance = Instantiate(OnHitEffect, targetLivingBeing.transform.position, Quaternion.identity, targetLivingBeing.transform.transform);
            //EffectColorChanger.SetImmersiveBleedEffect(instance.GetComponent<ParticleSystem>(), targetLivingBeing);
            Destroy(instance, 3f);
        }

    }
    private void SetEffects(LivingBeing caster, LivingBeing target, Aim aim, ResolvedAbility mods)
    {
        if (MeleeParticleSystem == null) return;

        GameObject particleSystem = Instantiate(MeleeParticleSystem, GetSpawnLoc(target, aim), Quaternion.LookRotation(aim.Direction), caster.transform);

        float simulationSpeed = 1f + mods.SpeedBonus * .1f;
        ParticleSystem system = particleSystem.GetComponentInChildren<ParticleSystem>();
        if (system != null)
        {
            var main = system.main;
            main.simulationSpeed *= simulationSpeed;
            Destroy(particleSystem, main.duration / simulationSpeed);
        }
        else Destroy(particleSystem, 3f);
    }
    private Vector3 GetSpawnLoc(LivingBeing target, Aim aim)
    {
        return SpawnLocEnum == EffectSpawnLoc.TargetTransform ? target.transform.position : aim.Origin;
    }



}

