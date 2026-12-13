using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A turret placed by a TurretAbility: a stationary being on the players' side (CharacterTag Guard on the prefab) that
/// shoots its ability (see TurretAI) until its time is up or it is destroyed.
///
/// The host (or single player) sets it up from its caster when placing it: the caster's max hitpoints and affinities
/// (so its elemental damage scales like the caster's), and the time it stands. Clients get its hitpoints and look
/// through NetworkCreature, and see its shots as replayed casts.
/// </summary>
public class TurretStats : LivingBeing
{
    /// <summary>The ability it shoots. Set on the machine that placed it (the host online), which is the one that shoots.</summary>
    public TurretAbility Ability { get; private set; }
    /// <summary>Seconds between shots, with the caster's speed mod.</summary>
    public float FireInterval { get; private set; } = 1f;

    private float expiresAt = float.MaxValue;

    /// <summary>Turns the head and kicks the barrel when it shoots; may be missing on a turret without moving parts.</summary>
    public TurretAimRig AimRig { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        AimRig = GetComponent<TurretAimRig>();
    }

    /// <summary>Host side, before the turret is spawned: takes its stats from the caster that placed it.</summary>
    public void Setup(LivingBeing caster, TurretAbility ability, ResolvedAbility mods)
    {
        Ability = ability;
        SetName($"{(string.IsNullOrEmpty(ability.Name) ? ability.name : ability.Name)} ({caster.Name})");

        foreach (Element element in Affinities.Keys)
        {
            SetAffinity(element, caster.GetAffinityValue(element));
        }

        float hitpoints = caster.GetAttribute(AttributeType.MaxHitpoints);
        SetAttribute(AttributeType.MaxHitpoints, hitpoints);
        SetAttribute(AttributeType.CurrentHitpoints, hitpoints);

        FireInterval = ability.GetFireInterval(mods);
        expiresAt = Time.time + ability.GetTurretDuration(mods);
    }

    protected override void Update()
    {
        base.Update();
        if (!Dead && NetworkSession.IsAuthority && Time.time >= expiresAt) Die();
    }

    /// <summary>Ends the turret, on the host (or single player); online, its despawn removes it everywhere.</summary>
    public override void Die()
    {
        if (Dead) return;
        Dead = true;
        abilityHandler.StopAllToggledAbilities();
        if (!NetworkSession.IsAuthority) return;

        if (TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned) networkObject.Despawn(destroy: true);
        else Destroy(gameObject);
    }

    public override void HandleUIAttrDisplay(AttributeType attributeType, float newValue)
    {
        switch (attributeType)
        {
            case AttributeType.CurrentHitpoints:
                resourceBarInterface?.SetHealthBarValue(GetAttribute(attributeType));
                break;
            case AttributeType.CurrentPower:
                resourceBarInterface?.SetPowerBarValue(GetAttribute(attributeType));
                break;
            case AttributeType.MaxHitpoints:
                resourceBarInterface?.SetHealthBarMaxValue(GetAttribute(attributeType));
                break;
            case AttributeType.MaxPower:
                resourceBarInterface?.SetPowerBarMaxValue(GetAttribute(attributeType));
                break;
        }
    }
}
