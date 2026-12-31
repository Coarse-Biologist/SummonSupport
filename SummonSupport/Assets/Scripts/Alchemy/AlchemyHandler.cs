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
    // Crafting rules come from the balance settings; the tool-based ones improve with the tools the party has made (PartyLessons).
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    /// <summary>How much the party's alchemy tools improve crafting: 1 with no tools, +ToolBonusPerTool for each, the same for the first as for the tenth.</summary>
    public static float ToolBonus => ToolBonusFor(PartyLessons.ToolsMadeCount);

    /// <summary>Core Power a crafted minion needs for +1 health regeneration per tick.</summary>
    public static int ManaToRegenRatio => Balance.CorePowerPerHealthRegen;
    /// <summary>Max power per ability slot (see CreatureAbilityHandler.MaxAbilitySlots).</summary>
    public static int ManaToAbilityRatio => Mathf.Max(Balance.MinPowerPerAbilitySlot, Mathf.RoundToInt(Balance.PowerPerAbilitySlot / ToolBonus));
    public static float RecycleExchangeRate => Balance.RecycleReturnShare * ToolBonus;
    public static float KnowledgeGainRate => Balance.CraftingKnowledgeRate * ToolBonus;
    /// <summary>Max hitpoints a crafted minion gains per point of organ mass.</summary>
    public static float HealthScalar => Balance.HealthPerOrganMass * ToolBonus * PartyLessons.Multiplier(PartyImprovement.OrganEfficiency);
    /// <summary>Max power a crafted minion gains per point of core power.</summary>
    public static float PowerScalar => PartyLessons.Multiplier(PartyImprovement.CoreEfficiency);
    public static int ElementThreshhold => Balance.ElementalMinionAffinity;



    [field: SerializeField] public float SizeScalar { get; private set; } = .1f;
    [SerializeField] public List<MinionStats> activeMinions = new List<MinionStats>();
    public static AlchemyHandler Instance { get; private set; }



    // Online crafting: what the local player pays for each minion it asked the host to spawn.
    private uint nextCraftRequestId;
    private readonly Dictionary<uint, (Dictionary<CraftingPotential, int> potential, Element element, float priceShare)> pendingCrafts = new();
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
    /// <summary>How much of a crafting potential the bench puts into a minion at a time.</summary>
    public const int PotentialStep = 10;

    /// <summary>Crafts a minion and spawns it by the alchemy bench. Returns whether it did.</summary>
    /// <param name="combinedPotential">How much of each crafting potential goes in.</param>
    /// <param name="element">The element the ether goes to; without one the ether is kept.</param>
    /// <param name="spawnPos">Where the minion appears: by the bench it was crafted at.</param>
    /// <param name="result">What happened, or why nothing did, for the player.</param>
    public bool HandleCraftingResults(Dictionary<CraftingPotential, int> combinedPotential, Element element, Vector3 spawnPos, out string result)
    {
        if (!HasRoomForMinion)
        {
            result = NoMinionRoomMessage;
            return false;
        }
        if (combinedPotential[CraftingPotential.OrganMass] <= 0 || combinedPotential[CraftingPotential.CorePower] <= 0)
        {
            result = $"No minion crafted. It needs at least {PotentialStep} organ mass and {PotentialStep} core power.";
            return false;
        }
        float priceShare = FormulaHooks.CraftPriceShare(CraftKind.Minion);
        if (!AlchemyInventory.Local.CanAfford(PriceOf(combinedPotential, priceShare)))
        {
            result = "No minion crafted. You do not have enough crafting potential for that combination.";
            return false;
        }
        if (minionPrefab == null) throw new Exception($"Minion prefab was null when trying to craft minion");

        // The potential is spent as the minion is built (UpgradeMinion), so ether its affinity cannot take is kept.
        if (NetworkSession.IsOnline)
        {
            result = RequestNetworkCraft(combinedPotential, element, spawnPos, priceShare);
            FormulaHooks.Crafted();
            return true;
        }

        int knowledgeBefore = AlchemyInventory.Local.GetElementalKnowledge(element);
        craftedMinion = Instantiate(minionPrefab, spawnPos, Quaternion.identity);
        MinionStats minionStats = craftedMinion.GetComponent<MinionStats>();
        minionStats.StartPotentialRecord();
        MinionUpgrade built = UpgradeMinion(minionStats, combinedPotential, element, priceShare);
        FormulaHooks.Crafted();
        AddActiveMinion(minionStats);
        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.MinionsCrafted, 1);
        int knowledgeGain = AlchemyInventory.Local.GainKnowledge(element, combinedPotential);
        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.KnowledgeGained, knowledgeGain);

        int slots = minionStats.GetComponent<CreatureAbilityHandler>().MaxAbilitySlots;
        result = $"{minionStats.Name} crafted: {minionStats.MaxHP:0} health, {minionStats.MaxPower:0} power, {slots} ability slot{(slots == 1 ? "" : "s")}.";
        if (minionStats.IsGreaterForm) result += "\nIt has grown into a Greater Minion!";
        result += KnowledgeNote(element, AlchemyInventory.Local.GetElementalKnowledge(element) - knowledgeBefore);
        result += UnusedEtherNote(minionStats.Name, element, combinedPotential[CraftingPotential.EtherDensity] - built.EtherUsed);
        return true;
    }

    // What a craft taught, on a line of its own.
    private static string KnowledgeNote(Element element, int knowledgeGain) => element == Element.None
        ? "\nNo knowledge gained, because no element was chosen."
        : $"\nYou gained {knowledgeGain} {element} knowledge.";

    // Why some of the ether put in was not used, on a line of its own; empty if all of it was.
    private static string UnusedEtherNote(string minionName, Element element, int unusedEther)
    {
        if (unusedEther <= 0) return "";
        return element == Element.None
            ? $"\nThe {unusedEther} ether was retained, because no element was chosen."
            : $"\nThe {unusedEther} ether was retained, because {minionName}'s {element} affinity is full.";
    }
    #endregion

    /// <summary>
    /// Online: asks the host to spawn a minion that belongs to the local player. When it arrives, the minion is
    /// built from what the player paid (<see cref="CompleteNetworkCraft"/>), and the result is sent to everyone.
    /// </summary>
    private string RequestNetworkCraft(Dictionary<CraftingPotential, int> combinedPotential, Element element, Vector3 spawnPos, float priceShare)
    {
        uint requestId = ++nextCraftRequestId;
        pendingCrafts[requestId] = (new Dictionary<CraftingPotential, int>(combinedPotential), element, priceShare);
        RequestCraftMinionRpc(spawnPos, requestId);

        int knowledgeGain = AlchemyInventory.Local.GainKnowledge(element, combinedPotential);
        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.KnowledgeGained, knowledgeGain);
        string result = "Your minion is taking shape by the bench." + KnowledgeNote(element, knowledgeGain);
        return element == Element.None ? result + UnusedEtherNote("", element, combinedPotential[CraftingPotential.EtherDensity]) : result;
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

        minionStats.StartPotentialRecord();
        UpgradeMinion(minionStats, craft.potential, craft.element, craft.priceShare);
        AddActiveMinion(minionStats);
        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.MinionsCrafted, 1);
        if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters($"{minionStats.Name} has been crafted!", 2f);
    }

    /// <summary>
    /// What recycling the minion gives back: a share of the potential paid for it, RecycleExchangeRate plus what Formulas add,
    /// and never more than all of it.
    /// </summary>
    public static Dictionary<CraftingPotential, int> RecycleReturn(MinionStats minionStats)
    {
        float share = Mathf.Min(1f, RecycleExchangeRate + FormulaHooks.RecycleBonus());
        Dictionary<CraftingPotential, int> given = new();
        foreach (KeyValuePair<CraftingPotential, int> paid in minionStats.PotentialPaid ?? EstimatePotentialPaid(minionStats))
            given[paid.Key] = (int)(paid.Value * share);
        return given;
    }

    // For minions nobody recorded the price of (starting minions, and those of older saves): what crafting added on top of a fresh minion.
    private static Dictionary<CraftingPotential, int> EstimatePotentialPaid(MinionStats minionStats)
    {
        MinionStats fresh = Instance != null && Instance.minionPrefab != null ? Instance.minionPrefab.GetComponent<MinionStats>() : null;
        float minionPower = Mathf.Max(0f, minionStats.MaxPower - (fresh != null ? fresh.MaxPower : 100f));
        float minionHP = Mathf.Max(0f, minionStats.MaxHP - (fresh != null ? fresh.MaxHP : 100f));
        float minionAffinity = Mathf.Max(0, GetCombinedElementValues(minionStats));
        return new()
        {
            { CraftingPotential.OrganMass, (int)minionHP },
            { CraftingPotential.CorePower, (int)minionPower },
            { CraftingPotential.EtherDensity, (int)minionAffinity },
        };
    }

    /// <summary>Recycles one of the local player's minions, which gives back its RecycleReturn. Returns what happened.</summary>
    public string HandleMinionRecycling(MinionStats minionStats)
    {
        if (minionStats == null) throw new SystemException("Minionstats is null when trying to recycle a minion");
        EventDeclarer.MinionRecycled?.Invoke(minionStats.gameObject);

        Dictionary<CraftingPotential, int> gained = RecycleReturn(minionStats);
        foreach (KeyValuePair<CraftingPotential, int> potential in gained)
            AlchemyInventory.Local.AlterCraftingPotential(potential.Key, potential.Value);
        string result = $"{LabelOf(minionStats)} was recycled. You gained {PotentialText(gained)}.";

        // Recycled minions are gone for good (not knocked down). Online, the host runs the minion, so it removes it.
        // It is only destroyed later (the end of the frame, or the host's answer), but it is no longer the player's.
        RemoveActiveMinion(minionStats);
        if (NetworkSession.IsOnline && !NetworkSession.IsAuthority && minionStats.TryGetComponent(out NetworkCreature networkCreature) && networkCreature.IsSpawned)
            networkCreature.RequestRecycle();
        else
            minionStats.TrueDeath();
        return result;
    }

    /// <summary>Amounts of crafting potential as the player reads them: "20 organ mass, 10 core power and 0 ether".</summary>
    public static string PotentialText(Dictionary<CraftingPotential, int> potential) =>
        $"{potential[CraftingPotential.OrganMass]} organ mass, {potential[CraftingPotential.CorePower]} core power and {potential[CraftingPotential.EtherDensity]} ether";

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
        int powerUpgrade = Mathf.RoundToInt(value * PowerScalar);

        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.CorePowerUsed, value); //#TODO this should be elswehere
        stats.ChangeAttribute(AttributeType.MaxPower, powerUpgrade);
        stats.ChangeHealthRegeneration(powerUpgrade / (float)ManaToRegenRatio);

        return powerUpgrade;
    }
    /// <summary>
    /// Affinity a crafted minion gains in one of the craft's elements: the ether used, scaled by the crafter's knowledge
    /// of that element (100 knowledge = full value) and by the party's ether efficiency.
    /// </summary>
    public static int EtherAffinityGain(int etherUsed, int knowledge)
    {
        return (int)(etherUsed * (knowledge * Balance.KnowledgeToAffinity) * PartyLessons.Multiplier(PartyImprovement.EtherEfficiency) + 1);
    }

    // How much of the ether a minion can use: none without an element, and no more than fills its affinity in it.
    private static int UsableEther(MinionStats stats, int ether, Element element)
    {
        if (element == Element.None) return 0;
        int room = LivingBeing.MaxAffinity - stats.GetBaseAffinity(element);
        if (room <= 0) return 0;
        int knowledge = AlchemyInventory.Local.GetElementalKnowledge(element);
        while (ether > 1 && EtherAffinityGain(ether - 1, knowledge) >= room) ether--;
        return ether;
    }

    private int HandleEtherUse(MinionStats stats, int value, Element element, out int etherUsed)
    {
        value = etherUsed = UsableEther(stats, value, element);
        if (value <= 0) return 0;
        Debug.Log($"trying to upgrade {stats.Name} {element} affinity by {value}");


        EventDeclarer.RepeatableQuestCompleted?.Invoke(Quest.RepeatableAccomplishments.EtherDensityUsed, value); // #TODO this ought be elswhere

        int moddedValue = EtherAffinityGain(value, AlchemyInventory.Local.GetElementalKnowledge(element));
        int surplus = stats.ChangeAffinity(element, moddedValue);
        AlchemyInventory.Local.IncrementElementalKnowledge(element, (int)(Balance.CraftingKnowledgeRate * value));

        return moddedValue - surplus;
    }

    /// <summary>Whether the local player has room for another minion.</summary>
    public bool HasRoomForMinion => activeMinions.Count < PlayerStats.Instance.TotalControlllableMinions;
    public const string NoMinionRoomMessage = "You already have your maximum number of minions. Upgrade your current minions, recycle and replace them, or acquire more minion slots.";

    /// <summary>
    /// Upgrades one of the local player's minions with crafting potential at the bench. Ether past what the minion's
    /// affinity can still take, or without an element, is not used. Returns whether anything was upgraded.
    /// </summary>
    /// <param name="result">What happened, or why nothing did, for the player.</param>
    public bool HandleUpgradeResults(MinionStats minionStats, Dictionary<CraftingPotential, int> potentialUsed, Element element, out string result)
    {
        string name = LabelOf(minionStats);
        string plainName = minionStats.Name;
        int etherOffered = potentialUsed[CraftingPotential.EtherDensity];
        Dictionary<CraftingPotential, int> potential = new(potentialUsed);
        potential[CraftingPotential.EtherDensity] = UsableEther(minionStats, etherOffered, element);

        if (potential.Values.Sum() <= 0)
        {
            result = etherOffered > 0
                ? $"{name} was not upgraded.{UnusedEtherNote(name, element, etherOffered)}"
                : $"{name} was not upgraded. Add ingredients first.";
            return false;
        }
        float priceShare = FormulaHooks.CraftPriceShare(CraftKind.Minion);
        if (!AlchemyInventory.Local.CanAfford(PriceOf(potential, priceShare)))
        {
            result = $"{name} was not upgraded. You do not have enough crafting potential for that combination.";
            return false;
        }

        bool wasGreater = minionStats.IsGreaterForm;
        MinionUpgrade upgrade = UpgradeMinion(minionStats, potential, element, priceShare);
        FormulaHooks.Crafted();
        List<string> gains = new();
        if (upgrade.Health > 0) gains.Add($"+{upgrade.Health} health");
        if (upgrade.Power > 0) gains.Add($"+{upgrade.Power} power");
        if (upgrade.Affinity > 0) gains.Add($"+{upgrade.Affinity} {element} affinity");
        result = $"{name} upgraded: {string.Join(", ", gains)}.";
        if (minionStats.Name != plainName) result += $"\nIt is now called {LabelOf(minionStats)}.";
        if (minionStats.IsGreaterForm && !wasGreater) result += "\nIt has grown into a Greater Minion!";
        result += UnusedEtherNote(name, element, etherOffered - upgrade.EtherUsed);
        return true;
    }

    /// <summary>What crafting potential did for a minion (UpgradeMinion).</summary>
    public readonly struct MinionUpgrade
    {
        public readonly int Health;
        public readonly int Power;
        public readonly int Affinity;
        public readonly int EtherUsed;

        public MinionUpgrade(int health, int power, int affinity, int etherUsed)
        {
            Health = health;
            Power = power;
            Affinity = affinity;
            EtherUsed = etherUsed;
        }
    }

    /// <summary>What an amount of crafting potential costs at this share of its price (FormulaHooks.CraftPriceShare), rounded up.</summary>
    public static int PriceOf(int amount, float priceShare) => Mathf.CeilToInt(amount * priceShare);

    private static Dictionary<CraftingPotential, int> PriceOf(Dictionary<CraftingPotential, int> potential, float priceShare) =>
        potential.ToDictionary(entry => entry.Key, entry => PriceOf(entry.Value, priceShare));

    // Builds a minion up with crafting potential, and takes the price of what it used from the local player's inventory.
    private MinionUpgrade UpgradeMinion(MinionStats minionStats, Dictionary<CraftingPotential, int> potentialUsed, Element element, float priceShare)
    {
        int health = HandleOrganUse(minionStats, potentialUsed[CraftingPotential.OrganMass]);
        int power = HandleCoreUse(minionStats, potentialUsed[CraftingPotential.CorePower]);
        int affinity = HandleEtherUse(minionStats, potentialUsed[CraftingPotential.EtherDensity], element, out int etherUsed);

        Dictionary<CraftingPotential, int> price = PriceOf(new Dictionary<CraftingPotential, int>(potentialUsed) { [CraftingPotential.EtherDensity] = etherUsed }, priceShare);
        foreach (KeyValuePair<CraftingPotential, int> part in price) AlchemyInventory.Local.AlterCraftingPotential(part.Key, -part.Value);
        minionStats.RecordPotentialPaid(price);

        minionStats.RestoreResources();
        AddAbilitiesToCraftedMinion(minionStats);
        AlterMinionByElement(minionStats);
        return new MinionUpgrade(health, power, affinity, etherUsed);
    }
    #region Concocting and combining abilities
    /// <summary>The core power the local player pays to learn the ability now.</summary>
    public static int LearnPrice(Ability ability) => PriceOf(Ability.GetCoreCraftingCost(ability), FormulaHooks.CraftPriceShare(CraftKind.Ability));
    /// <summary>The core power the local player pays to combine the two abilities now.</summary>
    public static int CombinePrice(Ability first, Ability second) => PriceOf(CombinedAbility.GetConcoctPrice(first, second), FormulaHooks.CraftPriceShare(CraftKind.Ability));

    /// <summary>Whether the local player knows enough about the element to learn its special ability, which needs nothing else.</summary>
    public static bool KnowsEnoughForSpecial(Element element) =>
        AlchemyInventory.Local.GetElementalKnowledge(element) >= BalanceSettings_SO.Current.SpecialAbilityKnowledge;

    /// <summary>Teaches the local player an ability for its core power crafting cost. Returns whether it did, and what happened.</summary>
    public static bool ConcoctAbility(Ability ability, out string result)
    {
        if (PlayerStats.Instance.abilityHandler.Abilities.Contains(ability))
        {
            result = $"You already know {ability.Name}. Nothing was spent.";
            return false;
        }
        if (GameCatalog.Current.IsSpecial(ability, out Element element))
        {
            if (!KnowsEnoughForSpecial(element))
            {
                result = $"{ability.Name} not learned. It needs {BalanceSettings_SO.Current.SpecialAbilityKnowledge} {element} knowledge; you have {AlchemyInventory.Local.GetElementalKnowledge(element)}. Nothing was spent.";
                return false;
            }
        }
        else if (!PartyLessons.CanCraft(ability.Category))
        {
            result = $"{ability.Name} not learned. You cannot craft {ability.Category} abilities yet: look for a handwritten note that teaches it. Nothing was spent.";
            return false;
        }

        int price = LearnPrice(ability);
        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (!AlchemyInventory.Local.TrySpend(CraftingPotential.CorePower, price))
        {
            result = $"{ability.Name} not learned. It costs {price} core power; you have {corePower}.";
            return false;
        }

        // Minions don't learn here: on the Slot screen a minion can use any ability of an element it has enough
        // affinity in (CreatureAbilityHandler.CanSlot).
        FormulaHooks.Crafted();
        EventDeclarer.PlayerLearnedAbility?.Invoke(ability);
        result = $"You learned {ability.Name} for {price} core power. {corePower - price} left. Place it in a slot under Set Slot.";
        return true;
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

        int price = CombinePrice(first, second);
        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (!AlchemyInventory.Local.TrySpend(CraftingPotential.CorePower, price))
        {
            result = $"Combining {first.Name} and {second.Name} costs {price} core power; you have {corePower}.";
            return false;
        }

        FormulaHooks.Crafted();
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
    /// <summary>The <see cref="ToolBonus"/> of a party with this many tools.</summary>
    public static float ToolBonusFor(int toolsMade) => 1f + Balance.ToolBonusPerTool * Mathf.Max(0, toolsMade);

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

    /// <summary>
    /// Makes a copy of one of the local player's minions, beside them. Nothing was paid for the copy, so recycling it
    /// gives nothing back.
    /// </summary>
    public void DuplicateMinion(MinionStats original)
    {
        MinionProfileData profile = MinionProfileData.Read(original);
        profile.potentialPaid = new int[Enum.GetValues(typeof(CraftingPotential)).Length];
        Transform player = PlayerStats.Instance.transform;
        RestoreSavedMinion(new MinionData { profile = profile, location = SpotBeside(player, 2f, activeMinions.Count), rotation = player.rotation });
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
            if (PlayerUIHandler.Instance != null) PlayerUIHandler.Instance.RefreshMinionBars();
        }
    }
    /// <summary>What the player reads for one of their minions: its name, numbered where others share it, so they can be told apart.</summary>
    public static string LabelOf(LivingBeing minion)
    {
        if (Instance == null || minion == null) return minion != null ? minion.Name : "";
        int sharing = 0;
        int number = 0;
        foreach (MinionStats other in Instance.activeMinions)
        {
            if (other == null || other.Name != minion.Name) continue;
            sharing++;
            if (other == minion) number = sharing;
        }
        return sharing > 1 && number > 0 ? $"{minion.Name} {number}" : minion.Name;
    }

    public void RemoveActiveMinion(MinionStats minion)
    {
        if (activeMinions.Remove(minion) && PlayerUIHandler.Instance != null) PlayerUIHandler.Instance.RefreshMinionBars();
    }

    #endregion




}
