using System;
using System.Collections.Generic;
using Unity.Netcode;

public enum NotePlaceKind
{
    Room = 0,
    BossArena = 1,
    Village = 2,
    /// <summary>In the village an element's path leaves from (Biome_SO.VillageNotes).</summary>
    ElementVillage = 3,
}

/// <summary>Which note it is: where it lies, and which of the notes written for that place. They are the same in every world of a game, so each teaches only once.</summary>
[Serializable]
public struct NotePlace : IEquatable<NotePlace>, INetworkSerializeByMemcpy
{
    public NotePlaceKind Kind;
    /// <summary>The element whose note it is (Room, ElementVillage), or the village's index.</summary>
    public int Index;
    /// <summary>Which of the notes written for the place it is, from 0.</summary>
    public int Number;
    /// <summary>A research note: all it gives is the idea for an alchemy tool. It lies there beside the others.</summary>
    public bool Research;

    /// <summary>The first note of the first village, which a new party finds before it has fought its way anywhere.</summary>
    public bool IsFirstOfGame => !Research && Kind == NotePlaceKind.Village && Index == 0 && Number == 0;

    /// <summary>The element it is about, of which it gives knowledge; None for the notes of a village or a boss arena, and for research notes.</summary>
    public Element Element => !Research && Kind is NotePlaceKind.Room or NotePlaceKind.ElementVillage ? (Element)Index : Element.None;

    /// <summary>The one research note that lies in no room or arena: in a village or by a path, wherever the world's seed puts it.</summary>
    public static NotePlace StrayResearch => new() { Kind = NotePlaceKind.Village, Index = -1, Research = true };
    /// <summary>The research note at this place.</summary>
    public NotePlace AsResearch() => new() { Kind = Kind, Index = Index, Research = true };

    public static NotePlace Room(Element element) => new() { Kind = NotePlaceKind.Room, Index = (int)element };
    public static NotePlace ElementVillage(Element element) => new() { Kind = NotePlaceKind.ElementVillage, Index = (int)element };
    public static NotePlace BossArena(int village) => new() { Kind = NotePlaceKind.BossArena, Index = village };
    public static NotePlace Village(int village) => new() { Kind = NotePlaceKind.Village, Index = village };

    public bool Equals(NotePlace other) => Kind == other.Kind && Index == other.Index && Number == other.Number && Research == other.Research;
    public override bool Equals(object other) => other is NotePlace place && Equals(place);
    public override int GetHashCode() => ((((int)Kind * 397) ^ Index) * 397) ^ (Research ? -1 - Number : Number);
}

/// <summary>
/// What a note taught the party: to craft a kind of ability, or an improvement, or neither; and, if it is an element's
/// note, knowledge of that element (AlchemyInventory.ReceiveElementNotes).
/// PartyLessons keeps them, and they are saved with the game.
/// </summary>
[Serializable]
public struct NoteLesson : INetworkSerializeByMemcpy
{
    public NotePlace Place;
    public AbilityCategory Category;
    public PartyImprovement Improvement;
    /// <summary>A research note's: whether it gives the idea for a tool, and which.</summary>
    public bool InspiresTool;
    public AlchemyTool Tool;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    public bool Teaches => TeachesByChance || GivesKnowledge || InspiresTool;
    private bool TeachesByChance => Category != AbilityCategory.None || Improvement != PartyImprovement.None;
    private bool GivesKnowledge => Place.Element != Element.None && Balance.ElementNoteKnowledge > 0;

    /// <summary>
    /// What this note teaches a party that can craft these kinds of ability, by the chances in the balance settings: a kind
    /// it cannot craft yet (or an improvement, once it can craft every kind), an improvement, or nothing.
    /// The rolls depend only on the game and the note, so loading a save does not change them.
    /// </summary>
    public static NoteLesson Draw(int gameSeed, NotePlace place, Predicate<AbilityCategory> canCraft)
    {
        Random random = new(Mix(gameSeed, place));
        double outcome = random.NextDouble();
        double pick = random.NextDouble();

        NoteLesson lesson = new() { Place = place };
        float abilityChance = place.IsFirstOfGame && Balance.FirstNoteTeachesAbility ? 1f : Balance.NoteAbilityChance(place.Kind);
        if (outcome >= abilityChance + Balance.NoteImprovementChance(place.Kind)) return lesson; // only lore
        if (outcome < abilityChance) lesson.Category = PickCategory(pick, canCraft);
        if (!lesson.TeachesByChance) lesson.Improvement = PickImprovement(pick);
        return lesson;
    }

    /// <summary>What it taught, as the player reads it.</summary>
    public string Describe()
    {
        if (InspiresTool) return $"This gives you an idea for a new tool: {GeneralFunctions.GetCleanEnumString(Tool)}! You can create it at any alchemy bench.";
        string taught = Category != AbilityCategory.None ? $"You can now craft {Category} abilities." : DescribeImprovement();
        if (!GivesKnowledge) return taught;
        string knowledge = $"You gained {Balance.ElementNoteKnowledge} {Place.Element} knowledge.";
        return taught.Length > 0 ? $"{taught} {knowledge}" : knowledge;
    }

    private string DescribeImprovement()
    {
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

    /// <summary>What an improvement adds up to after being taught this many times, in a few words; null for skill points, which are not lasting.</summary>
    public static string DescribeTotal(PartyImprovement improvement, int times)
    {
        string name = improvement switch
        {
            PartyImprovement.EtherEfficiency => "Ether use efficiency",
            PartyImprovement.KnowledgeGain => "Knowledge gain",
            PartyImprovement.OrganEfficiency => "Organ use efficiency",
            PartyImprovement.CoreEfficiency => "Core use efficiency",
            PartyImprovement.Damage => "Damage",
            PartyImprovement.Healing => "Healing",
            _ => null,
        };
        return name != null ? $"{name} +{(times * Balance.ImprovementAmount(improvement)).ToString("0.#")}%" : null;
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

    // Neighbouring seeds give System.Random related first rolls, so the note is mixed well into the game's seed.
    private static int Mix(int gameSeed, NotePlace place)
    {
        unchecked
        {
            uint hash = (uint)gameSeed;
            hash = (hash ^ (uint)place.Kind) * 16777619u;
            hash = (hash ^ (uint)place.Index) * 16777619u;
            hash = (hash ^ (uint)place.Number) * 16777619u;
            hash = (hash ^ (hash >> 15)) * 0x85ebca6bu;
            hash = (hash ^ (hash >> 13)) * 0xc2b2ae35u;
            return (int)(hash ^ (hash >> 16));
        }
    }
}
