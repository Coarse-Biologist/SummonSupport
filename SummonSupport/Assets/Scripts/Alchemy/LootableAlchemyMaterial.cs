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

    /// <summary>Knowledge of the loot's element that picking it up gives (balance settings), with the local player's tool bonus.</summary>
    public static int KnowledgeFromLooting(AlchemyLoot material)
    {
        int knowledge = BalanceSettings_SO.Current.KnowledgeOnPickup(material);
        return knowledge > 0 ? Mathf.RoundToInt(knowledge * AlchemyHandler.ToolBonus) : 0;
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
