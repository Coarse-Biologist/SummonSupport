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
    private bool charging = false;
    private bool castWithLeftHand = false;
    public AbilityModHandler modHandler { protected set; get; }
    public AnimationControllerScript anim { private set; get; }
    protected LivingBeingAudioHandler audioHandler;
    private NetworkCombatant networkCombatant;
    //private bool AbilityToggledRecently = false;

    // While a cast runs: where it is aimed (see GetAim).
    private bool casting;
    private Aim castAim;
    // While a combined ability fires its parts: true for every part but the lead one, so only one animation plays.
    private bool suppressAnimation;
    /// <summary>The animator for a cast's animation: none while a combo's non-lead part fires.</summary>
    private AnimationControllerScript CastAnim => suppressAnimation ? null : anim;
    // The targets this machine's cast picked, to share; and the targets a replayed cast was sent.
    private readonly List<LivingBeing> chosenTargets = new();
    private readonly List<LivingBeing> replayTargets = new();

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
        //if (anim == null) throw new System.Exception($"Animation controller is null. it was not found among children objects.");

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

        //else Debug.Log($"Audio handler found in {statsHandler.name}.");

    }

    public void LearnAbility(Ability ability) => TryLearnAbility(ability);

    /// <summary>Adds the ability to the known abilities. Returns false if it is null or already known.</summary>
    public bool TryLearnAbility(Ability ability)
    {
        //Debug.Log($"Learning ability {ability}");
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
        if (PauseGameHandler.paused) return false;
        if (!HasCastAuthority) return false; // this copy only replays casts sent by its owner

        bool usedAbility = PerformCast(ability, targetPosition, rotation, null, chosenTargets, out bool targetsChosen);
        float cost = usedAbility ? GetModifiedCost(ability) : 0f;

        if (networkCombatant != null)
        {
            // Turning a beam off reports false but still changes what everyone should see,
            // so beams always share their new state.
            if (ability is BeamAbility beam)
                networkCombatant.ShareCast(ability, targetPosition, rotation, AbilityCastKind.Cast, toggledAbilitiesDict.ContainsKey(beam), cost);
            else if (usedAbility)
                networkCombatant.ShareCast(ability, targetPosition, rotation, AbilityCastKind.Cast, false, cost, targetsChosen ? chosenTargets : null);
        }

        if (!usedAbility)
            return false;

        StartCoroutine(SetOnCooldown(ability));
        statsHandler?.ChangeAttribute(AttributeType.CurrentPower, -cost);

        return true;
    }

    /// <summary>
    /// Fires an ability on behalf of something other than a normal cast (for example the movement dash).
    /// No cost, cooldown, animation or sound, and toggled abilities keep running. Everyone sees it.
    /// </summary>
    public bool TriggerAbility(Ability ability)
    {
        if (ability == null || !HasCastAuthority) return false;

        bool usedAbility = ActivateTriggered(ability);
        if (usedAbility && networkCombatant != null)
            networkCombatant.ShareCast(ability, transform.position, transform.rotation, AbilityCastKind.Trigger);
        return usedAbility;
    }

    /// <summary>
    /// Replays a cast that the owner of this being made on another machine. Spawns the same ability objects,
    /// animation and sound, but pays no cost and starts no cooldown (the host charges client casts itself,
    /// see NetworkCombatant). Returns whether the ability was used.
    /// </summary>
    public bool ReplayCast(Ability ability, AbilityCastData cast)
    {
        if (cast.kind == AbilityCastKind.Trigger)
            return ActivateTriggered(ability);

        // Beams carry their state instead of a toggle, so a copy that missed a cast cannot end up inverted.
        if (ability is BeamAbility beam && toggledAbilitiesDict.ContainsKey(beam) == cast.toggledOn) return false;

        // Abilities that pick particular targets use the ones the owner picked.
        List<LivingBeing> pinned = null;
        if (cast.hasTargets)
        {
            cast.GetTargets(replayTargets);
            pinned = replayTargets;
        }
        return PerformCast(ability, cast.targetPosition, cast.aimRotation, pinned, null, out _);
    }

    /// <summary>
    /// Where an ability is aimed: during a cast, the cast's aim (the same on every machine, see AbilityCastData);
    /// otherwise (e.g. an ability set off by another one later) from the ability spawn point in the facing direction.
    /// </summary>
    public Aim GetAim()
    {
        if (casting) return castAim;
        Transform spawn = abilitySpawn != null ? abilitySpawn.transform : transform;
        return new Aim(spawn.position, transform.forward, spawn.position + transform.forward * 10f);
    }

    /// <summary>True while a beam is switched on.</summary>
    public bool IsToggledOn(BeamAbility beam) => toggledAbilitiesDict.ContainsKey(beam);

    /// <summary>Host only: charges the power for a cast a client made, as the client did when it cast.</summary>
    public void PayReplayedCastCost(Ability ability)
    {
        statsHandler?.ChangeAttribute(AttributeType.CurrentPower, -GetModifiedCost(ability));
    }

    private bool ActivateTriggered(Ability ability)
    {
        return ability switch
        {
            CombinedAbility combo => ActivateTriggeredCombo(combo),
            TeleportAbility teleport => teleport.Activate(statsHandler, transform.position),
            ConjureAbility conjure and not DashAbility => conjure.Activate(statsHandler, transform.rotation),
            _ => ability.Activate(statsHandler)
        };
    }

    private bool ActivateTriggeredCombo(CombinedAbility combo)
    {
        bool used = false;
        foreach (Ability part in combo.ActivationOrder) used |= ActivateTriggered(part);
        return used;
    }

    /// <summary>The part of a cast that every machine runs: ability objects, animation and sound.</summary>
    /// <param name="pinnedTargets">The targets the owner picked (a replay), or null to pick them here.</param>
    /// <param name="recordTargets">Receives the targets picked here, or null.</param>
    /// <param name="targetsPicked">Whether the ability picked particular targets (see TargetQuery.Shared).</param>
    private bool PerformCast(Ability ability, Vector3 targetPosition, Quaternion rotation, List<LivingBeing> pinnedTargets, List<LivingBeing> recordTargets, out bool targetsPicked)
    {
        targetsPicked = false;
        Transform spawn = abilitySpawn != null ? abilitySpawn.transform : transform;
        Aim previousAim = castAim;
        bool wasCasting = casting;
        castAim = new Aim(spawn.position, rotation * Vector3.forward, targetPosition);
        casting = true;
        Targeting.BeginCast(pinnedTargets, recordTargets);
        try
        {
            //when casting a beam which is already toggled on, toggle beam off.
            if (ability is not BeamAbility) StopAllToggledAbilities();
            bool usedAbility = HandleAbilityType(ability, targetPosition, rotation);

            PlayCastSound(ability);

            // A combo's parts show their own cast effects (see HandleCombinedAbility).
            if (usedAbility && ability is not CombinedAbility) AbilityVfx.Cast(ability, statsHandler, abilitySpawn != null ? abilitySpawn.transform : null);
            if (usedAbility && NetworkSession.IsAuthority) ApplyIonization();
            if (usedAbility) CastPerformed?.Invoke(ability);
            return usedAbility;
        }
        finally
        {
            targetsPicked = Targeting.EndCast();
            casting = wasCasting;
            castAim = previousAim;
        }
    }

    private void ApplyIonization()
    {
        int ionizationValue = statsHandler.SE_Handler.GetStatusEffectValue(StatusEffectType.Ionized);
        if (ionizationValue > 0)
        {
            statsHandler.ChangeAttributeByPercent(AttributeType.CurrentHitpoints, (float)-.01 * ionizationValue);
            EventDeclarer.IonizedAttack?.Invoke(statsHandler);
        }
    }


    bool HandleAbilityType(Ability ability, Vector3 targetPosition, Quaternion rotation)
    {
        bool usedAbility = false;
        switch (ability)
        {
            case CombinedAbility combo:
                usedAbility = HandleCombinedAbility(combo, targetPosition, rotation);
                break;
            case TurretAbility turret: // before ProjectileAbility, which it extends
                usedAbility = HandleTurret(turret);
                break;
            case ProjectileAbility projectile:
                usedAbility = HandleProjectile(projectile);
                break;
            case TargetMouseAbility pointAndClickAbility:
                usedAbility = HandlePointAndClick(pointAndClickAbility);
                break;
            case DashAbility dashAbility:
                usedAbility = HandleDashAbility(dashAbility);
                break;
            case ConjureAbility conjureAbility:
                usedAbility = HandleConjureAbility(conjureAbility, targetPosition, rotation);
                break;
            case AuraAbility auraAbility:
                usedAbility = HandleAuraAbility(auraAbility);
                break;
            case TeleportAbility teleportAbility:
                if (CastAnim != null) CastAnim.ChangeLayerAnimation("Buff", 1, 2f, true);
                usedAbility = teleportAbility.Activate(statsHandler, targetPosition);
                break;
            case MeleeAbility meleeAbility:
                if (CastAnim != null) CastAnim.ChangeLayerAnimation("Buff", 1, 2f, true);
                usedAbility = meleeAbility.Activate(statsHandler);
                break;
            case BeamAbility beamAbility:
                usedAbility = HandleBeamAbility(beamAbility, statsHandler);
                break;
            case ChargeAbility chargeAbility:
                if (!charging)
                {
                    SetCharging(true);
                    usedAbility = chargeAbility.Activate(statsHandler);
                }
                break;
        }
        return usedAbility;
    }
    /// <summary>
    /// Fires a combined ability's parts in the same frame, in its activation order (buffs, then strikes, with the
    /// movement part first or last; see CombinedAbility). Only the lead part animates; each part plays its own sound
    /// and cast effect. Cost and cooldown are the combo's own, paid once by CastAbility; the parts' cooldowns are
    /// left alone. The combo counts as used if any part did something.
    /// </summary>
    private bool HandleCombinedAbility(CombinedAbility combo, Vector3 targetPosition, Quaternion rotation)
    {
        bool used = false;
        bool wasSuppressed = suppressAnimation;
        Transform spawn = abilitySpawn != null ? abilitySpawn.transform : null;
        try
        {
            foreach (Ability part in combo.ActivationOrder)
            {
                suppressAnimation = wasSuppressed || part != combo.LeadPart;
                if (!HandleAbilityType(part, targetPosition, rotation)) continue;
                used = true;
                PlayCastSound(part);
                AbilityVfx.Cast(part, statsHandler, spawn);
            }
        }
        finally
        {
            suppressAnimation = wasSuppressed;
        }
        return used;
    }

    private bool HandleBeamAbility(BeamAbility beamAbility, LivingBeing statsHandler)
    {
        GameObject beamInstance;
        //if (IsOnCoolDown(beamAbility)) return false;
        if (toggledAbilitiesDict.TryGetValue(beamAbility, out GameObject activeAbility))
        {
            //StartCoroutine(SetOnCooldown(beamAbility));
            StopToggledAbility(beamAbility, activeAbility);
            if (anim != null) anim.PlayAbilityThenReload("BeamEnd");

            return false;
        }
        else
        {
            // BeamStart runs into the BeamChannel loop, which holds while the beam is on.
            if (anim != null) anim.HoldLayer("BeamStart", AnimationControllerScript.AbilityLayer);

            beamInstance = beamAbility.ToggleBeam(statsHandler, abilitySpawn.transform);
            toggledAbilitiesDict.TryAdd(beamAbility, beamInstance);
            // The drain belongs to this beam, so stopping it removes exactly what was added.
            statsHandler.Modifiers.Add(StatKey.Regeneration(beamAbility.CostType), -GetModifiedCost(beamAbility), beamInstance);
            //AbilityToggledRecently = true;
            return true;
        }
    }
    /// <summary>The beams that are switched on right now.</summary>
    public IEnumerable<BeamAbility> ActiveBeams => toggledAbilitiesDict.Keys;

    // The charge's own animations are played by ChargeAbilityMono.
    public void SetCharging(bool alreadyCharging)
    {
        charging = alreadyCharging;
    }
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
        //AbilityToggledRecently = false;
        Destroy(activeAbility);
    }

    /// <summary>
    /// Whether this being has the power to use the ability. The one rule for every cast check (the owner's and the
    /// host's), with the cost after mods. Turning a beam off is always possible.
    /// </summary>
    public bool HasPowerFor(Ability ability, float tolerance = 0f)
    {
        if (ability == null || statsHandler == null) return false;
        if (ability is BeamAbility beam && toggledAbilitiesDict.ContainsKey(beam)) return true;
        return statsHandler.GetAttribute(AttributeType.CurrentPower) + tolerance >= GetModifiedCost(ability);
    }

    /// <summary>Whether this being pays power for its abilities (decides if its power bar is shown).</summary>
    public virtual bool UsesPower => true;

    public virtual float GetModifiedCost(Ability ability)
    {
        if (ability == null) return 0f;
        // A combo costs both parts' costs (after their mods) times the combined cast scalar.
        if (ability is CombinedAbility combo)
            return (GetModifiedCost(combo.First) + GetModifiedCost(combo.Second)) * BalanceSettings_SO.Current.CombinedCastScalar;
        return Mathf.Max(0f, ability.Cost + ResolvedAbility.For(ability, statsHandler).Cost);
    }

    public void HandleNoMana()
    {
        // Copies of a being on other machines wait for its owner to say the beams have stopped.
        if (!HasCastAuthority || toggledAbilitiesDict.Count == 0) return;
        // Same as turning the beams off by hand, so their power drain is given back.
        StopAllToggledAbilities();
        if (networkCombatant != null) networkCombatant.ShareToggledAbilitiesCleared();
    }

    // Projectiles are thrown with alternating hands, so quick casts read as a flurry.
    bool HandleProjectile(ProjectileAbility ability)
    {
        if (CastAnim != null)
        {
            CastAnim.PlayAbilityThenReload(castWithLeftHand ? "CastProjectileL" : "CastProjectileR");
            castWithLeftHand = !castWithLeftHand;
        }

        return ability.Activate(statsHandler);
    }

    // Placing a turret is a two-handed heave; a turret's own shots (see TurretAbility) have no animation.
    bool HandleTurret(TurretAbility ability)
    {
        if (CastAnim != null) CastAnim.PlayAbilityThenReload("ThrowTurret");

        return ability.Activate(statsHandler);
    }

    bool HandlePointAndClick(TargetMouseAbility ability)
    {
        if (CastAnim != null) CastAnim.PlayAbilityThenReload("BuffStart");

        return ability.Activate(statsHandler);
    }

    // Conjured objects are thrown out like turrets.
    bool HandleConjureAbility(ConjureAbility ability, Vector3 targetPosition, Quaternion rotation)
    {
        if (CastAnim != null) CastAnim.PlayAbilityThenReload("ThrowTurret");

        return ability.Activate(statsHandler, rotation);
    }

    bool HandleDashAbility(DashAbility dashAbility)
    {
        if (CastAnim != null) CastAnim.ChangeLayerAnimation("Sprint", 1, .1f);
        return dashAbility.Activate(statsHandler);
    }
    bool HandleAuraAbility(AuraAbility auraAbility)
    {
        if (CastAnim != null) CastAnim.PlayAbilityThenReload("BuffStart");

        return auraAbility.Activate(statsHandler);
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

    /// <summary>The ability's cooldown, plus its mods and the caster's lethargy.</summary>
    public float GetCooldownDuration(Ability ability)
    {
        float lethargy = statsHandler != null && statsHandler.SE_Handler != null ? statsHandler.SE_Handler.GetStatusEffectValue(StatusEffectType.Lethargic) : 0f;
        return GetBaseCooldown(ability) + lethargy;
    }

    // The cooldown with mods; a combo's is the longer of its parts' (with their mods).
    private float GetBaseCooldown(Ability ability)
    {
        if (ability is CombinedAbility combo)
            return Mathf.Max(GetBaseCooldown(combo.First), GetBaseCooldown(combo.Second));
        return ability.Cooldown + ResolvedAbility.For(ability, statsHandler).Cooldown;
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

