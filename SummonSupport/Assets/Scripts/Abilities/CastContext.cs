using UnityEngine;

/// <summary>
/// Who casts an ability and which way. Every machine replays a cast with the same values; where the cast is aimed
/// comes from the caster's AbilityHandler.GetAim.
/// </summary>
public readonly struct CastContext
{
    public readonly LivingBeing Caster;
    public readonly Quaternion Rotation;

    public CastContext(LivingBeing caster, Quaternion rotation)
    {
        Caster = caster;
        Rotation = rotation;
    }

    /// <summary>A cast without an aim of its own (set off by something else): the way the caster faces.</summary>
    public CastContext(LivingBeing caster) : this(caster, caster.transform.rotation) { }
}
