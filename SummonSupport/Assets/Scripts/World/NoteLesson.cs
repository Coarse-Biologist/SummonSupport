using System;
using System.Collections.Generic;

/// <summary>
/// What a handwritten note teaches its reader: to craft one more kind of ability at the bench (AlchemyInventory.CanCraft),
/// one they cannot craft yet, so no note is wasted while there is something left to learn. Which one is random: the
/// stronger a kind's abilities, the rarer it is (AbilityStrength.AverageByCategory, StrongCategoryRarity in the balance settings).
///
/// The note's seed comes from the world's, so on every machine the same note teaches the same to players who can craft
/// the same. Each player reads the notes for themselves; what they learn is saved with their character.
/// The world generator keeps the lesson, so a note teaches once however often it is read or its village is built again.
/// </summary>
public class NoteLesson
{
    private readonly int seed;
    private AbilityCategory taught;

    public NoteLesson(int seed) => this.seed = seed;

    /// <summary>Teaches the reader, the first time; returns the kind of ability the note taught, or None if they could craft every kind already.</summary>
    public AbilityCategory Teach(AlchemyInventory reader)
    {
        if (taught == AbilityCategory.None)
        {
            taught = Pick(reader);
            reader.LearnCategory(taught);
        }
        return taught;
    }

    // Each kind waits a random time, on average as long as it is rare; the first the reader cannot craft is taught. This
    // picks each with a chance in proportion to its weight, and what the reader can craft changes nothing about the rest.
    private AbilityCategory Pick(AlchemyInventory reader)
    {
        Random random = new(seed);
        Dictionary<AbilityCategory, float> strengths = AbilityStrength.AverageByCategory();
        AbilityCategory picked = AbilityCategory.None;
        double shortest = double.PositiveInfinity;
        foreach (AbilityCategory category in (AbilityCategory[])Enum.GetValues(typeof(AbilityCategory)))
        {
            double roll = random.NextDouble(); // drawn for every kind, so a seed always gives the same order
            if (!strengths.TryGetValue(category, out float strength) || reader.CanCraft(category)) continue;
            double rarity = Math.Pow(Math.Max(1.0, strength), BalanceSettings_SO.Current.StrongCategoryRarity);
            double wait = -Math.Log(1.0 - roll) * rarity;
            if (wait >= shortest) continue;
            shortest = wait;
            picked = category;
        }
        return picked;
    }
}
