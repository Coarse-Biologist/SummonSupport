
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using SummonSupportEvents;
using UnityEngine.InputSystem.Interactions;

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

    [field: SerializeField] public GameObject RadiationPotion { private set; get; }

    [field: SerializeField] public GameObject PsychicPotion { private set; get; }

    [field: SerializeField] public GameObject LightPotion { private set; get; }

    [field: SerializeField] public GameObject EarthPotion { private set; get; }

    [field: SerializeField] public GameObject AirPotion { private set; get; }

    [field: SerializeField] public GameObject WaterPotion { private set; get; }
    #endregion
    #region Foams

    [Header("Foams")]
    [field: SerializeField] public GameObject AcidFoam { private set; get; }

    [field: SerializeField] public GameObject BacterialFoam { private set; get; }

    [field: SerializeField] public GameObject ViralFoam { private set; get; }

    [field: SerializeField] public GameObject FungalFoam { private set; get; }

    [field: SerializeField] public GameObject PlantFoam { private set; get; }

    [field: SerializeField] public GameObject HeatFoam { private set; get; }

    [field: SerializeField] public GameObject ColdFoam { private set; get; }

    [field: SerializeField] public GameObject ElectricityFoam { private set; get; }

    [field: SerializeField] public GameObject PoisonFoam { private set; get; }


    [field: SerializeField] public GameObject RadiationFoam { private set; get; }

    [field: SerializeField] public GameObject PsychicFoam { private set; get; }

    [field: SerializeField] public GameObject LightFoam { private set; get; }

    [field: SerializeField] public GameObject EarthFoam { private set; get; }

    [field: SerializeField] public GameObject AirFoam { private set; get; }

    [field: SerializeField] public GameObject WaterFoam { private set; get; }
    #endregion
    #region Dictionaories for lookup
    public static Dictionary<Element, GameObject> ElementToPotion { private set; get; }

    public static Dictionary<int, GameObject> AbilitySlotToPotion { private set; get; } = new();
    public static Dictionary<Ability, GameObject> AbilityToPotion { private set; get; } = new();

    #endregion
    private static bool potionInHand = false;
    private static GameObject PotionInHand = null;
    private static int SlotOfPotionInHand = -1;


    void Awake()
    {
        ElementToPotion = ElementDict.GetElementDict(
            new GameObject[] { ColdPotion, WaterPotion, EarthPotion, HeatPotion, AirPotion, ElectricityPotion, PoisonFoam, AcidPotion, BacterialPotion, FungalPotion, PlantPotion, ViralPotion, RadiationPotion, LightPotion, PsychicPotion }
            );
    }
    void OnEnable()
    {
        EventDeclarer.AbilityUsed?.AddListener(MovePotionToHand);
        EventDeclarer.SlotChanged.AddListener(SpawnElementalPotionOnBelt);
    }
    void OnDisable()
    {
        EventDeclarer.AbilityUsed?.RemoveListener(MovePotionToHand);

        EventDeclarer.SlotChanged.RemoveListener(SpawnElementalPotionOnBelt);
    }

    // #TODO somewhere have a Dictionary with positions for all potions

    //#TODO make a function that spawns potions on toolbelt depending on equipped abilities.

    // #TODO make a function that moves the potions from the tool belt to the hand for the ability / crafting reloading animation

    //#TODO make a function that moves potion back to belt after reload animation. 
    // This can be called whenever an ability is used which should replace the one currently in hand

    public static void SpawnElementalPotionOnBelt(int abilitySlot, Ability ability)
    {
        // The belt has one potion position per ability slot; anything else has no place on it.
        if (ability == null || PlayerStats.Instance == null || PlayerStats.Instance.AbilityPotionTransformList == null
            || abilitySlot < 0 || abilitySlot >= PlayerStats.Instance.AbilityPotionTransformList.Count) return;
        ForgetDestroyedPotions();
        RemovePotionFromSlot(abilitySlot);
        RemoveAbilityFromSlot(ability);

        Element element = Element.None;
        if (ability.ElementTypes.Count > 0) element = ability.ElementTypes[0]; // for now just take the first element, eventually we can have a way to show multiple elements on the potion
        if (ElementToPotion.TryGetValue(element, out GameObject obj))
        {
            Transform spawnLoc = PlayerStats.Instance.AbilityPotionTransformList[abilitySlot];
            GameObject instance = Instantiate(obj, spawnLoc.position, Quaternion.identity, spawnLoc);
            AddValuesToDict(abilitySlot, ability, instance);

        }

        else
        {
            Transform spawnLoc = PlayerStats.Instance.AbilityPotionTransformList[abilitySlot];
            GameObject instance = Instantiate(ElementToPotion[Element.Plant], spawnLoc.position, Quaternion.identity, spawnLoc);

            AddValuesToDict(abilitySlot, ability, instance);

            //#TODO find more thorough and thoughtful solution// currently spawn plant potion if  the ability has no element. what should the true fix be later?
        }
    }
    // Overwrite: the slot's or ability's previous potion was just destroyed, and keeping it would leave a dead reference.
    private static void AddValuesToDict(int abilitySlot, Ability ability, GameObject instance)
    {
        AbilitySlotToPotion[abilitySlot] = instance;
        AbilityToPotion[ability] = instance;
    }

    private static void RemovePotionFromSlot(int abilitySlot)
    {
        if (AbilitySlotToPotion.TryGetValue(abilitySlot, out GameObject PreviouslyEquipped)) DestroyPotion(PreviouslyEquipped);
    }
    private static void RemoveAbilityFromSlot(Ability ability)
    {
        if (AbilityToPotion.TryGetValue(ability, out GameObject PreviouslyEquipped)) DestroyPotion(PreviouslyEquipped);
    }

    // A potion is listed under its slot and its ability; drop both entries along with it.
    private static void DestroyPotion(GameObject potion)
    {
        if (potion != null) Destroy(potion);
        foreach (int slot in AbilitySlotToPotion.Where(kvp => kvp.Value == potion).Select(kvp => kvp.Key).ToList()) AbilitySlotToPotion.Remove(slot);
        foreach (Ability ability in AbilityToPotion.Where(kvp => kvp.Value == potion).Select(kvp => kvp.Key).ToList()) AbilityToPotion.Remove(ability);
        if (PotionInHand == potion) ClearPotionInHand();
    }

    // The lookups are static, so they outlive the scene: potions from a level that was left (restart, quit, next level) are destroyed.
    private static void ForgetDestroyedPotions()
    {
        foreach (int slot in AbilitySlotToPotion.Where(kvp => kvp.Value == null).Select(kvp => kvp.Key).ToList()) AbilitySlotToPotion.Remove(slot);
        foreach (Ability ability in AbilityToPotion.Where(kvp => kvp.Value == null).Select(kvp => kvp.Key).ToList()) AbilityToPotion.Remove(ability);
        if (PotionInHand == null) ClearPotionInHand();
    }

    private static void ClearPotionInHand()
    {
        potionInHand = false;
        PotionInHand = null;
        SlotOfPotionInHand = -1;
    }

    public static void MovePotionToHand(int abilitySlot)
    {
        ForgetDestroyedPotions();
        if (potionInHand)
        {
            ReturnPotionToBelt();
        }
        potionInHand = true;
        if (AbilitySlotToPotion.TryGetValue(abilitySlot, out GameObject abilityPotion))
        {
            abilityPotion.transform.position = PlayerStats.Instance.HandTransform.position;
            abilityPotion.transform.SetParent(PlayerStats.Instance.HandTransform);

            if (abilityPotion.GetComponentInChildren<ParticleSystem>() is ParticleSystem ps) ps.Play(); // stop particle system so it doesn't look weird when the potion moves to the hand.

            //else if (abilityPotion.GetComponentInChildren<ParticleSystem>() is ParticleSystem ps) ps.Stop();
            PotionInHand = abilityPotion;
            SlotOfPotionInHand = abilitySlot;
        }
    }

    public static void ReturnPotionToBelt()
    {
        if (SlotOfPotionInHand == -1 || PotionInHand == null) return;
        if (PlayerStats.Instance == null) return;
        PotionInHand.transform.position = PlayerStats.Instance.AbilityPotionTransformList[SlotOfPotionInHand].position;
        PotionInHand.transform.SetParent(PlayerStats.Instance.AbilityPotionTransformList[SlotOfPotionInHand]);
        potionInHand = false;
    }

}