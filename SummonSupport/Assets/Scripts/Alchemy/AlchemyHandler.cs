#region Imports
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System;
using SummonSupportEvents;
using Unity.Netcode;



#endregion
public class AlchemyHandler : NetworkBehaviour
{
    #region Class Variables
    private GameObject craftedMinion;
    public GameObject minionPrefab;
    // Crafting rules come from the balance settings; the tool-based ones improve with the local player's tools (see ApplyToolScaling).
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    /// <summary>How much the local player's tools improve crafting: 1 with no tools, +ToolBonusPerTool for each.</summary>
    public static float ToolBonus { get; private set; } = 1f;

    /// <summary>Core Power a crafted minion needs for +1 health regeneration per tick.</summary>
    public static int ManaToRegenRatio => Balance.CorePowerPerHealthRegen;
    /// <summary>Max power per ability slot (see CreatureAbilityHandler.MaxAbilitySlots).</summary>
    public static int ManaToAbilityRatio => Mathf.Max(Balance.MinPowerPerAbilitySlot, Mathf.RoundToInt(Balance.PowerPerAbilitySlot / ToolBonus));
    public static float RecycleExchangeRate => Balance.RecycleReturnShare * ToolBonus;
    public static float KnowledgeGainRate => Balance.CraftingKnowledgeRate * ToolBonus;
    /// <summary>Max hitpoints a crafted minion gains per point of organ mass.</summary>
    public static float HealthScalar => Balance.HealthPerOrganMass * ToolBonus;
    public static int ElementThreshhold => Balance.ElementalMinionAffinity;



    [field: SerializeField] public float SizeScalar { get; private set; } = .1f;
    [SerializeField] public List<MinionStats> activeMinions = new List<MinionStats>();
    public static AlchemyHandler Instance { get; private set; }


    [field: SerializeField] public Transform SpawnLocation { get; private set; }

    // Online crafting: what the local player paid for each minion it asked the host to spawn.
    private uint nextCraftRequestId;
    private readonly Dictionary<uint, (Dictionary<CraftingPotential, int> potential, Element element)> pendingCrafts = new();
    // Saved minions that the host is spawning for the local player; built from their profile instead of a craft.
    private readonly Dictionary<uint, MinionProfileData> pendingSavedMinions = new();


    #endregion

    public void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    void OnEnable()
    {
        EventDeclarer.NewMinionAdded?.AddListener(AddActiveMinion);

    }
    void OnDisable()
    {
        EventDeclarer.NewMinionAdded?.RemoveListener(AddActiveMinion);
    }

    #region Crafting Minion

    #region HandleCraftingResults
    /// <summary>
    /// Crafts a minion and spawns it by the alchemy bench.
    /// </summary>
    /// <param name="combinedPotential">The selected ingredient types.</param>
    /// <param name="elementList">The list of elements which the ether will affect.</param>
    /// <returns> A description string of the resuls of crafting.</returns>
    /// 
    public string HandleCraftingResults(Dictionary<CraftingPotential, int> combinedPotential, Element element)
    {
        string craftingResults = "";

        if (!HasRoomForMinion) return NoMinionRoomMessage;
        if (combinedPotential[CraftingPotential.OrganMass] <= 0 || combinedPotential[CraftingPotential.CorePower] <= 0)
            return "A minion needs both organ mass and core power.";
        if (!AlchemyInventory.Local.CanAfford(combinedPotential))
            return "You do not have enough crafting potential for that combination.";
        // The potential is spent as the minion is built (UpgradeMinion), so ether its affinity cannot take is kept.

        if (combinedPotential.Keys.Count > 0)
        {
            if (minionPrefab != null)
            {
                Vector3 spawnPos = PlayerStats.Instance.transform.position;
                if (SpawnLocation != null) spawnPos = SpawnLocation.position;

                if (NetworkSession.IsOnline) return RequestNetworkCraft(combinedPotential, element, spawnPos);

                craftedMinion = Instantiate(minionPrefab, spawnPos, Quaternion.identity);
                MinionStats minionStats = craftedMinion.GetComponent<MinionStats>();
                craftingResults += UpgradeMinion(minionStats, combinedPotential, element);

                AddActiveMinion(minionStats);

                int knowledgeGain = AlchemyInventory.Local.GainKnowledge(element, combinedPotential);

                EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.KnowledgeGained, knowledgeGain);

                craftingResults += $"You have gained {knowledgeGain} alchemic knowledge.\n";
            }
            else throw new Exception($"Minion prefab was null when trying to craft minion");
        }
        return craftingResults;
    }
    #endregion

    /// <summary>
    /// Online: asks the host to spawn a minion that belongs to the local player. When it arrives, the minion is
    /// built from what the player paid (<see cref="CompleteNetworkCraft"/>), and the result is sent to everyone.
    /// </summary>
    private string RequestNetworkCraft(Dictionary<CraftingPotential, int> combinedPotential, Element element, Vector3 spawnPos)
    {
        uint requestId = ++nextCraftRequestId;
        pendingCrafts[requestId] = (new Dictionary<CraftingPotential, int>(combinedPotential), element);
        RequestCraftMinionRpc(spawnPos, requestId);

        int knowledgeGain = AlchemyInventory.Local.GainKnowledge(element, combinedPotential);
        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.KnowledgeGained, knowledgeGain);
        return $"Your minion is taking shape by the bench.\nYou have gained {knowledgeGain} alchemic knowledge.\n";
    }

    /// <summary>Host side: spawns a crafted minion that belongs to the player who asked for it.</summary>
    [Rpc(SendTo.Server)]
    private void RequestCraftMinionRpc(Vector3 spawnPos, uint requestId, RpcParams rpcParams = default)
    {
        ulong crafterClientId = rpcParams.Receive.SenderClientId;
        if (minionPrefab == null) throw new Exception($"Minion prefab was null when trying to craft minion");

        GameObject minion = Instantiate(minionPrefab, spawnPos, Quaternion.identity);
        if (!minion.TryGetComponent(out NetworkCreature networkCreature) || !minion.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
        {
            Destroy(minion);
            throw new Exception($"{minionPrefab.name} needs a NetworkObject and a NetworkCreature to be crafted online.");
        }
        networkCreature.SetCrafter(crafterClientId, requestId);
        networkObject.Spawn(destroyWithScene: true); // minions belong to the level; a restart rebuilds them from the save
    }

    /// <summary>Crafter side: builds a minion the host spawned for the local player, from what the player paid.</summary>
    public void CompleteNetworkCraft(MinionStats minionStats, uint requestId)
    {
        if (pendingSavedMinions.TryGetValue(requestId, out MinionProfileData savedProfile))
        {
            pendingSavedMinions.Remove(requestId);
            BuildSavedMinion(minionStats, savedProfile);
            return;
        }
        if (!pendingCrafts.TryGetValue(requestId, out var craft)) return;
        pendingCrafts.Remove(requestId);

        string results = UpgradeMinion(minionStats, craft.potential, craft.element);
        AddActiveMinion(minionStats);
        Debug.Log($"Crafted {minionStats.Name}:\n{results}");
        if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters($"{minionStats.Name} has been crafted!", 2f);
    }

    public static void HandleMinionRecycling(MinionStats minionStats)
    {
        if (minionStats == null) throw new SystemException("Minionstats is null when trying to recycle a minion");
        EventDeclarer.MinionRecycled?.Invoke(minionStats.gameObject);

        // What crafting added on top of a fresh minion is what recycling gives back (a share of it).
        MinionStats fresh = Instance != null && Instance.minionPrefab != null ? Instance.minionPrefab.GetComponent<MinionStats>() : null;
        float minionPower = Mathf.Max(0f, minionStats.MaxPower - (fresh != null ? fresh.MaxPower : 100f));
        float minionHP = Mathf.Max(0f, minionStats.MaxHP - (fresh != null ? fresh.MaxHP : 100f));
        float minionAffinity = Mathf.Max(0, GetCombinedElementValues(minionStats));

        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.CorePower, (int)(minionPower * RecycleExchangeRate)); //This should all scale in a more satosfying way
        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.EtherDensity, (int)(minionAffinity * RecycleExchangeRate));
        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.OrganMass, (int)(minionHP * RecycleExchangeRate));

        // Recycled minions are gone for good (not knocked down). Online, the host runs the minion, so it removes it.
        if (NetworkSession.IsOnline && !NetworkSession.IsAuthority && minionStats.TryGetComponent(out NetworkCreature networkCreature) && networkCreature.IsSpawned)
            networkCreature.RequestRecycle();
        else
            minionStats.TrueDeath();
    }
    private static int GetCombinedElementValues(MinionStats stats)
    {
        int combinedAffinity = 0;
        foreach (Element element in Enum.GetValues(typeof(Element)))
        {
            combinedAffinity += stats.GetBaseAffinity(element);
        }
        return combinedAffinity;
    }
    private int HandleOrganUse(MinionStats stats, int value)
    {
        int healthUpgrade = 0;
        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.OrganMass, -value);

        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.OrganMassUsed, value);
        healthUpgrade += Mathf.RoundToInt(value * HealthScalar);
        stats.ChangeAttribute(AttributeType.MaxHitpoints, healthUpgrade);
        AlterSizeByOrganNum(stats, value);

        return healthUpgrade;
    }
    private void AlterSizeByOrganNum(MinionStats stats, int organValue)
    {
        float sizeChangeScalar = organValue * SizeScalar;
        if (sizeChangeScalar > 1)
        {
            Debug.Log($"changing sie of {stats.Name} by {sizeChangeScalar}");
            stats.ScaleBody(sizeChangeScalar);
        }
    }
    private int HandleCoreUse(MinionStats stats, int value)
    {
        int powerUpgrade = 0;

        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.CorePowerUsed, value); //#TODO this should be elswehere
        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.CorePower, -value);
        stats.ChangeAttribute(AttributeType.MaxPower, value);
        stats.ChangeHealthRegeneration(value / (float)ManaToRegenRatio);
        powerUpgrade += value;

        return powerUpgrade;
    }
    /// <summary>
    /// Affinity a crafted minion gains in one of the craft's elements: the ether used, scaled by the crafter's knowledge
    /// of that element (100 knowledge = full value) and shared between the craft's elements.
    /// </summary>
    public static int EtherAffinityGain(int etherUsed, int knowledge)
    {
        return (int)(etherUsed * (knowledge * Balance.KnowledgeToAffinity) + 1);
    }

    private int HandleEtherUse(MinionStats stats, int value, Element element)
    {
        if (element == Element.None) return 0;
        Debug.Log($"trying to upgrade {stats.Name} {element} affinity by {value}");


        int elementUpgrade = 0;

        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.EtherDensityUsed, value); // #TODO this ought be elswhere

        int moddedValue = EtherAffinityGain(value, AlchemyInventory.Local.GetElementalKnowledge(element));
        int surplus = stats.ChangeAffinity(element, moddedValue);
        elementUpgrade += moddedValue;
        value -= surplus;
        AlchemyInventory.Local.IncrementElementalKnowledge(element, (int)(Balance.CraftingKnowledgeRate * value));
        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.EtherDensity, -value);


        return elementUpgrade;
    }

    /// <summary>Whether the local player has room for another minion.</summary>
    public bool HasRoomForMinion => activeMinions.Count < PlayerStats.Instance.TotalControlllableMinions;
    public const string NoMinionRoomMessage = "You already have your maximum number of minions. Upgrade your current minions, recycle and replace them, or acquire more minion slots.";

    /// <summary>
    /// Upgrades one of the local player's minions with crafting potential at the bench. Ether past what the minion's
    /// affinity can still take is not used. Returns what happened.
    /// </summary>
    public string HandleUpgradeResults(MinionStats minionStats, Dictionary<CraftingPotential, int> potentialUsed, Element element)
    {
        Dictionary<CraftingPotential, int> potential = new(potentialUsed);
        int etherRoom = LivingBeing.MaxAffinity - minionStats.GetBaseAffinity(element);
        potential[CraftingPotential.EtherDensity] = Math.Min(etherRoom, potential[CraftingPotential.EtherDensity]);
        if (!AlchemyInventory.Local.CanAfford(potential))
            return "You do not have enough crafting potential for that combination.";
        return UpgradeMinion(minionStats, potential, element);
    }

    /// <summary>Builds a minion up with crafting potential, spending it from the local player's inventory.</summary>
    public string UpgradeMinion(MinionStats minionStats, Dictionary<CraftingPotential, int> potentialUsed, Element element)
    {
        string upgradeResults = "";
        int healthUpgrade = 0;
        int powerUpgrade = 0;
        int elementUpgrade = 0;

        healthUpgrade += HandleOrganUse(minionStats, potentialUsed[CraftingPotential.OrganMass]);
        powerUpgrade += HandleCoreUse(minionStats, potentialUsed[CraftingPotential.CorePower]);

        elementUpgrade += HandleEtherUse(minionStats, potentialUsed[CraftingPotential.EtherDensity], element);

        upgradeResults += $"Health upgraded by {healthUpgrade} \n";
        upgradeResults += $"Power upgraded by {powerUpgrade} \n";
        upgradeResults += $"Elemental affinity upgraded by {elementUpgrade} \n";
        minionStats.RestoreResources();
        AddAbilitiesToCraftedMinion(minionStats);
        AlterMinionByElement(minionStats);
        if (minionStats.IsGreaterForm) upgradeResults += "It has grown into a Greater Minion!\n";

        return upgradeResults;
    }
    #region Concocting and combining abilities
    /// <summary>Teaches the local player an ability for its core power crafting cost. Returns what happened.</summary>
    public static string ConcoctAbility(Ability ability)
    {
        int price = Ability.GetCoreCraftingCost(ability);
        if (!AlchemyInventory.Local.TrySpend(CraftingPotential.CorePower, price))
            return $"You do not have sufficient core resources to concoct {ability.Name}.";

        // Minions don't learn here: on the Slot screen a minion can use any ability of an element it has enough
        // affinity in (CreatureAbilityHandler.CanSlot).
        EventDeclarer.PlayerLearnedAbility?.Invoke(ability);
        return $"You have concocted the ability {ability.name} with {price} core power!";
    }

    /// <summary>
    /// Teaches the local player the combination of two of their abilities, for (learn cost A + learn cost B) x
    /// CombinedCostScalar core power. Returns whether it did, and what happened.
    /// </summary>
    public static bool CombineAbilities(Ability first, Ability second, ComboOrder order, out string result)
    {
        CombinedAbility combo = CombinedAbility.Get(first, second, order, out result);
        if (combo == null) return false;
        if (PlayerStats.Instance.abilityHandler.Abilities.Contains(combo))
        {
            result = $"You already know {combo.Name}.";
            return false;
        }

        int price = CombinedAbility.GetConcoctPrice(first, second);
        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (!AlchemyInventory.Local.TrySpend(CraftingPotential.CorePower, price))
        {
            result = $"Combining {first.Name} and {second.Name} costs {price} core power; you have {corePower}.";
            return false;
        }

        EventDeclarer.PlayerLearnedAbility?.Invoke(combo);
        result = $"You have combined them into {combo.Name} for {price} core power! Place it in a slot under Set Slot.";
        return true;
    }
    #endregion

    #region Give Minions Abilities
    private void AddAbilitiesToCraftedMinion(MinionStats minionStats)
    {
        CreatureAbilityHandler abilityHandler = minionStats.GetComponent<CreatureAbilityHandler>();
        // One slot per ManaToAbilityRatio max power (see CreatureAbilityHandler.MaxAbilitySlots); only fill the empty ones.
        int powerInt = abilityHandler.MaxAbilitySlots - abilityHandler.SlottedAbilities.Count;
        Element element = minionStats.GetHighestAffinity(out float dontCare);
        if (element != Element.None)
            abilityHandler.LearnElementalAbilities(powerInt, element);
        else abilityHandler.LearnPhysicalAbilities(powerInt, PhysicalType.Slashing);


    }





    #endregion
    private void AlterMinionByElement(MinionStats stats)
    {
        Element strongestElement = stats.GetHighestAffinity(out float value);
        string nameModifier;
        Debug.Log($"Strongest Element : {strongestElement}, Value : {value}");

        if (!stats.RefreshForm())
            Debug.LogWarning($"{stats.name} has no configured ElementalAppearance, so its look won't show its element.", stats);
        if (strongestElement != Element.None && stats.GetBaseAffinity(strongestElement) > ElementThreshhold)
        {
            nameModifier = strongestElement.ToString();
            stats.SetName(nameModifier + " Elemental");
            EventDeclarer.RenameMinion.Invoke(stats);
        }
        else stats.SetName("Flesh Atronach");
    }


    #endregion

    #region set Class Variable functions
    /// <summary>
    /// Sets the tool-based crafting scalars from the number of tools the local player knows: each tool improves each
    /// of them by the balance settings' ToolBonusPerTool, the same for the first tool as for the tenth.
    /// Gives the same result however often it runs. Called by the local player's AlchemyInventory.
    /// </summary>
    public static void ApplyToolScaling(int toolsKnown)
    {
        ToolBonus = ToolBonusFor(toolsKnown);
    }

    public static float ToolBonusFor(int toolsKnown) => 1f + Balance.ToolBonusPerTool * Mathf.Max(0, toolsKnown);
    public GameObject SpawnMinion(Vector3 location, Quaternion rotation)
    {
        GameObject minion = Instantiate(minionPrefab, location, rotation);

        return minion;
    }

    /// <summary>
    /// Where a minion arriving with the player stands: <paramref name="distance"/> beside them, fanning out for each
    /// further one (<paramref name="index"/>), on the NavMesh if there is one nearby.
    /// </summary>
    public static Vector3 SpotBeside(Transform player, float distance, int index)
    {
        Vector3 offset = Quaternion.AngleAxis(90f + index * 45f, Vector3.up) * player.forward * distance;
        Vector3 position = player.position + offset;
        return UnityEngine.AI.NavMesh.SamplePosition(position, out UnityEngine.AI.NavMeshHit hit, distance * 2f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : position;
    }

    /// <summary>
    /// Brings back a minion from a save for the local player. Online the host spawns it, like a crafted minion,
    /// and this machine builds it from the saved profile when it arrives (see CompleteNetworkCraft).
    /// </summary>
    public void RestoreSavedMinion(MinionData minionData)
    {
        if (NetworkSession.IsOnline)
        {
            uint requestId = ++nextCraftRequestId;
            pendingSavedMinions[requestId] = minionData.profile;
            RequestCraftMinionRpc(minionData.location, requestId);
            return;
        }

        GameObject minion = SpawnMinion(minionData.location, minionData.rotation);
        if (minion.TryGetComponent(out MinionStats minionStats)) StartCoroutine(BuildSavedMinionWhenReady(minionStats, minionData.profile));
    }

    private IEnumerator BuildSavedMinionWhenReady(MinionStats minionStats, MinionProfileData profile)
    {
        yield return null; // let the minion's Start run first
        if (minionStats != null) BuildSavedMinion(minionStats, profile);
    }

    private void BuildSavedMinion(MinionStats minionStats, MinionProfileData profile)
    {
        profile.ApplyTo(minionStats);
        minionStats.RestoreResources();
        AddActiveMinion(minionStats);
    }
    public void AddActiveMinion(MinionStats minion)
    {
        Debug.Log($"attempting to add Active minion: {minion.name}");

        if (!activeMinions.Contains(minion))
        {
            Debug.Log($"Indeed adding Active minion: {minion.Name}");

            activeMinions.Add(minion);
            EventDeclarer.NewMinionAdded?.Invoke(minion);
        }
    }
    public void RemoveActiveMinion(MinionStats minion)
    {
        activeMinions.Remove(minion);

    }

    #endregion




}
