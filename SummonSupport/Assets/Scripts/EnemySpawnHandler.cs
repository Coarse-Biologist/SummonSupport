using System;
using System.Collections;
using System.Collections.Generic;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;

public class EnemySpawnHandler : MonoBehaviour
{
    [field: SerializeField] public bool Active { get; private set; } = false;

    [field: SerializeField] public GameObject[] enemyPrefab { get; private set; } = new GameObject[3];
    [field: SerializeField] public GameObject SpawnCenter { get; private set; } = null;
    [field: SerializeField] public List<GameObject> AllCreatures { get; private set; } = new();
    [field: SerializeField] public List<CreatureDict> ElementCreatureDict { get; private set; } = new();

    #region Creature scaling
    // How creatures scale with their level, and the level chances per difficulty, are in the balance settings (BalanceSettings_SO).
    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    [field: SerializeField] public Difficulty Difficulty { get; private set; } = Difficulty.Novice;

    // The difficulty chosen when the game was started or hosted overrides every spawner's own Difficulty.
    // Only the host spawns enemies, so this does not need to reach clients.
    public Difficulty CurrentDifficulty => GameSession.Difficulty ?? Difficulty;
    #endregion

    #region Setup
    void Start()
    {
        //if (Active) InvokeRepeating("SpawnEnemies", 0f, 10f);
    }


    void OnEnable()
    {
        EventDeclarer.SpawnEnemies.AddListener(SpawnEnemies);
    }
    void OnDisable()
    {
        EventDeclarer.SpawnEnemies.RemoveListener(SpawnEnemies);
    }

    #endregion

    #region Spawn logic
    public void SpawnEnemies(SpawnLocationInfo spawnInfo = null)
    {
        StartCoroutine(SpawnWavesOfEnemies(spawnInfo));
    }
    private IEnumerator SpawnWavesOfEnemies(SpawnLocationInfo spawnInfo = null)
    {
        if (!NetworkSession.IsAuthority) yield break;
        if (spawnInfo == null) spawnInfo = SpawnCenter.GetComponentInChildren<SpawnLocationInfo>();
        if (spawnInfo == null) throw new Exception("Spawn info doesnt exist for the function: (Spawn waves of enemies)!");
        if (spawnInfo.Creatures.Length > 0)
        {
            for (int i = spawnInfo.Waves; i > 0; i--)
            {
                //Debug.Log($"Spawning wave {i}");
                List<LivingBeing> spawnedCreatures = new();

                List<Vector3> spawnLocs = GetSpawnLocations(spawnInfo.transform.position, spawnInfo.Radius, spawnInfo.MinimumCreaturesPerWave);
                foreach (Vector3 loc in spawnLocs)
                {
                    GameObject SpawnedCreature = Instantiate(spawnInfo.Creatures[UnityEngine.Random.Range(0, spawnInfo.Creatures.Length)], loc, Quaternion.identity);
                    LivingBeing livingBeing = SpawnedCreature.GetComponent<LivingBeing>();
                    int level = GetNumBasedOnDifficulty();
                    ModifyCreatureStats(level, livingBeing, spawnInfo);
                    // destroyWithScene: a reloaded level (e.g. Restart) starts without the previous level's creatures.
                    if (NetworkSession.IsOnline) SpawnedCreature.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
                    spawnedCreatures.Add(livingBeing);
                }
                if (spawnInfo.MoveTowardLocation && spawnInfo.TargetLocation != null)
                {
                    foreach (LivingBeing lb in spawnedCreatures)
                    {
                        MoveTowardTarget(lb, spawnInfo.TargetLocation.position);
                    }
                }
                yield return new WaitForSeconds(spawnInfo.SecondsPerWave);
            }
        }
        else Debug.Log($"The invoked spawn center {spawnInfo} contains no creatures.");
    }

    private void MoveTowardTarget(LivingBeing creature, Vector3 loc)
    {
        if (creature.TryGetComponent(out AIStateHandler stateHandler))
        {
            stateHandler.lastSeenLoc = loc;
            // Marches toward loc; once it sees hostiles it picks its own target (see AIPeacefulState.CheckTargetInRange).
            stateHandler.SetTarget(NetworkPlayer.NearestLivingPlayer(loc) ?? PlayerStats.Instance);
            stateHandler.SetCurrentState(stateHandler.chaseState);
        }

    }

    private List<Vector3> GetSpawnLocations(Vector3 origin, float radius, int desiredSpawns)
    {
        if (desiredSpawns == 0)
        {
            desiredSpawns += GetNumBasedOnDifficulty() + 1;
        }
        else desiredSpawns += GetNumBasedOnDifficulty();
        List<Vector3> spawnLocs = new();
        for (int i = 0; i < desiredSpawns; i++)
        {
            spawnLocs.Add(new Vector3(origin.x + GetRandomOffset(radius), origin.y, origin.z + GetRandomOffset(radius)));
        }
        return spawnLocs;
    }

    private float GetRandomOffset(float radius)
    {
        return UnityEngine.Random.Range(-radius, radius);
    }

    #endregion

    #region Creature Modification and Specialization
    public void ModifyCreatureStats(int level, LivingBeing originalCreatureStats, SpawnLocationInfo spawnInfo = null) // should pass the stats of a creature which has already been instantiated
    {
        Element element = SelectCreatureElement(spawnInfo);
        PhysicalType physical = SelectCreaturePhysical(spawnInfo);
        if (level > 0)
        {
            originalCreatureStats.SetAttribute(AttributeType.MaxHitpoints, ScaledMaxHitpoints(originalCreatureStats.GetBaseAttribute(AttributeType.MaxHitpoints), level));
            originalCreatureStats.SetAttribute(AttributeType.MaxPower, ScaledMaxPower(originalCreatureStats.GetBaseAttribute(AttributeType.MaxPower), level));
            originalCreatureStats.RestoreResources();
            // The base rates: the creature has just been created, so its Start (which used to reset the totals) hasn't run yet.
            originalCreatureStats.ChangeHealthRegeneration(spawnInfo.CreaturStrengthScalar * originalCreatureStats.HealthRegeneration * Balance.RegenerationScalePerLevel * level);
            originalCreatureStats.ChangePowerRegeneration(spawnInfo.CreaturStrengthScalar * originalCreatureStats.PowerRegeneration * Balance.RegenerationScalePerLevel * level);
            originalCreatureStats.ChangePhysicalResistance(physical, PhysicalResistanceGain(level, spawnInfo));
        }
        if (element != Element.None) originalCreatureStats.ChangeAffinity(element, ElementAffinityGain(level, spawnInfo));
        ModifyCreatureAbilties(level, originalCreatureStats, element, physical);
        if (!ElementalAppearance.TryRefresh(originalCreatureStats))
            ColorChanger.ChangeElementalIndicatorByAffinity(originalCreatureStats);

    }
    // How a creature of a level is made stronger than its prefab (level 0); the balance report (BalanceReport) uses these too.
    public static float ScaledMaxHitpoints(float baseHitpoints, int level) => level > 0 ? baseHitpoints * Balance.HitpointsScalePerLevel * level : baseHitpoints;
    public static float ScaledMaxPower(float basePower, int level) => level > 0 ? basePower * Balance.PowerScalePerLevel * level : basePower;
    /// <summary>Affinity in its element that a creature of the level, spawned with an element, gains.</summary>
    public static float ElementAffinityGain(int level, SpawnLocationInfo spawnInfo) =>
        spawnInfo.CreaturStrengthScalar * (Balance.BaseElementAffinity + Balance.AffinityPerLevel * level);
    /// <summary>
    /// The most Core Power an extra ability of a spawned creature may cost to learn: what the bench offers a player of the
    /// party's average level, plus the creature's level - 1 (balance settings). No limit when the setting is off.
    /// </summary>
    public static int AbilityCoreBudget(int creatureLevel, int partyLevel)
    {
        if (!Balance.ScaleEnemyAbilitiesWithPartyLevel) return int.MaxValue;
        return Balance.BenchCorePerPlayerLevel * Mathf.Max(1, partyLevel + creatureLevel - 1);
    }

    /// <summary>Resistance to its physical type that a creature of the level gains.</summary>
    public static float PhysicalResistanceGain(int level, SpawnLocationInfo spawnInfo) => spawnInfo.CreaturStrengthScalar * Balance.PhysicalResistancePerLevel * level;

    private Element SelectCreatureElement(SpawnLocationInfo spawnInfo = null)
    {
        if (spawnInfo.PreferedElement == Element.None)
        {
            if (UnityEngine.Random.Range(0, 100) < spawnInfo.ElementChance)
                return GeneralFunctions.GetRandomElement();
            else return Element.None;
        }
        else return spawnInfo.PreferedElement;
    }
    private PhysicalType SelectCreaturePhysical(SpawnLocationInfo spawnInfo = null)
    {
        if (spawnInfo == null || spawnInfo.PreferedPhysical == PhysicalType.None)
            return PhysicalType.None;
        else return spawnInfo.PreferedPhysical;
    }
    public void ModifyCreatureAbilties(int level, LivingBeing livingBeing, Element element, PhysicalType physical)
    {
        CreatureAbilityHandler abilityHandler = (CreatureAbilityHandler)livingBeing.abilityHandler;
        int budget = AbilityCoreBudget(level, NetworkPlayer.AveragePartyLevel());
        if (element != Element.None) AbilityLibrary.AddElementalAbilities(level, livingBeing, element, budget);
        if (physical != PhysicalType.None) AbilityLibrary.AddPhysicalAbilities(level, livingBeing, physical, budget);
        if (element == Element.None && physical != PhysicalType.None) abilityHandler.AddNextAbilitySlot(AbilityLibrary.abilityLibrary.defaultAttack);
    }


    private int GetNumBasedOnDifficulty() => CreatureLevelForRoll(CurrentDifficulty, UnityEngine.Random.Range(0, 100));

    /// <summary>The creature level (0 to 3) a roll of 0 to 99 gives at a difficulty (balance settings).</summary>
    public static int CreatureLevelForRoll(Difficulty difficulty, int roll) => Balance.CreatureLevelForRoll(difficulty, roll);

    #endregion
}
//private void SpawnEnemies()
//{
//    SpawnLocationInfo spawnInfo = SpawnCenter.GetComponentInChildren<SpawnLocationInfo>();
//    if (spawnInfo == null) throw new Exception("Spawn info doesnt exist for the function: (Spawn waves of enemies)!");
//
//    if (spawnInfo != null & spawnInfo.Creatures.Length > 0)
//    {
//        List<GameObject> spawnedCreatures = new();
//
//        List<Vector3> spawnLocs = GetSpawnLocations(SpawnCenter.transform.position, spawnInfo.Radius, spawnInfo.MinimumCreaturesPerWave);
//        foreach (Vector3 loc in spawnLocs)
//        {
//            GameObject SpawnedCreature = Instantiate(spawnInfo.Creatures[UnityEngine.Random.Range(0, spawnInfo.Creatures.Length)], loc, Quaternion.identity);
//            int level = GetNumBasedOnDifficulty();
//            ModifyCreatureStats(level, SpawnedCreature.GetComponent<LivingBeing>(), spawnInfo);
//            spawnedCreatures.Add(SpawnedCreature);
//        }
//        if (spawnInfo.MoveTowardLocation && spawnInfo.TargetLocation != null)
//        {
//            foreach (GameObject creature in spawnedCreatures)
//            {
//                MoveTowardTarget(creature, spawnInfo.TargetLocation.position);
//            }
//        }
//    }
//}

