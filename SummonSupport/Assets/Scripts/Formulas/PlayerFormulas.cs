using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>A Formula a player chose, as it is saved and sent.</summary>
[Serializable]
public struct FormulaRecord : INetworkSerializeByMemcpy, IEquatable<FormulaRecord>
{
    /// <summary>GameCatalog's id.</summary>
    public int id;
    public FormulaRarity rarity;

    public readonly bool Equals(FormulaRecord other) => id == other.id && rarity == other.rarity;
}

/// <summary>
/// The Formulas a player chose, and those that work for them: their own, and the Party ones of everyone in the party. The
/// Village ones work for the village's people and storms, once, for the player who chose them.
/// The player's own machine decides what they chose, as it does their level and abilities; every other machine follows,
/// so each can ask any player's or minion's Formulas (see FormulaHooks).
/// </summary>
[RequireComponent(typeof(PlayerStats))]
public class PlayerFormulas : NetworkBehaviour
{
    private const float StatUpdateInterval = 0.5f;

    private static readonly List<PlayerFormulas> players = new();
    private static readonly List<OwnedFormula> none = new();
    private static readonly List<OwnedFormula> ofVillage = new();

    private readonly NetworkList<FormulaRecord> sharedChosen = new(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<int> sharedFilledSlots = new(writePerm: NetworkVariableWritePermission.Owner);

    private readonly List<FormulaRecord> chosen = new();
    private readonly List<OwnedFormula> active = new();
    private readonly List<MinionStats> minions = new();
    private PlayerStats player;
    private float nextStatUpdate;

    /// <summary>Raised on every machine when the Formulas that work for any player changed.</summary>
    public static event Action Changed;

    /// <summary>The local player's; null where there is none.</summary>
    public static PlayerFormulas Local => PlayerStats.Instance != null ? PlayerStats.Instance.Formulas : null;

    /// <summary>What the player chose, oldest first.</summary>
    public IReadOnlyList<FormulaRecord> Chosen => chosen;
    /// <summary>What works for the player: what they chose, then what others chose for the party.</summary>
    public IReadOnlyList<OwnedFormula> Active => active;
    /// <summary>How many of the player's ability slots hold an ability.</summary>
    public int FilledSlots => IsSpawned && !IsOwner ? sharedFilledSlots.Value : CountFilledSlots();

    /// <summary>The Village Formulas of everyone in the party.</summary>
    public static IReadOnlyList<OwnedFormula> OfVillage => ofVillage;

    /// <summary>
    /// The Formulas that work for a being: a player's, for a minion or a turret those of the player whose it is, and for
    /// the village's guards and villagers the Village ones. Everyone else has none.
    /// </summary>
    public static List<OwnedFormula> Of(LivingBeing being)
    {
        if (being is GuardStats or VillagerStats) return ofVillage;
        if (being is TurretStats turret) return Of(turret.Placer);
        PlayerStats owner = being is PlayerStats self ? self : being is MinionStats minion ? NetworkCreature.CrafterOf(minion) : null;
        return owner != null && owner.Formulas != null ? owner.Formulas.active : none;
    }

    /// <summary>Whether a player's Formulas include this one, chosen by them or for the party or the village.</summary>
    public bool Has(Formula_SO formula) => active.Exists(owned => owned.Formula == formula) || ofVillage.Exists(owned => owned.Formula == formula);

    /// <summary>Whether the player could own it as well: they don't have it yet, and it clashes with none they have.</summary>
    public bool Accepts(Formula_SO formula) => !Has(formula) && !active.Exists(owned => owned.Formula.ClashesWith(formula));

    #region Choosing
    /// <summary>The player's own machine: adds a Formula to what they chose.</summary>
    public void Add(Formula_SO formula, FormulaRarity rarity)
    {
        FormulaRecord record = new() { id = formula.Id, rarity = rarity };
        chosen.Add(record);
        if (IsSpawned) sharedChosen.Add(record);
        RebuildAll();
        OwnedFormula added = active.Find(owned => owned.Formula == formula);
        formula.OnTaken(added);
    }

    /// <summary>The player's own machine: replaces what they chose with what their save holds.</summary>
    public void Load(IEnumerable<FormulaRecord> saved)
    {
        chosen.Clear();
        chosen.AddRange(saved);
        if (IsSpawned) ShareChosen();
        RebuildAll();
    }

    private void ShareChosen()
    {
        sharedChosen.Clear();
        foreach (FormulaRecord record in chosen) sharedChosen.Add(record);
    }
    #endregion

    #region Who is in the party
    private void Awake() => player = GetComponent<PlayerStats>();

    private void OnEnable()
    {
        players.Add(this);
        VillageStorms.StormStarted += OnStormStarted;
        VillageStorms.StormEnded += OnStormEnded;
        RebuildAll();
    }

    private void OnDisable()
    {
        players.Remove(this);
        VillageStorms.StormStarted -= OnStormStarted;
        VillageStorms.StormEnded -= OnStormEnded;
        SetActive(none);
        RebuildAll();
    }

    public override void OnNetworkSpawn()
    {
        sharedChosen.OnListChanged += OnSharedChosenChanged;
        if (IsOwner) ShareChosen();
        else ReadSharedChosen();
    }

    public override void OnNetworkDespawn() => sharedChosen.OnListChanged -= OnSharedChosenChanged;

    private void OnSharedChosenChanged(NetworkListEvent<FormulaRecord> change)
    {
        if (IsOwner) return;
        ReadSharedChosen();
        if (change.Type == NetworkListEvent<FormulaRecord>.EventType.Add) TellOfPartyFormula(change.Value);
    }

    // Another player chose something for everyone or the village: say so to the local player, whom it affects too.
    private void TellOfPartyFormula(FormulaRecord record)
    {
        Formula_SO formula = GameCatalog.FormulaById(record.id);
        if (formula == null || formula.Scope == FormulaScope.Player || PlayerStats.Instance == null || FloatingInfoHandler.Instance == null) return;
        FloatingInfoHandler.Instance.DisplayGoldenLetters($"{player.Name} chose {formula.Title} for the {(formula.Scope == FormulaScope.Party ? "party" : "village")}", 3f);
    }

    private void ReadSharedChosen()
    {
        chosen.Clear();
        foreach (FormulaRecord record in sharedChosen) chosen.Add(record);
        RebuildAll();
    }
    #endregion

    #region What works for whom
    // A Party Formula reaches everyone, so any change can concern every player.
    private static void RebuildAll()
    {
        ofVillage.Clear();
        foreach (PlayerFormulas formulas in players)
        {
            formulas.Rebuild();
            ofVillage.AddRange(formulas.active.FindAll(owned => owned.Formula.Scope == FormulaScope.Village));
        }
        Changed?.Invoke();
    }

    private void Rebuild()
    {
        List<OwnedFormula> next = new();
        foreach (FormulaRecord record in chosen) Include(record);
        foreach (PlayerFormulas other in players)
        {
            if (other == this) continue;
            foreach (FormulaRecord record in other.chosen)
                if (GameCatalog.FormulaById(record.id) is { Scope: FormulaScope.Party }) Include(record);
        }
        SetActive(next);

        // Each works once for a player, however many chose it. One that worked already goes on with what it remembers.
        void Include(FormulaRecord record)
        {
            Formula_SO formula = GameCatalog.FormulaById(record.id);
            if (formula == null || next.Exists(owned => owned.Formula == formula)) return;
            next.Add(active.Find(owned => owned.Formula == formula && owned.Rarity == record.rarity) ?? new OwnedFormula(formula, record.rarity, player));
        }
    }

    private void SetActive(List<OwnedFormula> next)
    {
        if (NetworkSession.IsAuthority)
            foreach (OwnedFormula owned in active)
                if (!next.Contains(owned)) owned.EndStatChanges();
        active.Clear();
        active.AddRange(next);
        nextStatUpdate = 0f;
    }
    #endregion

    private void OnStormStarted()
    {
        foreach (OwnedFormula owned in active) owned.Formula.OnStormStarted(owned);
    }

    private void OnStormEnded()
    {
        foreach (OwnedFormula owned in active) owned.Formula.OnStormEnded(owned);
    }

    #region Stats
    private void Update()
    {
        if (Time.time < nextStatUpdate) return;
        nextStatUpdate = Time.time + StatUpdateInterval;
        if (IsSpawned && IsOwner) sharedFilledSlots.Value = CountFilledSlots();
        if (player == PlayerStats.Instance) UpdateAbilities();
        // The host changes everyone's stats. Minions come and go and abilities are slotted in many places, so this looks
        // at how things are instead of being told by each.
        if (!NetworkSession.IsAuthority) return;
        foreach (OwnedFormula owned in active) owned.Formula.UpdateStats(owned);
    }

    // The player's own machine decides what they and their minions have slotted. As with stats, this looks at how things
    // are: a save fills the slots before its Formulas are known, and a new minion comes with abilities of its own.
    private void UpdateAbilities()
    {
        if (active.Count == 0) return;
        player.abilityHandler.UnslotForbiddenAbilities();
        NetworkCreature.CollectMinionsOf(player, minions);
        foreach (MinionStats minion in minions) minion.abilityHandler.UnslotForbiddenAbilities();
        foreach (OwnedFormula owned in active) owned.Formula.UpdateAbilities(owned);
    }

    private int CountFilledSlots()
    {
        int filled = 0;
        foreach (SS_Structs.SlottedAbilities slotted in player.abilityHandler.SlottedAbilities)
            if (slotted.ability != null) filled++;
        return filled;
    }
    #endregion
}
