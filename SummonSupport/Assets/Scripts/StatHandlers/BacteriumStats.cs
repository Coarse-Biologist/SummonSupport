using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A thrown bacterium (BacteriumAbility): a hatchling of the player who threw it, which follows and protects that player. It
/// grows from the hand to full size as it flies and only then can be hit and acts. Each bite (Phagocytosis) heals it for
/// a share of the damage and makes it stronger, tougher and a little larger.
///
/// The host (or single player) moves and feeds it; its place and size reach clients through its NetworkTransform.
/// </summary>
public class BacteriumStats : HatchlingStats
{
    private const float HandSize = 0.12f; // share of the full size

    private static readonly List<BacteriumStats> living = new();

    [Header("Bacterium")]
    [SerializeField, Tooltip("Its one attack.")] private MeleeAbility bite;
    [SerializeField, Min(1)] private float hitpoints = 40f;
    [SerializeField, Range(0, 5), Tooltip("Share of its bites' damage it is healed for.")] private float lifeSteal = 0.5f;
    [SerializeField, Range(0, 1), Tooltip("Share by which each bite raises its max health and damage.")] private float strengthPerBite = 0.05f;
    [SerializeField, Range(0, 1), Tooltip("Share of its first size each bite adds.")] private float sizePerBite = 0.02f;
    [SerializeField, Min(1), Tooltip("How many times its first size it grows to at most.")] private float mostSize = 1.5f;

    private Vector3 fullSize;
    private Collider hitbox;
    private AIStateHandler brain;
    private BacteriumAbility ability;
    private Vector3 from, to;
    private float thrownAt, lifetime;
    private float strength = 1f;
    private int bites;
    private int lastBiteFrame = -1;

    public override bool Healable => true;
    public override bool Targetable => !Airborne;
    public override float DamageScale => strength;

    /// <summary>Whether it is still on its way: smaller than full size. Every machine sees that.</summary>
    public bool Airborne => transform.localScale.x < fullSize.x * 0.99f;

    /// <summary>Host or offline: throws one from a point (the hand) to another; online, spawns it on every machine.</summary>
    public static void Throw(BacteriumAbility ability, LivingBeing leader, Vector3 from, Vector3 to, ResolvedAbility mods) =>
        Bring<BacteriumStats>(ability.BacteriumPrefab, from, bacterium => bacterium.SetUp(ability, leader, from, to, mods));

    /// <summary>Host or offline: ends all this being threw.</summary>
    public static void EndThoseOf(LivingBeing leader)
    {
        foreach (BacteriumStats bacterium in living.ToArray())
            if (bacterium.Leader == leader) bacterium.Die();
    }

    public string Info() => $"\nStarts with {hitpoints} health\n{bite.Name}: {bite.TargetEffects.Damage.Value} damage every {bite.Cooldown} seconds, heals it for {lifeSteal * 100f:0}% of that"
        + $"\nEach bite: {strengthPerBite * 100f:0}% more health and damage";

    private void SetUp(BacteriumAbility ability, LivingBeing leader, Vector3 from, Vector3 to, ResolvedAbility mods)
    {
        this.ability = ability;
        this.from = from;
        this.to = to;
        Leader = leader;
        thrownAt = Time.time;
        lifetime = mods.DurationOf(ability.Duration);
        float biteDamage = bite.TargetEffects.Damage.Value;
        strength = (biteDamage + mods.Damage) / biteDamage;

        SetName("Bacterium");
        // As strong as its thrower's affinity makes the thrower's own abilities, but never weaker than listed.
        Element element = bite.ElementTypes[0];
        SetAffinity(element, Mathf.Max(BalanceSettings_SO.Current.AffinityForFullElementalDamage, leader.GetAffinity(element)));
        SetAttribute(AttributeType.MaxHitpoints, hitpoints);
        SetAttribute(AttributeType.CurrentHitpoints, hitpoints);
        SetBaseRegeneration(AttributeType.CurrentHitpoints, 0f);
        ((CreatureAbilityHandler)abilityHandler).ReplaceAbilities(new() { bite }, new() { (0, bite) });

        brain.SetAsleep(true);
        transform.localScale = fullSize * HandSize;
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(to - from, Vector3.up) + leader.transform.forward * 0.01f);
    }

    protected override void Awake()
    {
        base.Awake();
        fullSize = transform.localScale;
        hitbox = GetComponent<Collider>();
        brain = GetComponent<AIStateHandler>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        living.Add(this);
        CombatStatHandler.HitDealt += Ate;
    }

    protected override void OnDisable()
    {
        CombatStatHandler.HitDealt -= Ate;
        living.Remove(this);
        base.OnDisable();
    }

    protected override void Update()
    {
        base.Update();
        if (ability != null && !Dead) Fly();
        if (hitbox.enabled == Airborne) // it took off or landed
        {
            hitbox.enabled = !Airborne;
            if (!Airborne) AbilityVfx.Area(bite, transform.position, 2f);
        }
    }

    // Host or offline, until it has landed.
    private void Fly()
    {
        float flown = (Time.time - thrownAt) / ability.FlightSeconds;
        if (flown < 1f)
        {
            transform.position = Vector3.Lerp(from, to, flown) + Vector3.up * (4f * ability.ArcHeight * flown * (1f - flown));
            transform.localScale = fullSize * Mathf.Lerp(HandSize, 0.98f, flown);
            return;
        }
        ability = null;
        transform.localScale = fullSize;
        transform.position = to;
        brain.SetAsleep(false);
        brain.Teleport(to);
        ExpiresAt = Time.time + lifetime;
    }

    // Host or offline.
    private void Ate(LivingBeing attacker, LivingBeing target, float amount)
    {
        if (attacker != this || amount <= 0f || Dead) return;
        if (lastBiteFrame != Time.frameCount) // one bite that hits several counts once
        {
            lastBiteFrame = Time.frameCount;
            bites++;
            strength *= 1f + strengthPerBite;
            float gained = GetAttribute(AttributeType.MaxHitpoints) * strengthPerBite;
            SetAttribute(AttributeType.MaxHitpoints, GetAttribute(AttributeType.MaxHitpoints) + gained);
            CombatStatHandler.Restore(this, AttributeType.CurrentHitpoints, gained);
            transform.localScale = fullSize * Mathf.Min(mostSize, 1f + bites * sizePerBite);
        }
        CombatStatHandler.Restore(this, AttributeType.CurrentHitpoints, amount * lifeSteal);
    }
}
