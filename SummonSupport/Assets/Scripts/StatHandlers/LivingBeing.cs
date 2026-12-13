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
    public float TotalHealthRegeneration => HealthRegeneration + Modifiers.Sum(StatKey.Regeneration(AttributeType.CurrentHitpoints));
    /// <summary>Power regeneration right now: the base plus temporary changes such as a beam's drain.</summary>
    public float TotalPowerRegeneration => PowerRegeneration + Modifiers.Sum(StatKey.Regeneration(AttributeType.CurrentPower));



    #endregion

    //TODO:

    #region Affinity Stats

    [field: Header("Affinity Stats")]
    [field: SerializeField] protected float Cold { get; private set; } = 0;
    [field: SerializeField] protected float Water { get; private set; } = 0;
    [field: SerializeField] protected float Earth { get; private set; } = 0;
    [field: SerializeField] protected float Heat { get; private set; } = 0;
    [field: SerializeField] protected float Air { get; private set; } = 0;
    [field: SerializeField] protected float Electricity { get; private set; } = 0;
    [field: SerializeField] protected float Poison { get; private set; } = 0;
    [field: SerializeField] protected float Acid { get; private set; } = 0;
    [field: SerializeField] protected float Bacteria { get; private set; } = 0;
    [field: SerializeField] protected float Fungi { get; private set; } = 0;
    [field: SerializeField] protected float Plant { get; private set; } = 0;
    [field: SerializeField] protected float Virus { get; private set; } = 0;
    [field: SerializeField] protected float Radiation { get; private set; } = 0;
    [field: SerializeField] protected float Light { get; private set; } = 0;
    [field: SerializeField] protected float Psychic { get; private set; } = 0;
    #endregion

    #region Armor Stats
    [field: Header("Armor Stats")]

    [field: SerializeField] protected float Piercing { get; private set; } = 0;
    [field: SerializeField] protected float Bludgeoning { get; private set; } = 0;
    [field: SerializeField] protected float Slashing { get; private set; } = 0;
    public Dictionary<PhysicalType, (Func<float> Get, Action<float> Set)> PhysicalDict { private set; get; } = new();

    #endregion

    #region other data

    [Header("Other")]
    [field: SerializeField] public float XP_OnDeath { get; private set; } = 5f;
    public bool Dead { get; protected set; } = false;

    public Dictionary<Element, (Func<float> Get, Action<float> Set)> Affinities { private set; get; } = new();
    public Dictionary<AttributeType, (Func<float> Get, Action<float> Set)> ResourceAttributesDict { private set; get; } = new();

    public I_ResourceBar resourceBarInterface { protected set; get; }
    public I_Destruction ragdollScript;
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
        InitializeAffinityDict();
        InitializePhysicalDict();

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
        if (abilityHandler == null) throw new Exception($"{Name} has no ability handler some how");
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
    /// <summary>No affinity goes above this.</summary>
    public const int MaxAffinity = 200;

    public int ChangeAffinity(Element element, int amount)
    {
        if (element == Element.None) return amount;
        float curretnAffinity = GetAffinity(element);
        float newAffinity = Mathf.Min(amount + curretnAffinity, MaxAffinity);
        if (Affinities.TryGetValue(element, out (Func<float> Get, Action<float> Set) func))
        {
            Affinities[element].Set(newAffinity);
        }
        Debug.Log($"Change affinity: current Affinity = {newAffinity}");
        return Math.Max(0, (int)(newAffinity - 200));


    }
    public void SetAffinity(Element element, float amount)
    {
        float newAffinity = Mathf.Min(amount, 200);
        newAffinity = Mathf.Max(newAffinity, 0);


        if (Affinities.TryGetValue(element, out (Func<float> Get, Action<float> Set) func))
        {
            Affinities[element].Set(newAffinity);
        }
    }
    /// <summary>The affinity right now, including temporary changes. Use <see cref="GetBaseAffinity"/> to save or share it.</summary>
    public int GetAffinity(Element element)
    {
        return (int)GetAffinityValue(element);
    }

    /// <summary>The affinity right now, including temporary changes, without rounding.</summary>
    public float GetAffinityValue(Element element)
    {
        if (element == Element.None || !Affinities.TryGetValue(element, out (Func<float> Get, Action<float> Set) affinity)) return 0;
        return Mathf.Min(affinity.Get() + Modifiers.Sum(StatKey.Affinity(element)), 200);
    }

    /// <summary>The affinity without temporary changes: what the being is, and what is saved and shared.</summary>
    public int GetBaseAffinity(Element element)
    {
        if (element == Element.None || !Affinities.TryGetValue(element, out (Func<float> Get, Action<float> Set) affinity)) return 0;
        return (int)affinity.Get();
    }

    /// <summary>Whether the being uses its greater body (see ElementalVisualLibrary.GreaterModel). Only minions grow into one.</summary>
    public virtual bool IsGreaterForm => false;

    /// <summary>The strongest base affinity (temporary changes don't change what element a being is).</summary>
    public Element GetHighestAffinity(out float value, float min = 0)
    {
        Element highestElement = Element.None;
        float highestValue = float.MinValue;

        foreach (var affinity in Affinities)
        {
            float current = affinity.Value.Get();

            if (current > highestValue)
            {
                highestValue = current;
                highestElement = affinity.Key;
            }
        }

        value = highestValue;

        if (value < min || value == 0)
            return Element.None;

        return highestElement;
    }


    #endregion

    #region Physical resistance handling

    public void SetPhysicalResist(PhysicalType physicalType, float value)
    {
        float newResistance = Mathf.Min(value, 200);

        if (PhysicalDict.TryGetValue(physicalType, out (Func<float> Get, Action<float> Set) func))
        {
            PhysicalDict[physicalType].Set(newResistance);
        }
    }

    /// <summary>The resistance right now, including temporary changes. PhysicalDict holds the base values.</summary>
    public float GetPhysicalResistance(PhysicalType physicalType)
    {
        if (physicalType == PhysicalType.None || !PhysicalDict.TryGetValue(physicalType, out (Func<float> Get, Action<float> Set) resistance)) return 0;
        return Mathf.Min(resistance.Get() + Modifiers.Sum(StatKey.Physical(physicalType)), 200);
    }

    public void ChangePhysicalResistance(PhysicalType physicalType, float amount)
    {
        if (physicalType == PhysicalType.None) return;
        float newResistance = Mathf.Min(amount + PhysicalDict[physicalType].Get(), 200);

        if (PhysicalDict.TryGetValue(physicalType, out (Func<float> Get, Action<float> Set) func))
        {
            PhysicalDict[physicalType].Set(newResistance);
        }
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
    public void ChangeHealthRegeneration_Limitless(float Value)
    {
        HealthRegeneration += Value;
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
        if (IsModifiable(attribute)) value = Math.Max(0, value + Modifiers.Sum(StatKey.Attribute(attribute)));
        return value;
    }

    /// <summary>The attribute without temporary changes.</summary>
    public float GetBaseAttribute(AttributeType attribute)
    {
        if (ResourceAttributesDict != null && ResourceAttributesDict.TryGetValue(attribute, out (Func<float> Get, Action<float> Set) entry))
            return entry.Get();
        throw new Exception("Attribute not found");
    }

    /// <summary>Sets an attribute's base value. Reaching 0 hitpoints is the one way a being dies.</summary>
    public void SetAttribute(AttributeType attributeType, float value)
    {
        value = (float)Math.Floor(value);
        value = Math.Max(0, value);

        if (ResourceAttributesDict != null && ResourceAttributesDict.ContainsKey(attributeType))
            ResourceAttributesDict[attributeType].Set(value);
        ResourceChanged?.Invoke(this, attributeType);
        if (!Dead && GetAttribute(AttributeType.CurrentHitpoints) <= 0)
            Die();
        else if (attributeType == AttributeType.CurrentPower && value <= 0)
            abilityHandler.HandleNoMana();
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

    /// <summary>Applies hitpoints sent by the host. Pass a null max to keep this machine's own maximum.</summary>
    public void ApplyReplicatedHitpoints(float current, float? max)
    {
        if (ResourceAttributesDict == null) return;
        if (max.HasValue && ResourceAttributesDict.TryGetValue(AttributeType.MaxHitpoints, out (Func<float> Get, Action<float> Set) maxAttr))
        {
            maxAttr.Set(max.Value);
            ResourceChanged?.Invoke(this, AttributeType.MaxHitpoints);
        }
        if (ResourceAttributesDict.TryGetValue(AttributeType.CurrentHitpoints, out (Func<float> Get, Action<float> Set) currentAttr)) currentAttr.Set(current);
        ResourceChanged?.Invoke(this, AttributeType.CurrentHitpoints);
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
        if (current <= 0 && abilityHandler != null) abilityHandler.HandleNoMana();
    }

    /// <summary>A hitpoint or power value (current or maximum) of this being changed. Bars and UI listen to it.</summary>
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

    void InitializeAffinityDict()
    {
        Affinities = new Dictionary<Element, (Func<float> Get, Action<float> Set)>
            {
                { Element.Cold,            (() => Cold,            v => Cold = v) },
                { Element.Water,           (() => Water,           v => Water = v) },
                { Element.Earth,           (() => Earth,           v => Earth = v) },
                { Element.Heat,            (() => Heat,            v => Heat = v) },
                { Element.Air,             (() => Air,             v => Air = v) },
                { Element.Electricity,     (() => Electricity,     v => Electricity = v) },
                { Element.Poison,          (() => Poison,          v => Poison = v) },
                { Element.Acid,            (() => Acid,            v => Acid = v) },
                { Element.Bacteria,        (() => Bacteria,        v => Bacteria = v) },
                { Element.Fungi,           (() => Fungi,           v => Fungi = v) },
                { Element.Plant,           (() => Plant,           v => Plant = v) },
                { Element.Virus,           (() => Virus,           v => Virus = v) },
                { Element.Radiation,       (() => Radiation,       v => Radiation = v) },
                { Element.Light,           (() => Light,           v => Light = v) },
                { Element.Psychic,         (() => Psychic,         v => Psychic = v) }
            };
    }
    void InitializePhysicalDict()
    {
        PhysicalDict = new Dictionary<PhysicalType, (Func<float> Get, Action<float> Set)>
            {
                { PhysicalType.Piercing,       (() => Piercing,       v => Piercing = v) },
                { PhysicalType.Bludgeoning,    (() => Bludgeoning,    v => Bludgeoning = v) },
                { PhysicalType.Slashing,       (() => Slashing,        v => Slashing = v) }
            };
    }

    #endregion

    public abstract void Die();


    protected void ViciousDeathExplosion()
    {
        //EventDeclarer.ViciousDeath?.Invoke(this);
    }
    public virtual string GetLivingBeingStats()
    {

        string statString = "";
        statString += $"Max hitpoints: {GetAttribute(AttributeType.MaxHitpoints)}\n";
        statString += abilityHandler.GetKnownAbilitiesString();
        foreach (var kvp in Affinities)
        {
            if (kvp.Value.Get() > 0)
                statString += $"{kvp.Key} affinity: {kvp.Value.Get()}\n";
        }

        return statString;

    }
}
