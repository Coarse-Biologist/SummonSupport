using System;
using System.Collections.Generic;
using UnityEngine;
using static AbilityLibrary_SO;

public static class AbilityLibrary
{

    public static AbilityLibrary_SO abilityLibrary { get; private set; } = null;

    public static Ability_Library_Enemy Enemy_Ability_Library { get; private set; } = null;

    public static PlayerAbilitiesByLevel playerAbilitiesByLevel { get; private set; } = new();
    [field: SerializeField] public static StatusEffectsLibrary StatusEffectsLibrary { get; private set; }

    public static StatusEffects GetStatusEffects(Element element, StatusEffectType statusType = StatusEffectType.None)
    {
        if (statusType == StatusEffectType.None)
        {
            if (StatusEffectsLibrary.ElementToEffectDict.TryGetValue(element, out StatusEffectType type))
            {
                statusType = type;
            }
            else throw new SystemException($"Get Status EFfects in ability library coultnt find a status effect for {element}");

        }
        {
            foreach (StatusEffectsLibrary.EffectEntry entry in StatusEffectsLibrary.entries)
            {
                if (entry.Type == statusType)
                    return entry.Effect;
            }
            throw new SystemException($"Status Effect type {statusType} had no pair found in the Status effect library");
        }
    }
    public static void SetAbilityLibrary(Ability_Library_Enemy library_SO)
    {
        Enemy_Ability_Library = library_SO;
    }
    public static void SetAbilityLibrary(AbilityLibrary_SO library_SO)
    {
        abilityLibrary = library_SO;
    }
    public static StatusEffectsLibrary GetStatusEffectLibrary()
    {
        if (StatusEffectsLibrary != null) return StatusEffectsLibrary;
        else return null;
    }
    public static void SetStatusEffectLibrary(StatusEffectsLibrary library)
    {
        if (library != null) StatusEffectsLibrary = library;
        else throw new System.Exception("No status effect library asset set by the asset manager.");
    }
    /// <summary>Up to <paramref name="number"/> different abilities of the element, picked at random. Never null.</summary>
    /// <param name="maxCoreCost">Only abilities whose Core Power cost to learn (Ability.GetCoreCraftingCost) is at most this.</param>
    public static List<Ability> GetRandomAbilities(Element element, int number = 1, int maxCoreCost = int.MaxValue)
    {
        if (!HasLibrary()) return new List<Ability>();
        foreach (ElementCategories elementCategory in abilityLibrary.ElementalEntries)
            if (elementCategory.Element == element) return PickDistinct(elementCategory.Abilities, number, maxCoreCost);
        return new List<Ability>();
    }

    /// <summary>Up to <paramref name="number"/> different abilities of the physical type, picked at random; the default attack if there are none. Never null.</summary>
    /// <param name="maxCoreCost">Only abilities whose Core Power cost to learn (Ability.GetCoreCraftingCost) is at most this.</param>
    public static List<Ability> GetRandomAbilities(PhysicalType physical, int number = 1, int maxCoreCost = int.MaxValue)
    {
        List<Ability> abilities = new();
        if (!HasLibrary()) return abilities;
        foreach (PhysicalCategories physicalCategories in abilityLibrary.PhysicalEntries)
        {
            if (physicalCategories.PhysicalType != physical) continue;
            abilities = PickDistinct(physicalCategories.Abilities, number, maxCoreCost);
            break;
        }
        if (abilities.Count == 0 && number > 0 && abilityLibrary.defaultAttack != null) abilities.Add(abilityLibrary.defaultAttack);
        return abilities;
    }

    // Takes the first `number` of a shuffled copy, so the picks are different without retrying.
    // Random picks never include turrets: spawned enemies must not place them (a turret is always on the players' side,
    // see TurretStats), and minions get one only when it is chosen for them on the Slot screen (CreatureAbilityHandler.CanSlot).
    private static List<Ability> PickDistinct(List<Ability> pool, int number, int maxCoreCost = int.MaxValue)
    {
        List<Ability> candidates = new();
        if (pool == null || number <= 0) return candidates;
        foreach (Ability ability in pool)
            if (ability != null && ability is not TurretAbility && !candidates.Contains(ability) && Ability.GetCoreCraftingCost(ability) <= maxCoreCost) candidates.Add(ability);

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }
        if (candidates.Count > number) candidates.RemoveRange(number, candidates.Count - number);
        return candidates;
    }

    private static bool HasLibrary()
    {
        if (abilityLibrary != null) return true;
        Debug.LogWarning("The ability library scriptable object has not been set (AbilityLibrary.SetAbilityLibrary).");
        return false;
    }

    /// <returns>The element's melee ability, or null if the element has none.</returns>
    public static Ability GetElementalMeleeAbility(Element element)
    {
        if (!HasLibrary()) return null;
        foreach (MeleeCategories meleeCategory in abilityLibrary.MeleeEntries)
        {
            if (meleeCategory.Element == element && meleeCategory.Abilities != null && meleeCategory.Abilities.Count > 0)
                return meleeCategory.Abilities[0];
        }
        return null;
    }


    /// <param name="maxCoreCost">The random extra abilities are only those whose Core Power cost to learn is at most this
    /// (spawned creatures: see EnemySpawnHandler.AbilityCoreBudget).</param>
    public static void AddElementalAbilities(int level, LivingBeing livingBeing, Element element, int maxCoreCost = int.MaxValue)
    {
        CreatureAbilityHandler abilityHandler = (CreatureAbilityHandler)livingBeing.abilityHandler;
        Ability meleeAbility = GetElementalMeleeAbility(element);
        if (meleeAbility == null && abilityLibrary != null) meleeAbility = abilityLibrary.defaultAttack; // elements without a melee ability fight with the default attack
        if (meleeAbility != null)
        {
            abilityHandler.LearnAbility(meleeAbility);
            abilityHandler.AddNextAbilitySlot(meleeAbility);
        }

        //Ability elementalAbility = SetupManager.Instance.ElementToAbilityLibrary_SO.GetAbilityOfElementType(element);
        List<Ability> abilities = GetRandomAbilities(element, level - 1, maxCoreCost);
        foreach (Ability ability in abilities)
        {
            if (abilityHandler.TryLearnAbility(ability))
                abilityHandler.AddNextAbilitySlot(ability);
        }

    }
    public static void AddPhysicalAbilities(int level, LivingBeing livingBeing, PhysicalType physical, int maxCoreCost = int.MaxValue)
    {
        CreatureAbilityHandler abilityHandler = (CreatureAbilityHandler)livingBeing.abilityHandler;
        abilityHandler.LearnAbility(abilityLibrary.defaultAttack);
        abilityHandler.AddNextAbilitySlot(abilityLibrary.defaultAttack);

        //Ability elementalAbility = SetupManager.Instance.ElementToAbilityLibrary_SO.GetAbilityOfElementType(element);
        List<Ability> abilities = GetRandomAbilities(physical, level - 1, maxCoreCost);
        foreach (Ability ability in abilities)
        {
            if (abilityHandler.TryLearnAbility(ability))
                abilityHandler.AddNextAbilitySlot(ability);
        }

    }


}



//private List<Ability> GetAbilitiesByElement(LivingBeing livingBeing, int minionPower) //broken
//{
//    List<Ability> abilitiesToLearn = new();
//    int abilitySlotsToAdd = (int)minionPower / ManaToAbilityRatio;
//    Debug.Log($"ability slots to add: {abilitySlotsToAdd}. power used: {minionPower}");
//
//    CreatureAbilityHandler abilityHandler = livingBeing.gameObject.GetComponent<CreatureAbilityHandler>();
//
//    for (int i = abilitySlotsToAdd; i > 0; i--)
//    {
//        //abilityHandler.AddAbilitySlot();
//    }
//    int abilitiesAdded = 0;
//    if (abilityHandler == null) throw new Exception($"Ability handler is null for {livingBeing.Name}");
//    Element strongestElement = livingBeing.GetHighestAffinity(out float value);
//    if (strongestElement != Element.None)
//    {
//        List<Ability> abilities = AbilityLibrary.abilityLibrary.GetElementalAbilitiesBelowLevel(minionPower, new() { strongestElement });
//
//        if (abilities != null)
//        {
//            foreach (Ability ability in abilities)
//            {
//                if (abilityHandler.SlottedAbilities.Count <= abilitiesAdded)
//                {
//                    Debug.Log($"Breaking because the number of ability slots is {abilityHandler.SlottedAbilities.Count} and the numbe ralready added was {abilitiesAdded}");
//                    break;
//                }
//                abilitiesToLearn.Add(ability);
//                abilitiesAdded++;
//            }
//        }
//    }
//    return abilitiesToLearn;
//}
