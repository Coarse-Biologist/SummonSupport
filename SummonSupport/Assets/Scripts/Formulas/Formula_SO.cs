using System.Collections.Generic;
using UnityEngine;

/// <summary>Whom a Formula affects.</summary>
public enum FormulaScope
{
    /// <summary>The player who chose it, and their minions.</summary>
    Player,
    /// <summary>Every player, each with their own minions, for as long as the player who chose it is in the party.</summary>
    Party,
}

/// <summary>How strong a copy of a Formula is: the same Formula with larger numbers.</summary>
public enum FormulaRarity : byte
{
    Common,
    Rare,
    Epic,
}

/// <summary>
/// A random upgrade that changes how a player's run plays. Each kind of behaviour is one small class that overrides the
/// hooks it needs, and each Formula is an asset of one. The game calls the hooks through FormulaHooks and never names a
/// Formula; Formulas don't know each other either, and meet only through the state of the game.
///
/// An asset is shared by every player on the machine, so it holds only fixed data. What changes during a game is in the
/// OwnedFormula each hook gets.
/// </summary>
public abstract class Formula_SO : ScriptableObject
{
    /// <summary>Saves and network messages name the Formula by this (see GameCatalog). Given out by GameCatalogSync; -1 until then.</summary>
    [field: SerializeField, HideInInspector] public int Id { get; private set; } = -1;
    [field: SerializeField] public string Title { get; private set; }
    [SerializeField, TextArea, Tooltip("What it does. {0} is filled in with the amount, so the text and the number cannot disagree.")]
    private string description;
    [field: SerializeField, Tooltip("Whom it affects: the player who chose it, or every player.")]
    public FormulaScope Scope { get; private set; }

    [SerializeField, NamedByEnum(typeof(FormulaRarity)), Tooltip("Its amount in each rarity, as the text shows it (25 for 25%). 0: it is never offered in that rarity.")]
    private float[] amounts = new float[3];

    [Header("Offers")]
    [SerializeField, Tooltip("The elements it belongs to. Empty: none.")] private List<Element> elements = new();
    [SerializeField, Tooltip("Formulas it works well with. Owning one makes this one count as fitting (see FormulaDraft).")] private List<Formula_SO> goesWith = new();
    [SerializeField, Tooltip("Formulas nobody can own beside it.")] private List<Formula_SO> excludes = new();
    [field: SerializeField, Min(0), Tooltip("How likely it is beside the others: 2 comes twice as often as 1, 0 never.")]
    public float Weight { get; private set; } = 1f;

    public IReadOnlyList<Element> Elements => elements;
    public IReadOnlyList<Formula_SO> GoesWith => goesWith;

    public float AmountAt(FormulaRarity rarity) => amounts[(int)rarity];
    public string DescriptionAt(FormulaRarity rarity) => string.Format(description, AmountAt(rarity));

    /// <summary>Whether the two can't be owned together, whichever of them says so.</summary>
    public bool ClashesWith(Formula_SO other) => excludes.Contains(other) || other.excludes.Contains(this);

    /// <summary>Whether it would do something for the player now or soon. Only such Formulas are offered.</summary>
    public virtual bool CanOffer(PlayerStats player) => true;

    #region Hooks (called by FormulaHooks, which says when and on which machine)
    /// <summary>How much more damage a hit does, as a share (0.25 = 25% more).</summary>
    public virtual float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target) => 0f;
    /// <summary>How much of a hit on the player something else takes for them.</summary>
    public virtual float HarmTakenOver(OwnedFormula owned, float harm) => 0f;
    public virtual void OnHitTaken(OwnedFormula owned, LivingBeing attacker) { }
    public virtual void OnHealed(OwnedFormula owned, LivingBeing target, AttributeType pool, float amount, float duration) { }
    public virtual void OnMinionDown(OwnedFormula owned, MinionStats minion) { }
    public virtual void OnMinionRevived(OwnedFormula owned, MinionStats minion) { }
    /// <summary>How much likelier one of the player's minions is to pick the target, as a share (1 = twice as likely).</summary>
    public virtual float TargetWeightBonus(OwnedFormula owned, LivingBeing target) => 0f;
    /// <summary>How much less the player's next use of the ability costs, as a share (1 = free).</summary>
    public virtual float CastDiscount(OwnedFormula owned, Ability ability) => 0f;
    public virtual void OnCast(OwnedFormula owned, Ability ability) { }
    /// <summary>How much less the player's next craft at the bench costs, as a share.</summary>
    public virtual float CraftDiscount(OwnedFormula owned) => 0f;
    public virtual void OnCrafted(OwnedFormula owned) { }
    /// <summary>How much more of its cost recycling a minion gives back, as a share of the cost.</summary>
    public virtual float RecycleBonus(OwnedFormula owned) => 0f;
    public virtual void OnStormStarted(OwnedFormula owned) { }
    public virtual void OnStormEnded(OwnedFormula owned) { }
    /// <summary>Sets the percentages it puts on the stats of the player and their minions (OwnedFormula.SetPercent), as things are now.</summary>
    public virtual void UpdateStats(OwnedFormula owned) { }
    #endregion
}
