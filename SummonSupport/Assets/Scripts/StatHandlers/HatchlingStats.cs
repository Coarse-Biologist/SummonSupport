using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A small minion hatched from an egg of a brood (e.g. PlantBrood; see StatusEffectHandler). It fights like a
/// minion, with its element's melee ability at HatchlingDamageScale of its damage, and follows the being it hatched for (its leader: the ally a brood buff is
/// on, or whoever put a brood debuff on an enemy), but it takes no commands, cannot be healed, does not regenerate and
/// has no bar on the player's HUD. It lives HatchlingLifetime seconds (balance settings, Status effects) unless it is
/// killed first, and is gone when it dies. It shows its element's whole gradient (ElementalVisualLibrary.TintFully).
///
/// The host (or single player) hatches it and runs it; clients get its hitpoints and element through NetworkCreature
/// (and colour it from that) and see its attacks as replayed casts.
/// </summary>
[RequireComponent(typeof(AIStateHandler))]
public class HatchlingStats : LivingBeing
{
    /// <summary>Host or offline: the being it hatched for, which it follows and protects.</summary>
    public LivingBeing Leader { get; protected set; }

    [SerializeField, Tooltip("Where the element gradients come from (the minion library).")]
    private ElementalVisualLibrary library;

    /// <summary>Host or offline: the game time at which it dies by itself.</summary>
    protected float ExpiresAt { get; set; } = float.MaxValue;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    public override bool Healable => false;

    public override float DamageScale => Balance.HatchlingDamageScale;

    /// <summary>
    /// Host or offline: hatches <paramref name="prefab"/> at <paramref name="position"/> for <paramref name="leader"/>,
    /// as a hatchling of <paramref name="element"/>; online, spawns it on every machine. Null if the prefab can't hatch.
    /// </summary>
    public static HatchlingStats Hatch(GameObject prefab, Vector3 position, LivingBeing leader, Element element) =>
        Bring<HatchlingStats>(prefab, position, hatchling => hatchling.Setup(leader, element));

    /// <summary>Host or offline: makes one and sets it up; online, spawns it on every machine then. Null if the prefab isn't fit for it.</summary>
    protected static T Bring<T>(GameObject prefab, Vector3 position, Action<T> setUp) where T : HatchlingStats
    {
        if (!NetworkSession.IsAuthority || prefab == null) return null;
        Quaternion facing = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        GameObject hatched = Instantiate(prefab, position, facing);
        if (!hatched.TryGetComponent(out T hatchling))
        {
            Destroy(hatched);
            Debug.LogError($"{prefab.name} needs a {typeof(T).Name}.", prefab);
            return null;
        }
        setUp(hatchling);

        if (NetworkSession.IsOnline)
        {
            if (!hatched.TryGetComponent(out NetworkObject networkObject))
            {
                Destroy(hatched);
                Debug.LogError($"{prefab.name} needs a NetworkObject to be spawned online.", prefab);
                return null;
            }
            networkObject.Spawn(destroyWithScene: true);
        }
        return hatchling;
    }

    // Before it spawns, so clients get these numbers and its element with it.
    private void Setup(LivingBeing leader, Element element)
    {
        Leader = leader;
        SetName($"{element} hatchling");

        foreach (Element other in Enum.GetValues(typeof(Element)))
            SetAffinity(other, other == element ? Balance.HatchlingAffinity : 0f);

        float hitpoints = Balance.HatchlingHitpoints;
        SetAttribute(AttributeType.MaxHitpoints, hitpoints);
        SetAttribute(AttributeType.CurrentHitpoints, hitpoints);
        SetBaseRegeneration(AttributeType.CurrentHitpoints, 0f);

        Ability melee = GameCatalog.Current.MeleeAbilityFor(element);
        if (melee == null) melee = GameCatalog.Current.EnemyDefaultAttack;
        if (abilityHandler is CreatureAbilityHandler creatureAbilities && melee != null)
            creatureAbilities.ReplaceAbilities(new() { melee }, new() { (0, melee) });

        ExpiresAt = Time.time + Balance.HatchlingLifetime;
    }

    // Every machine: by now the host has set its element (Setup) and a client has it from NetworkCreature.
    protected override void Start()
    {
        base.Start();
        if (library == null) return;
        Element element = GetHighestAffinity(out float _);
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) library.TintFully(part, element);
    }

    protected override void Update()
    {
        base.Update();
        if (!Dead && NetworkSession.IsAuthority && Time.time >= ExpiresAt) Die();
    }

    /// <summary>Ends the hatchling, on the host (or single player); online, its despawn removes it everywhere.</summary>
    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        abilityHandler.StopAllToggledAbilities();
        if (!NetworkSession.IsAuthority) return;

        if (TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned) networkObject.Despawn(destroy: true);
        else Destroy(gameObject);
    }
}
