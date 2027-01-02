using System.Collections;
using UnityEngine;
using System.Collections.Generic;
using SummonSupportEvents;
using System.Linq;
using SS_Structs;

public class AbilityHandler : MonoBehaviour
{
    [field: SerializeField] public GameObject abilitySpawn { private set; get; }
    protected LivingBeing statsHandler;
    [field: SerializeField] public List<Ability> Abilities { private set; get; } = new();
    [field: SerializeField] public List<SlottedAbilities> SlottedAbilities { protected set; get; } = new();

    public Dictionary<Ability, bool> abilitiesOnCooldown = new();
    protected Dictionary<BeamAbility, GameObject> toggledAbilitiesDict = new();
    /// <summary>True while a charge runs (see ChargeAbilityMono); a being charges once at a time.</summary>
    public bool Charging { get; set; }
    private bool castWithLeftHand = false;
    public AbilityModHandler modHandler { protected set; get; }
    public AnimationControllerScript anim { private set; get; }
    protected LivingBeingAudioHandler audioHandler;
    private NetworkCombatant networkCombatant;

    // While a cast runs: where it is aimed (see GetAim).
    private bool casting;
    private Aim castAim;
    private LivingBeing castSource;
    private LivingBeing link;
    private Coroutine linkRoutine;
    // The targets this machine's cast picked, to share; and the targets a replayed cast was sent.
    private readonly List<LivingBeing> chosenTargets = new();
    private readonly List<LivingBeing> replayTargets = new();

    /// <summary>The minion or guard this being's abilities start from for now (see LinkTo), or null.</summary>
    public LivingBeing Link => link != null && !link.Dead ? link : null;

    /// <summary>Who the ability being cast starts from: the caster itself, or the one it is linked to.</summary>
    public LivingBeing CastSource => casting && castSource != null ? castSource : statsHandler;

    /// <summary>True while this machine replays a cast that was decided on another one.</summary>
    public bool Replaying { get; private set; }
    /// <summary>When this being's latest warning on the ground (TelegraphIndicator) appeared on this machine.</summary>
    public float WarnedAt { get; set; } = float.NegativeInfinity;
    /// <summary>On the host while replaying a parry: how many seconds later (or below 0, sooner) than usual it came in (see AbilityCastData.SecondsLate).</summary>
    public float ReplayLateness { get; private set; }

    /// <summary>Where this being's abilities leave its body.</summary>
    public Transform SpawnPoint => abilitySpawn != null ? abilitySpawn.transform : transform;

    /// <summary>True on the machine that decides when this being casts: always offline, and the owner online.</summary>
    protected bool HasCastAuthority => networkCombatant == null || networkCombatant.HasCastAuthority;

    /// <summary>
    /// Raised when this being used an ability: its own cast and, on other machines, the replay of it.
    /// Belongs to this being, so listeners (e.g. its potion belt) only hear their own being's casts.
    /// </summary>
    public event System.Action<Ability> CastPerformed;
    /// <summary>Raised when this being's beams were all switched off at once (another cast, or no power left).</summary>
    public event System.Action ToggledAbilitiesStopped;


    protected virtual void Awake()
    {
        anim = GetComponent<AnimationControllerScript>();

        if (abilitySpawn == null)
            abilitySpawn = gameObject;

        statsHandler = gameObject.GetComponent<LivingBeing>();
        networkCombatant = GetComponent<NetworkCombatant>();
        audioHandler = GetComponent<LivingBeingAudioHandler>();


        foreach (Ability ability in Abilities)
        {
            AddAbilityCooldownSlot(ability);
        }
    }
    protected void Start()
    {
        modHandler = AbilityModHandler.Instance;
        audioHandler = GetComponent<LivingBeingAudioHandler>();
        statsHandler = GetComponent<LivingBeing>();

        if (audioHandler == null) throw new System.Exception($"Audio handler is null. it was not found on the object.");


    }

    public void LearnAbility(Ability ability) => TryLearnAbility(ability);

    /// <summary>Adds the ability to the known abilities. Returns false if it is null or already known.</summary>
    public bool TryLearnAbility(Ability ability)
    {
        if (ability == null || Abilities.Contains(ability)) return false;
        Abilities.Add(ability);
        abilitiesOnCooldown.TryAdd(ability, false); // slotting an ability can have added its cooldown entry already
        return true;
    }

    /// <summary>
    /// Entry point for a being that decides to use an ability. Runs the cast here, shares it so every other
    /// machine replays it, and pays the cost and cooldown.
    /// </summary>
    protected bool CastAbility(Ability ability, Vector3 targetPosition, Quaternion rotation)
    {
        if (PauseGameHandler.TimeStopped) return false;
        if (!HasCastAuthority) return false; // this copy only replays casts sent by its owner
        if (statsHandler.SE_Handler != null && !statsHandler.SE_Handler.CanAct) return false; // frozen or stunned

        LivingBeing source = ability.FiresFromLink ? Link : null;
        // From the linked one the ability aims itself; with no one to aim at, it goes where its caster looks.
        if (source != null)
        {
            Vector3 from = source.abilityHandler.SpawnPoint.position;
            LivingBeing nearest = Targeting.NearestIntended(statsHandler, ability, source, from);
            targetPosition = nearest != null ? nearest.transform.position : from + rotation * Vector3.forward * 10f;
        }

        Vector3 castFrom = transform.position;
        float priceShare = FormulaHooks.CastPriceShare(statsHandler, ability);
        bool usedAbility = PerformCast(ability, targetPosition, rotation, source, null, chosenTargets, out bool targetsChosen);
        float cost = usedAbility ? GetModifiedCost(ability) * priceShare : 0f;

        if (networkCombatant != null)
        {
            // Turning a beam off reports false but still changes what everyone should see,
            // so beams always share their new state.
            if (ability is BeamAbility beam)
                networkCombatant.ShareCast(ability, castFrom, targetPosition, rotation, AbilityCastKind.Cast, toggledAbilitiesDict.ContainsKey(beam), cost, priceShare, source: source);
            else if (usedAbility)
                networkCombatant.ShareCast(ability, castFrom, targetPosition, rotation, AbilityCastKind.Cast, false, cost, priceShare, targetsChosen ? chosenTargets : null, source);
        }

        if (!usedAbility)
            return false;

        StartCoroutine(SetOnCooldown(ability));
        statsHandler?.ChangeAttribute(AttributeType.CurrentPower, -cost);
        FormulaHooks.Cast(statsHandler, ability);

        return true;
    }

    /// <summary>
    /// Fires an ability on behalf of something other than a normal cast (for example the movement dash).
    /// No cost, cooldown, animation or sound, and toggled abilities keep running. Everyone sees it.
    /// </summary>
    public bool TriggerAbility(Ability ability)
    {
        if (ability == null || !HasCastAuthority) return false;

        Vector3 castFrom = transform.position;
        bool usedAbility = ability.Activate(new CastContext(statsHandler));
        if (usedAbility && networkCombatant != null)
            networkCombatant.ShareCast(ability, castFrom, transform.position, transform.rotation, AbilityCastKind.Trigger);
        return usedAbility;
    }

    /// <summary>
    /// Replays a cast that the owner of this being made on another machine. Spawns the same ability objects,
    /// animation and sound, but pays no cost and starts no cooldown (the host charges client casts itself,
    /// see NetworkCombatant). Returns whether the ability was used.
    /// </summary>
    public bool ReplayCast(Ability ability, AbilityCastData cast)
    {
        Replaying = true;
        ReplayLateness = cast.SecondsLate(NetworkCombatant.OwnerDelay(statsHandler));
        try
        {
            return RunReplay(ability, cast);
        }
        finally
        {
            Replaying = false;
            ReplayLateness = 0f;
        }
    }

    private bool RunReplay(Ability ability, AbilityCastData cast)
    {
        if (cast.kind == AbilityCastKind.Trigger)
            return ability.Activate(new CastContext(statsHandler));

        // Beams carry their state instead of a toggle, so a copy that missed a cast cannot end up inverted.
        if (ability is BeamAbility beam && toggledAbilitiesDict.ContainsKey(beam) == cast.toggledOn) return false;

        // Abilities that pick particular targets use the ones the owner picked.
        List<LivingBeing> pinned = null;
        if (cast.hasTargets)
        {
            cast.GetTargets(replayTargets);
            pinned = replayTargets;
        }
        return PerformCast(ability, cast.targetPosition, cast.aimRotation, cast.GetSource(), pinned, null, out _);
    }

    /// <summary>
    /// For a while, what this being casts starts from an ally instead and finds its own targets (Ability.FiresFromLink says
    /// which abilities do). It ends early if the ally falls. Runs on every machine; the owner's decides, and tells the
    /// others with each cast where it started.
    /// </summary>
    public void LinkTo(LivingBeing ally, float seconds)
    {
        if (linkRoutine != null) StopCoroutine(linkRoutine);
        link = ally;
        linkRoutine = StartCoroutine(HoldLink(ally, Time.time + seconds));
    }

    private IEnumerator HoldLink(LivingBeing ally, float endsAt)
    {
        while (Time.time < endsAt && ally != null && !ally.Dead) yield return null;
        link = null;
        linkRoutine = null;
        SwitchOffBeams(); // any that are on start from the ally
    }

    /// <summary>
    /// Where an ability is aimed: during a cast, the cast's aim (the same on every machine, see AbilityCastData);
    /// otherwise (e.g. an ability set off by another one later) from the ability spawn point in the facing direction.
    /// </summary>
    public Aim GetAim()
    {
        if (casting) return castAim;
        Transform spawn = SpawnPoint;
        return new Aim(spawn.position, transform.forward, spawn.position + transform.forward * 10f);
    }

    /// <summary>True while a beam is switched on.</summary>
    public bool IsToggledOn(BeamAbility beam) => toggledAbilitiesDict.ContainsKey(beam);

    /// <summary>Host only: charges the power for a cast a client made, as the client did when it cast.</summary>
    /// <param name="priceShare">The share of the cost the client paid (see AbilityCastData).</param>
    public void PayReplayedCastCost(Ability ability, float priceShare)
    {
        statsHandler?.ChangeAttribute(AttributeType.CurrentPower, -GetModifiedCost(ability) * priceShare);
    }

    /// <summary>The part of a cast that every machine runs: ability objects, animation and sound.</summary>
    /// <param name="from">The ally it starts from (see LinkTo), from where it goes to the target position; or null for this being.</param>
    /// <param name="pinnedTargets">The targets the owner picked (a replay), or null to pick them here.</param>
    /// <param name="recordTargets">Receives the targets picked here, or null.</param>
    /// <param name="targetsPicked">Whether the ability picked particular targets (see TargetQuery.Shared).</param>
    private bool PerformCast(Ability ability, Vector3 targetPosition, Quaternion rotation, LivingBeing from, List<LivingBeing> pinnedTargets, List<LivingBeing> recordTargets, out bool targetsPicked)
    {
        targetsPicked = false;
        LivingBeing previousSource = castSource;
        castSource = from != null ? from : statsHandler;
        Transform spawn = castSource.abilityHandler.SpawnPoint;
        if (from != null)
        {
            Vector3 towards = Vector3.ProjectOnPlane(targetPosition - spawn.position, Vector3.up);
            if (towards.sqrMagnitude > 0.01f) rotation = Quaternion.LookRotation(towards);
        }
        Aim previousAim = castAim;
        bool wasCasting = casting;
        castAim = new Aim(spawn.position, rotation * Vector3.forward, targetPosition);
        casting = true;
        Targeting.BeginCast(pinnedTargets, recordTargets);
        try
        {
            // Casting anything but a beam switches the beams off; casting a beam that is on switches it off.
            if (ability is not BeamAbility) StopAllToggledAbilities();
            CastContext context = new(statsHandler, rotation);
            PlayCastAnimation(ability.CastAnimation);
            bool usedAbility = ability switch
            {
                BeamAbility beam => ToggleBeam(beam),
                CombinedAbility combo => ActivateComboParts(combo, context),
                _ => ability.Activate(context)
            };

            PlayCastSound(ability);

            // A combo's parts show their own cast effects (see ActivateComboParts).
            if (usedAbility && ability is not CombinedAbility) AbilityVfx.Cast(ability, castSource, spawn);
            if (usedAbility && NetworkSession.IsAuthority)
            {
                ApplyIonization();
                statsHandler.SE_Handler.ShockIfElectrified();
            }
            if (usedAbility) CastPerformed?.Invoke(ability);
            return usedAbility;
        }
        finally
        {
            targetsPicked = Targeting.EndCast();
            casting = wasCasting;
            castAim = previousAim;
            castSource = previousSource;
        }
    }

    private void ApplyIonization()
    {
        int ionizationValue = statsHandler.SE_Handler.GetStatusEffectValue(StatusEffectType.Ionized);
        if (ionizationValue > 0)
        {
            statsHandler.ChangeAttributeByPercent(AttributeType.CurrentHitpoints, -BalanceSettings_SO.Current.IonizedHitpointsPerStack * ionizationValue);
            statsHandler.SE_Handler.ShowVisual(GameCatalog.StatusEffectOfType(StatusEffectType.Ionized));
        }
    }


    /// <summary>
    /// Fires a combined ability's parts in its activation order (see CombinedAbility.ActivateParts). Only the lead part
    /// animates (the combo's CastAnimation is the lead part's); each part plays its own sound and cast effect when it
    /// fires. Cost and cooldown are the combo's own, paid once by CastAbility; the parts' cooldowns are left alone. The
    /// combo counts as used if any part did something. Combos never hold beams (see CombinedAbility.CanCombine).
    /// </summary>
    private bool ActivateComboParts(CombinedAbility combo, CastContext context)
    {
        return combo.ActivateParts(context, part =>
        {
            PlayCastSound(part);
            AbilityVfx.Cast(part, CastSource, CastSource.abilityHandler.SpawnPoint);
        });
    }

    /// <summary>
    /// Runs the part of a cast that waited for this being to move (see CastContext.Arrived), aimed from where it now
    /// stands at <paramref name="aimPoint"/>. The cast is paid and shared already, and every machine that replays it
    /// gets here on its own. Nothing happens if this being died on the way.
    /// </summary>
    public void ContinueCast(Vector3 aimPoint, System.Action<CastContext> cast)
    {
        if (statsHandler == null || statsHandler.Dead) return;

        Vector3 direction = Vector3.ProjectOnPlane(aimPoint - transform.position, Vector3.up);
        if (direction.sqrMagnitude < 0.01f) direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up); // on top of the target
        Transform spawn = SpawnPoint;

        Aim previousAim = castAim;
        bool wasCasting = casting;
        castAim = new Aim(spawn.position, direction, aimPoint);
        LivingBeing previousSource = castSource;
        castSource = statsHandler;
        casting = true;
        try
        {
            cast(new CastContext(statsHandler, Quaternion.LookRotation(castAim.Direction)));
        }
        finally
        {
            castSource = previousSource;
            casting = wasCasting;
            castAim = previousAim;
        }
    }

    /// <summary>Switches a beam on, or off if it is on. Returns true when it was switched on (which costs power).</summary>
    private bool ToggleBeam(BeamAbility beamAbility)
    {
        GameObject beamInstance;
        if (toggledAbilitiesDict.TryGetValue(beamAbility, out GameObject activeAbility))
        {
            StopToggledAbility(beamAbility, activeAbility);
            if (anim != null) anim.PlayAbilityThenReload("BeamEnd");

            return false;
        }
        else
        {
            // BeamStart runs into the BeamChannel loop, which holds while the beam is on.
            if (anim != null) anim.HoldLayer("BeamStart", AnimationControllerScript.AbilityLayer);

            if (CastSource == statsHandler) beamInstance = beamAbility.ToggleBeam(statsHandler, SpawnPoint);
            else
            {
                BeamAim aim = BeamAim.Create(statsHandler, beamAbility, CastSource);
                beamAbility.ToggleBeam(statsHandler, aim.transform);
                beamInstance = aim.gameObject;
            }
            toggledAbilitiesDict.TryAdd(beamAbility, beamInstance);
            // The drain belongs to this beam, so stopping it removes exactly what was added.
            statsHandler.Modifiers.Add(StatKey.Regeneration(beamAbility.CostType), -GetModifiedCost(beamAbility) * FormulaHooks.CastPriceShare(statsHandler, beamAbility), beamInstance);
            return true;
        }
    }
    /// <summary>The beams that are switched on right now.</summary>
    public IEnumerable<BeamAbility> ActiveBeams => toggledAbilitiesDict.Keys;

    public void StopAllToggledAbilities()
    {
        if (toggledAbilitiesDict.Count == 0) return;
        foreach (KeyValuePair<BeamAbility, GameObject> kvp in toggledAbilitiesDict)
        {
            statsHandler.Modifiers.RemoveSource(kvp.Value);
            Destroy(kvp.Value);
        }
        toggledAbilitiesDict.Clear();
        // A cast that stops the beams plays its own animation over this; otherwise BeamEnd runs into Reload.
        if (anim != null) anim.PlayAbilityThenReload("BeamEnd");
        ToggledAbilitiesStopped?.Invoke();
    }
    private void StopToggledAbility(BeamAbility beamAbility, GameObject activeAbility)
    {
        statsHandler.Modifiers.RemoveSource(activeAbility);
        toggledAbilitiesDict.Remove(beamAbility);
        Destroy(activeAbility);
    }

    /// <summary>
    /// Whether this being has the power to use the ability now, with the cost after mods and what Formulas take off it.
    /// Turning a beam off is always possible.
    /// </summary>
    public bool HasPowerFor(Ability ability) => HasPowerFor(ability, FormulaHooks.CastPriceShare(statsHandler, ability), 0f);

    /// <summary>The one rule for every cast check (the owner's above, and the host's): whether it has this share of the cost.</summary>
    public bool HasPowerFor(Ability ability, float priceShare, float tolerance)
    {
        if (ability == null || statsHandler == null) return false;
        if (ability is BeamAbility beam && toggledAbilitiesDict.ContainsKey(beam)) return true;
        return statsHandler.GetAttribute(AttributeType.CurrentPower) + tolerance >= GetModifiedCost(ability) * priceShare;
    }

    /// <summary>Whether this being pays power for its abilities (decides if its power bar is shown).</summary>
    public virtual bool UsesPower => true;

    /// <summary>What the ability costs this being, with mods and its status effects.</summary>
    public virtual float GetModifiedCost(Ability ability)
    {
        if (ability == null) return 0f;
        // A combo costs both parts' costs (after their mods) times the combined cast scalar.
        if (ability is CombinedAbility combo)
            return (GetModifiedCost(combo.First) + GetModifiedCost(combo.Second)) * BalanceSettings_SO.Current.CombinedCastScalar;
        float cost = ResolvedAbility.For(ability, statsHandler).CostOf(ability.Cost);
        // Super-cooled (cold buff) makes abilities cheaper.
        StatusEffectHandler statusEffects = statsHandler != null ? statsHandler.SE_Handler : null;
        return statusEffects != null ? cost * statusEffects.AbilityCostFactor : cost;
    }

    /// <summary>Ends the beams of this being, on every machine: it has no power left for them, or may no longer use one.</summary>
    public void SwitchOffBeams()
    {
        // Copies of a being on other machines wait for its owner to say the beams have stopped.
        if (!HasCastAuthority || toggledAbilitiesDict.Count == 0) return;
        // Same as turning the beams off by hand, so their power drain is given back.
        StopAllToggledAbilities();
        if (networkCombatant != null) networkCombatant.ShareToggledAbilitiesCleared();
    }

    /// <summary>After a change of slots: a beam that is on but in no slot any more could never be switched off by its key, so it ends now.</summary>
    protected void SwitchOffUnslottedBeams()
    {
        foreach (BeamAbility beam in toggledAbilitiesDict.Keys)
        {
            if (GetSlotOf(beam) >= 0) continue;
            SwitchOffBeams();
            return;
        }
    }

    // Charges, beams and dashes play their own animations (ChargeAbilityMono, ToggleBeam, PlayerMovement), so their
    // CastAnimation is None.
    private void PlayCastAnimation(CastAnimation castAnimation)
    {
        if (anim == null) return;
        switch (castAnimation)
        {
            case CastAnimation.AlternatingHands:
                anim.PlayAbilityThenReload(castWithLeftHand ? "CastProjectileL" : "CastProjectileR");
                castWithLeftHand = !castWithLeftHand;
                break;
            case CastAnimation.Throw:
                anim.PlayAbilityThenReload("ThrowTurret");
                break;
            case CastAnimation.BuffStart:
                anim.PlayAbilityThenReload("BuffStart");
                break;
            case CastAnimation.BuffHold:
                anim.ChangeLayerAnimation("Buff", 1, 2f, true);
                break;
        }
    }

    public void AddAbilityCooldownSlot(Ability ability = null)
    {
        if (ability != null)
        {
            abilitiesOnCooldown.TryAdd(ability, false);
        }
    }
    /// <summary>The ability in a slot (by slot number, not position in the list), or null.</summary>
    public Ability GetAbilityInSlot(int slot)
    {
        foreach (SlottedAbilities slotted in SlottedAbilities)
            if (slotted.slot == slot) return slotted.ability;
        return null;
    }

    /// <summary>The slot number an ability is in, or -1.</summary>
    public int GetSlotOf(Ability ability)
    {
        if (ability == null) return -1;
        foreach (SlottedAbilities slotted in SlottedAbilities)
            if (slotted.ability == ability) return slotted.slot;
        return -1;
    }

    public bool CheckAbilityAlreadySlotted(Ability ability)
    {
        bool slotted = false;
        foreach (var slot in SlottedAbilities)
        {
            if (slot.ability == ability)
            {
                return true;
            }
        }
        return slotted;
    }

    /// <summary>Empties the given slot. Returns whether something was in it.</summary>
    public virtual bool UnslotAbility(int slot) => SlottedAbilities.RemoveAll(slotted => slotted.slot == slot) > 0;

    /// <summary>On the machine that decides what this being has slotted: empties the slots whose abilities its Formulas don't allow.</summary>
    public void UnslotForbiddenAbilities()
    {
        for (int i = SlottedAbilities.Count - 1; i >= 0; i--)
        {
            SlottedAbilities slotted = SlottedAbilities[i];
            if (slotted.ability == null || FormulaHooks.AllowsSlot(statsHandler, slotted.ability, out _)) continue;
            UnslotAbility(slotted.slot);
        }
    }

    public IEnumerator SetOnCooldown(Ability ability)
    {
        try
        {
            float coolDown = GetCooldownDuration(ability);
            abilitiesOnCooldown[ability] = true;

            yield return new WaitForSeconds(coolDown);
        }
        finally
        {
            abilitiesOnCooldown[ability] = false;

        }
    }

    /// <summary>The ability's cooldown with its mods, the caster's temporary changes and Formulas, plus the caster's lethargy.</summary>
    public float GetCooldownDuration(Ability ability)
    {
        float lethargy = statsHandler != null && statsHandler.SE_Handler != null
            ? statsHandler.SE_Handler.GetStatusEffectValue(StatusEffectType.Lethargic) * BalanceSettings_SO.Current.LethargySecondsPerStack
            : 0f;
        float changes = statsHandler != null ? Mathf.Max(0f, statsHandler.Modifiers.Apply(StatKey.Combat(CombatStat.AbilityCooldown), 1f)) : 1f;
        return GetBaseCooldown(ability) * changes * FormulaHooks.CooldownScale(statsHandler, ability) + lethargy;
    }

    // The cooldown with mods; a combo's is the longer of its parts' (with their mods).
    private float GetBaseCooldown(Ability ability)
    {
        if (ability is CombinedAbility combo)
            return Mathf.Max(GetBaseCooldown(combo.First), GetBaseCooldown(combo.Second));
        return ResolvedAbility.For(ability, statsHandler).CooldownOf(ability.Cooldown);
    }

    protected virtual bool IsOnCoolDown(Ability ability)
    {
        return abilitiesOnCooldown[ability];
    }
    public string GetKnownAbilitiesString()
    {
        string KnownAbilities = "Known Abilities:\n";
        foreach (Ability ability in statsHandler.abilityHandler.Abilities)
        {
            KnownAbilities += $"{ability.Name} \n";
        }
        return KnownAbilities;
    }

    private void PlayCastSound(Ability ability)
    {
        if (audioHandler == null) audioHandler = GetComponent<LivingBeingAudioHandler>();
        if (audioHandler != null && ability.Sounds != null && ability.Sounds.CastSounds.Length != 0)
        {
            audioHandler.PlayAbilityCastSound(ability);
        }
    }

}

