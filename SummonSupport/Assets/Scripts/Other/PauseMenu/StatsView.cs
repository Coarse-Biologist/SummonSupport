using UnityEngine.UIElements;

/// <summary>The pause menu's Stats screen: each press shows the next of the player's stats, their abilities and each minion's stats.</summary>
public class StatsView
{
    private readonly PauseMenuPanel panel;
    private int page;

    public StatsView(PauseMenuPanel panel) => this.panel = panel;

    public void ShowNext()
    {
        panel.ShowFresh();
        int minionPage = page - 2;
        if (page == 1) ShowKnownAbilities();
        else if (page >= 2 && minionPage < AlchemyHandler.Instance.activeMinions.Count)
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
