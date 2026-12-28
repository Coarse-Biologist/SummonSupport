/// <summary>The pause menu's Inventory screen: each press shows the next of crafting potential, elemental knowledge, tools, what notes taught and quest progress.</summary>
public class InventoryView
{
    private readonly PauseMenuPanel panel;
    private int page;

    public InventoryView(PauseMenuPanel panel) => this.panel = panel;

    public void ShowNext()
    {
        panel.ShowFresh();
        AlchemyInventory inventory = AlchemyInventory.Local;
        panel.Info.text = page switch
        {
            0 => $"Alchemy Inventory:\n {(inventory != null ? inventory.GetCraftingPotentialString() : "")}\n",
            1 => $"Your Elemental Knowledge:\n {(inventory != null ? inventory.GetElementalKnowlegdeString() : "")}\n",
            2 => $"Known Alchemy Tools:\n {(inventory != null ? inventory.GetKnownToolsString() : "")}\n",
            3 => $"Learned from notes:\n {PartyLessons.Describe()}\n",
            _ => $"Quest progress:\n {QuestHandler.GetQuestCompletionStats()}\n"
        };
        page = (page + 1) % 5;
    }
}
