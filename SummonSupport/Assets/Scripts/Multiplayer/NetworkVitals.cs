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
/// The totals of a player's temporary changes (buffs, debuffs, slows) as the host has them. Effects on players are
/// applied on the host only, so the owner mirrors these to show the right maximums and to move at the right speed.
/// </summary>
public struct NetworkModifierTotals : INetworkSerializeByMemcpy
{
    public float maxHitpoints;
    public float maxPower;
    public float weight;
    public float attackSpeed;
    public float movementSpeed;
    public float dashBoost;
    public float dashDuration;
    public float dashCooldown;

    public static readonly MovementAttributes[] Movement =
    {
        MovementAttributes.Weight, MovementAttributes.AttackSpeed, MovementAttributes.MovementSpeed,
        MovementAttributes.DashBoost, MovementAttributes.DashDuration, MovementAttributes.DashCooldown,
    };

    public float GetMovement(MovementAttributes attribute) => attribute switch
    {
        MovementAttributes.Weight => weight,
        MovementAttributes.AttackSpeed => attackSpeed,
        MovementAttributes.MovementSpeed => movementSpeed,
        MovementAttributes.DashBoost => dashBoost,
        MovementAttributes.DashDuration => dashDuration,
        MovementAttributes.DashCooldown => dashCooldown,
        _ => 0f,
    };

    public static NetworkModifierTotals Read(StatModifiers modifiers) => new()
    {
        maxHitpoints = modifiers.Sum(StatKey.Attribute(AttributeType.MaxHitpoints)),
        maxPower = modifiers.Sum(StatKey.Attribute(AttributeType.MaxPower)),
        weight = modifiers.Sum(StatKey.Movement(MovementAttributes.Weight)),
        attackSpeed = modifiers.Sum(StatKey.Movement(MovementAttributes.AttackSpeed)),
        movementSpeed = modifiers.Sum(StatKey.Movement(MovementAttributes.MovementSpeed)),
        dashBoost = modifiers.Sum(StatKey.Movement(MovementAttributes.DashBoost)),
        dashDuration = modifiers.Sum(StatKey.Movement(MovementAttributes.DashDuration)),
        dashCooldown = modifiers.Sum(StatKey.Movement(MovementAttributes.DashCooldown)),
    };

    public bool SameAs(NetworkModifierTotals other) =>
        maxHitpoints == other.maxHitpoints && maxPower == other.maxPower && weight == other.weight && attackSpeed == other.attackSpeed
        && movementSpeed == other.movementSpeed && dashBoost == other.dashBoost && dashDuration == other.dashDuration && dashCooldown == other.dashCooldown;
}
