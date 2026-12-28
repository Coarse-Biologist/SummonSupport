using System.Collections.Generic;
using Quest;
using SS_Structs;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// A player's alchemy: crafting potential, elemental knowledge, tools and the kinds of ability they can craft. One per player, on the player prefab.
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


    #region Serialized state
    [Tooltip("One entry per element. On the prefab: a new character's starting knowledge. In Play mode: the live values.")]
    [SerializeField] private List<ElementKnowledge> knowledge = new();

    [Tooltip("One entry per crafting potential. On the prefab: a new character's starting potential. In Play mode: the live values.")]
    [SerializeField] private List<CraftingPotentialDict> craftingPotential = new();

    [Tooltip("On the prefab: tools a new character starts with. In Play mode: the live values.")]
    [SerializeField] private List<AlchemyTool> knownTools = new();

    [Tooltip("On the prefab: the kinds of ability a new character can craft at the bench; handwritten notes teach the others. " +
             "Add more to test crafting. In Play mode: the live values.")]
    [SerializeField] private List<AbilityCategory> craftableCategories = new() { AbilityCategory.Melee };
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

    /// <summary>Teaches the element what a craft with this potential does; returns how much. Without an element it teaches nothing.</summary>
    public int GainKnowledge(Element element, Dictionary<CraftingPotential, int> usedPotential)
    {
        if (element == Element.None) return 0;
        int total = KnowledgeFromCraft(usedPotential);
        IncrementElementalKnowledge(element, total);
        return total;
    }

    /// <summary>Knowledge a craft gives each of its elements: a share (KnowledgeGainRate) of all the potential used.</summary>
    public static int KnowledgeFromCraft(Dictionary<CraftingPotential, int> usedPotential)
    {
        int used = 0;
        foreach (KeyValuePair<CraftingPotential, int> kvp in usedPotential) used += kvp.Value;
        // Rounded once over the whole craft: rounding each kind of potential down taught nothing below 34 of a kind.
        return Mathf.RoundToInt(used * AlchemyHandler.KnowledgeGainRate);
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
        if (BalanceSettings_SO.Current.PotentialValue(ingredient) <= 0) return;
        int value = PotentialFromIngredient(ingredient, numberOfIngredients, knownTools.Count);
        // #TODO i hate this conditional business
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

    /// <summary>Crafting potential that ingredients give: their value in the balance settings, plus the tool bonus.</summary>
    public static int PotentialFromIngredient(AlchemyLoot ingredient, int numberOfIngredients, int toolsKnown)
    {
        int ingredientValue = BalanceSettings_SO.Current.PotentialValue(ingredient);
        return Mathf.RoundToInt(ingredientValue * numberOfIngredients * AlchemyHandler.ToolBonusFor(toolsKnown));
    }

    public bool CanAfford(Dictionary<CraftingPotential, int> usedPotential)
    {
        foreach (KeyValuePair<CraftingPotential, int> kvp in usedPotential)
            if (GetCraftingPotential(kvp.Key) < kvp.Value) return false;
        return true;
    }

    /// <summary>Spends the potential if there is enough of it; spends nothing and returns false if there isn't.</summary>
    public bool TrySpend(CraftingPotential potential, int amount)
    {
        if (GetCraftingPotential(potential) < amount) return false;
        AlterCraftingPotential(potential, -amount);
        return true;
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
    /// gives the same result however often it runs.
    /// </summary>
    private void ApplyToolScaling()
    {
        AlchemyHandler.ApplyToolScaling(knownTools.Count);
    }
    #endregion

    #region Kinds of ability
    /// <summary>
    /// Whether the player has learned to craft this kind of ability. The one rule for what the bench teaches
    /// (AlchemyHandler.ConcoctAbility) and offers. Combining needs no more than knowing both abilities.
    /// </summary>
    public bool CanCraft(AbilityCategory category) => craftableCategories.Contains(category);

    /// <summary>From now on the player can craft this kind of ability (a handwritten note taught it, see NoteLesson).</summary>
    public void LearnCategory(AbilityCategory category)
    {
        if (category != AbilityCategory.None && !CanCraft(category)) craftableCategories.Add(category);
    }
    #endregion

    #region Saving
    public void WriteTo(AlchemyData data)
    {
        data.ElementalKnowledge = new List<ElementKnowledge>(knowledge);
        data.PlayerCraftingPotential = new List<CraftingPotentialDict>(craftingPotential);
        data.KnownTools = new List<AlchemyTool>(knownTools);
        data.CraftableCategories = new List<AbilityCategory>(craftableCategories);
    }

    /// <summary>
    /// Replaces the whole inventory with a saved one; anything the save doesn't mention is empty. The player's abilities
    /// are loaded first: a save made before kinds of ability had to be learned names none, so the player keeps the ones a
    /// new character starts with and gets those of the abilities they know.
    /// </summary>
    public void LoadFrom(AlchemyData data)
    {
        for (int i = 0; i < knowledge.Count; i++) knowledge[i] = new ElementKnowledge { elementType = knowledge[i].elementType, value = 0 };
        for (int i = 0; i < craftingPotential.Count; i++) craftingPotential[i] = new CraftingPotentialDict { craftingPotential = craftingPotential[i].craftingPotential, value = 0 };
        knownTools.Clear();

        foreach (ElementKnowledge saved in data.ElementalKnowledge) SetElementalKnowledge(saved.elementType, saved.value);
        foreach (CraftingPotentialDict saved in data.PlayerCraftingPotential) SetCraftingPotential(saved.craftingPotential, saved.value);
        foreach (AlchemyTool tool in data.KnownTools) if (!knownTools.Contains(tool)) knownTools.Add(tool);

        if (data.CraftableCategories.Count > 0)
        {
            craftableCategories.Clear();
            foreach (AbilityCategory category in data.CraftableCategories) LearnCategory(category);
        }
        else
        {
            foreach (Ability ability in GetComponent<PlayerAbilityHandler>().Abilities)
                if (ability != null) LearnCategory(ability.Category);
        }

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
