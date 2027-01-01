using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// -mpFormulaEffects (with -mpRole offline and a generated world): gives the player each Formula in turn and measures what
/// it does: EFFECT lines say PASS or FAIL, with the numbers. The last line counts the failures.
/// </summary>
public partial class MultiplayerSmokeTest
{
    private static bool checkFormulaEffects;
    private static int effectFailures;
    private const FormulaRarity Tested = FormulaRarity.Rare;

    private static void Check(string what, bool passed, string detail)
    {
        if (!passed) effectFailures++;
        Log($"EFFECT {(passed ? "PASS" : "FAIL")} {what}: {detail}");
    }

    private static bool Near(float value, float expected) => Mathf.Abs(value - expected) <= 0.02f * Mathf.Max(1f, Mathf.Abs(expected));
    private static void CheckNear(string what, float value, float expected) => Check(what, Near(value, expected), $"{value:0.###}, expected {expected:0.###}");

    private static Formula_SO Named(string title) => GameCatalog.Current.Formulas.First(formula => formula.Title == title);

    // Only this Formula works from now on (as after loading a save: nothing is taken anew), with its stats and slots applied.
    private static IEnumerator Only(params Formula_SO[] formulas)
    {
        PlayerFormulas.Local.Load(formulas.Select(formula => new FormulaRecord { id = formula.Id, rarity = Tested }).ToList());
        yield return new WaitForSecondsRealtime(0.7f);
    }

    private static IEnumerator Take(Formula_SO formula)
    {
        PlayerFormulas.Local.Load(new List<FormulaRecord>());
        PlayerFormulas.Local.Add(formula, Tested);
        yield return new WaitForSecondsRealtime(0.7f);
    }

    // How much one hit or heal does to a target that has room for it.
    private static float Effect(Ability ability, LivingBeing caster, LivingBeing target)
    {
        target.SetAttribute(AttributeType.CurrentHitpoints, target.GetAttribute(AttributeType.MaxHitpoints) / 2f);
        float before = target.GetAttribute(AttributeType.CurrentHitpoints);
        CombatStatHandler.HandleEffectPackage(ability, caster, target, ability.TargetEffects);
        return Mathf.Abs(target.GetAttribute(AttributeType.CurrentHitpoints) - before);
    }

    private static string Slotted(LivingBeing being) =>
        string.Join(", ", being.abilityHandler.SlottedAbilities.Where(slotted => slotted.ability != null).Select(slotted => slotted.ability.Name));

    private IEnumerator CheckFormulaEffects()
    {
        while (PlayerStats.Instance == null || WorldGenerator.Instance == null || WorldGenerator.Instance.Layout == null || AlchemyHandler.Instance == null) yield return null;
        yield return new WaitForSecondsRealtime(6f);
        Application.logMessageReceived += (text, trace, type) => { if (type is LogType.Exception or LogType.Error) Check("no errors", false, $"{text} {trace}"); };
        PlayerStats me = PlayerStats.Instance;
        Element[] elements = ((Element[])System.Enum.GetValues(typeof(Element))).Where(element => element != Element.None).ToArray();
        void ResetAffinities() { foreach (Element element in elements) me.SetAffinity(element, element == Element.Heat ? 60 : 40); }

        // Someone to hit, who stands it.
        GameObject prefab = FindObjectsByType<SpawnLocationInfo>(FindObjectsSortMode.None).SelectMany(point => point.Creatures).First(creature => creature != null);
        EnemyStats NewEnemy()
        {
            EnemyStats made = Instantiate(prefab, AlchemyHandler.SpotBeside(me.transform, 6f, 3), Quaternion.identity).GetComponent<EnemyStats>();
            made.GetComponent<AIStateHandler>().enabled = false;
            made.SetAttribute(AttributeType.MaxHitpoints, 100000f);
            foreach (Element element in elements) made.SetAffinity(element, 0);
            return made;
        }
        EnemyStats enemy = NewEnemy();
        me.SetControllableMinions(6);
        if (AlchemyHandler.Instance.activeMinions.Count == 0) UseSharedSystems();
        yield return new WaitForSecondsRealtime(1f);
        MinionStats minion = (MinionStats)AlchemyHandler.Instance.activeMinions[0];
        GuardStats guard = GuardStats.All[0];
        ResetAffinities();
        // Room for whole heals.
        me.SetAttribute(AttributeType.MaxHitpoints, 1000f);
        minion.SetAttribute(AttributeType.MaxHitpoints, 1000f);

        IReadOnlyList<Ability> all = GameCatalog.Current.Abilities;
        Ability fire = all.First(ability => ability is ProjectileAbility and not TurretAbility && ability.AbilityTypeTag == AbilityTypeTag.DebuffsTarget && ability.ElementTypes.Contains(Element.Heat) && ability.TargetEffects.Damage.Value > 0);
        Ability heal = all.First(ability => ability is TargetMouseAbility && ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget && ability.TargetEffects.Heal.Value > 0);
        Ability physical = all.First(ability => ability.PhysicalType != PhysicalType.None && ability.TargetEffects.Damage.Value > 0);
        StatusEffects overheated = GameCatalog.StatusEffectOfType(StatusEffectType.Overheated);

        // What things are without any Formula.
        yield return Only();
        float minionHit = Effect(fire, minion, enemy), guardHit = Effect(fire, guard, enemy), myHit = Effect(fire, me, enemy);
        float myHeal = Effect(heal, me, minion), minionHeal = Effect(heal, minion, me), hitOnMe = Effect(physical, enemy, me);
        float guardHealth = guard.GetAttribute(AttributeType.MaxHitpoints), minionHealth = minion.GetAttribute(AttributeType.MaxHitpoints);
        Log($"EFFECT base: minion {minionHit}, guard {guardHit}, me {myHit}, my heal {myHeal}, minion's heal {minionHeal}, hit on me {hitOnMe}");

        yield return Only(Named("Steam Engine"));
        StatKey attackSpeed = StatKey.Movement(MovementAttributes.AttackSpeed);
        Effect(fire, minion, enemy);
        CheckNear("Steam Engine on a healthy enemy", minion.Modifiers.Percent(attackSpeed), 0f);
        enemy.SE_Handler.AlterStatusEffectList(overheated, true);
        Effect(fire, minion, enemy);
        Effect(fire, minion, enemy);
        CheckNear("Steam Engine attack speed after two hits", minion.Modifiers.Percent(attackSpeed), 0.3f);
        CheckNear("Steam Engine move speed", minion.Modifiers.Percent(StatKey.Movement(MovementAttributes.MovementSpeed)), 0.3f);
        // Healthy again, so that the minion's own attacks do not renew it.
        enemy.SE_Handler.AlterStatusEffectList(overheated, false);
        yield return new WaitForSeconds(3.3f);
        CheckNear("Steam Engine is over after 3 s", minion.Modifiers.Percent(attackSpeed), 0f);

        yield return Only(Named("Mitosis"));
        int minions = AlchemyHandler.Instance.activeMinions.Count;
        FormulaHooks.LevelledUp(4);
        yield return new WaitForSecondsRealtime(0.5f);
        CheckNear("Mitosis at level 4", AlchemyHandler.Instance.activeMinions.Count, minions);
        FormulaHooks.LevelledUp(6);
        yield return new WaitForSecondsRealtime(0.5f);
        CheckNear("Mitosis at level 6", AlchemyHandler.Instance.activeMinions.Count, minions + 1);
        CheckNear("Mitosis: recycling the copy gives", AlchemyHandler.RecycleReturn((MinionStats)AlchemyHandler.Instance.activeMinions[^1]).Values.Sum(), 0f);
        me.SetControllableMinions(AlchemyHandler.Instance.activeMinions.Count);
        FormulaHooks.LevelledUp(9);
        yield return new WaitForSecondsRealtime(0.5f);
        CheckNear("Mitosis without room", AlchemyHandler.Instance.activeMinions.Count, minions + 1);

        yield return Only(Named("Fortified"));
        CheckNear("Fortified: guard's Heat affinity", guard.GetAffinityValue(Element.Heat) - guard.GetBaseAffinity(Element.Heat), 36f);
        me.SetAffinity(Element.Cold, 200);
        yield return new WaitForSecondsRealtime(0.7f);
        CheckNear("Fortified: after Cold is strongest, Heat", guard.GetAffinityValue(Element.Heat) - guard.GetBaseAffinity(Element.Heat), 0f);
        CheckNear("Fortified: and Cold, at its limit", guard.GetAffinityValue(Element.Cold) - guard.GetBaseAffinity(Element.Cold), 90f);
        ResetAffinities();
        yield return Only();
        CheckNear("Fortified: given back", guard.GetAffinityValue(Element.Cold), guard.GetBaseAffinity(Element.Cold));

        yield return Only(Named("Amplified"));
        CheckNear("Amplified: guard's elemental hit", Effect(fire, guard, enemy) / guardHit, 1f + 0.75f * 0.6f);
        CheckNear("Amplified: minion's hit", Effect(fire, minion, enemy) / minionHit, 1f);

        yield return Only(Named("Carnivore"));
        float grown = minion.GetBaseAttribute(AttributeType.MaxHitpoints);
        EnemyStats prey = NewEnemy();
        yield return null;
        prey.SetAttribute(AttributeType.CurrentHitpoints, 1f);
        CombatStatHandler.HandleEffectPackage(fire, minion, prey, fire.TargetEffects);
        Check("Carnivore: the prey fell", prey.Dead, "");
        CheckNear("Carnivore: max health after a final hit", minion.GetBaseAttribute(AttributeType.MaxHitpoints), grown + 3f);
        minion.Die();
        CheckNear("Carnivore: max health after falling", minion.GetBaseAttribute(AttributeType.MaxHitpoints), Mathf.Max(50f, grown + 3f - 15f));
        minion.Resurrect();
        minion.SetAttribute(AttributeType.MaxHitpoints, grown);
        yield return new WaitForSecondsRealtime(1f);

        int Mods() => AbilityModHandler.Instance.ModdedAbilities.Values.Sum(mod => System.Enum.GetValues(typeof(AbilityModTypes)).Cast<AbilityModTypes>().Count(type => mod.GetModdedAttribute(type) != 0));
        int modsBefore = Mods();
        yield return Take(Named("Sociopath"));
        CheckNear("Sociopath: guard's max health", guard.GetAttribute(AttributeType.MaxHitpoints), guardHealth * 0.1f);
        VillagerStats villager = VillagerStats.All[0];
        CheckNear("Sociopath: villager's max health", villager.GetAttribute(AttributeType.MaxHitpoints), villager.GetBaseAttribute(AttributeType.MaxHitpoints) * 0.1f);
        Check("Sociopath: mods", Mods() > modsBefore, $"{Mods() - modsBefore} attributes changed (1 or 2)");
        yield return Only();
        CheckNear("Sociopath: given back", guard.GetAttribute(AttributeType.MaxHitpoints), guardHealth);
        AbilityModHandler.Instance.ModdedAbilities.Clear();

        foreach (ElementScholar scholar in GameCatalog.Current.Formulas.OfType<ElementScholar>())
        {
            ResetAffinities();
            yield return Only();
            Element element = scholar.Elements[0];
            Element other = element == Element.Heat ? Element.Water : Element.Heat;
            float health = me.GetAttribute(AttributeType.MaxHitpoints), power = me.GetAttribute(AttributeType.MaxPower), speed = me.movementScript.MovementSpeed;
            float dash = me.movementScript.DashCoolDown, cooldown = me.abilityHandler.GetCooldownDuration(fire), otherBefore = me.GetAffinityValue(other);
            foreach (PhysicalType type in new[] { PhysicalType.Slashing }) me.ChangePhysicalResistance(type, 20 - me.GetPhysicalResistance(type));
            float affinity = me.GetBaseAffinity(element);
            int knowledge = me.Alchemy.GetElementalKnowledge(element);
            yield return Take(scholar);
            CheckNear($"{scholar.Title}: {element} affinity", me.GetAffinityValue(element), affinity + 100f);
            CheckNear($"{scholar.Title}: knowledge", me.Alchemy.GetElementalKnowledge(element), knowledge + 100);
            float hit = Effect(physical, enemy, me) / hitOnMe;
            string t = scholar.Title;
            CheckNear($"{t}: max health", me.GetAttribute(AttributeType.MaxHitpoints) / health, t == "Nuclear Physicist" ? 0.8f : 1f);
            CheckNear($"{t}: max power", me.GetAttribute(AttributeType.MaxPower) / power, t == "Neuroscientist" ? 0.85f : 1f);
            CheckNear($"{t}: walking pace", Mathf.Pow(me.movementScript.MovementSpeed / speed, 2f), t == "Cryologist" ? 0.9f : 1f);
            CheckNear($"{t}: dash recharge", me.movementScript.DashCoolDown / dash, t == "Geologist" ? 2f : 1f);
            CheckNear($"{t}: minion's max health", minion.GetAttribute(AttributeType.MaxHitpoints) / minionHealth, t == "Mycologist" ? 0.9f : 1f);
            CheckNear($"{t}: armor", me.GetPhysicalResistance(PhysicalType.Slashing), t == "Acid Chemist" ? 10f : 20f);
            CheckNear($"{t}: cast price", FormulaHooks.CastPriceShare(me, fire), t == "Pyrotechnician" ? 1.1f : 1f);
            CheckNear($"{t}: cooldown", me.abilityHandler.GetCooldownDuration(fire) / cooldown, t == "Electrical Engineer" ? 1.1f : 1f);
            CheckNear($"{t}: minion price", FormulaHooks.CraftPriceShare(CraftKind.Minion), t == "Dependent Reproduction" ? 1.3f : 1f);
            CheckNear($"{t}: ability price", FormulaHooks.CraftPriceShare(CraftKind.Ability), 1f);
            CheckNear($"{t}: other affinity", me.GetAffinityValue(other), t == "Bacteriologist" ? otherBefore / 2f : t == "Botanist" ? 25f : otherBefore);
            if (t == "Ophthalmologist") CheckNear($"{t}: Psychic and Earth", me.GetAffinityValue(Element.Psychic) + me.GetAffinityValue(Element.Earth), 50f);
            if (t == "Hydrologist") CheckNear($"{t}: Electricity and Cold", me.GetAffinityValue(Element.Electricity) + me.GetAffinityValue(Element.Cold), 50f);
            if (t == "Meteorologist") CheckNear($"{t}: physical hit", FormulaHooks.HarmLeft(me, physical, 100f), 115f);
            // In one frame, as heals and damage over time of the fights around come and go.
            float slowed = me.TotalHealthRegeneration;
            me.Formulas.Active[0].EndStatChanges();
            CheckNear($"{t}: health regeneration lost", (me.TotalHealthRegeneration - slowed) / me.HealthRegeneration, t == "Toxicologist" ? 0.5f : 0f);
            yield return Only(scholar);
            CheckNear($"{t}: affinity after loading", me.GetBaseAffinity(element), affinity + 100f);
            Check($"{t}: excludes the others", !me.Formulas.Accepts(Named("Specialist")) && !me.Formulas.Accepts(Named("Generalist")), "");
        }
        ResetAffinities();
        yield return Only();

        int knownInAll = elements.Sum(me.Alchemy.GetElementalKnowledge);
        Log($"EFFECT Specialist's card: {Named("Specialist").CardNote(me, Tested)}");
        yield return Take(Named("Specialist"));
        CheckNear("Specialist: knowledge in all", elements.Sum(me.Alchemy.GetElementalKnowledge), knownInAll * 1.15f);
        CheckNear("Specialist: elements known", elements.Count(element => me.Alchemy.GetElementalKnowledge(element) > 0), 1f);
        me.SetAffinity(Element.Heat, 150);
        yield return Only();
        Log($"EFFECT Generalist's card: {Named("Generalist").CardNote(me, Tested)}");
        yield return Take(Named("Generalist"));
        Check("Generalist: affinities and knowledge", elements.All(element => me.GetAffinityValue(element) == 60f && me.Alchemy.GetElementalKnowledge(element) == 60), "all 60");
        me.SetAffinity(Element.Heat, 150);
        CheckNear("Generalist: affinity limit", me.GetAffinityValue(Element.Heat), 70f);
        ResetAffinities();

        // Knows one ability for enemies and one for allies of every type, all minion slots and player slots in use.
        foreach (Ability ability in all.Where(ability => ability is not DashAbility && ability.Category != AbilityCategory.None).GroupBy(ability => (ability.Category, ability.AbilityTypeTag)).Select(group => group.First()))
            me.abilityHandler.LearnAbility(ability);
        PlayerAbilityHandler slots = (PlayerAbilityHandler)me.abilityHandler;
        void FillSlots()
        {
            List<Ability> known = me.abilityHandler.Abilities.Where(ability => ability is not DashAbility).ToList();
            for (int i = 0; i < PlayerAbilityHandler.SlotCount; i++) SummonSupportEvents.EventDeclarer.SlotChanged?.Invoke(i, known[i % known.Count]);
        }

        foreach (AbilityMastery mastery in GameCatalog.Current.Formulas.OfType<AbilityMastery>())
        {
            AbilityCategory type = System.Enum.Parse<AbilityCategory>(mastery.Title.Split(' ')[0]);
            yield return Only();
            FillSlots();
            List<Ability> ofType = me.abilityHandler.Abilities.Where(ability => ability.Category == type).ToList();
            if (ofType.Count == 0) { Check(mastery.Title, false, "no ability of the type"); continue; }
            SummonSupportEvents.EventDeclarer.SlotChanged?.Invoke(0, ofType[0]);
            float cooldown = me.abilityHandler.GetCooldownDuration(ofType[0]);
            yield return Only(mastery);
            Check($"{mastery.Title}: slots", slots.SlottedAbilities.All(slotted => slotted.ability == null || slotted.ability.Category == type) && slots.GetSlotOf(ofType[0]) == 0, Slotted(me));
            CheckNear($"{mastery.Title}: my hit", Effect(fire, me, enemy) / myHit, 1.9f);
            CheckNear($"{mastery.Title}: my heal", Effect(heal, me, minion) / myHeal, 1.9f);
            CheckNear($"{mastery.Title}: minion's hit", Effect(fire, minion, enemy) / minionHit, 1f);
            CheckNear($"{mastery.Title}: price", FormulaHooks.CastPriceShare(me, ofType[0]), 0.7f);
            CheckNear($"{mastery.Title}: cooldown", me.abilityHandler.GetCooldownDuration(ofType[0]) / cooldown, 0.7f);
            Check($"{mastery.Title}: offered", mastery.CanOffer(me) == ofType.Count >= 2, $"{ofType.Count} abilities of the type known");
        }

        yield return Only();
        FillSlots();
        yield return Only(Named("Pure Support"));
        Check("Pure Support: slots", me.Formulas.FilledSlots > 0 && slots.SlottedAbilities.All(slotted => slotted.ability == null || slotted.ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget), Slotted(me));
        CheckNear("Pure Support: my heal", Effect(heal, me, minion) / myHeal, 2f);

        FillSlots();
        yield return Only(Named("Pure Crafter"));
        CheckNear("Pure Crafter: slots in use", me.Formulas.FilledSlots, 0f);
        CheckNear("Pure Crafter: price of a minion and an ability", FormulaHooks.CraftPriceShare(CraftKind.Minion) + FormulaHooks.CraftPriceShare(CraftKind.Ability), 1f);
        bool allowed = FormulaHooks.AllowsSlot(me, fire, out string reason);
        Check("Pure Crafter: says why", !allowed, reason);

        yield return Only();
        FillSlots();
        string minionBefore = Slotted(minion);
        yield return Only(Named("Role Reversal"));
        Check("Role Reversal: my slots", me.Formulas.FilledSlots > 0 && slots.SlottedAbilities.All(slotted => slotted.ability == null || slotted.ability.AbilityTypeTag == AbilityTypeTag.DebuffsTarget), Slotted(me));
        Ability orb = minion.abilityHandler.SlottedAbilities.Select(slotted => slotted.ability).FirstOrDefault(ability => ability != null && ability.Name == "Healing Orb");
        Check("Role Reversal: minion's slots", orb != null && minion.abilityHandler.SlottedAbilities.All(slotted => slotted.ability == null || slotted.ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget), $"{minionBefore} -> {Slotted(minion)}");
        CheckNear("Role Reversal: price of the orb", FormulaHooks.CastPriceShare(minion, orb), 0f);
        CheckNear("Role Reversal: minion's heal", Effect(heal, minion, me) / minionHeal, 1.4f);
        CheckNear("Role Reversal: my heal", Effect(heal, me, minion) / myHeal, 1f);

        foreach (Overpopulation overpopulation in GameCatalog.Current.Formulas.OfType<Overpopulation>())
        {
            PlayerFormulas.Local.Load(new[] { new FormulaRecord { id = overpopulation.Id, rarity = Tested } });
            Check(overpopulation.Title, FormulaHooks.ExtraWaves(overpopulation.Elements[0]) == 2 && elements.Sum(FormulaHooks.ExtraWaves) == 2, $"{FormulaHooks.ExtraWaves(overpopulation.Elements[0])} waves on {overpopulation.Elements[0]}, offered here: {overpopulation.CanOffer(me)}");
        }

        yield return Only();
        StatusEffects stun = GameCatalog.StatusEffectOfType(StatusEffectType.Stun);
        foreach (StatusSpecialist specialist in GameCatalog.Current.Formulas.OfType<StatusSpecialist>())
        {
            StatusEffects effect = GameCatalog.Current.StatusEffects.First(status => status.Category == StatusEffectCategory.Debuff && specialist.Elements.Contains(status.Element));
            PlayerFormulas.Local.Load(new[] { new FormulaRecord { id = specialist.Id, rarity = Tested } });
            Check(specialist.Title, FormulaHooks.StatusStacks(minion, effect) == 3 && FormulaHooks.StatusStacks(minion, stun) == 0 && FormulaHooks.StatusStacks(enemy, stun) == 1 && Near(FormulaHooks.StatusDurationScale(me, effect), 1.5f), effect.Name);
        }
        StatusEffects poison = GameCatalog.StatusEffectOfType(StatusEffectType.Poisoned), slipping = GameCatalog.StatusEffectOfType(StatusEffectType.Slipping);
        AbilityModHandler.Instance.RequestAddStatusEffect(fire, poison);
        AbilityModHandler.Instance.RequestAddStatusEffect(fire, slipping);
        yield return Only(Named("Poison Specialist"));
        EnemyStats patient = NewEnemy();
        yield return null;
        Effect(fire, minion, patient);
        CheckNear("Poison Specialist: stacks of one hit", patient.SE_Handler.GetStatusEffectValue(StatusEffectType.Poisoned), 3f);
        CheckNear("Poison Specialist: slipping", patient.SE_Handler.GetStatusEffectValue(StatusEffectType.Slipping), 0f);
        yield return new WaitForSeconds(poison.Duration * 1.25f);
        CheckNear("Poison Specialist: stacks past the usual end", patient.SE_Handler.GetStatusEffectValue(StatusEffectType.Poisoned), 3f);
        yield return new WaitForSeconds(poison.Duration * 0.5f);
        CheckNear("Poison Specialist: stacks past the longer end", patient.SE_Handler.GetStatusEffectValue(StatusEffectType.Poisoned), 0f);

        yield return Only();
        CheckDraft(me);
        me.SetAffinity(Element.Virus, LivingBeing.MaxAffinity);
        CheckDraft(me);
        Log($"EFFECT done, {effectFailures} failed");
    }

    // How often each family comes, over many offers, and that no offer has a card that can't be taken.
    private static void CheckDraft(PlayerStats me)
    {
        System.Random random = new(1);
        Dictionary<string, int> families = new();
        int cards = 0;
        for (int i = 0; i < 3000; i++)
            foreach (FormulaRecord card in FormulaDraft.Draw(me, FormulaSource.Storm, Element.None, new List<FormulaRecord>(), 0, random))
            {
                Formula_SO formula = GameCatalog.FormulaById(card.id);
                string family = formula.GetType().Name;
                families[family] = families.GetValueOrDefault(family) + 1;
                cards++;
                if (formula.AmountAt(card.rarity) == 0f || !formula.CanOffer(me)) Check("draft", false, $"offered {NameOf(card)}");
            }
        Check("draft", cards == 9000, $"{cards} cards: {string.Join(", ", families.OrderByDescending(family => family.Value).Select(family => $"{family.Key} {100f * family.Value / cards:0.0}%"))}");
    }
}
