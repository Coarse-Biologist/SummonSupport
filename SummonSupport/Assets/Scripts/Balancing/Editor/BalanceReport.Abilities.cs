using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ability strength in the balance report: damage and healing per cast and per second for every ability, and the cost
/// each one should have by AbilityStrength (the balance settings' "Ability strength and cost"). Also the menu item that
/// writes those costs into the ability assets.
/// </summary>
public static partial class BalanceReport
{
    // Elemental damage at a new character's affinity and at full affinity (CombatStatHandler.CasterAffinityDamageScale).
    private const float LowAffinity = 10f, FullAffinity = 100f;
    // A cost this many times off its suggestion is flagged.
    private const float OutlierRatio = 2f;

    private static string AbilityStrengthTable(Inputs inputs)
    {
        StringBuilder sb = new();
        sb.AppendLine(Csv(new object[] { "Ability", "Class", "Elements", "Tag", "Cost", "CostType", "Cooldown", "Duration",
            "DamagePerTarget", "HealPerTarget", "Targets", "Effects", "Ranged", "Strength", "CastsPerSecond",
            "DPS", "DPS at affinity 10", "HPS", "StrengthPerPower", "SuggestedCost", "CostChange", "Flag",
            "LearnCost", "BenchLevel", "SuggestedLearnCost", "SuggestedBenchLevel" }));
        foreach (Ability a in inputs.Abilities)
        {
            AbilityStrength.Evaluation e = AbilityStrength.Evaluate(a);
            float lowScale = a.ElementTypes.Any(t => t != Element.None) ? CombatStatHandler.CasterAffinityDamageScale(LowAffinity) : 1f;
            int learn = Ability.GetCoreCraftingCost(a), suggestedLearn = AbilityStrength.SuggestedLearnCost(e);
            sb.AppendLine(Csv(new object[] {
                a.Name, a.GetType().Name, string.Join("+", a.ElementTypes), a.AbilityTypeTag, F(a.Cost, 0), a.CostType, F(a.Cooldown, 1), F(a.Duration, 1),
                F(e.DamagePerTarget, 0), F(e.HealPerTarget, 0), F(e.Targets, 1), e.Effects, e.Ranged, F(e.Strength, 0), F(e.CastsPerSecond, 2),
                F(e.DamagePerSecond, 1), F(e.DamagePerSecond * lowScale, 1), F(e.HealPerSecond, 1),
                a.Cost > 0 ? F(e.Strength / a.Cost, 2) : "free", F(e.SuggestedCost, 0), CostChange(a.Cost, e.SuggestedCost), Flag(a, e),
                learn, BenchLevel(learn), suggestedLearn, BenchLevel(suggestedLearn) }));
        }
        return sb.ToString();
    }

    // The first player level at which the bench offers an ability with this learn cost (GameCatalog.ElementalAbilitiesBelowLevel).
    private static int BenchLevel(int learnCost) => Mathf.Max(1, Mathf.CeilToInt(learnCost / (float)BalanceSettings_SO.Current.BenchCorePerPlayerLevel));

    private static string CostChange(float cost, float suggested)
    {
        if (cost <= 0 && suggested <= 0) return "";
        if (cost <= 0) return "new";
        return (suggested >= cost ? "+" : "") + F((suggested - cost) / cost * 100f, 0) + "%";
    }

    private static string Flag(Ability a, AbilityStrength.Evaluation e)
    {
        if (e.Strength <= 0) return "does nothing measurable";
        if (e.DamagePerTarget >= 10000) return "test/debug values";
        if (e.Beam) return "beam: cost is per regeneration tick while held";
        if (a.Cost <= 0) return "free";
        float ratio = e.SuggestedCost / a.Cost;
        if (ratio >= OutlierRatio) return $"under-priced x{F(ratio, 1)}";
        if (ratio <= 1f / OutlierRatio) return $"over-priced x{F(1f / ratio, 1)}";
        return "";
    }

    private static string AbilityStrengthSummary(Inputs inputs)
    {
        List<(Ability a, AbilityStrength.Evaluation e)> rows = inputs.Abilities
            .GroupBy(a => (a.Name, a.Cost, a.GetType()))
            .Select(g => g.First())
            .Select(a => (a, AbilityStrength.Evaluate(a)))
            .Where(r => r.Item2.Strength > 0 && r.Item2.DamagePerTarget < 10000)
            .ToList();

        StringBuilder sb = new();
        BalanceSettings_SO b = BalanceSettings_SO.Current;
        sb.AppendLine();
        sb.AppendLine("## Ability strength (ability_strength.csv)");
        sb.AppendLine($"Strength = (damage + healing x {F(b.HealStrengthMultiplier)}) per cast x targets (areas: {F(b.AssumedTargetsInArea, 1)}) + {F(b.StrengthPerEffect, 0)} per effect + {F(b.StrengthPerAllyTeleport, 0)} for a teleport to an ally, " +
                      $"x {F(b.RangedStrengthMultiplier)} if ranged (> {F(b.MeleeRange, 0)} m). Suggested cost = strength x {F(b.PowerPerStrength)}. " +
                      $"DPS/HPS at the ability's cooldown (at most one cast per {F(b.FastestCastSeconds, 1)} s), listed (full-affinity) values.");
        sb.AppendLine();
        sb.AppendLine("### By ability type (median)");
        sb.AppendLine("| Type | Abilities | Strength | DPS | HPS | Cost now | Suggested cost |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => r.a.GetType().Name).OrderBy(g => g.Key))
        {
            sb.AppendLine($"| {g.Key} | {g.Count()} | {F(Median(g.Select(r => r.e.Strength)), 0)} | {F(Median(g.Select(r => r.e.DamagePerSecond)), 1)} | " +
                          $"{F(Median(g.Select(r => r.e.HealPerSecond)), 1)} | {F(Median(g.Select(r => r.a.Cost)), 0)} | {F(Median(g.Select(r => r.e.SuggestedCost)), 0)} |");
        }
        sb.AppendLine();
        sb.AppendLine("### Healing abilities");
        sb.AppendLine("| Ability | Heal per target | Targets | HPS | Cost | Suggested cost |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var r in rows.Where(r => r.e.HealPerTarget > 0).OrderByDescending(r => r.e.HealPerSecond))
            sb.AppendLine($"| {r.a.Name} | {F(r.e.HealPerTarget, 0)} | {F(r.e.Targets, 1)} | {F(r.e.HealPerSecond, 1)} | {F(r.a.Cost, 0)} {r.a.CostType} | {F(r.e.SuggestedCost, 0)} |");
        sb.AppendLine();
        sb.AppendLine($"### Furthest from their suggested cost (x{F(OutlierRatio, 0)} or more)");
        sb.AppendLine("| Ability | Type | Strength | DPS | Cost now | Suggested |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var r in rows.Where(r => !r.e.Beam && r.a.Cost > 0 && (r.e.SuggestedCost / r.a.Cost >= OutlierRatio || r.e.SuggestedCost / r.a.Cost <= 1f / OutlierRatio))
                     .OrderByDescending(r => System.Math.Abs(Mathf.Log(r.e.SuggestedCost / r.a.Cost))))
            sb.AppendLine($"| {r.a.Name} | {r.a.GetType().Name} | {F(r.e.Strength, 0)} | {F(r.e.DamagePerSecond, 1)} | {F(r.a.Cost, 0)} | {F(r.e.SuggestedCost, 0)} |");
        return sb.ToString();
    }

    private static float Median(IEnumerable<float> values)
    {
        List<float> sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0f : sorted[sorted.Count / 2];
    }

    [MenuItem("SummonSupport/Balance/Apply Suggested Ability Costs...")]
    public static void ApplySuggestedCosts()
    {
        List<(Ability ability, float suggested)> changes = new();
        foreach (string guid in AssetDatabase.FindAssets("t:Ability"))
        {
            Ability ability = AssetDatabase.LoadAssetAtPath<Ability>(AssetDatabase.GUIDToAssetPath(guid));
            if (ability == null) continue;
            AbilityStrength.Evaluation e = AbilityStrength.Evaluate(ability);
            // Beams pay per regeneration tick while held, and test abilities aren't priced by this rule.
            if (e.Beam || e.Strength <= 0 || e.DamagePerTarget >= 10000) continue;
            if (!Mathf.Approximately(ability.Cost, e.SuggestedCost)) changes.Add((ability, e.SuggestedCost));
        }
        if (changes.Count == 0)
        {
            EditorUtility.DisplayDialog("Ability costs", "Every ability already costs what its strength suggests.", "OK");
            return;
        }
        string preview = string.Join("\n", changes.Take(15).Select(c => $"{c.ability.Name}: {c.ability.Cost} -> {c.suggested}"));
        if (!EditorUtility.DisplayDialog("Apply suggested ability costs",
                $"Set the cost of {changes.Count} abilities from their strength (beams and test abilities are left alone)?\n\n{preview}" +
                (changes.Count > 15 ? "\n..." : "") + "\n\nThis also changes what learning them costs at the bench ((cooldown + 1) x (cost + 1)).",
                "Apply", "Cancel"))
            return;

        Undo.RecordObjects(changes.Select(c => (Object)c.ability).ToArray(), "Apply suggested ability costs");
        foreach ((Ability ability, float suggested) in changes)
        {
            SerializedObject so = new(ability);
            so.FindProperty("<Cost>k__BackingField").floatValue = suggested;
            so.ApplyModifiedProperties();
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Balance] Set the cost of {changes.Count} abilities from their strength.");
    }
}
