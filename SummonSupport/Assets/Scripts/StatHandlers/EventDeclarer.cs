using System.Collections.Generic;
using Quest;
using UnityEngine;
using UnityEngine.Events;

namespace SummonSupportEvents
{
    public static class EventDeclarer
    {
        public static UnityEvent<LivingBeing, AttributeType> maxAttributeChanged = new();

        #region Quests
        public static UnityEvent<Quest_SO> QuestStarted = new();
        public static UnityEvent<Quest_SO> QuestCompleted = new();
        public static UnityEvent<RepeatableAccomplishments, int> RepeatableQuestCompleted = new UnityEvent<RepeatableAccomplishments, int>();
        /// <summary>A one-time accomplishment happened (e.g. finishing a level). Invoke it where it happens.</summary>
        public static UnityEvent<BoolAccomplishments> BoolQuestCompleted = new();
        public static UnityEvent<EnemyStats> EnemyDefeated = new();

        #endregion
        public static UnityEvent<AlchemyTool> toolGained = new();
        public static UnityEvent<GameObject> minionDied = new();
        public static UnityEvent<GameObject> minionRecycled = new();
        public static UnityEvent<LivingBeing> renameMinion = new();

        public static UnityEvent<MinionStats> newMinionAdded = new();

        public static UnityEvent<MinionStats> SetActiveMinion = new();
        public static UnityEvent<MovementAttributes, float> SpeedAttributeChanged = new();
        public static UnityEvent<int, Ability> SlotChanged = new();
        public static UnityEvent<int, Ability> NewAbilityUI = new();

        public static UnityEvent<int> AbilityUsed = new(); // int should be the index of the ability
        public static UnityEvent<DialogueAndAudio_SO> PlayerDialogue = new();
        public static UnityEvent<float> GeneralVolumeChanged = new();
        public static UnityEvent<float> FootstepVolumeChanged = new();

        public static UnityEvent<SpawnLocationInfo> SpawnEnemies = new();

        public static UnityEvent<bool> PlayerDead = new();
        public static UnityEvent<List<string>> PlayerLevelUp = new(); // should I be passing this?
        public static UnityEvent PlayerFootstep = new();
        public static UnityEvent<Vector3> ShowQuestDirectionArrow = new();



        public static UnityEvent<Ability> PlayerLearnedAbility = new();
        public static UnityEvent PauseGame = new();
        public static UnityEvent UnpauseGame = new();
        public static UnityEvent ShowPauseScreen = new();
        public static UnityEvent HidePauseScreen = new();
        /// <summary>The local player started (true) or stopped (false) using a menu such as the alchemy bench.</summary>
        public static UnityEvent<bool> UsingUI = new();


        public static UnityEvent<float> ShakeCamera = new();

        #region status effects
        public static UnityEvent<LivingBeing> ViciousDeath = new();
        public static UnityEvent<LivingBeing> FrozenSolid = new();
        public static UnityEvent<LivingBeing> GraspingVines = new();
        public static UnityEvent<LivingBeing> SpreadVirus = new();
        public static UnityEvent<LivingBeing> IonizedAttack = new();
        public static UnityEvent<Rigidbody> PlantAttack = new();
        public static UnityEvent<LivingBeing> Overheating = new();
        public static UnityEvent<LivingBeing> Slipping = new();







        #endregion
    }
}
