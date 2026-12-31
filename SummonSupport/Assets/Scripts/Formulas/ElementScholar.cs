using UnityEngine;

/// <summary>
/// The player gains much affinity and knowledge in one element, once, and pays a price for as long as they have it. One
/// asset for each element, each with a price of its own: what is 0 or empty costs nothing.
/// </summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Element Scholar")]
public class ElementScholar : Scholar
{
    [Header("Price: elements")]
    [SerializeField, Tooltip("Elements the player stays weak to: their affinity never counts for more than Weak Affinity.")] private Element[] weakTo = new Element[0];
    [SerializeField, Min(0), Tooltip("Keep it above what elemental doors ask for (balance settings), or a player alone could be stuck.")] private float weakAffinity = 25f;
    [SerializeField, Range(0, 1), Tooltip("The share of every other affinity that is lost.")] private float otherAffinitiesLost;
    [Header("Price: stats, as shares")]
    [SerializeField, Range(0, 1)] private float healthLost;
    [SerializeField, Range(0, 1)] private float powerLost;
    [SerializeField, Range(0, 1)] private float speedLost;
    [SerializeField, Range(0, 1)] private float armorLost;
    [SerializeField, Range(0, 1), Tooltip("Heals over time are not slowed.")] private float healthRegenerationLost;
    [SerializeField, Range(0, 1)] private float minionHealthLost;
    [SerializeField, Min(0)] private float dashCooldownAdded;
    [Header("Price: what things cost, as shares")]
    [SerializeField, Min(0)] private float castCostAdded;
    [SerializeField, Min(0)] private float cooldownAdded;
    [SerializeField, Min(0)] private float minionCostAdded;
    [SerializeField, Min(0)] private float physicalHarmAdded;

    private static readonly PhysicalType[] physicalTypes = (PhysicalType[])System.Enum.GetValues(typeof(PhysicalType));

    private Element Element => Elements[0];

    public override void OnTaken(OwnedFormula owned)
    {
        int gain = Mathf.RoundToInt(owned.Amount);
        owned.Player.ChangeAffinity(Element, gain);
        owned.Player.Alchemy.IncrementElementalKnowledge(Element, gain);
    }

    public override float LimitAffinity(OwnedFormula owned, Element element, float affinity)
    {
        if (element == Element) return affinity;
        affinity *= 1f - otherAffinitiesLost;
        return System.Array.IndexOf(weakTo, element) >= 0 ? Mathf.Min(affinity, weakAffinity) : affinity;
    }

    public override void UpdateStats(OwnedFormula owned)
    {
        PlayerStats player = owned.Player;
        owned.SetPercent(player, StatKey.Attribute(AttributeType.MaxHitpoints), -healthLost);
        owned.SetPercent(player, StatKey.Attribute(AttributeType.MaxPower), -powerLost);
        // The player moves at the square of the stat (PlayerMovement.HandleMove).
        owned.SetPercent(player, StatKey.Movement(MovementAttributes.MovementSpeed), Mathf.Sqrt(1f - speedLost) - 1f);
        owned.SetPercent(player, StatKey.Movement(MovementAttributes.DashCooldown), dashCooldownAdded);
        foreach (PhysicalType type in physicalTypes)
            if (type != PhysicalType.None) owned.SetPercent(player, StatKey.Physical(type), -armorLost);
        // Not a percentage: that would slow heals and damage over time too, which are on the same stat.
        player.Modifiers.SetAmount(StatKey.Regeneration(AttributeType.CurrentHitpoints), -healthRegenerationLost * player.HealthRegeneration, owned);
        owned.SetMinionPercent(StatKey.Attribute(AttributeType.MaxHitpoints), -minionHealthLost);
    }

    public override float CastDiscount(OwnedFormula owned, LivingBeing caster, Ability ability) => caster is PlayerStats ? -castCostAdded : 0f;
    public override float CooldownBonus(OwnedFormula owned, Ability ability) => cooldownAdded;
    public override float CraftDiscount(OwnedFormula owned, CraftKind kind) => kind == CraftKind.Minion ? -minionCostAdded : 0f;
    public override float HarmTakenBonus(OwnedFormula owned, Ability ability) => ability.PhysicalType != PhysicalType.None ? physicalHarmAdded : 0f;
}
