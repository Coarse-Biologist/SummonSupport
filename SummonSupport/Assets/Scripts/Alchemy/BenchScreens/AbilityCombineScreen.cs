using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

/// <summary>
/// Combining two of the player's known abilities into one: pick both and, when one of them moves the caster, whether
/// it moves before or after the other fires. Confirming pays (learn cost A + learn cost B) x CombinedCostScalar
/// Core Power and teaches the player the combined ability, which then goes in a slot like any other.
/// </summary>
public class AbilityCombineScreen : BenchScreen
{
    private Ability comboFirst;
    private Ability comboSecond;
    private ComboOrder comboOrder;
    private bool comboOrderChosen;

    public AbilityCombineScreen(AlchemyBenchUI bench) : base(bench) { }

    private PlayerAbilityHandler Player => Bench.PlayerAbilityHandler;

    public override void Show()
    {
        List<Ability> combinable = Player.Abilities
            .Where(ability => ability != null && CombinedAbility.IsCombinable(ability, out _))
            .ToList();

        AddPartRow("First ability", combinable, comboFirst, ability =>
        {
            comboFirst = ability == comboFirst ? null : ability;
            if (comboSecond == comboFirst) comboSecond = null;
            comboOrderChosen = false;
        });
        AddPartRow("Second ability", combinable.Where(ability => ability != comboFirst), comboSecond, ability =>
        {
            comboSecond = ability == comboSecond ? null : ability;
            comboOrderChosen = false;
        });

        if (comboFirst != null && comboSecond != null && !comboOrderChosen) comboOrder = CombinedAbility.DefaultOrder(comboFirst, comboSecond);
        CombinedAbility combo = CombinedAbility.Get(comboFirst, comboSecond, comboOrder, out string reason);

        if (combo != null && combo.HasReposition)
        {
            VisualElement orderRow = Bench.CreateButtonRow(Bench.ListPanel, "Order");
            foreach (ComboOrder order in new[] { ComboOrder.MoveThenCast, ComboOrder.CastThenMove })
            {
                string label = order == ComboOrder.MoveThenCast ? "Move, then cast" : "Cast, then move";
                Button orderButton = Bench.CreateButton(label, orderRow, () =>
                {
                    comboOrder = order;
                    comboOrderChosen = true;
                    Bench.Redraw();
                });
                AlchemyBenchUI.SetButtonHighlighted(orderButton, order == comboOrder);
            }
        }

        Bench.CreateButton("Confirm", Bench.ActionsPanel, Confirm);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            ClearSelection();
            Bench.Redraw();
        });

        int corePower = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        if (comboFirst == null || comboSecond == null)
        {
            Bench.SetInstructionsText($"Select two of your abilities to combine into one. You have {corePower} core power.");
            return;
        }
        if (combo == null)
        {
            Bench.SetInstructionsText(reason);
            return;
        }

        int price = CombinedAbility.GetConcoctPrice(comboFirst, comboSecond);
        string preview = combo.DisplayAbilityInfo();
        preview += $"\n\nYour cast cost: {Player.GetModifiedCost(combo):0.#} power. Cooldown: {Player.GetCooldownDuration(combo):0.#} seconds.";
        preview += Player.Abilities.Contains(combo)
            ? "\nYou already know this combination."
            : $"\nConfirm to combine for {price} core power. You have {corePower}.";
        Bench.SetInstructionsText(preview);
    }

    private void AddPartRow(string title, IEnumerable<Ability> abilities, Ability selected, Action<Ability> onSelect)
    {
        VisualElement row = Bench.CreateButtonRow(Bench.ListPanel, title);
        foreach (Ability ability in abilities)
        {
            Button button = Bench.CreateButton(ability.Name, row, () =>
            {
                onSelect(ability);
                Bench.Redraw();
            });
            AlchemyBenchUI.SetButtonHighlighted(button, ability == selected);
        }
    }

    private void Confirm()
    {
        if (!AlchemyHandler.CombineAbilities(comboFirst, comboSecond, comboOrder, out string result))
        {
            Bench.SetInstructionsText(result);
            return;
        }
        ClearSelection();
        Bench.Redraw();
        Bench.SetInstructionsText(result);
    }

    private void ClearSelection()
    {
        comboFirst = null;
        comboSecond = null;
        comboOrderChosen = false;
    }
}
