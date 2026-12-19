using UnityEngine;

/// <summary>
/// A handwritten note lying on the ground in a room, a village or a boss arena (WorldGenerator scatters them from
/// Biome_SO.Notes and the Lore asset), read with the interact key in the dialogue box. Every machine places its own
/// from the world's seed, and reading one shows only for the reader.
/// </summary>
public class LoreNote : MonoBehaviour, I_Interactable
{
    private const string Heading = "A handwritten note";
    private string text;

    public void SetText(string note) => text = note;

    public void Interact(GameObject interactor)
    {
        // Interact repeats while Z is held: the text shows once, until it has been read.
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (string.IsNullOrEmpty(text) || box == null || box.IsSaying(this)) return;
        HideInteractionOption();
        box.Say(this, Heading, text);
    }

    public void ShowInteractionOption() =>
        FloatingInfoHandler.Instance.ShowInteractionOption(transform.position + Vector3.up * 1.2f, "Z to Read");

    public void HideInteractionOption() => FloatingInfoHandler.Instance.HideInteractionOption();
}
