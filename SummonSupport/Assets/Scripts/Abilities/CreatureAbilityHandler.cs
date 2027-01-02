
using UnityEngine;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine.Rendering;
using SS_Structs;



public class CreatureAbilityHandler : AbilityHandler
{
    private int AI_Hostility { get; set; } = 50; // percent chance, the higher the number, the more likely AI will use attack abilities if possible.
    private List<Ability> supportAbilities { get; set; } = new();
    private List<Ability> attackAbilities { get; set; } = new();


    private Ability selectedAbility { get; set; } = null;
    private LivingBeing casterStats;


    new void Awake()
    {
        base.Awake();
        SetAbilityLists();
        casterStats = GetComponent<LivingBeing>();

    }

    public Ability GetAbilityForTarget(LivingBeing target, bool forSelf = false)
    {
        selectedAbility = null;
        if (target == null || casterStats == null) return null;

        // Friend or foe comes from Relationships, so charm and madness count the same as everywhere else.
        bool friendlyTarget = Relationships.Between(casterStats, target) != Relation.Hostile;
        return SelectAbility(friendlyTarget, target, forSelf);
    }

    /// <summary>
    /// Picks at random among the abilities for this kind of target that can be cast right now: off cooldown and
    /// affordable (creatures pay power like players do, see <see cref="UseAbility"/>).
    /// </summary>
    private Ability SelectAbility(bool friendlyTarget, LivingBeing target, bool forSelf = false)
    {
        selectionOptions.Clear();
        if (friendlyTarget)
        {
            // Support abilities, and attacks of an element the target thrives on (they help it).
            foreach (Ability ability in supportAbilities) AddIfCastable(ability, forSelf);
            foreach (Ability ability in attackAbilities)
                if (Ability.HasElementalSynergy(ability, target)) AddIfCastable(ability, forSelf);
        }
        else foreach (Ability ability in attackAbilities) AddIfCastable(ability, forSelf);

        if (selectionOptions.Count == 0) return null;
        selectedAbility = selectionOptions[Random.Range(0, selectionOptions.Count)];
        selectionOptions.Clear();
        return selectedAbility;
    }
    private readonly List<Ability> selectionOptions = new();

    private void AddIfCastable(Ability ability, bool forSelf)
    {
        if (forSelf && ability is ProjectileAbility) return; // a projectile can't be aimed at its own caster
        if (IsOnCoolDown(ability) || !HasPowerFor(ability)) return;
        selectionOptions.Add(ability);
    }

    public void SetAbilityLists()
    {
        SwitchOffUnslottedBeams();
        attackAbilities.Clear();
        supportAbilities.Clear();

        foreach (SlottedAbilities abilityStruct in SlottedAbilities) // make list of support and attack abilities
        {
            if (abilityStruct.ability == null) continue;
            if (abilityStruct.ability.AbilityTypeTag == AbilityTypeTag.DebuffsTarget)
            {

                attackAbilities.Add(abilityStruct.ability);
            }
            else if (abilityStruct.ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget)
            {

                supportAbilities.Add(abilityStruct.ability);
            }
        }
        // NOTE: this used to do `AI_Hostility /= count; AI_Hostility *= count;`, which is not a
        // no-op: integer division truncates, so hostility decayed on every SetAbilityLists() call.
        // Hostility now stays at its base value.
    }
    /// <summary>
    /// Replaces what the creature knows and has slotted, for example with a crafted minion's abilities sent by
    /// its crafter (see NetworkCreature).
    /// </summary>
    public void ReplaceAbilities(List<Ability> known, List<(int slot, Ability ability)> slotted)
    {
        Abilities.Clear();
        foreach (Ability ability in known)
        {
            if (ability == null || Abilities.Contains(ability)) continue;
            Abilities.Add(ability);
            AddAbilityCooldownSlot(ability);
        }

        SlottedAbilities.Clear();
        foreach ((int slot, Ability ability) in slotted)
        {
            SlottedAbilities.Add(new() { slot = slot, ability = ability });
            AddAbilityCooldownSlot(ability);
        }

        supportAbilities = new List<Ability>();
        attackAbilities = new List<Ability>();
        SetAbilityLists();
    }

    #region Ability slots
    /// <summary>
    /// Every this much max power grants a creature one ability slot. Comes from the alchemy crafting scalars,
    /// so owning more alchemy tools lowers it (see AlchemyHandler.ApplyToolScaling).
    /// </summary>
    public static int PowerPerAbilitySlot => Mathf.Max(1, AlchemyHandler.ManaToAbilityRatio);

    private LivingBeing Stats => casterStats != null ? casterStats : casterStats = GetComponent<LivingBeing>();

    /// <summary> Number of ability slots this creature can use: one per <see cref="PowerPerAbilitySlot"/> max power (minimum 1). </summary>
    public int MaxAbilitySlots => Mathf.Max(1, (int)(Stats.GetBaseAttribute(AttributeType.MaxPower) / PowerPerAbilitySlot));

    /// <summary> Max power still required before the next ability slot unlocks. </summary>
    public int PowerUntilNextSlot
    {
        get
        {
            int power = (int)Stats.GetBaseAttribute(AttributeType.MaxPower);
            return PowerPerAbilitySlot - (power % PowerPerAbilitySlot);
        }
    }

    private int GetFirstFreeSlot()
    {
        for (int i = 0; ; i++)
            if (!SlottedAbilities.Exists(s => s.slot == i)) return i;
    }

    /// <summary>
    /// Places an ability in the given slot (0 based), replacing whatever was there.
    /// If the ability already sits in another slot it is moved, so an ability is never slotted twice.
    /// Returns false if the slot is outside this creature's slot capacity or the creature may not use the ability
    /// (see <see cref="CanSlot"/>).
    /// </summary>
    /// <param name="reason">Why it could not be slotted (for the player), or null.</param>
    public bool SlotAbility(Ability ability, int slot, out string reason)
    {
        if (slot < 0 || slot >= MaxAbilitySlots)
        {
            reason = $"{Stats.Name} cannot use slot {slot + 1}; it has {MaxAbilitySlots} slots.";
            return false;
        }
        if (!CanSlot(ability, out reason)) return false;

        LearnAbility(ability);
        SlottedAbilities.RemoveAll(s => s.ability == ability || s.slot == slot);
        SlottedAbilities.Add(new() { slot = slot, ability = ability });
        SlottedAbilities.Sort((a, b) => a.slot.CompareTo(b.slot));

        AddAbilityCooldownSlot(ability);
        SetAbilityLists();
        return true;
    }

    /// <summary>
    /// Minions may place turrets; enemies may not, since a turret is always on the players' side (see TurretStats).
    /// </summary>
    private bool MayPlaceTurrets => Stats != null && Stats.CharacterTag == CharacterTag.Minion;

    /// <summary> Base affinity a creature needs in one of an ability's elements to use (slot) it. </summary>
    public static int AffinityToUseElement => BalanceSettings_SO.Current.AffinityToSlotElement;

    /// <summary>
    /// The one rule for which abilities this creature may slot:
    /// - an ability with elements needs <see cref="AffinityToUseElement"/> base affinity in one of them, unless the
    ///   creature already knows it (it was crafted with it); abilities without an element (physical ones) are open to all;
    /// - its cost (after mods) must fit in the creature's max power, or it could never be cast (see <see cref="UseAbility"/>);
    /// - dashes are movement for players, not something the AI casts.
    /// - special abilities (GameCatalog.SpecialEntries) are the players' own.
    /// - turrets are placed by players and minions only (a turret is always on the players' side, see TurretStats).
    /// - a combined ability follows these rules for each of its parts, and its whole cost (both parts, see
    ///   AbilityHandler.GetModifiedCost) must fit in the creature's max power.
    /// </summary>
    /// <param name="reason">Why not (for the player), or null.</param>
    public bool CanSlot(Ability ability, out string reason)
    {
        reason = null;
        if (ability == null)
        {
            reason = "Select an ability first.";
            return false;
        }
        if (ability is CombinedAbility combo)
        {
            bool knowsCombo = Abilities.Contains(combo);
            if (!CanUsePart(combo.First, knowsCombo, out reason) || !CanUsePart(combo.Second, knowsCombo, out reason)) return false;
        }
        else if (!CanUsePart(ability, false, out reason)) return false;
        float cost = GetModifiedCost(ability);
        float maxPower = Stats.GetBaseAttribute(AttributeType.MaxPower);
        if (maxPower < cost)
        {
            reason = $"{ability.Name} costs {cost} power, more than {Stats.Name}'s {maxPower} max power.";
            return false;
        }
        return true;
    }

    // The per-ability part of CanSlot, for an ability on its own or one part of a combo.
    // alreadyKnown: the creature knows the ability (or the combo it is part of), so no affinity is needed.
    private bool CanUsePart(Ability ability, bool alreadyKnown, out string reason)
    {
        if (!IsKindItMayUse(ability, out reason)) return false;
        if (!alreadyKnown && !Abilities.Contains(ability) && !HasAffinityFor(ability))
        {
            reason = $"{Stats.Name} needs at least {AffinityToUseElement} affinity in {ElementList(ability)} to use {ability.Name}.";
            return false;
        }
        return true;
    }

    /// <summary> Whether the creature has enough base affinity to use the ability's element (true for abilities without one). </summary>
    public bool HasAffinityFor(Ability ability)
    {
        bool hasElement = false;
        foreach (Element element in ability.ElementTypes)
        {
            if (element == Element.None) continue;
            hasElement = true;
            if (Stats.GetBaseAffinity(element) >= AffinityToUseElement) return true;
        }
        return !hasElement;
    }

    private static string ElementList(Ability ability)
    {
        List<string> names = new();
        foreach (Element element in ability.ElementTypes)
            if (element != Element.None) names.Add(GeneralFunctions.GetCleanEnumString(element));
        return string.Join(" or ", names);
    }

    /// <summary>
    /// Learns and slots the element's melee ability (the default attack if it has none) and
    /// <paramref name="level"/> - 1 random abilities of the element.
    /// </summary>
    /// <param name="maxCoreCost">The random abilities are only those whose Core Power cost to learn is at most this.</param>
    public void LearnElementalAbilities(int level, Element element, int maxCoreCost = int.MaxValue)
    {
        GameCatalog catalog = GameCatalog.Current;
        Ability melee = catalog.MeleeAbilityFor(element);
        if (melee == null) melee = catalog.defaultAttack; // elements without a melee ability fight with the default attack
        if (melee != null)
        {
            LearnAbility(melee);
            AddNextAbilitySlot(melee);
        }
        LearnAndSlot(catalog.RandomAbilities(element, level - 1, maxCoreCost));
    }

    /// <summary>Learns and slots the default attack and <paramref name="level"/> - 1 random abilities of the physical type.</summary>
    /// <param name="maxCoreCost">The random abilities are only those whose Core Power cost to learn is at most this.</param>
    public void LearnPhysicalAbilities(int level, PhysicalType physical, int maxCoreCost = int.MaxValue)
    {
        GameCatalog catalog = GameCatalog.Current;
        LearnAbility(catalog.defaultAttack);
        AddNextAbilitySlot(catalog.defaultAttack);
        LearnAndSlot(catalog.RandomAbilities(physical, level - 1, maxCoreCost));
    }

    // Whether this kind of creature may use this kind of ability at all, whatever its affinities: dashes are for
    // players, turrets for players and minions, special abilities for players, and its player's Formulas may forbid it some.
    // Every way of slotting an ability checks this.
    private bool IsKindItMayUse(Ability ability, out string reason)
    {
        reason = null;
        if (ability is DashAbility)
        {
            reason = $"{ability.Name} is a dash; only players dash.";
            return false;
        }
        if (GameCatalog.Current.IsSpecial(ability))
        {
            reason = $"{ability.Name} is a special ability; only players can use it.";
            return false;
        }
        if (ability is TurretAbility && !MayPlaceTurrets)
        {
            reason = $"{ability.Name} places a turret; only players and minions place turrets.";
            return false;
        }
        return FormulaHooks.AllowsSlot(Stats, ability, out reason);
    }

    private void LearnAndSlot(List<Ability> abilities)
    {
        foreach (Ability ability in abilities)
            if (IsKindItMayUse(ability, out _) && TryLearnAbility(ability)) AddNextAbilitySlot(ability);
    }

    /// <summary>
    /// The abilities to offer when choosing what this creature slots: what it knows, every library ability of an
    /// element it has enough affinity in, and those of <paramref name="offered"/> (e.g. the abilities its player knows)
    /// it has the affinity for. Whether each one fits its power is up to <see cref="CanSlot"/>.
    /// </summary>
    public List<Ability> GetSlotCandidates(IEnumerable<Ability> offered = null)
    {
        List<Ability> candidates = new();
        foreach (Ability ability in Abilities) AddCandidate(candidates, ability);

        GameCatalog catalog = GameCatalog.Current;
        if (catalog != null)
        {
            if (catalog.MeleeEntries != null)
                foreach (GameCatalog.ElementCategories category in catalog.MeleeEntries)
                    if (Stats.GetBaseAffinity(category.Element) >= AffinityToUseElement) AddCandidates(candidates, category.Abilities);
            if (catalog.ElementalEntries != null)
                foreach (GameCatalog.ElementCategories category in catalog.ElementalEntries)
                    if (Stats.GetBaseAffinity(category.Element) >= AffinityToUseElement) AddCandidates(candidates, category.Abilities);
        }
        if (offered != null) AddCandidates(candidates, offered);
        return candidates;
    }

    private void AddCandidates(List<Ability> candidates, IEnumerable<Ability> abilities)
    {
        if (abilities == null) return;
        foreach (Ability ability in abilities) AddCandidate(candidates, ability);
    }

    private void AddCandidate(List<Ability> candidates, Ability ability)
    {
        if (ability == null || candidates.Contains(ability)) return;
        if (ability is CombinedAbility combo)
        {
            bool knowsCombo = Abilities.Contains(combo);
            if (!CanUsePart(combo.First, knowsCombo, out _) || !CanUsePart(combo.Second, knowsCombo, out _)) return;
        }
        else if (!CanUsePart(ability, false, out _)) return;
        candidates.Add(ability);
    }

    /// <summary> Empties the given slot. Returns true if something was removed. </summary>
    public override bool UnslotAbility(int slot)
    {
        bool removed = base.UnslotAbility(slot);
        if (removed) SetAbilityLists();
        return removed;
    }

    /// <summary>
    /// Slots the ability in the lowest free slot. Minions are limited to <see cref="MaxAbilitySlots"/>.
    /// </summary>
    public bool AddNextAbilitySlot(Ability ability)
    {
        if (ability == null || CheckAbilityAlreadySlotted(ability) || !IsKindItMayUse(ability, out _))
        {
            return false;
        }
        if (Stats != null && Stats.CharacterTag == CharacterTag.Minion && SlottedAbilities.Count >= MaxAbilitySlots)
        {
            return false;
        }
        SlottedAbilities.Add(new()
        {
            slot = GetFirstFreeSlot(),
            ability = ability
        });

        AddAbilityCooldownSlot(ability);

        SetAbilityLists();
        return true;
    }
    #endregion


    public void UseAbility(LivingBeing target, Ability ability)
    {

        // Creatures pay power for their abilities like players do; the same check as a player's cast.
        if (ability != null && HasPowerFor(ability) && casterStats.SE_Handler.CanAct)
        {
            if (!casterStats.SE_Handler.HasStatusEffect(StatusEffectType.Blinded)) //if not blinded, rotate to face player
            {
                Vector3 direction = (target.transform.position - transform.position).normalized;
                float angle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, angle, 0);
            }
            CastAbility(ability, target.transform.position, transform.rotation);
        }
    }

}
