using UnityEngine;

/// <summary>
/// A handwritten note lying on the ground in a room, a village or a boss arena (WorldGenerator scatters them from
/// Biome_SO.Notes and the Lore asset), read with the interact key. Every machine places its own from the world's seed,
/// and reading one shows only for the reader.
/// </summary>
public class LoreNote : MonoBehaviour, I_Interactable
{
    private string text;

    public void SetText(string note) => text = note;

    public void Interact(GameObject interactor)
    {
        // Interact repeats while Z is held: the text shows once, until it has been read.
        if (string.IsNullOrEmpty(text) || FloatingInfoHandler.Instance.IsSpeaking(transform)) return;
        HideInteractionOption();
        FloatingInfoHandler.Instance.ShowDialogue(transform, text);
    }

    public void ShowInteractionOption() =>
        FloatingInfoHandler.Instance.ShowInteractionOption(transform.position + Vector3.up * 1.2f, "Z to Read");

    public void HideInteractionOption() => FloatingInfoHandler.Instance.HideInteractionOption();
}
