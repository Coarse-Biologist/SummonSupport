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

    [Tooltip("Each alchemy tool the party has made improves everyone's crafting by this much: more potential per ingredient, more knowledge, " +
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

    [Tooltip("Metres from its player within which a minion picks fights by itself, so it stays where its player can support it. " +
             "It gives up a target that gets farther away. An attack order is carried out anywhere. 0: no limit. A limit keeps minions alive but leaves more of the damage to the guards.")]
    [SerializeField, Min(0)] private float minionFightDistance = 0f;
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

    [Tooltip("Dropped loot this near the player (metres) flies to them, through anything in the way. 0: loot stays where it falls.")]
    [SerializeField, Min(0)] private float lootPullRadius = 6f;
    [Tooltip("Seconds dropped loot lies still before it can be pulled, so the player sees it fall.")]
    [SerializeField, Min(0)] private float lootPullDelay = 0.5f;
    [Tooltip("How fast pulled loot closes in on the player at most (metres per second), on top of the player's own speed away from it.")]
    [SerializeField, Min(0.1f)] private float lootPullSpeed = 12f;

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
    [Tooltip("Experience a defeated creature gives grows by this share of its prefab's for each of its levels: at 1, level 0 gives it once, level 3 four times. Bosses too, by their own level.")]
    [SerializeField, Min(0)] private float xpPerLevel = 1f;
    [Tooltip("Affinity in its element a creature gains per level (times the spawn point's strength). " +
             "Affinity also sets its ether and lucky-knowledge drop chances, its resistance to that element, and above 40 how hard its elemental attacks hit.")]
    [SerializeField, Min(0)] private float affinityPerLevel = 15f;
    [Tooltip("Armor: resistance to every physical type (slashing, piercing, bludgeoning) a spawned creature has at level 0, and " +
             "what it gains per level (both times the spawn point's strength). Each point takes 1% off hits of that type; hits " +
             "without a physical type (balls, beams, auras) ignore it. Dissolving (acid) takes it away.")]
    [SerializeField, Min(0)] private float enemyPhysicalResistance = 25f;
    [SerializeField, Min(0)] private float enemyPhysicalResistancePerLevel = 5f;
    [Tooltip("Resistance to its own physical type (the spawn point's preferred physical, e.g. Slashing) a creature gains per level on top of its armor " +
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
    [Tooltip("Strength added for a teleport to an ally: getting to them, out of danger, is worth something besides what it does " +
             "there. Teleports to enemies are rated by their damage alone.")]
    [SerializeField, Min(0)] private float strengthPerAllyTeleport = 20f;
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
    [Tooltip("Core Power every element's special ability costs to learn (the game catalog's Special Entries).")]
    [SerializeField, Min(0)] private int specialAbilityCost = 100;
    [Tooltip("Knowledge of its element a player needs to learn a special ability. It needs no level and no note.")]
    [SerializeField, Min(0)] private int specialAbilityKnowledge = 100;
    [Tooltip("Suggestion only (ability_strength.csv, SuggestedLearnCost), not yet what the bench charges: Core Power to learn " +
             "an ability per point of its strength (times the beam multiplier above for beams). 2 puts Slash (strength 50) at 100, level 1.")]
    [SerializeField, Min(0)] private float learnCorePerStrength = 2f;
    #endregion

    #region Player upgrades
    [Header("Player upgrades at the alchemy bench")]
    [Tooltip("Skill points each player upgrade costs at the alchemy bench, by LevelRewards entry. 0 means the bench does not sell it.")]
    [SerializeField, Min(0), NamedByEnum(typeof(LevelRewards))] private int[] playerUpgradeCosts = DefaultPlayerUpgradeCosts();

    private static int[] DefaultPlayerUpgradeCosts() => FitToEnum<int>(null, typeof(LevelRewards), DefaultPlayerUpgradeCost);

    private static int DefaultPlayerUpgradeCost(int reward) => (LevelRewards)reward switch
    {
        LevelRewards.MaximumHealth or LevelRewards.MaximumPower or LevelRewards.HealthRegeneration or
        LevelRewards.PowerRegeneration or LevelRewards.ElementalAffinity or LevelRewards.PhysicalResistance => 1,
        LevelRewards.ElementalKnowledge => 2,
        LevelRewards.TotalControlllableMinions => 10,
        _ => 0,
    };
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

    [Header("World: storms")]
    [Tooltip("Seconds before a village's first storm marches.")]
    [SerializeField, Min(0)] private float firstStormDelay = 300f;
    [Tooltip("Seconds between clearing a storm and the next one marching.")]
    [SerializeField, Min(0)] private float stormCountdown = 300f;
    [Tooltip("Seconds left before the next storm once every player has said they are ready at an alchemy bench (\"All ready\").")]
    [SerializeField, Min(0)] private float stormAllReadyCountdown = 5f;
    [Tooltip("Share of their maximum power every player, minion and guard gets back before a storm (1 = 100%). 0: none.")]
    [SerializeField, Range(0, 1)] private float stormPowerRestore = 1f;
    [Tooltip("Seconds left before a storm when they get it back. They also get it when every player has said they are ready.")]
    [SerializeField, Min(0)] private float stormPowerRestoreCountdown = 30f;
    [SerializeField, Min(1)] private int stormWaves = 3;
    [Tooltip("Creatures per wave of a storm, before the difficulty adds some.")]
    [SerializeField, Min(1)] private int stormCreaturesPerWave = 4;
    [Tooltip("Creatures each wave has more than those of the village's storm before it.")]
    [SerializeField, Min(0)] private int stormGrowthPerStorm = 1;
    [Tooltip("Creatures each wave has more for every village before this one.")]
    [SerializeField, Min(0)] private int stormGrowthPerVillage = 1;
    [Tooltip("Creatures the first village's first storm has fewer in each wave, and fewer starting close to the village, for each difficulty from Novice to Legend. One less with each storm after it, so the party can find its feet.")]
    [SerializeField] private int[] stormEase = { 0, 0, 0, 2, 2 };
    [Tooltip("Creatures a storm has besides its waves, that start on its path close to the village as it begins, so the fight starts sooner. All of them march. 0: none.")]
    [SerializeField, Min(0)] private int stormVanguard = 3;
    [Tooltip("How far outside the village's edge those start, in metres along the path (never farther than where the storm gathers).")]
    [SerializeField, Min(0)] private float stormVanguardDistance = 45f;
    [SerializeField, Min(1)] private int stormSecondsPerWave = 15;
    [Tooltip("Extra directions storms march from at once, for each player beyond the first (rounded down).")]
    [SerializeField, Min(0)] private float stormDirectionsPerExtraPlayer = 0f;
    [Tooltip("Extra directions storms march from at once, for each difficulty step above Novice (rounded down).")]
    [SerializeField, Min(0)] private float stormDirectionsPerDifficulty = 0f;
    [Tooltip("Share of each storm wave that stays on its path, roaming along it, instead of marching on the village. A storm is over once those that marched are defeated; those on the path stay until defeated, or until the party leaves the village.")]
    [SerializeField, Range(0, 1)] private float stormPathShare = 0.5f;
    [Tooltip("Creatures that come up from a path's pools and along it once its room's chest is opened, and roam the path, so the way back is not empty (the difficulty adds some). 0: none.")]
    [SerializeField, Min(0)] private int returnTripCreatures = 4;
    [Tooltip("How far along its path a creature roaming it walks on between pauses, at most, in metres.")]
    [SerializeField, Min(1)] private float pathRoamStride = 15f;
    #endregion

    #region Formulas
    [Header("Formulas: offers (each player gets their own)")]
    [Tooltip("How much of an offer each storm, elemental room and boss brings. The player gets one whenever it adds up to 1.")]
    [SerializeField, Min(0), NamedByEnum(typeof(FormulaSource))] private float[] formulaProgress = { 0.25f, 0.5f, 1f };
    [Tooltip("How much of the first offer a new character starts with.")]
    [SerializeField, Range(0, 1)] private float formulaStartingProgress = 0.75f;
    [Tooltip("Cards in an offer, of which the player takes one.")]
    [SerializeField, Min(1)] private int formulaCards = 3;
    [Tooltip("How likely each rarity is beside the others.")]
    [SerializeField, Min(0), NamedByEnum(typeof(FormulaRarity))] private float[] formulaRarityWeights = { 65f, 27f, 8f };
    [Tooltip("Added to the weight of Epic for each offer in a row that had no Epic card.")]
    [SerializeField, Min(0)] private float formulaEpicWeightPerMiss = 3f;
    [Tooltip("How many times likelier Rare and Epic cards are after a boss.")]
    [SerializeField, Min(1)] private float formulaBossRarityScale = 2f;
    [Tooltip("How many times likelier a Formula of the room's element is in an offer from an elemental room.")]
    [SerializeField, Min(0)] private float formulaRoomElementWeight = 3f;
    [Tooltip("The player's affinity in a Formula's element from which it counts as fitting them.")]
    [SerializeField, Min(0)] private int formulaElementAffinity = 30;
    [Tooltip("How many times likelier a Formula of such an element is.")]
    [SerializeField, Min(0)] private float formulaOwnElementWeight = 1.5f;
    [Tooltip("Core power for each card of an offer that is declined, by rarity.")]
    [SerializeField, Min(0), NamedByEnum(typeof(FormulaRarity))] private int[] formulaDeclineCore = { 20, 40, 80 };
    #endregion

    #region Notes: what they teach
    [Header("Notes: chance to teach (each note rolls once per game; the rest are only lore)")]
    [Tooltip("Chance that a note teaches the party a new kind of ability, by where it lies (0.2 = 20%). " +
             "Once the party can craft every kind, it gives an improvement instead.")]
    [SerializeField, Range(0, 1), NamedByEnum(typeof(NotePlaceKind))] private float[] noteAbilityChances = DefaultNoteChances();
    [Tooltip("Chance that a note gives the party an improvement, by where it lies (0.2 = 20%), beside the chance of a kind of ability.")]
    [SerializeField, Range(0, 1), NamedByEnum(typeof(NotePlaceKind))] private float[] noteImprovementChances = DefaultNoteChances();

    [Tooltip("The first village's first note always teaches a kind of ability, whatever its chance, so no party goes far without one.")]
    [SerializeField] private bool firstNoteTeachesAbility = true;

    [Tooltip("Knowledge of its element that each element's note (in its room, or in the village its path leaves from) gives every player, once per game. 0: none.")]
    [SerializeField, Min(0)] private int elementNoteKnowledge = 20;

    private static float[] DefaultNoteChances() => FitToEnum<float>(null, typeof(NotePlaceKind), DefaultNoteChance);
    private static float DefaultNoteChance(int place) => 0.2f;

    [Header("Notes: kinds of ability")]
    [Tooltip("How much rarer notes teach the stronger kinds of ability (projectile, aura, beam...; a kind's strength is the average " +
             "AbilityStrength of the abilities of it the bench teaches, times the beam learn cost multiplier for beams). A kind's " +
             "chance is 1 / strength ^ this: 0 makes every kind equally likely, 1 makes one twice as strong half as likely.")]
    [SerializeField, Range(0, 4)] private float strongCategoryRarity = 0.5f;

    [Header("Notes: improvements")]
    [Tooltip("What one lesson of each improvement gives, in percent (10 = 10% more; two of them, 20%). Skill Points: points for each player. " +
             "Percentages already learned change with this.")]
    [SerializeField, Min(0), NamedByEnum(typeof(PartyImprovement))] private float[] improvementAmounts = DefaultImprovementAmounts();
    [Tooltip("How likely each improvement is beside the others: 2 comes twice as often as 1, 0 never.")]
    [SerializeField, Min(0), NamedByEnum(typeof(PartyImprovement))] private float[] improvementWeights = DefaultImprovementWeights();

    private static float[] DefaultImprovementAmounts() => FitToEnum<float>(null, typeof(PartyImprovement), DefaultImprovementAmount);
    private static float[] DefaultImprovementWeights() => FitToEnum<float>(null, typeof(PartyImprovement), DefaultImprovementWeight);

    private static float DefaultImprovementAmount(int improvement) => (PartyImprovement)improvement switch
    {
        PartyImprovement.None => 0f,
        PartyImprovement.Damage or PartyImprovement.Healing => 5f,
        PartyImprovement.SkillPoints => 1f,
        _ => 10f,
    };

    private static float DefaultImprovementWeight(int improvement) => improvement == (int)PartyImprovement.None ? 0f : 1f;
    #endregion

    #region Village: guards
    [Header("Village: guards")]
    [Tooltip("Weight of the posts where a village's paths leave it, per path: a village's guards (World Shape: Guards Min / Max on the WorldGenerator) are shared between these posts and the centre in the proportion paths x this : Guards At Center.")]
    [SerializeField, Min(0)] private int guardsPerPath = 1;
    [Tooltip("Weight of the posts round a village's centre, against Guards Per Path for each path.")]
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
    [Header("Enemy melee")]
    [Tooltip("Seconds an enemy's melee attack shows its area on the ground before it hits whoever is still in it. 0: it hits at once.")]
    [SerializeField, Min(0)] private float enemyMeleeWindUp = 0.5f;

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
    [Tooltip("A boss's armor at level 0: resistance to every physical type (slashing, piercing, bludgeoning). Keep it above what a level 3 creature has. Each point takes 1% off hits of that type.")]
    [SerializeField, Min(0)] private float bossPhysicalResistance = 45f;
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
    [Tooltip("Times the experience of an ordinary enemy of its level that a defeated boss gives.")]
    [SerializeField, Min(0)] private float bossXpScale = 30f;
    #endregion

    #region Status effects
    [Header("Status effects: all")]
    [Tooltip("Seconds each stack of a status effect lasts. Every application adds a stack that ends on its own.")]
    [SerializeField, NamedByEnum(typeof(StatusEffectType))] private float[] statusEffectDurations = DefaultStatusEffectDurations();
    [Tooltip("Core Power the alchemy bench charges to add a status effect of each category to an ability: a debuff to an attack ability, a buff to a support ability, a brood spawn to either. Each is bought on its own.")]
    [SerializeField, Min(0), NamedByEnum(typeof(StatusEffectCategory))] private int[] statusEffectModCosts = DefaultStatusEffectModCosts();

    [Tooltip("A beam adds the status effects of its ability to the same being at most once per this many seconds, however fast it hits and however many beams it has.")]
    [SerializeField, Min(0)] private float beamStatusEffectSeconds = 1.5f;

    [Tooltip("Seconds the lasting effects (damage or healing over time...) of an ability without a duration of its own stay on whom it hits.")]
    [SerializeField, Min(0)] private float effectSecondsWithoutDuration = 3f;

    [Header("Status effects: debuffs")]
    [Tooltip("Chilled: each stack slows movement and animation by this share.")]
    [SerializeField, Range(0, 1)] private float chillSlowPerStack = 0.2f;
    [Tooltip("Chilled: above this many stacks the creature is frozen solid (cannot move or attack).")]
    [SerializeField, Min(0)] private int chillFreezeAboveStacks = 4;
    [Tooltip("Chilled: seconds a creature stays frozen solid. All its chill then ends at once.")]
    [SerializeField, Min(0)] private float chillFreezeSeconds = 3f;
    [Tooltip("Charmed, mad: stacks it takes before the creature is charmed or mad; fewer do nothing yet. Each new stack renews the duration of those before it. While it is charmed or mad it takes no more, and all end together.")]
    [SerializeField, Min(1)] private int charmStacks = 4;
    [SerializeField, Min(1)] private int madnessStacks = 3;
    [Tooltip("Electrified: each cast shocks the caster and this many of its allies nearest to it, within the radius. How long a shock stuns: the duration of Stun.")]
    [SerializeField, Min(0)] private int shockJumps = 2;
    [SerializeField, Min(0)] private float shockRadius = 6f;
    [Tooltip("Knocked back: metres per stack a creature is thrown, away from the caster, and the seconds the throw takes.")]
    [SerializeField, Min(0)] private float knockBackMetersPerStack = 3f;
    [SerializeField, Min(0.05f)] private float knockBackSeconds = 0.35f;
    [Tooltip("Knocked back: metres a boss is thrown, however many stacks it has.")]
    [SerializeField, Min(0)] private float bossKnockBackMeters = 1f;
    [Tooltip("Dissolving: armor (physical resistance) lost per stack.")]
    [SerializeField, Min(0)] private float dissolvingArmorPerStack = 25f;
    [Tooltip("Slipping: chance per stack, each time a chasing creature steers to its target (twice a second), that it slides on forward instead.")]
    [SerializeField, Range(0, 1)] private float slippingSlideChancePerStack = 0.25f;
    [Tooltip("Blinded: how far off a blinded creature's steps land, at most, from where it means to go.")]
    [SerializeField, Min(0)] private float blindedStrayDistance = 10f;
    [Tooltip("Poisoned: seconds between a poisoned creature's thoughts, by its stacks (the first entry for 1 stack). More stacks than entries use the last.")]
    [SerializeField] private float[] poisonedThinkSeconds = { .9f, 1.3f, 1.6f, 1.9f, 2.2f };
    [Tooltip("Poisoned: share of its damage a poisoned being still deals, by its stacks (the first entry for 1 stack). More stacks than entries use the last.")]
    [SerializeField] private float[] poisonedDamageShare = { .9f, .8f, .7f, .6f, .5f };
    [Tooltip("Lethargic: seconds each stack adds to the cooldown of every ability.")]
    [SerializeField, Min(0)] private float lethargySecondsPerStack = 1f;
    [Tooltip("Ionized: share of its current hitpoints a caster loses per stack each time it casts.")]
    [SerializeField, Range(0, 1)] private float ionizedHitpointsPerStack = 0.05f;
    [Tooltip("Void: radius it pulls the creatures around the one that has it in from, the speed of the pull (metres per second, on top of their own steps), and how close it brings them.")]
    [SerializeField, Min(0)] private float voidRadius = 7f;
    [SerializeField, Min(0)] private float voidPullSpeed = 6f;
    [SerializeField, Min(0)] private float voidCoreRadius = 1.5f;
    [Tooltip("Infected: radius the virus spreads in, how many others one infected creature infects, and hitpoints each stack drains per regeneration tick. It spreads from the stacks its visual needs (the Infected asset), and gives that many.")]
    [SerializeField, Min(0)] private float virusSpreadRadius = 5f;
    [SerializeField, Min(0)] private int virusSpreadVictims = 3;
    [SerializeField, Min(0)] private float virusDrainPerTick = 1f;
    [Tooltip("Overheated: damage the explosion of a creature dying overheated deals to its allies around it (each one's heat affinity lowers it), and its radius.")]
    [SerializeField, Min(0)] private float overheatExplosionDamage = 100f;
    [SerializeField, Min(0)] private float overheatExplosionRadius = 10f;

    [Header("Status effects: buffs")]
    [Tooltip("Rock armor (earth): hits blocked per stack. A blocked hit does nothing to the creature: no damage, damage over time or debuffs.")]
    [SerializeField, Min(0)] private int rockArmorBlocksPerStack = 3;
    [Tooltip("Super-cooled (cold): share taken off the power cost of every ability.")]
    [SerializeField, Range(0, 1)] private float superCooledCostReduction = 0.5f;
    [Tooltip("Searing (heat): chance that a hostile projectile hitting the creature melts without effect.")]
    [SerializeField, Range(0, 1)] private float searingMeltChance = 0.75f;
    [Tooltip("Searing (heat): heat damage a melee attacker takes each time it hits the creature (lowered by the attacker's heat affinity).")]
    [SerializeField, Min(0)] private float searingBurnDamage = 10f;
    [Tooltip("Slippery (water): dashes last this many times as long (so they also go that much farther).")]
    [SerializeField, Min(1)] private float slipperyDashDurationScale = 2f;

    [Header("Status effects: brood spawns (elemental eggs)")]
    [Tooltip("Brood spawn stacks on a being that hatch together: when it has this many, one egg is laid around it and they all end.")]
    [SerializeField, Min(1)] private int broodStacksToHatch = 5;
    [Tooltip("Chance (0 to 1) that a brood spawn stack hatches on its own as it is added: one egg is laid around the being and that stack ends.")]
    [SerializeField, Range(0f, 1f)] private float broodHatchChancePerStack = 0.1f;
    [Tooltip("Seconds an egg takes to hatch into a hatchling.")]
    [SerializeField, Min(0)] private float broodHatchSeconds = 2f;
    [Tooltip("Eggs are laid at most this far from the creature.")]
    [SerializeField, Min(0)] private float broodEggRadius = 2.5f;
    [Tooltip("A being never has more hatchlings fighting for it at once (eggs not hatched yet included); no eggs are laid for it while it has as many.")]
    [SerializeField, Min(0)] private int maxHatchlingsPerLeader = 10;
    [Tooltip("Max hitpoints of a hatchling. Hatchlings cannot be healed and do not regenerate.")]
    [SerializeField, Min(1)] private float hatchlingHitpoints = 50f;
    [Tooltip("Seconds a hatchling lives, unless it is killed first.")]
    [SerializeField, Min(1)] private float hatchlingLifetime = 30f;
    [Tooltip("A hatchling's affinity in its element: how hard its element's melee hits (see Affinity For Full Elemental Damage), how well it resists the element, and its elemental look.")]
    [SerializeField, Min(0)] private float hatchlingAffinity = 100f;
    [Tooltip("Hatchlings deal this share of the damage (and damage over time) of their element's melee ability.")]
    [SerializeField, Min(0)] private float hatchlingDamageScale = 0.5f;

    private static float[] DefaultStatusEffectDurations() => FitToEnum<float>(null, typeof(StatusEffectType), type => DefaultStatusEffectDuration((StatusEffectType)type));

    private static float DefaultStatusEffectDuration(StatusEffectType type) => type switch
    {
        StatusEffectType.None or StatusEffectType.AttackAnimation => 0f,
        // The stronger an effect is while it lasts, the shorter: holding or interrupting creatures least, then
        // weakening them, and the ones that need several stacks longest (charm, madness, chill, slipping).
        StatusEffectType.KnockBack or StatusEffectType.Stun => 1f,
        StatusEffectType.Madness => 12f,
        StatusEffectType.Overheated or StatusEffectType.Blinded or StatusEffectType.Electrified => 6f,
        StatusEffectType.Poisoned or StatusEffectType.Lethargic or StatusEffectType.Infected or StatusEffectType.Dissolving or StatusEffectType.Ionized => 8f,
        StatusEffectType.Charmed or StatusEffectType.Chilled or StatusEffectType.Slipping => 10f,
        StatusEffectType.Invisible => 8f,
        StatusEffectType.RockArmor or StatusEffectType.SuperCooled or StatusEffectType.Searing or StatusEffectType.Slippery => 10f,
        >= StatusEffectType.PlantBrood => 10f,
        _ => 5f,
    };

    // An asset saved before a status effect was added gets that effect's default duration.
    private static int[] DefaultStatusEffectModCosts() => FitToEnum<int>(null, typeof(StatusEffectCategory), DefaultStatusEffectModCost);

    private static int DefaultStatusEffectModCost(int category) => category == (int)StatusEffectCategory.None ? 0 : 200;

    // Arrays indexed by an enum get an entry, at its default, for each value added to the enum since they were saved.
    private void OnEnable()
    {
        statusEffectDurations = FitToEnum(statusEffectDurations, typeof(StatusEffectType), type => DefaultStatusEffectDuration((StatusEffectType)type));
        statusEffectModCosts = FitToEnum(statusEffectModCosts, typeof(StatusEffectCategory), DefaultStatusEffectModCost);
        playerUpgradeCosts = FitToEnum(playerUpgradeCosts, typeof(LevelRewards), DefaultPlayerUpgradeCost);
        noteAbilityChances = FitToEnum(noteAbilityChances, typeof(NotePlaceKind), DefaultNoteChance);
        noteImprovementChances = FitToEnum(noteImprovementChances, typeof(NotePlaceKind), DefaultNoteChance);
        improvementAmounts = FitToEnum(improvementAmounts, typeof(PartyImprovement), DefaultImprovementAmount);
        improvementWeights = FitToEnum(improvementWeights, typeof(PartyImprovement), DefaultImprovementWeight);
    }

    // The array with one entry per value of the enum: missing entries are added at their default (defaultAt(index)).
    private static T[] FitToEnum<T>(T[] values, Type enumType, Func<int, T> defaultAt)
    {
        int count = Enum.GetValues(enumType).Length;
        int saved = values?.Length ?? 0;
        if (saved == count) return values;
        Array.Resize(ref values, count);
        for (int i = saved; i < count; i++) values[i] = defaultAt(i);
        return values;
    }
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
    public float MinionFightDistance => minionFightDistance;

    public float CraftingKnowledgeRate => craftingKnowledgeRate;
    public int KnowledgePerLuckyDefeat => knowledgePerLuckyDefeat;

    public float LootChanceScale => lootChanceScale;
    public float LootPullRadius => lootPullRadius;
    public float LootPullDelay => lootPullDelay;
    public float LootPullSpeed => lootPullSpeed;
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
    /// <summary>Times its prefab's experience that a creature of the level gives when defeated.</summary>
    public float XpScale(int level) => 1f + xpPerLevel * Mathf.Max(0, level);
    public float AffinityPerLevel => affinityPerLevel;
    public float EnemyPhysicalResistance => enemyPhysicalResistance;
    public float EnemyPhysicalResistancePerLevel => enemyPhysicalResistancePerLevel;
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
    public float StrengthPerAllyTeleport => strengthPerAllyTeleport;
    public float OverTimeTickSeconds => overTimeTickSeconds;
    public float FastestCastSeconds => fastestCastSeconds;
    public float SecondsInsideArea => secondsInsideArea;

    public int BenchCorePerPlayerLevel => benchCorePerPlayerLevel;
    public int BeamLearnCostMultiplier => beamLearnCostMultiplier;
    public int SpecialAbilityCost => specialAbilityCost;
    public int SpecialAbilityKnowledge => specialAbilityKnowledge;
    /// <summary>Skill points the bench charges for a player upgrade; 0 if it is not sold there.</summary>
    public int PlayerUpgradeCost(LevelRewards reward) =>
        playerUpgradeCosts != null && (int)reward < playerUpgradeCosts.Length
            ? playerUpgradeCosts[(int)reward]
            : DefaultPlayerUpgradeCost((int)reward);
    public float LearnCorePerStrength => learnCorePerStrength;

    public float CombinedCostScalar => combinedCostScalar;
    public float CombinedCastScalar => combinedCastScalar;

    public int ElementalDoorAffinity => elementalDoorAffinity;
    public int RoomLootDrops => roomLootDrops;
    public float RoomLootAffinity => roomLootAffinity;
    public float RoomLootStrength => roomLootStrength;
    public int RoomUpgrades => roomUpgrades;
    public int RoomAbilityMods => roomAbilityMods;

    /// <summary>How much of an offer of Formulas the source brings.</summary>
    public float FormulaProgress(FormulaSource source) => formulaProgress[(int)source];
    public float FormulaStartingProgress => formulaStartingProgress;
    public int FormulaCards => formulaCards;
    /// <summary>How likely the rarity is beside the others, for a card of an offer.</summary>
    /// <param name="drawsWithoutEpic">Offers in a row before this one that had no Epic card.</param>
    public float FormulaRarityWeight(FormulaRarity rarity, FormulaSource source, int drawsWithoutEpic)
    {
        float weight = formulaRarityWeights[(int)rarity];
        if (rarity == FormulaRarity.Epic) weight += formulaEpicWeightPerMiss * drawsWithoutEpic;
        return rarity != FormulaRarity.Common && source == FormulaSource.Boss ? weight * formulaBossRarityScale : weight;
    }
    public float FormulaRoomElementWeight => formulaRoomElementWeight;
    public int FormulaElementAffinity => formulaElementAffinity;
    public float FormulaOwnElementWeight => formulaOwnElementWeight;
    public int FormulaDeclineCore(FormulaRarity rarity) => formulaDeclineCore[(int)rarity];

    /// <summary>Chance that a note in such a place teaches a kind of ability.</summary>
    public float NoteAbilityChance(NotePlaceKind place) => noteAbilityChances[(int)place];
    /// <summary>Chance that a note in such a place gives an improvement.</summary>
    public float NoteImprovementChance(NotePlaceKind place) => noteImprovementChances[(int)place];
    /// <summary>Knowledge of its element that an element's note gives every player.</summary>
    public int ElementNoteKnowledge => elementNoteKnowledge;
    public bool FirstNoteTeachesAbility => firstNoteTeachesAbility;
    public float StrongCategoryRarity => strongCategoryRarity;
    /// <summary>What one lesson of the improvement gives: percent, or skill points.</summary>
    public float ImprovementAmount(PartyImprovement improvement) => improvementAmounts[(int)improvement];
    public float ImprovementWeight(PartyImprovement improvement) => improvementWeights[(int)improvement];

    public float FirstStormDelay => firstStormDelay;
    public float StormCountdown => stormCountdown;
    public float StormAllReadyCountdown => stormAllReadyCountdown;
    public float StormPowerRestore => stormPowerRestore;
    public float StormPowerRestoreCountdown => stormPowerRestoreCountdown;
    public int StormWaves => stormWaves;
    public int StormCreaturesPerWave => stormCreaturesPerWave;
    public int StormSecondsPerWave => stormSecondsPerWave;
    public int StormVanguard => stormVanguard;
    public float StormVanguardDistance => stormVanguardDistance;
    public float StormPathShare => stormPathShare;
    public int ReturnTripCreatures => returnTripCreatures;
    public float PathRoamStride => pathRoamStride;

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
    public float EnemyMeleeWindUp => enemyMeleeWindUp;
    public float PoolHealPerSecond => poolHealPerSecond;
    public float BossPoolHealBelow => bossPoolHealBelow;
    public float BossPoolHealUntil => bossPoolHealUntil;
    public float BossPoolHealCooldown => bossPoolHealCooldown;
    public float BossPoolHealGiveUp => bossPoolHealGiveUp;
    public float BossSummonRadius => bossSummonRadius;
    public float BossSummonStrength => bossSummonStrength;
    public int BossLootDrops => bossLootDrops;
    public float BossXpScale => bossXpScale;

    /// <summary>The level of a village's boss (village 0 is the first).</summary>
    public int BossLevel(int villageIndex) => Mathf.FloorToInt(villageIndex * bossLevelsPerVillage);

    /// <summary>A boss's max hitpoints at a level, for a party of <paramref name="players"/>.</summary>
    public float BossHitpoints(int level, int players) =>
        EnemySpawnHandler.ScaledMaxHitpoints(bossHitpoints, level) * (1f + bossHitpointsPerExtraPlayer * Mathf.Max(0, players - 1));

    /// <summary>A random time a strafing boss keeps circling one way, in seconds.</summary>
    public float StrafeSwitchSeconds() => UnityEngine.Random.Range(strafeSwitchSecondsMin, Mathf.Max(strafeSwitchSecondsMin, strafeSwitchSecondsMax));

    /// <summary>How many creatures a storm's waves have more than Storm Creatures Per Wave, after so many storms in this village and so many villages.</summary>
    public int StormGrowth(int stormsBefore, int villagesBefore) => stormsBefore * stormGrowthPerStorm + villagesBefore * stormGrowthPerVillage;

    /// <summary>How many creatures fewer each of a storm's waves has, and start close to the village, while the party finds its feet: only in the first village.</summary>
    public int StormEase(Difficulty difficulty, int stormsBefore, int villagesBefore) =>
        villagesBefore > 0 || (int)difficulty >= stormEase.Length ? 0 : Mathf.Max(0, stormEase[(int)difficulty] - stormsBefore);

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

    /// <summary>Seconds one stack of the status effect lasts.</summary>
    public float StatusEffectDuration(StatusEffectType type) =>
        (int)type < statusEffectDurations.Length ? statusEffectDurations[(int)type] : DefaultStatusEffectDuration(type);
    /// <summary>Core power the bench charges to add a status effect of the category to an ability.</summary>
    public int StatusEffectModCost(StatusEffectCategory category) => (int)category < statusEffectModCosts.Length ? statusEffectModCosts[(int)category] : 0;
    public float ChillSlowPerStack => chillSlowPerStack;
    /// <summary>How many stacks of the effect it takes before it does anything.</summary>
    public int StacksToTakeHold(StatusEffectType type) => type switch
    {
        StatusEffectType.Charmed => charmStacks,
        StatusEffectType.Madness => madnessStacks,
        _ => 1,
    };
    public int ChillFreezeAboveStacks => chillFreezeAboveStacks;
    public float ChillFreezeSeconds => chillFreezeSeconds;
    public int ShockJumps => shockJumps;
    public float ShockRadius => shockRadius;
    public float KnockBackMetersPerStack => knockBackMetersPerStack;
    public float KnockBackSeconds => knockBackSeconds;
    public float BossKnockBackMeters => bossKnockBackMeters;
    public float BeamStatusEffectSeconds => beamStatusEffectSeconds;
    public float EffectSecondsWithoutDuration => effectSecondsWithoutDuration;
    public float DissolvingArmorPerStack => dissolvingArmorPerStack;
    public float SlippingSlideChancePerStack => slippingSlideChancePerStack;
    public float BlindedStrayDistance => blindedStrayDistance;
    /// <summary>Seconds between the thoughts of a creature with this many poison stacks (at least 1).</summary>
    public float PoisonedThinkSeconds(int stacks) =>
        poisonedThinkSeconds.Length == 0 ? .5f : poisonedThinkSeconds[Mathf.Clamp(stacks - 1, 0, poisonedThinkSeconds.Length - 1)];
    /// <summary>Share of its damage a being with this many poison stacks (at least 1) still deals.</summary>
    public float PoisonedDamageShare(int stacks) =>
        poisonedDamageShare.Length == 0 ? 1f : poisonedDamageShare[Mathf.Clamp(stacks - 1, 0, poisonedDamageShare.Length - 1)];
    public float LethargySecondsPerStack => lethargySecondsPerStack;
    public float IonizedHitpointsPerStack => ionizedHitpointsPerStack;
    public float VoidRadius => voidRadius;
    public float VoidPullSpeed => voidPullSpeed;
    public float VoidCoreRadius => voidCoreRadius;
    public float VirusSpreadRadius => virusSpreadRadius;
    public int VirusSpreadVictims => virusSpreadVictims;
    public float VirusDrainPerTick => virusDrainPerTick;
    public float OverheatExplosionDamage => overheatExplosionDamage;
    public float OverheatExplosionRadius => overheatExplosionRadius;
    public int RockArmorBlocksPerStack => rockArmorBlocksPerStack;
    public float SuperCooledCostReduction => superCooledCostReduction;
    public float SearingMeltChance => searingMeltChance;
    public float SearingBurnDamage => searingBurnDamage;
    public float SlipperyDashDurationScale => slipperyDashDurationScale;
    public int BroodStacksToHatch => broodStacksToHatch;
    public float BroodHatchChancePerStack => broodHatchChancePerStack;
    public float BroodHatchSeconds => broodHatchSeconds;
    public float BroodEggRadius => broodEggRadius;
    public int MaxHatchlingsPerLeader => maxHatchlingsPerLeader;
    public float HatchlingHitpoints => hatchlingHitpoints;
    public float HatchlingLifetime => hatchlingLifetime;
    public float HatchlingAffinity => hatchlingAffinity;
    public float HatchlingDamageScale => hatchlingDamageScale;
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
