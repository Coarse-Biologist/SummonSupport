using System;
using System.Collections;
using System.Collections.Generic;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;

public class EnemySpawnHandler : MonoBehaviour
{
    [field: SerializeField] public bool Active { get; private set; } = false;
    [field: SerializeField] public bool Ramping { get; private set; } = false;
    [field: SerializeField] public int RoundsSpawned { get; private set; } = 0;



    [field: SerializeField] public GameObject SpawnCenter { get; private set; } = null;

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

    /// <summary>Host, for testing: stops every wave still to come.</summary>
    public void StopSpawning() => StopAllCoroutines();
    private IEnumerator SpawnWavesOfEnemies(SpawnLocationInfo spawnInfo = null)
    {
        if (!NetworkSession.IsAuthority) yield break;
        if (spawnInfo == null) spawnInfo = SpawnCenter.GetComponentInChildren<SpawnLocationInfo>();
        if (spawnInfo == null) throw new Exception("Spawn info doesnt exist for the function: (Spawn waves of enemies)!");
        if (spawnInfo.Creatures.Length > 0)
        {
            spawnInfo.BeginSpawning();
            for (int i = spawnInfo.TotalWaves; i > 0; i--)
            {
                List<LivingBeing> marching = new();
                List<LivingBeing> roaming = new();

                List<Vector3> spawnLocs = GetSpawnLocations(spawnInfo, spawnInfo.MinimumCreaturesPerWave + spawnInfo.ExtraPerWave);
                int roamers = spawnInfo.RoamersIn(spawnLocs.Count);
                if (i == spawnInfo.TotalWaves) // the vanguard comes last, so none of it is picked to roam
                    for (int v = 0; v < spawnInfo.Vanguard; v++) spawnLocs.Add(Spread(spawnInfo.VanguardSpot, spawnInfo.Radius));
                foreach (Vector3 loc in spawnLocs)
                {
                    GameObject SpawnedCreature = Instantiate(spawnInfo.Creatures[UnityEngine.Random.Range(0, spawnInfo.Creatures.Length)], loc, Quaternion.identity);

                    LivingBeing livingBeing = SpawnedCreature.GetComponent<LivingBeing>();

                    int level = Balance.CreatureLevelForRoll(CurrentDifficulty, UnityEngine.Random.Range(0, 100));

                    ModifyCreatureStats(level, livingBeing, spawnInfo);
                    // destroyWithScene: a reloaded level (e.g. Restart) starts without the previous level's creatures.
                    if (NetworkSession.IsOnline) SpawnedCreature.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
                    (roaming.Count < roamers ? roaming : marching).Add(livingBeing);
                }
                // The roamers stay on the point's route (a path), the rest march on its target (the village).
                foreach (LivingBeing lb in roaming)
                    if (lb.TryGetComponent(out AIPeacefulState peaceState)) peaceState.RoamAlong(spawnInfo.Route);
                if (spawnInfo.MoveTowardLocation && spawnInfo.TargetLocation != null)
                {
                    foreach (LivingBeing lb in marching)
                    {
                        MoveTowardTarget(lb, spawnInfo.TargetLocation.position);
                    }
                }
                spawnInfo.RecordWave(marching, roaming);
                // increment Rounds of enemies spawned.
                IncrementRoundsSpawned(true);
                yield return new WaitForSeconds(spawnInfo.SecondsPerWave);
            }
        }
        else Debug.Log($"The invoked spawn center {spawnInfo} contains no creatures.");
    }
    private void IncrementRoundsSpawned(bool increase)
    {
        RoundsSpawned += increase ? 1 : -1;
    }
    private int RampDesiredSpawns(int prerampSpawns)
    {
        prerampSpawns += (int)(RoundsSpawned * Balance.SpawnRampScalar);
        int increase = (int)(RoundsSpawned * Balance.SpawnRampScalar);
        Debug.Log($"Spawn being increased by {RoundsSpawned} x {Balance.SpawnRampScalar} = ({increase}). total is now {prerampSpawns}. balance scalar = ({Balance.SpawnRampScalar})");

        return prerampSpawns;
    }

    // Marches toward loc; once it sees hostiles it picks its own target (see AIPeacefulState.CheckTargetInRange),
    // and marches on after the fight.
    private void MoveTowardTarget(LivingBeing creature, Vector3 loc)
    {
        if (creature.TryGetComponent(out AIPeacefulState peaceState)) peaceState.MarchOn(loc);
    }

    // Each within the point's Radius of one of its spawn spots (see SpawnLocationInfo.SpawnSpot).
    private List<Vector3> GetSpawnLocations(SpawnLocationInfo spawnInfo, int desiredSpawns)
    {
        float radius = spawnInfo.Radius;
        if (Ramping) desiredSpawns = RampDesiredSpawns(desiredSpawns); // Increase creature spawn by rounds x rampscalar.
        desiredSpawns = Math.Max(desiredSpawns, 1); // Assure min of 1 spawn.

        desiredSpawns += GetNumBasedOnDifficulty();
        List<Vector3> spawnLocs = new();
        for (int i = 0; i < desiredSpawns; i++)
            spawnLocs.Add(Spread(spawnInfo.SpawnSpot(), radius));
        return spawnLocs;
    }

    private Vector3 Spread(Vector3 origin, float radius) => new(origin.x + GetRandomOffset(radius), origin.y, origin.z + GetRandomOffset(radius));

    private float GetRandomOffset(float radius)
    {
        return UnityEngine.Random.Range(-radius, radius);
    }

    //returns random int between 0 (inclusive) and CurrentDifficulty (between 0 and 4)
    private int GetNumBasedOnDifficulty()
    {
        int spawnNumBydifficulty = UnityEngine.Random.Range(0, (int)CurrentDifficulty + 1);
        Debug.Log($"Spawn being increased by {(int)CurrentDifficulty}({CurrentDifficulty})");
        return spawnNumBydifficulty;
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
            originalCreatureStats.ScaleXp(Balance.XpScale(level));
            // The base rates: the creature has just been created, so its Start (which used to reset the totals) hasn't run yet.
            originalCreatureStats.ChangeHealthRegeneration(spawnInfo.CreaturStrengthScalar * originalCreatureStats.HealthRegeneration * Balance.RegenerationScalePerLevel * level);
            originalCreatureStats.ChangePowerRegeneration(spawnInfo.CreaturStrengthScalar * originalCreatureStats.PowerRegeneration * Balance.RegenerationScalePerLevel * level);
        }
        foreach (PhysicalType type in Enum.GetValues(typeof(PhysicalType)))
            originalCreatureStats.ChangePhysicalResistance(type, PhysicalResistanceGain(type, physical, level, spawnInfo));
        if (element != Element.None) originalCreatureStats.ChangeAffinity(element, ElementAffinityGain(level, spawnInfo));
        ModifyCreatureAbilties(level, originalCreatureStats, element, physical);
        if (!ElementalAppearance.TryRefresh(originalCreatureStats))
            ColorChanger.ChangeElementalIndicatorByAffinity(originalCreatureStats);

    }
    // How a creature of a level is made stronger than its prefab (level 0); the balance report (BalanceReport) uses these too.
    public static float ScaledMaxHitpoints(float baseHitpoints, int level) => level > 0 ? baseHitpoints * Balance.HitpointsScalePerLevel * level : baseHitpoints;
    public static float ScaledMaxPower(float basePower, int level) => level > 0 ? basePower * Balance.PowerScalePerLevel * level : basePower;
    /// <summary>Affinity in its element that a creature of the level, spawned with an element, gains.</summary>
    public static int ElementAffinityGain(int level, SpawnLocationInfo spawnInfo) =>
        (int)(spawnInfo.CreaturStrengthScalar * (Balance.BaseElementAffinity + Balance.AffinityPerLevel * level));
    /// <summary>
    /// The most Core Power an extra ability of a spawned creature may cost to learn: what the bench offers a player of the
    /// party's average level, plus the creature's level - 1 (balance settings). No limit when the setting is off.
    /// </summary>
    public static int AbilityCoreBudget(int creatureLevel, int partyLevel)
    {
        if (!Balance.ScaleEnemyAbilitiesWithPartyLevel) return int.MaxValue;
        return Balance.BenchCorePerPlayerLevel * Mathf.Max(1, partyLevel + creatureLevel - 1);
    }

    /// <summary>Armor: the resistance to a physical type that a creature of the level gains, more to the type it is spawned with (<paramref name="own"/>).</summary>
    public static float PhysicalResistanceGain(PhysicalType type, PhysicalType own, int level, SpawnLocationInfo spawnInfo)
    {
        if (type == PhysicalType.None) return 0f;
        float perLevel = Balance.EnemyPhysicalResistancePerLevel + (type == own ? Balance.PhysicalResistancePerLevel : 0f);
        return spawnInfo.CreaturStrengthScalar * (Balance.EnemyPhysicalResistance + perLevel * level);
    }

    // ElementChance decides whether a creature has an element at all; it is then a random one or the spawn point's own.
    private Element SelectCreatureElement(SpawnLocationInfo spawnInfo)
    {
        if (spawnInfo.ElementChance <= UnityEngine.Random.Range(0, 100)) return Element.None;
        return spawnInfo.RandomElement ? GeneralFunctions.GetRandomElement() : spawnInfo.PreferedElement;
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
        List<Ability> abilities = element != Element.None ? GameCatalog.Current.EnemyAbilitiesFor(element, level) : null;
        // Without an element, or with no table entry for it, the enemy fights with the default attack.
        if (abilities == null || abilities.Count == 0) abilityHandler.AddNextAbilitySlot(GameCatalog.Current.EnemyDefaultAttack);
        else foreach (Ability ability in abilities) abilityHandler.AddNextAbilitySlot(ability);
    }


    #endregion
}
