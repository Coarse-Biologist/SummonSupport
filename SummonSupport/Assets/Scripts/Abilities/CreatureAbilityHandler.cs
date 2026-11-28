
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
    private List<Ability> allSupportAbilities { get; set; } = new();
    private List<Ability> synergyAbilities { get; set; } = new();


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
        Stopwatch stopwatch = Stopwatch.StartNew();
        selectedAbility = null;
        bool targetIsFriendly = false;

        if (target == null)
        {
            return null;
        }
        if (casterStats.SE_Handler.HasStatusEffect(StatusEffectType.Charmed) || casterStats.SE_Handler.HasStatusEffect(StatusEffectType.Madness))
        {
            targetIsFriendly = false;
        }
        else if (RelationshipHandler.GetRelationshipType(target.CharacterTag, casterStats.CharacterTag) == RelationshipType.Hostile)
        {
            targetIsFriendly = false;
            if (attackAbilities.Count == 0)
            {
                return null;
            }
        }
        else if (RelationshipHandler.GetRelationshipType(target.CharacterTag, casterStats.CharacterTag) == RelationshipType.Friendly)
        {

            targetIsFriendly = true;
        }

        //Logging.Info($" elapsed time : {stopwatch.ElapsedMilliseconds}");

        return SelectAbility(targetIsFriendly, target, forSelf);


    }
    private Ability SelectAbility(bool friendlyTarget, LivingBeing target, bool forSelf = false)
    {
        foreach (Ability ability in attackAbilities)
        {
            if (Ability.HasElementalSynergy(ability, target))
            {
                allSupportAbilities.Add(ability);
                synergyAbilities.Add(ability);
            }
        }
        if (friendlyTarget)
        {
            if (allSupportAbilities.Count == 0) return null;

            selectedAbility = allSupportAbilities[Random.Range(0, allSupportAbilities.Count)];
        }
        else selectedAbility = attackAbilities[Random.Range(0, attackAbilities.Count)];

        foreach (Ability ability in synergyAbilities) { if (allSupportAbilities.Contains(ability)) allSupportAbilities.Remove(ability); }

        if (IsOnCoolDown(selectedAbility))
        {
            return null;
        }
        if (forSelf && selectedAbility is ProjectileAbility)
            return null;
        else
            return selectedAbility;
    }

    public void SetAbilityLists()
    {
        attackAbilities.Clear();
        supportAbilities.Clear();
        synergyAbilities.Clear();

        foreach (SlottedAbilities abilityStruct in SlottedAbilities) // make list of support and attack abilities
        {
            //UnityEngine.Debug.Log($"Creature Ability Handler checking ability {ability.Name}");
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
        allSupportAbilities = new List<Ability>(supportAbilities);
        // NOTE: this used to do `AI_Hostility /= count; AI_Hostility *= count;`, which is not a
        // no-op: integer division truncates, so hostility decayed on every SetAbilityLists() call.
        // Hostility now stays at its base value.
    }
    public new bool LearnAbility(Ability ability)
    {
        bool learned = false;
        if (!Abilities.Contains(ability) && ability != null)
        {

            learned = true;
            Abilities.Add(ability);
            abilitiesOnCooldown.Add(ability, false);
        }
        UnityEngine.Debug.Log($"Creature trying to learned {ability.Name}? {learned}");

        return learned;
    }
    /// <summary>
    /// Replaces what the creature knows and has slotted, for example with a crafted minion's abilities sent by
    /// its crafter (see NetworkEnemy).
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
        synergyAbilities = new List<Ability>();
        SetAbilityLists();
    }

    #region Ability slots
    /// <summary>
    /// Every this much max power grants a creature one ability slot. Comes from the alchemy crafting scalars,
    /// so owning more alchemy tools lowers it (see AlchemyHandler.ModifyToolBasedScaling).
    /// </summary>
    public static int PowerPerAbilitySlot => Mathf.Max(1, AlchemyHandler.ManaToAbilityRatio);

    private LivingBeing Stats => casterStats != null ? casterStats : casterStats = GetComponent<LivingBeing>();

    /// <summary> Number of ability slots this creature can use: one per <see cref="PowerPerAbilitySlot"/> max power (minimum 1). </summary>
    public int MaxAbilitySlots => Mathf.Max(1, (int)(Stats.GetAttribute(AttributeType.MaxPower) / PowerPerAbilitySlot));

    /// <summary> Max power still required before the next ability slot unlocks. </summary>
    public int PowerUntilNextSlot
    {
        get
        {
            int power = (int)Stats.GetAttribute(AttributeType.MaxPower);
            return PowerPerAbilitySlot - (power % PowerPerAbilitySlot);
        }
    }

    public Ability GetAbilityInSlot(int slot)
    {
        foreach (SlottedAbilities slotted in SlottedAbilities)
            if (slotted.slot == slot) return slotted.ability;
        return null;
    }

    private int GetFirstFreeSlot()
    {
        for (int i = 0; ; i++)
            if (!SlottedAbilities.Exists(s => s.slot == i)) return i;
    }

    /// <summary>
    /// Places an ability in the given slot (0 based), replacing whatever was there.
    /// If the ability already sits in another slot it is moved, so an ability is never slotted twice.
    /// Returns false if the slot is outside this creature's slot capacity.
    /// </summary>
    public bool SlotAbility(Ability ability, int slot)
    {
        if (ability == null || slot < 0 || slot >= MaxAbilitySlots)
        {
            UnityEngine.Debug.LogWarning($"Cannot slot ability ({ability}) in slot ({slot}). {name} has {MaxAbilitySlots} slots.");
            return false;
        }

        LearnAbility(ability);
        SlottedAbilities.RemoveAll(s => s.ability == ability || s.slot == slot);
        SlottedAbilities.Add(new() { slot = slot, ability = ability });
        SlottedAbilities.Sort((a, b) => a.slot.CompareTo(b.slot));

        AddAbilityCooldownSlot(ability);
        SetAbilityLists();
        return true;
    }

    /// <summary> Empties the given slot. Returns true if something was removed. </summary>
    public bool UnslotAbility(int slot)
    {
        bool removed = SlottedAbilities.RemoveAll(s => s.slot == slot) > 0;
        if (removed) SetAbilityLists();
        return removed;
    }

    /// <summary>
    /// Slots the ability in the lowest free slot. Minions are limited to <see cref="MaxAbilitySlots"/>.
    /// </summary>
    public bool AddNextAbilitySlot(Ability ability)
    {
        if (ability == null || CheckAbilityAlreadySlotted(ability))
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
        //UnityEngine.Debug.Log($"Target is {target.Name} in use ability func");

        if (ability != null)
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
