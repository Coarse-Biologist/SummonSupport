using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Network base for every LivingBeing that can cast abilities (players, enemies, minions).
///
/// How a cast travels:
///  1. The cast authority (the owner: a player's own client, or the host for creatures) runs the cast locally
///     right away, so it feels instant, then calls <see cref="ShareCast"/>.
///  2. A client sends the cast to the host. The host checks it (alive, off cooldown, enough power), replays it,
///     and charges its power. The host's copy is the only one that applies gameplay effects (damage, heals,
///     status effects; see CombatStatHandler), and the host's power value is the real one.
///  3. The host relays the cast to every other client, which replays it so everyone sees the same projectiles,
///     auras, beams, conjured objects and so on.
///
/// The owner pays a cast's power straight away too, so its power bar responds instantly. Every cast it sends
/// carries a sequence number; the host reports the last one it handled (see NetworkPlayer), and the owner takes
/// the power of casts the host hasn't handled yet off the host's value (<see cref="PendingCastCost"/>).
///
/// Ability objects stay plain local GameObjects on every machine, so no ability prefab needs a NetworkObject
/// and clients never have to spawn network objects.
/// </summary>
public abstract class NetworkCombatant : NetworkBehaviour
{
    [Tooltip("How early, in seconds, the host still accepts a client's cast before the ability's cooldown is over. Covers network jitter.")]
    [SerializeField] private float cooldownTolerance = 0.25f;
    [Tooltip("How much power a client may be short of an ability's cost on the host. Covers rounding and regeneration timing.")]
    [SerializeField] private float powerTolerance = 1f;

    private const float MaxOwnerDelay = 0.25f; // a worse connection than this is not made up for

    private AbilityHandler abilityHandler;

    // Owner side: casts sent to the host that it hasn't handled yet, with the power they cost.
    private uint nextCastSequence;
    private readonly List<(uint sequence, float cost)> pendingCasts = new();

    // Host side: when each ability (by id) comes off cooldown for this being's client casts.
    private readonly Dictionary<int, float> serverCooldownEnds = new();

    /// <summary>Host side: the sequence number of the last cast this being's owner sent that the host has handled.</summary>
    public uint LastHandledCastSequence { get; private set; }

    protected AbilityHandler Handler
    {
        get
        {
            if (abilityHandler == null) abilityHandler = GetComponent<AbilityHandler>();
            return abilityHandler;
        }
    }

    /// <summary>True on the one machine that decides when this being casts.</summary>
    public bool HasCastAuthority => !IsSpawned || IsOwner;

    public override void OnNetworkSpawn()
    {
        // A client that joins while this being has a beam on never saw it start, so it asks the host.
        if (!IsServer && !IsOwner) RequestActiveBeamsRpc();
    }

    /// <param name="castFrom">Where this being stood when it cast; the ability may have moved it since.</param>
    /// <param name="cost">The power the owner paid for this cast, so it can be predicted until the host confirms it.</param>
    /// <param name="priceShare">The share of the ability's cost that was (see AbilityCastData).</param>
    /// <param name="targets">The targets the cast picked, if it picked particular ones (see TargetQuery.Shared).</param>
    /// <param name="source">The ally it started from instead of this being, or null (see AbilityHandler.LinkTo).</param>
    public void ShareCast(Ability ability, Vector3 castFrom, Vector3 targetPosition, Quaternion aimRotation, AbilityCastKind kind = AbilityCastKind.Cast, bool toggledOn = false, float cost = 0f, float priceShare = 1f, IReadOnlyList<LivingBeing> targets = null, LivingBeing source = null)
    {
        if (!IsSpawned || !IsOwner) return;

        int abilityIndex = GameCatalog.IdOf(ability);
        if (abilityIndex < 0)
        {
            Debug.LogWarning($"{name} cast {ability.name}, but it has no catalog id, so other players will not see it. Run SummonSupport > Refresh Game Catalog to give it one.");
            return;
        }

        AbilityCastData cast = new AbilityCastData
        {
            abilityIndex = abilityIndex,
            kind = kind,
            casterPosition = castFrom,
            casterRotation = transform.rotation,
            targetPosition = targetPosition,
            aimRotation = aimRotation,
            toggledOn = toggledOn,
            priceShare = priceShare,
            sequence = ++nextCastSequence
        };
        if (targets != null) cast.SetTargets(targets);
        cast.SetSource(source);
        if (ability is ParryAbility) cast.SetWarning(GetComponent<LivingBeing>());

        if (IsServer)
        {
            CastRpc(cast);
            return;
        }

        if (cost > 0f) pendingCasts.Add((cast.sequence, cost));
        RequestCastRpc(cast);
    }

    /// <summary>
    /// Owner side: forgets casts up to <paramref name="handledSequence"/> and returns the power of the casts the
    /// host hasn't handled yet, which the host's power value doesn't include.
    /// </summary>
    public float PendingCastCost(uint handledSequence)
    {
        pendingCasts.RemoveAll(entry => entry.sequence <= handledSequence);
        float total = 0f;
        foreach (var entry in pendingCasts) total += entry.cost;
        return total;
    }

    /// <summary>On the host: seconds from showing something to a player on another machine until their answer to it is here; 0 for everyone else.</summary>
    public static float OwnerDelay(LivingBeing being)
    {
        if (!NetworkSession.IsHost || being is not PlayerStats || !being.TryGetComponent(out NetworkObject networkObject) || !networkObject.IsSpawned || networkObject.IsOwner) return 0f;
        NetworkManager manager = NetworkManager.Singleton;
        float roundTrip = manager.NetworkConfig.NetworkTransport.GetCurrentRtt(networkObject.OwnerClientId) / 1000f;
        return Mathf.Min(roundTrip + 2f / manager.NetworkConfig.TickRate, MaxOwnerDelay); // both ways wait for the next tick
    }

    /// <summary>Runs a hit that was warned of, once a parry its target pressed in time has had time to get here: at once, but for players on other machines.</summary>
    public static void WhenJudged(LivingBeing target, System.Action hit)
    {
        float delay = OwnerDelay(target);
        if (delay <= 0f) hit();
        else target.StartCoroutine(HitAfter(delay, target, hit));
    }

    private static IEnumerator HitAfter(float delay, LivingBeing target, System.Action hit)
    {
        yield return new WaitForSeconds(delay);
        if (!target.Dead) hit();
    }

    /// <summary>Ends this being's toggled abilities (beams) on every machine.</summary>
    public void ShareToggledAbilitiesCleared()
    {
        if (!IsSpawned || !IsOwner) return;

        if (IsServer) ToggledAbilitiesClearedRpc();
        else RequestToggledAbilitiesClearedRpc();
    }

    /// <summary>Host-side check before a client's cast is accepted.</summary>
    protected virtual bool CanCastOnServer(Ability ability, AbilityCastData cast, out string reason)
    {
        reason = null;
        LivingBeing caster = GetComponent<LivingBeing>();
        if (caster == null || caster.Dead)
        {
            reason = "the caster is dead";
            return false;
        }

        // Triggered abilities (the movement dash) are free and have their own timing,
        // and turning a beam off must always go through so no copy is left with it on.
        if (cast.kind == AbilityCastKind.Trigger) return true;

        if (!KnowsAbility(ability))
        {
            reason = "the caster has not learned it";
            return false;
        }

        if (ability is BeamAbility beam && (!cast.toggledOn || (Handler != null && Handler.IsToggledOn(beam)))) return true;

        if (serverCooldownEnds.TryGetValue(cast.abilityIndex, out float readyAt) && Time.time < readyAt - cooldownTolerance)
        {
            reason = $"it is on cooldown for another {readyAt - Time.time:0.00}s";
            return false;
        }

        // Same rule the owner uses before casting (AbilityHandler.HasPowerFor), with the cost after mods.
        if (Handler != null && !Handler.HasPowerFor(ability, cast.priceShare, powerTolerance))
        {
            reason = $"it costs {Handler.GetModifiedCost(ability) * cast.priceShare} power and the caster has {caster.GetAttribute(AttributeType.CurrentPower)}";
            return false;
        }

        return true;
    }

    /// <summary>Host side: whether this being may cast the ability at all. Players override it with what they have learned.</summary>
    protected virtual bool KnowsAbility(Ability ability) => true;

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestCastRpc(AbilityCastData cast)
    {
        if (cast.sequence > LastHandledCastSequence) LastHandledCastSequence = cast.sequence;

        Ability ability = GameCatalog.AbilityById(cast.abilityIndex);
        if (ability == null) return;

        if (!CanCastOnServer(ability, cast, out string reason))
        {
            // The owner already showed this cast; it gets its power back when it sees this cast handled.
            Debug.LogWarning($"Rejected {name}'s cast of {ability.name}: {reason}.");
            if (ability is BeamAbility) BeamRejectedRpc();
            return;
        }

        bool usedAbility = Replay(cast, ability);
        if (usedAbility && cast.kind == AbilityCastKind.Cast && Handler != null)
        {
            Handler.PayReplayedCastCost(ability, cast.priceShare);
            serverCooldownEnds[cast.abilityIndex] = Time.time + Handler.GetCooldownDuration(ability);
        }

        CastRpc(cast);
    }

    // Only the host drains power and deals damage, so a beam it didn't accept would stay on at its owner's for nothing.
    [Rpc(SendTo.Owner)]
    private void BeamRejectedRpc()
    {
        if (Handler != null) Handler.SwitchOffBeams();
    }

    // The host already ran this cast.
    [Rpc(SendTo.NotServer)]
    private void CastRpc(AbilityCastData cast)
    {
        if (IsOwner) return; // the owner ran it when it was cast

        Ability ability = GameCatalog.AbilityById(cast.abilityIndex);
        if (ability != null) Replay(cast, ability);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestToggledAbilitiesClearedRpc()
    {
        if (Handler != null) Handler.StopAllToggledAbilities();
        ToggledAbilitiesClearedRpc();
    }

    [Rpc(SendTo.NotServer)]
    private void ToggledAbilitiesClearedRpc()
    {
        if (IsOwner) return;
        if (Handler != null) Handler.StopAllToggledAbilities();
    }

    /// <summary>Host side: tells every client that a status effect started or ended on this being.</summary>
    public void ShareStatusEffect(StatusEffects effect, bool add, Vector3? source = null)
    {
        if (!IsSpawned || !IsServer) return;

        int effectIndex = GameCatalog.IdOf(effect);
        if (effectIndex < 0)
        {
            Debug.LogWarning($"{effect.name} on {name} has no catalog id, so clients will not see it.");
            return;
        }
        StatusEffectChangedRpc(effectIndex, add, source.HasValue, source ?? Vector3.zero);
    }

    [Rpc(SendTo.NotServer)]
    private void StatusEffectChangedRpc(int effectIndex, bool add, bool hasSource, Vector3 source)
    {
        StatusEffects effect = GameCatalog.StatusEffectById(effectIndex);
        if (effect != null && TryGetComponent(out StatusEffectHandler statusEffectHandler))
            statusEffectHandler.ApplyReplicatedStatusEffect(effect, add, hasSource ? source : (Vector3?)null);
    }

    /// <summary>Host side: shows every client an egg a brood on this being laid (see StatusEffectHandler). The host hatches it.</summary>
    public void ShareEgg(StatusEffects brood, Vector3 position)
    {
        if (!IsSpawned || !IsServer) return;
        int effectIndex = GameCatalog.IdOf(brood);
        if (effectIndex >= 0) EggLaidRpc(effectIndex, position);
    }

    [Rpc(SendTo.NotServer)]
    private void EggLaidRpc(int effectIndex, Vector3 position)
    {
        StatusEffects brood = GameCatalog.StatusEffectById(effectIndex);
        if (brood != null && TryGetComponent(out StatusEffectHandler statusEffectHandler)) statusEffectHandler.ShowEgg(brood, position);
    }

    [Rpc(SendTo.Server)]
    private void RequestActiveBeamsRpc(RpcParams rpcParams = default)
    {
        if (Handler == null) return;

        List<int> beamIndices = new List<int>();
        foreach (BeamAbility beam in Handler.ActiveBeams)
        {
            int index = GameCatalog.IdOf(beam);
            if (index >= 0) beamIndices.Add(index);
        }
        if (beamIndices.Count == 0) return;

        // While this being is linked to an ally, its beams all start there (see AbilityHandler.LinkTo).
        AbilityCastData from = default;
        from.SetSource(Handler.Link);
        ActiveBeamsRpc(beamIndices.ToArray(), from.hasSource, from.sourceId, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    // To a machine that neither runs nor owns this being, so it sees the beams already on.
    [Rpc(SendTo.SpecifiedInParams)]
    private void ActiveBeamsRpc(int[] beamIndices, bool hasSource, ulong sourceId, RpcParams rpcParams)
    {
        if (Handler == null) return;

        foreach (int index in beamIndices)
        {
            if (GameCatalog.AbilityById(index) is not BeamAbility beam) continue;

            // Beams follow the ability spawn point they start from, so the caster's current pose is all they need.
            AbilityCastData cast = new AbilityCastData
            {
                abilityIndex = index,
                kind = AbilityCastKind.Cast,
                casterPosition = transform.position,
                casterRotation = transform.rotation,
                targetPosition = transform.position,
                aimRotation = transform.rotation,
                toggledOn = true,
                hasSource = hasSource,
                sourceId = sourceId
            };
            Handler.ReplayCast(beam, cast);
        }
    }

    private bool Replay(AbilityCastData cast, Ability ability)
    {
        if (Handler == null) return false;

        // This copy of the caster is interpolated and lags behind. Line it up with where the caster really was,
        // so the cast starts there and aims the same way. NetworkTransform takes over again on its next update.
        transform.SetPositionAndRotation(cast.casterPosition, cast.casterRotation);
        return Handler.ReplayCast(ability, cast);
    }
}
