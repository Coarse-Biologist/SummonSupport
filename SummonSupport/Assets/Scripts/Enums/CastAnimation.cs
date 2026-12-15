/// <summary>The animation a caster plays when it casts an ability (see AbilityHandler.PlayCastAnimation).</summary>
public enum CastAnimation
{
    None,
    /// <summary>Thrown with alternating hands, so quick casts read as a flurry.</summary>
    AlternatingHands,
    /// <summary>A two-handed heave (turrets, conjured objects).</summary>
    Throw,
    BuffStart,
    /// <summary>The buff pose, held on the upper-body layer for two seconds.</summary>
    BuffHold,
    Sprint,
}
