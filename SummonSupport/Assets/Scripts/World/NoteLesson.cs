using System;
using System.Collections.Generic;
using Unity.Netcode;

public enum NotePlaceKind
{
    Room = 0,
    BossArena = 1,
    Village = 2,
}

/// <summary>Where a note that can teach lies. The same places are in every world of a game, so each teaches only once.</summary>
[Serializable]
public struct NotePlace : IEquatable<NotePlace>, INetworkSerializeByMemcpy
{
    public NotePlaceKind Kind;
    /// <summary>The room's element, or the village's index.</summary>
    public int Index;

    public static NotePlace Room(Element element) => new() { Kind = NotePlaceKind.Room, Index = (int)element };
    public static NotePlace BossArena(int village) => new() { Kind = NotePlaceKind.BossArena, Index = village };
    public static NotePlace Village(int village) => new() { Kind = NotePlaceKind.Village, Index = village };

    public bool Equals(NotePlace other) => Kind == other.Kind && Index == other.Index;
    public override bool Equals(object other) => other is NotePlace place && Equals(place);
    public override int GetHashCode() => ((int)Kind * 397) ^ Index;
}

/// <summary>
/// What a note taught the party: to craft a kind of ability, or an improvement; neither if it teaches nothing.
/// PartyLessons keeps them, and they are saved with the game.
/// </summary>
[Serializable]
public struct NoteLesson : INetworkSerializeByMemcpy
{
    public NotePlace Place;
    public AbilityCategory Category;
    public PartyImprovement Improvement;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    public bool Teaches => Category != AbilityCategory.None || Improvement != PartyImprovement.None;

    /// <summary>
    /// What the note in this place teaches a party that can craft these kinds of ability, by the balance settings: nothing,
    /// a kind it cannot craft yet, or an improvement (always, once it can craft every kind).
    /// The rolls depend only on the game and the place, so loading a save does not change them.
    /// </summary>
    public static NoteLesson Draw(int gameSeed, NotePlace place, Predicate<AbilityCategory> canCraft)
    {
        Random random = new(Mix(gameSeed, place));
        bool teaches = random.NextDouble() < Balance.NoteChance(place.Kind);
        bool improvementFirst = random.NextDouble() < Balance.NoteImprovementChance;
        double roll = random.NextDouble();

        NoteLesson lesson = new() { Place = place };
        if (!teaches) return lesson;
        if (!improvementFirst) lesson.Category = PickCategory(roll, canCraft);
        if (!lesson.Teaches) lesson.Improvement = PickImprovement(roll);
        if (!lesson.Teaches) lesson.Category = PickCategory(roll, canCraft); // no improvement is switched on
        return lesson;
    }

    /// <summary>What it taught, as the player reads it.</summary>
    public string Describe()
    {
        if (Category != AbilityCategory.None) return $"You can now craft {Category} abilities.";
        string amount = Balance.ImprovementAmount(Improvement).ToString("0.#");
        return Improvement switch
        {
            PartyImprovement.EtherEfficiency => $"You now use ether {amount}% more efficiently.",
            PartyImprovement.KnowledgeGain => $"You now gain {amount}% more knowledge.",
            PartyImprovement.OrganEfficiency => $"You now use organs {amount}% more efficiently.",
            PartyImprovement.CoreEfficiency => $"You now use cores {amount}% more efficiently.",
            PartyImprovement.Damage => $"You now deal {amount}% more damage.",
            PartyImprovement.Healing => $"You now heal {amount}% more.",
            PartyImprovement.SkillPoints => $"You gained {amount} skill point{(amount == "1" ? "" : "s")}.",
            _ => "",
        };
    }

    // The stronger a kind's abilities, the rarer it is.
    private static AbilityCategory PickCategory(double roll, Predicate<AbilityCategory> canCraft)
    {
        List<(AbilityCategory, double)> weights = new();
        foreach (KeyValuePair<AbilityCategory, float> kind in AbilityStrength.AverageByCategory())
            if (!canCraft(kind.Key)) weights.Add((kind.Key, 1.0 / Math.Pow(Math.Max(1f, kind.Value), Balance.StrongCategoryRarity)));
        return PickWeighted(weights, roll);
    }

    private static PartyImprovement PickImprovement(double roll)
    {
        List<(PartyImprovement, double)> weights = new();
        foreach (PartyImprovement improvement in (PartyImprovement[])Enum.GetValues(typeof(PartyImprovement)))
            if (improvement != PartyImprovement.None) weights.Add((improvement, Balance.ImprovementWeight(improvement)));
        return PickWeighted(weights, roll);
    }

    // Each with a chance in proportion to its weight; the default (None) if nothing has any. roll: from 0 to 1.
    private static T PickWeighted<T>(List<(T value, double weight)> options, double roll)
    {
        double total = 0;
        foreach ((T _, double weight) in options) total += weight;
        double left = roll * total;
        T picked = default;
        foreach ((T value, double weight) in options)
        {
            if (weight <= 0) continue;
            picked = value;
            left -= weight;
            if (left < 0) break;
        }
        return picked;
    }

    // Neighbouring seeds give System.Random related first rolls, so the place is mixed well into the game's seed.
    private static int Mix(int gameSeed, NotePlace place)
    {
        unchecked
        {
            uint hash = (uint)gameSeed;
            hash = (hash ^ (uint)place.Kind) * 16777619u;
            hash = (hash ^ (uint)place.Index) * 16777619u;
            hash = (hash ^ (hash >> 15)) * 0x85ebca6bu;
            hash = (hash ^ (hash >> 13)) * 0xc2b2ae35u;
            return (int)(hash ^ (hash >> 16));
        }
    }
}
