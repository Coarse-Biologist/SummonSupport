using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A creature's bars over its head: HP with its overshield, power for beings that pay it for their abilities, and the
/// icons of the status effects (debuffs and buffs) it has, for as long as it has them, and the being's interaction
/// prompt while the local player is in reach (see ShowPrompt). The bars themselves are drawn by the CreatureBarOverlay,
/// which lends this a Bar while it is enabled; this keeps it up to date with the creature.
/// </summary>
public class CreatureHealthBar : MonoBehaviour, I_ResourceBar
{
    /// <summary>World height of the bars' bottom above the top of the creature's hitbox.</summary>
    private const float HeightAboveHitbox = 0.15f;
    /// <summary>For a creature without a hitbox: the bars' height above its position.</summary>
    private const float HeightWithoutHitbox = 2f;

    [Tooltip("Shows the bars only once the being has been hurt (e.g. cottages, which would crowd the village otherwise).")]
    [SerializeField] private bool onlyWhenHurt;
    [Tooltip("Shows the bars only while the local player is within this many metres of the being (e.g. 5 for villagers, 40 for enemies). 0 shows them at any distance.")]
    [SerializeField, Min(0)] private float showWithinDistance;
    [Tooltip("The bars' size, as a share of the usual size (e.g. 0.7 for guards and villagers).")]
    [SerializeField, Range(0.3f, 1f)] private float barSize = 1f;

    private LivingBeing livingBeing;
    private StatusEffectHandler statusEffects;
    private Collider hitbox;
    private bool showsPower;
    private Color? hitpointsColor;
    private string prompt;

    /// <summary>Lent by the CreatureBarOverlay while this is enabled and the level has one; null otherwise.</summary>
    public CreatureBarOverlay.Bar Bar { get; set; }

    /// <summary>Where the bars sit: above the creature's hitbox, which fits its model (see CreatureFromMeshSetup).</summary>
    public Vector3 HeadPosition
    {
        get
        {
            Vector3 position = transform.position;
            position.y = hitbox != null && hitbox.enabled ? hitbox.bounds.max.y + HeightAboveHitbox : position.y + HeightWithoutHitbox;
            return position;
        }
    }

    /// <summary>
    /// Whether the bars show: not for a dead creature, nor one that shows them only when hurt and is unhurt, nor one
    /// farther from the local player than it shows them, nor an invisible one the local player can't see (see
    /// StatusEffectHandler.HiddenFromLocalPlayer).
    /// </summary>
    public bool BarsShown => !livingBeing.Dead && !HiddenFromLocalPlayer
        && !(onlyWhenHurt && livingBeing.GetAttribute(AttributeType.CurrentHitpoints) >= livingBeing.GetAttribute(AttributeType.MaxHitpoints))
        && WithinShowingDistance;

    /// <summary>Nothing over its head: neither its bars nor a prompt.</summary>
    public bool Hidden => !BarsShown && (prompt == null || HiddenFromLocalPlayer);

    private bool HiddenFromLocalPlayer => livingBeing.SE_Handler != null && livingBeing.SE_Handler.HiddenFromLocalPlayer;

    private bool WithinShowingDistance
    {
        get
        {
            if (showWithinDistance <= 0f || PlayerStats.Instance == null) return true;
            return (PlayerStats.Instance.transform.position - transform.position).sqrMagnitude <= showWithinDistance * showWithinDistance;
        }
    }

    void Awake()
    {
        livingBeing = GetComponent<LivingBeing>();
        statusEffects = GetComponent<StatusEffectHandler>();
        hitbox = GetComponent<Collider>();
        // Only beings that pay power for their abilities show it (turrets' shots are free); enemies show HP only.
        AbilityHandler abilityHandler = GetComponent<AbilityHandler>();
        showsPower = livingBeing.CharacterTag != CharacterTag.Enemy && abilityHandler != null && abilityHandler.UsesPower;
    }

    void OnEnable()
    {
        livingBeing.ResourceChanged += OnResourceChanged;
        if (statusEffects != null) statusEffects.StatusEffectChanged += OnStatusEffectChanged;
        CreatureBarOverlay.Add(this);
    }

    void OnDisable()
    {
        livingBeing.ResourceChanged -= OnResourceChanged;
        if (statusEffects != null) statusEffects.StatusEffectChanged -= OnStatusEffectChanged;
        CreatureBarOverlay.Remove(this);
    }

    /// <summary>Puts everything about the creature on a bar it has just been lent.</summary>
    public void ShowAll()
    {
        Bar.SetEnemy(livingBeing.CharacterTag == CharacterTag.Enemy);
        Bar.ShowPower(showsPower);
        Bar.SetHitpointsColor(hitpointsColor);
        Bar.SetSize(barSize);
        Bar.SetPrompt(prompt);
        OnResourceChanged(livingBeing, AttributeType.CurrentHitpoints);
        OnResourceChanged(livingBeing, AttributeType.Overshield);
        OnResourceChanged(livingBeing, AttributeType.CurrentPower);
        if (statusEffects == null) return;
        foreach (KeyValuePair<StatusEffectType, int> effect in statusEffects.SufferedStatusEffects)
            if (effect.Value > 0) OnStatusEffectChanged(GameCatalog.StatusEffectOfType(effect.Key), true);
    }

    private void OnResourceChanged(LivingBeing being, AttributeType attributeType)
    {
        if (Bar == null) return;
        float maxHitpoints = being.GetAttribute(AttributeType.MaxHitpoints);
        switch (attributeType)
        {
            case AttributeType.CurrentHitpoints:
            case AttributeType.MaxHitpoints:
                Bar.SetHitpoints(being.GetAttribute(AttributeType.CurrentHitpoints), maxHitpoints);
                // The overshield is a share of the maximum hitpoints, so it changes with them.
                Bar.SetOvershield(being.GetAttribute(AttributeType.Overshield), maxHitpoints);
                break;
            case AttributeType.Overshield:
                Bar.SetOvershield(being.GetAttribute(AttributeType.Overshield), maxHitpoints);
                break;
            case AttributeType.CurrentPower:
            case AttributeType.MaxPower:
                if (showsPower) Bar.SetPower(being.GetAttribute(AttributeType.CurrentPower), being.GetAttribute(AttributeType.MaxPower));
                break;
        }
    }

    // The icon shows while the creature has at least one stack of the effect, faded until it has enough to do anything.
    private void OnStatusEffectChanged(StatusEffects status, bool _)
    {
        if (Bar != null && status != null && status.Icon != null)
            Bar.SetStatusIcon(status.Icon, statusEffects.HasStatusEffect(status.EffectType), statusEffects.InEffect(status.EffectType));
    }

    /// <summary>
    /// Shows the being's interaction prompt over its head, above its bars (even while they are hidden), until
    /// HidePrompt. Interactables ask through CreatureBarOverlay.ShowPrompt.
    /// </summary>
    public void ShowPrompt(string text)
    {
        prompt = string.IsNullOrEmpty(text) ? null : text;
        Bar?.SetPrompt(prompt);
    }

    public void HidePrompt() => ShowPrompt(null);

    public bool HasPrompt => prompt != null;

    public void HighlightHealthbar(float duration) => Bar?.Highlight(duration);

    public void AlterHPBarColorForPlayer(Color color)
    {
        hitpointsColor = color;
        Bar?.SetHitpointsColor(color);
    }
}
