/// <summary>How one being stands towards another, from the first one's point of view.</summary>
public enum Relation
{
    Self,
    Ally,
    Hostile,
}

/// <summary>
/// The one place that decides who is on whose side. Abilities (Ability.CanAffect), AI target selection and AI
/// ability choice all ask this, so charm and madness work the same everywhere.
///
/// There are two sides: the players' side (players, minions and guards) and the enemies. On top of that:
/// - a mad being treats every other being as hostile (but never itself);
/// - a charmed being has swapped sides: it attacks its usual allies and helps its usual enemies.
/// Both need several stacks to take hold (StatusEffectHandler.InEffect).
/// </summary>
public static class Relationships
{
    public static bool IsPlayerSide(CharacterTag tag) => tag != CharacterTag.Enemy;

    public static Relation Between(LivingBeing self, LivingBeing other)
    {
        if (self == other) return Relation.Self;

        StatusEffectHandler statusEffects = self.SE_Handler != null ? self.SE_Handler : self.GetComponent<StatusEffectHandler>();
        if (statusEffects != null && statusEffects.InEffect(StatusEffectType.Madness)) return Relation.Hostile;

        bool sameSide = IsPlayerSide(self.CharacterTag) == IsPlayerSide(other.CharacterTag);
        if (statusEffects != null && statusEffects.InEffect(StatusEffectType.Charmed)) sameSide = !sameSide;
        return sameSide ? Relation.Ally : Relation.Hostile;
    }

    /// <summary>The usual relation between two kinds of being, without status effects.</summary>
    public static Relation Between(CharacterTag self, CharacterTag other)
    {
        return IsPlayerSide(self) == IsPlayerSide(other) ? Relation.Ally : Relation.Hostile;
    }
}
