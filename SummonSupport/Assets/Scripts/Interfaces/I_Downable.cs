/// <summary>
/// A being that goes down instead of dying for good: players, minions, guards and villagers. Downed (LivingBeing.Die),
/// it lies where it fell with a <see cref="Revivable"/> on it until it is resurrected (see I_Resurrector).
/// </summary>
public interface I_Downable
{
    /// <summary>Brings the being back up. Online the host does it; a client asks the host.</summary>
    void Resurrect();

    /// <summary>Shows on this machine that the being got back up. The host sends the new hitpoints.</summary>
    void ApplyReplicatedResurrection();

    /// <summary>
    /// Whether this resurrector (a player or a minion) can bring the being back. Anyone can, unless the being says
    /// otherwise: a villager needs a skill (VillagerStats).
    /// </summary>
    bool CanBeResurrectedBy(LivingBeing resurrector) => true;
}
