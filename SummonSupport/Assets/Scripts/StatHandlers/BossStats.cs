using System;
using System.Collections.Generic;
using SummonSupportEvents;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A boss: an enemy that waits in the arena behind a village's gate and fights the party in stages. What it is and does
/// in each stage is its Boss asset (<see cref="Definition"/>); all its numbers are in the balance settings (Bosses).
/// - It fights only hostiles inside its arena (and BossArenaMargin beyond its edge) and never leaves it. When no hostile
///   has been in the arena for BossResetSeconds, the fight is over: it heals fully and starts again at its first stage.
/// - As its hitpoints fall below each stage's threshold (BossStages), it enters that stage: its abilities, movement
///   (chasing or strafing round its target), dodging, healing in pools of its element and attack speed change, and the
///   stage may summon creatures of its element.
/// - Defeated, it drops BossLootDrops loot and opens the arena's gate onward.
/// - Until the gate into its arena (its village's GateOnward) is open, nothing can target it (see Targetable), so
///   minions and turrets don't fight it through the shut gate.
///
/// Its AI is the creature AI (AIStateHandler and its states, AIPoolHealState among them), run by the host (or single
/// player). Every machine learns where the fight stands through NetworkCreature, for the boss bar and announcements;
/// its abilities, telegraphs included, show on every machine through the cast sharing all abilities use.
/// </summary>
[RequireComponent(typeof(AIStateHandler), typeof(StatusEffectHandler))]
public class BossStats : EnemyStats
{
    /// <summary><see cref="FightStage"/> before the fight starts and after it resets.</summary>
    public const int NotFighting = -1;
    /// <summary><see cref="FightStage"/> once the boss is defeated.</summary>
    public const int Defeated = -2;

    private const float FightCheckInterval = 0.25f;
    private const float AnnouncementSeconds = 4f;

    [Tooltip("What this boss is and what it does in each stage of its fight.")]
    [SerializeField] private Boss_SO definition;

    private static readonly List<BossStats> all = new();
    /// <summary>Every boss on this machine.</summary>
    public static IReadOnlyList<BossStats> All => all;

    /// <summary>Every machine: where a boss's fight stands changed (it started, moved on a stage, reset or ended).</summary>
    public static event Action<BossStats> FightChanged;

    public Boss_SO Definition => definition;
    /// <summary>Every machine: the stage being fought (0 is the first), or NotFighting, or Defeated.</summary>
    public int FightStage { get; private set; } = NotFighting;
    public bool InFight => FightStage >= 0;
    public BossStage CurrentStage => InFight ? definition.Stages[FightStage] : null;

    /// <summary>Host or offline: the village whose arena it guards; null for a boss placed by hand.</summary>
    public Village Home { get; private set; }
    /// <summary>Host or offline: the centre of its arena, where it waits.</summary>
    public Vector3 ArenaCenter { get; private set; }
    /// <summary>Host or offline: the radius of its arena.</summary>
    public float ArenaRadius { get; private set; }

    private DoorHandler gate;
    /// <summary>
    /// The gate into its arena (its village's GateOnward); null for a boss placed by hand. The host has it from the
    /// village; online, the other machines from NetworkCreature, once the gate is spawned there too.
    /// </summary>
    public DoorHandler Gate => gate != null ? gate : gate = networkCreature != null ? networkCreature.BossGate : null;

    /// <summary>Not while it waits behind the shut gate into its arena: it can't be fought through the gate.</summary>
    public override bool Targetable => Gate == null || Gate.Open;

    private AIStateHandler stateHandler;
    private AIChaseState chaseState;
    private AIPoolHealState poolHealState;
    private NetworkCreature networkCreature;
    private SpawnLocationInfo summonPoint;
    private GameObject[] summonCreatures = new GameObject[0];
    private readonly object stageSpeed = new(); // the source of the current stage's speed change
    private int level;
    private bool configured;
    private float lastFoeTime;
    private Func<float> fightTick;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;
    private bool Shared => networkCreature != null && networkCreature.IsSpawned;

    protected override void Awake()
    {
        base.Awake();
        stateHandler = GetComponent<AIStateHandler>();
        chaseState = GetComponent<AIChaseState>();
        poolHealState = GetComponent<AIPoolHealState>();
        networkCreature = GetComponent<NetworkCreature>();
        fightTick = FightTick;
        if (definition == null) throw new MissingReferenceException($"The boss {name} has no Boss asset; set its Definition.");
        SetName(definition.BossName);
        ResourceChanged += OnHitpointsChanged;
        ArenaCenter = transform.position;
        ArenaRadius = Balance.BossDetectionRadius;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        all.Add(this);
        if (NetworkSession.IsAuthority) TickManager.Schedule(fightTick, FightCheckInterval);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        all.Remove(this);
        TickManager.Cancel(fightTick);
        FightChanged?.Invoke(this); // gone: the boss bar lets go of it
    }

    protected override void Start()
    {
        base.Start();
        // A boss placed by hand guards the ground around where it stands, with the first village's stats.
        if (NetworkSession.IsAuthority && !configured) Configure(null, transform.position, Balance.BossDetectionRadius, null);
    }

    #region Setting up (host or offline)
    /// <summary>
    /// Before it is spawned: puts the boss in its village's arena and gives it the balance settings' stats at the
    /// level of its village's boss. <paramref name="biomeCreatures"/> are what it summons if its Boss asset names none.
    /// </summary>
    public void Configure(Village home, Vector3 arenaCenter, float arenaRadius, GameObject[] biomeCreatures)
    {
        configured = true;
        Home = home;
        gate = home != null ? home.GateOnward : null;
        ArenaCenter = arenaCenter;
        ArenaRadius = arenaRadius;
        level = home != null ? Balance.BossLevel(home.Index) : 0;
        summonCreatures = definition.Summons.Count > 0 ? new List<GameObject>(definition.Summons).ToArray() : biomeCreatures ?? new GameObject[0];

        SetAttribute(AttributeType.MaxHitpoints, Balance.BossHitpoints(level, 1));
        SetAttribute(AttributeType.MaxPower, EnemySpawnHandler.ScaledMaxPower(Balance.BossPower, level));
        RestoreResources();
        ScaleXp(Balance.BossXpScale * Balance.XpScale(level));
        float regenerationScale = 1f + Balance.RegenerationScalePerLevel * level;
        SetBaseRegeneration(AttributeType.CurrentHitpoints, Balance.BossHealthRegeneration * regenerationScale);
        SetBaseRegeneration(AttributeType.CurrentPower, Balance.BossPowerRegeneration * regenerationScale);
        foreach (PhysicalType physical in Enum.GetValues(typeof(PhysicalType)))
            SetPhysicalResist(physical, Balance.BossPhysicalResistance + Balance.PhysicalResistancePerLevel * level);
        SetAffinity(definition.Element, Balance.BossElementAffinity + Balance.AffinityPerLevel * level);
        if (!ElementalAppearance.TryRefresh(this)) ColorChanger.ChangeElementalIndicatorByAffinity(this);

        movementScript.SetMovementAttribute(MovementAttributes.MovementSpeed, Balance.BossMoveSpeed);
        stateHandler.DetectionRadius = Balance.BossDetectionRadius;
        stateHandler.InterestRadius = Balance.BossDetectionRadius * 2;

        if (summonPoint == null)
        {
            summonPoint = new GameObject($"{definition.BossName} summons").AddComponent<SpawnLocationInfo>();
            summonPoint.transform.SetParent(transform, false);
        }
        EnterStage(0);
    }

    /// <summary>Whether a position is inside its arena, or at most <paramref name="margin"/> beyond its edge (heights aside).</summary>
    public bool InArena(Vector3 position, float margin = 0f)
    {
        Vector3 offset = position - ArenaCenter;
        offset.y = 0f;
        float reach = ArenaRadius + margin;
        return offset.sqrMagnitude <= reach * reach;
    }

    /// <summary>Whether it may fight a hostile: only one inside its arena (and BossArenaMargin beyond it).</summary>
    public bool MayFight(LivingBeing hostile) => InArena(hostile.transform.position, Balance.BossArenaMargin);
    #endregion

    #region The fight (host or offline)
    // Starts the fight when it has a foe, and ends it once none has been in the arena for BossResetSeconds.
    private float FightTick()
    {
        if (Dead) return -1f;
        if (HasFoe)
        {
            lastFoeTime = Time.time;
            if (!InFight) StartFight();
        }
        else if (InFight && Time.time - lastFoeTime >= Balance.BossResetSeconds) ResetFight();
        return FightCheckInterval;
    }

    private bool HasFoe
    {
        get
        {
            LivingBeing target = stateHandler.target;
            return target != null && !target.Dead && Relationships.Between(this, target) == Relation.Hostile && MayFight(target);
        }
    }

    // The party's size sets its hitpoints, counted as the fight starts.
    private void StartFight()
    {
        int players = NetworkSession.IsOnline ? NetworkManager.Singleton.ConnectedClientsIds.Count : 1;
        SetAttribute(AttributeType.MaxHitpoints, Balance.BossHitpoints(level, players));
        RestoreResources();
        Debug.Log($"[Boss] {Name} starts its fight against a party of {players}, with {MaxHP} hitpoints.");
        SetFightStage(0);
    }

    /// <summary>The party left the arena, or the village: it heals fully, its summons go, and it waits at its first stage.</summary>
    public void ResetFight()
    {
        if (Dead) return;
        if (summonPoint != null) summonPoint.RemoveCreatures();
        if (poolHealState != null) poolHealState.Forget();
        EnterStage(0);
        RestoreResources();
        if (InFight) Debug.Log($"[Boss] {Name}'s fight is over: no foe in its arena. It is whole again.");
        SetFightStage(NotFighting);
    }

    /// <summary>The party left the village: the fight ends and it is back at the arena's centre at once.</summary>
    public void ReturnToArena()
    {
        ResetFight();
        stateHandler.Teleport(ArenaCenter);
    }

    // Each stage starts once its hitpoints fall below the stage's threshold; a fight never goes back a stage.
    private void OnHitpointsChanged(LivingBeing being, AttributeType attribute)
    {
        if (!NetworkSession.IsAuthority || !InFight || Dead || attribute != AttributeType.CurrentHitpoints && attribute != AttributeType.MaxHitpoints) return;
        float share = GetPoolShare(AttributeType.CurrentHitpoints);
        int stage = FightStage;
        while (stage + 1 < definition.StageCount && share < Balance.BossStages[stage + 1].StartsBelowHealth) stage++;
        if (stage == FightStage) return;
        EnterStage(stage);
        SetFightStage(stage);
    }

    // What it does in a stage: its abilities, speed, attack interval, movement, dodging and pool healing; it may summon.
    private void EnterStage(int stage)
    {
        BossStage what = definition.Stages[stage];
        BalanceSettings_SO.BossStageBalance numbers = Balance.BossStages[Mathf.Min(stage, Balance.BossStages.Count - 1)];

        List<(int slot, Ability ability)> slotted = new();
        for (int i = 0; i < what.Abilities.Count; i++)
            if (what.Abilities[i] != null) slotted.Add((i, what.Abilities[i]));
        ((CreatureAbilityHandler)abilityHandler).ReplaceAbilities(new List<Ability>(what.Abilities), slotted);

        Modifiers.RemoveSource(stageSpeed);
        Modifiers.Add(StatKey.Movement(MovementAttributes.MovementSpeed), Balance.BossMoveSpeed * (numbers.MoveSpeedScale - 1f), stageSpeed);
        chaseState.SetStyle(what.Movement, what.Dodges, numbers.AttackInterval);
        if (poolHealState != null) poolHealState.HealsInPools = what.HealsInPools;

        // Summons come as a stage is reached in a fight, not when the fight starts or resets.
        if (InFight && stage > FightStage && what.Summons && numbers.Summons > 0) Summon(numbers.Summons);
    }

    // Creatures of its element come up around it and go for the player nearest to it (see EnemySpawnHandler).
    private void Summon(int count)
    {
        if (summonCreatures.Length == 0)
        {
            Debug.LogWarning($"[Boss] {Name} has nothing to summon: its Boss asset names no Summons and its element's biome no creatures.", this);
            return;
        }
        summonPoint.transform.position = transform.position;
        summonPoint.Configure(summonCreatures, definition.Element, 100, PhysicalType.None, 1, count, 0, Balance.BossSummonRadius, Balance.BossSummonStrength, transform);
        EventDeclarer.SpawnEnemies?.Invoke(summonPoint);
        Debug.Log($"[Boss] {Name} summons {count} {definition.Element} creatures.");
    }

    public override void Die()
    {
        if (Dead) return;
        base.Die();
        Modifiers.RemoveSource(stageSpeed);
        Debug.Log($"[Boss] {Name} is defeated.");
        SetFightStage(Defeated);
        if (Home != null) Home.BossDefeated();
    }

    private void SetFightStage(int stage)
    {
        if (Shared) networkCreature.ShareBossFightStage(stage);
        ApplyFightStage(stage);
    }
    #endregion

    #region Every machine
    /// <summary>Every machine: where the fight stands now (the host's, shared by NetworkCreature). Announces what changed.</summary>
    public void ApplyFightStage(int stage)
    {
        int previous = FightStage;
        if (stage == previous) return;
        FightStage = stage;
        if (stage == Defeated) Announce(definition.Defeat, $"{Name} is defeated!");
        else if (stage >= 0 && previous < 0) Announce(definition.Challenge, $"{Name} rises to fight!");
        else if (stage > previous) Announce(definition.Stages[stage].Announcement, $"{Name}: {definition.Stages[stage].StageName}");
        FightChanged?.Invoke(this);
        // Not for a player who joins after it was defeated.
        if (stage == Defeated && previous >= 0) FormulaOffers.Earn(FormulaSource.Boss);
    }

    private static void Announce(string text, string fallback)
    {
        if (FloatingInfoHandler.Instance == null || PlayerStats.Instance == null) return;
        FloatingInfoHandler.Instance.DisplayGoldenLetters(string.IsNullOrWhiteSpace(text) ? fallback : text, AnnouncementSeconds);
    }

    /// <summary>The hitpoint shares the stages after the first start below, for the boss bar's markers.</summary>
    public IEnumerable<float> StageThresholds()
    {
        for (int stage = 1; stage < definition.StageCount; stage++) yield return Balance.BossStages[stage].StartsBelowHealth;
    }
    #endregion

    private void OnValidate()
    {
        if (definition == null) Debug.LogWarning($"[Boss] {name} has no Boss asset; set its Definition.", this);
    }

    private void OnDestroy() => ResourceChanged -= OnHitpointsChanged;
}
