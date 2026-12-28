using UnityEngine;

/// <summary>
/// A handwritten note lying on the ground in a room, a village or a boss arena (WorldGenerator scatters them from
/// Biome_SO.Notes and the Lore asset), read with the interact key in the dialogue box. Every machine places its own
/// from the world's seed, and reading one shows only for the reader.
/// Those in villages and rooms also teach the reader to craft a kind of ability (NoteLesson), which it says in purple
/// after the written text.
/// </summary>
public class LoreNote : MonoBehaviour, I_Interactable
{
    private const string Heading = "A handwritten note";
    private const string LessonColor = "#B878FF"; // purple, light enough to read on the dialogue box
    private string text;
    private NoteLesson lesson;

    /// <param name="note">The lore written on it.</param>
    /// <param name="lesson">What it teaches; null: nothing.</param>
    public void Write(string note, NoteLesson lesson)
    {
        text = note;
        this.lesson = lesson;
    }

    public void Interact(GameObject interactor)
    {
        // Interact repeats while it is held: the text shows once, until it has been read.
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (string.IsNullOrEmpty(text) || box == null || box.IsSaying(this)) return;
        HideInteractionOption();

        string words = text;
        // Only the player learns, not a minion sent to the note.
        if (lesson != null && PlayerStats.Instance != null && interactor == PlayerStats.Instance.gameObject)
        {
            AbilityCategory taught = lesson.Teach(PlayerStats.Instance.Alchemy);
            if (taught != AbilityCategory.None) words = $"{text.TrimEnd()} <color={LessonColor}>You can now craft {taught} abilities.</color>";
        }
        box.Say(this, Heading, words);
    }

    public void ShowInteractionOption() => CreatureBarOverlay.ShowPrompt(transform, Vector3.up * 1.2f, "{Interact}: Read");

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();
}
