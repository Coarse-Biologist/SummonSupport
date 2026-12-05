using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SS_Structs;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Writes balance tables (CSV) and a summary for the economy and combat numbers: what defeats drop, how fast crafting
/// potential and knowledge come in, what crafting gives, how affinity scales damage, and what abilities cost against
/// how long that takes to earn.
///
/// Uses the game's own rules (LootSpawnHandler.RollLoot, EnemySpawnHandler scaling, AlchemyInventory and AlchemyHandler
/// crafting maths, CombatStatHandler scales) and the gameplay level's own settings, so it follows the game when either
/// changes. Writes to BalanceReports/&lt;date-time&gt;/ beside Assets.
/// Menu: SummonSupport/Balance/Write Balance Report. Batch mode: -executeMethod BalanceReport.WriteReport
/// </summary>
public static partial class BalanceReport
{
    private const string GameplayScenePath = "Assets/Scenes/Levels/FirstLevel3D/Map1/Map1.unity";
    private const string PlayerPrefabPath = "Assets/Prefabs/LivingBeings/PlayerPrefab/3DPlayer.prefab";
    private const int Seed = 12345;
    private const int SamplesPerCreatureLevel = 20000;
    private const int SamplesPerDifficulty = 100000;
    private const int MilestoneRuns = 300;
    private const int MilestoneKillCap = 3000;
    private const int ToolsKnown = 0; // a new character

    private static readonly Difficulty[] Difficulties = (Difficulty[])System.Enum.GetValues(typeof(Difficulty));
    private static readonly Element[] Elements = ((Element[])System.Enum.GetValues(typeof(Element))).Where(e => e != Element.None).ToArray();
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    #region Inputs
    private class Creature
    {
        public string Name;
        public GameObject Prefab;
        public float MaxHP, MaxPower, XP, HealthRegenPerSecond;
        public float HealthRegenPerTick, PowerRegenPerTick, TickSeconds;
        public Dictionary<Element, float> Affinity = new();
        public Dictionary<PhysicalType, float> Armor = new();
        public List<Ability> Slotted = new();
    }

    private class Inputs
    {
        public SpawnLocationInfo SpawnInfo;
        public List<Creature> Pool = new();
        public Creature Minion;
        public float PlayerPowerRegenPerSecond, PlayerMaxPower;
        public int StartingKnowledge;
        public float StartingAffinity;
        public Dictionary<CraftingPotential, int> StartingPotential = new();
        public List<Ability> Abilities = new();
        public HashSet<Ability> ElementLibrary = new();
        public int KnowledgeOverride, CraftingPotentialOverride; // SetupManager test values, not modelled here
        public Creature Player;
        public CharacterCreationProfile_SO Profile;
        public AbilityLibrary_SO Library;
    }

    private static Creature ReadCreature(GameObject prefab)
    {
        LivingBeing being = prefab.GetComponent<LivingBeing>();
        SerializedObject so = new(being);
        Creature c = new()
        {
            Name = prefab.name,
            Prefab = prefab,
            MaxHP = being.MaxHP,
            MaxPower = being.MaxPower,
            XP = being.XP_OnDeath,
            HealthRegenPerSecond = being.HealthRegeneration / Mathf.Max(0.01f, being.TickRateRegenerationInSeconds),
            HealthRegenPerTick = being.HealthRegeneration,
            PowerRegenPerTick = being.PowerRegeneration,
            TickSeconds = Mathf.Max(0.01f, being.TickRateRegenerationInSeconds)
        };
        foreach (Element e in Elements)
        {
            SerializedProperty p = so.FindProperty($"<{e}>k__BackingField");
            c.Affinity[e] = p != null ? p.floatValue : 0f;
        }
        foreach (PhysicalType t in (PhysicalType[])System.Enum.GetValues(typeof(PhysicalType)))
        {
            SerializedProperty p = t == PhysicalType.None ? null : so.FindProperty($"<{t}>k__BackingField");
            c.Armor[t] = p != null ? p.floatValue : 0f;
        }
        AbilityHandler handler = prefab.GetComponent<AbilityHandler>();
        if (handler != null)
            foreach (SlottedAbilities slot in handler.SlottedAbilities)
                if (slot.ability != null && !c.Slotted.Contains(slot.ability)) c.Slotted.Add(slot.ability);
        return c;
    }
    #endregion

    [MenuItem("SummonSupport/Balance/Select Balance Settings")]
    public static void SelectSettings()
    {
        BalanceSettings_SO settings = Resources.Load<BalanceSettings_SO>(BalanceSettings_SO.ResourceName);
        if (settings == null)
        {
            Debug.LogError($"[Balance] No Assets/Resources/{BalanceSettings_SO.ResourceName}.asset.");
            return;
        }
        Selection.activeObject = settings;
        EditorGUIUtility.PingObject(settings);
    }

    [MenuItem("SummonSupport/Balance/Write Balance Report")]
    public static void WriteReport() => WithInputs("", (inputs, folder) =>
    {
        Dictionary<Difficulty, Yield> yields = Difficulties.ToDictionary(d => d, d => SampleYield(inputs, d, SamplesPerDifficulty));
        Dictionary<Difficulty, Milestones> milestones = Difficulties.ToDictionary(d => d, d => RunMilestones(inputs, d));

        File.WriteAllText(Path.Combine(folder, "enemies.csv"), EnemyTable(inputs));
        File.WriteAllText(Path.Combine(folder, "economy_by_difficulty.csv"), EconomyTable(inputs, yields));
        File.WriteAllText(Path.Combine(folder, "abilities.csv"), AbilityTable(inputs, yields));
        File.WriteAllText(Path.Combine(folder, "crafting_affinity.csv"), CraftingAffinityTable());
        File.WriteAllText(Path.Combine(folder, "crafting_knowledge.csv"), CraftingKnowledgeTable());
        File.WriteAllText(Path.Combine(folder, "damage_scaling.csv"), DamageScalingTable());
        File.WriteAllText(Path.Combine(folder, "milestones.csv"), MilestoneTable(inputs, milestones));
        List<FightResult> fights = RunFights(inputs);
        File.WriteAllText(Path.Combine(folder, "fights.csv"), FightTable(fights));
        File.WriteAllText(Path.Combine(folder, "ability_strength.csv"), AbilityStrengthTable(inputs));
        File.WriteAllText(Path.Combine(folder, "summary.md"), Summary(inputs, yields, milestones) + AbilityStrengthSummary(inputs) + FightSummary(inputs, fights));
    });

    /// <summary>Just the ability strength table and its summary: quick, for tuning ability costs.</summary>
    [MenuItem("SummonSupport/Balance/Write Ability Strength Table")]
    public static void WriteAbilityStrength() => WithInputs("_abilities", (inputs, folder) =>
    {
        File.WriteAllText(Path.Combine(folder, "ability_strength.csv"), AbilityStrengthTable(inputs));
        File.WriteAllText(Path.Combine(folder, "summary.md"), $"# Ability strength {System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", Inv)}\n" + AbilityStrengthSummary(inputs));
    });

    /// <summary>Just the healer what-ifs (bigger, cheaper or better-fuelled heals for each starting kit): a few minutes.</summary>
    [MenuItem("SummonSupport/Balance/Write Healer What-ifs")]
    public static void WriteHealerWhatIfs() => WithInputs("_healer", (inputs, folder) =>
    {
        File.WriteAllText(Path.Combine(folder, "healer_whatifs.csv"), FightTable(RunHealerWhatIfs(inputs)));
    });

    // Opens the gameplay level if needed, gathers the inputs with a fixed random seed, runs the writer into a new
    // BalanceReports/<date-time><suffix> folder, then puts everything back.
    private static void WithInputs(string folderSuffix, System.Action<Inputs, string> write)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[BalanceReport] Leave Play mode first.");
            return;
        }

        Scene scene = SceneManager.GetSceneByPath(GameplayScenePath);
        bool openedScene = !scene.isLoaded;
        if (openedScene) scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Additive);

        Random.State previousRandom = Random.state;
        Random.InitState(Seed);
        AlchemyHandler.ApplyToolScaling(ToolsKnown);
        try
        {
            Inputs inputs = GatherInputs(scene);
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "BalanceReports",
                System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm", Inv) + folderSuffix);
            Directory.CreateDirectory(folder);
            write(inputs, folder);
            Debug.Log($"[BalanceReport] Wrote {folder}");
        }
        finally
        {
            Random.state = previousRandom;
            if (openedScene) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Inputs GatherInputs(Scene scene)
    {
        Inputs inputs = new();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            inputs.SpawnInfo ??= root.GetComponentInChildren<SpawnLocationInfo>(true);
            SetupManager setup = root.GetComponentInChildren<SetupManager>(true);
            if (setup != null)
            {
                inputs.KnowledgeOverride = setup.KnowledgeOverride;
                inputs.CraftingPotentialOverride = setup.CraftingPotentialOverride;
            }
            AlchemyHandler alchemy = root.GetComponentInChildren<AlchemyHandler>(true);
            if (alchemy != null && alchemy.minionPrefab != null) inputs.Minion = ReadCreature(alchemy.minionPrefab);
        }
        if (inputs.SpawnInfo == null || inputs.Minion == null)
            throw new System.Exception($"[BalanceReport] {GameplayScenePath} needs a SpawnLocationInfo and an AlchemyHandler with a minion prefab.");

        foreach (GameObject creature in inputs.SpawnInfo.Creatures)
            if (creature != null && creature.GetComponent<LivingBeing>() != null) inputs.Pool.Add(ReadCreature(creature));

        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        inputs.Player = ReadCreature(player);
        PlayerStats playerStats = player.GetComponent<PlayerStats>();
        inputs.PlayerMaxPower = playerStats.MaxPower;
        inputs.PlayerPowerRegenPerSecond = playerStats.PowerRegeneration / Mathf.Max(0.01f, playerStats.TickRateRegenerationInSeconds);
        foreach (CraftingPotentialDict entry in player.GetComponent<AlchemyInventory>().CraftingPotentials)
            inputs.StartingPotential[entry.craftingPotential] = entry.value;

        string profileGuid = AssetDatabase.FindAssets("t:CharacterCreationProfile_SO").FirstOrDefault();
        CharacterCreationProfile_SO profile = profileGuid != null ? AssetDatabase.LoadAssetAtPath<CharacterCreationProfile_SO>(AssetDatabase.GUIDToAssetPath(profileGuid)) : null;
        inputs.Profile = profile;
        inputs.StartingKnowledge = profile != null ? profile.StartingKnowledge : 0;
        inputs.StartingAffinity = profile != null ? profile.StartingAffinity : 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Ability"))
            if (AssetDatabase.LoadAssetAtPath<Ability>(AssetDatabase.GUIDToAssetPath(guid)) is Ability ability) inputs.Abilities.Add(ability);
        inputs.Abilities = inputs.Abilities.OrderBy(a => a.Name).ToList();

        foreach (string guid in AssetDatabase.FindAssets("t:AbilityLibrary_SO"))
        {
            AbilityLibrary_SO library = AssetDatabase.LoadAssetAtPath<AbilityLibrary_SO>(AssetDatabase.GUIDToAssetPath(guid));
            if (library == null) continue;
            inputs.Library ??= library;
            if (library.ElementalEntries == null) continue;
            foreach (AbilityLibrary_SO.ElementCategories category in library.ElementalEntries)
                if (category.Abilities != null) foreach (Ability a in category.Abilities) if (a != null) inputs.ElementLibrary.Add(a);
        }
        return inputs;
    }

    #region Spawning and drops
    /// <summary>A spawned creature as EnemySpawnHandler makes it: level scaling and, sometimes, an element.</summary>
    private struct Spawned
    {
        public Creature Creature;
        public int Level;
        public float MaxHP, MaxPower, StrongestAffinity;
        public Element StrongestElement;
    }

    private static Spawned Spawn(Inputs inputs, Creature creature, int level)
    {
        // As EnemySpawnHandler.SelectCreatureElement.
        Element element = inputs.SpawnInfo.PreferedElement;
        if (element == Element.None && Random.Range(0, 100) < inputs.SpawnInfo.ElementChance) element = GeneralFunctions.GetRandomElement();

        Element strongest = Element.None;
        float strongestValue = 0f;
        foreach (Element e in Elements)
        {
            float value = creature.Affinity[e] + (e == element ? EnemySpawnHandler.ElementAffinityGain(level, inputs.SpawnInfo) : 0f);
            value = Mathf.Min(value, 200f);
            if (value > strongestValue) { strongestValue = value; strongest = e; }
        }
        return new Spawned
        {
            Creature = creature,
            Level = level,
            MaxHP = EnemySpawnHandler.ScaledMaxHitpoints(creature.MaxHP, level),
            MaxPower = EnemySpawnHandler.ScaledMaxPower(creature.MaxPower, level),
            StrongestAffinity = strongestValue,
            StrongestElement = strongest
        };
    }

    private static Spawned SpawnRandom(Inputs inputs, Difficulty difficulty)
    {
        Creature creature = inputs.Pool[Random.Range(0, inputs.Pool.Count)];
        return Spawn(inputs, creature, BalanceSettings_SO.Current.CreatureLevelForRoll(difficulty, Random.Range(0, 100)));
    }

    /// <summary>What one defeat gives a player who picks everything up.</summary>
    private struct Defeat
    {
        public int Organ, Core, Ether;
        public Element Element;
        public int KnowledgeFromEther, KnowledgeFromKill;
        public bool DroppedEther;
    }

    private static Defeat Defeated(Inputs inputs, Spawned spawned)
    {
        Defeat d = new() { Element = spawned.StrongestElement };
        // As LootSpawnHandler.RollKnowledge, then RollDrops.
        if (spawned.StrongestElement != Element.None && LootSpawnHandler.RollsKnowledge(spawned.StrongestAffinity))
            d.KnowledgeFromKill = BalanceSettings_SO.Current.KnowledgePerLuckyDefeat;
        LootSpawnHandler.LootRoll roll = LootSpawnHandler.RollLoot(spawned.StrongestAffinity, spawned.MaxHP, spawned.MaxPower);
        if (roll.EtherIndex >= 0)
        {
            AlchemyLoot ether = LootSpawnHandler.EtherMaterials[roll.EtherIndex];
            d.DroppedEther = true;
            d.Ether = AlchemyInventory.PotentialFromIngredient(ether, 1, ToolsKnown);
            if (spawned.StrongestElement != Element.None) d.KnowledgeFromEther = LootableAlchemyMaterial.KnowledgeFromLooting(ether);
        }
        if (roll.Organ.HasValue) d.Organ = AlchemyInventory.PotentialFromIngredient(roll.Organ.Value, 1, ToolsKnown);
        if (roll.Core.HasValue) d.Core = AlchemyInventory.PotentialFromIngredient(roll.Core.Value, 1, ToolsKnown);
        return d;
    }

    private class Yield
    {
        public double Organ, Core, Ether, Knowledge, EtherDropRate, AnyDropRate, XP, CreaturesPerWave;
        public double KillsPerMinute;
    }

    private static Yield SampleYield(Inputs inputs, Difficulty difficulty, int samples)
    {
        Yield y = new();
        for (int i = 0; i < samples; i++)
        {
            Spawned s = SpawnRandom(inputs, difficulty);
            Defeat d = Defeated(inputs, s);
            y.Organ += d.Organ; y.Core += d.Core; y.Ether += d.Ether;
            y.Knowledge += d.KnowledgeFromEther + d.KnowledgeFromKill;
            y.XP += s.Creature.XP;
            if (d.DroppedEther) y.EtherDropRate++;
            if (d.Organ + d.Core + d.Ether > 0) y.AnyDropRate++;
        }
        y.Organ /= samples; y.Core /= samples; y.Ether /= samples; y.Knowledge /= samples; y.XP /= samples;
        y.EtherDropRate /= samples; y.AnyDropRate /= samples;

        // As EnemySpawnHandler.GetSpawnLocations: the minimum per wave plus a level roll (at least one).
        double extra = Enumerable.Range(0, 100).Average(r => BalanceSettings_SO.Current.CreatureLevelForRoll(difficulty, r));
        int minimum = inputs.SpawnInfo.MinimumCreaturesPerWave;
        y.CreaturesPerWave = minimum == 0 ? extra + 1 : minimum + extra;
        y.KillsPerMinute = y.CreaturesPerWave * 60.0 / Mathf.Max(1, inputs.SpawnInfo.SecondsPerWave);
        return y;
    }
    #endregion

    #region Milestones
    private static readonly string[] MilestoneNames =
    {
        "First ether",
        "Knowledge over 20 in one element (bench lists its abilities)",
        "Hoarded ether makes a 50-affinity minion (can slot that element's abilities)",
        "Core potential for the cheapest elemental library ability",
        "Core potential for the median elemental library ability",
        "Core potential 100 (one more minion ability slot when crafted)",
        "Organ mass 50 (+50 max HP when crafted)"
    };

    private class Milestones
    {
        public List<int>[] Kills = MilestoneNames.Select(_ => new List<int>()).ToArray();
    }

    /// <summary>
    /// A new character defeats creatures and picks up everything, spending nothing, and we note when each milestone is
    /// first within reach. Knowledge is counted in whichever element has the most (the best case: the player's chosen
    /// element and starting knowledge are assumed to be that one).
    /// </summary>
    private static Milestones RunMilestones(Inputs inputs, Difficulty difficulty)
    {
        List<int> libraryCosts = inputs.Abilities.Where(inputs.ElementLibrary.Contains).Select(Ability.GetCoreCraftingCost).OrderBy(c => c).ToList();
        int cheapest = libraryCosts.Count > 0 ? libraryCosts[0] : int.MaxValue;
        int median = libraryCosts.Count > 0 ? libraryCosts[libraryCosts.Count / 2] : int.MaxValue;

        Milestones m = new();
        for (int run = 0; run < MilestoneRuns; run++)
        {
            int organ = inputs.StartingPotential.GetValueOrDefault(CraftingPotential.OrganMass);
            int core = inputs.StartingPotential.GetValueOrDefault(CraftingPotential.CorePower);
            // Ether density is one pool; its element is chosen when crafting, and knowledge of that element scales it.
            int ether = inputs.StartingPotential.GetValueOrDefault(CraftingPotential.EtherDensity);
            Dictionary<Element, int> knowledge = Elements.ToDictionary(e => e, _ => 0);
            int[] reached = Enumerable.Repeat(-1, MilestoneNames.Length).ToArray();

            for (int kill = 1; kill <= MilestoneKillCap && reached.Any(r => r < 0); kill++)
            {
                Defeat d = Defeated(inputs, SpawnRandom(inputs, difficulty));
                organ += d.Organ; core += d.Core; ether += d.Ether;
                if (d.Element != Element.None) knowledge[d.Element] += d.KnowledgeFromEther + d.KnowledgeFromKill;
                int bestKnowledge = inputs.StartingKnowledge + knowledge.Values.Max();
                int bestAffinityCraft = AlchemyHandler.EtherAffinityGain(ether, bestKnowledge, 1);

                bool[] now =
                {
                    d.DroppedEther,
                    bestKnowledge > 20,
                    bestAffinityCraft >= CreatureAbilityHandler.AffinityToUseElement,
                    core >= cheapest,
                    core >= median,
                    core >= 100,
                    organ >= 50
                };
                for (int i = 0; i < now.Length; i++) if (reached[i] < 0 && now[i]) reached[i] = kill;
            }
            for (int i = 0; i < reached.Length; i++) m.Kills[i].Add(reached[i] < 0 ? int.MaxValue : reached[i]);
        }
        return m;
    }

    private static int Percentile(List<int> values, double p)
    {
        List<int> sorted = values.OrderBy(v => v).ToList();
        return sorted[Mathf.Clamp((int)(p * (sorted.Count - 1)), 0, sorted.Count - 1)];
    }

    private static string KillsText(int kills) => kills == int.MaxValue ? $">{MilestoneKillCap}" : kills.ToString(Inv);

    private static string MinutesText(int kills, Yield y) => kills == int.MaxValue ? $">{F(MilestoneKillCap / y.KillsPerMinute, 0)}" : F(kills / y.KillsPerMinute, 1);
    #endregion

    #region Tables
    private static string F(double value, int decimals = 2) => value.ToString("F" + decimals, Inv);

    private static string Csv(IEnumerable<object> cells) =>
        string.Join(",", cells.Select(c => { string s = System.Convert.ToString(c, Inv); return s.Contains(',') || s.Contains('"') ? $"\"{s.Replace("\"", "\"\"")}\"" : s; }));

    private static string EnemyTable(Inputs inputs)
    {
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Creature", "Level", "MaxHP", "MaxPower", "XP", "BaseStrongestAffinity", "MeanStrongestAffinity" }
            .Concat(Difficulties.Select(d => (object)$"P(level) {d}"))
            .Concat(new object[] { "E[OrganMass]", "E[CorePower]", "E[EtherDensity]", "P(ether drop)", "E[Knowledge]", "P(any potential)" })));
        foreach (Creature creature in inputs.Pool.GroupBy(c => c.Name).Select(g => g.First()))
        {
            for (int level = 0; level <= 3; level++)
            {
                double organ = 0, core = 0, ether = 0, etherRate = 0, know = 0, any = 0, affinity = 0;
                Spawned first = default;
                for (int i = 0; i < SamplesPerCreatureLevel; i++)
                {
                    Spawned s = Spawn(inputs, creature, level);
                    if (i == 0) first = s;
                    Defeat d = Defeated(inputs, s);
                    affinity += s.StrongestAffinity;
                    organ += d.Organ; core += d.Core; ether += d.Ether; know += d.KnowledgeFromEther + d.KnowledgeFromKill;
                    if (d.DroppedEther) etherRate++;
                    if (d.Organ + d.Core + d.Ether > 0) any++;
                }
                double n = SamplesPerCreatureLevel;
                IEnumerable<object> levelChances = Difficulties.Select(d => (object)F(Enumerable.Range(0, 100).Count(r => BalanceSettings_SO.Current.CreatureLevelForRoll(d, r) == level) / 100.0));
                sb.AppendLine(Csv(new object[] { creature.Name, level, F(first.MaxHP, 0), F(first.MaxPower, 0), F(creature.XP, 0), F(creature.Affinity.Values.Max(), 0), F(affinity / n, 1) }
                    .Concat(levelChances)
                    .Concat(new object[] { F(organ / n), F(core / n), F(ether / n), F(etherRate / n, 3), F(know / n, 3), F(any / n, 3) })));
            }
        }
        return sb.ToString();
    }

    private static string EconomyTable(Inputs inputs, Dictionary<Difficulty, Yield> yields)
    {
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Difficulty", "CreaturesPerWave", "SecondsPerWave", "KillsPerMinute(spawn-limited)",
            "OrganPerKill", "CorePerKill", "EtherPerKill", "KnowledgePerKill", "P(ether drop)", "P(any potential)", "XPPerKill",
            "OrganPerMinute", "CorePerMinute", "EtherPerMinute", "KnowledgePerMinute", "KillsFor100Core", "MinutesFor100Core" }));
        foreach (Difficulty d in Difficulties)
        {
            Yield y = yields[d];
            double killsFor100Core = y.Core > 0 ? 100 / y.Core : double.PositiveInfinity;
            sb.AppendLine(Csv(new object[] { d, F(y.CreaturesPerWave), inputs.SpawnInfo.SecondsPerWave, F(y.KillsPerMinute),
                F(y.Organ), F(y.Core), F(y.Ether), F(y.Knowledge, 3), F(y.EtherDropRate, 3), F(y.AnyDropRate, 3), F(y.XP, 1),
                F(y.Organ * y.KillsPerMinute), F(y.Core * y.KillsPerMinute), F(y.Ether * y.KillsPerMinute), F(y.Knowledge * y.KillsPerMinute, 3),
                F(killsFor100Core, 0), F(killsFor100Core / y.KillsPerMinute, 1) }));
        }
        return sb.ToString();
    }

    private static string AbilityTable(Inputs inputs, Dictionary<Difficulty, Yield> yields)
    {
        int minionSlots = Mathf.Max(1, (int)(inputs.Minion.MaxPower / CreatureAbilityHandler.PowerPerAbilitySlot));
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Ability", "Class", "Elements", "Physical", "Tag", "InElementLibrary", "Cost", "CostType", "Cooldown", "Duration",
            "Damage", "DamageOverTime", "Heal", "HealOverTime", "DamagePerPower", "PowerPerSecondAtCooldown",
            "CoreCraftingCost", "BenchLevelNeeded", "StarterMinionCastsPerBar", "StarterMinionSecondsToRegenCost", "PlayerSecondsToRegenCost" }
            .Concat(Difficulties.Select(d => (object)$"KillsToLearn {d}"))
            .Concat(Difficulties.Select(d => (object)$"MinutesToLearn {d}"))));
        float minionPowerRegen = inputs.Minion.MaxPower > 0 ? MinionPowerRegenPerSecond(inputs) : 0f;
        foreach (Ability a in inputs.Abilities)
        {
            float damage = a.TargetEffects.Damage.Value;
            float coreCost = Ability.GetCoreCraftingCost(a);
            bool usesPower = a.CostType == AttributeType.CurrentPower;
            sb.AppendLine(Csv(new object[] {
                a.Name, a.GetType().Name, string.Join("+", a.ElementTypes), a.PhysicalType, a.AbilityTypeTag, inputs.ElementLibrary.Contains(a),
                F(a.Cost, 0), a.CostType, F(a.Cooldown, 1), F(a.Duration, 1),
                F(damage, 0), F(a.TargetEffects.DamageOverTime.Value, 0), F(a.TargetEffects.Heal.Value, 0), F(a.TargetEffects.HealOverTime.Value, 0),
                a.Cost > 0 ? F(damage / a.Cost) : "free", F(a.Cost / Mathf.Max(1f, a.Cooldown)),
                F(coreCost, 0), Mathf.CeilToInt(coreCost / LevelUpHandler.CraftingPowerScalar),
                usesPower && a.Cost > 0 ? F(inputs.Minion.MaxPower / a.Cost, 1) : "n/a",
                usesPower && minionPowerRegen > 0 ? F(a.Cost / minionPowerRegen, 1) : "n/a",
                usesPower && inputs.PlayerPowerRegenPerSecond > 0 ? F(a.Cost / inputs.PlayerPowerRegenPerSecond, 1) : "n/a" }
                .Concat(Difficulties.Select(d => (object)(yields[d].Core > 0 ? F(coreCost / yields[d].Core, 0) : "never")))
                .Concat(Difficulties.Select(d => (object)(yields[d].Core > 0 ? F(coreCost / yields[d].Core / yields[d].KillsPerMinute, 1) : "never")))));
        }
        sb.AppendLine();
        sb.AppendLine(Csv(new object[] { "Starter minion", $"max power {inputs.Minion.MaxPower}", $"ability slots {minionSlots}", $"power per slot {CreatureAbilityHandler.PowerPerAbilitySlot}", $"power regen/s {F(minionPowerRegen)}" }));
        return sb.ToString();
    }

    private static float MinionPowerRegenPerSecond(Inputs inputs)
    {
        GameObject prefab = AssetDatabase.FindAssets("t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null && g.name == inputs.Minion.Name);
        LivingBeing being = prefab != null ? prefab.GetComponent<LivingBeing>() : null;
        return being != null ? being.PowerRegeneration / Mathf.Max(0.01f, being.TickRateRegenerationInSeconds) : 0f;
    }

    private static string CraftingAffinityTable()
    {
        int[] knowledge = { 10, 20, 30, 50, 75, 100 };
        int[] ether = { 5, 10, 25, 50, 100, 200 };
        StringBuilder sb = new();
        sb.AppendLine("Affinity a crafted minion gains per element (AlchemyHandler.EtherAffinityGain)");
        sb.AppendLine(Csv(new object[] { "Elements", "Knowledge" }.Concat(ether.Select(e => (object)$"Ether {e}"))));
        foreach (int elements in new[] { 1, 2, 3 })
            foreach (int k in knowledge)
                sb.AppendLine(Csv(new object[] { elements, k }.Concat(ether.Select(e => (object)AlchemyHandler.EtherAffinityGain(e, k, elements)))));
        sb.AppendLine();
        sb.AppendLine($"Ether needed for {CreatureAbilityHandler.AffinityToUseElement} affinity (one element)");
        sb.AppendLine(Csv(new object[] { "Knowledge", "EtherNeeded" }));
        foreach (int k in knowledge)
        {
            int needed = Enumerable.Range(1, 5000).FirstOrDefault(e => AlchemyHandler.EtherAffinityGain(e, k, 1) >= CreatureAbilityHandler.AffinityToUseElement);
            sb.AppendLine(Csv(new object[] { k, needed == 0 ? ">5000" : needed.ToString(Inv) }));
        }
        return sb.ToString();
    }

    private static string CraftingKnowledgeTable()
    {
        int[] totals = { 10, 20, 30, 50, 100, 200, 300 };
        StringBuilder sb = new();
        sb.AppendLine($"Knowledge each element of a craft gains (AlchemyInventory.KnowledgeFromCraft), KnowledgeGainRate {F(AlchemyHandler.KnowledgeGainRate, 3)}");
        sb.AppendLine(Csv(new object[] { "PotentialSpent", "AllEther", "SplitEvenly3Ways" }));
        foreach (int total in totals)
        {
            int allEther = AlchemyInventory.KnowledgeFromCraft(new() { { CraftingPotential.EtherDensity, total } });
            int split = AlchemyInventory.KnowledgeFromCraft(new()
            {
                { CraftingPotential.OrganMass, total / 3 }, { CraftingPotential.CorePower, total / 3 }, { CraftingPotential.EtherDensity, total - 2 * (total / 3) }
            });
            sb.AppendLine(Csv(new object[] { total, allEther, split }));
        }
        sb.AppendLine();
        sb.AppendLine("Knowledge from picking up an ether (LootableAlchemyMaterial.KnowledgeFromLooting)");
        foreach (AlchemyLoot ether in LootSpawnHandler.EtherMaterials)
            sb.AppendLine(Csv(new object[] { ether, LootableAlchemyMaterial.KnowledgeFromLooting(ether), $"potential {AlchemyInventory.PotentialFromIngredient(ether, 1, ToolsKnown)}" }));
        return sb.ToString();
    }

    private static string DamageScalingTable()
    {
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Affinity", "CasterDamageScale", "TargetResistanceScale", "EqualAffinityHit(caster x target)" }));
        for (int a = 0; a <= 200; a += 10)
        {
            float caster = CombatStatHandler.CasterAffinityDamageScale(a);
            float target = CombatStatHandler.ResistanceDamageScale(a);
            sb.AppendLine(Csv(new object[] { a, F(caster), F(target), F(caster * target) }));
        }
        return sb.ToString();
    }

    private static string MilestoneTable(Inputs inputs, Dictionary<Difficulty, Milestones> milestones)
    {
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Milestone", "Difficulty", "MedianKills", "P90Kills", "MedianMinutes", "P90Minutes", "ShareReachedBy" + MilestoneKillCap }));
        Dictionary<Difficulty, Yield> rates = Difficulties.ToDictionary(d => d, d => new Yield { KillsPerMinute = SampleYield(inputs, d, 1).KillsPerMinute });
        for (int i = 0; i < MilestoneNames.Length; i++)
            foreach (Difficulty d in Difficulties)
            {
                List<int> kills = milestones[d].Kills[i];
                int median = Percentile(kills, 0.5), p90 = Percentile(kills, 0.9);
                sb.AppendLine(Csv(new object[] { MilestoneNames[i], d, KillsText(median), KillsText(p90), MinutesText(median, rates[d]), MinutesText(p90, rates[d]),
                    F(kills.Count(k => k != int.MaxValue) / (double)kills.Count) }));
            }
        return sb.ToString();
    }

    private static string Summary(Inputs inputs, Dictionary<Difficulty, Yield> yields, Dictionary<Difficulty, Milestones> milestones)
    {
        StringBuilder sb = new();
        sb.AppendLine($"# Balance report {System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", Inv)}");
        sb.AppendLine();
        sb.AppendLine("## Inputs read from the game");
        sb.AppendLine($"- Spawn pool ({GameplayScenePath}): {string.Join(", ", inputs.Pool.Select(c => $"{c.Name} (HP {c.MaxHP}, power {c.MaxPower}, top affinity {c.Affinity.Values.Max()})"))}");
        sb.AppendLine($"- Wave: minimum {inputs.SpawnInfo.MinimumCreaturesPerWave} creatures every {inputs.SpawnInfo.SecondsPerWave}s, {inputs.SpawnInfo.Waves} waves; element chance {inputs.SpawnInfo.ElementChance}%, preferred element {inputs.SpawnInfo.PreferedElement}, strength scalar {inputs.SpawnInfo.CreaturStrengthScalar}");
        BalanceSettings_SO balance = BalanceSettings_SO.Current;
        sb.AppendLine($"- Balance settings: {AssetDatabase.GetAssetPath(balance)}");
        sb.AppendLine($"- Level scaling: level L creatures get HP x{F(balance.HitpointsScalePerLevel)}*L; creatures with an element get {F(balance.BaseElementAffinity)} + {F(balance.AffinityPerLevel)}*L affinity (x spawn strength)");
        sb.AppendLine($"- Loot chance scale {balance.LootChanceScale}, knowledge per lucky defeat {balance.KnowledgePerLuckyDefeat}, crafting knowledge rate {AlchemyHandler.KnowledgeGainRate}");
        sb.AppendLine($"- New character: knowledge {inputs.StartingKnowledge} and affinity {inputs.StartingAffinity} in the chosen element; potential {string.Join(", ", inputs.StartingPotential.Select(p => $"{p.Key} {p.Value}"))}");
        if (inputs.KnowledgeOverride > 0 || inputs.CraftingPotentialOverride > 0)
            sb.AppendLine($"- **Test overrides are on in the level** (SetupManager): knowledge {inputs.KnowledgeOverride}, crafting potential {inputs.CraftingPotentialOverride}. Players in that level start with these; this report models a character without them.");
        sb.AppendLine($"- Starter minion: max power {inputs.Minion.MaxPower}, {Mathf.Max(1, (int)(inputs.Minion.MaxPower / CreatureAbilityHandler.PowerPerAbilitySlot))} ability slot(s), {CreatureAbilityHandler.PowerPerAbilitySlot} power per slot");
        sb.AppendLine();
        sb.AppendLine("## Income per kill and per minute (spawn-limited)");
        sb.AppendLine("| Difficulty | Kills/min | Organ/kill | Core/kill | Ether/kill | Knowledge/kill | P(ether) |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (Difficulty d in Difficulties)
        {
            Yield y = yields[d];
            sb.AppendLine($"| {d} | {F(y.KillsPerMinute)} | {F(y.Organ)} | {F(y.Core)} | {F(y.Ether)} | {F(y.Knowledge, 3)} | {F(y.EtherDropRate, 3)} |");
        }
        sb.AppendLine();
        sb.AppendLine($"## Milestones for a new character (median kills, {MilestoneRuns} runs, capped at {MilestoneKillCap})");
        sb.AppendLine("| Milestone | " + string.Join(" | ", Difficulties) + " |");
        sb.AppendLine("|---|" + string.Concat(Difficulties.Select(_ => "---|")));
        for (int i = 0; i < MilestoneNames.Length; i++)
            sb.AppendLine($"| {MilestoneNames[i]} | " + string.Join(" | ", Difficulties.Select(d => KillsText(Percentile(milestones[d].Kills[i], 0.5)))) + " |");
        return sb.ToString();
    }
    #endregion
}
