using UnityEngine;

public class LootableAlchemyMaterial : MonoBehaviour, I_LootInterface
{
    [SerializeField] public AlchemyLoot alchemyMaterial;
    [SerializeField] public Element Element = Element.None;
    [field: SerializeField] public GameObject LootedParticleSystem { private set; get; } = null;



    public void Loot()
    {
        AlchemyInventory.Local.ConvertIngredientsToPotential(alchemyMaterial);
        FloatingInfoHandler.Instance.DisplayGoldenLetters($"+1 {GeneralFunctions.GetCleanEnumString(alchemyMaterial)}!", 1.5f);
        int knowledge = KnowledgeFromLooting(alchemyMaterial);
        if (knowledge > 0) AlchemyInventory.Local.IncrementElementalKnowledge(Element, knowledge);
        if (LootedParticleSystem != null)
        {
            GameObject ps = Instantiate(LootedParticleSystem, transform.position, Quaternion.identity);
            Destroy(ps, .2f);
        }
        Destroy(gameObject);
    }

    /// <summary>Knowledge of the loot's element that picking it up gives: ethers only.</summary>
    public static int KnowledgeFromLooting(AlchemyLoot material)
    {
        if (!material.ToString().Contains("Ether") || !AlchemyHandler.AlchemyLootValueDict.TryGetValue(material, out int num)) return 0;
        // Rounding down gave small ether 0 knowledge at the starting gain rate, so every ether gives at least 1.
        return Mathf.Max(1, Mathf.RoundToInt(num * AlchemyHandler.KnowledgeGainRate));
    }

    public void SetAlchemyMaterial(AlchemyLoot assignedLoot)
    {
        alchemyMaterial = assignedLoot;
    }
    public void SetElement(Element assignedElement)
    {
        Element = assignedElement;
    }

}
