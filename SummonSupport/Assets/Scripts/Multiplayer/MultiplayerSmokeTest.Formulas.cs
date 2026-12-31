using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// -mpFormulas (with a generated world, best with -mpPlay): every machine's player starts with some Formulas, different ones
/// for the host and the client, so party ones reach the other player, and takes the first card of every offer it gets.
/// The host and an offline player decline every second one. The client then casts ten times, for Surplus Yield: every fifth
/// should cost no power, and the host should reject none (its player log would say so). FORMULAS lines log what works for each player on this machine,
/// and what it does to stats: they should say the same on every machine.
/// </summary>
public partial class MultiplayerSmokeTest
{
    private static readonly string[] HostFormulas = { "Pack Tactics", "Second Wind", "Investor", "Glass Support", "Last Breath", "Carnivore", "Fortified", "Meteorologist", "Steam Engine" };
    private static readonly string[] ClientFormulas = { "Bodyguards", "Spite", "Surplus Yield", "Pack Lightly", "Frugal Brewer", "Adrenal Resurgence", "Shared Dose", "Carnivore", "Amplified", "Nuclear Physicist", "Mitosis" };

    // The client's minions fight first, for Carnivore, and then only support.
    private const float RoleReversalAfter = 130f;

    private static bool useFormulas;

    private static IEnumerator UseFormulas()
    {
        while (PlayerFormulas.Local == null || FormulaOffers.Local == null || WorldGenerator.Instance == null) yield return new WaitForSecondsRealtime(1f);
        // Not before the character is built, which replaces what the player has.
        yield return new WaitForSecondsRealtime(5f);
        foreach (string title in role == "client" ? ClientFormulas : HostFormulas)
            PlayerFormulas.Local.Add(Named(title), FormulaRarity.Common);
        // The storms of one element the party meets in the first village have more waves.
        Element crowded = WorldGenerator.Instance.Layout.Villages[0].Paths[0].Element;
        if (role != "client") PlayerFormulas.Local.Add(GameCatalog.Current.Formulas.First(formula => formula is Overpopulation && formula.Elements.Contains(crowded)), FormulaRarity.Common);

        if (role == "client") yield return CastTenTimes();

        int answered = 0;
        float reversal = Time.realtimeSinceStartup + RoleReversalAfter;
        while (true)
        {
            if (role == "client" && Time.realtimeSinceStartup > reversal && PlayerFormulas.Local.Accepts(Named("Role Reversal"))) PlayerFormulas.Local.Add(Named("Role Reversal"), FormulaRarity.Common);
            FormulaOffers offers = FormulaOffers.Local;
            if (offers != null && offers.Waiting.Count > 0)
            {
                FormulaOffer offer = offers.Waiting[0];
                bool decline = role != "client" && answered++ % 2 == 1;
                Log($"FORMULAS offer [{string.Join(", ", offer.cards.Select(NameOf))}] {(decline ? $"declined for {FormulaOffers.DeclineReward(offer)} core power" : "took the first")}");
                if (decline || !offers.CanTake(offer.cards[0])) offers.Decline(offer);
                else offers.Take(offer, offer.cards[0]);
            }
            foreach (PlayerStats player in FindObjectsByType<PlayerStats>(FindObjectsSortMode.None)) LogFormulas(player);
            yield return new WaitForSecondsRealtime(5f);
        }
    }

    private static IEnumerator CastTenTimes()
    {
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        System.Reflection.MethodInfo cast = typeof(AbilityHandler).GetMethod("CastAbility", hidden);
        PlayerStats me = PlayerStats.Instance;
        Ability shot = GameCatalog.Current.Abilities.First(ability => ability is ProjectileAbility);
        EventDeclarer.PlayerLearnedAbility?.Invoke(shot);
        yield return new WaitForSecondsRealtime(2f); // the host has to know of it
        for (int i = 1; i <= 10; i++)
        {
            // The game asks this before it casts (PlayerAbilityHandler), and calling CastAbility goes round it.
            while (!me.abilityHandler.HasPowerFor(shot)) yield return null;
            float before = me.GetAttribute(AttributeType.CurrentPower);
            bool done = (bool)cast.Invoke(me.abilityHandler, new object[] { shot, me.transform.position + me.transform.forward * 20f, me.transform.rotation });
            Log($"FORMULAS cast {i} of {shot.Name} (cost {shot.Cost}): cast={done} paid={before - me.GetAttribute(AttributeType.CurrentPower):F1}");
            yield return new WaitForSecondsRealtime(shot.Cooldown + 1f);
        }
    }

    private static void LogFormulas(PlayerStats player)
    {
        StatKey speed = StatKey.Movement(MovementAttributes.MovementSpeed);
        string works = string.Join(", ", player.Formulas.Active.Select(owned => $"{owned.Formula.Title}/{owned.Rarity}"));
        Log($"FORMULAS {player.Name}{(player == PlayerStats.Instance ? " (me)" : "")} slots={player.Formulas.FilledSlots} maxHp={player.GetAttribute(AttributeType.MaxHitpoints):F0} speed+{player.Modifiers.Percent(speed):P0} power={player.GetAttribute(AttributeType.MaxPower):F0} radiation={player.GetAffinityValue(Element.Radiation):F0} air={player.GetAffinityValue(Element.Air):F0} [{works}]");
        List<MinionStats> minions = new();
        NetworkCreature.CollectMinionsOf(player, minions);
        foreach (MinionStats minion in minions)
            Log($"FORMULAS   {player.Name}'s {minion.Name}{(minion.Dead ? " (down)" : "")} baseMaxHp={minion.GetBaseAttribute(AttributeType.MaxHitpoints):F0} slots=[{Slotted(minion)}]");
        foreach (SpawnLocationInfo storm in FindObjectsByType<SpawnLocationInfo>(FindObjectsSortMode.None))
            if (storm.ExtraWaves > 0) Log($"FORMULAS   {storm.name}: {storm.TotalWaves} waves");
    }

    private static string NameOf(FormulaRecord card) => $"{GameCatalog.FormulaById(card.id).Title}/{card.rarity}";
}
