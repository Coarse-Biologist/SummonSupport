using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's content: every ability and status effect, found by the id each asset carries (Ability.Id,
/// StatusEffects.Id), and the tables that say which abilities belong to which element or physical type.
///
/// Ids are what saves and network messages use. They are stored on the assets, so they stay the same when assets are
/// added, moved or deleted. GameCatalogSync (editor) keeps the lists complete and gives new assets their ids.
/// </summary>
[CreateAssetMenu(fileName = ResourceName, menuName = "SummonSupport/Game Catalog")]
public class GameCatalog : ScriptableObject
{
    public const string ResourceName = "GameCatalog";

    #region Every ability and status effect

    // Filled by GameCatalogSync; never edited by hand.
    [SerializeField] private List<Ability> abilities = new();
    [SerializeField] private List<StatusEffects> statusEffects = new();
    // The next ids to give out. Ids of deleted assets are never given out again, so an old save cannot turn into another ability.
    [SerializeField] private int nextAbilityId;
    [SerializeField] private int nextStatusEffectId;

    public IReadOnlyList<Ability> Abilities => abilities;
    public IReadOnlyList<StatusEffects> StatusEffects => statusEffects;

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

    [Header("Players and minions")]
    public Ability defaultAttack;
    /// <summary>The healing abilities the alchemy bench always offers.</summary>
    public List<Ability> HealingAbilities = new();
    /// <summary>Each element's melee ability (the first of its list).</summary>
    public ElementCategories[] MeleeEntries;
    public ElementCategories[] ElementalEntries;
    public PhysicalCategories[] PhysicalEntries;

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

    // The sync changes the lists in the editor; the lookups are rebuilt on next use.
    private void OnValidate()
    {
        abilitiesById = null;
        statusEffectsById = null;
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

    #endregion

    #region Status effects by element

    private static readonly Dictionary<Element, StatusEffectType> ElementToEffect = new()
    {
        { Element.Acid, StatusEffectType.Dissolving },
        { Element.Air, StatusEffectType.Whirlwind },
        { Element.Bacteria, StatusEffectType.Lethargic },
        { Element.Cold, StatusEffectType.Chilled },
        { Element.Earth, StatusEffectType.KnockBack },
        { Element.Electricity, StatusEffectType.Electrified },
        { Element.Fungi, StatusEffectType.Madness },
        { Element.Heat, StatusEffectType.Overheated },
        { Element.Light, StatusEffectType.Blinded },
        { Element.Plant, StatusEffectType.Pulled },
        { Element.Poison, StatusEffectType.Poisoned },
        { Element.Psychic, StatusEffectType.Charmed },
        { Element.Radiation, StatusEffectType.Ionized },
        { Element.Virus, StatusEffectType.Infected },
        { Element.Water, StatusEffectType.Slipping },
    };

    // What support abilities give their targets. Broods also go on attack abilities (see StatusEffectTypesFor).
    private static readonly Dictionary<Element, StatusEffectType> ElementToBuff = new()
    {
        { Element.Acid, StatusEffectType.AcidBrood },
        { Element.Air, StatusEffectType.AirBrood },
        { Element.Bacteria, StatusEffectType.BacteriaBrood },
        { Element.Cold, StatusEffectType.SuperCooled },
        { Element.Earth, StatusEffectType.RockArmor },
        { Element.Electricity, StatusEffectType.ElectricityBrood },
        { Element.Fungi, StatusEffectType.FungiBrood },
        { Element.Heat, StatusEffectType.Searing },
        { Element.Light, StatusEffectType.Invisible },
        { Element.Plant, StatusEffectType.PlantBrood },
        { Element.Poison, StatusEffectType.PoisonBrood },
        { Element.Psychic, StatusEffectType.PsychicBrood },
        { Element.Radiation, StatusEffectType.RadiationBrood },
        { Element.Virus, StatusEffectType.VirusBrood },
        { Element.Water, StatusEffectType.Slippery },
    };

    /// <summary>
    /// The status effects the alchemy bench can add to the ability for <paramref name="crafter"/>:
    ///  - an attack ability: its first element's debuff, and that element's brood if it has one (its hatchlings attack
    ///    the enemy it is on);
    ///  - a support ability (BuffsTarget): its first element's buff, or, without an element, the buff of every element
    ///    in which the crafter has at least AffinityToSlotElement (balance settings).
    /// Empty if there is none.
    /// </summary>
    public static List<StatusEffectType> StatusEffectTypesFor(Ability ability, LivingBeing crafter)
    {
        List<StatusEffectType> types = new();
        if (ability == null) return types;
        bool support = ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget;
        Dictionary<Element, StatusEffectType> byElement = support ? ElementToBuff : ElementToEffect;
        if (ability.ElementTypes.Count != 0)
        {
            Element element = ability.ElementTypes[0];
            if (byElement.TryGetValue(element, out StatusEffectType type)) types.Add(type);
            if (!support && ElementToBuff.TryGetValue(element, out StatusEffectType buff) && IsBrood(buff, out _)) types.Add(buff);
            return types;
        }
        if (!support || crafter == null) return types;
        int needed = BalanceSettings_SO.Current.AffinityToSlotElement;
        foreach (KeyValuePair<Element, StatusEffectType> entry in ElementToBuff)
            if (crafter.GetAffinityValue(entry.Key) >= needed) types.Add(entry.Value);
        return types;
    }

    /// <summary>Whether the effect is a brood (eggs that hatch into minions), and of which element.</summary>
    public static bool IsBrood(StatusEffectType type, out Element element)
    {
        foreach (KeyValuePair<Element, StatusEffectType> entry in ElementToBuff)
        {
            if (entry.Value != type || type < StatusEffectType.PlantBrood) continue;
            element = entry.Key;
            return true;
        }
        element = Element.None;
        return false;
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
    /// The elemental abilities of <paramref name="elements"/> that a caster of this level can learn
    /// (Core Power cost at most level x LevelUpHandler.CraftingPowerScalar).
    /// </summary>
    /// <param name="includeKnown">Whether to include abilities <paramref name="caster"/> already knows.</param>
    public List<Ability> ElementalAbilitiesBelowLevel(LivingBeing caster, int level, List<Element> elements, bool includeKnown = false)
    {
        List<Ability> found = new();
        if (ElementalEntries == null) return found;
        foreach (ElementCategories category in ElementalEntries)
        {
            if (!elements.Contains(category.Element)) continue;
            foreach (Ability ability in category.Abilities)
            {
                if (!includeKnown && caster.abilityHandler.Abilities.Contains(ability)) continue;
                if (Ability.GetCoreCraftingCost(ability) <= level * LevelUpHandler.CraftingPowerScalar) found.Add(ability);
            }
        }
        return found;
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
