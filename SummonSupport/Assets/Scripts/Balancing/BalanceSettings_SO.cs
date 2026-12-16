using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every number that sets the game's balance and isn't a property of one creature or ability: crafting, knowledge,
/// loot, how creatures scale with their level, and how affinity scales damage. One asset,
/// Assets/Resources/BalanceSettings, read by the game and by the balance report (SummonSupport/Balance menu).
/// Creatures' and abilities' own numbers stay on their prefabs and ability assets.
/// </summary>
[CreateAssetMenu(fileName = ResourceName, menuName = "SummonSupport/Balance Settings")]
public class BalanceSettings_SO : ScriptableObject
{
    public const string ResourceName = "BalanceSettings";

    private static BalanceSettings_SO current;

    /// <summary>The project's balance settings (Resources/BalanceSettings), or the defaults below if there is no such asset.</summary>
    public static BalanceSettings_SO Current
    {
        get
        {
            if (current != null) return current;
            current = Resources.Load<BalanceSettings_SO>(ResourceName);
            if (current == null)
            {
                Debug.LogWarning($"[Balance] No Resources/{ResourceName} asset; using the default balance values.");
                current = CreateInstance<BalanceSettings_SO>();
            }
            return current;
        }
    }

    #region Crafting minions
    [Header("Crafting minions")]
    [Tooltip("Max hitpoints a crafted minion gains per point of Organ Mass put into it (before tool bonuses).")]
    [SerializeField, Min(0)] private float healthPerOrganMass = 1f;

    [Tooltip("Scalar for affecting the effciency of affinity gain from player knowledge. .01 means that knowledge 0 knowledge gives 0% efficiency, 100 gives 100%, and 200 knowledge doubles affinity gain. ")]
    [SerializeField, Min(0)] private float knowledgeToAffinity = .01f;


    [Tooltip("Max power a creature needs for each ability slot: 100 means 1 slot at 100 max power, 2 at 200. " +
             "Each Core Power point crafted into a minion adds 1 max power. Tools lower this (see Tool bonus).")]
    [SerializeField, Min(1)] private int powerPerAbilitySlot = 100;

    [Tooltip("Tools can never lower the power per ability slot below this.")]
    [SerializeField, Min(1)] private int minPowerPerAbilitySlot = 25;

    [Tooltip("Core Power a crafted minion needs for +1 health regeneration per tick.")]
    [SerializeField, Min(1)] private int corePowerPerHealthRegen = 100;

    [Tooltip("Share of what crafting added to a minion that recycling it gives back as crafting potential (0.2 = 20%).")]
    [SerializeField, Range(0, 1)] private float recycleReturnShare = 0.2f;

    [Tooltip("Each alchemy tool known improves crafting by this much: more potential per ingredient, more knowledge, " +
             "more health per organ, more given back by recycling and fewer power per ability slot. 0.05 = +5% per tool.")]
    [SerializeField, Min(0)] private float toolBonusPerTool = 0.05f;

    [Tooltip("Affinity above which a crafted minion counts as an elemental: named after and coloured by its element.")]
    [SerializeField, Min(0)] private int elementalMinionAffinity = 50;

    [Tooltip("Base affinity a creature needs in an ability's element to slot it (unless it was crafted knowing it). " +
             "Abilities without an element need none.")]
    [SerializeField, Min(0)] private int affinityToSlotElement = 50;

    [Tooltip("A minion becomes a Greater Minion when its max hitpoints + max power + strongest affinity reach this: it " +
             "takes the Greater body of its ElementalVisualLibrary and grows by Greater Minion Scale.")]
    [SerializeField, Min(0)] private int greaterMinionThreshold = 500;

    [Tooltip("How much bigger a Greater Minion is than a small one (2 = twice the size), on top of its body scale.")]
    [SerializeField, Min(0.1f)] private float greaterMinionScale = 2f;
    #endregion

    #region Knowledge
    [Header("Knowledge")]
    [Tooltip("Knowledge each of a craft's elements gains per point of crafting potential used, of any kind (0.03 = 3 per 100).")]
    [SerializeField, Min(0)] private float craftingKnowledgeRate = 0.03f;

    [Tooltip("Knowledge of a defeated creature's element gained on a lucky defeat. " +
             "The chance in % equals the creature's affinity in that element (times the loot chance scale).")]
    [SerializeField, Min(0)] private int knowledgePerLuckyDefeat = 1;
    #endregion

    #region Loot
    [Header("Loot")]
    [Tooltip("Multiplies every drop chance. Ether and lucky-knowledge chances are the creature's strongest affinity in %, " +
             "organ chance its max HP in %, core chance its max power in %.")]
    [SerializeField, Min(0)] private float lootChanceScale = 1f;

    [Tooltip("What each kind of loot is worth when picked up: crafting potential (organs give Organ Mass, cores Core Power, " +
             "ethers Ether Density) and, for ethers, knowledge of the ether's element.")]
    [SerializeField]
    private List<LootValue> lootValues = new()
    {
        new(AlchemyLoot.WretchedOrgans, 2, 0), new(AlchemyLoot.FunctionalOrgans, 4, 0), new(AlchemyLoot.HulkingOrgans, 8, 0),
        new(AlchemyLoot.WeakCore, 1, 0), new(AlchemyLoot.SolidCore, 2, 0), new(AlchemyLoot.PowerfulCore, 4, 0), new(AlchemyLoot.HulkingCore, 6, 0),
        new(AlchemyLoot.FaintEther, 5, 1), new(AlchemyLoot.PureEther, 10, 1), new(AlchemyLoot.IntenseEther, 20, 2)
    };

    [Tooltip("A defeated creature drops Pure Ether instead of Faint Ether when its strongest affinity is above this.")]
    [SerializeField, Min(0)] private float pureEtherAboveAffinity = 100;
    [Tooltip("A defeated creature drops Intense Ether when its strongest affinity is above this.")]
    [SerializeField, Min(0)] private float intenseEtherAboveAffinity = 150;

    [Tooltip("A creature drops no organs unless its max HP is above this; above it, Wretched Organs.")]
    [SerializeField, Min(0)] private float wretchedOrgansAboveHP = 0;
    [Tooltip("Functional Organs above this max HP.")]
    [SerializeField, Min(0)] private float functionalOrgansAboveHP = 100;
    [Tooltip("Hulking Organs above this max HP.")]
    [SerializeField, Min(0)] private float hulkingOrgansAboveHP = 150;

    [Tooltip("A dropped core's kind comes from a roll of 0 to this (exclusive) plus the creature's max power " +
             "(times the loot chance scale), compared with the thresholds below.")]
    [SerializeField, Min(1)] private int coreRollRange = 120;
    [Tooltip("Core roll needed for a Weak Core; below it no core drops.")]
    [SerializeField] private int weakCoreRoll = 50;
    [Tooltip("Core roll needed for a Solid Core.")]
    [SerializeField] private int solidCoreRoll = 80;
    [Tooltip("Core roll needed for a Powerful Core.")]
    [SerializeField] private int powerfulCoreRoll = 120;
    [Tooltip("Core roll needed for a Hulking Core.")]
    [SerializeField] private int hulkingCoreRoll = 160;
    #endregion

    #region Creatures
    [Header("Spawned creatures")]
    [Tooltip("Chance in % that a spawned creature is level 0, 1, 2 or 3, for each difficulty. Each row should add up to 100. " +
             "The same chances, rolled again, add 0 to 3 extra creatures to each wave.")]
    [SerializeField]
    private List<LevelChances> levelChances = new()
    {
        new(Difficulty.Novice, 90, 4, 3, 3),
        new(Difficulty.Apprentice, 80, 10, 5, 5),
        new(Difficulty.Journeyman, 70, 10, 10, 10),
        new(Difficulty.Master, 60, 10, 10, 20),
        new(Difficulty.Legend, 50, 15, 10, 25)
    };

    [Tooltip("Multiplied by Round number to increase spawns by round.")]
    [SerializeField, Min(.01f)] private float spawnRampScalar = .2f;


    [Tooltip("A creature of level L (1 to 3) has its prefab's max HP times this times L. Level 0 keeps the prefab's.")]
    [SerializeField, Min(0)] private float hitpointsScalePerLevel = 1.25f;
    [Tooltip("A creature of level L (1 to 3) has its prefab's max power times this times L.")]
    [SerializeField, Min(0)] private float powerScalePerLevel = 1.5f;
    [Tooltip("A creature of level L gains its prefab's regeneration times this times L (times the spawn point's strength).")]
    [SerializeField, Min(0)] private float regenerationScalePerLevel = 1.5f;
    [Tooltip("Affinity in its element a creature gains per level (times the spawn point's strength). " +
             "Affinity also sets its ether and lucky-knowledge drop chances, its resistance to that element, and above 40 how hard its elemental attacks hit.")]
    [SerializeField, Min(0)] private float affinityPerLevel = 15f;
    [Tooltip("Resistance to its physical type (the spawn point's preferred physical, e.g. Slashing) a creature gains per level " +
             "(times the spawn point's strength). Each point takes 1% off hits of that type; minions' basic attacks are Slashing.")]
    [SerializeField, Min(0)] private float physicalResistancePerLevel = 5f;
    [Tooltip("Spawned creatures of level 2 and 3 get extra random abilities of their element. When on, those are only abilities " +
             "the party could learn by now: Core Power cost at most 'bench core per player level' x (the players' average level + " +
             "the creature's level - 1). So a level-1 party meets elites with balls and slashes, not meteors. When off, any ability of the element.")]
    [SerializeField] private bool scaleEnemyAbilitiesWithPartyLevel = true;
    [Tooltip("Affinity in its element a creature spawned with an element has at every level, level 0 included " +
             "(times the spawn point's strength).")]
    [SerializeField, Min(0)] private float baseElementAffinity = 10f;
    #endregion

    #region Combat
    [Header("Combat: elemental damage")]
    [Tooltip("Caster affinity at which an elemental ability deals its full listed damage. Damage scales with " +
             "affinity / this, so twice this affinity deals double damage. Physical (element-less) abilities don't scale.")]
    [SerializeField, Min(1)] private float affinityForFullElementalDamage = 100f;
    [Tooltip("Elemental abilities never deal less than this share of their damage, however low the caster's affinity. " +
             "Low on purpose: elements make up for it with range, area, status effects and healing allies of that element.")]
    [SerializeField, Range(0, 1)] private float minElementalDamageScale = 0.4f;

    [Header("Combat: overshield")]
    [Tooltip("An overshield resists each physical type with this share of its caster's physical resistance (1: as well as the caster).")]
    [SerializeField, Min(0)] private float overshieldResistanceShare = 1f;
    #endregion

    #region Ability strength and cost
    [Header("Ability strength and cost (AbilityStrength)")]
    [Tooltip("Power an ability should cost per point of strength (strength: the damage plus healing one cast does, with the " +
             "bonuses below). 0.4 keeps Slash (50 damage) at its cost of 20. Beams: per second held.")]
    [SerializeField, Min(0)] private float powerPerStrength = 0.4f;
    [Tooltip("No ability that does anything costs less than this.")]
    [SerializeField, Min(0)] private float minimumAbilityCost = 1f;
    [Tooltip("How many beings an area ability (aura, trap, meteor, round melee, piercing or splitting projectile) is assumed to reach per cast.")]
    [SerializeField, Min(1)] private float assumedTargetsInArea = 2f;
    [Tooltip("Abilities that reach farther than this (metres) count as ranged.")]
    [SerializeField, Min(0)] private float meleeRange = 6f;
    [Tooltip("Strength multiplier for ranged abilities: hitting from safety is worth more.")]
    [SerializeField, Min(0)] private float rangedStrengthMultiplier = 1.25f;
    [Tooltip("What a point of healing is worth against a point of damage.")]
    [SerializeField, Min(0)] private float healStrengthMultiplier = 1f;
    [Tooltip("Strength added for each status effect or attribute change an ability applies (e.g. slowed, burning, +armor).")]
    [SerializeField, Min(0)] private float strengthPerEffect = 10f;
    [Tooltip("Seconds per tick for damage and healing over time (creatures and minions regenerate once a second).")]
    [SerializeField, Min(0.05f)] private float overTimeTickSeconds = 1f;
    [Tooltip("Fastest an ability is assumed to be cast, in seconds, however short its cooldown (the creature AI tries once a second).")]
    [SerializeField, Min(0.05f)] private float fastestCastSeconds = 1f;
    [Tooltip("Seconds a being is assumed to stay inside an aura, trap or other area. Its burns, heals over time and other " +
             "lasting effects only run while the being is inside, so they are rated for this long (at most the area's duration).")]
    [SerializeField, Min(0)] private float secondsInsideArea = 2f;
    #endregion

    #region Abilities
    [Header("Learning abilities at the alchemy bench")]
    [Tooltip("The bench offers abilities whose Core Power cost is at most this times the player's level.")]
    [SerializeField, Min(1)] private int benchCorePerPlayerLevel = 100;
    [Tooltip("An ability's Core Power cost to learn is (cooldown + 1) x (cost + 1), times this for beams.")]
    [SerializeField, Min(1)] private int beamLearnCostMultiplier = 4;
    [Tooltip("Suggestion only (ability_strength.csv, SuggestedLearnCost), not yet what the bench charges: Core Power to learn " +
             "an ability per point of its strength (times the beam multiplier above for beams). 2 puts Slash (strength 50) at 100, level 1.")]
    [SerializeField, Min(0)] private float learnCorePerStrength = 2f;
    #endregion

    #region Combined abilities
    [Header("Combined abilities (Combine at the alchemy bench)")]
    [Tooltip("Core Power to combine two abilities into one: (learn cost of the first + learn cost of the second) x this. " +
             "The learn cost is the one the bench charges to concoct each ability on its own.")]
    [SerializeField, Min(0)] private float combinedCostScalar = 1.5f;
    [Tooltip("Power one cast of a combined ability costs: (cast cost of the first + cast cost of the second, each after mods) x this.")]
    [SerializeField, Min(0)] private float combinedCastScalar = 1f;
    #endregion

    #region World: elemental rooms and storms
    [Header("World: elemental rooms")]
    [Tooltip("Affinity in a locked door's element that a player needs to open it (the elemental rooms at the ends of the paths).")]
    [SerializeField, Min(0)] private int elementalDoorAffinity = 50;
    [Tooltip("Loot drops (ether, organs, cores of the room's element) an elemental room's chest gives.")]
    [SerializeField, Min(0)] private int roomLootDrops = 3;
    [Tooltip("The affinity a room chest's drops are rolled at (as if dropped by a creature this strong in the room's element).")]
    [SerializeField, Min(0)] private float roomLootAffinity = 100f;
    [Tooltip("The hitpoints and power a room chest's drops are rolled at (organ and core tiers).")]
    [SerializeField, Min(0)] private float roomLootStrength = 120f;
    [Tooltip("Random upgrades (as bought at the bench with skill points) each player gets from a room chest.")]
    [SerializeField, Min(0)] private int roomUpgrades = 1;
    [Tooltip("Random ability mods each player gets from a room chest, on one of their own abilities.")]
    [SerializeField, Min(0)] private int roomAbilityMods = 1;
    [Tooltip("Alchemy tools each player not yet owning them gets from a room chest.")]
    [SerializeField, Min(0)] private int roomTools = 1;

    [Header("World: storms")]
    [Tooltip("Seconds before a village's first storm marches.")]
    [SerializeField, Min(0)] private float firstStormDelay = 60f;
    [Tooltip("Seconds between clearing a storm and the next one marching.")]
    [SerializeField, Min(0)] private float stormCountdown = 30f;
    [SerializeField, Min(1)] private int stormWaves = 3;
    [Tooltip("Creatures per wave of a storm, before the difficulty adds some.")]
    [SerializeField, Min(1)] private int stormCreaturesPerWave = 4;
    [SerializeField, Min(1)] private int stormSecondsPerWave = 15;
    [Tooltip("Extra directions storms march from at once, for each player beyond the first (rounded down).")]
    [SerializeField, Min(0)] private float stormDirectionsPerExtraPlayer = 0f;
    [Tooltip("Extra directions storms march from at once, for each difficulty step above Novice (rounded down).")]
    [SerializeField, Min(0)] private float stormDirectionsPerDifficulty = 0f;
    #endregion

    #region Village: guards
    [Header("Village: guards")]
    [Tooltip("Guards posted where each of a village's paths leaves it, side by side.")]
    [SerializeField, Min(0)] private int guardsPerPath = 1;
    [Tooltip("Guards posted around a village's centre.")]
    [SerializeField, Min(0)] private int guardsAtCenter = 2;
    [Tooltip("How far from the centre the posts at the paths stand, as a share of the village's radius (1: on its edge).")]
    [SerializeField, Range(0.2f, 1f)] private float guardPostInset = 0.8f;
    [Tooltip("How far from the centre the posts around the centre stand, as a share of the village's radius.")]
    [SerializeField, Range(0f, 1f)] private float guardCenterSpread = 0.3f;
    [Tooltip("Metres between guards posted side by side at the same path.")]
    [SerializeField, Min(0.5f)] private float guardSpacing = 2.5f;

    [Tooltip("A guard's max hitpoints at level 0 (the first village).")]
    [SerializeField, Min(1)] private float guardHitpoints = 250f;
    [Tooltip("A guard's max power at level 0. Power pays for its abilities and sets its ability slots (Power Per Ability Slot).")]
    [SerializeField, Min(0)] private float guardPower = 150f;
    [Tooltip("Hitpoints a guard regenerates per regeneration tick, at level 0.")]
    [SerializeField, Min(0)] private float guardHealthRegeneration = 1f;
    [Tooltip("Power a guard regenerates per regeneration tick, at level 0.")]
    [SerializeField, Min(0)] private float guardPowerRegeneration = 2f;
    [Tooltip("A guard's resistance to every physical type (slashing, piercing, bludgeoning): each point takes 1% off hits of that type.")]
    [SerializeField, Min(0)] private float guardPhysicalResistance = 10f;
    [Tooltip("A guard's movement speed, in metres per second.")]
    [SerializeField, Min(0.1f)] private float guardMoveSpeed = 6f;
    [Tooltip("The guards of village k (counting from 0) are of level k x this, rounded down, and are made stronger like spawned " +
             "creatures of that level (Hitpoints / Power / Regeneration Scale Per Level).")]
    [SerializeField, Min(0)] private float guardLevelsPerVillage = 1f;

    [Tooltip("How far a guard sees hostiles, in metres.")]
    [SerializeField, Min(1)] private int guardDetectionRadius = 25;
    [Tooltip("A guard keeping watch fights hostiles inside its village and up to this far beyond its edge; it never chases them " +
             "down the paths. A guard going with a player fights anything near, as minions do.")]
    [SerializeField, Min(0)] private float guardDefenceMargin = 8f;
    [Tooltip("How far from its post a guard keeping watch wanders while its village is safe, in metres (0: it stands at its post).")]
    [SerializeField, Min(0)] private float guardPatrolRadius = 6f;
    [Tooltip("Seconds a patrolling guard waits at each spot, at least.")]
    [SerializeField, Min(0)] private float guardPatrolPauseMin = 3f;
    [Tooltip("Seconds a patrolling guard waits at each spot, at most.")]
    [SerializeField, Min(0)] private float guardPatrolPauseMax = 8f;
    [Tooltip("A downed guard gets back up on its own once its village has been safe for this many seconds " +
             "(0: only a player or a minion can resurrect it).")]
    [SerializeField, Min(0)] private float guardRecoverySeconds = 30f;
    [Tooltip("Share of its max hitpoints a guard gets back up with, resurrected or recovered.")]
    [SerializeField, Range(0.05f, 1f)] private float guardRecoveryHitpoints = 0.5f;
    #endregion

    #region Village: villagers
    [Header("Village: villagers and their houses")]
    [Tooltip("Cottages around each village's clearing. Fewer are built where there is no room for them (paths, gates, guard posts and buildings already standing take room first); the log says so.")]
    [SerializeField, Min(0)] private int housesPerVillage = 6;
    [Tooltip("Villagers living in each cottage, so a village has Houses Per Village x this many.")]
    [SerializeField, Min(0)] private int villagersPerHouse = 2;
    [Tooltip("How close to the centre cottages may stand, as a share of the village's radius. They stand as far out as they fit (where a village has the most room), and move in no further than this.")]
    [SerializeField, Range(0.2f, 0.95f)] private float houseRingInset = 0.45f;
    [Tooltip("Least gap between a cottage and anything else (paths, gateways, guard posts, buildings, other cottages), in metres.")]
    [SerializeField, Min(0)] private float houseClearance = 2f;

    [Tooltip("A cottage's own hitpoints, at level 0 (the first village), behind its door's: when they are gone too, it collapses into a ruin.")]
    [SerializeField, Min(1)] private float houseHitpoints = 800f;
    [Tooltip("A cottage's door's hitpoints, at level 0. Enemies break the door first; the villagers hiding inside then run out.")]
    [SerializeField, Min(1)] private float houseDoorHitpoints = 200f;
    [Tooltip("A cottage's resistance to every physical type (slashing, piercing, bludgeoning): each point takes 1% off hits of that type.")]
    [SerializeField, Min(0)] private float housePhysicalResistance = 25f;
    [Tooltip("The cottages of village k (counting from 0) are of level k x this, rounded down; their hitpoints grow per level as creatures' do (Hitpoints Scale Per Level).")]
    [SerializeField, Min(0)] private float houseLevelsPerVillage = 1f;
    [Tooltip("How likely an enemy is to pick a cottage with villagers hiding in it as its target, against a player at the same distance (1: as likely).")]
    [SerializeField, Min(0)] private float shelterTargetWeight = 2f;
    [Tooltip("How likely an enemy is to pick an empty cottage as its target, against a player at the same distance (0: never).")]
    [SerializeField, Min(0)] private float emptyHouseTargetWeight = 0.2f;

    [Tooltip("A villager's max hitpoints at level 0 (the first village).")]
    [SerializeField, Min(1)] private float villagerHitpoints = 60f;
    [Tooltip("Hitpoints a villager regenerates per regeneration tick, at level 0.")]
    [SerializeField, Min(0)] private float villagerHealthRegeneration = 0.5f;
    [Tooltip("The villagers of village k (counting from 0) are of level k x this, rounded down; their hitpoints grow per level as creatures' do.")]
    [SerializeField, Min(0)] private float villagerLevelsPerVillage = 1f;
    [Tooltip("How likely an enemy is to pick a villager as its target, against a player at the same distance (1: as likely).")]
    [SerializeField, Min(0)] private float villagerTargetWeight = 1f;
    [Tooltip("A villager's speed going about the village, in metres per second.")]
    [SerializeField, Min(0.1f)] private float villagerWalkSpeed = 2.5f;
    [Tooltip("A villager's speed running from enemies, in metres per second.")]
    [SerializeField, Min(0.1f)] private float villagerFleeSpeed = 6.5f;
    [Tooltip("A villager who sees a hostile this close (in metres) runs, even while the village is not under attack.")]
    [SerializeField, Min(1)] private int villagerFearRadius = 14;
    [Tooltip("How far from its cottage's door a villager wanders while the village is safe, in metres.")]
    [SerializeField, Min(0)] private float villagerWanderRadius = 7f;
    [Tooltip("Seconds a villager lingers at each spot, at least.")]
    [SerializeField, Min(0)] private float villagerWanderPauseMin = 4f;
    [Tooltip("Seconds a villager lingers at each spot, at most.")]
    [SerializeField, Min(0)] private float villagerWanderPauseMax = 12f;
    [Tooltip("When the village comes under attack, each villager starts running for shelter within this many seconds (each at its own moment).")]
    [SerializeField, Min(0)] private float villagerHideDelay = 2f;
    [Tooltip("Seconds a hiding villager waits, at least, once the village is safe and no hostile is in sight, before coming out.")]
    [SerializeField, Min(0)] private float villagerComeOutDelayMin = 4f;
    [Tooltip("Seconds a hiding villager waits, at most, once the village is safe and no hostile is in sight, before coming out.")]
    [SerializeField, Min(0)] private float villagerComeOutDelayMax = 12f;
    [Tooltip("How far a villager with no cottage left to hide in runs from the nearest hostile at a time, in metres.")]
    [SerializeField, Min(1)] private float villagerFleeDistance = 12f;
    [Tooltip("Seconds a dead villager lies where it fell before it is gone. Only a player with the skill for it could resurrect it meanwhile (a skill still to come).")]
    [SerializeField, Min(0)] private float villagerCorpseSeconds = 60f;
    [Tooltip("Share of its max hitpoints a villager gets back up with, once players can resurrect villagers.")]
    [SerializeField, Range(0.05f, 1f)] private float villagerResurrectHitpoints = 0.5f;
    #endregion

    #region Bosses
    [Header("Bosses: stats")]
    [Tooltip("A boss's max hitpoints at level 0 (the first village), fought by one player.")]
    [SerializeField, Min(1)] private float bossHitpoints = 4000f;
    [Tooltip("Share of its hitpoints a boss gains for each player beyond the first, counted when its fight starts (0.6: a party of 3 faces 2.2 times the hitpoints).")]
    [SerializeField, Min(0)] private float bossHitpointsPerExtraPlayer = 0.6f;
    [Tooltip("A boss's max power at level 0. Power pays for its abilities.")]
    [SerializeField, Min(0)] private float bossPower = 1500f;
    [Tooltip("Hitpoints a boss regenerates per regeneration tick, at level 0.")]
    [SerializeField, Min(0)] private float bossHealthRegeneration = 0f;
    [Tooltip("Power a boss regenerates per regeneration tick, at level 0.")]
    [SerializeField, Min(0)] private float bossPowerRegeneration = 15f;
    [Tooltip("A boss's resistance to every physical type (slashing, piercing, bludgeoning): each point takes 1% off hits of that type.")]
    [SerializeField, Min(0)] private float bossPhysicalResistance = 20f;
    [Tooltip("A boss's affinity in its own element. Above 100 it thrives on it: hits of its element heal it, and so do pools of it (Pool Heal Per Second).")]
    [SerializeField, Range(0, LivingBeing.MaxAffinity)] private float bossElementAffinity = 150f;
    [Tooltip("A boss's movement speed at its first stage, in metres per second; each stage scales it (Boss Stages).")]
    [SerializeField, Min(0.1f)] private float bossMoveSpeed = 4.5f;
    [Tooltip("The boss of village k (counting from 0) is of level k x this, rounded down, and is made stronger like spawned creatures of that level are (Hitpoints Scale Per Level and the others).")]
    [SerializeField, Min(0)] private float bossLevelsPerVillage = 1f;
    [Tooltip("How far a boss sees hostiles, in metres. It only fights what is inside its arena (Boss Arena Margin).")]
    [SerializeField, Min(1)] private int bossDetectionRadius = 30;

    [Header("Bosses: the fight")]
    [Tooltip("A boss fights hostiles inside its arena and up to this far beyond its edge, in metres; it never leaves the arena.")]
    [SerializeField, Min(0)] private float bossArenaMargin = 3f;
    [Tooltip("Once no hostile has been in its arena for this many seconds, the fight is over: the boss heals fully and starts again from its first stage.")]
    [SerializeField, Min(1)] private float bossResetSeconds = 10f;
    [Tooltip("One row per boss stage, the first stage first. A boss uses as many stages as it has rows (its Boss asset says what it does in each).")]
    [SerializeField] private List<BossStageBalance> bossStages = new()
    {
        new BossStageBalance(1f, 1f, 1.3f, 0),
        new BossStageBalance(0.66f, 1.15f, 1f, 3),
        new BossStageBalance(0.33f, 1.35f, 0.75f, 4),
    };

    [Header("Bosses: strafing (stages whose movement is Strafe)")]
    [Tooltip("How far round its target a strafing boss steps at a time, in degrees.")]
    [SerializeField, Range(5f, 120f)] private float strafeStepDegrees = 45f;
    [Tooltip("How far from its target a strafing boss circles, as a share of its chosen ability's reach.")]
    [SerializeField, Range(0.2f, 1f)] private float strafeRangeShare = 0.7f;
    [Tooltip("The least distance a strafing boss circles its target at, in metres.")]
    [SerializeField, Min(1f)] private float strafeMinDistance = 5f;
    [Tooltip("Seconds a strafing boss keeps circling one way, at least, before it may turn round.")]
    [SerializeField, Min(0.5f)] private float strafeSwitchSecondsMin = 2f;
    [Tooltip("Seconds a strafing boss keeps circling one way, at most.")]
    [SerializeField, Min(0.5f)] private float strafeSwitchSecondsMax = 5f;

    [Header("Bosses: dodging (stages that dodge)")]
    [Tooltip("How often a dodging boss looks for projectiles and telegraphed attacks coming at it, in seconds.")]
    [SerializeField, Range(0.05f, 1f)] private float dodgeCheckInterval = 0.15f;
    [Tooltip("Chance (0 to 1) that a boss dodges a threat it sees.")]
    [SerializeField, Range(0f, 1f)] private float dodgeChance = 0.6f;
    [Tooltip("Seconds between dodges, at least.")]
    [SerializeField, Min(0)] private float dodgeCooldown = 3f;
    [Tooltip("How far a boss sidesteps, in metres.")]
    [SerializeField, Min(0.5f)] private float dodgeDistance = 5f;
    [Tooltip("How much faster than it walks a boss moves while sidestepping.")]
    [SerializeField, Min(1f)] private float dodgeSpeedScale = 2.5f;
    [Tooltip("How long a sidestep lasts, in seconds.")]
    [SerializeField, Min(0.1f)] private float dodgeSeconds = 0.6f;
    [Tooltip("A projectile counts as coming at the boss if it would pass within the boss's body, plus this many metres, within Dodge Look Ahead seconds.")]
    [SerializeField, Min(0)] private float dodgeMargin = 0.75f;
    [Tooltip("How far ahead a boss sees where projectiles are going, in seconds.")]
    [SerializeField, Min(0.1f)] private float dodgeLookAhead = 0.8f;

    [Header("Bosses: healing in pools")]
    [Tooltip("Share of its max hitpoints any being that thrives on a pool's element (affinity over 100) regains per second standing in it. Pools hurt everyone else (Biome Pool Damage Per Second).")]
    [SerializeField, Range(0f, 0.2f)] private float poolHealPerSecond = 0.03f;
    [Tooltip("A boss whose stage heals in pools goes to a pool of its element once its hitpoints fall below this share.")]
    [SerializeField, Range(0f, 1f)] private float bossPoolHealBelow = 0.45f;
    [Tooltip("It stays in the pool until its hitpoints are back up to this share.")]
    [SerializeField, Range(0f, 1f)] private float bossPoolHealUntil = 0.7f;
    [Tooltip("Seconds it keeps fighting after it leaves a pool before it may go to one again.")]
    [SerializeField, Min(0)] private float bossPoolHealCooldown = 30f;
    [Tooltip("Seconds it spends getting to a pool and healing in it at most; then it fights again, healed or not.")]
    [SerializeField, Min(1)] private float bossPoolHealGiveUp = 12f;

    [Header("Bosses: summons and rewards")]
    [Tooltip("How far around a boss its summoned creatures appear, in metres.")]
    [SerializeField, Min(0)] private float bossSummonRadius = 6f;
    [Tooltip("How strong summoned creatures are: multiplies the affinity, resistance and regeneration they get for their level, as Creature Strength Scalar does at spawn points.")]
    [SerializeField, Min(0)] private float bossSummonStrength = 1f;
    [Tooltip("Loot drops a defeated boss leaves (an ordinary enemy leaves one).")]
    [SerializeField, Min(1)] private int bossLootDrops = 8;
    #endregion

    #region Accessors
    public float HealthPerOrganMass => healthPerOrganMass;
    public float KnowledgeToAffinity => knowledgeToAffinity;
    public int PowerPerAbilitySlot => powerPerAbilitySlot;
    public int MinPowerPerAbilitySlot => minPowerPerAbilitySlot;
    public int CorePowerPerHealthRegen => corePowerPerHealthRegen;
    public float RecycleReturnShare => recycleReturnShare;
    public float ToolBonusPerTool => toolBonusPerTool;
    public int ElementalMinionAffinity => elementalMinionAffinity;
    public int AffinityToSlotElement => affinityToSlotElement;
    public int GreaterMinionThreshold => greaterMinionThreshold;
    public float GreaterMinionScale => greaterMinionScale;

    public float CraftingKnowledgeRate => craftingKnowledgeRate;
    public int KnowledgePerLuckyDefeat => knowledgePerLuckyDefeat;

    public float LootChanceScale => lootChanceScale;
    public float PureEtherAboveAffinity => pureEtherAboveAffinity;
    public float IntenseEtherAboveAffinity => intenseEtherAboveAffinity;
    public float WretchedOrgansAboveHP => wretchedOrgansAboveHP;
    public float FunctionalOrgansAboveHP => functionalOrgansAboveHP;
    public float HulkingOrgansAboveHP => hulkingOrgansAboveHP;
    public int CoreRollRange => coreRollRange;
    public int WeakCoreRoll => weakCoreRoll;
    public int SolidCoreRoll => solidCoreRoll;
    public int PowerfulCoreRoll => powerfulCoreRoll;
    public int HulkingCoreRoll => hulkingCoreRoll;
    public float SpawnRampScalar => spawnRampScalar;
    public float HitpointsScalePerLevel => hitpointsScalePerLevel;
    public float PowerScalePerLevel => powerScalePerLevel;
    public float RegenerationScalePerLevel => regenerationScalePerLevel;
    public float AffinityPerLevel => affinityPerLevel;
    public float PhysicalResistancePerLevel => physicalResistancePerLevel;
    public float BaseElementAffinity => baseElementAffinity;
    public bool ScaleEnemyAbilitiesWithPartyLevel => scaleEnemyAbilitiesWithPartyLevel;

    public float AffinityForFullElementalDamage => affinityForFullElementalDamage;
    public float MinElementalDamageScale => minElementalDamageScale;
    public float OvershieldResistanceShare => overshieldResistanceShare;

    public float PowerPerStrength => powerPerStrength;
    public float MinimumAbilityCost => minimumAbilityCost;
    public float AssumedTargetsInArea => assumedTargetsInArea;
    public float MeleeRange => meleeRange;
    public float RangedStrengthMultiplier => rangedStrengthMultiplier;
    public float HealStrengthMultiplier => healStrengthMultiplier;
    public float StrengthPerEffect => strengthPerEffect;
    public float OverTimeTickSeconds => overTimeTickSeconds;
    public float FastestCastSeconds => fastestCastSeconds;
    public float SecondsInsideArea => secondsInsideArea;

    public int BenchCorePerPlayerLevel => benchCorePerPlayerLevel;
    public int BeamLearnCostMultiplier => beamLearnCostMultiplier;
    public float LearnCorePerStrength => learnCorePerStrength;

    public float CombinedCostScalar => combinedCostScalar;
    public float CombinedCastScalar => combinedCastScalar;

    public int ElementalDoorAffinity => elementalDoorAffinity;
    public int RoomLootDrops => roomLootDrops;
    public float RoomLootAffinity => roomLootAffinity;
    public float RoomLootStrength => roomLootStrength;
    public int RoomUpgrades => roomUpgrades;
    public int RoomAbilityMods => roomAbilityMods;
    public int RoomTools => roomTools;
    public float FirstStormDelay => firstStormDelay;
    public float StormCountdown => stormCountdown;
    public int StormWaves => stormWaves;
    public int StormCreaturesPerWave => stormCreaturesPerWave;
    public int StormSecondsPerWave => stormSecondsPerWave;

    public int GuardsPerPath => guardsPerPath;
    public int GuardsAtCenter => guardsAtCenter;
    public float GuardPostInset => guardPostInset;
    public float GuardCenterSpread => guardCenterSpread;
    public float GuardSpacing => guardSpacing;
    public float GuardHitpoints => guardHitpoints;
    public float GuardPower => guardPower;
    public float GuardHealthRegeneration => guardHealthRegeneration;
    public float GuardPowerRegeneration => guardPowerRegeneration;
    public float GuardPhysicalResistance => guardPhysicalResistance;
    public float GuardMoveSpeed => guardMoveSpeed;
    public int GuardDetectionRadius => guardDetectionRadius;
    public float GuardDefenceMargin => guardDefenceMargin;
    public float GuardPatrolRadius => guardPatrolRadius;
    public float GuardRecoverySeconds => guardRecoverySeconds;
    public float GuardRecoveryHitpoints => guardRecoveryHitpoints;

    /// <summary>The level of a village's guards (village 0 is the first).</summary>
    public int GuardLevel(int villageIndex) => Mathf.FloorToInt(villageIndex * guardLevelsPerVillage);

    /// <summary>A random pause for a patrolling guard, in seconds.</summary>
    public float GuardPatrolPause() => UnityEngine.Random.Range(guardPatrolPauseMin, Mathf.Max(guardPatrolPauseMin, guardPatrolPauseMax));

    public int HousesPerVillage => housesPerVillage;
    public int VillagersPerHouse => villagersPerHouse;
    public float HouseRingInset => houseRingInset;
    public float HouseClearance => houseClearance;
    public float HouseHitpoints => houseHitpoints;
    public float HouseDoorHitpoints => houseDoorHitpoints;
    public float HousePhysicalResistance => housePhysicalResistance;
    public float ShelterTargetWeight => shelterTargetWeight;
    public float EmptyHouseTargetWeight => emptyHouseTargetWeight;
    public float VillagerHitpoints => villagerHitpoints;
    public float VillagerHealthRegeneration => villagerHealthRegeneration;
    public float VillagerTargetWeight => villagerTargetWeight;
    public float VillagerWalkSpeed => villagerWalkSpeed;
    public float VillagerFleeSpeed => villagerFleeSpeed;
    public int VillagerFearRadius => villagerFearRadius;
    public float VillagerWanderRadius => villagerWanderRadius;
    public float VillagerHideDelay => villagerHideDelay;
    public float VillagerFleeDistance => villagerFleeDistance;
    public float VillagerCorpseSeconds => villagerCorpseSeconds;
    public float VillagerResurrectHitpoints => villagerResurrectHitpoints;

    /// <summary>The level of a village's cottages (village 0 is the first).</summary>
    public int HouseLevel(int villageIndex) => Mathf.FloorToInt(villageIndex * houseLevelsPerVillage);

    /// <summary>The level of a village's villagers (village 0 is the first).</summary>
    public int VillagerLevel(int villageIndex) => Mathf.FloorToInt(villageIndex * villagerLevelsPerVillage);

    /// <summary>The share of a cottage's hitpoints that are its door's: the door breaks once the cottage has lost that share.</summary>
    public float HouseDoorShare => houseDoorHitpoints / (houseHitpoints + houseDoorHitpoints);

    /// <summary>A random pause for a wandering villager, in seconds.</summary>
    public float VillagerWanderPause() => UnityEngine.Random.Range(villagerWanderPauseMin, Mathf.Max(villagerWanderPauseMin, villagerWanderPauseMax));

    /// <summary>A random wait before a hiding villager comes out, in seconds.</summary>
    public float VillagerComeOutDelay() => UnityEngine.Random.Range(villagerComeOutDelayMin, Mathf.Max(villagerComeOutDelayMin, villagerComeOutDelayMax));

    public float BossHitpointsPerExtraPlayer => bossHitpointsPerExtraPlayer;
    public float BossPower => bossPower;
    public float BossHealthRegeneration => bossHealthRegeneration;
    public float BossPowerRegeneration => bossPowerRegeneration;
    public float BossPhysicalResistance => bossPhysicalResistance;
    public float BossElementAffinity => bossElementAffinity;
    public float BossMoveSpeed => bossMoveSpeed;
    public int BossDetectionRadius => bossDetectionRadius;
    public float BossArenaMargin => bossArenaMargin;
    public float BossResetSeconds => bossResetSeconds;
    public IReadOnlyList<BossStageBalance> BossStages => bossStages;
    public float StrafeStepDegrees => strafeStepDegrees;
    public float StrafeRangeShare => strafeRangeShare;
    public float StrafeMinDistance => strafeMinDistance;
    public float DodgeCheckInterval => dodgeCheckInterval;
    public float DodgeChance => dodgeChance;
    public float DodgeCooldown => dodgeCooldown;
    public float DodgeDistance => dodgeDistance;
    public float DodgeSpeedScale => dodgeSpeedScale;
    public float DodgeSeconds => dodgeSeconds;
    public float DodgeMargin => dodgeMargin;
    public float DodgeLookAhead => dodgeLookAhead;
    public float PoolHealPerSecond => poolHealPerSecond;
    public float BossPoolHealBelow => bossPoolHealBelow;
    public float BossPoolHealUntil => bossPoolHealUntil;
    public float BossPoolHealCooldown => bossPoolHealCooldown;
    public float BossPoolHealGiveUp => bossPoolHealGiveUp;
    public float BossSummonRadius => bossSummonRadius;
    public float BossSummonStrength => bossSummonStrength;
    public int BossLootDrops => bossLootDrops;

    /// <summary>The level of a village's boss (village 0 is the first).</summary>
    public int BossLevel(int villageIndex) => Mathf.FloorToInt(villageIndex * bossLevelsPerVillage);

    /// <summary>A boss's max hitpoints at a level, for a party of <paramref name="players"/>.</summary>
    public float BossHitpoints(int level, int players) =>
        EnemySpawnHandler.ScaledMaxHitpoints(bossHitpoints, level) * (1f + bossHitpointsPerExtraPlayer * Mathf.Max(0, players - 1));

    /// <summary>A random time a strafing boss keeps circling one way, in seconds.</summary>
    public float StrafeSwitchSeconds() => UnityEngine.Random.Range(strafeSwitchSecondsMin, Mathf.Max(strafeSwitchSecondsMin, strafeSwitchSecondsMax));

    /// <summary>How many directions a village's storms march from at once.</summary>
    public int StormDirectionsAtOnce(int players, Difficulty difficulty) =>
        1 + Mathf.FloorToInt(Mathf.Max(0, players - 1) * stormDirectionsPerExtraPlayer + (int)difficulty * stormDirectionsPerDifficulty);

    /// <summary>Crafting potential an ingredient is worth (before tool bonuses); 0 if it isn't listed.</summary>
    public int PotentialValue(AlchemyLoot loot) => FindLoot(loot)?.Potential ?? 0;

    /// <summary>Knowledge picking up the loot gives (before tool bonuses); 0 if none.</summary>
    public int KnowledgeOnPickup(AlchemyLoot loot) => FindLoot(loot)?.KnowledgeOnPickup ?? 0;

    /// <summary>The creature level (0 to 3) a roll of 0 to 99 gives at a difficulty.</summary>
    public int CreatureLevelForRoll(Difficulty difficulty, int roll)
    {
        LevelChances chances = levelChances.Find(c => c.Difficulty == difficulty) ?? levelChances[0];
        int cumulative = 0;
        for (int level = 0; level <= 3; level++)
        {
            cumulative += chances.ChanceOf(level);
            if (roll < cumulative) return level;
        }
        return 0;
    }

    private LootValue FindLoot(AlchemyLoot loot) => lootValues.Find(v => v.Loot == loot);
    #endregion

    private void OnValidate()
    {
        foreach (LevelChances chances in levelChances)
        {
            int total = chances.ChanceOf(0) + chances.ChanceOf(1) + chances.ChanceOf(2) + chances.ChanceOf(3);
            if (total != 100) Debug.LogWarning($"[Balance] {chances.Difficulty} level chances add up to {total}, not 100.", this);
        }
        for (int i = 1; i < bossStages.Count; i++)
            if (bossStages[i].StartsBelowHealth >= bossStages[i - 1].StartsBelowHealth)
                Debug.LogWarning($"[Balance] Boss stage {i + 1} starts below {bossStages[i].StartsBelowHealth:P0} hitpoints, not below stage {i}'s {bossStages[i - 1].StartsBelowHealth:P0}: each stage must start lower than the one before.", this);
        bossPoolHealUntil = Mathf.Max(bossPoolHealUntil, bossPoolHealBelow);
    }

    /// <summary>The numbers of one boss stage (BalanceSettings_SO.BossStages); what the boss does in it is on its Boss asset.</summary>
    [Serializable]
    public class BossStageBalance
    {
        [Tooltip("The stage starts once the boss's hitpoints fall below this share of its max (the first stage's is ignored: the fight starts in it).")]
        [SerializeField, Range(0f, 1f)] private float startsBelowHealth;
        [Tooltip("Multiplies the boss's movement speed (Boss Move Speed) in this stage.")]
        [SerializeField, Min(0.1f)] private float moveSpeedScale = 1f;
        [Tooltip("Seconds between the boss's attacks in this stage.")]
        [SerializeField, Min(0.1f)] private float attackInterval = 1f;
        [Tooltip("Creatures the boss summons as the stage starts, if its Boss asset says the stage summons (the difficulty can add a few, as at storms).")]
        [SerializeField, Min(0)] private int summons;

        public BossStageBalance(float startsBelowHealth, float moveSpeedScale, float attackInterval, int summons)
        {
            this.startsBelowHealth = startsBelowHealth;
            this.moveSpeedScale = moveSpeedScale;
            this.attackInterval = attackInterval;
            this.summons = summons;
        }

        public float StartsBelowHealth => startsBelowHealth;
        public float MoveSpeedScale => moveSpeedScale;
        public float AttackInterval => attackInterval;
        public int Summons => summons;
    }

    [Serializable]
    public class LootValue
    {
        [SerializeField] private AlchemyLoot loot;
        [Tooltip("Crafting potential gained when picked up.")]
        [SerializeField, Min(0)] private int potential;
        [Tooltip("Knowledge of the loot's element gained when picked up (ethers).")]
        [SerializeField, Min(0)] private int knowledgeOnPickup;

        public LootValue(AlchemyLoot loot, int potential, int knowledgeOnPickup)
        {
            this.loot = loot;
            this.potential = potential;
            this.knowledgeOnPickup = knowledgeOnPickup;
        }

        public AlchemyLoot Loot => loot;
        public int Potential => potential;
        public int KnowledgeOnPickup => knowledgeOnPickup;
    }

    [Serializable]
    public class LevelChances
    {
        [SerializeField] private Difficulty difficulty;
        [SerializeField, Range(0, 100)] private int level0;
        [SerializeField, Range(0, 100)] private int level1;
        [SerializeField, Range(0, 100)] private int level2;
        [SerializeField, Range(0, 100)] private int level3;

        public LevelChances(Difficulty difficulty, int level0, int level1, int level2, int level3)
        {
            this.difficulty = difficulty;
            this.level0 = level0;
            this.level1 = level1;
            this.level2 = level2;
            this.level3 = level3;
        }

        public Difficulty Difficulty => difficulty;


        public int ChanceOf(int level) => level switch { 0 => level0, 1 => level1, 2 => level2, 3 => level3, _ => 0 };
    }
}
