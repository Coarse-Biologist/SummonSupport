using UnityEngine;

/// <summary>
/// An alchemy tool standing on the tables of a village's lab (AlchemyLab), once the party has made it. It can be examined
/// with the interact key: what it says is in the Lore asset (Lore_SO.LoreOf), shown only to who examines it.
/// </summary>
public class AlchemyToolProp : MonoBehaviour, I_Interactable
{
    [field: SerializeField] public AlchemyTool Tool { get; set; }

    public void Interact(GameObject interactor)
    {
        // Interact repeats while it is held: the text shows once, until it has been read.
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (box == null || box.IsSaying(this)) return;
        HideInteractionOption();
        box.Say(this, GeneralFunctions.GetCleanEnumString(Tool), Lore_SO.Current.LoreOf(Tool)?.Message ?? "");
    }

    // In front of the tool's foot, where it is seen from the lab's floor.
    public void ShowInteractionOption() => CreatureBarOverlay.ShowPrompt(transform, Vector3.zero, "{Interact}: Examine");

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();
}
