using UnityEngine;

/// <summary>
/// An alchemy tool standing in the world (dropped by an elemental room's chest: LootSpawnHandler.DropTools). The first
/// player to touch it finds it for the whole party: everyone knows the tool from then on. It stays where it is, and can be
/// examined with the interact key: what it says is in the Lore asset (Lore_SO.ToolMessage), shown only to who examines it.
/// </summary>
public class LootableTool : MonoBehaviour, I_LootInterface, I_Interactable
{
    [SerializeField] public AlchemyTool tool;

    private string ToolName => GeneralFunctions.GetCleanEnumString(tool);

    // Touched again, or by a player who knew it already, it teaches nothing.
    public void Loot()
    {
        if (AlchemyInventory.Local.GainTool(tool))
            FloatingInfoHandler.Instance.DisplayGoldenLetters($"{ToolName} learned!", 1.5f);
    }

    public void Interact(GameObject interactor)
    {
        // Interact repeats while it is held: the text shows once, until it has been read.
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        string message = Lore_SO.Current.ToolMessage(tool);
        if (string.IsNullOrEmpty(message) || box == null || box.IsSaying(this)) return;
        HideInteractionOption();
        box.Say(this, ToolName, message);
    }

    public void ShowInteractionOption() => CreatureBarOverlay.ShowPrompt(transform, Vector3.up * 1.2f, "{Interact}: Examine");

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();
}
