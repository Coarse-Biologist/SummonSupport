/// <summary>
/// The kinds of ability a player learns to craft (AlchemyInventory.CanCraft): each ability class has its own
/// (Ability.Category). The names are what the player reads ("You can now craft Aura abilities.").
/// Saves store the numbers, so they never change.
/// </summary>
public enum AbilityCategory
{
    /// <summary>Not crafted by players: combined abilities (made of two known ones) and bosses' attacks.</summary>
    None = 0,
    Melee = 1,
    Projectile = 2,
    Aura = 3,
    Conjuration = 4,
    Charge = 5,
    Dash = 6,
    Teleport = 7,
    /// <summary>TargetMouseAbility: instantly on whoever is aimed at (Flash Heal).</summary>
    Flash = 8,
    Beam = 9,
    Turret = 10,
}
