using UnityEngine;

/// <summary>
/// A hurt creature going to heal in a pool of an element it thrives on (TerrainPool heals such beings). The chase
/// state sends it here once its hitpoints fall below BossPoolHealBelow, if it heals in pools (a boss, in the stages its
/// Boss asset says so) and such a pool is near (a boss's must be in its arena). It walks into the pool and stands there
/// until it is back up to BossPoolHealUntil, or BossPoolHealGiveUp seconds have passed; then it fights on, and does not
/// come back for BossPoolHealCooldown seconds. Its attack loop keeps running meanwhile, so it hits whatever comes in reach.
/// </summary>
public class AIPoolHealState : AIState
{
    private AIStateHandler stateHandler;
    private AIChaseState chaseState;
    private LivingBeing livingBeing;
    private BossStats boss; // null unless this creature is a boss, which only heals in its arena
    private TerrainPool pool;
    private float giveUpTime;
    private float nextHealTime;

    /// <summary>Whether it goes to heal in pools at all (a boss sets it for each stage).</summary>
    public bool HealsInPools { get; set; }

    /// <summary>The pool it is heading for or healing in, or null.</summary>
    public TerrainPool Pool => pool;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    void Start()
    {
        if (!NetworkSession.IsAuthority)
        {
            enabled = false;
            return;
        }
        stateHandler = GetComponent<AIStateHandler>();
        chaseState = GetComponent<AIChaseState>();
        livingBeing = GetComponent<LivingBeing>();
        boss = GetComponent<BossStats>();
    }

    /// <summary>The chase state asks: whether it should go and heal now. If so, it has picked its pool.</summary>
    public bool WantsToHeal()
    {
        if (!HealsInPools || !enabled || stateHandler == null || Time.time < nextHealTime) return false;
        if (livingBeing.GetPoolShare(AttributeType.CurrentHitpoints) >= Balance.BossPoolHealBelow) return false;
        pool = NearestHealingPool();
        if (pool == null) return false;
        giveUpTime = Time.time + Balance.BossPoolHealGiveUp;
        Debug.Log($"[AI] {livingBeing.Name} goes to heal in a {pool.Element} pool at {livingBeing.GetPoolShare(AttributeType.CurrentHitpoints):P0} hitpoints.");
        return true;
    }

    /// <summary>Forgets the pool and the cooldown, e.g. when a boss's fight resets.</summary>
    public void Forget()
    {
        pool = null;
        nextHealTime = 0f;
    }

    public override AIState RunCurrentState()
    {
        if (pool == null || !pool.isActiveAndEnabled) return Done("its pool is gone");
        if (livingBeing.GetPoolShare(AttributeType.CurrentHitpoints) >= Balance.BossPoolHealUntil) return Done("healed");
        if (Time.time >= giveUpTime) return Done("it gives up healing");
        if (stateHandler.StuckInAbilityAnimation || !stateHandler.navAgent.enabled) return this;

        Vector3 offset = pool.Center - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude > pool.Radius * pool.Radius * 0.16f) // into the middle of the pool
        {
            stateHandler.navAgent.SetDestination(pool.Center);
            stateHandler.anim.ChangeAnimation("Run", .2f);
        }
        else
        {
            stateHandler.navAgent.ResetPath();
            stateHandler.anim.ChangeAnimation("Idle", .2f);
        }
        return this;
    }

    private AIState Done(string why)
    {
        Debug.Log($"[AI] {livingBeing.Name} stops healing ({why}) at {livingBeing.GetPoolShare(AttributeType.CurrentHitpoints):P0} hitpoints.");
        pool = null;
        nextHealTime = Time.time + Balance.BossPoolHealCooldown;
        return chaseState;
    }

    // The nearest pool of an element it thrives on that it may go to: in a boss's arena, or within sight of others.
    private TerrainPool NearestHealingPool()
    {
        TerrainPool nearest = null;
        float nearestDistance = float.MaxValue;
        float sight = stateHandler.DetectionRadius;
        foreach (TerrainPool candidate in TerrainPool.All)
        {
            if (!livingBeing.ThrivesOn(candidate.Element)) continue;
            if (boss != null ? !boss.InArena(candidate.Center) : (candidate.Center - transform.position).sqrMagnitude > sight * sight) continue;
            float distance = (candidate.Center - transform.position).sqrMagnitude;
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = candidate;
        }
        return nearest;
    }
}
