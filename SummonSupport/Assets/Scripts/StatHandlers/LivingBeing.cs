using System.Collections.Generic;
using System;
using UnityEngine;
using System.Collections;
using SummonSupportEvents;
using System.Linq;
public abstract class LivingBeing : MonoBehaviour
{
    #region Declarations

    [field: Header("Birth certificate")]
    [field: SerializeField] public string Name { get; private set; }
    [field: SerializeField] public CharacterTag CharacterTag { get; private set; }
    [field: SerializeField] public string Description { get; private set; }
    [field: SerializeField] public List<string> BattleCries { get; private set; }

    #region Resources
    [field: Header("Attributes - Resources")]
    [field: SerializeField] public float MaxHP { get; private set; } = 100;
    [field: SerializeField] public float Overshield { get; private set; }
    [field: SerializeField] public float CurrentHP { get; private set; } = 100;
    [field: SerializeField] public float MaxPower { get; private set; } = 100;
    [field: SerializeField] public float PowerSurge { get; private set; }
    [field: SerializeField] public float CurrentPower { get; private set; } = 100;
    #endregion
    #region Health regen variables

    [field: Header("Attributes - Regenerations")]
    private Func<float> regenerateTick;
    [field: SerializeField] public float TickRateRegenerationInSeconds { get; private set; } = .2f;
    [field: SerializeField] public float HealthRegeneration { get; private set; } = 1;
    [field: SerializeField] public float PowerRegeneration { get; private set; } = 1;
    /// <summary>Health regeneration right now: the base plus temporary changes such as heal or damage over time.</summary>
    public float TotalHealthRegeneration => Modifiers.Apply(StatKey.Regeneration(AttributeType.CurrentHitpoints), HealthRegeneration);
    /// <summary>Power regeneration right now: the base plus temporary changes such as a beam's drain.</summary>
    public float TotalPowerRegeneration => Modifiers.Apply(StatKey.Regeneration(AttributeType.CurrentPower), PowerRegeneration);



    #endregion

    //TODO:

    #region Affinity and armor stats
    private static readonly int ElementCount = Enum.GetValues(typeof(Element)).Length;
    private static readonly int PhysicalTypeCount = Enum.GetValues(typeof(PhysicalType)).Length;

    // Base values, indexed by Element and by PhysicalType (index 0, None, is unused). Temporary changes are in Modifiers.
    [Header("Affinity Stats")]
    [SerializeField, NamedByEnum(typeof(Element))] private float[] affinities = new float[ElementCount];
    [Header("Armor Stats")]
    [SerializeField, NamedByEnum(typeof(PhysicalType))] private float[] physicalResistances = new float[PhysicalTypeCount];
    // The overshield's resistances, indexed by PhysicalType: a share of its caster's (see BlendOvershieldResistances). Host only.
    private readonly float[] overshieldResistances = new float[PhysicalTypeCount];

    #endregion

    #region other data

    [Header("Other")]
    [field: SerializeField] public float XP_OnDeath { get; private set; } = 5f;
    /// <summary>Makes a creature stronger than its prefab worth more experience (host or offline: that machine gives it out).</summary>
    public void ScaleXp(float scale) => XP_OnDeath = Mathf.Round(XP_OnDeath * scale);
    public bool Dead { get; protected set; } = false;
    /// <summary>
    /// Whether anything may pick it as a target at all (Targeting.Find, the AI's choice of foe, commanded attacks).
    /// Always, except for a boss waiting behind its arena's shut gate (BossStats).
    /// </summary>
    public virtual bool Targetable => true;

    public Dictionary<AttributeType, (Func<float> Get, Action<float> Set)> ResourceAttributesDict { private set; get; } = new();

    public I_ResourceBar resourceBarInterface { protected set; get; }
    public I_Destruction ragdollScript;
    /// <summary>Whether it falls as a ragdoll when it dies: it has a ragdoll with bodies to fall (a Ragdoll without any, as on a model not yet set up, plays the Death animation instead).</summary>
    protected bool HasRagdoll => ragdollScript is Ragdoll ragdoll ? ragdoll.HasBodies : ragdollScript != null;
    public AbilityHandler abilityHandler { protected set; get; }
    public MovementScript movementScript { protected set; get; }
    public LivingBeingAudioHandler audioHandler { protected set; get; }
    public StatusEffectHandler SE_Handler { protected set; get; }

    private StatModifiers modifiers;
    /// <summary>
    /// Temporary changes to this being's stats (see StatModifiers). The stats themselves hold base values;
    /// GetAttribute, GetAffinity, GetPhysicalResistance, the regeneration totals and MovementScript include these.
    /// </summary>
    public StatModifiers Modifiers
    {
        get
        {
            if (modifiers == null)
            {
                modifiers = new StatModifiers(this);
                modifiers.Changed += OnModifiersChanged;
            }
            return modifiers;
        }
    }


    #endregion

    #endregion

    protected virtual void Awake()
    {
        InitializeAttributeDict();
        // Saved before an element or physical type was added: make room for it.
        if (affinities.Length != ElementCount) Array.Resize(ref affinities, ElementCount);
        if (physicalResistances.Length != PhysicalTypeCount) Array.Resize(ref physicalResistances, PhysicalTypeCount);

        resourceBarInterface = GetComponent<I_ResourceBar>();
        regenerateTick = RegenerateTick;

        audioHandler = GetComponent<LivingBeingAudioHandler>();
        abilityHandler = GetComponent<AbilityHandler>();
        movementScript = GetComponent<MovementScript>();
        ragdollScript = GetComponent<I_Destruction>();

    }

    protected virtual void OnEnable()
    {
        TickManager.Schedule(regenerateTick, TickRateRegenerationInSeconds);
    }

    protected virtual void OnDisable()
    {
        TickManager.Cancel(regenerateTick);
    }

    protected virtual void Start()
    {
        if (TryGetComponent(out StatusEffectHandler se))
        {
            SE_Handler = se;
        }
        if (abilityHandler == null && UsesAbilities) throw new Exception($"{Name} has no ability handler some how");
    }

    protected virtual void Update()
    {
        Modifiers.Tick(Time.deltaTime);
    }




    #region Resource Control

    public virtual void RestoreResources()
    {
        SetAttribute(AttributeType.CurrentHitpoints, GetAttribute(AttributeType.MaxHitpoints));
        SetAttribute(AttributeType.CurrentPower, GetAttribute(AttributeType.MaxPower));
    }

    #endregion

    #region Affinity handling
    /// <summary>No affinity or physical resistance goes above this.</summary>
    public const int MaxAffinity = 200;

    /// <summary>Adds to the base affinity, up to MaxAffinity. Returns what did not fit.</summary>
    public int ChangeAffinity(Element element, int amount)
    {
        if (element == Element.None) return amount;
        float total = affinities[(int)element] + amount;
        affinities[(int)element] = Mathf.Min(total, MaxAffinity);
        return Math.Max(0, (int)(total - MaxAffinity));
    }

    public void SetAffinity(Element element, float amount)
    {
        if (element == Element.None) return;
        affinities[(int)element] = Mathf.Clamp(amount, 0, MaxAffinity);
    }

    /// <summary>The affinity right now, including temporary changes. Use <see cref="GetBaseAffinity"/> to save or share it.</summary>
    public int GetAffinity(Element element)
    {
        return (int)GetAffinityValue(element);
    }

    /// <summary>The affinity right now, including temporary changes, without rounding.</summary>
    public float GetAffinityValue(Element element)
    {
        if (element == Element.None) return 0;
        return Mathf.Min(LimitAffinity(element, Modifiers.Apply(StatKey.Affinity(element), BaseValue(affinities, (int)element))), MaxAffinity);
    }

    /// <summary>What an affinity counts for right now, where something holds it down (a player's Formulas).</summary>
    protected virtual float LimitAffinity(Element element, float affinity) => affinity;

    /// <summary>Above this affinity a being thrives on the element: hits of it heal the being, and so do pools of it.</summary>
    public const int ThrivingAffinity = 100;

    /// <summary>Whether the being thrives on an element right now (affinity over <see cref="ThrivingAffinity"/>).</summary>
    public bool ThrivesOn(Element element) => element != Element.None && GetAffinityValue(element) > ThrivingAffinity;

    /// <summary>The affinity without temporary changes: what the being is, and what is saved and shared.</summary>
    public int GetBaseAffinity(Element element)
    {
        return (int)BaseValue(affinities, (int)element);
    }

    /// <summary>Whether the being uses its greater body (see ElementalVisualLibrary.GreaterModel). Only minions grow into one.</summary>
    public virtual bool IsGreaterForm => false;

    /// <summary>The strongest base affinity (temporary changes don't change what element a being is).</summary>
    public Element GetHighestAffinity(out float value, float min = 0)
    {
        Element highestElement = Element.None;
        value = 0;
        for (int i = 1; i < affinities.Length; i++)
        {
            if (affinities[i] <= value) continue;
            value = affinities[i];
            highestElement = (Element)i;
        }
        return value < min ? Element.None : highestElement;
    }

    // Read without assuming Awake ran, for editor tools that read prefabs.
    private static float BaseValue(float[] values, int index) => index > 0 && index < values.Length ? values[index] : 0f;

    #endregion

    #region Physical resistance handling

    public void SetPhysicalResist(PhysicalType physicalType, float value)
    {
        if (physicalType == PhysicalType.None) return;
        physicalResistances[(int)physicalType] = Mathf.Min(value, MaxAffinity);
    }

    /// <summary>The resistance right now, including temporary changes.</summary>
    public float GetPhysicalResistance(PhysicalType physicalType)
    {
        if (physicalType == PhysicalType.None) return 0;
        return Mathf.Min(Modifiers.Apply(StatKey.Physical(physicalType), BaseValue(physicalResistances, (int)physicalType)), MaxAffinity);
    }

    /// <summary>The resistance without temporary changes: what is saved and shared.</summary>
    public float GetBasePhysicalResistance(PhysicalType physicalType)
    {
        return BaseValue(physicalResistances, (int)physicalType);
    }

    /// <summary>How well the overshield resists a physical type (see BlendOvershieldResistances).</summary>
    public float GetOvershieldResistance(PhysicalType physicalType) => BaseValue(overshieldResistances, (int)physicalType);

    /// <summary>
    /// Mixes a new overshield's resistances into the pool's: each one becomes the average of the shield that was there
    /// and the shield added, weighted by their amounts. A shield brings its caster's physical resistances, scaled by
    /// BalanceSettings_SO.OvershieldResistanceShare, so a small shield from a lightly armored caster barely weakens a big one.
    /// </summary>
    /// <param name="previous">The overshield before this one was added.</param>
    /// <param name="added">How much overshield was added.</param>
    public void BlendOvershieldResistances(LivingBeing caster, float previous, float added)
    {
        if (added <= 0) return;
        float share = BalanceSettings_SO.Current.OvershieldResistanceShare;
        float total = Mathf.Max(0f, previous) + added;
        for (int i = 1; i < overshieldResistances.Length; i++)
        {
            float brought = caster != null ? caster.GetPhysicalResistance((PhysicalType)i) * share : 0f;
            overshieldResistances[i] = (Mathf.Max(0f, previous) * overshieldResistances[i] + added * brought) / total;
        }
    }

    // The overshields cast on it that have not run out yet, oldest first. Damage uses up the oldest first. Host only.
    private sealed class OvershieldLayer { public float Amount; }
    private readonly List<OvershieldLayer> overshieldLayers = new();

    /// <summary>Host or offline: a temporary overshield of this much was added. Pass the result to <see cref="EndOvershieldLayer"/> when it runs out.</summary>
    public object AddOvershieldLayer(float amount)
    {
        OvershieldLayer layer = new() { Amount = amount };
        overshieldLayers.Add(layer);
        return layer;
    }

    /// <summary>A temporary overshield ran out: takes away what damage left of it, and nothing of the overshields cast after it.</summary>
    public void EndOvershieldLayer(object ended)
    {
        int index = overshieldLayers.IndexOf(ended as OvershieldLayer);
        if (index < 0) return;
        float newer = 0f;
        for (int i = index + 1; i < overshieldLayers.Count; i++) newer += overshieldLayers[i].Amount;
        float left = Mathf.Clamp(Overshield - newer, 0f, overshieldLayers[index].Amount);
        overshieldLayers.RemoveAt(index);
        if (left > 0f && !Dead) ChangeAttribute(AttributeType.Overshield, -left);
    }

    public void ChangePhysicalResistance(PhysicalType physicalType, float amount)
    {
        if (physicalType == PhysicalType.None) return;
        SetPhysicalResist(physicalType, physicalResistances[(int)physicalType] + amount);
    }
    #endregion

    #region Attribute Handling

    protected void SetDead(bool isDead)
    {
        Dead = isDead;
    }
    /// <summary>Changes base health regeneration, which never goes below 0 this way.</summary>
    public void ChangeHealthRegeneration(float Value)
    {
        HealthRegeneration = Math.Max(0, HealthRegeneration + Value);
    }

    /// <summary>Changes base power regeneration, which never goes below 0 this way.</summary>
    public void ChangePowerRegeneration(float Value)
    {
        PowerRegeneration = Math.Max(0, PowerRegeneration + Value);
    }

    /// <summary>Sets base regeneration exactly, e.g. from a save or the owner's profile.</summary>
    /// <param name="resource">CurrentHitpoints for health regeneration, CurrentPower for power regeneration.</param>
    public void SetBaseRegeneration(AttributeType resource, float value)
    {
        if (resource == AttributeType.CurrentHitpoints) HealthRegeneration = value;
        else if (resource == AttributeType.CurrentPower) PowerRegeneration = value;
    }

    /// <summary>Maximums are the only attributes temporary changes apply to; the others are pools that are spent and refilled.</summary>
    private static bool IsModifiable(AttributeType attribute)
    {
        return attribute == AttributeType.MaxHitpoints || attribute == AttributeType.MaxPower;
    }

    /// <summary>The attribute right now; maximums include temporary changes. Use <see cref="GetBaseAttribute"/> to save or share it.</summary>
    public float GetAttribute(AttributeType attribute)
    {
        float value = GetBaseAttribute(attribute);
        if (IsModifiable(attribute)) value = Math.Max(0, Modifiers.Apply(StatKey.Attribute(attribute), value));
        return value;
    }

    /// <summary>The attribute without temporary changes.</summary>
    public float GetBaseAttribute(AttributeType attribute)
    {
        if (ResourceAttributesDict != null && ResourceAttributesDict.TryGetValue(attribute, out (Func<float> Get, Action<float> Set) entry))
            return entry.Get();
        throw new Exception("Attribute not found");
    }

    /// <summary>
    /// Sets an attribute's base value. Reaching 0 hitpoints is the one way a being dies.
    /// Maximums are whole numbers. The pools (hitpoints, power, overshield) keep their fractions, so small bonuses,
    /// damage over time and slow regeneration add up instead of being rounded away at every change.
    /// </summary>
    public void SetAttribute(AttributeType attributeType, float value)
    {
        if (IsModifiable(attributeType)) value = (float)Math.Floor(value);
        value = Math.Max(0, value);
        // An overshield never outgrows the hitpoints it protects.
        if (attributeType == AttributeType.Overshield) value = Math.Min(value, GetAttribute(AttributeType.MaxHitpoints));

        if (ResourceAttributesDict != null && ResourceAttributesDict.ContainsKey(attributeType))
            ResourceAttributesDict[attributeType].Set(value);
        ResourceChanged?.Invoke(this, attributeType);
        if (!Dead && GetAttribute(AttributeType.CurrentHitpoints) <= 0)
            Die();
        else if (attributeType == AttributeType.CurrentPower && value <= 0 && abilityHandler != null)
            abilityHandler.SwitchOffBeams();
    }

    /// <summary>Changes an attribute's base value by <paramref name="value"/> and returns the attribute as it is now.</summary>
    public float ChangeAttribute(AttributeType attributeType, float value)
    {
        SetAttribute(attributeType, GetBaseAttribute(attributeType) + value);

        return GetAttribute(attributeType);
    }

    /// <summary>
    ///percentChange should be a percentage. To decrease a value by 1%, percentChange should be -.01
    /// </summary>
    public void ChangeAttributeByPercent(AttributeType attributeType, float percentChange)
    {
        float current = GetAttribute(attributeType);
        SetAttribute(attributeType, current + current * percentChange); // 100 + 100 * -1
    }

    /// <summary>Applies hitpoints and overshield sent by the host. Pass a null max to keep this machine's own maximum.</summary>
    public void ApplyReplicatedHitpoints(float current, float? max, float overshield)
    {
        if (ResourceAttributesDict == null) return;
        if (max.HasValue && ResourceAttributesDict.TryGetValue(AttributeType.MaxHitpoints, out (Func<float> Get, Action<float> Set) maxAttr))
        {
            maxAttr.Set(max.Value);
            ResourceChanged?.Invoke(this, AttributeType.MaxHitpoints);
        }
        if (ResourceAttributesDict.TryGetValue(AttributeType.CurrentHitpoints, out (Func<float> Get, Action<float> Set) currentAttr)) currentAttr.Set(current);
        ResourceChanged?.Invoke(this, AttributeType.CurrentHitpoints);
        if (overshield != Overshield)
        {
            Overshield = overshield;
            ResourceChanged?.Invoke(this, AttributeType.Overshield);
        }
    }

    /// <summary>
    /// Applies power sent by the host. Pass a null max to keep this machine's own maximum.
    /// Running out of power stops beams, as it does when power is spent locally.
    /// </summary>
    public void ApplyReplicatedPower(float current, float? max)
    {
        if (ResourceAttributesDict == null) return;
        if (max.HasValue && ResourceAttributesDict.TryGetValue(AttributeType.MaxPower, out (Func<float> Get, Action<float> Set) maxAttr))
        {
            maxAttr.Set(max.Value);
            ResourceChanged?.Invoke(this, AttributeType.MaxPower);
        }
        current = Math.Max(0, current);
        if (ResourceAttributesDict.TryGetValue(AttributeType.CurrentPower, out (Func<float> Get, Action<float> Set) currentAttr)) currentAttr.Set(current);
        ResourceChanged?.Invoke(this, AttributeType.CurrentPower);
        if (current <= 0 && abilityHandler != null) abilityHandler.SwitchOffBeams();
    }

    /// <summary>
    /// How full a pool is, from 0 to 1: hitpoints or power against their maximum, the overshield against the maximum
    /// hitpoints (its cap). A being without that maximum counts as empty.
    /// </summary>
    public float GetPoolShare(AttributeType pool)
    {
        AttributeType maximum = pool == AttributeType.CurrentPower ? AttributeType.MaxPower : AttributeType.MaxHitpoints;
        float max = GetAttribute(maximum);
        return max > 0 ? GetAttribute(pool) / max : 0f;
    }

    /// <summary>A hitpoint, overshield or power value (current or maximum) of this being changed. Bars and UI listen to it.</summary>
    public event Action<LivingBeing, AttributeType> ResourceChanged;

    protected void NotifyResourceChanged(AttributeType attributeType) => ResourceChanged?.Invoke(this, attributeType);

    // A temporary change to a maximum shows on the bars, and a maximum that drops takes the current value with it.
    private void OnModifiersChanged(StatKey key)
    {
        if (key.Category == StatCategory.Attribute)
        {
            AttributeType maximum = (AttributeType)key.Id;
            AttributeType current = maximum == AttributeType.MaxHitpoints ? AttributeType.CurrentHitpoints
                : maximum == AttributeType.MaxPower ? AttributeType.CurrentPower : AttributeType.None;
            if (current == AttributeType.None) return;

            ResourceChanged?.Invoke(this, maximum);
            if (GetAttribute(current) > GetAttribute(maximum)) SetAttribute(current, GetAttribute(maximum));
        }
        else if (key.Category == StatCategory.Movement && movementScript != null)
        {
            movementScript.NotifyModifiersChanged();
        }
    }

    #endregion

    #region Handle Regeneration
    // One regeneration step, run by the TickManager every TickRateRegenerationInSeconds while the being is enabled.
    private float RegenerateTick()
    {
        // Only the host (or single player) changes hitpoints and power, and the dead don't regenerate.
        if (!NetworkSession.IsAuthority || Dead) return TickRateRegenerationInSeconds;

        float newHP = Mathf.Min(CurrentHP + TotalHealthRegeneration, GetAttribute(AttributeType.MaxHitpoints));
        if (newHP != CurrentHP)
            SetAttribute(AttributeType.CurrentHitpoints, newHP);
        if (Dead) return TickRateRegenerationInSeconds; // damage over time can kill

        // The total includes temporary changes, such as a beam's drain.
        float newPower = Mathf.Min(CurrentPower + TotalPowerRegeneration, GetAttribute(AttributeType.MaxPower));
        if (newPower != CurrentPower)
            SetAttribute(AttributeType.CurrentPower, newPower);
        return TickRateRegenerationInSeconds;
    }


    #endregion

    #region Niche attribute changes
    public void SetName(string newName)
    {
        Name = newName;
    }


    #endregion

    #region Dictionary Setup

    void InitializeAttributeDict()
    {
        ResourceAttributesDict = new Dictionary<AttributeType, (Func<float> Get, Action<float> Set)>
            {
                { AttributeType.MaxHitpoints,           (() => MaxHP,               v => MaxHP = v) },
                { AttributeType.Overshield,             (() => Overshield,      v => Overshield = v) },
                { AttributeType.CurrentHitpoints,       (() => CurrentHP,           v => CurrentHP = v) },
                { AttributeType.MaxPower,               (() => MaxPower,            v => MaxPower = v) },
                { AttributeType.PowerSurge,             (() => PowerSurge,   v => PowerSurge = v) },
                { AttributeType.CurrentPower,           (() => CurrentPower,        v => CurrentPower = v) },
                //{ AttributeType.MovementSpeed,          (() => Speed,        v => Speed = v) },
            };
    }

    #endregion

    public abstract void Die();

    /// <summary>Whether heals and heals over time restore its hitpoints. Hatchlings can't be healed.</summary>
    public virtual bool Healable => true;

    /// <summary>Scales the damage and damage over time of its abilities' hits. Hatchlings hit softer.</summary>
    public virtual float DamageScale => 1f;

    /// <summary>Whether the being has abilities, and so an AbilityHandler. Villagers and buildings have none.</summary>
    protected virtual bool UsesAbilities => true;

    /// <summary>
    /// Whether the being stays in the world after it dies: downed beings (I_Downable) lying where they fell, and ruined
    /// houses. Online, clients show such a death themselves when the host shares it (NetworkCreature); beings that do
    /// not remain are removed by the host instead.
    /// </summary>
    public virtual bool RemainsWhenDead => this is I_Downable;

    /// <summary>One line per element the being has a base affinity for.</summary>
    protected string GetAffinitiesString()
    {
        string affinityString = "";
        for (int i = 1; i < affinities.Length; i++)
            if (affinities[i] > 0) affinityString += $"{(Element)i} affinity: {affinities[i]}\n";
        return affinityString;
    }

    public virtual string GetLivingBeingStats()
    {

        string statString = "";
        statString += $"Max hitpoints: {GetAttribute(AttributeType.MaxHitpoints)}\n";
        statString += abilityHandler.GetKnownAbilitiesString();
        statString += GetAffinitiesString();

        return statString;

    }
}
