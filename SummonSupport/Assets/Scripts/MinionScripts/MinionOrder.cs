using UnityEngine;

public enum MinionOrderKind
{
    Follow,
    MoveTo,
    Attack,
    Interact,
}

/// <summary>
/// What one minion has been told to do. The whole order is replaced at once, so a minion never holds a
/// destination or target left over from a different order.
/// </summary>
public readonly struct MinionOrder
{
    public MinionOrderKind Kind { get; }
    public Vector3 Destination { get; }
    public LivingBeing Target { get; }
    /// <summary>The object the player clicked, when one was under the cursor. Optional: the host can
    /// find the nearest interactable at <see cref="Destination"/> instead.</summary>
    public GameObject Interactable { get; }

    private MinionOrder(MinionOrderKind kind, Vector3 destination, LivingBeing target, GameObject interactable)
    {
        Kind = kind;
        Destination = destination;
        Target = target;
        Interactable = interactable;
    }

    public static MinionOrder Follow => new(MinionOrderKind.Follow, default, null, null);

    public static MinionOrder MoveTo(Vector3 point) => new(MinionOrderKind.MoveTo, point, null, null);

    public static MinionOrder Attack(LivingBeing target) =>
        new(MinionOrderKind.Attack, target != null ? target.transform.position : default, target, null);

    public static MinionOrder Interact(Vector3 point, GameObject interactable = null) =>
        new(MinionOrderKind.Interact, point, null, interactable);
}
