using UnityEngine;
using Quest;
using SummonSupportEvents;

/// <summary>
/// Who an NPC is (its NPC_SO: set on the prefab, or at runtime, as for villagers) and whether its quest has unlocked
/// the extra lines of its conversation. NPC_UI_Handler holds the conversation itself.
/// </summary>
public class NPC_Handler : MonoBehaviour
{

    public bool dialogueUnlocked { private set; get; } = false;
    [SerializeField] public NPC_SO npcData;

    private Dialogue_SO NpcDialogue => npcData != null ? npcData.Dialogue : null;

    void OnEnable()
    {
        EventDeclarer.QuestCompleted.AddListener(CheckUnlockDialogue);
        CheckQuestDoneAlready();
    }
    void OnDisable()
    {
        EventDeclarer.QuestCompleted.RemoveListener(CheckUnlockDialogue);
    }

    /// <summary>Makes the NPC this character, e.g. a villager given its character when its village houses it.</summary>
    public void SetCharacter(NPC_SO character)
    {
        npcData = character;
        dialogueUnlocked = false;
        CheckQuestDoneAlready();
    }

    // The quest may have been done before this NPC loaded (a loaded save, or a game joined part way).
    private void CheckQuestDoneAlready()
    {
        if (NpcDialogue != null && NpcDialogue.questToUnlockDialogue != null && QuestHandler.HasCompletedQuest(NpcDialogue.questToUnlockDialogue))
            UnlockDialogue();
    }

    private void CheckUnlockDialogue(Quest_SO quest)
    {
        if (NpcDialogue != null && quest == NpcDialogue.questToUnlockDialogue)
        {
            UnlockDialogue();
        }
    }

    private void UnlockDialogue()
    {
        dialogueUnlocked = true;
    }


}
