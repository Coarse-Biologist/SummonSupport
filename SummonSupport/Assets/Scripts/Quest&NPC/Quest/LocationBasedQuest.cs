using Quest;
using SummonSupportEvents;
using UnityEngine;

public class LocationBasedQuest : MonoBehaviour, IQuest
{
    [field: SerializeField] public string Description { private set; get; } = "";
    [SerializeField] public Quest_SO completesQuest;
    [SerializeField] public Quest_SO grantsQuest;
    [field: SerializeField] private DialogueAndAudio_SO AudioAndDialogue;


    // Stay rather than Enter: a player already standing here when the quest becomes active still triggers it.
    void OnTriggerStay(Collider collision)
    {
        if (!IsReady) return;
        if (collision.gameObject.TryGetComponent(out PlayerStats playerAudio))
        {
            TriggerDialogue();
            // Every machine sees any player walk in here; the host decides the quests and tells everyone (see QuestHandler).
            if (NetworkSession.IsAuthority)
            {
                CompleteQuest();
                GrantQuest();
            }
            Destroy(gameObject);
        }
    }
    /// <summary>
    /// Whether walking in here does anything yet: only once the quest it completes is active, so passing through
    /// early does not use it up. Clients see the same active quests as the host (see QuestHandler).
    /// </summary>
    private bool IsReady => completesQuest == null || QuestHandler.HasActiveQuest(completesQuest);

    public void TriggerDialogue()
    {
        if (AudioAndDialogue != null)
            EventDeclarer.PlayerDialogue?.Invoke(AudioAndDialogue);
    }
    public void CompleteQuest()
    {
        Debug.Log($"This quest was completeded: {completesQuest} in location based quest schlick?");

        if (QuestHandler.HasActiveQuest(completesQuest))
        {
            Debug.Log($"This quest was an active quest: {completesQuest}");

            if (completesQuest != null)
                EventDeclarer.QuestCompleted?.Invoke(completesQuest);
        }
        else Debug.Log($"This quest was not an acitve quest: {completesQuest}");

    }

    public void GrantQuest()
    {
        if (QuestHandler.HasCompletedQuest(completesQuest) & !QuestHandler.HasActiveQuest(grantsQuest))
        {
            if (grantsQuest != null)
                EventDeclarer.QuestStarted?.Invoke(grantsQuest);
        }
    }



}
