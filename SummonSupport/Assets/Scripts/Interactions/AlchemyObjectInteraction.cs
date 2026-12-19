using UnityEngine;

/// <summary>
/// The potions a player holds while working at the alchemy bench (AlchemyBenchUI): one in each hand, from when
/// they start using it until they leave it, held upright in the player's grips (NetworkPlayer.LeftHand / RightHand).
/// </summary>
public class AlchemyObjectInteraction : MonoBehaviour
{
    [SerializeField] private GameObject potion1;
    [SerializeField] private GameObject potion2;

    private GameObject leftPotion;
    private GameObject rightPotion;

    /// <summary>Puts a potion in each of the player's hands.</summary>
    public void HoldPotions(GameObject player)
    {
        if (leftPotion != null || rightPotion != null || !player.TryGetComponent(out NetworkPlayer networkPlayer)) return;
        leftPotion = Hold(potion1, networkPlayer.LeftHand);
        rightPotion = Hold(potion2, networkPlayer.RightHand);
    }

    public void PutPotionsAway()
    {
        if (leftPotion != null) Destroy(leftPotion);
        if (rightPotion != null) Destroy(rightPotion);
        leftPotion = rightPotion = null;
    }

    // The potion stands in the grip as it stands on its own (its prefab's rotation, upright on the ground), with the
    // middle of the bottle in the fist.
    private static GameObject Hold(GameObject potion, Transform grip)
    {
        if (potion == null || grip == null) return null;
        GameObject held = Instantiate(potion, grip);
        held.transform.SetLocalPositionAndRotation(Vector3.zero, potion.transform.localRotation);
        if (held.TryGetComponent(out Renderer bottle))
            held.transform.position -= grip.up * Vector3.Dot(bottle.bounds.center - grip.position, grip.up);
        return held;
    }
}
