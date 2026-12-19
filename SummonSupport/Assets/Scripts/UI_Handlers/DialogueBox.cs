using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// The dialogue box low in the middle of the screen (GamePlayUI's DialogueOverlay): who speaks and what they say,
/// written out letter by letter; a click on the box writes the rest at once.
/// The tutorial waits for Continue after each of its lines, with the screen dimmed behind them (Ask). Villagers and
/// guards say theirs over the game, and the box goes by itself a moment after (Say).
/// It is the game UI's (UI_DocHandler.Dialogue) and runs on the UI's clock, so it writes on while the game is paused.
/// </summary>
public class DialogueBox
{
    private const long TickMilliseconds = 16;
    private const string DimmedClass = "dialogue-overlay--dimmed";

    private readonly VisualElement overlay;
    private readonly Label speakerLabel;
    private readonly Label lineLabel;
    private readonly Button continueButton;
    private readonly IVisualElementScheduledItem writing;

    private string words = "";
    private float letterSeconds;
    private float startedAt;
    private float writtenAt = -1f;
    private float continueDelay; // Ask: how long after the words are written Continue can be pressed, so a held key skips nothing
    private float staySeconds;   // Say: how long the words stay up once written
    private Action onContinue;   // Ask's; null for Say

    /// <summary>Who is speaking (as given to Say or Ask) while the box is up; null while it is not.</summary>
    public object Speaker { get; private set; }

    private bool Asking => onContinue != null;
    private bool Written => writtenAt >= 0f;

    /// <summary>The game UI's dialogue box, or null (with an error) if the UI has none.</summary>
    public static DialogueBox Find(VisualElement root)
    {
        VisualElement overlay = root.Q<VisualElement>("DialogueOverlay");
        VisualElement box = overlay?.Q<VisualElement>("DialogueBox");
        Label speaker = overlay?.Q<Label>("DialogueSpeaker");
        Label line = overlay?.Q<Label>("DialogueLine");
        Button continueButton = overlay?.Q<Button>("DialogueContinue");
        if (box != null && speaker != null && line != null && continueButton != null) return new DialogueBox(overlay, box, speaker, line, continueButton);
        Debug.LogError("The game UI has no DialogueOverlay with a DialogueBox, DialogueSpeaker, DialogueLine and DialogueContinue (GamePlayUI.uxml).");
        return null;
    }

    private DialogueBox(VisualElement overlay, VisualElement box, Label speakerLabel, Label lineLabel, Button continueButton)
    {
        this.overlay = overlay;
        this.speakerLabel = speakerLabel;
        this.lineLabel = lineLabel;
        this.continueButton = continueButton;
        continueButton.clicked += Continue;
        box.RegisterCallback<PointerDownEvent>(_ => FinishWriting());
        writing = overlay.schedule.Execute(Write).Every(TickMilliseconds);
        writing.Pause();
    }

    /// <summary>
    /// Shows a line with the screen dimmed behind it, and calls onContinue when Continue is pressed after it is written;
    /// the caller then asks the next line or hides the box.
    /// </summary>
    public void Ask(object speaker, string speakerName, string text, float letterSeconds, float continueDelay, Action onContinue)
    {
        this.continueDelay = continueDelay;
        this.onContinue = onContinue;
        Begin(speaker, speakerName, text, letterSeconds, true);
    }

    /// <summary>
    /// Shows what a speaker says over the game; the box goes by itself staySeconds after it is written. Not while the
    /// box waits for an Ask's Continue: then it returns false.
    /// </summary>
    public bool Say(object speaker, string speakerName, string text, float letterSeconds, float staySeconds)
    {
        if (Asking) return false;
        this.staySeconds = staySeconds;
        Begin(speaker, speakerName, text, letterSeconds, false);
        return true;
    }

    public void Hide()
    {
        writing.Pause();
        overlay.style.display = DisplayStyle.None;
        Speaker = null;
        onContinue = null;
    }

    private void Begin(object speaker, string speakerName, string text, float letterSeconds, bool dimmed)
    {
        Speaker = speaker;
        words = text ?? "";
        this.letterSeconds = letterSeconds;
        speakerLabel.text = speakerName;
        speakerLabel.style.display = string.IsNullOrEmpty(speakerName) ? DisplayStyle.None : DisplayStyle.Flex;
        lineLabel.text = "";
        continueButton.style.display = dimmed ? DisplayStyle.Flex : DisplayStyle.None;
        continueButton.style.visibility = Visibility.Hidden;
        overlay.EnableInClassList(DimmedClass, dimmed);
        // Over the game, clicks go through the screen around the box.
        overlay.pickingMode = dimmed ? PickingMode.Position : PickingMode.Ignore;
        overlay.style.display = DisplayStyle.Flex;
        startedAt = Time.unscaledTime;
        writtenAt = -1f;
        writing.Resume();
    }

    // Writes the words out letter by letter; then offers Continue a moment after (Ask), or goes a while after (Say).
    private void Write()
    {
        if (!Written)
        {
            int shown = letterSeconds > 0f ? Mathf.FloorToInt((Time.unscaledTime - startedAt) / letterSeconds) : words.Length;
            if (shown < words.Length)
            {
                lineLabel.text = words.Substring(0, shown);
                return;
            }
            FinishWriting();
        }
        float since = Time.unscaledTime - writtenAt;
        if (!Asking)
        {
            if (since >= staySeconds) Hide();
            return;
        }
        if (since < continueDelay) return;
        if (continueButton.style.visibility != Visibility.Visible)
        {
            continueButton.style.visibility = Visibility.Visible;
            if (MenuNavigation.UsingController) continueButton.Focus();
        }
        if (ContinuePressed()) Continue();
    }

    private void FinishWriting()
    {
        if (Speaker == null || Written) return;
        lineLabel.text = words;
        writtenAt = Time.unscaledTime;
    }

    private void Continue()
    {
        if (!Asking || !Written || Time.unscaledTime - writtenAt < continueDelay) return;
        onContinue.Invoke();
    }

    private static bool ContinuePressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
        Gamepad gamepad = Gamepad.current;
        return gamepad != null && gamepad.buttonSouth.wasPressedThisFrame;
    }
}
