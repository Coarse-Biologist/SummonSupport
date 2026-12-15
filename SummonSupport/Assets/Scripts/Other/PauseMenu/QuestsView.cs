/// <summary>The pause menu's Quests screen: each press shows the next active quest.</summary>
public class QuestsView
{
    private readonly PauseMenuPanel panel;
    private int questIndex;

    public QuestsView(PauseMenuPanel panel) => this.panel = panel;

    public void ShowNext()
    {
        panel.ShowFresh();
        if (QuestHandler.ActiveQuests.Count == 0)
        {
            panel.Info.text = "No active quests.";
            return;
        }
        questIndex++;
        if (questIndex >= QuestHandler.ActiveQuests.Count) questIndex = 0;
        panel.Info.text = QuestHandler.GetQuestInfo(QuestHandler.ActiveQuests[questIndex]);
    }
}
