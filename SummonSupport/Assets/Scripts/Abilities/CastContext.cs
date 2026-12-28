using System;
using UnityEngine;

/// <summary>
/// Who casts an ability and which way. Every machine replays a cast with the same values; where the cast is aimed
/// comes from the caster's AbilityHandler.GetAim.
/// </summary>
public readonly struct CastContext
{
    public readonly LivingBeing Caster;
    public readonly Quaternion Rotation;
    /// <summary>
    /// Null, or what waits for the caster to get where the ability takes it (a combo that moves first, then casts).
    /// Abilities that move the caster over time (teleports, charges) raise it once, when the movement is over, with the
    /// point to aim at from there.
    /// </summary>
    public readonly Action<Vector3> Arrived;

    public CastContext(LivingBeing caster, Quaternion rotation, Action<Vector3> arrived = null)
    {
        Caster = caster;
        Rotation = rotation;
        Arrived = arrived;
    }

    /// <summary>A cast without an aim of its own (set off by something else): the way the caster faces.</summary>
    public CastContext(LivingBeing caster) : this(caster, caster.transform.rotation) { }
}
