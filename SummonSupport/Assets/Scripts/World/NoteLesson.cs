using System;
using System.Collections.Generic;
using Unity.Netcode;

/// <summary>
/// A kind of ability the party can craft, and the handwritten note that taught it. The alchemy system keeps the party's
/// lessons, the same on every machine (AlchemyHandler.ReadNote); a kind is only ever taught once.
/// </summary>
public readonly struct NoteLesson : IEquatable<NoteLesson>, INetworkSerializeByMemcpy
{
    /// <summary>For a kind the party already knew when the level started: no note of this world taught it.</summary>
    public const int NoNote = -1;

    /// <summary>The note's own seed, from the world's (WorldGenerator), which tells it from every other note.</summary>
    public readonly int Note;
    public readonly AbilityCategory Category;

    public NoteLesson(int note, AbilityCategory category)
    {
        Note = note;
        Category = category;
    }

    public bool Equals(NoteLesson other) => Note == other.Note && Category == other.Category;
    public override bool Equals(object other) => other is NoteLesson lesson && Equals(lesson);
    public override int GetHashCode() => HashCode.Combine(Note, Category);

    /// <summary>
    /// What a note teaches a party that knows these kinds: one it does not know, by the note's seed, or None if there is
    /// none left. The stronger a kind's abilities, the rarer it is (AbilityStrength.AverageByCategory, StrongCategoryRarity
    /// in the balance settings).
    /// </summary>
    public static AbilityCategory Pick(int note, Predicate<AbilityCategory> known)
    {
        // Each kind waits a random time, on average as long as it is rare; the first unknown one is taught. This picks
        // each with a chance in proportion to its weight.
        Random random = new(note);
        Dictionary<AbilityCategory, float> strengths = AbilityStrength.AverageByCategory();
        AbilityCategory picked = AbilityCategory.None;
        double shortest = double.PositiveInfinity;
        foreach (AbilityCategory category in (AbilityCategory[])Enum.GetValues(typeof(AbilityCategory)))
        {
            double roll = random.NextDouble();
            if (!strengths.TryGetValue(category, out float strength) || known(category)) continue;
            double rarity = Math.Pow(Math.Max(1.0, strength), BalanceSettings_SO.Current.StrongCategoryRarity);
            double wait = -Math.Log(1.0 - roll) * rarity;
            if (wait >= shortest) continue;
            shortest = wait;
            picked = category;
        }
        return picked;
    }
}
