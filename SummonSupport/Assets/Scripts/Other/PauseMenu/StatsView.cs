using System.Text;
using UnityEngine.UIElements;

/// <summary>The pause menu's Stats screen: each press shows the next of the player's stats, their abilities, their Formulas and each minion's stats.</summary>
public class StatsView
{
    private readonly PauseMenuPanel panel;
    private int page;
    private const int FirstMinionPage = 3;

    public StatsView(PauseMenuPanel panel) => this.panel = panel;

    public void ShowNext()
    {
        panel.ShowFresh();
        int minionPage = page - FirstMinionPage;
        if (page == 1) ShowKnownAbilities();
        else if (page == 2) panel.Info.SetPrompt(FormulasText());
        else if (minionPage >= 0 && minionPage < AlchemyHandler.Instance.activeMinions.Count)
        {
            LivingBeing minion = AlchemyHandler.Instance.activeMinions[minionPage];
            panel.Info.text = $"{AlchemyHandler.LabelOf(minion)} stats:\n {minion.GetLivingBeingStats()}\n";
        }
        else
        {
            page = 0;
            panel.Info.text = $"{PlayerStats.Instance.Name} stats:\n {PlayerStats.Instance.GetLivingBeingStats()}";
        }
        page++;
    }

    // What works for the player, and how many offers they have not answered.
    private static string FormulasText()
    {
        StringBuilder text = new("Formulas:\n");
        foreach (OwnedFormula owned in PlayerStats.Instance.Formulas.Active)
        {
            string whom = owned.Formula.Scope switch { FormulaScope.Party => ", for the party", FormulaScope.Village => ", for the village", _ => "" };
            text.Append($"\n{owned.Formula.Title} ({owned.Rarity}{whom})\n{owned.Formula.DescriptionAt(owned.Rarity)}\n");
        }
        if (PlayerStats.Instance.Formulas.Active.Count == 0) text.Append("\nNone yet. Storms, elemental rooms and bosses bring you offers of them.\n");
        int waiting = FormulaOffers.Local.Waiting.Count;
        if (waiting > 0) text.Append($"\n{waiting} offer{(waiting == 1 ? " is" : "s are")} waiting. Resume and press {FormulaScreen.OpenPrompt} to choose.");
        return text.ToString();
    }

    private void ShowKnownAbilities()
    {
        panel.Info.style.display = DisplayStyle.None;
        foreach (Ability ability in PlayerStats.Instance.abilityHandler.Abilities)
        {
            Button button = panel.AddContainerButton(ability.Name);
            button.clicked += () =>
            {
                panel.Info.style.display = DisplayStyle.Flex;
                panel.Info.text = ability.DisplayAbilityInfo();
            };
        }
    }
}
