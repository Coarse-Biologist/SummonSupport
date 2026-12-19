using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Plays the tutorial (a Tutorial_SO) in the tutorial level, one step after another: a step's lines in the dark
/// dialogue box, each with Continue, then its hint on screen and its marker glowing (TutorialMarker) until its goal is
/// done. The last step opens the path to the first village (SceneExit). Single player.
///
/// Until the minion is crafted the bench offers nothing but crafting (AlchemyBenchUI.CraftOnly).
///
/// The dialogue box and the hint are GamePlayUI's TutorialDialogue and TutorialHint. While a line is shown the player
/// stands still and has the cursor (over the bench, the bench keeps both), and the rest of the game UI fades back.
/// The hint gives way while an interaction prompt is up in the world, which already says the same (e.g. "Z to ...").
/// </summary>
public class TutorialDirector : MonoBehaviour
{
    /// <summary>The tutorial being played in this level, or null when the level has none.</summary>
    public static TutorialDirector Instance { get; private set; }

    [SerializeField] private Tutorial_SO tutorial;
    [Tooltip("The path out to the first village; opened by the last step.")]
    [SerializeField] private SceneExit exit;
    [Tooltip("Shown in place of a Craft Minion step's hint while the bench is closed.")]
    [SerializeField] private string openBenchHint = "Z to use the bench";
    [Tooltip("Opacity of the rest of the game UI while a line is shown.")]
    [SerializeField, Range(0f, 1f)] private float fadedUIOpacity = 0.2f;

    // The game UI that fades back behind the dialogue box (GamePlayUI.uxml), and how long the fade takes.
    private static readonly string[] FadedUINames = { "MainUI", "CreatureBars", "CraftingUI" };
    private const int FadeMilliseconds = 250;

    private readonly Dictionary<string, TutorialMarker> markers = new();
    private AlchemyBenchUI bench;
    private TutorialRemains remains;

    private VisualElement dialogue;
    private Label speakerLabel;
    private Label lineLabel;
    private Button continueButton;
    private Label hintLabel;
    private readonly List<VisualElement> fadedUI = new();

    private int stepIndex = -1;
    private int lineIndex;
    private bool showingLines;
    private bool tookUI; // whether the dialogue holds the player still (not while the bench does)
    private float lineStartedAt;
    private float lineWrittenAt;
    private TutorialMarker shownMarker;
    private bool commanded;
    private bool called;

    private Tutorial_SO.Step Step => stepIndex >= 0 && stepIndex < tutorial.steps.Count ? tutorial.steps[stepIndex] : null;
    private Tutorial_SO.Line Line => Step != null && lineIndex < Step.lines.Count ? Step.lines[lineIndex] : null;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable() => CommandMinion.OrderGiven += OnOrderGiven;

    private void OnDisable() => CommandMinion.OrderGiven -= OnOrderGiven;

    private void Start()
    {
        foreach (TutorialMarker marker in FindObjectsByType<TutorialMarker>(FindObjectsSortMode.None))
            if (!string.IsNullOrEmpty(marker.Id)) markers[marker.Id] = marker;
        bench = FindFirstObjectByType<AlchemyBenchUI>();
        remains = FindFirstObjectByType<TutorialRemains>();
        if (exit != null) exit.SetOpen(false);
        if (tutorial == null)
        {
            Debug.LogError("The tutorial level's TutorialDirector has no Tutorial_SO.", this);
            if (exit != null) exit.SetOpen(true);
            enabled = false;
        }
    }

    private void Update()
    {
        if (stepIndex < 0)
        {
            // The player, their UI and their character are ready a few frames into the level.
            if (PlayerStats.Instance == null || !FindUI()) return;
            BeginStep(0);
            return;
        }
        if (Step == null) return;

        if (showingLines) UpdateLine();
        else if (GoalDone(Step.goal)) BeginStep(stepIndex + 1);
        else ShowHint(HintNow());
    }

    #region Steps

    private void BeginStep(int index)
    {
        stepIndex = index;
        commanded = called = false;
        ShowHint(null);
        Tutorial_SO.Step step = Step;
        if (step == null)
        {
            ShowMarker(null);
            return;
        }

        ShowMarker(markers.TryGetValue(step.marker ?? "", out TutorialMarker marker) ? marker : null);
        if (step.goal == TutorialGoal.LeaveArea && exit != null) exit.SetOpen(true);
        // Until the first minion is crafted the bench only crafts, so the way there is plain.
        if (bench != null) bench.CraftOnly = index <= tutorial.steps.FindIndex(s => s.goal == TutorialGoal.CraftMinion);
        if ((step.goal == TutorialGoal.Reach || step.goal == TutorialGoal.See) && shownMarker == null)
            Debug.LogWarning($"Tutorial step '{step.name}' goes to the marker '{step.marker}', which is not in the level.", this);

        lineIndex = 0;
        if (step.lines.Count > 0) ShowLine();
        else showingLines = false;
    }

    private bool GoalDone(TutorialGoal goal)
    {
        PlayerStats player = PlayerStats.Instance;
        switch (goal)
        {
            case TutorialGoal.None: return true;
            case TutorialGoal.Reach: return player != null && (shownMarker == null || shownMarker.IsReachedBy(player.transform.position));
            case TutorialGoal.See: return player != null && (shownMarker == null || Camera.main == null || shownMarker.IsSeenBy(player.transform, Camera.main));
            case TutorialGoal.GatherRemains: return remains == null || remains.Gathered;
            case TutorialGoal.PickUpParts: return remains == null || (remains.Gathered && remains.PartsLeft == 0);
            case TutorialGoal.UseBench: return bench == null || bench.InUse;
            case TutorialGoal.CraftMinion: return HasMinion();
            case TutorialGoal.LeaveBench: return bench == null || !bench.InUse;
            case TutorialGoal.CommandMinion: return commanded || !HasMinion();
            case TutorialGoal.CallMinion: return called || !HasMinion();
            default: return false; // LeaveArea: the exit takes the player on
        }
    }

    private string HintNow()
    {
        if (FloatingInfoHandler.Instance != null && FloatingInfoHandler.Instance.InteractionOptionShown) return null;
        if (Step.goal == TutorialGoal.CraftMinion && bench != null && !bench.InUse) return openBenchHint;
        return Step.hint;
    }

    private static bool HasMinion()
    {
        if (AlchemyHandler.Instance == null) return false;
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
            if (minion != null && !minion.Dead) return true;
        return false;
    }

    private void OnOrderGiven(MinionOrderKind kind)
    {
        if (kind == MinionOrderKind.Follow) called = true;
        else commanded = true;
    }

    private void ShowMarker(TutorialMarker marker)
    {
        if (shownMarker != null && shownMarker != marker) shownMarker.SetShown(false);
        shownMarker = marker;
        if (marker != null) marker.SetShown(true);
    }

    #endregion

    #region Dialogue

    private bool FindUI()
    {
        if (dialogue != null) return true;
        if (UI_DocHandler.Instance == null || UI_DocHandler.Instance.ui == null) return false;
        VisualElement root = UI_DocHandler.Instance.ui.rootVisualElement;
        dialogue = root.Q<VisualElement>("TutorialDialogue");
        speakerLabel = root.Q<Label>("TutorialSpeaker");
        lineLabel = root.Q<Label>("TutorialLine");
        continueButton = root.Q<Button>("TutorialContinue");
        hintLabel = root.Q<Label>("TutorialHint");
        if (dialogue == null || speakerLabel == null || lineLabel == null || continueButton == null || hintLabel == null)
        {
            Debug.LogError("The game UI has no TutorialDialogue, TutorialSpeaker, TutorialLine, TutorialContinue or TutorialHint (GamePlayUI.uxml).", this);
            enabled = false;
            return false;
        }
        foreach (string name in FadedUINames)
        {
            VisualElement element = root.Q<VisualElement>(name);
            if (element == null) continue;
            element.style.transitionProperty = new List<StylePropertyName> { "opacity" };
            element.style.transitionDuration = new List<TimeValue> { new(FadeMilliseconds, TimeUnit.Millisecond) };
            fadedUI.Add(element);
        }
        continueButton.clicked += Continue;
        // A click on the box writes the rest of the line at once.
        dialogue.RegisterCallback<PointerDownEvent>(_ => FinishWriting());
        return true;
    }

    private void ShowLine()
    {
        showingLines = true;
        Tutorial_SO.Line line = Line;
        HoldUI(true);
        string speaker = line.byPlayer && PlayerStats.Instance != null ? PlayerStats.Instance.Name : "";
        speakerLabel.text = speaker;
        speakerLabel.style.display = string.IsNullOrEmpty(speaker) ? DisplayStyle.None : DisplayStyle.Flex;
        lineLabel.text = "";
        continueButton.style.visibility = Visibility.Hidden;
        SetDialogueShown(true);
        lineStartedAt = Time.unscaledTime;
        lineWrittenAt = -1f;
    }

    // Writes the line out letter by letter, then offers Continue after a short moment.
    private void UpdateLine()
    {
        HoldUI(true); // the bench may have opened or closed meanwhile
        string text = Line.text ?? "";
        if (lineWrittenAt < 0f)
        {
            int shown = tutorial.letterSeconds > 0f ? Mathf.FloorToInt((Time.unscaledTime - lineStartedAt) / tutorial.letterSeconds) : text.Length;
            if (shown < text.Length)
            {
                lineLabel.text = text.Substring(0, shown);
                return;
            }
            FinishWriting();
        }
        if (Time.unscaledTime - lineWrittenAt < tutorial.continueDelay) return;
        if (continueButton.style.visibility != Visibility.Visible)
        {
            continueButton.style.visibility = Visibility.Visible;
            if (MenuNavigation.UsingController) continueButton.Focus();
        }
        if (ContinuePressed()) Continue();
    }

    private void FinishWriting()
    {
        if (!showingLines || lineWrittenAt >= 0f) return;
        lineLabel.text = Line.text ?? "";
        lineWrittenAt = Time.unscaledTime;
    }

    private static bool ContinuePressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
        Gamepad gamepad = Gamepad.current;
        return gamepad != null && gamepad.buttonSouth.wasPressedThisFrame;
    }

    private void Continue()
    {
        if (!showingLines || lineWrittenAt < 0f || Time.unscaledTime - lineWrittenAt < tutorial.continueDelay) return;
        lineIndex++;
        if (Line != null)
        {
            ShowLine();
            return;
        }
        showingLines = false;
        SetDialogueShown(false);
        HoldUI(false);
    }

    // While a line is shown the player stands still and has the cursor: the dialogue holds them, unless the bench
    // does (its own UsingUI covers it then). A bench opened mid-line takes them over; one closed mid-line hands them back.
    private void HoldUI(bool hold)
    {
        bool benchOpen = bench != null && bench.InUse;
        if (hold && !benchOpen)
        {
            if (tookUI) return;
            tookUI = true;
            EventDeclarer.UsingUI?.Invoke(true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            return;
        }
        if (!tookUI) return;
        tookUI = false;
        if (benchOpen) return; // the bench holds them now, and gives them back when it closes
        EventDeclarer.UsingUI?.Invoke(false);
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;
    }

    // Shows or hides the dialogue box, fading the rest of the game UI back behind it or up again.
    private void SetDialogueShown(bool shown)
    {
        DisplayStyle display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        if (dialogue.style.display == display) return;
        dialogue.style.display = display;
        float opacity = shown ? fadedUIOpacity : 1f;
        foreach (VisualElement element in fadedUI) element.style.opacity = opacity;
    }

    private void ShowHint(string hint)
    {
        if (hintLabel == null) return;
        bool shown = !string.IsNullOrEmpty(hint);
        if (shown && hintLabel.text != hint) hintLabel.text = hint;
        DisplayStyle display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        if (hintLabel.style.display != display) hintLabel.style.display = display;
    }

    #endregion
}
