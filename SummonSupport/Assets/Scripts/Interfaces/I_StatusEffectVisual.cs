/// <summary>
/// A part of a status effect's visual or death effect (see StatusEffects) that acts on the creature it was spawned for,
/// such as an infection that spreads or an explosion that hurts the creature's allies.
/// </summary>
public interface I_StatusEffectVisual
{
    void Begin(LivingBeing creature);
}
