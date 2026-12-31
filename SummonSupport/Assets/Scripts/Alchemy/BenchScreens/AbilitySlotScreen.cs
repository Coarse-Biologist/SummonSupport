using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using SummonSupportEvents;

/// <summary>
/// Choosing which abilities go in the slots of the player or one of their minions. Without a being it asks whose
/// abilities to slot, and opens itself for that being.
/// </summary>
public class AbilitySlotScreen : BenchScreen
{
    private readonly LivingBeing being;
    private readonly List<Button> slotButtons = new();
    private Ability selectedAbility;
    private int selectedSlot = -1;

    /// <param name="being">Whose slots to fill; null to ask.</param>
    public AbilitySlotScreen(AlchemyBenchUI bench, LivingBeing being) : base(bench) => this.being = being;

    private bool IsPlayer => being.CharacterTag == CharacterTag.Player;
    private CreatureAbilityHandler CreatureHandler => being.abilityHandler as CreatureAbilityHandler;

    public override void Show()
    {
        if (being == null) ShowBeings();
        else ShowSlots();
    }

    private void ShowBeings()
    {
        Bench.SetInstructionsText("Select whose abilities you would like to slot.");
        VisualElement beingRow = Bench.CreateButtonRow(Bench.ListPanel);
        Bench.CreateButton("Player Abilities", beingRow, () => Bench.Open(new AbilitySlotScreen(Bench, PlayerStats.Instance)));
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
        {
            string label = minion.abilityHandler is CreatureAbilityHandler creatureHandler
                ? $"{AlchemyHandler.LabelOf(minion)} ({creatureHandler.MaxAbilitySlots} slots)"
                : AlchemyHandler.LabelOf(minion);
            Bench.CreateButton(label, beingRow, () => Bench.Open(new AbilitySlotScreen(Bench, minion)));
        }
    }

    private void ShowSlots()
    {
        AddSlotButtons();
        AddAbilityButtons();

        Bench.CreateButton("Confirm", Bench.ActionsPanel, Confirm);
        if (!IsPlayer && CreatureHandler != null) Bench.CreateButton("Empty Slot", Bench.ActionsPanel, EmptySlot);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            selectedAbility = null;
            SelectSlot(-1);
        });
        Bench.SetInstructionsText(SlotOverviewText());
    }

    /// <summary>Draws the slots again after one changed, with the result in the instructions.</summary>
    private void ShowResult(bool succeeded, string message)
    {
        selectedAbility = null;
        selectedSlot = -1;
        Bench.Redraw();
        Bench.ShowResult(succeeded, message);
    }

    private string SlotOverviewText()
    {
        if (!IsPlayer && CreatureHandler != null)
        {
            int power = (int)being.GetBaseAttribute(AttributeType.MaxPower);
            return $"{being.Name} has {power} power and {CreatureHandler.MaxAbilitySlots} ability slots " +
                   $"(one per {CreatureAbilityHandler.PowerPerAbilitySlot} power, next slot in {CreatureHandler.PowerUntilNextSlot} power).\n" +
                   "Select a slot and an ability, then confirm.";
        }
        return "Select a slot and an ability, then confirm.";
    }

    private void Confirm()
    {
        if (selectedAbility == null)
        {
            Bench.ShowResult(false, "Nothing slotted. Select an ability first.");
            return;
        }

        if (IsPlayer)
        {
            if (selectedAbility is DashAbility dashAbility)
            {
                PlayerAbilityHandler.SetDashAbility(dashAbility);
                ShowResult(true, $"{selectedAbility.Name} will be used when dashing.");
                return;
            }
            if (selectedSlot < 0)
            {
                Bench.ShowResult(false, "Nothing slotted. Select a slot first.");
                return;
            }
            if (!FormulaHooks.AllowsSlot(being, selectedAbility, out string forbidden))
            {
                Bench.ShowResult(false, forbidden);
                return;
            }
            bool moves = being.abilityHandler.GetSlotOf(selectedAbility) != selectedSlot;
            string placed = PlacedText();
            EventDeclarer.SlotChanged?.Invoke(selectedSlot, selectedAbility);
            ShowResult(moves, placed);
        }
        else if (CreatureHandler != null)
        {
            if (selectedSlot < 0)
            {
                Bench.ShowResult(false, "Nothing slotted. Select a slot first.");
                return;
            }
            bool moves = being.abilityHandler.GetSlotOf(selectedAbility) != selectedSlot;
            string placed = PlacedText();
            bool slotted = CreatureHandler.SlotAbility(selectedAbility, selectedSlot, out string reason);
            ShowResult(slotted && moves, slotted ? placed : reason);
        }
    }

    /// <summary>What putting the selected ability in the selected slot does; asked before it is done.</summary>
    private string PlacedText()
    {
        string slotName = SlotName(selectedSlot);
        string owner = IsPlayer ? "" : $"{being.Name}'s ";
        int oldSlot = being.abilityHandler.GetSlotOf(selectedAbility);
        if (oldSlot == selectedSlot) return $"{selectedAbility.Name} is already in {owner}slot {slotName}.";

        Ability replaced = being.abilityHandler.GetAbilityInSlot(selectedSlot);
        string placed = oldSlot >= 0
            ? $"{selectedAbility.Name} moved from {owner}slot {SlotName(oldSlot)} to {slotName}"
            : $"{selectedAbility.Name} is now in {owner}slot {slotName}";
        return replaced != null ? $"{placed}, replacing {replaced.Name}." : $"{placed}.";
    }

    private void EmptySlot()
    {
        if (selectedSlot < 0)
        {
            Bench.ShowResult(false, "Nothing emptied. Select a slot first.");
            return;
        }
        string slotName = SlotName(selectedSlot);
        bool emptied = CreatureHandler.UnslotAbility(selectedSlot);
        ShowResult(emptied, emptied ? $"Slot {slotName} emptied." : $"Slot {slotName} is already empty.");
    }

    private int SlotCount()
    {
        if (IsPlayer) return PlayerAbilityHandler.SlotCount;
        return CreatureHandler != null ? CreatureHandler.MaxAbilitySlots : 0;
    }

    /// <summary> Player slots are named by the control that uses them (InputPrompts); minion slots are numbered 1..x. </summary>
    private string SlotName(int slot)
    {
        if (IsPlayer && slot >= 0 && slot < PlayerAbilityHandler.SlotPrompts.Length) return PlayerAbilityHandler.SlotPrompts[slot];
        return (slot + 1).ToString();
    }

    private void AddSlotButtons()
    {
        slotButtons.Clear();
        VisualElement slotRow = Bench.CreateButtonRow(Bench.ListPanel, "Slots");
        for (int i = 0; i < SlotCount(); i++)
        {
            int slot = i;
            Ability slotted = being.abilityHandler.GetAbilityInSlot(slot);
            string label = $"{SlotName(slot)}: {(slotted != null ? slotted.Name : "Empty")}";
            Button slotButton = Bench.CreateButton(label, slotRow, () => SelectSlot(slot), AlchemyBenchUI.ButtonSize.Small);
            slotButton.SetPrompt(label);
            slotButtons.Add(slotButton);
        }
    }

    /// <summary>
    /// The abilities that can go in the being's slots: the player's known abilities, or for a minion what it knows,
    /// what the player knows and every ability of an element it has enough affinity in (CreatureAbilityHandler.GetSlotCandidates).
    /// </summary>
    private void AddAbilityButtons()
    {
        PlayerAbilityHandler playerAbilityHandler = Bench.PlayerAbilityHandler;
        if (playerAbilityHandler == null) throw new Exception("The bench has no player ability handler: it is only shown while a player uses it.");

        List<Ability> abilities;
        string rowTitle;
        if (IsPlayer)
        {
            abilities = playerAbilityHandler.Abilities;
            rowTitle = "Known Abilities";
        }
        else if (CreatureHandler != null)
        {
            abilities = CreatureHandler.GetSlotCandidates(playerAbilityHandler.Abilities);
            rowTitle = "Usable Abilities";
        }
        else
        {
            abilities = being.abilityHandler.Abilities;
            rowTitle = "Known Abilities";
        }

        VisualElement abilityRow = Bench.CreateButtonRow(Bench.ListPanel, rowTitle);
        foreach (Ability ability in abilities)
        {
            if (ability == null) continue;
            Button abilityButton = Bench.CreateButton(ability.Name, abilityRow, () => SelectAbility(ability));
            abilityButton.RegisterCallback<PointerEnterEvent>(_ => Bench.SetInstructionsText(ability.DisplayAbilityInfo()));
        }
    }

    private void SelectAbility(Ability ability)
    {
        selectedAbility = ability;
        if (!IsPlayer && CreatureHandler != null && !CreatureHandler.CanSlot(ability, out string reason))
            Bench.ShowResult(false, reason);
        else if (ability is DashAbility && IsPlayer)
            Bench.SetInstructionsText($"Confirm if you would like {ability.Name} to be used upon dashing.");
        else if (IsPlayer && !FormulaHooks.AllowsSlot(being, ability, out string forbidden))
            Bench.ShowResult(false, forbidden);
        else if (selectedSlot >= 0)
            Bench.SetInstructionsText($"Confirm to place {ability.Name} in slot {SlotName(selectedSlot)}.");
        else
            Bench.SetInstructionsText($"Select the slot in which you would like to store the ability {ability.Name}.");
    }

    private void SelectSlot(int slot)
    {
        selectedSlot = slot;
        for (int i = 0; i < slotButtons.Count; i++)
            AlchemyBenchUI.SetButtonHighlighted(slotButtons[i], i == slot);

        if (slot < 0)
        {
            Bench.SetInstructionsText(SlotOverviewText());
            return;
        }
        string abilityText = selectedAbility != null ? selectedAbility.Name : "none (select an ability)";
        Bench.SetInstructionsText($"Slot selected: {SlotName(slot)}. Ability selected for the slot: {abilityText}");
    }
}
