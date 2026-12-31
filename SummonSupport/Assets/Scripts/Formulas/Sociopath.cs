using System.Collections.Generic;
using UnityEngine;

/// <summary>The village's guards and villagers have far less health, and one of the player's abilities gets random mods, once.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Sociopath")]
public class Sociopath : Formula_SO
{
    [SerializeField, Range(0, 1), Tooltip("How much less health the guards and villagers have (0.9 = 90% less).")] private float healthLost = 0.9f;

    public override bool CanOffer(PlayerStats player) => ModableAbilities(player).Count > 0;

    public override void OnTaken(OwnedFormula owned)
    {
        List<Ability> abilities = ModableAbilities(owned.Player);
        if (abilities.Count == 0) return;
        Ability ability = abilities[Random.Range(0, abilities.Count)];
        List<AbilityModTypes> mods = AbilityModHandler.Instance.GetModableAttributes(ability);
        List<string> given = new();
        for (int i = 0; i < Mathf.RoundToInt(owned.Amount); i++)
        {
            AbilityModTypes mod = mods[Random.Range(0, mods.Count)];
            int change = AbilityModHandler.GetModIncrementValue(mod);
            AbilityModHandler.Instance.RequestModAttribute(ability, mod, change);
            given.Add($"{GeneralFunctions.GetCleanEnumString(mod)} {change:+0;-0}");
        }
        if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters($"{ability.Name}: {string.Join(", ", given)}", 4f);
    }

    public override void UpdateStats(OwnedFormula owned)
    {
        foreach (GuardStats guard in GuardStats.All) owned.SetPercent(guard, StatKey.Attribute(AttributeType.MaxHitpoints), -healthLost);
        foreach (VillagerStats villager in VillagerStats.All) owned.SetPercent(villager, StatKey.Attribute(AttributeType.MaxHitpoints), -healthLost);
    }

    private static List<Ability> ModableAbilities(PlayerStats player) =>
        player.abilityHandler.Abilities.FindAll(ability => AbilityModHandler.Instance.GetModableAttributes(ability).Count > 0);
}
