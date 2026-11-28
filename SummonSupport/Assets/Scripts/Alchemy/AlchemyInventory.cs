using System.Collections.Generic;
using Quest;
using SS_Structs;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// A player's alchemy: crafting potential, elemental knowledge and tools. One per player, on the player prefab.
///
/// Only the local player's inventory is live (<see cref="Local"/>): every machine works with its own player's,
/// which is saved and loaded with that player's character (SaveHandler). Other players' copies on a machine keep
/// their starting values and are never used.
///
/// The values set on the prefab are what a new character starts with, so they can be raised there to test
/// crafting. In Play mode the inspector shows, and can edit, the live values.
/// </summary>
[DisallowMultipleComponent]
public class AlchemyInventory : MonoBehaviour
{
    public const int DefaultStartingCraftingPotential = 10;

    #region Shared tables
    public static readonly IReadOnlyDictionary<AlchemyLoot, int> ingredientValues = new Dictionary<AlchemyLoot, int>
    {
        { AlchemyLoot.WretchedOrgans, 1 },
        { AlchemyLoot.FunctionalOrgans, 2 },
        { AlchemyLoot.HulkingOrgans, 4 },
        { AlchemyLoot.WeakCore, 1 },
        { AlchemyLoot.SolidCore, 2 },
        { AlchemyLoot.PowerfulCore, 4 },
        { AlchemyLoot.HulkingCore, 6 },
        { AlchemyLoot.FaintEther, 1 },
        { AlchemyLoot.PureEther, 2 },
        { AlchemyLoot.IntenseEther, 4 }
    };
    public static readonly IReadOnlyDictionary<AlchemyLoot, int> AlchemyLootPowerValues = new Dictionary<AlchemyLoot, int>
    {
        { AlchemyLoot.WretchedOrgans, 5 },
        { AlchemyLoot.FunctionalOrgans, 10 },
        { AlchemyLoot.HulkingOrgans, 20 },
        { AlchemyLoot.WeakCore, 10 },
        { AlchemyLoot.SolidCore, 20 },
        { AlchemyLoot.PowerfulCore, 30 },
        { AlchemyLoot.HulkingCore, 60 },
        { AlchemyLoot.FaintEther, 10 },
        { AlchemyLoot.PureEther, 20 },
        { AlchemyLoot.IntenseEther, 50 }
    };

    public static Dictionary<AlchemyLoot, int> ingredientValues { get; private set; } = new()
        {
            { AlchemyLoot.WretchedOrgans, 1 },
            { AlchemyLoot.FunctionalOrgans, 2 },
            { AlchemyLoot.HulkingOrgans, 4 },
            { AlchemyLoot.WeakCore, 1 },
            { AlchemyLoot.SolidCore, 2 },
            { AlchemyLoot.PowerfulCore, 4 },
            { AlchemyLoot.HulkingCore, 6 },
            { AlchemyLoot.FaintEther, 1 },
            { AlchemyLoot.PureEther, 2 },
            { AlchemyLoot.IntenseEther, 4 }
            };
    public static Dictionary<AlchemyLoot, int> AlchemyLootPowerValues { get; private set; } = new()
        {
            { AlchemyLoot.WretchedOrgans, 5 },
            { AlchemyLoot.FunctionalOrgans, 10 },
            { AlchemyLoot.HulkingOrgans, 20 },
            { AlchemyLoot.WeakCore, 10 },
            { AlchemyLoot.SolidCore, 20 },
            { AlchemyLoot.PowerfulCore, 30 },
            { AlchemyLoot.HulkingCore, 60 },
            { AlchemyLoot.FaintEther, 10 },
            { AlchemyLoot.PureEther, 20 },
            { AlchemyLoot.IntenseEther, 50 }
            };

    public static Dictionary<Element, int> knowledgeDict = new()
            {
                { Element.Cold, 200 },
                { Element.Water, 0 },
                { Element.Earth, 0 },
                { Element.Heat, 0 },
                { Element.Air, 0 },
                { Element.Electricity, 0 },
                { Element.Poison, 0 },
                { Element.Acid, 0 },
                { Element.Bacteria, 0 },
                { Element.Fungi, 0 },
                { Element.Plant, 0 },
                { Element.Virus, 0 },
                { Element.Radiation, 0 },
                { Element.Light, 0 },
                { Element.Psychic, 0 }
            };

    public static List<AlchemyTool> KnownTools = new();

    #endregion

    #region Serialized state
    [Tooltip("One entry per element. On the prefab: a new character's starting knowledge. In Play mode: the live values.")]
    [SerializeField] private List<ElementKnowledge> knowledge = new();

    [Tooltip("One entry per crafting potential. On the prefab: a new character's starting potential. In Play mode: the live values.")]
    [SerializeField] private List<CraftingPotentialDict> craftingPotential = new();

    [Tooltip("On the prefab: tools a new character starts with. In Play mode: the live values.")]
    [SerializeField] private List<AlchemyTool> knownTools = new();
    #endregion

    /// <summary>The local player's inventory, or null when there is no local player (e.g. on the start screen).</summary>
    public static AlchemyInventory Local => PlayerStats.Instance != null ? PlayerStats.Instance.Alchemy : null;

    public bool IsLocal => Local == this;
    public IReadOnlyList<ElementKnowledge> Knowledge => knowledge;
    public IReadOnlyList<CraftingPotentialDict> CraftingPotentials => craftingPotential;
    public IReadOnlyList<AlchemyTool> KnownTools => knownTools;

    #region Unity
    private void Awake()
    {
        EnsureEntries();
        ApplyTestOverrides();
    }

    private void Start()
    {
        if (IsLocal) ApplyToolScaling();
    }

    private void Reset() => EnsureEntries();
    private void OnValidate() => EnsureEntries();
    #endregion

    #region Knowledge
    public int GetElementalKnowledge(Element element)
    {
        int index = KnowledgeIndex(element);
        return index >= 0 ? knowledge[index].value : 0;
    }

    public void SetElementalKnowledge(Element element, int value)
    {
        int index = KnowledgeIndex(element);
        if (index >= 0) knowledge[index] = new ElementKnowledge { elementType = element, value = Mathf.Max(0, value) };
    }

    public void IncrementElementalKnowledge(Element element, int amount)
    {
        if (element == Element.None) return;
        SetElementalKnowledge(element, GetElementalKnowledge(element) + amount);
        Debug.Log($"element {element} knowledge gained: {amount}");
    }

    public int GainKnowledge(List<Element> elementsList, Dictionary<CraftingPotential, int> usedPotential)
    {
        int total = 0;
        foreach (KeyValuePair<CraftingPotential, int> kvp in usedPotential)
        {
            int strengthAndAmount = (int)(kvp.Value * AlchemyHandler.KnowledgeGainRate); // amount of potential used
            total += strengthAndAmount;
            foreach (Element element in elementsList)
                IncrementElementalKnowledge(element, strengthAndAmount);
        }
        return total;
    }

    public List<Element> GetHighKnowledges(float min = 20)
    {
        List<Element> knowledgeList = new();
        foreach (ElementKnowledge entry in knowledge)
            if (entry.value > min) knowledgeList.Add(entry.elementType);
        return knowledgeList;
    }
    #endregion

    #region Crafting potential
    public int GetCraftingPotential(CraftingPotential potentialType)
    {
        int index = PotentialIndex(potentialType);
        return index >= 0 ? craftingPotential[index].value : 0;
    }

    public void SetCraftingPotential(CraftingPotential potentialType, int value)
    {
        int index = PotentialIndex(potentialType);
        if (index >= 0) craftingPotential[index] = new CraftingPotentialDict { craftingPotential = potentialType, value = value };
    }

    public void AlterCraftingPotential(CraftingPotential potential, int amount)
    {
        SetCraftingPotential(potential, GetCraftingPotential(potential) + amount);
    }

    public void ConvertIngredientsToPotential(AlchemyLoot ingredient, int numberOfIngredients = 1)
    {
        // #TODO i hate this conditional business
        float modifier = 1 + knownTools.Count / 20;
        if (!ingredientValues.TryGetValue(ingredient, out int value)) return;

        value *= numberOfIngredients;
        value *= (int)modifier;
        RepeatableAccomplishments type = RepeatableAccomplishments.OrgansCollected;
        if (ingredient.ToString().Contains("Organ"))
        {
            type = RepeatableAccomplishments.OrgansCollected;
            AlterCraftingPotential(CraftingPotential.OrganMass, value);
        }
        else if (ingredient.ToString().Contains("Core"))
        {
            type = RepeatableAccomplishments.CoresCollected;
            AlterCraftingPotential(CraftingPotential.CorePower, value);
        }
        else if (ingredient.ToString().Contains("Ether"))
        {
            type = RepeatableAccomplishments.EtherCollected;
            AlterCraftingPotential(CraftingPotential.EtherDensity, value);
        }
        EventDeclarer.RepeatableQuestCompleted.Invoke(type, 1);
    }

    public bool CanAfford(Dictionary<CraftingPotential, int> usedPotential)
    {
        foreach (KeyValuePair<CraftingPotential, int> kvp in usedPotential)
            if (GetCraftingPotential(kvp.Key) < kvp.Value) return false;
        return true;
    }

    public void ExpendCraftingPotential(Dictionary<CraftingPotential, int> usedPotential)
    {
        foreach (KeyValuePair<CraftingPotential, int> kvp in usedPotential)
            SetCraftingPotential(kvp.Key, Mathf.Max(0, GetCraftingPotential(kvp.Key) - kvp.Value));
    }

    public void ExpendCraftingPotential(CraftingPotential potential, int value)
    {
        if (GetCraftingPotential(potential) >= value) AlterCraftingPotential(potential, -value);
        else throw new System.Exception("You are trying to spend more crafting potential than you have available.");
    }
    #endregion

    #region Tools
    public void GainTool(AlchemyTool tool)
    {
        if (knownTools.Contains(tool)) return;
        knownTools.Add(tool);
        if (IsLocal) ApplyToolScaling();
    }

    /// <summary>
    /// The crafting scalars in AlchemyHandler belong to the local player's tools. Rebuilt from the tool count, so it
    /// gives the same result however often it runs (each tool adds its scaling on top of the ones before it).
    /// </summary>
    private void ApplyToolScaling()
    {
        AlchemyHandler.ResetToolBasedScaling();
        for (int count = 1; count <= knownTools.Count; count++)
            AlchemyHandler.ModifyToolBasedScaling(count);
    }
    #endregion

    #region Saving
    public void WriteTo(AlchemyData data)
    {
        data.ElementalKnowledge = new List<ElementKnowledge>(knowledge);
        data.PlayerCraftingPotential = new List<CraftingPotentialDict>(craftingPotential);
        data.KnownTools = new List<AlchemyTool>(knownTools);
    }

    /// <summary>Replaces the whole inventory with a saved one; anything the save doesn't mention is empty.</summary>
    public void LoadFrom(AlchemyData data)
    {
        for (int i = 0; i < knowledge.Count; i++) knowledge[i] = new ElementKnowledge { elementType = knowledge[i].elementType, value = 0 };
        for (int i = 0; i < craftingPotential.Count; i++) craftingPotential[i] = new CraftingPotentialDict { craftingPotential = craftingPotential[i].craftingPotential, value = 0 };
        knownTools.Clear();

        foreach (ElementKnowledge saved in data.ElementalKnowledge) SetElementalKnowledge(saved.elementType, saved.value);
        foreach (CraftingPotentialDict saved in data.PlayerCraftingPotential) SetCraftingPotential(saved.craftingPotential, saved.value);
        foreach (AlchemyTool tool in data.KnownTools) if (!knownTools.Contains(tool)) knownTools.Add(tool);

        ApplyTestOverrides();
        if (IsLocal) ApplyToolScaling();
    }
    #endregion

    #region Display
    public string GetCraftingPotentialString()
    {
        string inv = "";
        foreach (CraftingPotentialDict entry in craftingPotential)
            if (entry.value != 0) inv += $"{GeneralFunctions.GetCleanEnumString(entry.craftingPotential)}: {entry.value}\n";
        return inv;
    }

    public string GetElementalKnowlegdeString()
    {
        string text = "";
        foreach (ElementKnowledge entry in knowledge)
            if (entry.value != 0) text += $"{entry.elementType}: {entry.value}\n";
        return text;
    }

    public string GetKnownToolsString()
    {
        string tools = "";
        foreach (AlchemyTool tool in knownTools) tools += $"{tool}";
        return tools;
    }
    #endregion

    #region Helpers
    /// <summary>Exactly one entry per element and per crafting potential, so the inspector always shows all of them.</summary>
    private void EnsureEntries()
    {
        HashSet<Element> seenElements = new();
        knowledge.RemoveAll(e => e.elementType == Element.None || !seenElements.Add(e.elementType));
        foreach (Element element in System.Enum.GetValues(typeof(Element)))
            if (element != Element.None && !seenElements.Contains(element))
                knowledge.Add(new ElementKnowledge { elementType = element, value = 0 });

        HashSet<CraftingPotential> seenPotentials = new();
        craftingPotential.RemoveAll(p => !seenPotentials.Add(p.craftingPotential));
        foreach (CraftingPotential potential in System.Enum.GetValues(typeof(CraftingPotential)))
            if (!seenPotentials.Contains(potential))
                craftingPotential.Add(new CraftingPotentialDict { craftingPotential = potential, value = DefaultStartingCraftingPotential });
    }

    /// <summary>SetupManager's test overrides: while set, every element's knowledge and every potential is at least that much.</summary>
    private void ApplyTestOverrides()
    {
        SetupManager setup = SetupManager.Instance != null ? SetupManager.Instance : FindFirstObjectByType<SetupManager>();
        if (setup == null) return;

        if (setup.KnowledgeOverride > 0)
            for (int i = 0; i < knowledge.Count; i++)
                if (knowledge[i].value < setup.KnowledgeOverride)
                    knowledge[i] = new ElementKnowledge { elementType = knowledge[i].elementType, value = setup.KnowledgeOverride };

        if (setup.CraftingPotentialOverride > 0)
            for (int i = 0; i < craftingPotential.Count; i++)
                if (craftingPotential[i].value < setup.CraftingPotentialOverride)
                    craftingPotential[i] = new CraftingPotentialDict { craftingPotential = craftingPotential[i].craftingPotential, value = setup.CraftingPotentialOverride };
    }

    private int KnowledgeIndex(Element element) => knowledge.FindIndex(e => e.elementType == element);
    private int PotentialIndex(CraftingPotential potential) => craftingPotential.FindIndex(p => p.craftingPotential == potential);
    #endregion
}
