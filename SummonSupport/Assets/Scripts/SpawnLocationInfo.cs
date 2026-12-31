using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// A spawn point: which creatures come, how many and in how many waves, with what element, and where they go: they
/// march on a target, or roam along a route (a path's centre line, see AIPeacefulState.RoamAlong), in the share
/// <see cref="RoamShare"/> of each wave. Set in the Inspector, or from code by the world generator
/// (<see cref="Configure"/>, <see cref="SetRoute"/>). The host's EnemySpawnHandler spawns from it and records what it
/// spawned, so the point knows when it has been cleared.
/// </summary>
public class SpawnLocationInfo : MonoBehaviour
{
    [field: SerializeField] public int MinimumCreaturesPerWave { get; private set; } = 3; //This will be added to a number depending on game difficulty
    [field: SerializeField] public int Waves { get; private set; } = 3;
    [field: SerializeField] public int SecondsPerWave { get; private set; } = 20;
    [field: SerializeField] public float Radius { get; private set; } = 3;
    [field: SerializeField] public bool MoveTowardLocation { get; private set; } = false;
    [field: SerializeField] public int ElementChance { get; private set; } = 10; // out of 100, chance to spawn with an element.
    [field: SerializeField] public float CreaturStrengthScalar { get; private set; } = 1f; //multiplied with their resistences, affinities, and regen

    [field: SerializeField] public Element PreferedElement { get; private set; } = Element.None;
    [field: SerializeField] public bool RandomElement { get; private set; } = false;

    [field: SerializeField] public PhysicalType PreferedPhysical { get; private set; } = PhysicalType.None;

    [field: SerializeField] public GameObject[] Creatures { get; private set; } = new GameObject[3];
    [field: SerializeField] public Transform TargetLocation { get; private set; } = null;
    [field: SerializeField] public SpawnTrigger Trigger { get; private set; } = null;

    /// <summary>Where creatures roam, at peace: a path's centre line. Empty: nobody roams.</summary>
    public Vector3[] Route { get; private set; } = new Vector3[0];
    /// <summary>The share of each wave that roams along the <see cref="Route"/> instead of marching on the target.</summary>
    public float RoamShare { get; private set; }
    // Where creatures come up, each at one of them picked at random; none: at the point itself.
    private Vector3[] spots = new Vector3[0];

    /// <summary>Creatures each wave has besides MinimumCreaturesPerWave (negative: fewer; never under one); a storm's grow from one to the next.</summary>
    public int ExtraPerWave { get; set; }
    /// <summary>Waves that come besides Waves (the party's Formulas).</summary>
    public int ExtraWaves { get; set; }
    public int TotalWaves => Waves + ExtraWaves;
    /// <summary>Creatures that come with the first wave but start at <see cref="VanguardSpot"/>, nearer the target; all of them march.</summary>
    public int Vanguard { get; set; }
    public Vector3 VanguardSpot { get; private set; }

    // Host only: what it has spawned that is still about, and which of them roam (a clearing doesn't wait for those).
    private readonly List<LivingBeing> spawned = new();
    private readonly List<LivingBeing> roaming = new();
    private int wavesSpawned;

    /// <summary>Host: every wave has come and every creature from them that marched is defeated (or gone).</summary>
    public bool Cleared => wavesSpawned >= TotalWaves && !spawned.Exists(creature => creature != null && !roaming.Contains(creature));

    void OnEnable() => EventDeclarer.EnemyDefeated.AddListener(OnEnemyDefeated);
    void OnDisable() => EventDeclarer.EnemyDefeated.RemoveListener(OnEnemyDefeated);

    /// <summary>Sets up a spawn point made from code: a storm marching from it on <paramref name="target"/>.</summary>
    public void Configure(GameObject[] creatures, Element element, int elementChance, PhysicalType physical,
        int waves, int creaturesPerWave, int secondsPerWave, float radius, float strength, Transform target)
    {
        Creatures = creatures;
        PreferedElement = element;
        RandomElement = false;
        ElementChance = elementChance;
        PreferedPhysical = physical;
        Waves = waves;
        MinimumCreaturesPerWave = creaturesPerWave;
        SecondsPerWave = secondsPerWave;
        Radius = radius;
        CreaturStrengthScalar = strength;
        TargetLocation = target;
        MoveTowardLocation = target != null;
    }

    /// <summary>
    /// Sets the route <paramref name="roamShare"/> of each wave roams along, and where creatures come up (none: at the
    /// point itself, within Radius of it).
    /// </summary>
    public void SetRoute(Vector3[] route, float roamShare, Vector3[] spawnSpots = null)
    {
        Route = route ?? new Vector3[0];
        RoamShare = Mathf.Clamp01(roamShare);
        spots = spawnSpots ?? new Vector3[0];
    }

    /// <summary>Sets where the <see cref="Vanguard"/> starts.</summary>
    public void SetVanguardSpot(Vector3 spot) => VanguardSpot = spot;

    /// <summary>Where the next creature comes up, before its spread within Radius.</summary>
    public Vector3 SpawnSpot() => spots.Length > 0 ? spots[Random.Range(0, spots.Length)] : transform.position;

    /// <summary>
    /// How many of a wave of <paramref name="count"/> roam: RoamShare of them, the fraction rounded up or down at
    /// random so the share holds over many waves. None without a route.
    /// </summary>
    public int RoamersIn(int count)
    {
        if (Route.Length == 0) return 0;
        float share = count * RoamShare;
        int roamers = Mathf.FloorToInt(share);
        if (Random.value < share - roamers) roamers++;
        return Mathf.Min(roamers, count);
    }

    /// <summary>Host: a new round of spawning from this point starts. What earlier rounds left about stays its own.</summary>
    public void BeginSpawning()
    {
        spawned.RemoveAll(creature => creature == null);
        roaming.RemoveAll(creature => creature == null);
        wavesSpawned = 0;
    }

    /// <summary>Host: a wave from this point has been spawned: those that march, and those that roam its route.</summary>
    public void RecordWave(List<LivingBeing> marching, List<LivingBeing> roamers)
    {
        spawned.AddRange(marching);
        spawned.AddRange(roamers);
        roaming.AddRange(roamers);
        wavesSpawned++;
    }

    /// <summary>
    /// Host: removes what this point spawned, as if every wave had come and been defeated: for testing, a boss's fight
    /// resetting, or the party leaving the village whose path the creatures roam.
    /// </summary>
    public void RemoveCreatures()
    {
        foreach (LivingBeing creature in spawned)
        {
            if (creature == null) continue;
            if (creature.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned) networkObject.Despawn();
            else Destroy(creature.gameObject);
        }
        spawned.Clear();
        roaming.Clear();
        wavesSpawned = TotalWaves;
    }

    private void OnEnemyDefeated(EnemyStats enemy)
    {
        spawned.Remove(enemy);
        roaming.Remove(enemy);
    }
}
