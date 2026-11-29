using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One player's potion belt. Each slotted ability has a potion on the belt; casting the ability moves its potion to
/// the player's right hand, and the reload animation puts it back (FootStepSoundInvoker.TriggerPotionReturnToBelt).
///
/// It sits on the player and only listens to that player's own ability handler, so one player's casts and reloads
/// never move another player's potions. The belt is built from the player's slots, which only the owner fills,
/// so the copies of other players on this machine carry no potions.
/// </summary>
public class PotionHandler : MonoBehaviour
{
    #region potions
    [Header("Potions")]
    [field: SerializeField] public GameObject AcidPotion { private set; get; }

    [field: SerializeField] public GameObject BacterialPotion { private set; get; }

    [field: SerializeField] public GameObject ViralPotion { private set; get; }

    [field: SerializeField] public GameObject FungalPotion { private set; get; }

    [field: SerializeField] public GameObject PlantPotion { private set; get; }

    [field: SerializeField] public GameObject HeatPotion { private set; get; }

    [field: SerializeField] public GameObject ColdPotion { private set; get; }

    [field: SerializeField] public GameObject ElectricityPotion { private set; get; }

    [field: SerializeField] public GameObject PoisonPotion { private set; get; }

    [field: SerializeField] public GameObject RadiationPotion { private set; get; }

    [field: SerializeField] public GameObject PsychicPotion { private set; get; }

    [field: SerializeField] public GameObject LightPotion { private set; get; }

    [field: SerializeField] public GameObject EarthPotion { private set; get; }

    [field: SerializeField] public GameObject AirPotion { private set; get; }

    [field: SerializeField] public GameObject WaterPotion { private set; get; }
    #endregion

    [Header("Hand")]
    [Tooltip("Position of the potion relative to the right hand bone (NetworkPlayer's right hand path).")]
    [SerializeField] private Vector3 handOffset = Vector3.zero;
    [Tooltip("Rotation of the potion relative to the right hand bone, in degrees.")]
    [SerializeField] private Vector3 handRotation = Vector3.zero;

    private Dictionary<Element, GameObject> elementToPotion;
    private readonly Dictionary<int, BeltPotion> belt = new();
    private int slotInHand = -1;

    private PlayerStats stats;
    private PlayerAbilityHandler abilityHandler;
    private Transform hand;

    private struct BeltPotion
    {
        public Ability ability;
        public GameObject potion;
    }

    void Awake()
    {
        stats = GetComponent<PlayerStats>();
        abilityHandler = GetComponent<PlayerAbilityHandler>();
        NetworkPlayer networkPlayer = GetComponent<NetworkPlayer>();
        if (networkPlayer != null) hand = networkPlayer.RightHand;
        if (hand == null) Debug.LogWarning($"{name} has no right hand bone (NetworkPlayer's right hand path), so potions stay on the belt when casting.");

        elementToPotion = ElementDict.GetElementDict(
            new GameObject[] { ColdPotion, WaterPotion, EarthPotion, HeatPotion, AirPotion, ElectricityPotion, PoisonPotion, AcidPotion, BacterialPotion, FungalPotion, PlantPotion, ViralPotion, RadiationPotion, LightPotion, PsychicPotion }
            );
    }

    void OnEnable()
    {
        if (abilityHandler == null) return;
        abilityHandler.SlotsChanged += SyncBelt;
        abilityHandler.CastPerformed += MovePotionToHand;
        abilityHandler.ToggledAbilitiesStopped += ReturnPotionToBelt;
    }

    void OnDisable()
    {
        if (abilityHandler == null) return;
        abilityHandler.SlotsChanged -= SyncBelt;
        abilityHandler.CastPerformed -= MovePotionToHand;
        abilityHandler.ToggledAbilitiesStopped -= ReturnPotionToBelt;
    }

    /// <summary>
    /// Makes the belt match the player's slots: a slot keeps its potion while it holds the same ability,
    /// gets a new one when its ability changed and loses it when it was emptied.
    /// </summary>
    private void SyncBelt()
    {
        List<Transform> sockets = stats.AbilityPotionTransformList;
        if (sockets == null) return;

        for (int slot = 0; slot < sockets.Count; slot++)
        {
            Ability ability = abilityHandler.GetAbilityInSlot(slot);
            bool hasPotion = belt.TryGetValue(slot, out BeltPotion current) && current.potion != null;
            if (hasPotion && current.ability == ability) continue;

            if (hasPotion) Destroy(current.potion);
            if (slotInHand == slot) slotInHand = -1;
            belt.Remove(slot);

            if (ability == null || sockets[slot] == null) continue;
            GameObject prefab = PotionFor(ability);
            if (prefab == null) continue;

            GameObject potion = Instantiate(prefab, sockets[slot]);
            PlaceOnSocket(potion.transform, sockets[slot], Vector3.zero, Quaternion.identity);
            belt[slot] = new BeltPotion { ability = ability, potion = potion };
        }
    }

    // The potion of the ability's first element. Abilities without an element (purely physical ones) use the plant potion.
    private GameObject PotionFor(Ability ability)
    {
        Element element = ability.ElementTypes.Count > 0 ? ability.ElementTypes[0] : Element.None;
        if (element != Element.None && elementToPotion.TryGetValue(element, out GameObject potion) && potion != null) return potion;
        return PlantPotion;
    }

    /// <summary>Moves the cast ability's potion to the hand (and any potion still in the hand back to the belt).</summary>
    private void MovePotionToHand(Ability ability)
    {
        int slot = abilityHandler.GetSlotOf(ability);
        if (hand == null || slot < 0 || !belt.TryGetValue(slot, out BeltPotion entry) || entry.potion == null) return;

        ReturnPotionToBelt();
        PlaceOnSocket(entry.potion.transform, hand, handOffset, Quaternion.Euler(handRotation));
        slotInHand = slot;

        if (entry.potion.GetComponentInChildren<ParticleSystem>() is ParticleSystem foam) foam.Play();
    }

    /// <summary>Puts the potion in the hand back on its belt position. Called by the reload animation and when beams stop.</summary>
    public void ReturnPotionToBelt()
    {
        if (slotInHand < 0) return;
        int slot = slotInHand;
        slotInHand = -1;
        if (!belt.TryGetValue(slot, out BeltPotion entry) || entry.potion == null) return;
        PlaceOnSocket(entry.potion.transform, stats.AbilityPotionTransformList[slot], Vector3.zero, Quaternion.identity);
    }

    // Parents the potion to the socket and puts it at the given local pose; its world scale stays as it is.
    private static void PlaceOnSocket(Transform potion, Transform socket, Vector3 localPosition, Quaternion localRotation)
    {
        potion.SetParent(socket, true);
        potion.localPosition = localPosition;
        potion.localRotation = localRotation;
    }
}
