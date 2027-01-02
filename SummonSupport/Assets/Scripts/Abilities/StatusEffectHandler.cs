using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The status effects on a being: debuffs (from attack abilities), buffs (from support abilities) and brood spawns
/// (from either; see StatusEffectCategory). Each application is a stack that ends by itself after the effect's
/// duration (balance settings, Status effects). Brood spawn stacks hatch elemental hatchlings around the being, which
/// fight for the players' side either way (see AddBroodStack).
///
/// Online, the host decides which effects start and end on networked beings and tells every client
/// (NetworkCombatant.ShareStatusEffect), so every machine knows the stacks. What the stacks do is worked out from
/// them where it is needed: AI slowdowns and invisibility on every machine, cheaper abilities and longer dashes on the
/// owner's, and on the host (or offline): rock armor's blocked hits, searing (CombatStatHandler, Projectile) and the
/// eggs of broods, which the host lays, shows on every machine and hatches into networked hatchlings (HatchlingStats).
/// </summary>
public class StatusEffectHandler : MonoBehaviour
{
    private LivingBeing livingBeing;
    private AIStateHandler stateHandler;
    public Rigidbody rigidBody { private set; get; }
    private NetworkCombatant networkCombatant;
    public Dictionary<StatusEffectType, int> SufferedStatusEffects { get; private set; } = new();
    /// <summary>Every machine: a status effect started (true) or ended (false) on this being; SufferedStatusEffects
    /// already counts it. The boss bar shows a boss's effects with it.</summary>
    public event Action<StatusEffects, bool> StatusEffectChanged;
    // Effects this handler applied and when each wears off. Only the side that decides status effects keeps these.
    private readonly List<(StatusEffects status, float endTime)> expiries = new();
    private Func<float> expiryTick;
    // Visuals of effects that keep one visual while they are on (StatusEffects.VisualLastsWhileOn).
    private readonly Dictionary<StatusEffects, GameObject> lastingVisuals = new();
    private bool renderersHidden;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    void Awake()
    {
        InitializeStatusEffectDict();
        networkCombatant = GetComponent<NetworkCombatant>();
        livingBeing = GetComponent<LivingBeing>();
        expiryTick = ExpiryTick;
    }
    void OnEnable()
    {
        if (expiries.Count > 0) TickManager.Schedule(expiryTick, 0f);
    }
    void OnDisable()
    {
        TickManager.Cancel(expiryTick);
        knockRoutine = null; // disabling stops coroutines
    }
    void Start()
    {
        if (gameObject.TryGetComponent(out AIStateHandler ai))
        {
            stateHandler = ai;
        }
        if (gameObject.TryGetComponent(out Rigidbody rb))
        {
            rigidBody = rb;
        }
    }

    #region What the effects do
    /// <summary>Whether the being can cast: not while frozen solid (enough chill) or stunned.</summary>
    public bool CanAct => !Frozen && !HasStatusEffect(StatusEffectType.Stun);

    private bool Frozen => GetStatusEffectValue(StatusEffectType.Chilled) > Balance.ChillFreezeAboveStacks;

    /// <summary>Whether the being has enough stacks of the effect for it to do anything: one for most, several for charm and madness.</summary>
    public bool InEffect(StatusEffectType type) => GetStatusEffectValue(type) >= Balance.StacksToTakeHold(type);

    // Vines (plant) hold a creature where it is: it takes no steps, and nothing else moves it either.
    private bool Tangled => HasStatusEffect(StatusEffectType.Tangled);

    /// <summary>How fast the creature animates: slower per stack of chill, and not at all while it cannot act.</summary>
    public float AnimationFactor => CanAct
        ? Mathf.Max(0f, 1f - Balance.ChillSlowPerStack * GetStatusEffectValue(StatusEffectType.Chilled)) : 0f;

    /// <summary>How fast the creature moves: as it animates, except that tangled (plant) or flying back from a knock it takes no steps.</summary>
    public float MovementFactor => knockRoutine != null || Tangled ? 0f : AnimationFactor;

    /// <summary>What share of its damage the being deals: less while poisoned.</summary>
    public float DamageFactor
    {
        get
        {
            int poison = GetStatusEffectValue(StatusEffectType.Poisoned);
            return poison > 0 ? Balance.PoisonedDamageShare(poison) : 1f;
        }
    }

    /// <summary>Invisible (light buff): hostile creatures neither pick nor keep it as their target.</summary>
    public bool Invisible => HasStatusEffect(StatusEffectType.Invisible);

    /// <summary>
    /// Whether the local player can't see the being: it is invisible and isn't theirs. The local player still sees
    /// themselves and their own minions (with the effect's visual, if it has one).
    /// </summary>
    public bool HiddenFromLocalPlayer => Invisible && !OwnedByLocalPlayer;

    private bool OwnedByLocalPlayer => livingBeing != null
        && (livingBeing == PlayerStats.Instance || livingBeing is MinionStats && NetworkCreature.IsLocalPlayersMinion(livingBeing));

    /// <summary>What the being's abilities cost, as a share of their usual cost: lower while super-cooled (cold buff).</summary>
    public float AbilityCostFactor => HasStatusEffect(StatusEffectType.SuperCooled) ? 1f - Balance.SuperCooledCostReduction : 1f;

    /// <summary>How many times as long the being's dashes last: longer while slippery (water buff).</summary>
    public float DashDurationFactor => HasStatusEffect(StatusEffectType.Slippery) ? Balance.SlipperyDashDurationScale : 1f;

    /// <summary>Searing (heat buff): whether melee attackers that hit the being get burnt.</summary>
    public bool Searing => HasStatusEffect(StatusEffectType.Searing);

    /// <summary>
    /// Host or offline: whether a projectile from <paramref name="shooter"/> melts on the searing being, without effect.
    /// Only hostile projectiles melt, at the searing melt chance.
    /// </summary>
    public bool MeltsProjectile(LivingBeing shooter) =>
        Searing && shooter != null && livingBeing != null && Relationships.Between(livingBeing, shooter) == Relation.Hostile
        && UnityEngine.Random.value < Balance.SearingMeltChance;

    // Host or offline: hits the being's rock armor (earth buff) still blocks. Each stack adds RockArmorBlocksPerStack.
    private int rockArmorBlocks;

    /// <summary>
    /// Host or offline: if the being's rock armor has a block left, uses it up and returns true; the hit then does
    /// nothing to the being. The armor crumbles (the effect ends) when its last block is used.
    /// </summary>
    public bool TryBlockHit()
    {
        if (rockArmorBlocks <= 0 || !HasStatusEffect(StatusEffectType.RockArmor)) return false;
        rockArmorBlocks--;
        if (rockArmorBlocks == 0) EndStatusEffect(StatusEffectType.RockArmor);
        return true;
    }
    #endregion

    public void HandleStatusEffect(StatusEffects status, bool add)
    {
        // One-off reactions when an effect lands.
        if (add)
        {
            if (GetStatusEffectValue(status.EffectType) >= status.VisualMinStacks) ShowVisual(status);
            if (status.EffectType == StatusEffectType.KnockBack) KnockAway();
        }
        else if (!HasStatusEffect(status.EffectType) && lastingVisuals.Remove(status, out GameObject visual) && visual != null)
        {
            Destroy(visual);
        }
        if (status.EffectType == StatusEffectType.Infected) RefreshVirusDrain();
        RefreshLastingEffects();
    }

    // Each stack of the virus drains hitpoints every regeneration tick.
    private void RefreshVirusDrain()
    {
        if (livingBeing == null) return;
        livingBeing.Modifiers.RemoveSource(virusDrain);
        int stacks = GetStatusEffectValue(StatusEffectType.Infected);
        if (stacks > 0) livingBeing.Modifiers.Add(StatKey.Regeneration(AttributeType.CurrentHitpoints), -Balance.VirusDrainPerTick * stacks, virusDrain);
    }
    private readonly object virusDrain = new(); // the source of the drain's modifier

    /// <summary>Spawns the effect's visual on this creature (see StatusEffects.Visual).</summary>
    public void ShowVisual(StatusEffects status)
    {
        if (status.Visual == null) return;
        if (status.VisualLastsWhileOn && lastingVisuals.TryGetValue(status, out GameObject shown) && shown != null) return;
        Vector3 position = transform.position + status.VisualOffset;
        GameObject visual = Instantiate(status.Visual, position, Quaternion.identity);
        if (status.VisualFollowsCreature || status.VisualLastsWhileOn)
        {
            // Keeps its own size, however the creature is scaled.
            visual.transform.SetParent(transform, true);
            foreach (ParticleSystem particles in visual.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = particles.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }
        if (status.VisualLastsWhileOn) lastingVisuals[status] = visual;
        else if (status.VisualLifetime > 0f) Destroy(visual, status.VisualLifetime);
        Begin(visual, livingBeing);
    }

    /// <summary>Spawns the death effect of every effect the creature dies with enough stacks of (see StatusEffects.DeathEffect).</summary>
    public void SpawnDeathEffects()
    {
        foreach (StatusEffects status in GameCatalog.Current.StatusEffects)
        {
            if (status == null || status.DeathEffect == null || GetStatusEffectValue(status.EffectType) < status.DeathEffectMinStacks) continue;
            Begin(Instantiate(status.DeathEffect, transform.position, Quaternion.identity), livingBeing);
        }
    }

    private static void Begin(GameObject effect, LivingBeing creature)
    {
        foreach (I_StatusEffectVisual part in effect.GetComponentsInChildren<I_StatusEffectVisual>()) part.Begin(creature);
    }

    /// <summary>
    /// What lasting effects do is worked out from the stacks the creature has now, never changed step by step, so
    /// effects that start and end in any order (or that a joining client only partly saw) always add up.
    /// </summary>
    private void RefreshLastingEffects()
    {
        RefreshVisibility();
        // Freezing or a stun breaks off the beams it holds. Its owner tells the others, who may have seen a beam start after the stun.
        if (!CanAct && livingBeing != null && livingBeing.abilityHandler is AbilityHandler handler && handler != null)
        {
            handler.SwitchOffBeams();
            handler.StopAllToggledAbilities();
        }
        if (stateHandler == null) return;
        stateHandler.RefreshMoveSpeed();
        if (stateHandler.anim != null && stateHandler.anim.anim != null) stateHandler.anim.anim.speed = AnimationFactor;
        stateHandler.SetStateMachineSpeed(GetStatusEffectValue(StatusEffectType.Poisoned));
    }

    // An invisible being that isn't the local player's own isn't drawn on this machine (and CreatureHealthBar hides its bars).
    private void RefreshVisibility()
    {
        bool hide = HiddenFromLocalPlayer;
        if (hide == renderersHidden) return;
        renderersHidden = hide;
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = hide;
    }

    /// <param name="caster">Who put the effect on the being: where it came from, for effects with a direction such as
    /// knockback, and who a brood's hatchlings fight for.</param>
    /// <param name="duration">Seconds an added stack lasts; the effect's own if not given.</param>
    public void AlterStatusEffectList(StatusEffects status, bool Add, LivingBeing caster = null, float? duration = null)
    {
        Vector3? source = caster != null ? caster.transform.position : null;
        // Online, the host decides the status effects of networked beings and tells every client
        // (see NetworkCombatant.ShareStatusEffect), which applies them with ApplyReplicatedStatusEffect.
        if (networkCombatant != null && networkCombatant.IsSpawned)
        {
            if (!networkCombatant.IsServer) return;
            if (Add && TakesNoMore(status)) return;
            networkCombatant.ShareStatusEffect(status, Add, source);
        }
        else if (Add && TakesNoMore(status)) return;

        effectSource = source;
        ChangeStatusEffect(status, Add);
        if (Add)
        {
            expiries.Add((status, Time.time + (duration ?? status.Duration)));
            TickManager.Schedule(expiryTick, duration ?? status.Duration);
        }
        DecideStatusEffect(status, Add, caster, duration ?? status.Duration); // after the stack's expiry is known, so it may end the stack (broods)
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
            SufferedStatusEffects[status.EffectType] += 1;
            HandleStatusEffect(status, true);
            StatusEffectChanged?.Invoke(status, true);
        }
        else
        {
            // A client that joined while the effect was on never saw it start, so there is nothing to end.
            if (SufferedStatusEffects[status.EffectType] <= 0) return;
            SufferedStatusEffects[status.EffectType] -= 1;
            HandleStatusEffect(status, false);
            StatusEffectChanged?.Invoke(status, false);
        }
    }

    // Frozen solid it takes no more chill, and charmed or mad no more of that, so it always gets free again.
    private bool TakesNoMore(StatusEffects status) => status.EffectType == StatusEffectType.Chilled ? Frozen
        : NeedsSeveralStacks(status) && InEffect(status.EffectType);

    private static bool NeedsSeveralStacks(StatusEffects status) => Balance.StacksToTakeHold(status.EffectType) > 1;

    // Host or offline: what only the side that decides status effects keeps track of.
    private void DecideStatusEffect(StatusEffects status, bool add, LivingBeing caster, float duration)
    {
        // Frozen solid, it stands still for ChillFreezeSeconds, however slowly the stacks came, and is then free of the cold.
        if (add && status.EffectType == StatusEffectType.Chilled && Frozen) EndTogether(status.EffectType, Balance.ChillFreezeSeconds);
        // Each stack renews those before it, so slow abilities get there too, and once it takes hold it lasts its full duration.
        if (add && NeedsSeveralStacks(status)) EndTogether(status.EffectType, duration);
        if (status.EffectType == StatusEffectType.RockArmor)
        {
            if (add) rockArmorBlocks += Balance.RockArmorBlocksPerStack;
            else if (!HasStatusEffect(StatusEffectType.RockArmor)) rockArmorBlocks = 0;
        }
        if (add && status.Category == StatusEffectCategory.BroodSpawn) AddBroodStack(status, caster);
    }

    // Host or offline: makes every stack of the effect end at the same time, this many seconds from now.
    private void EndTogether(StatusEffectType type, float seconds)
    {
        for (int i = 0; i < expiries.Count; i++)
            if (expiries[i].status.EffectType == type) expiries[i] = (expiries[i].status, Time.time + seconds);
        TickManager.Schedule(expiryTick, seconds);
    }

    /// <summary>
    /// Host or offline: what casting does to an electrified being. The shock stuns it for a moment (the Stun effect) and
    /// jumps to the nearest of its side, so a group that is attacking keeps interrupting itself.
    /// </summary>
    public void ShockIfElectrified()
    {
        if (!HasStatusEffect(StatusEffectType.Electrified)) return;
        StatusEffects stun = GameCatalog.StatusEffectOfType(StatusEffectType.Stun);
        List<LivingBeing> near = new();
        foreach (Collider body in Physics.OverlapSphere(transform.position, Balance.ShockRadius, 1 << gameObject.layer))
            if (body.TryGetComponent(out LivingBeing being) && being != livingBeing && !being.Dead && being.SE_Handler != null
                && being.CharacterTag == livingBeing.CharacterTag && !near.Contains(being)) near.Add(being);
        near.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude.CompareTo((b.transform.position - transform.position).sqrMagnitude));
        AlterStatusEffectList(stun, true);
        for (int i = 0; i < near.Count && i < Balance.ShockJumps; i++) near[i].SE_Handler.AlterStatusEffectList(stun, true);
    }

    // Host or offline: ends every stack of the effect now, instead of when each is due.
    private void EndStatusEffect(StatusEffectType type) => EndStacks(type, int.MaxValue);

    // Host or offline: ends up to count stacks of the effect now, those due soonest first.
    private void EndStacks(StatusEffectType type, int count)
    {
        while (count-- > 0)
        {
            int soonest = -1;
            for (int i = 0; i < expiries.Count; i++)
                if (expiries[i].status.EffectType == type && (soonest < 0 || expiries[i].endTime < expiries[soonest].endTime)) soonest = i;
            if (soonest < 0) return;
            StatusEffects status = expiries[soonest].status;
            expiries.RemoveAt(soonest);
            AlterStatusEffectList(status, false);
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

    #region Brood spawns: stacks that hatch into minions
    // Host or offline, as a leader: the eggs incubating for it and its living hatchlings, which count against
    // MaxHatchlingsPerLeader.
    private int unhatchedEggs;
    private readonly List<HatchlingStats> hatchlings = new();

    // A brood spawn stack was added (and counted). Each stack may hatch on its own (BroodHatchChancePerStack); once
    // BroodStacksToHatch are on the being, they hatch together. Either way one egg is laid around the being and the
    // stacks that hatched end. Hatchlings are on the players' side: their leader is the being when it is on that side
    // (a support ability's brood), else whoever added the stack when they are (an attack's, whose hatchlings attack
    // the being and its friends).
    private void AddBroodStack(StatusEffects brood, LivingBeing caster)
    {
        if (livingBeing == null) return;
        int stacks = GetStatusEffectValue(brood.EffectType);
        bool allHatch = stacks >= Balance.BroodStacksToHatch;
        if (!allHatch && UnityEngine.Random.value >= Balance.BroodHatchChancePerStack) return;

        LivingBeing leader = Relationships.IsPlayerSide(livingBeing.CharacterTag) ? livingBeing
            : caster != null && Relationships.IsPlayerSide(caster.CharacterTag) ? caster : null;
        if (leader == null || leader.Dead || leader.SE_Handler == null || !leader.SE_Handler.HasRoomForHatchling()) return;
        if (brood.Hatchling == null)
        {
            Debug.LogWarning($"{brood.name} has no hatchling prefab, so its eggs would hatch nothing.", brood);
            return;
        }
        LayEgg(brood, leader);
        EndStacks(brood.EffectType, allHatch ? stacks : 1);
    }

    private void LayEgg(StatusEffects brood, LivingBeing leader)
    {
        Vector3 spot = EggSpot();
        ShowEgg(brood, spot);
        if (networkCombatant != null) networkCombatant.ShareEgg(brood, spot);
        leader.SE_Handler.Incubate(brood, spot);
    }

    // Somewhere on the ground around the being, within BroodEggRadius.
    private Vector3 EggSpot()
    {
        float radius = Balance.BroodEggRadius;
        Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
        Vector3 spot = transform.position + new Vector3(offset.x, 0f, offset.y);
        return NavMesh.SamplePosition(spot, out NavMeshHit hit, radius + 1f, NavMesh.AllAreas) ? hit.position : spot;
    }

    /// <summary>Every machine: shows an egg of the brood where it was laid, until it hatches.</summary>
    public void ShowEgg(StatusEffects brood, Vector3 position)
    {
        if (brood.Egg == null) return;
        GameObject egg = Instantiate(brood.Egg, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        if (egg.TryGetComponent(out HatchlingEgg eggLook)) eggLook.Begin(brood.Element, Balance.BroodHatchSeconds);
        Destroy(egg, Balance.BroodHatchSeconds);
    }

    // Host or offline, as a leader: whether another egg may be laid for it.
    private bool HasRoomForHatchling()
    {
        hatchlings.RemoveAll(hatchling => hatchling == null || hatchling.Dead);
        return hatchlings.Count + unhatchedEggs < Balance.MaxHatchlingsPerLeader;
    }

    // Host or offline, as a leader: the egg incubates here rather than on the being it was laid around, so it still
    // hatches when that being (an enemy with a brood debuff) dies and is gone.
    private void Incubate(StatusEffects brood, Vector3 spot)
    {
        unhatchedEggs++;
        StartCoroutine(Hatch(brood, spot));
    }

    // The egg hatches if its leader is still alive by then.
    private IEnumerator Hatch(StatusEffects brood, Vector3 spot)
    {
        yield return new WaitForSeconds(Balance.BroodHatchSeconds);
        unhatchedEggs--;
        if (livingBeing == null || livingBeing.Dead) yield break;
        HatchlingStats hatchling = HatchlingStats.Hatch(brood.Hatchling, spot, livingBeing, brood.Element);
        if (hatchling != null) hatchlings.Add(hatchling);
    }
    #endregion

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

    // Host or offline: throws the creature away from whatever knocked it back, along the ground, further per stack
    // (a boss always the same short way, so it can't be kept off).
    // Without a known source, backwards. Its agent carries it (creatures' bodies are kinematic, so forces don't move
    // them), which keeps it on the NavMesh and stops it at walls.
    private void KnockAway()
    {
        if (stateHandler == null || Tangled || !NetworkSession.IsAuthority || !isActiveAndEnabled) return;
        Vector3 away = effectSource.HasValue ? Vector3.ProjectOnPlane(transform.position - effectSource.Value, Vector3.up) : Vector3.zero;
        Vector3 direction = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
        float distance = livingBeing is BossStats ? Balance.BossKnockBackMeters
            : GetStatusEffectValue(StatusEffectType.KnockBack) * Balance.KnockBackMetersPerStack;
        if (knockRoutine != null) StopCoroutine(knockRoutine);
        knockRoutine = StartCoroutine(Knock(direction * distance));
    }
    private Coroutine knockRoutine;

    /// <summary>
    /// Host or offline: draws the creature a step along the ground towards the centre of a Void, on top of the steps it
    /// takes itself, until it is as near as closest. Like a knock, its agent carries it.
    /// </summary>
    public void PullTo(Vector3 centre, float step, float closest)
    {
        if (stateHandler == null || Tangled || knockRoutine != null) return;
        NavMeshAgent agent = stateHandler.navAgent;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
        Vector3 inwards = Vector3.ProjectOnPlane(centre - transform.position, Vector3.up);
        float left = inwards.magnitude - closest;
        if (left > 0f) agent.Move(inwards.normalized * Mathf.Min(step, left));
    }

    // Fast at first, then slowing down. The creature takes no steps of its own meanwhile (see MovementFactor).
    private IEnumerator Knock(Vector3 throwBy)
    {
        NavMeshAgent agent = stateHandler.navAgent;
        float covered = 0f;
        for (float time = 0f; covered < 1f;)
        {
            yield return null;
            time += Time.deltaTime;
            float left = 1f - Mathf.Clamp01(time / Balance.KnockBackSeconds);
            float reached = 1f - left * left;
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(throwBy * (reached - covered));
            covered = reached;
        }
        knockRoutine = null;
        stateHandler.RefreshMoveSpeed();
    }
}
