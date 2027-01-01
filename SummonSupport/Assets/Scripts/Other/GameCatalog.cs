using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's content: every ability, status effect and Formula, found by the id each asset carries (Ability.Id,
/// StatusEffects.Id, Formula_SO.Id), and the tables that say which abilities belong to which element or physical type.
///
/// Ids are what saves and network messages use. They are stored on the assets, so they stay the same when assets are
/// added, moved or deleted. GameCatalogSync (editor) keeps the lists complete and gives new assets their ids.
/// </summary>
[CreateAssetMenu(fileName = ResourceName, menuName = "SummonSupport/Game Catalog")]
public class GameCatalog : ScriptableObject
{
    public const string ResourceName = "GameCatalog";

    #region Every ability, status effect and Formula

    // Filled by GameCatalogSync; never edited by hand.
    [SerializeField] private List<Ability> abilities = new();
    [SerializeField] private List<StatusEffects> statusEffects = new();
    [SerializeField] private List<Formula_SO> formulas = new();
    // The next ids to give out. Ids of deleted assets are never given out again, so an old save cannot turn into another ability.
    [SerializeField] private int nextAbilityId;
    [SerializeField] private int nextStatusEffectId;
    [SerializeField] private int nextFormulaId;

    public IReadOnlyList<Ability> Abilities => abilities;
    public IReadOnlyList<StatusEffects> StatusEffects => statusEffects;
    public IReadOnlyList<Formula_SO> Formulas => formulas;

    #endregion

    #region Content tables

    [System.Serializable]
    public struct ElementCategories
    {
        public Element Element;
        public List<Ability> Abilities;
    }

    [System.Serializable]
    public struct PhysicalCategories
    {
        public PhysicalType PhysicalType;
        public List<Ability> Abilities;
    }

    [System.Serializable]
    public struct SpecialEntry
    {
        public Element Element;
        public Ability Ability;
    }

    [Header("Players and minions")]
    public Ability defaultAttack;
    /// <summary>The healing abilities the alchemy bench always offers.</summary>
    public List<Ability> HealingAbilities = new();
    /// <summary>Each element's melee ability (the first of its list).</summary>
    public ElementCategories[] MeleeEntries;
    public ElementCategories[] ElementalEntries;
    /// <summary>The abilities without an element, by physical type (None: neither, like Syphon). The bench asks no elemental knowledge for them.</summary>
    public PhysicalCategories[] PhysicalEntries;

    [Header("Players only")]
    /// <summary>
    /// The one special ability an element can have. A player learns that of their own element as they level up
    /// (PlayerProgression.LearnOwnSpecial), and others only from a Formula (SecretOfElement). No other table holds them,
    /// so nothing random ever picks one.
    /// </summary>
    public SpecialEntry[] SpecialEntries;

    [Header("Spawned enemies")]
    public Ability EnemyDefaultAttack;
    public ElementCategories[] EnemyEntries;

    #endregion

    #region Finding the catalog

    private static GameCatalog current;

    /// <summary>The project's catalog (Resources/GameCatalog).</summary>
    public static GameCatalog Current
    {
        get
        {
            if (current == null) current = Resources.Load<GameCatalog>(ResourceName);
            if (current == null) Debug.LogError($"There is no Resources/{ResourceName} asset; abilities and status effects cannot be found by id.");
            return current;
        }
    }

    #endregion

    #region Finding by id

    private Dictionary<int, Ability> abilitiesById;
    private Dictionary<int, StatusEffects> statusEffectsById;
    private Dictionary<int, Formula_SO> formulasById;

    // The sync changes the lists in the editor; the lookups are rebuilt on next use.
    private void OnValidate()
    {
        specialElements = null;
        abilitiesById = null;
        statusEffectsById = null;
        formulasById = null;
    }

    /// <summary>The ability's id, or -1 for none.</summary>
    public static int IdOf(Ability ability) => ability != null ? ability.Id : -1;

    /// <summary>The status effect's id, or -1 for none.</summary>
    public static int IdOf(StatusEffects effect) => effect != null ? effect.Id : -1;

    /// <summary>The ability with this id (combined abilities included), or null.</summary>
    public static Ability AbilityById(int id)
    {
        if (id >= CombinedAbility.IdBase) return CombinedAbility.FromId(id);
        GameCatalog catalog = Current;
        if (catalog == null || id < 0) return null;
        if (catalog.abilitiesById == null)
        {
            catalog.abilitiesById = new Dictionary<int, Ability>(catalog.abilities.Count);
            foreach (Ability ability in catalog.abilities)
                if (ability != null && ability.Id >= 0) catalog.abilitiesById[ability.Id] = ability;
        }
        return catalog.abilitiesById.TryGetValue(id, out Ability found) ? found : null;
    }

    /// <summary>The status effect with this id, or null.</summary>
    public static StatusEffects StatusEffectById(int id)
    {
        GameCatalog catalog = Current;
        if (catalog == null || id < 0) return null;
        if (catalog.statusEffectsById == null)
        {
            catalog.statusEffectsById = new Dictionary<int, StatusEffects>(catalog.statusEffects.Count);
            foreach (StatusEffects effect in catalog.statusEffects)
                if (effect != null && effect.Id >= 0) catalog.statusEffectsById[effect.Id] = effect;
        }
        return catalog.statusEffectsById.TryGetValue(id, out StatusEffects found) ? found : null;
    }

    /// <summary>The Formula with this id, or null.</summary>
    public static Formula_SO FormulaById(int id)
    {
        GameCatalog catalog = Current;
        if (catalog == null || id < 0) return null;
        if (catalog.formulasById == null)
        {
            catalog.formulasById = new Dictionary<int, Formula_SO>(catalog.formulas.Count);
            foreach (Formula_SO formula in catalog.formulas)
                if (formula != null && formula.Id >= 0) catalog.formulasById[formula.Id] = formula;
        }
        return catalog.formulasById.TryGetValue(id, out Formula_SO found) ? found : null;
    }

    #endregion

    #region Special abilities

    private Dictionary<Ability, Element> specialElements;

    /// <summary>Whether the ability is an element's special ability.</summary>
    public bool IsSpecial(Ability ability) => IsSpecial(ability, out _);

    /// <summary>Whether the ability is an element's special ability, and which element's.</summary>
    public bool IsSpecial(Ability ability, out Element element)
    {
        if (specialElements == null)
        {
            specialElements = new Dictionary<Ability, Element>();
            if (SpecialEntries != null)
                foreach (SpecialEntry entry in SpecialEntries)
                    if (entry.Ability != null) specialElements[entry.Ability] = entry.Element;
        }
        element = Element.None;
        return ability != null && specialElements.TryGetValue(ability, out element);
    }

    /// <summary>The element's special ability; null if it has none.</summary>
    public Ability SpecialOf(Element element)
    {
        foreach (SpecialEntry entry in SpecialEntries)
            if (entry.Element == element) return entry.Ability;
        return null;
    }

    #endregion

    #region Status effects at the alchemy bench

    /// <summary>
    /// Whether the bench sells status effects of the category for the ability: debuffs for attack abilities, buffs for
    /// support abilities (BuffsTarget), brood spawns for both. Special abilities take none: several work on friend and foe alike.
    /// </summary>
    public static bool Takes(Ability ability, StatusEffectCategory category) => ability != null && !Current.IsSpecial(ability) && category switch
    {
        StatusEffectCategory.Debuff => ability.AbilityTypeTag != AbilityTypeTag.BuffsTarget,
        StatusEffectCategory.Buff => ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget,
        StatusEffectCategory.BroodSpawn => true,
        _ => false,
    };

    /// <summary>
    /// The status effects of the category the bench sells for the ability, for <paramref name="crafter"/>: those of the
    /// ability's first element, or, for a support ability without one, of every element in which the crafter has at
    /// least AffinityToSlotElement (balance settings). Each effect is offered by its asset's Element and Category, so a
    /// new one only needs its asset in the catalog. Empty if there is none.
    /// </summary>
    public static List<StatusEffects> StatusEffectsFor(Ability ability, LivingBeing crafter, StatusEffectCategory category)
    {
        List<StatusEffects> offered = new();
        GameCatalog catalog = Current;
        if (catalog == null || !Takes(ability, category)) return offered;
        foreach (StatusEffects effect in catalog.statusEffects)
            if (effect != null && effect.Category == category && Offers(ability, crafter, effect.Element)) offered.Add(effect);
        // What the ability does by itself needs no buying (Grasping Vines already tangles).
        offered.RemoveAll(effect => ability.TargetEffects.StatusEffects.Contains(effect));
        return offered;
    }

    // Whether the bench offers the element's effects for the ability (see StatusEffectsFor).
    private static bool Offers(Ability ability, LivingBeing crafter, Element element)
    {
        if (element == Element.None) return false;
        if (ability.ElementTypes.Count != 0) return ability.ElementTypes[0] == element;
        return ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget && crafter != null
            && crafter.GetAffinityValue(element) >= BalanceSettings_SO.Current.AffinityToSlotElement;
    }

    /// <summary>The status effect asset of this type, or null if the project has none.</summary>
    public static StatusEffects StatusEffectOfType(StatusEffectType type)
    {
        GameCatalog catalog = Current;
        if (catalog == null || type == StatusEffectType.None) return null;
        foreach (StatusEffects effect in catalog.statusEffects)
            if (effect != null && effect.EffectType == type) return effect;
        Debug.LogWarning($"There is no status effect asset of type {type}.");
        return null;
    }

    #endregion

    #region Choosing abilities

    /// <summary>Every ability the alchemy bench can teach a player, whatever they can learn yet: the healing abilities, each element's and those without an element.</summary>
    public HashSet<Ability> CraftableAbilities()
    {
        HashSet<Ability> craftable = new();
        foreach (Ability ability in HealingAbilities)
            if (ability != null) craftable.Add(ability);
        foreach (ElementCategories category in ElementalEntries)
            foreach (Ability ability in category.Abilities)
                if (ability != null) craftable.Add(ability);
        foreach (PhysicalCategories category in PhysicalEntries)
            foreach (Ability ability in category.Abilities)
                if (ability != null) craftable.Add(ability);
        return craftable;
    }

    /// <summary>The element's melee ability, or null if the element has none.</summary>
    public Ability MeleeAbilityFor(Element element)
    {
        if (MeleeEntries == null) return null;
        foreach (ElementCategories category in MeleeEntries)
            if (category.Element == element && category.Abilities != null && category.Abilities.Count > 0)
                return category.Abilities[0];
        return null;
    }

    /// <summary>Up to <paramref name="number"/> different abilities of the element, picked at random. Never null.</summary>
    /// <param name="maxCoreCost">Only abilities whose Core Power cost to learn (Ability.GetCoreCraftingCost) is at most this.</param>
    public List<Ability> RandomAbilities(Element element, int number = 1, int maxCoreCost = int.MaxValue)
    {
        if (ElementalEntries != null)
            foreach (ElementCategories category in ElementalEntries)
                if (category.Element == element) return PickDistinct(category.Abilities, number, maxCoreCost);
        return new List<Ability>();
    }

    /// <summary>Up to <paramref name="number"/> different abilities of the physical type, picked at random; the default attack if there are none. Never null.</summary>
    /// <param name="maxCoreCost">Only abilities whose Core Power cost to learn (Ability.GetCoreCraftingCost) is at most this.</param>
    public List<Ability> RandomAbilities(PhysicalType physical, int number = 1, int maxCoreCost = int.MaxValue)
    {
        List<Ability> picked = new();
        if (PhysicalEntries != null)
            foreach (PhysicalCategories category in PhysicalEntries)
            {
                if (category.PhysicalType != physical) continue;
                picked = PickDistinct(category.Abilities, number, maxCoreCost);
                break;
            }
        if (picked.Count == 0 && number > 0 && defaultAttack != null) picked.Add(defaultAttack);
        return picked;
    }

    // Takes the first `number` of a shuffled copy, so the picks are different without retrying.
    // Turrets can be picked too: who may place one is decided when it is slotted (CreatureAbilityHandler.IsKindItMayUse).
    private static List<Ability> PickDistinct(List<Ability> pool, int number, int maxCoreCost)
    {
        List<Ability> candidates = new();
        if (pool == null || number <= 0) return candidates;
        foreach (Ability ability in pool)
            if (ability != null && !candidates.Contains(ability) && Ability.GetCoreCraftingCost(ability) <= maxCoreCost) candidates.Add(ability);

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }
        if (candidates.Count > number) candidates.RemoveRange(number, candidates.Count - number);
        return candidates;
    }

    /// <summary>
    /// The abilities of <paramref name="elements"/>, and those without an element, that a caster of this level can learn
    /// (Core Power cost at most level x LevelUpHandler.CraftingPowerScalar).
    /// </summary>
    /// <param name="includeKnown">Whether to include abilities <paramref name="caster"/> already knows.</param>
    public List<Ability> AbilitiesBelowLevel(LivingBeing caster, int level, List<Element> elements, bool includeKnown = false)
    {
        List<Ability> found = new();
        foreach (ElementCategories category in ElementalEntries)
            if (elements.Contains(category.Element)) AddLearnable(category.Abilities);
        foreach (PhysicalCategories category in PhysicalEntries) AddLearnable(category.Abilities);
        return found;

        void AddLearnable(List<Ability> abilities)
        {
            foreach (Ability ability in abilities)
            {
                if (!includeKnown && caster.abilityHandler.Abilities.Contains(ability)) continue;
                if (Ability.GetCoreCraftingCost(ability) <= level * LevelUpHandler.CraftingPowerScalar) found.Add(ability);
            }
        }
    }

    /// <summary>
    /// A spawned enemy's abilities: its element's list is ordered by level, and an enemy of level n gets the
    /// first n + 1 of it (all of it once its level passes the end of the list).
    /// </summary>
    public List<Ability> EnemyAbilitiesFor(Element element, int level)
    {
        List<Ability> found = new();
        if (EnemyEntries == null) return found;
        foreach (ElementCategories category in EnemyEntries)
        {
            if (category.Element != element || category.Abilities == null) continue;
            for (int i = 0; i <= level && i < category.Abilities.Count; i++)
                if (category.Abilities[i] != null) found.Add(category.Abilities[i]);
            break;
        }
        return found;
    }

    #endregion
}
