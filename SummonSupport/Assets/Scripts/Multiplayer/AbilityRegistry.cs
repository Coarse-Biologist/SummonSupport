using System;
using System.Collections.Generic;

/// <summary>
/// Maps abilities and status effects to indices that are identical on every machine, so they can be sent over the network
/// and saved. Indices come from the lists configured on SetupManager, which every build shares.
/// Combined abilities (see CombinedAbility) are not in those lists: their id encodes their two parts' indices and
/// their order, at ComboIdBase and above, so any machine or save can rebuild the same combo from it.
/// </summary>
public static class AbilityRegistry
{
    /// <summary>Ids at and above this are combined abilities.</summary>
    public const int ComboIdBase = 1 << 28;
    // Room for this many abilities in SetupManager.AllAbilities before combo ids would collide.
    private const int ComboStride = 1 << 12;

    public static int IndexOf(Ability ability)
    {
        if (ability is CombinedAbility combo) return combo.RegistryId;
        List<Ability> abilities = SetupManager.Instance != null ? SetupManager.Instance.AllAbilities : null;
        return ability == null || abilities == null ? -1 : abilities.IndexOf(ability);
    }

    public static Ability AbilityAt(int index)
    {
        if (index >= ComboIdBase) return CombinedAbility.FromRegistryId(index);
        List<Ability> abilities = SetupManager.Instance != null ? SetupManager.Instance.AllAbilities : null;
        return abilities != null && index >= 0 && index < abilities.Count ? abilities[index] : null;
    }

    /// <summary>The id of the combo of the abilities at these two indices (first the lower one), in this order.</summary>
    public static int EncodeCombo(int first, int second, ComboOrder order)
    {
        if (first < 0 || second < 0 || first >= ComboStride || second >= ComboStride)
            throw new ArgumentOutOfRangeException(nameof(first), $"Combined abilities need both parts' registry indices below {ComboStride}.");
        return ComboIdBase + (((first * ComboStride) + second) << 1 | (int)order);
    }

    /// <summary>The parts' indices and order a combo id stands for; false if it is not a combo id.</summary>
    public static bool TryDecodeCombo(int id, out int first, out int second, out ComboOrder order)
    {
        first = second = -1;
        order = ComboOrder.CastThenMove;
        if (id < ComboIdBase) return false;
        int value = id - ComboIdBase;
        order = (ComboOrder)(value & 1);
        value >>= 1;
        first = value / ComboStride;
        second = value % ComboStride;
        return first < ComboStride && first != second;
    }

    public static int IndexOf(StatusEffects effect)
    {
        if (effect == null || SetupManager.Instance == null) return -1;
        return Array.FindIndex(SetupManager.Instance.GetStatusEffectLibrary().entries, entry => entry.Effect == effect);
    }

    public static StatusEffects StatusEffectAt(int index)
    {
        if (SetupManager.Instance == null) return null;
        var entries = SetupManager.Instance.GetStatusEffectLibrary().entries;
        return index >= 0 && index < entries.Length ? entries[index].Effect : null;
    }
}
