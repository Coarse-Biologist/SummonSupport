using System;
using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.Animations;

public class StatusEffectHandler : MonoBehaviour
{
    private LivingBeing livingBeing;
    private AIStateHandler stateHandler;
    public Rigidbody rigidBody { private set; get; }
    private NetworkCombatant networkCombatant;
    public Dictionary<StatusEffectType, int> SufferedStatusEffects { get; private set; } = new();
    // Effects this handler applied and when each wears off. Only the side that decides status effects keeps these.
    private readonly List<(StatusEffects status, float endTime)> expiries = new();
    private Func<float> expiryTick;

    void Awake()
    {
        InitializeStatusEffectDict();
        networkCombatant = GetComponent<NetworkCombatant>();
        expiryTick = ExpiryTick;
    }
    void OnEnable()
    {
        if (expiries.Count > 0) TickManager.Schedule(expiryTick, 0f);
    }
    void OnDisable()
    {
        TickManager.Cancel(expiryTick);
    }
    void Start()
    {
        if (gameObject.TryGetComponent(out LivingBeing liv))
        {
            livingBeing = liv;
        }
        if (gameObject.TryGetComponent(out AIStateHandler ai))
        {
            stateHandler = ai;
        }
        if (gameObject.TryGetComponent(out Rigidbody rb))
        {
            rigidBody = rb;
        }
    }
    /// <summary>How fast chill lets the creature move and animate: 20% slower per stack, and frozen solid (0) above 4 stacks.</summary>
    public float MovementFactor
    {
        get
        {
            int chill = GetStatusEffectValue(StatusEffectType.Chilled);
            if (chill > 4) return 0f;
            return Mathf.Max(0f, 1f - .2f * chill);
        }
    }

    public void HandleStatusEffect(StatusEffects status, bool add)
    {
        //Debug.Log($"Adding {status.EffectType} = {true}");

        if (stateHandler == null) return;
        // One-off reactions when an effect lands.
        if (add)
        {
            switch (status.EffectType)
            {
                case StatusEffectType.Chilled:
                    {
                        if (GetStatusEffectValue(StatusEffectType.Chilled) > 4)
                            EventDeclarer.FrozenSolid?.Invoke(livingBeing);
                        break;
                    }
                case StatusEffectType.Overheated:
                    {
                        EventDeclarer.Overheating?.Invoke(livingBeing);
                        break;
                    }
                case StatusEffectType.KnockBack:
                    {
                        KnockInTheAir();
                        break;
                    }
                case StatusEffectType.Pulled:
                    {
                        if (GetStatusEffectValue(StatusEffectType.Pulled) > 0)
                        {
                            EventDeclarer.GraspingVines?.Invoke(livingBeing);
                        }
                        break;
                    }
                case StatusEffectType.Infected:
                    {
                        if (GetStatusEffectValue(StatusEffectType.Infected) > 4)
                        {
                            EventDeclarer.SpreadVirus?.Invoke(livingBeing);
                        }
                        break;
                    }
                case StatusEffectType.Slipping:
                    {
                        if (GetStatusEffectValue(StatusEffectType.Slipping) > 3)
                        {
                            EventDeclarer.Slipping?.Invoke(livingBeing);
                        }
                        break;
                    }
            }
        }
        RefreshLastingEffects();
    }

    /// <summary>
    /// What lasting effects do is worked out from the stacks the creature has now, never changed step by step, so
    /// effects that start and end in any order (or that a joining client only partly saw) always add up.
    /// </summary>
    private void RefreshLastingEffects()
    {
        if (stateHandler == null) return;
        stateHandler.RefreshMoveSpeed();
        if (stateHandler.anim != null && stateHandler.anim.anim != null) stateHandler.anim.anim.speed = MovementFactor;
        stateHandler.SetStateMachineSpeed(GetStatusEffectValue(StatusEffectType.Poisoned));
    }

    /// <param name="source">Where the effect came from (the caster), for effects with a direction such as knockback.</param>
    public void AlterStatusEffectList(StatusEffects status, bool Add, Vector3? source = null) // modifies the list of abilities by which one is affected
    {
        // Online, the host decides the status effects of networked beings and tells every client
        // (see NetworkCombatant.ShareStatusEffect), which applies them with ApplyReplicatedStatusEffect.
        if (networkCombatant != null && networkCombatant.IsSpawned)
        {
            if (!networkCombatant.IsServer) return;
            networkCombatant.ShareStatusEffect(status, Add, source);
        }

        effectSource = source;
        ChangeStatusEffect(status, Add);
        if (Add)
        {
            expiries.Add((status, Time.time + status.Duration));
            TickManager.Schedule(expiryTick, status.Duration);
        }
    }

    /// <summary>Applies a status effect change the host sent. The host also says when it ends.</summary>
    public void ApplyReplicatedStatusEffect(StatusEffects status, bool add, Vector3? source = null)
    {
        effectSource = source;
        ChangeStatusEffect(status, add);
    }

    private void ChangeStatusEffect(StatusEffects status, bool add)
    {
        if (add)
        {
            if (livingBeing is EnemyStats enemyStats)
            {
                enemyStats.AddStatusEffectSymbol(status, 1);
            }
            SufferedStatusEffects[status.EffectType] += 1;
            HandleStatusEffect(status, true);
        }
        else
        {
            // A client that joined while the effect was on never saw it start, so there is nothing to end.
            if (SufferedStatusEffects[status.EffectType] <= 0) return;
            SufferedStatusEffects[status.EffectType] -= 1;
            HandleStatusEffect(status, false);
        }
    }
    // Ends every effect whose time is up, then waits until the next one is due (or stops when none are left).
    private float ExpiryTick()
    {
        float now = Time.time;
        // Ending an effect can start others, which are added at the end of the list, so walking backwards is safe.
        for (int i = expiries.Count - 1; i >= 0; i--)
        {
            if (expiries[i].endTime > now) continue;
            StatusEffects status = expiries[i].status;
            expiries.RemoveAt(i);
            AlterStatusEffectList(status, false);
        }

        if (expiries.Count == 0) return -1f;
        float soonest = float.MaxValue;
        foreach ((StatusEffects _, float endTime) in expiries) soonest = Mathf.Min(soonest, endTime);
        return Mathf.Max(0f, soonest - now);
    }
    public bool HasStatusEffect(StatusEffectType status)
    {
        return GetStatusEffectValue(status) > 0;
    }

    public int GetStatusEffectValue(StatusEffectType status)
    {
        return SufferedStatusEffects.TryGetValue(status, out int statusValue) ? statusValue : 0;
    }

    void InitializeStatusEffectDict()
    {
        SufferedStatusEffects = new Dictionary<StatusEffectType, int>();

        foreach (StatusEffectType effect in Enum.GetValues(typeof(StatusEffectType)))
        {
            SufferedStatusEffects[effect] = 0;
        }
    }
    // Where the effect being applied came from (see AlterStatusEffectList).
    private Vector3? effectSource;

    // Pushes the being away from whatever knocked it back, along the ground. Without a known source, backwards.
    private void KnockInTheAir()
    {
        if (rigidBody == null) return;
        Vector3 away = effectSource.HasValue ? Vector3.ProjectOnPlane(transform.position - effectSource.Value, Vector3.up) : Vector3.zero;
        Vector3 direction = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
        rigidBody.AddForce(direction * GetStatusEffectValue(StatusEffectType.KnockBack) * 20, ForceMode.Impulse);
    }


}
