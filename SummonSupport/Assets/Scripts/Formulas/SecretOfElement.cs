using UnityEngine;

/// <summary>
/// Teaches the player the special ability of an element they have all the affinity there is in. The only way to one that is
/// not of their own element. One asset for each element; an element without a special ability yet is never offered.
/// </summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Secret Of Element")]
public class SecretOfElement : Formula_SO
{
    private Element Element => Elements[0];
    private Ability Special => GameCatalog.Current.SpecialOf(Element);

    public override bool CanOffer(PlayerStats player) =>
        Special != null && player.GetBaseAffinity(Element) >= LivingBeing.MaxAffinity && !player.abilityHandler.Abilities.Contains(Special);

    public override string CardNote(PlayerStats player, FormulaRarity rarity) => $"The ability is {Special.Name}. Place it in a slot at the alchemy bench.";

    // Abilities are saved with the character, as what the bench teaches is.
    public override void OnTaken(OwnedFormula owned) => owned.Player.abilityHandler.LearnAbility(Special);
}
