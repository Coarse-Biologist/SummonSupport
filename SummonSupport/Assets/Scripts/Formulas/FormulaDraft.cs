using System.Collections.Generic;
using System.Linq;

/// <summary>What earns a player offers of Formulas.</summary>
public enum FormulaSource
{
    Storm,
    Room,
    Boss,
}

/// <summary>
/// Draws the Formulas a player is offered. Those of the room's element and of elements the player is good with come more
/// often, and with two cards or more one fits what the player has (if any does), so they can build on it, and one does
/// not, so runs stay different.
///
/// Formulas of one class (an exploit for each status effect, a scholar for each element...) are a family: it is drawn as
/// one, as likely as the likeliest of them, and then one of them is picked. So a large family crowds nothing out.
/// </summary>
public static class FormulaDraft
{
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    /// <param name="element">The element of the room that earned it; None for other sources.</param>
    /// <param name="waiting">The cards of the player's other offers, which are not offered again.</param>
    /// <param name="drawsWithoutEpic">How many offers in a row had no Epic card, which makes one likelier.</param>
    public static List<FormulaRecord> Draw(PlayerStats player, FormulaSource source, Element element, IReadOnlyCollection<FormulaRecord> waiting, int drawsWithoutEpic, System.Random random)
    {
        List<Formula_SO> pool = GameCatalog.Current.Formulas.Where(formula => formula.Weight > 0f
            && waiting.All(card => card.id != formula.Id)
            && player.Formulas.Accepts(formula)
            && formula.CanOffer(player)).ToList();

        List<FormulaRecord> cards = new();
        int count = Balance.FormulaCards;
        if (count >= 2)
        {
            TakeFrom(pool.Where(formula => Fits(formula, player)));
            TakeFrom(pool.Where(formula => !Fits(formula, player)));
        }
        while (cards.Count < count && pool.Count > 0) TakeFrom(pool);
        return cards.OrderBy(_ => random.Next()).ToList(); // so its place doesn't tell which card is which

        void TakeFrom(IEnumerable<Formula_SO> candidates)
        {
            List<IGrouping<System.Type, Formula_SO>> families = candidates.GroupBy(candidate => candidate.GetType()).ToList();
            if (families.Count == 0) return;
            IGrouping<System.Type, Formula_SO> family = Pick(families, candidate => candidate.Max(Weight), random);
            Formula_SO formula = Pick(family.ToList(), Weight, random);
            pool.Remove(formula);
            FormulaRarity rarity = Pick(Rarities(formula), candidate => Balance.FormulaRarityWeight(candidate, source, drawsWithoutEpic), random);
            cards.Add(new FormulaRecord { id = formula.Id, rarity = rarity });
        }

        float Weight(Formula_SO formula) => WeightOf(formula, player, element);
    }

    private static List<FormulaRarity> Rarities(Formula_SO formula) =>
        ((FormulaRarity[])System.Enum.GetValues(typeof(FormulaRarity))).Where(rarity => formula.AmountAt(rarity) != 0f).ToList();

    /// <summary>Whether it goes with a Formula the player has, or belongs to an element they are good with.</summary>
    private static bool Fits(Formula_SO formula, PlayerStats player) =>
        formula.GoesWith.Any(player.Formulas.Has) || IsOfOwnElement(formula, player);

    private static bool IsOfOwnElement(Formula_SO formula, PlayerStats player) =>
        formula.Elements.Any(element => player.GetBaseAffinity(element) >= Balance.FormulaElementAffinity);

    private static float WeightOf(Formula_SO formula, PlayerStats player, Element roomElement)
    {
        float weight = formula.Weight;
        if (formula.Elements.Contains(roomElement)) weight *= Balance.FormulaRoomElementWeight;
        if (IsOfOwnElement(formula, player)) weight *= Balance.FormulaOwnElementWeight;
        return weight;
    }

    // One of the options, each as likely as its weight says; the default if there are none.
    private static T Pick<T>(List<T> options, System.Func<T, float> weightOf, System.Random random)
    {
        if (options.Count == 0) return default;
        double roll = random.NextDouble() * options.Sum(weightOf);
        foreach (T option in options)
        {
            roll -= weightOf(option);
            if (roll <= 0) return option;
        }
        return options[^1];
    }
}
