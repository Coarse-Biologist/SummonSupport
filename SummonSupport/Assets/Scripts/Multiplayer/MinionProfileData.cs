using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;

/// <summary>
/// Everything about a crafted minion that its crafter decides: its maximums, regeneration, affinities,
/// abilities, size and name. The crafter's machine works these out (crafting, upgrades, learning and slotting
/// abilities at the bench) and sends them to the host, which applies them and passes them on to every other
/// player (see NetworkCreature). Saves store minions in the same form (see SaveHandler).
/// </summary>
[Serializable]
public struct MinionProfileData : INetworkSerializable, IEquatable<MinionProfileData>
{
    public static readonly Element[] ProfileElements = ((Element[])Enum.GetValues(typeof(Element))).Where(e => e != Element.None).ToArray();

    public float maxHitpoints;
    public float maxPower;
    public float healthRegeneration;
    public float powerRegeneration;
    public float bodyScale;
    public string name;
    /// <summary>One per element in <see cref="ProfileElements"/>.</summary>
    public float[] affinities;
    /// <summary>Ids (GameCatalog) of the abilities the minion knows.</summary>
    public int[] knownAbilities;
    /// <summary>Slot numbers and ids (GameCatalog) of the slotted abilities, which the minion casts.</summary>
    public int[] slotNumbers;
    public int[] slottedAbilities;
    /// <summary>The crafting potential paid for it: one per CraftingPotential. Empty if it was never recorded (MinionStats.PotentialPaid).</summary>
    public int[] potentialPaid;

    private static readonly CraftingPotential[] Potentials = (CraftingPotential[])Enum.GetValues(typeof(CraftingPotential));

    public static MinionProfileData Read(MinionStats minion)
    {
        CreatureAbilityHandler abilityHandler = minion.GetComponent<CreatureAbilityHandler>();
        return new MinionProfileData
        {
            // Base values: temporary changes belong to the machine that applied them, not to what the minion is.
            maxHitpoints = minion.GetBaseAttribute(AttributeType.MaxHitpoints),
            maxPower = minion.GetBaseAttribute(AttributeType.MaxPower),
            healthRegeneration = minion.HealthRegeneration,
            powerRegeneration = minion.PowerRegeneration,
            bodyScale = minion.BodyScale,
            name = minion.Name ?? "",
            affinities = ProfileElements.Select(e => (float)minion.GetBaseAffinity(e)).ToArray(),
            knownAbilities = abilityHandler.Abilities.Select(GameCatalog.IdOf).Where(i => i >= 0).ToArray(),
            slotNumbers = abilityHandler.SlottedAbilities.Where(s => GameCatalog.IdOf(s.ability) >= 0).Select(s => s.slot).ToArray(),
            slottedAbilities = abilityHandler.SlottedAbilities.Select(s => GameCatalog.IdOf(s.ability)).Where(i => i >= 0).ToArray(),
            potentialPaid = minion.PotentialPaid != null ? Potentials.Select(potential => minion.PotentialPaid[potential]).ToArray() : Array.Empty<int>()
        };
    }

    /// <summary>Makes the minion match this profile: maximums, regeneration, affinities, size, name and abilities.</summary>
    public void ApplyTo(MinionStats minionStats)
    {
        minionStats.ApplyReplicatedMaximums(maxHitpoints, maxPower);

        // Only the base rates; temporary changes (heal and damage over time) are modifiers and stay as they are.
        minionStats.SetBaseRegeneration(AttributeType.CurrentHitpoints, healthRegeneration);
        minionStats.SetBaseRegeneration(AttributeType.CurrentPower, powerRegeneration);

        if (affinities != null)
            for (int i = 0; i < affinities.Length && i < ProfileElements.Length; i++)
                minionStats.SetAffinity(ProfileElements[i], affinities[i]);

        if (bodyScale > 0) minionStats.SetBodyScale(bodyScale);
        if (!string.IsNullOrEmpty(name)) minionStats.SetName(name);

        if (potentialPaid != null && potentialPaid.Length == Potentials.Length)
        {
            Dictionary<CraftingPotential, int> paid = new();
            for (int i = 0; i < Potentials.Length; i++) paid[Potentials[i]] = potentialPaid[i];
            minionStats.StartPotentialRecord();
            minionStats.RecordPotentialPaid(paid);
        }

        List<Ability> known = new();
        if (knownAbilities != null)
            foreach (int index in knownAbilities)
                if (GameCatalog.AbilityById(index) is Ability ability) known.Add(ability);

        List<(int slot, Ability ability)> slotted = new();
        if (slotNumbers != null && slottedAbilities != null)
            for (int i = 0; i < slotNumbers.Length && i < slottedAbilities.Length; i++)
                if (GameCatalog.AbilityById(slottedAbilities[i]) is Ability ability) slotted.Add((slotNumbers[i], ability));

        if (minionStats.TryGetComponent(out CreatureAbilityHandler creatureAbilityHandler)) creatureAbilityHandler.ReplaceAbilities(known, slotted);

        minionStats.RefreshForm();
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref maxHitpoints);
        serializer.SerializeValue(ref maxPower);
        serializer.SerializeValue(ref healthRegeneration);
        serializer.SerializeValue(ref powerRegeneration);
        serializer.SerializeValue(ref bodyScale);
        if (serializer.IsWriter && name == null) name = "";
        serializer.SerializeValue(ref name);
        if (serializer.IsWriter)
        {
            affinities ??= Array.Empty<float>();
            knownAbilities ??= Array.Empty<int>();
            slotNumbers ??= Array.Empty<int>();
            slottedAbilities ??= Array.Empty<int>();
            potentialPaid ??= Array.Empty<int>();
        }
        serializer.SerializeValue(ref affinities);
        serializer.SerializeValue(ref knownAbilities);
        serializer.SerializeValue(ref slotNumbers);
        serializer.SerializeValue(ref slottedAbilities);
        serializer.SerializeValue(ref potentialPaid);
    }

    public bool Equals(MinionProfileData other)
    {
        return maxHitpoints == other.maxHitpoints && maxPower == other.maxPower
            && healthRegeneration == other.healthRegeneration && powerRegeneration == other.powerRegeneration
            && bodyScale == other.bodyScale && name == other.name
            && SameValues(affinities, other.affinities) && SameValues(knownAbilities, other.knownAbilities)
            && SameValues(slotNumbers, other.slotNumbers) && SameValues(slottedAbilities, other.slottedAbilities)
            && SameValues(potentialPaid, other.potentialPaid);
    }

    private static bool SameValues<TValue>(TValue[] a, TValue[] b)
    {
        if (a == null || b == null) return a == b;
        return a.SequenceEqual(b);
    }
}
