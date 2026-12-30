using UnityEngine;

/// <summary>
/// A handwritten note lying on the ground in a room, a village or a boss arena (WorldGenerator scatters them from
/// Biome_SO.Notes and VillageNotes, and the Lore asset), read with the interact key in the dialogue box, where the player can skip it. Every machine places its own
/// from the world's seed, and reading one shows only for the reader.
/// An element's note gives every player knowledge of it, once. By chance, some notes also teach the whole party something (PartyLessons.ReadNote), which it says in purple after the written text.
/// A research note (NotePlace.Research) discusses whatever brings the player to the idea for the next alchemy tool (Lore_SO.LoreOf), so what is written on it is only known once it is read.
/// </summary>
public class LoreNote : MonoBehaviour, I_Interactable
{
    private const string Heading = "A handwritten note";
    private const string IdeaColor = "#7FC4FF"; // the blue of the bench's "Create new tools"
    private const string LessonColor = "#B878FF"; // purple, light enough to read on the dialogue box
    private string text;
    /// <summary>Which note it is.</summary>
    public NotePlace Place { get; private set; }

    /// <param name="note">The lore written on it.</param>
    /// <param name="place">Which note it is.</param>
    public void Write(string note, NotePlace place)
    {
        text = note;
        Place = place;
    }

    public void Interact(GameObject interactor)
    {
        // Interact repeats while it is held: the text shows once, until it has been read.
        DialogueBox box = UI_DocHandler.Instance != null ? UI_DocHandler.Instance.Dialogue : null;
        if (string.IsNullOrEmpty(text) || box == null || box.IsSaying(this)) return;
        HideInteractionOption();

        // Only a player learns, not a minion sent to the note.
        if (PartyLessons.Instance != null && PlayerStats.Instance != null && interactor == PlayerStats.Instance.gameObject)
            PartyLessons.Instance.ReadNote(Place, Say);
        else if (!Place.Research) Say(default);
    }

    private void Say(NoteLesson lesson)
    {
        string written = lesson.InspiresTool ? Lore_SO.Current.LoreOf(lesson.Tool)?.Inspiration ?? "" : text;
        // A client's answer comes from the host, so the note may be gone by then.
        if (this == null || UI_DocHandler.Instance == null) return;
        UI_DocHandler.Instance.Dialogue.Say(this, Heading, lesson.Teaches ? $"{written.TrimEnd()}{(lesson.InspiresTool ? "\n\n" : " ")}{LessonText(lesson)}" : written, canSkip: true);
    }

    /// <summary>What a note that taught this says, in purple; the idea for a tool in blue.</summary>
    public static string LessonText(NoteLesson lesson) => $"<color={(lesson.InspiresTool ? IdeaColor : LessonColor)}>{lesson.Describe()}</color>";

    public void ShowInteractionOption() => CreatureBarOverlay.ShowPrompt(transform, Vector3.up * 1.2f, "{Interact}: Read");

    public void HideInteractionOption() => CreatureBarOverlay.HidePrompt(transform);

    private void OnDisable() => HideInteractionOption();
}
