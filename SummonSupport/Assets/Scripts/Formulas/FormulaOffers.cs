using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Formulas a player may take one of.</summary>
[Serializable]
public class FormulaOffer
{
    public List<FormulaRecord> cards = new();
}

/// <summary>A player's Formulas in their saved character. Older saves without it start with none.</summary>
[Serializable]
public class FormulaSaveData
{
    public List<FormulaRecord> chosen = new();
    public List<FormulaOffer> offers = new();
    /// <summary>How far the next offer has come. Negative: this character never had any, so it starts as a new one's does.</summary>
    public float progress = -1f;
    public int drawsWithoutEpic;
}

/// <summary>
/// The offers of Formulas that wait for the local player. Storms, elemental rooms and bosses each bring the next offer
/// closer (balance settings: Formulas). An offer waits until the player takes one of its cards or declines it for core
/// power. Each player gets their own, drawn on their own machine and saved with their character.
/// </summary>
[RequireComponent(typeof(PlayerFormulas))]
public class FormulaOffers : MonoBehaviour
{
    private readonly System.Random random = new();
    private readonly List<FormulaOffer> waiting = new();
    private float progress;
    private int drawsWithoutEpic;
    private PlayerStats player;

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    /// <summary>The local player's; null where there is none.</summary>
    public static FormulaOffers Local => PlayerStats.Instance != null ? PlayerStats.Instance.GetComponent<FormulaOffers>() : null;

    /// <summary>The offers the player has not answered yet, oldest first.</summary>
    public IReadOnlyList<FormulaOffer> Waiting => waiting;

    /// <summary>Raised when an offer came, was answered or was loaded.</summary>
    public event Action Changed;

    private void Awake()
    {
        player = GetComponent<PlayerStats>();
        progress = Balance.FormulaStartingProgress;
    }

    /// <summary>Every machine: something the party did brings its local player's next offer closer.</summary>
    /// <param name="element">The element of an elemental room, whose Formulas are likelier.</param>
    public static void Earn(FormulaSource source, Element element = Element.None)
    {
        if (Local != null) Local.AddProgress(source, element);
    }

    private void AddProgress(FormulaSource source, Element element)
    {
        progress += Balance.FormulaProgress(source);
        for (; progress >= 1f; progress--)
        {
            List<FormulaRecord> cards = FormulaDraft.Draw(player, source, element, waiting.SelectMany(offer => offer.cards).ToList(), drawsWithoutEpic, random);
            if (cards.Count == 0) continue; // the player has every Formula there is for them
            drawsWithoutEpic = cards.Exists(card => card.rarity == FormulaRarity.Epic) ? 0 : drawsWithoutEpic + 1;
            waiting.Add(new FormulaOffer { cards = cards });
        }
        Changed?.Invoke();
    }

    /// <summary>Whether taking the card would do anything: another player may have chosen it for the party since, or the player one that excludes it.</summary>
    public bool CanTake(FormulaRecord card) => player.Formulas.Accepts(GameCatalog.FormulaById(card.id));

    public void Take(FormulaOffer offer, FormulaRecord card)
    {
        if (!offer.cards.Contains(card) || !CanTake(card) || !waiting.Remove(offer)) return;
        player.Formulas.Add(GameCatalog.FormulaById(card.id), card.rarity);
        Changed?.Invoke();
    }

    /// <summary>The core power declining the offer gives: more the rarer its cards are.</summary>
    public static int DeclineReward(FormulaOffer offer) => offer.cards.Sum(card => Balance.FormulaDeclineCore(card.rarity));

    public void Decline(FormulaOffer offer)
    {
        if (!waiting.Remove(offer)) return;
        player.Alchemy.AlterCraftingPotential(CraftingPotential.CorePower, DeclineReward(offer));
        Changed?.Invoke();
    }

    #region Saving
    public void WriteTo(FormulaSaveData data)
    {
        data.chosen.AddRange(player.Formulas.Chosen);
        data.offers.AddRange(waiting);
        data.progress = progress;
        data.drawsWithoutEpic = drawsWithoutEpic;
    }

    public void LoadFrom(FormulaSaveData data)
    {
        player.Formulas.Load(data.chosen);
        waiting.Clear();
        foreach (FormulaOffer offer in data.offers)
        {
            // Formulas that no longer exist are left out.
            FormulaOffer known = new() { cards = offer.cards.Where(card => GameCatalog.FormulaById(card.id) != null).ToList() };
            if (known.cards.Count > 0) waiting.Add(known);
        }
        progress = data.progress >= 0f ? data.progress : Balance.FormulaStartingProgress;
        drawsWithoutEpic = data.drawsWithoutEpic;
        Changed?.Invoke();
    }
    #endregion
}
