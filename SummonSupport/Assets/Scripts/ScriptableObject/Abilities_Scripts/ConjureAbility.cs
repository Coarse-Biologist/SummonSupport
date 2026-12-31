using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Conjure Ability")]
public class ConjureAbility : Ability
{
    public ConjureAbility() => CastAnimation = CastAnimation.Throw;

    public override AbilityCategory Category => AbilityCategory.Conjuration;

    [field: Header("Conjure settings"), Tooltip("Ability prefab")]
    [field: SerializeField] public GameObject ObjectToSpawn { get; protected set; }

    [field: SerializeField] public Vector3 SpawnOffset { get; protected set; }
    [field: SerializeField] public float RotationOffset { get; protected set; } = 0;
    [field: SerializeField] public float Radius = 1f;
    [field: SerializeField, Min(0), Tooltip("Metres from one to the next when it places several (the Number mod); they grow apart with the Size mod.")]
    public float Spacing { get; protected set; } = 1f;
    [field: SerializeField, Tooltip("An aura that comes with each object and stays round it for the aura's own duration, or none.")]
    public AuraAbility AuraAround { get; protected set; }


    [field: Tooltip("Activate this if ability should only last a specific amount of time")]
    [field: SerializeField] public bool IsDecaying { get; protected set; }
    [field: SerializeField] public bool LeaveRotation { get; protected set; }



    [field: Header("Tracking Settings"), Tooltip("in seconds")]
    [field: SerializeField] public bool SpawnsOnTarget { get; protected set; } = false;
    [field: SerializeField, Tooltip("How fast its splits (a mod) fly to their targets.")] public float Speed { get; private set; } = 2f;
    [field: SerializeField] public float SearchRadius { get; private set; } = 10f;

    protected Transform CurrentAuraGroup { get; set; }

    protected Transform GetAuraGroup(LivingBeing casterStats)
    {
        if (ObjectToSpawn == null || ObjectToSpawn.GetComponentInChildren<Aura>() == null) return null;
        // Conjured objects stay where they are placed; they don't move with the caster.
        if (CurrentAuraGroup == null) CurrentAuraGroup = Aura.CreateAuraGroup(casterStats, this, followCaster: false);
        return CurrentAuraGroup;
    }

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        Quaternion rotation = cast.Rotation;
        CurrentAuraGroup = null;

        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);
        int targetNum = 1 + mods.ExtraCount;

        if (SpawnsOnTarget)
        {
            TargetQuery query = TargetQuery.Line(casterStats.abilityHandler.GetAim(), Range + mods.SpeedBonus * .5f, 4f + mods.SizeBonus * .5f, targetNum);
            query.Shared = true;
            List<LivingBeing> targets = new();
            Targeting.Find(casterStats, this, query, targets);
            foreach (LivingBeing target in targets)
            {
                SpawnOnTarget(casterStats, target, rotation);
            }
            // With no one to spawn on, nothing happened, so the cast costs nothing.
            return targets.Count > 0;
        }

        for (int i = 0; i < targetNum; i++)
        {
            SpawnConjuredObject(casterStats, rotation, (i - (targetNum - 1) / 2f) * GetSpacing(mods), mods);
        }
        return true;
    }

    private void SpawnOnTarget(LivingBeing casterStats, LivingBeing target, Quaternion rotation)
    {
        Quaternion newRotation = Quaternion.identity;
        if (!LeaveRotation)
            newRotation = rotation * Quaternion.Euler(0, RotationOffset, 0); // turned about the up axis

        Vector3 SpawnLoc = target.transform.position + SpawnOffset;

        Transform auraParent = GetAuraGroup(casterStats);
        GameObject spawnedObject = Instantiate(ObjectToSpawn, SpawnLoc, newRotation, auraParent);

        Aura auraInChildren = spawnedObject.GetComponentInChildren<Aura>();
        if (auraInChildren != null)
        {
            auraInChildren.HandleInstantiation(casterStats, target, this);
        }
        SpawnAuraAround(casterStats, SpawnLoc, auraParent);
    }

    // Beside the object rather than on it, so the object's size doesn't change the aura's.
    private void SpawnAuraAround(LivingBeing casterStats, Vector3 position, Transform parent)
    {
        if (AuraAround == null) return;
        GameObject around = Instantiate(AuraAround.AuraObject, position, AuraAround.AuraObject.transform.rotation, parent);
        if (around.TryGetComponent(out Aura aura)) aura.HandleInstantiation(casterStats, null, AuraAround);
    }
    /// <summary>
    /// How far in front of the caster the object goes: at the aimed point (a creature aims at its target), but no
    /// further than the ability's range. So a trap lands on the target, or between the caster and it.
    /// </summary>
    private float GetSpawnDistance(LivingBeing casterStats, Aim aim, ResolvedAbility mods)
    {
        float maxDistance = Range + mods.SpeedBonus * .5f;
        Vector3 toPoint = Vector3.ProjectOnPlane(aim.Point - casterStats.abilityHandler.CastSource.transform.position, Vector3.up);
        return Mathf.Min(maxDistance, toPoint.magnitude);
    }

    // An object grows with the Size mod as its aura does (Aura.AlterApparentRadius).
    private float GetSpacing(ResolvedAbility mods)
    {
        Aura aura = ObjectToSpawn.GetComponentInChildren<Aura>();
        return aura == null ? Spacing : Spacing * (1f + (Radius + mods.SizeBonus) * aura.SizeScalar) / (1f + Radius * aura.SizeScalar);
    }

    /// <param name="beside">Metres to the right of the spot it is cast at.</param>
    protected void SpawnConjuredObject(LivingBeing casterStats, Quaternion rotation, float beside, ResolvedAbility mods)
    {
        Quaternion newRotation = Quaternion.identity;
        if (!LeaveRotation)
            newRotation = rotation * Quaternion.Euler(0, RotationOffset, 0); // turned about the up axis

        Aim aim = casterStats.abilityHandler.GetAim();
        Vector3 SpawnLoc = casterStats.abilityHandler.CastSource.transform.position + aim.Direction * GetSpawnDistance(casterStats, aim, mods);
        // The offset is relative to the way of the cast; several objects stand in a row across it.
        Quaternion facing = Quaternion.LookRotation(aim.Direction);
        Vector3 newSpawnOffset = facing * (SpawnOffset + Vector3.right * beside);
        Transform auraParent = GetAuraGroup(casterStats);
        Vector3 onGround = Targeting.GroundAt(SpawnLoc + Vector3.ProjectOnPlane(newSpawnOffset, Vector3.up)) + Vector3.up * newSpawnOffset.y;
        GameObject spawnedObject = Instantiate(ObjectToSpawn, onGround, newRotation, auraParent);

        Aura auraInChildren = spawnedObject.GetComponentInChildren<Aura>();
        if (auraInChildren != null)
        {
            auraInChildren.HandleInstantiation(casterStats, null, this);

        }
        SpawnAuraAround(casterStats, onGround, auraParent);
    }




}