// Saved as numbers (StatusEffects assets, BalanceSettings' per-effect arrays): add new effects at the end.
public enum StatusEffectType
{
    None,
    KnockBack, //Earth
    Stun,
    Confused, //
    Charmed, //Psychic
    Madness, //Fungus
    Pulled, //Plant
    AttackAnimation,
    Overheated, // heat
    Chilled, //cold can escalate to frozen
    Whirlwind, //air catches creature in whirlwind/ tornado and carries them away from player
    Slipping, //water slows down Ai movment function call speed
    Poisoned, //poison slows all of the AI state loop
    Lethargic, //bacteria slows down all cooldowns
    Infected, //virus spreads a DOT damage to nearby allies
    Dissolving, //acid lowers all physical resistences
    Blinded, //light blinds /// works amazingly
    Ionized, //radiation casting an ability causes caster damage /// sorted but not sufficiently tested
    Electrified, //electricity casting an ability stuns caster

    // Buffs, which support abilities give (see GameCatalog.StatusEffectTypesFor).
    Invisible, //light: hostile creatures can't pick it as a target
    RockArmor, //earth: each stack blocks a number of hits
    SuperCooled, //cold: abilities cost less power
    Searing, //heat: may melt hostile projectiles, burns melee attackers
    Slippery, //water: dashes last longer

    // Broods: elemental eggs appear around the creature and hatch into small minions of the element (see HatchlingStats).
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
}
//slashing
//piercing
//bludgeoning
