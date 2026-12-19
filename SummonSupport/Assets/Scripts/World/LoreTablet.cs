using UnityEngine;

/// <summary>
/// A tablet in an elemental room that shows its element's lore (Biome_SO.Lore) when a player reads it.
/// Every machine builds its own from the world's seed, and reading it shows only for the reader.
/// </summary>
public class LoreTablet : MonoBehaviour, I_Interactable
{
    private string lore;

    public void SetLore(string text) => lore = text;

    public void Interact(GameObject interactor)
    {
        // Interact repeats while Z is held: the text shows once, until it has been read.
        if (string.IsNullOrEmpty(lore) || FloatingInfoHandler.Instance.IsSpeaking(transform)) return;
        HideInteractionOption();
        FloatingInfoHandler.Instance.ShowDialogue(transform, lore);
    }

    public void ShowInteractionOption() =>
        FloatingInfoHandler.Instance.ShowInteractionOption(transform.position + Vector3.up * 2f, "Z to Read");

    public void HideInteractionOption() => FloatingInfoHandler.Instance.HideInteractionOption();
}
