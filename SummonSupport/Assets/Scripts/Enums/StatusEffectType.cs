// What each effect does. Which abilities the bench offers it for is its asset's Element and Category (StatusEffects).
// Saved as numbers (StatusEffects assets, BalanceSettings' per-effect arrays): add new effects at the end.
public enum StatusEffectType
{
    None,
    KnockBack, //Earth
    Stun, //what casting does to the electrified and those near them: a moment without moving or casting
    Confused, //
    Charmed, //Psychic: with enough stacks swaps sides
    Madness, //Fungus: with enough stacks attacks everyone
    Tangled, //Plant: rooted to the spot, where nothing moves it; can still attack
    AttackAnimation,
    Overheated, // heat
    Chilled, //cold slows, and with enough stacks freezes solid until it thaws
    Void, //air pulls the creatures around it together (see VoidWell)
    Slipping, //water slows down Ai movment function call speed
    Poisoned, //poison weakens the damage it deals and slows its thinking
    Lethargic, //bacteria slows down all cooldowns
    Infected, //virus drains hitpoints per stack; enough stacks spread it to nearby allies
    Dissolving, //acid lowers all physical resistences
    Blinded, //light blinds /// works amazingly
    Ionized, //radiation casting an ability causes caster damage /// sorted but not sufficiently tested
    Electrified, //electricity casting shocks the caster and its allies nearby (a short Stun)

    // Buffs (StatusEffectCategory.Buff), which support abilities give.
    Invisible, //light: hostile creatures can't pick it as a target
    RockArmor, //earth: each stack blocks a number of hits
    SuperCooled, //cold: abilities cost less power
    Searing, //heat: may melt hostile projectiles, burns melee attackers
    Slippery, //water: dashes last longer

    // Brood spawns (StatusEffectCategory.BroodSpawn), one per element: stacks that hatch elemental eggs around the
    // creature into small minions of the element, which fight for the players' side (see StatusEffectHandler.AddBroodStack, HatchlingStats).
    PlantBrood,
    FungiBrood,
    AirBrood,
    ElectricityBrood,
    PoisonBrood,
    AcidBrood,
    BacteriaBrood,
    VirusBrood,
    RadiationBrood,
    PsychicBrood,
    ColdBrood,
    EarthBrood,
    HeatBrood,
    LightBrood,
    WaterBrood,
}
//slashing
//piercing
//bludgeoning
