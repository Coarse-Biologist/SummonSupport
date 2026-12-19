using UnityEngine;

/// <summary>
/// The potions a player holds while working at the alchemy bench (AlchemyBenchUI): one in each hand, from when
/// they start using it until they leave it. The hands are the player's own bones (NetworkPlayer.LeftHand / RightHand).
/// </summary>
public class AlchemyObjectInteraction : MonoBehaviour
{
    [SerializeField] private GameObject potion1;
    [SerializeField] private GameObject potion2;
    private static readonly Quaternion upsideDownRotation = new(0, 180, 0, 0);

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

    private static GameObject Hold(GameObject potion, Transform hand)
    {
        if (potion == null || hand == null) return null;
        GameObject held = Instantiate(potion, hand.position, upsideDownRotation);
        held.transform.SetParent(hand);
        return held;
    }
}
