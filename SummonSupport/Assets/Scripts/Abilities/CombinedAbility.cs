using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>When a combined ability's movement part (teleport, dash, charge) fires, relative to its other part.</summary>
public enum ComboOrder
{
    /// <summary>The other part fires first, from where the caster stands, then the caster moves.</summary>
    CastThenMove = 0,
    /// <summary>The caster moves first, then the other part fires from where the caster arrives.</summary>
    MoveThenCast = 1
}

/// <summary>Which of a combo's parts fire first within its single cast.</summary>
public enum ComboPhase
{
    /// <summary>Auras and abilities that help their target: fire first, so they are in place before any strike lands.</summary>
    Buff = 0,
    /// <summary>Everything else that is aimed at a target or an area.</summary>
    Strike = 1,
    /// <summary>Teleports, dashes and charges: they move the caster, so their timing is the player's choice (ComboOrder).</summary>
    Reposition = 2
}

/// <summary>
/// Two abilities fused at the alchemy bench into one, which takes one slot and is cast with one key. Both parts fire
/// in the same frame, except that a combo that moves first fires its other part once the caster has arrived (see
/// ActivateParts). Each part has its own targeting and mods.
///
/// A combo is not an asset. It is fully described by its two parts and its order, so every machine and every save
/// builds the same one from its id (see IdBase), and one instance is shared by everyone who knows it.
/// Firing it pays its own cost and starts its own cooldown; it does nothing to its parts' cooldowns.
/// </summary>
public class CombinedAbility : Ability
{
    public ComboOrder Order { get; private set; }

    public Ability First { get; private set; }
    public Ability Second { get; private set; }

    /// <summary>The parts in the order they fire within the cast.</summary>
    public IReadOnlyList<Ability> ActivationOrder => activationOrder;
    private readonly List<Ability> activationOrder = new();

    /// <summary>The one part whose cast animation plays; the other part fires without its own.</summary>
    public Ability LeadPart => activationOrder.Count > 0 ? activationOrder[0] : null;

    public override bool FiresFromLink => First.FiresFromLink && Second.FiresFromLink;

    /// <summary>Whether one of the parts moves the caster, which is when the order matters.</summary>
    public bool HasReposition => GetPhase(First) == ComboPhase.Reposition || GetPhase(Second) == ComboPhase.Reposition;

    #region Building and finding combos

    /// <summary>
    /// Ids at and above this are combined abilities. A combo's id (its Id) encodes its two parts' ids (first the lower
    /// one) and its order, so any machine or save can rebuild the same combo from it.
    /// </summary>
    public const int IdBase = 1 << 28;
    // Parts need ids below this, or combo ids would collide.
    private const int IdStride = 1 << 12;

    private static int EncodeId(int first, int second, ComboOrder order)
    {
        if (first < 0 || second < 0 || first >= IdStride || second >= IdStride)
            throw new System.ArgumentOutOfRangeException(nameof(first), $"Combined abilities need both parts' ids below {IdStride}.");
        return IdBase + (((first * IdStride) + second) << 1 | (int)order);
    }

    private static bool TryDecodeId(int id, out int first, out int second, out ComboOrder order)
    {
        first = second = -1;
        order = ComboOrder.CastThenMove;
        if (id < IdBase) return false;
        int value = id - IdBase;
        order = (ComboOrder)(value & 1);
        value >>= 1;
        first = value / IdStride;
        second = value % IdStride;
        return first < IdStride && first != second;
    }

    private static readonly Dictionary<int, CombinedAbility> cache = new();

    // Combos are runtime objects held only by this cache; play mode without a domain reload must not keep the last session's.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => cache.Clear();

    /// <summary>
    /// The combo of two abilities, in the given order: the same instance every time it is asked for.
    /// Null (with the reason) if the two cannot be combined.
    /// </summary>
    public static CombinedAbility Get(Ability a, Ability b, ComboOrder order, out string reason)
    {
        if (!CanCombine(a, b, out reason)) return null;
        return GetByIds(Mathf.Min(a.Id, b.Id), Mathf.Max(a.Id, b.Id), order);
    }

    /// <summary>The combo with this id, or null if the id is not a valid combo.</summary>
    public static CombinedAbility FromId(int id)
    {
        if (!TryDecodeId(id, out int first, out int second, out ComboOrder order)) return null;
        if (cache.TryGetValue(id, out CombinedAbility cached) && cached != null) return cached;
        Ability a = GameCatalog.AbilityById(first);
        Ability b = GameCatalog.AbilityById(second);
        if (!CanCombine(a, b, out string reason))
        {
            Debug.LogWarning($"Combined ability {id} could not be rebuilt: {reason}");
            return null;
        }
        return GetByIds(first, second, order);
    }

    private static CombinedAbility GetByIds(int first, int second, ComboOrder order)
    {
        Ability a = GameCatalog.AbilityById(first);
        Ability b = GameCatalog.AbilityById(second);
        // Without a movement part the order changes nothing, so both orders are the same combo.
        if (GetPhase(a) != ComboPhase.Reposition && GetPhase(b) != ComboPhase.Reposition) order = ComboOrder.CastThenMove;

        int id = EncodeId(first, second, order);
        if (cache.TryGetValue(id, out CombinedAbility cached) && cached != null) return cached;

        CombinedAbility combo = CreateInstance<CombinedAbility>();
        // Not an asset: never saved with a scene, and never unloaded while the cache holds it.
        combo.hideFlags = HideFlags.HideAndDontSave;
        combo.Setup(a, b, order, id);
        cache[id] = combo;
        return combo;
    }

    /// <summary>
    /// The one rule for which abilities can be combined: two different, shareable abilities that are not combos
    /// themselves, not toggled beams, not special abilities, and not both movement.
    /// </summary>
    public static bool CanCombine(Ability a, Ability b, out string reason)
    {
        if (a == null || b == null)
        {
            reason = "Select two abilities to combine.";
            return false;
        }
        if (!IsCombinable(a, out reason) || !IsCombinable(b, out reason)) return false;
        if (a == b)
        {
            reason = $"{a.Name} cannot be combined with itself.";
            return false;
        }
        if (GetPhase(a) == ComboPhase.Reposition && GetPhase(b) == ComboPhase.Reposition)
        {
            reason = $"{a.Name} and {b.Name} both move you; a combined ability can only have one movement.";
            return false;
        }
        return true;
    }

    /// <summary>Whether this ability can be one part of a combo at all (the part of CanCombine about one ability).</summary>
    public static bool IsCombinable(Ability ability, out string reason)
    {
        reason = null;
        if (ability is CombinedAbility)
            reason = "A combined ability cannot be combined again.";
        else if (ability is BeamAbility)
            reason = $"{ability.Name} is a beam; beams stay on until switched off, so they cannot be combined.";
        else if (GameCatalog.Current.IsSpecial(ability))
            reason = $"{ability.Name} is a special ability, which cannot be combined.";
        else if (ability.Id < 0)
            reason = $"{ability.Name} has no catalog id yet (SummonSupport > Refresh Game Catalog), so it cannot be combined.";
        return reason == null;
    }

    /// <summary>When an ability fires within a combo (see ComboPhase).</summary>
    public static ComboPhase GetPhase(Ability ability)
    {
        if (ability is TeleportAbility || ability is DashAbility || ability is ChargeAbility) return ComboPhase.Reposition;
        if (ability is AuraAbility || (ability != null && ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget)) return ComboPhase.Buff;
        return ComboPhase.Strike;
    }

    /// <summary>The order a combo of these parts starts with: teleports move first, dashes and charges after the cast.</summary>
    public static ComboOrder DefaultOrder(Ability a, Ability b)
    {
        return a is TeleportAbility || b is TeleportAbility ? ComboOrder.MoveThenCast : ComboOrder.CastThenMove;
    }

    /// <summary>Core Power the bench charges to combine two abilities: (learn cost A + learn cost B) x CombinedCostScalar.</summary>
    public static int GetConcoctPrice(Ability a, Ability b)
    {
        if (a == null || b == null) return 0;
        float price = (GetCoreCraftingCost(a) + GetCoreCraftingCost(b)) * BalanceSettings_SO.Current.CombinedCostScalar;
        return Mathf.CeilToInt(price);
    }

    #endregion

    private void Setup(Ability a, Ability b, ComboOrder order, int id)
    {
        First = a;
        Second = b;
        Order = order;
        Id = id;

        activationOrder.Clear();
        activationOrder.Add(a);
        activationOrder.Add(b);
        // Buffs before strikes; the movement part first or last as chosen. A stable sort keeps id order otherwise.
        List<Ability> sorted = activationOrder.OrderBy(PhaseRank).ToList();
        activationOrder.Clear();
        activationOrder.AddRange(sorted);
        CastAnimation = LeadPart.CastAnimation; // only the lead part animates

        Name = string.Join(" + ", activationOrder.Select(part => part.Name));
        name = $"Combo_{Name}";
        Description = $"{First.Name} and {Second.Name}, fused at the alchemy bench and cast together." +
                      (HasReposition ? (order == ComboOrder.MoveThenCast ? " Moves first, then casts." : " Casts first, then moves.") : "");
        Icon = activationOrder.Select(part => part.Icon).FirstOrDefault(icon => icon != null);
        CostType = AttributeType.CurrentPower;
        Cost = (a.Cost + b.Cost) * BalanceSettings_SO.Current.CombinedCastScalar; // unmodded; casts use AbilityHandler.GetModifiedCost
        Cooldown = Mathf.Max(a.Cooldown, b.Cooldown);
        Range = Mathf.Max(a.Range, b.Range);
        Duration = Mathf.Max(a.Duration, b.Duration);
        AbilityTypeTag = a.AbilityTypeTag == AbilityTypeTag.DebuffsTarget || b.AbilityTypeTag == AbilityTypeTag.DebuffsTarget
            ? AbilityTypeTag.DebuffsTarget
            : AbilityTypeTag.BuffsTarget;
        ListUsableOn = (a.ListUsableOn ?? new List<RelationshipType>()).Union(b.ListUsableOn ?? new List<RelationshipType>()).ToList();
        ElementTypes = a.ElementTypes.Concat(b.ElementTypes).Where(element => element != Element.None).Distinct().ToList();
        PhysicalType = a.PhysicalType != PhysicalType.None ? a.PhysicalType : b.PhysicalType;
        TargetEffects = new EffectPackage();
        SelfEffects = new EffectPackage();
        OnHitEffect = null;
        Sounds = null; // each part plays its own cast sound
    }

    private int PhaseRank(Ability part)
    {
        return GetPhase(part) switch
        {
            ComboPhase.Reposition => Order == ComboOrder.MoveThenCast ? -1 : 2,
            ComboPhase.Buff => 0,
            _ => 1
        };
    }

    /// <summary>
    /// Fires both parts on their own, for an ability set off by another one. Casts go through AbilityHandler, which also
    /// plays the lead part's animation and each part's sound.
    /// </summary>
    public override bool Activate(CastContext cast) => ActivateParts(cast, null);

    /// <summary>
    /// Fires both parts in the activation order. "Move, then cast" with a movement that takes time (a teleport, a
    /// charge) holds the other part back until the caster has arrived, and aims it from there. If the caster doesn't
    /// move (no one to teleport to), the other part fires right away. Returns whether any part did something; a part
    /// that waits counts through the movement it waits for.
    /// </summary>
    /// <param name="partUsed">Called for each part that did something, when it did, or null.</param>
    public bool ActivateParts(CastContext cast, Action<Ability> partUsed)
    {
        Ability lead = activationOrder[0];
        Ability other = activationOrder[1];
        bool otherWaits = Order == ComboOrder.MoveThenCast && lead is TeleportAbility or ChargeAbility;
        if (!otherWaits)
        {
            bool leadUsed = ActivatePart(lead, cast, partUsed);
            return ActivatePart(other, cast, partUsed) || leadUsed;
        }

        LivingBeing caster = cast.Caster;
        CastContext move = new(caster, cast.Rotation, aimPoint =>
            caster.abilityHandler.ContinueCast(aimPoint, arrival => ActivatePart(other, arrival, partUsed)));
        return ActivatePart(lead, move, partUsed) || ActivatePart(other, cast, partUsed);
    }

    private static bool ActivatePart(Ability part, CastContext cast, Action<Ability> partUsed)
    {
        if (!part.Activate(cast)) return false;
        partUsed?.Invoke(part);
        return true;
    }

    public override string DisplayAbilityInfo()
    {
        string info = $"{Name}\n{Description}";
        info += $"\nCost : {Cost} {GeneralFunctions.GetCleanEnumString(CostType)} (both parts' costs x {BalanceSettings_SO.Current.CombinedCastScalar})";
        info += $"\nCooldown : {Cooldown} seconds (the longer of the two)";
        foreach (Ability part in activationOrder)
            info += $"\n\n-- {part.DisplayAbilityInfo()}";
        return info;
    }
}
