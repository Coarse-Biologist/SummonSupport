using System.Collections.Generic;
using UnityEngine;

/// <summary>Whom a Formula affects.</summary>
public enum FormulaScope
{
    /// <summary>The player who chose it, and their minions.</summary>
    Player,
    /// <summary>Every player, each with their own minions, for as long as the player who chose it is in the party.</summary>
    Party,
    /// <summary>The village's guards, villagers and storms. It works once for the party, whoever chose it, for as long as they are in the party.</summary>
    Village,
}

/// <summary>What the player makes at the bench.</summary>
public enum CraftKind
{
    /// <summary>A new minion, or more for one they have.</summary>
    Minion,
    Ability,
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
    [field: SerializeField, Tooltip("Whom it affects: the player who chose it, every player, or the village.")]
    public FormulaScope Scope { get; private set; }

    [SerializeField, NamedByEnum(typeof(FormulaRarity)), Tooltip("Its amount in each rarity, as the text shows it (25 for 25%). 0: it is never offered in that rarity.")]
    private float[] amounts = new float[3];

    [Header("Offers")]
    [SerializeField, Tooltip("The elements it belongs to. Empty: none.")] private List<Element> elements = new();
    [SerializeField, Tooltip("Formulas it works well with. Owning one makes this one count as fitting (see FormulaDraft).")] private List<Formula_SO> goesWith = new();
    [SerializeField, Tooltip("Formulas nobody can own beside it.")] private List<Formula_SO> excludes = new();
    [field: SerializeField, Min(0), Tooltip("How likely it is beside the others: 2 comes twice as often as 1, 0 never. Formulas of one class are drawn as one, as likely as the likeliest of them.")]
    public float Weight { get; private set; } = 1f;

    public IReadOnlyList<Element> Elements => elements;
    public IReadOnlyList<Formula_SO> GoesWith => goesWith;

    public float AmountAt(FormulaRarity rarity) => amounts[(int)rarity];
    public string DescriptionAt(FormulaRarity rarity) => string.Format(description, AmountAt(rarity));

    /// <summary>Whether the two can't be owned together, whichever of them says so.</summary>
    public bool ClashesWith(Formula_SO other) => Excludes(other) || other.Excludes(this);

    protected virtual bool Excludes(Formula_SO other) => excludes.Contains(other);

    /// <summary>What the card adds about what it would do for this player; null for nothing.</summary>
    public virtual string CardNote(PlayerStats player, FormulaRarity rarity) => null;

    /// <summary>Whether it would do something for the player now or soon. Only such Formulas are offered.</summary>
    public virtual bool CanOffer(PlayerStats player) => true;

    #region Hooks (called by FormulaHooks, which says when and on which machine)
    /// <summary>The player just chose it: what it changes for good, which is saved with their character.</summary>
    public virtual void OnTaken(OwnedFormula owned) { }
    public virtual void OnLevelUp(OwnedFormula owned, int level) { }
    /// <summary>How much more damage a hit does, as a share (0.25 = 25% more).</summary>
    public virtual float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability) => 0f;
    /// <summary>How much more a heal restores, as a share.</summary>
    public virtual float HealingBonus(OwnedFormula owned, LivingBeing healer, Ability ability) => 0f;
    /// <summary>How many times a status effect lands at once besides the first.</summary>
    public virtual int ExtraStatusStacks(OwnedFormula owned, StatusEffects status) => 0;
    /// <summary>How much longer a status effect lasts, as a share.</summary>
    public virtual float StatusDurationBonus(OwnedFormula owned, StatusEffects status) => 0f;
    /// <summary>Whether a status effect doesn't land at all.</summary>
    public virtual bool BlocksStatus(OwnedFormula owned, StatusEffects status) => false;
    /// <summary>How much more harm a hit on the player does, as a share.</summary>
    public virtual float HarmTakenBonus(OwnedFormula owned, Ability ability) => 0f;
    /// <summary>How much of a hit on the player something else takes for them.</summary>
    public virtual float HarmTakenOver(OwnedFormula owned, float harm) => 0f;
    /// <summary>A hit of the player, their minions or their turrets did damage.</summary>
    public virtual void OnHitDealt(OwnedFormula owned, LivingBeing dealer, LivingBeing target) { }
    public virtual void OnMinionDefeatedEnemy(OwnedFormula owned, MinionStats minion) { }
    public virtual void OnHitTaken(OwnedFormula owned, LivingBeing attacker) { }
    public virtual void OnHealed(OwnedFormula owned, LivingBeing target, AttributeType pool, float amount, float duration) { }
    public virtual void OnMinionDown(OwnedFormula owned, MinionStats minion) { }
    public virtual void OnMinionRevived(OwnedFormula owned, MinionStats minion) { }
    /// <summary>How much likelier one of the player's minions is to pick the target, as a share (1 = twice as likely).</summary>
    public virtual float TargetWeightBonus(OwnedFormula owned, LivingBeing target) => 0f;
    /// <summary>How much less the next use of the ability costs the player or one of their minions, as a share (1 = free; negative: more).</summary>
    public virtual float CastDiscount(OwnedFormula owned, LivingBeing caster, Ability ability) => 0f;
    /// <summary>How much longer the player's abilities take to recharge, as a share (negative: shorter).</summary>
    public virtual float CooldownBonus(OwnedFormula owned, Ability ability) => 0f;
    /// <summary>Whether the player or one of their minions may have the ability slotted; if not, the reason, for the player to read.</summary>
    public virtual bool AllowsSlot(OwnedFormula owned, LivingBeing being, Ability ability, out string reason)
    {
        reason = null;
        return true;
    }
    /// <summary>What one of the player's affinities counts for, at most what it is.</summary>
    public virtual float LimitAffinity(OwnedFormula owned, Element element, float affinity) => affinity;
    public virtual void OnCast(OwnedFormula owned, Ability ability) { }
    /// <summary>How much less the player's next craft at the bench costs, as a share (negative: more).</summary>
    public virtual float CraftDiscount(OwnedFormula owned, CraftKind kind) => 0f;
    public virtual void OnCrafted(OwnedFormula owned) { }
    /// <summary>How much more a crafting potential does for the player's minions, as a share (negative: less).</summary>
    public virtual float CraftYieldBonus(OwnedFormula owned, CraftingPotential potential) => 0f;
    /// <summary>How much more of its cost recycling a minion gives back, as a share of the cost.</summary>
    public virtual float RecycleBonus(OwnedFormula owned) => 0f;
    /// <summary>How many more waves the storm on an element's path has.</summary>
    public virtual int ExtraWaves(OwnedFormula owned, Element element) => 0;
    public virtual void OnStormStarted(OwnedFormula owned) { }
    public virtual void OnStormEnded(OwnedFormula owned) { }
    /// <summary>Sets the percentages it puts on the stats of the player and their minions (OwnedFormula.SetPercent), as things are now.</summary>
    public virtual void UpdateStats(OwnedFormula owned) { }
    /// <summary>Changes what the player's minions know and have slotted, as things are now.</summary>
    public virtual void UpdateAbilities(OwnedFormula owned) { }
    #endregion
}
