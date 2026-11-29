using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Conjure Ability")]
public class ConjureAbility : Ability
{
    [field: Header("Conjure settings"), Tooltip("Ability prefab")]
    [field: SerializeField] public GameObject ObjectToSpawn { get; protected set; }

    [field: SerializeField] public Vector3 SpawnOffset { get; protected set; }
    [field: SerializeField] public float RotationOffset { get; protected set; } = 0;
    [field: SerializeField] public float Radius = 1f;


    [field: Tooltip("Activate this if ability should only last a specific amount of time")]
    [field: SerializeField] public bool IsDecaying { get; protected set; }
    [field: SerializeField] public bool LeaveRotation { get; protected set; }



    [field: Header("Tracking Settings"), Tooltip("in seconds")]
    [field: SerializeField] public bool SpawnsOnTarget { get; protected set; } = false;
    [field: SerializeField] public bool SeeksTarget { get; protected set; } = false;
    [field: SerializeField] public float Speed { get; private set; } = 2f;
    [field: SerializeField] public float SearchRadius { get; private set; } = 10f;

    protected Transform CurrentAuraGroup { get; set; }

    protected Transform GetAuraGroup(LivingBeing casterStats)
    {
        if (ObjectToSpawn == null || ObjectToSpawn.GetComponentInChildren<Aura>() == null) return null;
        if (CurrentAuraGroup == null) CurrentAuraGroup = Aura.CreateAuraGroup(casterStats, this);
        return CurrentAuraGroup;
    }

    public override bool Activate(LivingBeing casterStats)
    {
        Quaternion rotation = casterStats.transform.rotation;
        return Activate(casterStats, rotation);
    }

    public bool Activate(LivingBeing casterStats, Quaternion rotation)
    {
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

        for (int i = targetNum; i > 0; i--)
        {
            SpawnConjuredObject(casterStats, rotation, i, mods);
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
    }
    protected void SpawnConjuredObject(LivingBeing casterStats, Quaternion rotation, int iterator, ResolvedAbility mods)
    {
        Quaternion newRotation = Quaternion.identity;
        if (!LeaveRotation)
            newRotation = rotation * Quaternion.Euler(0, RotationOffset, 0); // turned about the up axis

        float spawnDistance = Range + mods.SpeedBonus * .5f;
        Vector3 SpawnLoc = casterStats.transform.position + casterStats.abilityHandler.GetAim().Direction * spawnDistance;
        // The offset is relative to where the caster faces; each extra object goes one unit further to the caster's right.
        Quaternion facing = Quaternion.Euler(0f, casterStats.transform.eulerAngles.y, 0f);
        Vector3 newSpawnOffset = facing * (SpawnOffset + Vector3.right * iterator);
        Transform auraParent = GetAuraGroup(casterStats);
        GameObject spawnedObject = Instantiate(ObjectToSpawn, SpawnLoc + newSpawnOffset, newRotation, auraParent);

        Aura auraInChildren = spawnedObject.GetComponentInChildren<Aura>();
        if (auraInChildren != null)
        {
            auraInChildren.HandleInstantiation(casterStats, null, this);

        }
    }




}