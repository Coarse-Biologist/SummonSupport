using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the player's command input into minion orders and sends them to the machine that runs minion AI
/// (the host online, this machine offline). It does not decide AI behaviour; the minion brain owns the order.
/// Guards going with the player (GuardStats.FollowsLocalPlayer) take the same orders while their village is safe.
/// </summary>
public static class CommandMinion
{
    private static readonly List<LivingBeing> recipients = new();

    /// <summary>The local player gave their minions an order (e.g. for the tutorial, which teaches it).</summary>
    public static event System.Action<MinionOrderKind> OrderGiven;
    private static readonly List<LivingBeing> selectedRecipients = new();
    private static readonly List<LivingBeing> selectedMinions = new();

    /// <summary>The minions the player has selected, if any. Empty means "all of the player's minions".</summary>
    public static IReadOnlyList<LivingBeing> SelectedMinions => selectedMinions;

    /// <summary>Adds or removes a minion from the selection. Returns true when it is now selected.</summary>
    public static bool ToggleSelectedMinion(LivingBeing minion)
    {
        if (minion == null) return false;
        if (selectedMinions.Remove(minion)) return false;
        selectedMinions.Add(minion);
        return true;
    }

    public static void ForgetSelectedMinion(LivingBeing minion)
    {
        if (minion != null) selectedMinions.Remove(minion);
    }

    public static void HandleCommand(RaycastHit hit)
    {
        if (hit.collider == null) return;

        Vector3 loc = hit.point;

        EnemyStats enemy = hit.collider.GetComponentInParent<EnemyStats>();
        if (enemy != null)
        {
            DebugLocation(loc, Color.red);
            CommandMinionToAttack(enemy);
            return;
        }

        if (Recipients().Count > 0)
        {
            LivingBeing being = hit.collider.GetComponentInParent<LivingBeing>();
            if (being != null && being is not HouseStats) AbilityVfx.MarkCommandedBeing(PlayerStats.Instance, being);
            else AbilityVfx.MarkCommandedPoint(PlayerStats.Instance, loc, hit.normal);
        }

        I_Interactable interactable = hit.collider.GetComponentInParent<I_Interactable>();
        if (interactable != null)
        {
            DebugLocation(loc, Color.green);
            SendMinionToInteract(loc, interactable);
            return;
        }

        DebugLocation(loc, Color.black);
        CommandMinionToGoToLoc(loc);
    }

    private static void DebugLocation(Vector3 loc, Color color)
    {
        if (SetupManager.Instance != null) SetupManager.Instance.DebugLocation(loc, color, 2);
    }

    /// <summary>
    /// The local player's live minions and the guards following them, filtered by the current selection when there is one.
    /// The list is reused by the next call.
    /// </summary>
    public static List<LivingBeing> Recipients()
    {
        recipients.Clear();
        if (AlchemyHandler.Instance != null)
        {
            foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
                if (minion != null && !minion.Dead) recipients.Add(minion); // else a fallen one would be sent to resurrect itself
        }
        foreach (GuardStats guard in GuardStats.All)
            if (guard.FollowsLocalPlayer && !guard.Dead) recipients.Add(guard);

        // A selected minion that died or was recycled no longer receives orders.
        selectedMinions.RemoveAll(minion => minion == null);
        if (selectedMinions.Count == 0) return recipients;

        selectedRecipients.Clear();
        foreach (LivingBeing recipient in recipients)
            if (selectedMinions.Contains(recipient)) selectedRecipients.Add(recipient);

        return selectedRecipients.Count > 0 ? selectedRecipients : recipients;
    }

    private static void SendMinionToInteract(Vector3 loc, I_Interactable interactable)
    {
        List<LivingBeing> minions = Recipients();
        if (minions.Count == 0) return;

        // One minion does the interacting; pick the one already closest to the object.
        LivingBeing nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (LivingBeing minion in minions)
        {
            float distance = (minion.transform.position - loc).sqrMagnitude;
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = minion;
        }

        if (nearest == null) return;
        GameObject interactableObject = interactable is Component component ? component.gameObject : null;
        IssueOrder(nearest, MinionOrder.Interact(loc, interactableObject));
    }

    public static void CommandMinionToGoToLoc(Vector3 loc)
    {
        foreach (LivingBeing minion in Recipients())
            IssueOrder(minion, MinionOrder.MoveTo(loc));
    }
    public static void CommandMinionToFollowPlayer(LivingBeing ownerPlayer)
    {
        List<LivingBeing> minions = Recipients();
        if (minions.Count > 0) AbilityVfx.MarkCommandedBeing(ownerPlayer, ownerPlayer);
        foreach (LivingBeing minion in minions)
            IssueOrder(minion, new MinionOrder(MinionOrderKind.Follow, ownerPlayer.transform.position, ownerPlayer, null));
    }

    public static void CommandMinionToAttack(LivingBeing enemy)
    {
        if (enemy == null) return;
        enemy.resourceBarInterface?.HighlightHealthbar(5f);
        List<LivingBeing> minions = Recipients();
        if (minions.Count > 0) AbilityVfx.MarkCommandedBeing(PlayerStats.Instance, enemy);
        foreach (LivingBeing minion in minions)
            IssueOrder(minion, MinionOrder.Attack(enemy));
    }

    /// <summary>Gives an order to one of the local player's minions or guards. Online, the host runs their AI, so it goes there.</summary>
    private static void IssueOrder(LivingBeing minion, MinionOrder order)
    {
        if (minion == null) return;
        OrderGiven?.Invoke(order.Kind);

        if (NetworkSession.IsClientOnly)
        {
            if (minion.TryGetComponent(out NetworkCreature networkCreature) && networkCreature.IsSpawned)
                networkCreature.SendOrder(order);
            else
                Logging.Error($"Cannot command {minion.Name}: no spawned NetworkCreature on this client.");
            return;
        }

        ApplyOrder(minion, order);
    }

    /// <summary>Points a minion's or guard's AI at an order. Runs where its AI runs.</summary>
    public static void ApplyOrder(LivingBeing minion, MinionOrder order)
    {
        if (minion == null) return;
        // A guard listens only while it follows a player, and so only while its village is safe.
        if (minion is GuardStats guard && !guard.TakesOrders) return;
        if (!minion.TryGetComponent(out AIStateHandler stateHandler))
        {
            Logging.Error($"Cannot command {minion.Name}: it has no {nameof(AIStateHandler)}.");
            return;
        }

        stateHandler.SetOrder(order);
    }

    public static void SetMinionHPColor(Element element)
    {
        foreach (LivingBeing minion in Recipients())
        {
            //get I_HPBArInteractable
            if (minion.TryGetComponent(out I_ResourceBar resourceBar))
            {
                resourceBar.AlterHPBarColorForPlayer(SetupManager.Instance.colorGradientLibrary.GetColorByElement(element));
            }
            //set slider and handle olor of element 
        }
    }
}
