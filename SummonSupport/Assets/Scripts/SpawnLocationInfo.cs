using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// A spawn point: which creatures come, how many and in how many waves, with what element, and where they march.
/// Set in the Inspector, or from code by the world generator (<see cref="Configure"/>). The host's
/// EnemySpawnHandler spawns from it and records what it spawned, so the point knows when it has been cleared.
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

    // Host only: what the current spawning has produced so far.
    private readonly List<LivingBeing> spawned = new();
    private int wavesSpawned;

    /// <summary>Host: every wave has come and every creature from them is defeated (or gone).</summary>
    public bool Cleared => wavesSpawned >= Waves && !spawned.Exists(creature => creature != null);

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

    /// <summary>Host: a new round of spawning from this point starts.</summary>
    public void BeginSpawning()
    {
        spawned.Clear();
        wavesSpawned = 0;
    }

    /// <summary>Host: a wave from this point has been spawned.</summary>
    public void RecordWave(List<LivingBeing> creatures)
    {
        spawned.AddRange(creatures);
        wavesSpawned++;
    }

    /// <summary>Host, for testing: removes what this point spawned, as if every wave had come and been defeated.</summary>
    public void RemoveCreatures()
    {
        foreach (LivingBeing creature in spawned)
        {
            if (creature == null) continue;
            if (creature.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned) networkObject.Despawn();
            else Destroy(creature.gameObject);
        }
        spawned.Clear();
        wavesSpawned = Waves;
    }

    private void OnEnemyDefeated(EnemyStats enemy) => spawned.Remove(enemy);
}
