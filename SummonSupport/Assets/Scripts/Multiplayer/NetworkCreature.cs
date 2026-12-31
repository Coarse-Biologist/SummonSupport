using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Network side of every creature (enemies, minions, guards and villagers) and of villagers' cottages. The host runs
/// creature AI and combat, and sends hitpoints to the clients.
///
/// Minions also belong to the player who crafted them (<see cref="CrafterClientId"/>). The host still runs a
/// minion's AI, which follows its crafter's player. The crafter's machine decides what the minion is
/// (MinionProfileData) and sends it to the host, which passes it on to everyone; the crafter commands,
/// recycles and upgrades its own minions through the host.
///
/// Guards (GuardStats) can be asked by any player to come along; the host shares who a guard goes with and whether its
/// village is under attack, and that player commands it through the host like a minion.
///
/// Villagers (VillagerStats): the host shares who each is (its character) and its mood, so clients see it hide.
///
/// Bosses (BossStats): the host shares where the fight stands (its stage), so every player sees the boss bar and the
/// stage announcements.
/// </summary>
[DisallowMultipleComponent]
public class NetworkCreature : NetworkCombatant
{
    private const float ProfilePushInterval = 0.5f;

    private readonly NetworkVariable<NetworkVitals> vitals = new();
    // A minion's or guard's power (x) and its maximum (y), for the bars; nobody sees that of other creatures.
    private readonly NetworkVariable<Vector2> power = new();
    // The host picks an enemy's element when it spawns; clients need it to show the enemy's elemental look.
    // (Minions share all their affinities through MinionProfileData instead.)
    private readonly NetworkVariable<NetworkAffinity> strongestAffinity = new();

    // Set by the host before the minion spawns. Minions nobody crafted belong to the host.
    private readonly NetworkVariable<ulong> crafterClientId = new(NetworkManager.ServerClientId);
    // Matches a minion to the crafting request that made it, so the crafter knows which minion to build.
    private readonly NetworkVariable<uint> craftRequestId = new();

    private static readonly List<NetworkCreature> spawnedMinions = new();

    private MinionStats minionStats;
    private bool craftStarted;
    private float profilePushTimer;
    private MinionProfileData? lastProfile;

    public ulong LastAttackerClientId { get; private set; } = NetworkManager.ServerClientId;

    public ulong CrafterClientId => crafterClientId.Value;

    private bool IsMinion => minionStats != null;

    /// <summary>True on the machine of the player who crafted this minion.</summary>
    private bool IsCraftedByLocalPlayer => IsSpawned && crafterClientId.Value == NetworkManager.LocalClientId;

    private void Awake()
    {
        minionStats = GetComponent<MinionStats>();
    }

    public void RecordAttacker(ulong clientId)
    {
        LastAttackerClientId = clientId;
    }

    // Host: what SetCrafter was given, shared as the minion spawns (clients get it with the minion).
    private (ulong clientId, uint requestId)? crafter;

    /// <summary>Host side: who crafted this minion. Call before spawning it.</summary>
    public void SetCrafter(ulong clientId, uint requestId) => crafter = (clientId, requestId);

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer && crafter.HasValue)
        {
            crafterClientId.Value = crafter.Value.clientId;
            craftRequestId.Value = crafter.Value.requestId;
        }
        vitals.OnValueChanged += OnVitalsChanged;
        power.OnValueChanged += OnPowerChanged;
        strongestAffinity.OnValueChanged += OnStrongestAffinityChanged;
        crafterClientId.OnValueChanged += OnCrafterChanged;
        craftRequestId.OnValueChanged += OnCraftRequestChanged;
        if (!IsServer)
        {
            ApplyVitals(vitals.Value);
            ApplyPower(power.Value);
        }

        if (!IsMinion && IsServer) strongestAffinity.Value = NetworkAffinity.StrongestOf(GetComponent<LivingBeing>());
        else if (!IsMinion) ApplyStrongestAffinity(strongestAffinity.Value);
        // Refresh on the host too: colors are seeded from the NetworkObjectId, which exists only from now on.
        ElementalAppearance.TryRefresh(GetComponent<LivingBeing>());

        if (IsMinion)
        {
            spawnedMinions.Add(this);
            TryStartCrafting();
            if (!IsServer && !IsCraftedByLocalPlayer) RequestMinionProfileRpc();
        }

        SpawnVillager();
        SpawnGuard();
        SpawnBoss();

        if (IsServer) return;

        foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
        {
            if (behaviour is NetworkBehaviour) continue;
            if (behaviour.GetType().Name.StartsWith("AI")) behaviour.enabled = false;
        }

        NavMeshAgent agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;
    }

    public override void OnNetworkDespawn()
    {
        vitals.OnValueChanged -= OnVitalsChanged;
        power.OnValueChanged -= OnPowerChanged;
        strongestAffinity.OnValueChanged -= OnStrongestAffinityChanged;
        crafterClientId.OnValueChanged -= OnCrafterChanged;
        craftRequestId.OnValueChanged -= OnCraftRequestChanged;
        villagerMood.OnValueChanged -= OnVillagerMoodChanged;
        guardLeaderClientId.OnValueChanged -= OnGuardLeaderChanged;
        guardOnDuty.OnValueChanged -= OnGuardOnDutyChanged;
        bossFightStage.OnValueChanged -= OnBossFightStageChanged;
        spawnedMinions.Remove(this);
    }

    private void Update()
    {
        if (!IsSpawned) return;
        if (IsServer) PushVitals();
        if (IsMinion && IsCraftedByLocalPlayer) PushMinionProfile();
    }

    private void PushVitals()
    {
        LivingBeing being = GetComponent<LivingBeing>();
        NetworkVitals current = new NetworkVitals
        {
            current = being.GetAttribute(AttributeType.CurrentHitpoints),
            max = being.GetAttribute(AttributeType.MaxHitpoints),
            overshield = being.GetAttribute(AttributeType.Overshield),
            dead = being.Dead
        };
        if (!current.SameAs(vitals.Value)) vitals.Value = current;

        if (being is not (MinionStats or GuardStats)) return;
        Vector2 currentPower = new(being.GetAttribute(AttributeType.CurrentPower), being.GetAttribute(AttributeType.MaxPower));
        if (currentPower != power.Value) power.Value = currentPower;
    }

    /// <summary>Host side: shows every client the loot this enemy dropped, so each player can roll their knowledge too.</summary>
    public void ShareDefeatLoot(Element strongestElement, float affinityValue, LootDropData[] drops)
    {
        if (!IsSpawned || !IsServer) return;
        DefeatLootClientRpc(strongestElement, affinityValue, drops);
    }

    [ClientRpc]
    private void DefeatLootClientRpc(Element strongestElement, float affinityValue, LootDropData[] drops)
    {
        if (IsServer || LootSpawnHandler.Instance == null) return;
        LootSpawnHandler.Instance.ApplyRemoteLoot(strongestElement, affinityValue, drops);
    }

    private void OnStrongestAffinityChanged(NetworkAffinity previous, NetworkAffinity next)
    {
        if (!IsServer && !IsMinion) ApplyStrongestAffinity(next);
    }

    private void ApplyStrongestAffinity(NetworkAffinity next)
    {
        if (next.element == Element.None) return;
        LivingBeing being = GetComponent<LivingBeing>();
        being.SetAffinity(next.element, next.value);
        if (!ElementalAppearance.TryRefresh(being)) ColorChanger.ChangeElementalIndicatorByAffinity(being);
    }

    private void OnVitalsChanged(NetworkVitals previous, NetworkVitals next)
    {
        if (!IsServer) ApplyVitals(next);
    }

    private void ApplyVitals(NetworkVitals next)
    {
        if (next.max <= 0) return; // the host hasn't sent this creature's hitpoints yet

        // A crafter decides its own minions' maximum hitpoints (see MinionProfileData).
        bool keepOwnMax = IsMinion && IsCraftedByLocalPlayer;
        LivingBeing being = GetComponent<LivingBeing>();
        being.ApplyReplicatedHitpoints(next.current, keepOwnMax ? (float?)null : next.max, next.overshield);

        // Clients show the deaths of beings that stay where they fell (downed minions, guards and villagers, so any
        // player can resurrect them; collapsed cottages) and their getting back up. The host removes the others.
        if (next.dead && !being.Dead && being.RemainsWhenDead) being.Die();
        else if (!next.dead && being.Dead && being is I_Downable downable) downable.ApplyReplicatedResurrection();
    }

    private void OnPowerChanged(Vector2 previous, Vector2 next)
    {
        if (!IsServer) ApplyPower(next);
    }

    private void ApplyPower(Vector2 next)
    {
        if (next.y <= 0) return; // the host hasn't sent it yet, or this creature's isn't shared
        // A crafter decides its own minions' maximum power (see MinionProfileData).
        bool keepOwnMax = IsMinion && IsCraftedByLocalPlayer;
        GetComponent<LivingBeing>().ApplyReplicatedPower(next.x, keepOwnMax ? (float?)null : next.y);
    }

    #region Minion ownership

    /// <summary>True if the minion is the local player's: always offline, and online if they crafted it.</summary>
    public static bool IsLocalPlayersMinion(LivingBeing minion)
    {
        if (minion == null) return false;
        if (!NetworkSession.IsOnline || !minion.TryGetComponent(out NetworkCreature networkCreature) || !networkCreature.IsSpawned) return true;
        return networkCreature.IsCraftedByLocalPlayer;
    }

    /// <summary>The player a minion follows and protects: its crafter's player on the host, the local player otherwise.</summary>
    public static PlayerStats LeaderOf(LivingBeing minion)
    {
        if (minion != null && NetworkSession.IsOnline && NetworkManager.Singleton.IsServer
            && minion.TryGetComponent(out NetworkCreature networkCreature) && networkCreature.IsSpawned)
        {
            NetworkObject crafterPlayer = NetworkManager.Singleton.SpawnManager.GetPlayerNetworkObject(networkCreature.CrafterClientId);
            if (crafterPlayer != null && crafterPlayer.TryGetComponent(out PlayerStats crafterStats)) return crafterStats;
        }
        return PlayerStats.Instance;
    }

    /// <summary>The player who crafted a minion, on any machine. Null if they are not here (they left, or are still joining).</summary>
    public static PlayerStats CrafterOf(MinionStats minion)
    {
        if (!NetworkSession.IsOnline || !minion.TryGetComponent(out NetworkCreature networkCreature) || !networkCreature.IsSpawned) return PlayerStats.Instance;
        NetworkObject crafterPlayer = NetworkManager.Singleton.SpawnManager.GetPlayerNetworkObject(networkCreature.CrafterClientId);
        return crafterPlayer != null ? crafterPlayer.GetComponent<PlayerStats>() : null;
    }

    /// <summary>Puts the minions a player crafted into the list, the fallen included, on any machine.</summary>
    public static void CollectMinionsOf(PlayerStats player, List<MinionStats> minions)
    {
        minions.Clear();
        if (player == null) return;
        if (NetworkSession.IsOnline && player.TryGetComponent(out NetworkPlayer networkPlayer) && networkPlayer.IsSpawned)
        {
            foreach (NetworkCreature creature in spawnedMinions)
                if (creature.CrafterClientId == networkPlayer.OwnerClientId) minions.Add(creature.minionStats);
        }
        else if (AlchemyHandler.Instance != null) minions.AddRange(AlchemyHandler.Instance.activeMinions);
    }

    /// <summary>The minions that share a leader with this minion, including itself.</summary>
    public static List<LivingBeing> FellowMinionsOf(LivingBeing minion)
    {
        List<LivingBeing> fellows = new();
        if (minion != null && NetworkSession.IsOnline && minion.TryGetComponent(out NetworkCreature networkCreature) && networkCreature.IsSpawned)
        {
            foreach (NetworkCreature other in spawnedMinions)
                if (other.CrafterClientId == networkCreature.CrafterClientId) fellows.Add(other.minionStats);
            return fellows;
        }
        if (AlchemyHandler.Instance != null) fellows.AddRange(AlchemyHandler.Instance.activeMinions);
        return fellows;
    }

    // The host sets these before spawning, so they normally arrive with the minion; these cover a late arrival.
    private void OnCrafterChanged(ulong previous, ulong next)
    {
        if (IsMinion && IsCraftedByLocalPlayer && AlchemyHandler.Instance != null) AlchemyHandler.Instance.AddActiveMinion(minionStats);
        TryStartCrafting();
    }

    private void OnCraftRequestChanged(uint previous, uint next)
    {
        TryStartCrafting();
    }

    /// <summary>Crafter side: builds the minion the crafter asked for, once.</summary>
    private void TryStartCrafting()
    {
        if (craftStarted || !IsMinion || !IsCraftedByLocalPlayer || craftRequestId.Value == 0) return;
        craftStarted = true;
        StartCoroutine(FinishCraftingWhenReady());
    }

    private IEnumerator FinishCraftingWhenReady()
    {
        yield return null; // let the minion's Start run first
        if (AlchemyHandler.Instance != null) AlchemyHandler.Instance.CompleteNetworkCraft(minionStats, craftRequestId.Value);
    }

    #endregion

    #region Minion profile

    /// <summary>Crafter side: sends the minion's profile on whenever it changes.</summary>
    private void PushMinionProfile()
    {
        profilePushTimer -= Time.unscaledDeltaTime;
        if (profilePushTimer > 0f) return;
        profilePushTimer = ProfilePushInterval;

        MinionProfileData profile = MinionProfileData.Read(minionStats);
        if (lastProfile.HasValue && lastProfile.Value.Equals(profile)) return;
        lastProfile = profile;

        if (IsServer) MinionProfileRpc(profile, RpcTarget.NotServer);
        else SubmitMinionProfileRpc(profile);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitMinionProfileRpc(MinionProfileData profile, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != CrafterClientId) return;
        lastProfile = profile;
        ApplyMinionProfile(profile);
        MinionProfileRpc(profile, RpcTarget.NotServer);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestMinionProfileRpc(RpcParams rpcParams = default)
    {
        if (!lastProfile.HasValue) return; // not crafted yet; the profile comes to everyone when it is
        MinionProfileRpc(lastProfile.Value, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    // To clients only: the host has applied it already.
    [Rpc(SendTo.SpecifiedInParams)]
    private void MinionProfileRpc(MinionProfileData profile, RpcParams rpcParams)
    {
        if (IsCraftedByLocalPlayer) return;
        ApplyMinionProfile(profile);
    }

    private void ApplyMinionProfile(MinionProfileData profile)
    {
        profile.ApplyTo(minionStats);
    }

    /// <summary>Crafter side: fills the minion's hitpoints and power on the host, with the crafter's maximums.</summary>
    public void RequestRestoreResources()
    {
        if (!IsSpawned || IsServer || !IsMinion || !IsCraftedByLocalPlayer) return;
        lastProfile = MinionProfileData.Read(minionStats);
        RestoreResourcesRpc(lastProfile.Value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RestoreResourcesRpc(MinionProfileData profile, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != CrafterClientId) return;
        lastProfile = profile;
        ApplyMinionProfile(profile);
        minionStats.RestoreResources();
        MinionProfileRpc(profile, RpcTarget.NotServer);
    }

    #endregion

    #region Minion commands, recycling and resurrection

    /// <summary>The client whose commands this creature takes: a minion's crafter, or the player a guard goes with.</summary>
    private ulong CommanderClientId => IsMinion ? crafterClientId.Value : guardLeaderClientId.Value;

    /// <summary>Commander side: sends an order for this minion or guard to the host, which runs its AI.</summary>
    public void SendOrder(MinionOrder order)
    {
        if (!IsSpawned) return;

        NetworkObjectReference targetReference = ReferenceTo(order.Target != null ? order.Target.gameObject : null);
        NetworkObjectReference interactableReference = ReferenceTo(order.Interactable);
        OrderRpc(order.Kind, order.Destination, targetReference, interactableReference);
    }

    // Interactables that are not NetworkObjects arrive as a default reference, and the host finds the nearest one
    // at the order's destination.
    private static NetworkObjectReference ReferenceTo(GameObject gameObject)
    {
        if (gameObject != null && gameObject.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned)
            return networkObject;
        return default;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void OrderRpc(MinionOrderKind kind, Vector3 destination, NetworkObjectReference targetReference,
        NetworkObjectReference interactableReference, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != CommanderClientId) return;

        LivingBeing target = null;
        if (targetReference.TryGet(out NetworkObject targetObject))
            target = targetObject.GetComponent<LivingBeing>();

        GameObject interactable = null;
        if (interactableReference.TryGet(out NetworkObject interactableObject))
            interactable = interactableObject.gameObject;

        MinionOrder order;
        switch (kind)
        {
            case MinionOrderKind.Attack:
                if (target == null || target.Dead) return;
                order = MinionOrder.Attack(target);
                break;

            case MinionOrderKind.MoveTo:
                order = MinionOrder.MoveTo(destination);
                break;

            case MinionOrderKind.Interact:
                order = MinionOrder.Interact(destination, interactable);
                break;

            default:
                order = MinionOrder.Follow;
                break;
        }

        CommandMinion.ApplyOrder(GetComponent<LivingBeing>(), order);
    }

    /// <summary>Crafter side: has the host remove this minion for good after the crafter recycled it.</summary>
    public void RequestRecycle()
    {
        if (IsSpawned) RecycleRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RecycleRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != CrafterClientId) return;
        minionStats.TrueDeath();
    }

    /// <summary>
    /// Host: this minion struck an enemy down. Its crafter's machine hears of it, as that one decides what the minion
    /// becomes (see MinionProfileData).
    /// </summary>
    public void ShareDefeat() => DefeatRpc(RpcTarget.Single(CrafterClientId, RpcTargetUse.Temp));

    [Rpc(SendTo.SpecifiedInParams)]
    private void DefeatRpc(RpcParams rpcParams) => FormulaHooks.MinionDefeatedEnemy(minionStats);

    /// <summary>Any player can resurrect a downed minion or guard; the host does it, and everyone sees it.</summary>
    public void RequestResurrect()
    {
        if (IsSpawned) ResurrectRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ResurrectRpc()
    {
        LivingBeing being = GetComponent<LivingBeing>();
        if (being.Dead && being is I_Downable downable) downable.Resurrect();
    }

    #endregion

    #region Guards

    /// <summary>No player: a guard nobody asked to come along.</summary>
    public const ulong NoLeader = ulong.MaxValue;

    // Set by the host: the player a guard goes with, and whether its village is under attack (it ignores that player meanwhile).
    private readonly NetworkVariable<ulong> guardLeaderClientId = new(NoLeader);
    private readonly NetworkVariable<bool> guardOnDuty = new();

    public ulong GuardLeaderClientId => guardLeaderClientId.Value;
    public bool GuardOnDuty => guardOnDuty.Value;

    // Clients: a guard's prompt follows who it goes with and whether it is on duty.
    private void SpawnGuard()
    {
        if (IsServer || !TryGetComponent(out GuardStats _)) return;
        guardLeaderClientId.OnValueChanged += OnGuardLeaderChanged;
        guardOnDuty.OnValueChanged += OnGuardOnDutyChanged;
    }

    private void OnGuardLeaderChanged(ulong previous, ulong next) => GetComponent<GuardStats>().RefreshPrompt();
    private void OnGuardOnDutyChanged(bool previous, bool next) => GetComponent<GuardStats>().RefreshPrompt();

    /// <summary>Host side: shares who a guard goes with and whether it is on duty.</summary>
    public void ShareGuardState(ulong leaderClientId, bool onDuty)
    {
        if (!IsSpawned || !IsServer) return;
        guardLeaderClientId.Value = leaderClientId;
        guardOnDuty.Value = onDuty;
    }

    /// <summary>Client side: the local player asks the guard to come along, or to go back to its post.</summary>
    public void AskGuard()
    {
        if (IsSpawned) AskGuardRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void AskGuardRpc(RpcParams rpcParams = default)
    {
        ulong asker = rpcParams.Receive.SenderClientId;
        NetworkObject askerPlayer = NetworkManager.SpawnManager.GetPlayerNetworkObject(asker);
        if (askerPlayer == null || !askerPlayer.TryGetComponent(out PlayerStats askerStats) || !TryGetComponent(out GuardStats guard)) return;
        string answer = guard.Answer(askerStats);
        if (!string.IsNullOrEmpty(answer)) GuardAnswerRpc(answer, RpcTarget.Single(asker, RpcTargetUse.Temp));
    }

    // To the player who asked: what the guard says.
    [Rpc(SendTo.SpecifiedInParams)]
    private void GuardAnswerRpc(string answer, RpcParams rpcParams)
    {
        if (TryGetComponent(out GuardStats guard)) guard.Say(answer);
    }

    #endregion

    #region Villagers

    // Set by the host: which line of its village's lore a villager says, how it looks, and its mood (hiding hides it).
    private readonly NetworkVariable<VillagerLine> villagerLine = new(VillagerLine.None);
    private readonly NetworkVariable<int> villagerLookSeed = new();
    private readonly NetworkVariable<VillagerMood> villagerMood = new();

    // The host shares the line and looks its villager was configured with; clients take them, and the mood it is in.
    private void SpawnVillager()
    {
        if (!TryGetComponent(out VillagerStats villager)) return;
        villagerMood.OnValueChanged += OnVillagerMoodChanged;
        if (IsServer)
        {
            villagerLine.Value = villager.Line;
            villagerLookSeed.Value = villager.LookSeed;
            villagerMood.Value = villager.Mood;
            return;
        }
        villager.SetLine(villagerLine.Value);
        villager.SetLook(villagerLookSeed.Value);
        villager.ApplyMood(villagerMood.Value);
    }

    /// <summary>Host side: shares a villager's mood.</summary>
    public void ShareVillagerMood(VillagerMood mood)
    {
        if (IsSpawned && IsServer) villagerMood.Value = mood;
    }

    private void OnVillagerMoodChanged(VillagerMood previous, VillagerMood next)
    {
        if (!IsServer && TryGetComponent(out VillagerStats villager)) villager.ApplyMood(next);
    }

    #endregion

    #region Bosses

    // Set by the host: where a boss's fight stands (BossStats.FightStage: a stage, NotFighting or Defeated).
    private readonly NetworkVariable<int> bossFightStage = new(BossStats.NotFighting);

    // Set by the host: the gate into a boss's arena, so every machine knows when the boss can be targeted.
    private readonly NetworkVariable<NetworkObjectReference> bossGate = new();

    // Clients take the fight as it stands when the boss arrives, and every change after.
    private void SpawnBoss()
    {
        if (!TryGetComponent(out BossStats boss)) return;
        bossFightStage.OnValueChanged += OnBossFightStageChanged;
        if (IsServer)
        {
            bossFightStage.Value = boss.FightStage;
            if (boss.Gate != null) bossGate.Value = boss.Gate.NetworkObject;
        }
        else boss.ApplyFightStage(bossFightStage.Value);
    }

    /// <summary>
    /// The gate into this boss's arena, as the host shared it; null if it has none or the gate is not spawned on this
    /// machine yet (a player joining may get the boss before the gate).
    /// </summary>
    public DoorHandler BossGate => bossGate.Value.NetworkObjectId != 0 && bossGate.Value.TryGet(out NetworkObject door) ? door.GetComponent<DoorHandler>() : null;

    /// <summary>Host side: shares where a boss's fight stands.</summary>
    public void ShareBossFightStage(int stage)
    {
        if (IsSpawned && IsServer) bossFightStage.Value = stage;
    }

    private void OnBossFightStageChanged(int previous, int next)
    {
        if (!IsServer && TryGetComponent(out BossStats boss)) boss.ApplyFightStage(next);
    }

    #endregion
}
