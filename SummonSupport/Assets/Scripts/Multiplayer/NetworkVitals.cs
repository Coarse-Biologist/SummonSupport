using System;
using Unity.Netcode;

public struct NetworkVitals : INetworkSerializeByMemcpy
{
    public float current;
    public float max;
    public float overshield;
    public bool dead;

    public bool SameAs(NetworkVitals other) => current == other.current && max == other.max && overshield == other.overshield && dead == other.dead;
}

/// <summary>A player's power as the host has it, and the last of the player's casts the host has charged for.</summary>
public struct NetworkPower : INetworkSerializeByMemcpy
{
    public float current;
    public float max;
    public uint lastHandledCastSequence;

    public bool SameAs(NetworkPower other) => current == other.current && max == other.max && lastHandledCastSequence == other.lastHandledCastSequence;
}

/// <summary>
/// The totals of a player's temporary changes (buffs, debuffs, slows, Formulas) as the host has them. Effects on players
/// are applied on the host only, so the owner mirrors these to show the right maximums and to move at the right speed.
/// </summary>
public struct NetworkModifierTotals : INetworkSerializeByMemcpy
{
    /// <summary>The fixed amounts (StatModifiers.Sum).</summary>
    public NetworkStatTotals amounts;
    /// <summary>The percentages, as shares (StatModifiers.Percent).</summary>
    public NetworkStatTotals percents;

    public static NetworkModifierTotals Read(StatModifiers modifiers) => new()
    {
        amounts = NetworkStatTotals.Read(modifiers.Sum),
        percents = NetworkStatTotals.Read(modifiers.Percent),
    };

    public bool SameAs(NetworkModifierTotals other) => amounts.SameAs(other.amounts) && percents.SameAs(other.percents);
}

/// <summary>One number for each stat of a player that its owner mirrors from the host.</summary>
public struct NetworkStatTotals : INetworkSerializeByMemcpy
{
    public float maxHitpoints;
    public float maxPower;
    public float weight;
    public float attackSpeed;
    public float movementSpeed;
    public float dashBoost;
    public float dashDuration;
    public float dashCooldown;

    /// <summary>The stats that are mirrored.</summary>
    public static readonly StatKey[] Keys =
    {
        StatKey.Attribute(AttributeType.MaxHitpoints), StatKey.Attribute(AttributeType.MaxPower),
        StatKey.Movement(MovementAttributes.Weight), StatKey.Movement(MovementAttributes.AttackSpeed),
        StatKey.Movement(MovementAttributes.MovementSpeed), StatKey.Movement(MovementAttributes.DashBoost),
        StatKey.Movement(MovementAttributes.DashDuration), StatKey.Movement(MovementAttributes.DashCooldown),
    };

    /// <summary>The number of the stat at this place in <see cref="Keys"/>.</summary>
    public float this[int index] => index switch
    {
        0 => maxHitpoints,
        1 => maxPower,
        2 => weight,
        3 => attackSpeed,
        4 => movementSpeed,
        5 => dashBoost,
        6 => dashDuration,
        7 => dashCooldown,
        _ => 0f,
    };

    public static NetworkStatTotals Read(Func<StatKey, float> total) => new()
    {
        maxHitpoints = total(Keys[0]),
        maxPower = total(Keys[1]),
        weight = total(Keys[2]),
        attackSpeed = total(Keys[3]),
        movementSpeed = total(Keys[4]),
        dashBoost = total(Keys[5]),
        dashDuration = total(Keys[6]),
        dashCooldown = total(Keys[7]),
    };

    public bool SameAs(NetworkStatTotals other)
    {
        for (int i = 0; i < Keys.Length; i++)
            if (this[i] != other[i]) return false;
        return true;
    }
}
