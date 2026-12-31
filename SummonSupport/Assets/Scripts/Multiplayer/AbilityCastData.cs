using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>How an ability was used, so other machines replay it the same way.</summary>
public enum AbilityCastKind : byte
{
    /// <summary>A normal cast: animation, sound, and it ends toggled abilities such as beams.</summary>
    Cast,
    /// <summary>An ability fired by something else, such as the movement dash: only the ability itself runs.</summary>
    Trigger
}

/// <summary>
/// Everything another machine needs to replay an ability cast exactly as the caster performed it.
/// </summary>
public struct AbilityCastData : INetworkSerializeByMemcpy
{
    public int abilityIndex;
    public AbilityCastKind kind;
    public Vector3 casterPosition;
    public Quaternion casterRotation;
    public Vector3 targetPosition;
    public Quaternion aimRotation;
    /// <summary>For toggled abilities (beams): whether the ability is on after this cast.</summary>
    public bool toggledOn;
    /// <summary>
    /// The share of its cost the owner paid (FormulaHooks.CastPriceShare). The host takes the owner's word for it, because
    /// only the owner's machine counts its casts.
    /// </summary>
    public float priceShare;
    /// <summary>Counts up with each cast its owner sends, so the owner can tell which casts the host has handled.</summary>
    public uint sequence;

    /// <summary>Whether it started from an ally instead of the caster (see AbilityHandler.LinkTo), and which: its NetworkObjectId.</summary>
    public bool hasSource;
    public ulong sourceId;

    /// <summary>
    /// For a parry: the enemy whose warning it answers (its NetworkObjectId), and how long that warning had been showing on
    /// the owner's machine. From it the host knows when it was pressed, whatever the connection or a freeze did since.
    /// </summary>
    public bool answersWarning;
    public ulong warnedById;
    public float warnedFor;

    /// <summary>
    /// Whether the caster's owner picked particular targets (a point-and-click, teleport, conjure-on-target or extra
    /// aura cast; see TargetQuery.Shared). Then the other machines use those targets instead of looking for their own,
    /// whose positions lag behind.
    /// </summary>
    public bool hasTargets;
    public byte targetCount;
    // The targets' NetworkObjectIds. Fixed fields, because this struct is copied as raw memory.
    public ulong target0, target1, target2, target3, target4, target5, target6, target7;
    public const int MaxTargets = 8;

    /// <summary>Owner side: stores the chosen targets (only networked ones can be shared, at most MaxTargets).</summary>
    public void SetTargets(IReadOnlyList<LivingBeing> targets)
    {
        hasTargets = true;
        targetCount = 0;
        foreach (LivingBeing being in targets)
        {
            if (targetCount >= MaxTargets) break;
            if (being == null || !being.TryGetComponent(out NetworkObject networkObject) || !networkObject.IsSpawned) continue;
            SetTarget(targetCount, networkObject.NetworkObjectId);
            targetCount++;
        }
    }

    /// <summary>Replaying side: the chosen targets that still exist on this machine.</summary>
    public void GetTargets(List<LivingBeing> results)
    {
        results.Clear();
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || networkManager.SpawnManager == null) return;
        for (int i = 0; i < targetCount && i < MaxTargets; i++)
        {
            if (networkManager.SpawnManager.SpawnedObjects.TryGetValue(GetTarget(i), out NetworkObject networkObject)
                && networkObject.TryGetComponent(out LivingBeing being))
                results.Add(being);
        }
    }

    /// <summary>Owner side: stores the newest warning of an enemy of this being, if one shows.</summary>
    public void SetWarning(LivingBeing parrying)
    {
        foreach (TelegraphIndicator warning in TelegraphIndicator.Active)
        {
            LivingBeing enemy = warning.Caster;
            if (enemy == null || Relationships.Between(enemy, parrying) != Relation.Hostile) continue;
            float shownFor = Time.time - enemy.abilityHandler.WarnedAt;
            if ((answersWarning && shownFor >= warnedFor) || !enemy.TryGetComponent(out NetworkObject networkObject) || !networkObject.IsSpawned) continue;
            answersWarning = true;
            warnedById = networkObject.NetworkObjectId;
            warnedFor = shownFor;
        }
    }

    /// <summary>Host side: how much later than the usual delay of its owner this cast came in (below 0: sooner); 0 if it can't be told.</summary>
    public float SecondsLate(float usualDelay)
    {
        if (!answersWarning || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(warnedById, out NetworkObject enemy)
            || !enemy.TryGetComponent(out AbilityHandler handler)) return 0f;
        float behind = Time.time - handler.WarnedAt - warnedFor;
        return behind < 0f ? 0f : behind - usualDelay; // below 0 the enemy has begun another since
    }

    public void SetSource(LivingBeing being)
    {
        hasSource = being != null && being.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned;
        sourceId = hasSource ? being.GetComponent<NetworkObject>().NetworkObjectId : 0;
    }

    /// <summary>Replaying side: the ally it started from, or null for the caster itself (or if that ally is gone here).</summary>
    public LivingBeing GetSource()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (!hasSource || networkManager == null || networkManager.SpawnManager == null) return null;
        return networkManager.SpawnManager.SpawnedObjects.TryGetValue(sourceId, out NetworkObject networkObject) ? networkObject.GetComponent<LivingBeing>() : null;
    }

    private void SetTarget(int index, ulong id)
    {
        switch (index)
        {
            case 0: target0 = id; break;
            case 1: target1 = id; break;
            case 2: target2 = id; break;
            case 3: target3 = id; break;
            case 4: target4 = id; break;
            case 5: target5 = id; break;
            case 6: target6 = id; break;
            case 7: target7 = id; break;
        }
    }

    private ulong GetTarget(int index) => index switch
    {
        0 => target0,
        1 => target1,
        2 => target2,
        3 => target3,
        4 => target4,
        5 => target5,
        6 => target6,
        7 => target7,
        _ => 0
    };
}
