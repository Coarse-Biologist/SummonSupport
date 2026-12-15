using UnityEngine;


namespace Quest
{
    /// <summary>
    /// A character players can talk to, such as a villager: its name, what it says first and last, and its conversation
    /// (Dialogue_SO). Villagers' characters are listed per element on the biomes (Biome_SO.Villagers).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC")]
    public class NPC_SO : ScriptableObject
    {
        [Tooltip("Shown before everything the character says.")]
        [SerializeField] public string Name = "Villager";
        [Tooltip("What the character says when a conversation starts. The Dialogue's NPC keys list the player's answers to it.")]
        [SerializeField] public string Greeting = "Oh?";
        [Tooltip("What the character says when the player says goodbye.")]
        [SerializeField] public string Goodbye = "Au revoir...";
        [Tooltip("What the character says when it has no time to talk, such as a villager running from enemies.")]
        [SerializeField] public string BusyLine = "Not now! Run!";
        [SerializeField] public Dialogue_SO Dialogue;
        [SerializeField] public QuestName GivesQuest = QuestName.None;
        [SerializeField] public int XP_Reward = 0;
        [SerializeField] public int GoldReward = 0;
        [SerializeField] public int KnowlegdeReward = 0;
        [SerializeField] public Element ElementsLootReward = Element.None;
        [SerializeField] public AlchemyLoot AlchemyLootReward = AlchemyLoot.WretchedOrgans;
        [SerializeField] public AlchemyTool AlchemyToolReward = AlchemyTool.Beaker;


        [SerializeField] public Sprite NPC_Sprite;

        public string GetResult(DialogueResult result)
        {
            Logging.Info(result.ToString());
            switch (result)
            {
                case DialogueResult.None:
                    return "";
                case DialogueResult.Quest:
                    return $"\nYou have started the quest: {GivesQuest}";
                case DialogueResult.Gold:
                    return $"\nYou have recieved {GoldReward} gold.";
                case DialogueResult.XP:
                    return $"\nYou have recieved {XP_Reward} experience.";
                case DialogueResult.Knowledge:
                    return $"\nYou have recieved {KnowlegdeReward} {ElementsLootReward} knowledge.";
                case DialogueResult.Ingredient:
                    return $" \n You have recieved {AlchemyLootReward}";
                default:
                    return "";
            }
        }
        public void UnlockDialogueOption()
        {

        }

    }
}



