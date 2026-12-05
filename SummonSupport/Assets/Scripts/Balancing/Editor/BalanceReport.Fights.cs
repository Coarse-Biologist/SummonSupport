using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Fight simulation for the balance report: many quick fights between minions, the player and spawned creatures,
/// following the creature AI's rules (AIChaseState / CreatureAbilityHandler): one attack attempt a second, a random
/// attack that is off cooldown and affordable, power paid per cast and regenerated per tick, and damage worked out with
/// the game's own scaling (CombatStatHandler). It leaves out movement, aiming and areas: every attack reaches its target
/// and hits one being. Beams (a power drain while held) and buffs are left out of the attack lists.
/// </summary>
public static partial class BalanceReport
{
    private const int FightsPerRow = 1000;
    private const float FightStep = 0.1f;
    private const float FightTimeLimit = 120f;
    private const float AttackAttemptSeconds = 1f; // AIChaseState's attack loop

    /// <summary>
    /// The party's average level the simulated creatures are spawned for (EnemySpawnHandler.AbilityCoreBudget): 1, a new
    /// party, unless a row says otherwise.
    /// </summary>
    private static int simulatedPartyLevel = 1;

    /// <summary>What-if: the default attack's (Slash's) damage, for minions and creatures alike; below 0, its real damage.</summary>
    private static float defaultAttackDamage = -1f;
    private static Ability defaultAttack;

    /// <summary>What-if for the healing player (WriteHealerWhatIfs): heal amounts, heal costs and the player's power regeneration times these.</summary>
    private static float healAmountScale = 1f, healCostScale = 1f, healerPowerRegenScale = 1f;

    #region Fighters
    private class Fighter
    {
        public string Name;
        public bool Allied, IsPlayer, IsMinion;
        public float MaxHP, HP, MaxPower, Power, HealthRegenPerTick, PowerRegenPerTick, TickSeconds;
        public Dictionary<Element, float> Affinity;
        public Dictionary<PhysicalType, float> Armor;
        public List<Ability> Attacks = new();
        public List<Ability> Heals = new(); // the player's healing abilities, used on hurt minions
        public int HealsCast, HealAttempts, HealsStarved; // attempts: a minion needed healing; starved: no heal was affordable
        public float HealingDone;
        public readonly Dictionary<Ability, float> ReadyAt = new();
        public readonly List<(float perTick, float until)> Dots = new();
        public float NextTick, NextAttempt;
        public int Attempts, Starved, Casts;
        public float DamageDealt, DiedAt = -1;
        public bool Alive => HP > 0;
    }

    private static Fighter FighterFrom(Creature c, string name, bool allied)
    {
        return new Fighter
        {
            Name = name,
            Allied = allied,
            MaxHP = c.MaxHP,
            MaxPower = c.MaxPower,
            HealthRegenPerTick = c.HealthRegenPerTick,
            PowerRegenPerTick = c.PowerRegenPerTick,
            TickSeconds = c.TickSeconds,
            Affinity = new Dictionary<Element, float>(c.Affinity),
            Armor = new Dictionary<PhysicalType, float>(c.Armor)
        };
    }

    private static bool IsSimulatedAttack(Ability a) =>
        a != null && a.AbilityTypeTag == AbilityTypeTag.DebuffsTarget && a is not BeamAbility && a is not DashAbility;

    /// <summary>A spawned creature as EnemySpawnHandler makes it: level scaling, its element, and the abilities that brings.</summary>
    private static Fighter EnemyFighter(Inputs inputs, Creature creature, int level)
    {
        Fighter f = FighterFrom(creature, $"{creature.Name} L{level}", false);
        f.MaxHP = EnemySpawnHandler.ScaledMaxHitpoints(creature.MaxHP, level);
        f.MaxPower = EnemySpawnHandler.ScaledMaxPower(creature.MaxPower, level);
        float regenScale = 1f + inputs.SpawnInfo.CreaturStrengthScalar * BalanceSettings_SO.Current.RegenerationScalePerLevel * level;
        f.HealthRegenPerTick *= regenScale;
        f.PowerRegenPerTick *= regenScale;

        Element element = inputs.SpawnInfo.PreferedElement;
        if (element == Element.None && Random.Range(0, 100) < inputs.SpawnInfo.ElementChance) element = GeneralFunctions.GetRandomElement();
        PhysicalType physical = inputs.SpawnInfo.PreferedPhysical;
        if (physical != PhysicalType.None && level > 0) f.Armor[physical] += EnemySpawnHandler.PhysicalResistanceGain(level, inputs.SpawnInfo);

        // As EnemySpawnHandler.ModifyCreatureAbilties: the element's abilities, then the physical type's, each with
        // (level - 1) random extras within the party's budget.
        List<Ability> abilities = new(creature.Slotted);
        int budget = EnemySpawnHandler.AbilityCoreBudget(level, simulatedPartyLevel);
        if (element != Element.None)
        {
            f.Affinity[element] = Mathf.Min(200f, f.Affinity[element] + EnemySpawnHandler.ElementAffinityGain(level, inputs.SpawnInfo));
            Ability melee = MeleeOf(inputs.Library, element) ?? inputs.Library?.defaultAttack;
            if (melee != null) abilities.Add(melee);
            abilities.AddRange(RandomOf(WithinBudget(ElementalOf(inputs.Library, element), budget), level - 1));
        }
        if (physical != PhysicalType.None && inputs.Library?.defaultAttack != null)
        {
            abilities.Add(inputs.Library.defaultAttack);
            List<Ability> extras = RandomOf(WithinBudget(PhysicalOf(inputs.Library, physical), budget), level - 1).ToList();
            if (extras.Count == 0 && level - 1 > 0) extras.Add(inputs.Library.defaultAttack); // as AbilityLibrary.GetRandomAbilities(physical)
            abilities.AddRange(extras);
        }

        f.Attacks = abilities.Where(IsSimulatedAttack).Distinct().ToList();
        return f;
    }

    private static Ability MeleeOf(AbilityLibrary_SO library, Element element)
    {
        if (library?.MeleeEntries == null) return null;
        foreach (AbilityLibrary_SO.MeleeCategories c in library.MeleeEntries)
            if (c.Element == element && c.Abilities != null && c.Abilities.Count > 0) return c.Abilities[0];
        return null;
    }

    private static List<Ability> ElementalOf(AbilityLibrary_SO library, Element element)
    {
        if (library?.ElementalEntries == null) return new List<Ability>();
        foreach (AbilityLibrary_SO.ElementCategories c in library.ElementalEntries)
            if (c.Element == element && c.Abilities != null) return c.Abilities.Where(a => a != null).Distinct().ToList();
        return new List<Ability>();
    }

    private static List<Ability> PhysicalOf(AbilityLibrary_SO library, PhysicalType physical)
    {
        if (library?.PhysicalEntries == null) return new List<Ability>();
        foreach (AbilityLibrary_SO.PhysicalCategories c in library.PhysicalEntries)
            if (c.PhysicalType == physical && c.Abilities != null) return c.Abilities.Where(a => a != null).Distinct().ToList();
        return new List<Ability>();
    }

    private static List<Ability> WithinBudget(List<Ability> pool, int budget) => pool.Where(a => Ability.GetCoreCraftingCost(a) <= budget).ToList();

    private static IEnumerable<Ability> RandomOf(List<Ability> pool, int count)
    {
        if (count <= 0 || pool.Count == 0) return Enumerable.Empty<Ability>();
        return pool.OrderBy(_ => Random.value).Take(count).ToList();
    }

    /// <summary>A minion: the starter minion (the minion prefab with the starting profile's abilities), plus crafting.</summary>
    private class MinionBuild
    {
        public string Name;
        public int OrganMass, CorePower, Affinity;
        public Element Element = Element.None;
        public bool AddElementalMelee;
    }

    private static Fighter MinionFighter(Inputs inputs, MinionBuild build, SustainVariant variant)
    {
        Fighter f = FighterFrom(inputs.Minion, build.Name, true);
        f.IsMinion = true;
        // As AlchemyHandler.UpgradeMinion: organs add max HP, cores add max power and health regeneration.
        f.MaxHP += Mathf.RoundToInt(build.OrganMass * AlchemyHandler.HealthScalar);
        f.MaxPower += build.CorePower;
        f.HealthRegenPerTick += build.CorePower / (float)AlchemyHandler.ManaToRegenRatio;
        if (build.Element != Element.None) f.Affinity[build.Element] += build.Affinity;
        variant.Apply(f, build);

        List<Ability> abilities = new();
        StarterMinionDefinition starter = inputs.Profile != null && inputs.Profile.StarterMinions.Count > 0 ? inputs.Profile.StarterMinions[0] : null;
        if (starter != null && starter.Abilities.Count > 0) abilities.AddRange(starter.Abilities.Where(a => a != null));
        else if (inputs.Library?.defaultAttack != null) abilities.Add(inputs.Library.defaultAttack);
        int slots = Mathf.Max(1, (int)(f.MaxPower / CreatureAbilityHandler.PowerPerAbilitySlot));
        if (build.AddElementalMelee && build.Element != Element.None && MeleeOf(inputs.Library, build.Element) is Ability melee && abilities.Count < slots)
            abilities.Add(melee);
        f.Attacks = abilities.Take(slots).Where(IsSimulatedAttack).ToList();
        return f;
    }

    private static Fighter PlayerFighter(Inputs inputs, Ability attack)
    {
        Fighter f = FighterFrom(inputs.Player, attack != null ? $"Player ({attack.Name})" : "Player", true);
        f.IsPlayer = true;
        Element element = inputs.Profile != null ? inputs.Profile.GetSelectableElements().FirstOrDefault() : Element.None;
        if (element != Element.None && inputs.Profile != null) f.Affinity[element] += inputs.Profile.StartingAffinity;
        if (attack != null) f.Attacks.Add(attack);
        return f;
    }
    #endregion

    #region Sustain variants
    /// <summary>A what-if change to minions, so fights can compare ways of keeping minions going.</summary>
    private class SustainVariant
    {
        public string Name;
        public float HitpointsMultiplier = 1f, PowerRegenMultiplier = 1f, HealthRegenMultiplier = 1f;
        public bool CoreGivesPowerRegen;

        public void Apply(Fighter f, MinionBuild build)
        {
            f.MaxHP *= HitpointsMultiplier;
            f.PowerRegenPerTick *= PowerRegenMultiplier;
            f.HealthRegenPerTick *= HealthRegenMultiplier;
            if (CoreGivesPowerRegen)
            {
                float fromCore = build.CorePower / (float)AlchemyHandler.ManaToRegenRatio;
                f.HealthRegenPerTick -= fromCore;
                f.PowerRegenPerTick += fromCore * 10f; // per 100 core: +10 power per tick instead of +1 health
            }
        }
    }

    private static readonly SustainVariant[] Variants =
    {
        new() { Name = "Current" },
        new() { Name = "Minion HP x2", HitpointsMultiplier = 2f },
        new() { Name = "Minion power regen x2", PowerRegenMultiplier = 2f },
        new() { Name = "Minion power regen x3", PowerRegenMultiplier = 3f },
        new() { Name = "Minion health regen x2", HealthRegenMultiplier = 2f },
    };
    #endregion

    #region Fight loop
    private class FightOutcome
    {
        public bool AlliesWon, PlayerSurvived, MinionSurvived, TimedOut;
        public float Seconds;
        public float MinionStarvedShare, MinionCastsPerMinute, MinionDamagePerSecond, PlayerDamageTaken;
    }

    /// <param name="carryOver">Allies keep their hitpoints and power from an earlier fight (waves in a row).</param>
    private static FightOutcome Fight(List<Fighter> allies, List<Fighter> enemies, bool carryOver = false)
    {
        List<Fighter> all = allies.Concat(enemies).ToList();
        foreach (Fighter f in all)
        {
            if (!carryOver || !f.Allied)
            {
                f.HP = f.MaxHP;
                f.Power = f.MaxPower;
            }
            f.Dots.Clear();
            f.NextTick = f.TickSeconds;
            f.NextAttempt = Random.value * AttackAttemptSeconds;
            f.Attempts = f.Starved = f.Casts = 0;
            f.DamageDealt = 0f;
            f.DiedAt = -1;
            foreach (Ability a in f.Attacks) f.ReadyAt[a] = 0f;
            foreach (Ability h in f.Heals) f.ReadyAt[h] = 0f;
        }
        Fighter player = allies.FirstOrDefault(a => a.IsPlayer);
        float playerStartHP = player?.HP ?? 0f;

        float t = 0f;
        for (; t < FightTimeLimit; t += FightStep)
        {
            foreach (Fighter f in all)
            {
                if (!f.Alive) continue;
                if (t >= f.NextTick) Regenerate(f, t);
                if (!f.Alive) { f.DiedAt = t; continue; }
                if (t >= f.NextAttempt)
                {
                    f.NextAttempt += f.IsPlayer ? FightStep : AttackAttemptSeconds; // the player casts whenever ready
                    if (f.Heals.Count > 0 && TryHeal(f, allies, t)) continue;
                    Fighter target = PickTarget(f, f.Allied ? enemies : allies);
                    if (target != null) TryAttack(f, target, t);
                }
            }
            foreach (Fighter f in all) if (!f.Alive && f.DiedAt < 0) f.DiedAt = t;
            if (!enemies.Any(e => e.Alive) || !allies.Any(a => a.Alive)) break;
        }

        Fighter minion = allies.FirstOrDefault(a => a.IsMinion);
        float minionActive = minion == null ? 0f : (minion.DiedAt >= 0 ? minion.DiedAt : t);
        return new FightOutcome
        {
            AlliesWon = !enemies.Any(e => e.Alive),
            TimedOut = enemies.Any(e => e.Alive) && allies.Any(a => a.Alive),
            PlayerSurvived = player == null || player.Alive,
            MinionSurvived = minion == null || minion.Alive,
            Seconds = t,
            MinionStarvedShare = minion != null && minion.Attempts > 0 ? minion.Starved / (float)minion.Attempts : 0f,
            MinionCastsPerMinute = minion != null && minionActive > 0 ? minion.Casts * 60f / minionActive : 0f,
            MinionDamagePerSecond = minion != null && minionActive > 0 ? minion.DamageDealt / minionActive : 0f,
            PlayerDamageTaken = player != null ? playerStartHP - Mathf.Max(0f, player.HP) : 0f
        };
    }

    // As LivingBeing.RegenerateRoutine: health (with damage over time), then power, once per tick.
    private static void Regenerate(Fighter f, float t)
    {
        f.NextTick += f.TickSeconds;
        f.Dots.RemoveAll(d => d.until <= t);
        float healthChange = f.HealthRegenPerTick - f.Dots.Sum(d => d.perTick);
        f.HP = Mathf.Min(f.HP + healthChange, f.MaxHP);
        if (f.HP <= 0) return;
        f.Power = Mathf.Min(f.Power + f.PowerRegenPerTick, f.MaxPower);
    }

    // Minions fight creatures; creatures go for minions first, then the player (minions meet them first).
    private static Fighter PickTarget(Fighter attacker, List<Fighter> opponents)
    {
        if (!attacker.Allied) return opponents.FirstOrDefault(o => o.Alive && !o.IsPlayer) ?? opponents.FirstOrDefault(o => o.Alive);
        return opponents.FirstOrDefault(o => o.Alive);
    }

    private const float HealBelowShare = 0.9f; // a dedicated healer tops minions up

    // The healing player heals the most hurt minion below 90% with the strongest heal that is ready and affordable.
    private static bool TryHeal(Fighter healer, List<Fighter> allies, float t)
    {
        Fighter patient = allies.Where(a => a.Alive && a.IsMinion && a.HP < a.MaxHP * HealBelowShare).OrderBy(a => a.HP / a.MaxHP).FirstOrDefault();
        if (patient == null) return false;
        List<Ability> ready = healer.Heals.Where(h => healer.ReadyAt[h] <= t).ToList();
        if (ready.Count == 0) return false;
        healer.HealAttempts++;
        Ability heal = ready.Where(h => HealCost(healer, h) <= AvailableFor(healer, h)).OrderByDescending(TotalHeal).FirstOrDefault();
        if (heal == null)
        {
            healer.HealsStarved++;
            return false;
        }
        PayHealCost(healer, heal);
        healer.ReadyAt[heal] = t + heal.Cooldown;
        float before = patient.HP;
        patient.HP = Mathf.Min(patient.MaxHP, patient.HP + heal.TargetEffects.Heal.Value * healAmountScale);
        healer.HealingDone += patient.HP - before;
        float healSeconds = AbilityStrength.TargetOverTimeSeconds(heal);
        if (heal.TargetEffects.HealOverTime.Value > 0 && healSeconds > 0)
        {
            float perTick = heal.TargetEffects.HealOverTime.Value * healAmountScale;
            patient.Dots.Add((-perTick, t + healSeconds));
            healer.HealingDone += perTick * healSeconds / patient.TickSeconds;
        }
        healer.HealsCast++;
        return true;
    }

    private static float TotalHeal(Ability h) => h.TargetEffects.Heal.Value + h.TargetEffects.HealOverTime.Value * Mathf.Max(1f, AbilityStrength.TargetOverTimeSeconds(h));
    private static float HealCost(Fighter healer, Ability h) => h.Cost * healCostScale;
    // Some heals cost hitpoints (e.g. Flash Heal): the healer keeps at least half of theirs.
    private static float AvailableFor(Fighter healer, Ability h) => h.CostType == AttributeType.CurrentHitpoints ? healer.HP - healer.MaxHP * 0.5f : healer.Power;
    private static void PayHealCost(Fighter healer, Ability h)
    {
        if (h.CostType == AttributeType.CurrentHitpoints) healer.HP -= HealCost(healer, h);
        else healer.Power -= HealCost(healer, h);
    }

    /// <summary>
    /// Novice waves one after another, a wave every SecondsPerWave, the minion resting (regenerating) between them.
    /// Returns how many waves it got through before it fell (up to maxWaves).
    /// </summary>
    private static int WavesSurvived(Inputs inputs, Fighter minion, Fighter player, int maxWaves)
    {
        List<Fighter> allies = new() { minion };
        if (player != null) allies.Add(player);
        minion.HP = minion.MaxHP;
        minion.Power = minion.MaxPower;
        if (player != null) { player.HP = player.MaxHP; player.Power = player.MaxPower; }
        for (int wave = 0; wave < maxWaves; wave++)
        {
            FightOutcome outcome = Fight(allies, NoviceWave(inputs), carryOver: true);
            if (!minion.Alive || !outcome.AlliesWon) return wave;
            // Rest until the next wave: regeneration ticks only.
            float rest = Mathf.Max(0f, inputs.SpawnInfo.SecondsPerWave - outcome.Seconds);
            foreach (Fighter f in allies)
            {
                f.Dots.Clear();
                int ticks = Mathf.FloorToInt(rest / f.TickSeconds);
                f.HP = Mathf.Min(f.MaxHP, f.HP + f.HealthRegenPerTick * ticks);
                f.Power = Mathf.Min(f.MaxPower, f.Power + f.PowerRegenPerTick * ticks);
            }
        }
        return maxWaves;
    }

    // As CreatureAbilityHandler.SelectAbility: a random attack that is off cooldown and affordable.
    private static void TryAttack(Fighter f, Fighter target, float t)
    {
        if (f.Attacks.Count == 0) return;
        f.Attempts++;
        List<Ability> ready = f.Attacks.Where(a => f.ReadyAt[a] <= t).ToList();
        List<Ability> castable = ready.Where(a => f.Power >= a.Cost).ToList();
        if (castable.Count == 0)
        {
            if (ready.Count > 0) f.Starved++;
            return;
        }
        Ability ability = castable[Random.Range(0, castable.Count)];
        f.Power -= ability.Cost;
        f.ReadyAt[ability] = t + ability.Cooldown;
        f.Casts++;
        f.DamageDealt += Hit(f, target, ability, t);
    }

    // As CombatStatHandler.ApplyDamage / ApplyDamageOverTime. Returns the harm done (expected, counting the damage over time).
    private static float Hit(Fighter caster, Fighter target, Ability ability, float t)
    {
        float scale = ability.ElementTypes.Count > 0 ? CombatStatHandler.CasterAffinityDamageScale(AffinityOf(caster, ability.ElementTypes[0])) : 1f;
        float baseDamage = ability == defaultAttack && defaultAttackDamage >= 0 ? defaultAttackDamage : ability.TargetEffects.Damage.Value;
        float direct = Mitigate(target, ability, baseDamage * scale);
        if (direct < 0) target.HP = Mathf.Min(target.MaxHP, target.HP - direct);
        else target.HP -= direct;

        float done = Mathf.Max(0f, direct);
        float dot = ability.TargetEffects.DamageOverTime.Value;
        // Areas burn only while the target is inside (see AbilityStrength.TargetOverTimeSeconds).
        float dotSeconds = AbilityStrength.TargetOverTimeSeconds(ability);
        if (dot > 0 && dotSeconds > 0)
        {
            float perTick = Mitigate(target, ability, dot * scale);
            target.Dots.Add((perTick, t + dotSeconds));
            done += Mathf.Max(0f, perTick) * dotSeconds / target.TickSeconds;
        }
        return done;
    }

    private static float AffinityOf(Fighter f, Element e) => e == Element.None ? 0f : f.Affinity.GetValueOrDefault(e);

    private static float Mitigate(Fighter target, Ability ability, float harm)
    {
        if (harm <= 0) return harm;
        foreach (Element e in ability.ElementTypes)
        {
            if (e == Element.None) continue;
            float s = CombatStatHandler.ResistanceDamageScale(AffinityOf(target, e));
            harm = harm >= 0 ? harm * s : harm * Mathf.Abs(s);
        }
        if (ability.PhysicalType != PhysicalType.None && harm > 0)
            harm *= Mathf.Max(0f, CombatStatHandler.ResistanceDamageScale(target.Armor.GetValueOrDefault(ability.PhysicalType)));
        return harm;
    }
    #endregion

    #region Scenarios
    private class FightResult
    {
        public string Scenario, Variant, Opponents;
        public int Fights;
        public double AlliesWon, PlayerSurvived, MinionSurvived, TimedOut, MedianSeconds, MinionStarved, MinionCastsPerMinute, MinionDps, PlayerDamageTaken;
        public double MeanWavesSurvived = -1, ShareSurvivingAllWaves = -1;
        public double HealingPerSecond = -1, HealsPerFight = -1, HealerStarved = -1;
    }

    private const int WavesInARow = 10;
    private const int WaveRunsPerRow = 300;

    private static FightResult RunWaves(Inputs inputs, string scenario, string variant, System.Func<(Fighter minion, Fighter player)> setup)
    {
        List<int> waves = new();
        for (int i = 0; i < WaveRunsPerRow; i++)
        {
            var (minion, player) = setup();
            waves.Add(WavesSurvived(inputs, minion, player, WavesInARow));
        }
        return new FightResult
        {
            Scenario = scenario,
            Variant = variant,
            Opponents = $"{WavesInARow} Novice waves in a row",
            Fights = waves.Count,
            MeanWavesSurvived = waves.Average(),
            ShareSurvivingAllWaves = waves.Count(w => w >= WavesInARow) / (double)waves.Count
        };
    }

    private static List<FightResult> RunFights(Inputs inputs)
    {
        List<FightResult> results = new();
        defaultAttack = inputs.Library?.defaultAttack;
        Element playerElement = inputs.Profile != null ? inputs.Profile.GetSelectableElements().FirstOrDefault() : Element.Cold;
        MinionBuild[] builds =
        {
            new() { Name = "Starter minion" },
            new() { Name = "Minion +50 organ", OrganMass = 50 },
            new() { Name = "Minion +100 core", CorePower = 100 },
            new() { Name = $"Minion +50 organ +100 core, 50 {playerElement}", OrganMass = 50, CorePower = 100, Element = playerElement, Affinity = 50, AddElementalMelee = true },
        };
        Ability fireBall = inputs.Abilities.FirstOrDefault(a => a.Name == "Fire Ball");
        Ability firstAid = inputs.Abilities.FirstOrDefault(a => a.Name == "First-Aid");

        // The player on their own: how long they last, and what one learned attack does.
        for (int level = 0; level <= 3; level++)
        {
            int l = level;
            results.Add(RunRow("Player alone, no attack", "-", $"1 creature L{l}", () => (new() { PlayerFighter(inputs, null) }, new() { EnemyFighter(inputs, RandomCreature(inputs), l) })));
            if (fireBall != null)
                results.Add(RunRow($"Player alone with {fireBall.Name}", "-", $"1 creature L{l}", () => (new() { PlayerFighter(inputs, fireBall) }, new() { EnemyFighter(inputs, RandomCreature(inputs), l) })));
        }

        // The player as the healer (their main role): each minion build with a healing kit, against elites and waves.
        Ability healingOrb = inputs.Abilities.FirstOrDefault(a => a.Name == "Healing Orb");
        List<(string name, Ability[] heals)> kits = new();
        if (firstAid != null) kits.Add(($"healer: {firstAid.Name}", new[] { firstAid }));
        if (firstAid != null && healingOrb != null) kits.Add(($"healer: {firstAid.Name} + {healingOrb.Name}", new[] { firstAid, healingOrb }));
        SustainVariant[] healerVariants = Variants.Where(v => v.Name == "Current" || v.Name.StartsWith("Minion power regen")).ToArray();
        foreach (SustainVariant variant in healerVariants)
            foreach ((string kitName, Ability[] heals) in kits)
                foreach (MinionBuild build in builds)
                {
                    string scenario = $"{build.Name} + {kitName}";
                    for (int level = 0; level <= 3; level++)
                    {
                        int l = level;
                        results.Add(RunHealed(inputs, scenario, variant, $"1 creature L{l}", build, heals, () => new() { EnemyFighter(inputs, RandomCreature(inputs), l) }));
                    }
                    results.Add(RunHealed(inputs, scenario, variant, "3 L0 creatures at once", build, heals, () => Enumerable.Range(0, 3).Select(_ => EnemyFighter(inputs, RandomCreature(inputs), 0)).ToList()));
                    results.Add(RunWaves(inputs, scenario, variant.Name, () => (MinionFighter(inputs, build, variant), Healer(inputs, heals))));
                }

        // Creatures spawned for a more advanced party (their extra abilities follow the party's level), healer included.
        SustainVariant current = Variants[0];
        foreach (int partyLevel in new[] { 3, 5 })
        {
            simulatedPartyLevel = partyLevel;
            string label = $"Party level {partyLevel}";
            Ability[] kit = healingOrb != null && firstAid != null ? new[] { firstAid, healingOrb } : new[] { firstAid };
            foreach (MinionBuild build in new[] { builds[0], builds[3] })
            {
                string scenario = $"{build.Name} [{label}]";
                string healed = $"{build.Name} + healer: {string.Join(" + ", kit.Where(h => h != null).Select(h => h.Name))} [{label}]";
                for (int level = 2; level <= 3; level++)
                {
                    int l = level;
                    results.Add(RunRow(scenario, current.Name, $"1 creature L{l}", () => (new() { MinionFighter(inputs, build, current) }, new() { EnemyFighter(inputs, RandomCreature(inputs), l) })));
                    results.Add(RunHealed(inputs, healed, current, $"1 creature L{l}", build, kit, () => new() { EnemyFighter(inputs, RandomCreature(inputs), l) }));
                }
                results.Add(RunWaves(inputs, healed, current.Name, () => (MinionFighter(inputs, build, current), Healer(inputs, kit))));
            }
        }
        simulatedPartyLevel = 1;

        // What-if: a weaker default attack (Slash), which every Map1 creature and every starter minion uses.
        if (defaultAttack != null)
        {
            Ability[] firstAidKit = { firstAid };
            Ability[] orbKit = healingOrb != null ? new[] { firstAid, healingOrb } : firstAidKit;
            foreach (float damage in new[] { defaultAttack.TargetEffects.Damage.Value, 30f, 20f })
            {
                defaultAttackDamage = damage;
                string label = $"{defaultAttack.Name} {damage}";
                results.Add(RunRow($"Player alone, no attack [{label}]", "-", "1 creature L0", () => (new() { PlayerFighter(inputs, null) }, new() { EnemyFighter(inputs, RandomCreature(inputs), 0) })));
                results.Add(RunRow($"Starter minion, no healer [{label}]", "Current", "1 creature L0", () => (new() { MinionFighter(inputs, builds[0], Variants[0]) }, new() { EnemyFighter(inputs, RandomCreature(inputs), 0) })));
                results.Add(RunWaves(inputs, $"Starter minion, no healer [{label}]", "Current", () => (MinionFighter(inputs, builds[0], Variants[0]), null)));
                foreach ((string kitName, Ability[] kit) in new[] { ("healer: First-Aid", firstAidKit), ("healer: First-Aid + Healing Orb", orbKit) })
                    foreach (MinionBuild build in new[] { builds[0], builds[3] })
                    {
                        string scenario = $"{build.Name} + {kitName} [{label}]";
                        foreach (int level in new[] { 0, 2, 3 })
                        {
                            int l = level;
                            results.Add(RunHealed(inputs, scenario, Variants[0], $"1 creature L{l}", build, kit, () => new() { EnemyFighter(inputs, RandomCreature(inputs), l) }));
                        }
                        results.Add(RunHealed(inputs, scenario, Variants[0], "3 L0 creatures at once", build, kit, () => Enumerable.Range(0, 3).Select(_ => EnemyFighter(inputs, RandomCreature(inputs), 0)).ToList()));
                        results.Add(RunWaves(inputs, scenario, "Current", () => (MinionFighter(inputs, build, Variants[0]), Healer(inputs, kit))));
                    }
            }
            defaultAttackDamage = -1f;
        }

        foreach (SustainVariant variant in Variants)
            foreach (MinionBuild build in builds)
            {
                for (int level = 0; level <= 3; level++)
                {
                    int l = level;
                    results.Add(RunRow(build.Name, variant.Name, $"1 creature L{l}", () => (new() { MinionFighter(inputs, build, variant) }, new() { EnemyFighter(inputs, RandomCreature(inputs), l) })));
                }
                // A Novice wave against the minion with the player behind it.
                results.Add(RunRow($"{build.Name} + player", variant.Name, "Novice wave", () =>
                    (new() { MinionFighter(inputs, build, variant), PlayerFighter(inputs, null) }, NoviceWave(inputs))));
                // Waves one after another: the minion has only its regeneration (and a healing player) between them.
                results.Add(RunWaves(inputs, build.Name, variant.Name, () => (MinionFighter(inputs, build, variant), null)));
                if (firstAid != null)
                    results.Add(RunWaves(inputs, $"{build.Name} + player healing ({firstAid.Name})", variant.Name, () =>
                        (MinionFighter(inputs, build, variant), Healer(inputs, firstAid))));
                // Three creatures in a row with no rest: how long a minion keeps going.
                results.Add(RunRow(build.Name, variant.Name, "3 L0 creatures at once", () =>
                    (new() { MinionFighter(inputs, build, variant) }, Enumerable.Range(0, 3).Select(_ => EnemyFighter(inputs, RandomCreature(inputs), 0)).ToList())));
            }
        return results;
    }

    private static Creature RandomCreature(Inputs inputs) => inputs.Pool[Random.Range(0, inputs.Pool.Count)];

    private static Fighter Healer(Inputs inputs, params Ability[] heals)
    {
        Fighter healer = PlayerFighter(inputs, null);
        healer.Name = "Player (healer)";
        healer.Heals.AddRange(heals.Where(h => h != null));
        healer.PowerRegenPerTick *= healerPowerRegenScale;
        return healer;
    }

    /// <summary>A minion with the healing player behind it; also records how much the player healed.</summary>
    private static FightResult RunHealed(Inputs inputs, string scenario, SustainVariant variant, string opponents, MinionBuild build, Ability[] heals, System.Func<List<Fighter>> enemies)
    {
        List<float> healingPerSecond = new(), healsCast = new(), starved = new();
        FightResult result = RunRow(scenario, variant.Name, opponents, () =>
        {
            Fighter healer = Healer(inputs, heals);
            lastHealer = healer;
            return (new() { MinionFighter(inputs, build, variant), healer }, enemies());
        }, outcome =>
        {
            if (lastHealer == null || outcome.Seconds <= 0) return;
            healingPerSecond.Add(lastHealer.HealingDone / outcome.Seconds);
            healsCast.Add(lastHealer.HealsCast);
            if (lastHealer.HealAttempts > 0) starved.Add(lastHealer.HealsStarved / (float)lastHealer.HealAttempts);
        });
        result.HealingPerSecond = healingPerSecond.Count > 0 ? healingPerSecond.Average() : 0;
        result.HealsPerFight = healsCast.Count > 0 ? healsCast.Average() : 0;
        result.HealerStarved = starved.Count > 0 ? starved.Average() : 0;
        return result;
    }
    private static Fighter lastHealer;

    private static List<Fighter> NoviceWave(Inputs inputs)
    {
        // As EnemySpawnHandler: the minimum per wave plus a level roll, each creature with its own level.
        int count = Mathf.Max(1, inputs.SpawnInfo.MinimumCreaturesPerWave) + BalanceSettings_SO.Current.CreatureLevelForRoll(Difficulty.Novice, Random.Range(0, 100));
        return Enumerable.Range(0, count).Select(_ => EnemyFighter(inputs, RandomCreature(inputs), BalanceSettings_SO.Current.CreatureLevelForRoll(Difficulty.Novice, Random.Range(0, 100)))).ToList();
    }

    private static FightResult RunRow(string scenario, string variant, string opponents, System.Func<(List<Fighter> allies, List<Fighter> enemies)> setup,
        System.Action<FightOutcome> afterEach = null)
    {
        List<FightOutcome> outcomes = new();
        for (int i = 0; i < FightsPerRow; i++)
        {
            var (allies, enemies) = setup();
            FightOutcome outcome = Fight(allies, enemies);
            afterEach?.Invoke(outcome);
            outcomes.Add(outcome);
        }
        List<float> seconds = outcomes.Select(o => o.Seconds).OrderBy(s => s).ToList();
        return new FightResult
        {
            Scenario = scenario,
            Variant = variant,
            Opponents = opponents,
            Fights = outcomes.Count,
            AlliesWon = outcomes.Average(o => o.AlliesWon ? 1 : 0),
            PlayerSurvived = outcomes.Average(o => o.PlayerSurvived ? 1 : 0),
            MinionSurvived = outcomes.Average(o => o.MinionSurvived ? 1 : 0),
            TimedOut = outcomes.Average(o => o.TimedOut ? 1 : 0),
            MedianSeconds = seconds[seconds.Count / 2],
            MinionStarved = outcomes.Average(o => o.MinionStarvedShare),
            MinionCastsPerMinute = outcomes.Average(o => o.MinionCastsPerMinute),
            MinionDps = outcomes.Average(o => o.MinionDamagePerSecond),
            PlayerDamageTaken = outcomes.Average(o => o.PlayerDamageTaken)
        };
    }
    #endregion

    /// <summary>
    /// What-ifs for the healing player, their main role: starting kits (First-Aid, Healing Orb, both) with heals that are
    /// bigger, cheaper, or backed by more power regeneration, against single creatures, three at once and waves.
    /// </summary>
    private static List<FightResult> RunHealerWhatIfs(Inputs inputs)
    {
        List<FightResult> results = new();
        defaultAttack = inputs.Library?.defaultAttack;
        Element playerElement = inputs.Profile != null ? inputs.Profile.GetSelectableElements().FirstOrDefault() : Element.Cold;
        MinionBuild[] builds =
        {
            new() { Name = "Starter minion" },
            new() { Name = $"Minion +50 organ +100 core, 50 {playerElement}", OrganMass = 50, CorePower = 100, Element = playerElement, Affinity = 50, AddElementalMelee = true },
        };
        Ability firstAid = inputs.Abilities.FirstOrDefault(a => a.Name == "First-Aid");
        Ability healingOrb = inputs.Abilities.FirstOrDefault(a => a.Name == "Healing Orb");
        List<(string name, Ability[] heals)> kits = new();
        if (firstAid != null) kits.Add((firstAid.Name, new[] { firstAid }));
        if (healingOrb != null) kits.Add((healingOrb.Name, new[] { healingOrb }));
        if (firstAid != null && healingOrb != null) kits.Add(($"{firstAid.Name} + {healingOrb.Name}", new[] { firstAid, healingOrb }));
        (float heal, float cost, float regen)[] whatIfs =
        {
            (1f, 1f, 1f), (1.5f, 1f, 1f), (2f, 1f, 1f), (1f, 0.5f, 1f), (1f, 1f, 2f), (1.5f, 1f, 2f), (2f, 1f, 2f), (1.5f, 0.5f, 1f),
        };
        SustainVariant current = Variants[0];
        try
        {
            foreach ((float heal, float cost, float regen) in whatIfs)
            {
                healAmountScale = heal; healCostScale = cost; healerPowerRegenScale = regen;
                string variant = $"heal x{F(heal, 1)}, cost x{F(cost, 1)}, player power regen x{F(regen, 0)}";
                foreach ((string kitName, Ability[] kit) in kits)
                    foreach (MinionBuild build in builds)
                    {
                        string scenario = $"{build.Name} + healer: {kitName}";
                        foreach (int level in new[] { 1, 2, 3 })
                        {
                            int l = level;
                            results.Add(RunHealed(inputs, scenario, current, $"1 creature L{l}", build, kit, () => new() { EnemyFighter(inputs, RandomCreature(inputs), l) }));
                        }
                        results.Add(RunHealed(inputs, scenario, current, "3 L0 creatures at once", build, kit, () => Enumerable.Range(0, 3).Select(_ => EnemyFighter(inputs, RandomCreature(inputs), 0)).ToList()));
                        results.Add(RunWaves(inputs, scenario, current.Name, () => (MinionFighter(inputs, build, current), Healer(inputs, kit))));
                        foreach (FightResult r in results.Skip(results.Count - 5)) r.Variant = variant;
                    }
            }
        }
        finally
        {
            healAmountScale = healCostScale = healerPowerRegenScale = 1f;
        }
        return results;
    }

    #region Output
    private static string FightTable(List<FightResult> results)
    {
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Scenario", "SustainVariant", "Opponents", "Fights", "AlliesWin", "PlayerSurvives", "MinionSurvives", "TimedOut",
            "MedianSeconds", "MinionStarvedShare", "MinionCastsPerMinute", "MinionDPS", "PlayerDamageTaken", "MeanWavesSurvived", "SurvivesAllWaves",
            "HealerHealingPerSecond", "HealsPerFight", "HealerOutOfPowerShare" }));
        foreach (FightResult r in results)
            sb.AppendLine(Csv(new object[] { r.Scenario, r.Variant, r.Opponents, r.Fights, F(r.AlliesWon), F(r.PlayerSurvived), F(r.MinionSurvived), F(r.TimedOut),
                F(r.MedianSeconds, 1), F(r.MinionStarved), F(r.MinionCastsPerMinute, 1), F(r.MinionDps, 1), F(r.PlayerDamageTaken, 1),
                r.MeanWavesSurvived >= 0 ? F(r.MeanWavesSurvived, 1) : "", r.ShareSurvivingAllWaves >= 0 ? F(r.ShareSurvivingAllWaves) : "",
                r.HealingPerSecond >= 0 ? F(r.HealingPerSecond, 1) : "", r.HealsPerFight >= 0 ? F(r.HealsPerFight, 1) : "",
                r.HealerStarved >= 0 ? F(r.HealerStarved) : "" }));
        return sb.ToString();
    }

    private static string FightSummary(Inputs inputs, List<FightResult> results)
    {
        StringBuilder sb = new();
        sb.AppendLine();
        sb.AppendLine($"## Fights ({FightsPerRow} per row; no movement or misses, see fights.csv)");
        sb.AppendLine($"- Player: {inputs.Player.MaxHP} HP, {inputs.Player.MaxPower} power, regen {F(inputs.Player.HealthRegenPerTick)} HP / {F(inputs.Player.PowerRegenPerTick)} power per {F(inputs.Player.TickSeconds)}s");
        sb.AppendLine($"- Minion prefab: {inputs.Minion.MaxHP} HP, {inputs.Minion.MaxPower} power, regen {F(inputs.Minion.HealthRegenPerTick)} HP / {F(inputs.Minion.PowerRegenPerTick)} power per {F(inputs.Minion.TickSeconds)}s");
        sb.AppendLine();
        sb.AppendLine("| Scenario | Variant | Opponents | Allies win | Player survives | Minion survives | Median s | Minion starved |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (FightResult r in results.Where(r => r.MeanWavesSurvived < 0 && !r.Scenario.Contains("healer:") && r.Opponents != "1 creature L1" && (r.Opponents != "1 creature L2" || r.Scenario.Contains("["))))
            sb.AppendLine($"| {r.Scenario} | {r.Variant} | {r.Opponents} | {F(r.AlliesWon)} | {F(r.PlayerSurvived)} | {F(r.MinionSurvived)} | {F(r.MedianSeconds, 1)} | {F(r.MinionStarved)} |");
        sb.AppendLine();
        sb.AppendLine("### The player as healer (their main role): minion + healing player");
        sb.AppendLine("| Minion + healer | Variant | Opponents | Allies win | Median s | Healing per s | Heals per fight | Waves survived (of 10) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (FightResult r in results.Where(r => r.Scenario.Contains("healer:")))
            sb.AppendLine($"| {r.Scenario} | {r.Variant} | {r.Opponents} | {(r.MeanWavesSurvived >= 0 ? "" : F(r.AlliesWon))} | {(r.MeanWavesSurvived >= 0 ? "" : F(r.MedianSeconds, 1))} | {(r.HealingPerSecond >= 0 ? F(r.HealingPerSecond, 1) : "")} | {(r.HealsPerFight >= 0 ? F(r.HealsPerFight, 1) : "")} | {(r.MeanWavesSurvived >= 0 ? $"{F(r.MeanWavesSurvived, 1)} ({F(r.ShareSurvivingAllWaves)} all)" : "")} |");
        sb.AppendLine();
        sb.AppendLine($"### Minion sustain: Novice waves in a row (a wave every {inputs.SpawnInfo.SecondsPerWave}s, regeneration only in between)");
        sb.AppendLine($"| Minion | Variant | Mean waves survived (of {WavesInARow}) | Survives all |");
        sb.AppendLine("|---|---|---|---|");
        foreach (FightResult r in results.Where(r => r.MeanWavesSurvived >= 0 && !r.Scenario.Contains("healer:")))
            sb.AppendLine($"| {r.Scenario} | {r.Variant} | {F(r.MeanWavesSurvived, 1)} | {F(r.ShareSurvivingAllWaves)} |");
        return sb.ToString();
    }
    #endregion
}
