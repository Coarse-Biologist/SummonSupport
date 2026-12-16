using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a boss is and what it does in each stage of its fight: its name, its element, and per stage the abilities it
/// fights with, how it moves, whether it dodges, heals in pools of its element and summons creatures. A boss prefab
/// (BossStats) names its Boss asset; the world generator puts one boss in the arena behind each village's gate.
///
/// Every number of a boss (hitpoints, speed, when each stage starts, how often it attacks, how many it summons, how it
/// strafes and dodges) is in the balance settings (Bosses), so all bosses are balanced in one place. Stage k of a boss
/// uses the balance settings' stage row k; a boss with more stages than there are rows uses only as many as there are.
/// </summary>
[CreateAssetMenu(menuName = "SummonSupport/Boss")]
public class Boss_SO : ScriptableObject
{
    [Tooltip("The name on the boss bar and in the announcements.")]
    [SerializeField] private string bossName = "Boss";
    [Tooltip("Shown under its name on the boss bar, e.g. \"Warden of the Ember Gate\".")]
    [SerializeField] private string epithet;
    [Tooltip("The boss's element: it thrives on it (Boss Element Affinity), heals in its pools, its arena is of its biome and its summons are of it.")]
    [SerializeField] private Element element = Element.Heat;
    [Tooltip("Announced to every player as the fight starts.")]
    [SerializeField, TextArea] private string challenge;
    [Tooltip("Announced to every player when it is defeated.")]
    [SerializeField, TextArea] private string defeat;
    [Tooltip("The creatures its stages summon, picked at random. Empty: the creatures of its element's biome.")]
    [SerializeField] private GameObject[] summons = new GameObject[0];
    [Tooltip("Its stages, the first first. The balance settings' Boss Stages say when each starts and its numbers.")]
    [SerializeField] private List<BossStage> stages = new() { new BossStage() };

    public string BossName => bossName;
    public string Epithet => epithet;
    public Element Element => element;
    public string Challenge => challenge;
    public string Defeat => defeat;
    public IReadOnlyList<GameObject> Summons => summons;
    public IReadOnlyList<BossStage> Stages => stages;

    /// <summary>How many stages the fight has: the boss's own, at most as many as the balance settings have rows for.</summary>
    public int StageCount => Mathf.Min(stages.Count, BalanceSettings_SO.Current.BossStages.Count);

    private void OnValidate()
    {
        int rows = BalanceSettings_SO.Current.BossStages.Count;
        if (stages.Count > rows)
            Debug.LogWarning($"[Boss] {name} has {stages.Count} stages, but the balance settings have Boss Stages rows for {rows}: only the first {rows} are fought. Add rows to use the others.", this);
    }
}

/// <summary>What a boss does in one stage of its fight.</summary>
[Serializable]
public class BossStage
{
    [Tooltip("The stage's name on the boss bar, e.g. \"Kindling\".")]
    [SerializeField] private string stageName = "Stage";
    [Tooltip("Announced to every player as the stage starts (not for the first stage: its Challenge is).")]
    [SerializeField, TextArea] private string announcement;
    [Tooltip("The abilities it fights with in this stage; they replace the previous stage's.")]
    [SerializeField] private List<Ability> abilities = new();
    [SerializeField] private ChaseMovement movement = ChaseMovement.Chase;
    [Tooltip("Whether it sidesteps projectiles and telegraphed attacks coming at it (balance settings: dodging).")]
    [SerializeField] private bool dodges;
    [Tooltip("Whether it goes to heal in pools of its element when hurt (balance settings: healing in pools).")]
    [SerializeField] private bool healsInPools;
    [Tooltip("Whether it summons creatures as the stage starts (how many: the stage's balance row).")]
    [SerializeField] private bool summons;

    public string StageName => stageName;
    public string Announcement => announcement;
    public IReadOnlyList<Ability> Abilities => abilities;
    public ChaseMovement Movement => movement;
    public bool Dodges => dodges;
    public bool HealsInPools => healsInPools;
    public bool Summons => summons;
}
