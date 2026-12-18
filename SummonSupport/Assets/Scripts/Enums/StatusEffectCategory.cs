/// <summary>
/// What the alchemy bench sells a status effect as. Each category is bought for an ability on its own, at its own
/// price (balance settings, Status effects), and offered by the ability's element (GameCatalog.StatusEffectsFor).
/// Saved as numbers in StatusEffects assets: add new categories at the end.
/// </summary>
public enum StatusEffectCategory
{
    /// <summary>Not sold at the bench.</summary>
    None,
    /// <summary>On attack abilities: hinders the being hit.</summary>
    Debuff,
    /// <summary>On support abilities: helps the ally it lands on.</summary>
    Buff,
    /// <summary>On any ability: stacks that hatch elemental hatchlings around the being hit (see StatusEffectHandler).</summary>
    BroodSpawn,
}
