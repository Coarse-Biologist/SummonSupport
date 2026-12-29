using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// The dialogue box on the right of the screen (GamePlayUI's DialogueOverlay): who speaks and what they say,
/// written out letter by letter; a click on the box writes the rest at once.
/// The tutorial waits for Continue after each of its lines, with the screen dimmed behind them (Ask). Everything else
/// said (villagers, guards, notes, the player, quests) is said over the game, one after another, each line
/// going by itself a moment after it is written (Say), timed by the Lore asset (Lore_SO.Current). News that outdates
/// what the same speaker is saying takes its place (SayLatest).
/// A note can be skipped with its Skip button or the interact key, which does nothing else meanwhile (TakesInteract).
/// What is said can hold rich text tags (e.g. &lt;color=#B878FF&gt;), which are never seen half written.
/// It is the game UI's (UI_DocHandler.Dialogue) and runs on the UI's clock. The pause menu, which uses the same side of
/// the screen, holds it back until it closes (HoldBack).
/// </summary>
public class DialogueBox
{
    private const long TickMilliseconds = 1; // every frame: a slower tick misses Enter presses on fast screens (ContinuePressed)
    private const string DimmedClass = "dialogue-overlay--dimmed";
    private const string LongClass = "dialogue-box--long";
    private const string SkipPrompt = "{Interact}: Skip";
    private const int LongLetters = 180; // from here on, what is said gets a wider box and smaller letters to fit the screen
    private static readonly char[] TagMarks = { '<', '>' };

    private readonly VisualElement overlay;
    private readonly VisualElement box;
    private readonly Label speakerLabel;
    private readonly Label lineLabel;
    private readonly Button continueButton;
    private readonly Button skipButton;
    private readonly PlayerInputActions input = new(); // for the interact key, which skips
    private readonly IVisualElementScheduledItem writing;
    private readonly Queue<(object speaker, string name, string text, bool canSkip)> waiting = new(); // Say's lines, in turn

    private string words = "";
    private readonly List<int> letterEnds = new(); // where in the words each letter ends, tags left out
    private float letterSeconds;
    private float startedAt;
    private float writtenAt = -1f;
    private float heldSince = -1f;
    private float continueDelay; // Ask: how long after the words are written Continue can be pressed, so a held key skips nothing
    private float staySeconds;   // Say: how long the words stay up once written
    private Action onContinue;   // Ask's; null for Say
    private bool canSkip;
    private bool skipKeyHeld;    // the press that skipped has not been let go yet

    /// <summary>Who is speaking (as given to Say or Ask) while the box is up; null while it is not.</summary>
    public object Speaker { get; private set; }

    private bool Asking => onContinue != null;
    /// <summary>
    /// Whether the interact key is the box's now: something that can be skipped is up, or the press that skipped it is
    /// still held, which would otherwise read the same note again.
    /// </summary>
    public bool TakesInteract
    {
        get
        {
            if (skipKeyHeld && !input.Player.Interact.IsPressed()) skipKeyHeld = false;
            return skipKeyHeld || Skippable;
        }
    }

    private bool Skippable => canSkip && Speaker != null && !HeldBack;
    private bool Written => writtenAt >= 0f;
    private bool HeldBack => heldSince >= 0f;

    /// <summary>The game UI's dialogue box, or null (with an error) if the UI has none.</summary>
    public static DialogueBox Find(VisualElement root)
    {
        VisualElement overlay = root.Q<VisualElement>("DialogueOverlay");
        VisualElement box = overlay?.Q<VisualElement>("DialogueBox");
        Label speaker = overlay?.Q<Label>("DialogueSpeaker");
        Label line = overlay?.Q<Label>("DialogueLine");
        Button continueButton = overlay?.Q<Button>("DialogueContinue");
        Button skipButton = overlay?.Q<Button>("DialogueSkip");
        if (box != null && speaker != null && line != null && continueButton != null && skipButton != null)
            return new DialogueBox(overlay, box, speaker, line, continueButton, skipButton);
        Debug.LogError("The game UI has no DialogueOverlay with a DialogueBox, DialogueSpeaker, DialogueLine, DialogueContinue and DialogueSkip (GamePlayUI.uxml).");
        return null;
    }

    private DialogueBox(VisualElement overlay, VisualElement box, Label speakerLabel, Label lineLabel, Button continueButton, Button skipButton)
    {
        this.overlay = overlay;
        this.box = box;
        this.speakerLabel = speakerLabel;
        this.lineLabel = lineLabel;
        this.continueButton = continueButton;
        this.skipButton = skipButton;
        continueButton.clicked += Continue;
        skipButton.clicked += Skip;
        input.Player.Interact.performed += _ => SkipWithKey();
        input.Player.Interact.Enable();
        overlay.RegisterCallback<DetachFromPanelEvent>(_ => input.Player.Interact.Disable());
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
        canSkip = false;
        Begin(speaker, speakerName, text, letterSeconds, true);
    }

    /// <summary>
    /// Shows what a speaker says over the game, written out and then gone by itself (Lore_SO's timing). While the box
    /// is busy it waits its turn; a speaker already saying something, or waiting to, is not heard twice.
    /// </summary>
    /// <param name="canSkip">Whether the player can send it away before its time (a note).</param>
    public void Say(object speaker, string speakerName, string text, bool canSkip = false)
    {
        if (string.IsNullOrEmpty(text) || IsSaying(speaker)) return;
        if (Speaker != null) waiting.Enqueue((speaker, speakerName, text, canSkip));
        else SayNow(speaker, speakerName, text, canSkip);
    }

    /// <summary>
    /// Say, for news that outdates what the speaker said before (a quest's progress): it takes the place of what the
    /// speaker is saying or waits to say. Under the same name the new words are simply there, not written out again.
    /// </summary>
    public void SayLatest(object speaker, string speakerName, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (Speaker == speaker)
        {
            bool sameName = speakerLabel.text == speakerName;
            SayNow(speaker, speakerName, text, false);
            if (sameName) FinishWriting();
            return;
        }
        for (int i = waiting.Count; i > 0; i--)
        {
            var line = waiting.Dequeue();
            if (line.speaker != speaker) waiting.Enqueue(line);
        }
        Say(speaker, speakerName, text);
    }

    /// <summary>Takes the box off the screen, or brings it back to go on where it was.</summary>
    public void HoldBack(bool hold)
    {
        if (hold == HeldBack) return;
        if (hold)
        {
            heldSince = Time.unscaledTime;
            overlay.style.display = DisplayStyle.None;
            writing.Pause();
            return;
        }
        float held = Time.unscaledTime - heldSince;
        heldSince = -1f;
        startedAt += held;
        if (Written) writtenAt += held;
        ShowIfSpeaking();
    }

    private void ShowIfSpeaking()
    {
        if (Speaker == null || HeldBack) return;
        overlay.style.display = DisplayStyle.Flex;
        writing.Resume();
    }

    /// <summary>Whether the speaker is saying something in the box or waiting to.</summary>
    public bool IsSaying(object speaker)
    {
        if (speaker == null) return false;
        if (Speaker == speaker) return true;
        foreach (var line in waiting)
            if (line.speaker == speaker) return true;
        return false;
    }

    /// <summary>Hides the box; whatever waits to be said comes next.</summary>
    public void Hide()
    {
        writing.Pause();
        overlay.style.display = DisplayStyle.None;
        Speaker = null;
        onContinue = null;
        if (waiting.Count > 0)
        {
            var (speaker, name, text, skippable) = waiting.Dequeue();
            SayNow(speaker, name, text, skippable);
        }
    }

    private void SayNow(object speaker, string speakerName, string text, bool canSkip)
    {
        this.canSkip = canSkip;
        staySeconds = Lore_SO.Current.StaySeconds;
        Begin(speaker, speakerName, text, Lore_SO.Current.LetterSeconds, false);
    }

    private void Begin(object speaker, string speakerName, string text, float letterSeconds, bool dimmed)
    {
        Speaker = speaker;
        words = text ?? "";
        FindLetters();
        this.letterSeconds = letterSeconds;
        speakerLabel.text = speakerName;
        speakerLabel.style.display = string.IsNullOrEmpty(speakerName) ? DisplayStyle.None : DisplayStyle.Flex;
        lineLabel.text = "";
        continueButton.style.display = dimmed ? DisplayStyle.Flex : DisplayStyle.None;
        continueButton.style.visibility = Visibility.Hidden;
        skipButton.style.display = canSkip ? DisplayStyle.Flex : DisplayStyle.None;
        if (canSkip) skipButton.SetPrompt(SkipPrompt);
        overlay.EnableInClassList(DimmedClass, dimmed);
        box.EnableInClassList(LongClass, letterEnds.Count >= LongLetters);
        // Over the game, clicks go through the screen around the box.
        overlay.pickingMode = dimmed ? PickingMode.Position : PickingMode.Ignore;
        startedAt = HeldBack ? heldSince : Time.unscaledTime; // held back, its time starts when the box returns
        writtenAt = -1f;
        ShowIfSpeaking();
    }

    // Writes the words out letter by letter; then offers Continue a moment after (Ask), or goes a while after (Say).
    private void Write()
    {
        if (!Written)
        {
            int shown = letterSeconds > 0f ? Mathf.FloorToInt((Time.unscaledTime - startedAt) / letterSeconds) : letterEnds.Count;
            if (shown < letterEnds.Count)
            {
                lineLabel.text = shown > 0 ? words.Substring(0, letterEnds[shown - 1]) : "";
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

    // A tag is a '<' with a letter or '/' after it, up to the next '>' with no other '<' before it; any other '<' is a
    // letter like the rest.
    private void FindLetters()
    {
        letterEnds.Clear();
        for (int i = 0; i < words.Length; i++)
        {
            if (words[i] == '<' && i + 1 < words.Length && (char.IsLetter(words[i + 1]) || words[i + 1] == '/'))
            {
                int end = words.IndexOfAny(TagMarks, i + 1);
                if (end > 0 && words[end] == '>')
                {
                    i = end;
                    continue;
                }
            }
            letterEnds.Add(i + 1);
        }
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

    private void Skip()
    {
        if (Skippable) Hide();
    }

    private void SkipWithKey()
    {
        if (!Skippable) return;
        skipKeyHeld = true;
        Hide();
    }

    private static bool ContinuePressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
        Gamepad gamepad = Gamepad.current;
        return gamepad != null && gamepad.buttonSouth.wasPressedThisFrame;
    }
}
