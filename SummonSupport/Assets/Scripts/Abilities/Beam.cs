using System;
using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public class Beam : MonoBehaviour
{
    private ParticleSystem ParticleSystem;
    private LivingBeing Caster;

    private BeamAbility Ability;

    private Transform abilityRotation;
    // When each being can next be hit: every being in the beam is hit once per TickRate.
    private readonly Dictionary<LivingBeing, float> nextHitTime = new();
    // When each being can next get the ability's status effects, shared by all beams of one cast.
    private Dictionary<LivingBeing, float> nextStackTime;

    private float Range = 5f;

    private float TickRate = .5f;
    private float speedMultiplier = 1f;



    void Start()
    {
        SetParticleSettings();
    }

    void OnParticleCollision(GameObject other)
    {
        if (!Targeting.TryResolveHit(other, Caster, Ability, out LivingBeing target)) return;
        if (nextHitTime.TryGetValue(target, out float readyAt) && Time.time < readyAt) return;
        nextHitTime[target] = Time.time + TickRate;

        if (Ability.OnHitEffect != null)
        {
            AbilityVfx.PlayPrefab(Ability.OnHitEffect, other.transform.position, Quaternion.identity, other.transform, 5f);
        }
        AbilityVfx.HitBeing(Ability, target, Caster, ticking: true);
        bool addStacks = !nextStackTime.TryGetValue(target, out float stackAt) || Time.time >= stackAt;
        if (addStacks) nextStackTime[target] = Time.time + BalanceSettings_SO.Current.BeamStatusEffectSeconds;
        CombatStatHandler.HandleEffectPackage(Ability, Caster, target, Ability.TargetEffects, applyStatusEffects: addStacks);
    }

    void SetParticleSettings()
    {
        ParticleSystem = GetComponent<ParticleSystem>();
        if (ParticleSystem == null)
        {
            Debug.LogError($"{name} is missing its ParticleSystem and cannot act as a beam.");
            return;
        }

        var main = ParticleSystem.main;
        main.simulationSpeed *= speedMultiplier;

        var collision = ParticleSystem.collision;
        collision.mode = ParticleSystemCollisionMode.Collision3D; // Use 3D collisions
        // An attack goes past the caster's own side to whoever stands behind; one that helps allies has to reach them.
        if ((Ability.TargetFilter & TargetFilter.Allies) == 0)
            collision.collidesWith &= ~(Relationships.IsPlayerSide(Caster.CharacterTag) ? LayerMask.GetMask("Player", "Minion") : LayerMask.GetMask("Enemy"));
        InvokeRepeating("UpdateRotation", 0f, .1f);

    }

    public void SetAbilitySettings(LivingBeing caster, BeamAbility ability, Transform rotationObject, Dictionary<LivingBeing, float> sharedStackTimes)
    {
        nextStackTime = sharedStackTimes;
        // Enemies get no mods (see ResolvedAbility), so for them this is the ability as it is.
        ResolvedAbility mods = ResolvedAbility.For(ability, caster);
        TickRate = Mathf.Max(.05f, ability.TickRate - mods.Speed * .05f);
        Range = ability.Range + mods.Size;
        speedMultiplier = 1f + mods.Speed * .1f;
        transform.localScale *= 1f + mods.Size * .15f;

        abilityRotation = rotationObject;
        Caster = caster;
        Ability = ability;
        nextHitTime.Clear();
    }

    private void UpdateRotation()
    {
        if (abilityRotation != null)
            transform.rotation = abilityRotation.rotation;// * Rotation90Z;
        else Debug.Log("You are trying to use ability rotation but for some reason it doesnt exist.");
    }





}
