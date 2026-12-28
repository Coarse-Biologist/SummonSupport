using UnityEngine;

/// <summary>
/// A handwritten note lying on the ground in a room, a village or a boss arena (WorldGenerator scatters them from
/// Biome_SO.Notes and the Lore asset), read with the interact key in the dialogue box. Every machine places its own
/// from the world's seed, and reading one shows only for the reader.
/// Some also teach the whole party to craft a kind of ability (AlchemyHandler.ReadNote), which it says in purple after
/// the written text.
/// </summary>
public class LoreNote : MonoBehaviour, I_Interactable
{
    private const string Heading = "A handwritten note";
    private const string LessonColor = "#B878FF"; // purple, light enough to read on the dialogue box
    private string text;
    private int? lesson;

    /// <param name="note">The lore written on it.</param>
    /// <param name="lesson">The seed of what it teaches (NoteLesson); null: it teaches nothing.</param>
    public void Write(string note, int? lesson)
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

        // Only a player learns, not a minion sent to the note.
        if (lesson.HasValue && AlchemyHandler.Instance != null && PlayerStats.Instance != null && interactor == PlayerStats.Instance.gameObject)
            AlchemyHandler.Instance.ReadNote(lesson.Value, Say);
        else Say(AbilityCategory.None);
    }

    private void Say(AbilityCategory taught)
    {
        // A client's answer comes from the host, so the note may be gone by then.
        if (this == null || UI_DocHandler.Instance == null) return;
        UI_DocHandler.Instance.Dialogue.Say(this, Heading, taught == AbilityCategory.None ? text : $"{text.TrimEnd()} {LessonText(taught)}");
    }

    /// <summary>What a note that taught this kind of ability says, in purple.</summary>
    public static string LessonText(AbilityCategory taught) => $"<color={LessonColor}>You can now craft {taught} abilities.</color>";

    public void ShowInteractionOption() => CreatureBarOverlay.ShowPrompt(transform, Vector3.up * 1.2f, "{Interact}: Read");

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();
}
