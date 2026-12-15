using System.Collections;
using System.Collections.Generic;
using Quest;
using SummonSupportEvents;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// An NPC's conversation with the local player, in the game UI's dialogue panel (GamePlayUI: NPC_Text, NPC_Options):
/// the NPC's words, typed out with its voice line, and the player's answers as buttons, as its character's Dialogue_SO
/// lays them out (NPC_Handler.npcData). "Goodbye" (or cancel) ends it. The player stands still and has the cursor
/// while talking.
///
/// Conversations are local: each player talks on their own machine. Whatever owns the NPC's interaction starts them
/// (a villager: VillagerStats.Interact) and may end them (a villager who starts running).
/// </summary>
public class NPC_UI_Handler : MonoBehaviour
{
    private const string GoodbyeAnswer = "Goodbye.";
    private const float LetterSeconds = .03f;
    private const float LastWordsSeconds = 2f; // the panel stays up this long after the NPC's last words are typed

    // One conversation at a time on a machine.
    private static NPC_UI_Handler talking;

    /// <summary>Whether the local player is talking to this NPC.</summary>
    public bool IsTalking { get; private set; }

    private NPC_Handler npcHandler;
    private AudioSource audioSource;
    private Label npcText;
    private VisualElement answers;
    private readonly List<Button> buttons = new();
    private Coroutine typing;
    private Coroutine closing;

    private NPC_SO Character => npcHandler != null ? npcHandler.npcData : null;

    void Awake()
    {
        npcHandler = GetComponent<NPC_Handler>();
        audioSource = GetComponent<AudioSource>();
    }

    void OnEnable()
    {
        EventDeclarer.PauseGame.AddListener(EndSilently);
    }

    void OnDisable()
    {
        EventDeclarer.PauseGame.RemoveListener(EndSilently);
        EndConversation(null);
        HidePanel();
    }

    void Update()
    {
        if (IsTalking && MenuNavigation.CancelPressedThisFrame()) EndConversation(Character != null ? Character.Goodbye : null);
    }

    /// <summary>Starts the conversation: the NPC greets the local player, who answers with the buttons.</summary>
    public void StartConversation()
    {
        NPC_SO character = Character;
        if (IsTalking || character == null || !FindPanel()) return;
        if (talking != null) talking.EndConversation(null);
        talking = this;
        IsTalking = true;
        if (closing != null) StopCoroutine(closing);
        closing = null;

        EventDeclarer.UsingUI?.Invoke(true);
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;
        npcText.style.display = DisplayStyle.Flex;
        answers.style.display = DisplayStyle.Flex;
        Say(character.Greeting, null);
    }

    /// <summary>
    /// Ends the conversation: the NPC says its last words, if any, and the panel closes a moment later; the player
    /// moves again.
    /// </summary>
    public void EndConversation(string lastWords)
    {
        if (!IsTalking) return;
        IsTalking = false;
        if (talking == this) talking = null;
        ClearAnswers();
        answers.style.display = DisplayStyle.None;
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;
        EventDeclarer.UsingUI?.Invoke(false);

        if (string.IsNullOrEmpty(lastWords) || !isActiveAndEnabled)
        {
            HidePanel();
            return;
        }
        Type(lastWords);
        closing = StartCoroutine(CloseAfter(lastWords.Length * LetterSeconds + LastWordsSeconds));
    }

    private void EndSilently() => EndConversation(null);

    // The NPC says something, and the player's answers to it are offered, with Goodbye last.
    private void Say(string words, AudioClip voice)
    {
        Type(words);
        if (audioSource != null && voice != null)
        {
            audioSource.clip = voice;
            audioSource.Play();
        }

        ClearAnswers();
        Dialogue_SO dialogue = Character.Dialogue;
        if (dialogue != null)
            foreach (string answer in dialogue.GetPlayerResponses(words, npcHandler.dialogueUnlocked)) AddAnswer(answer);
        AddAnswer(GoodbyeAnswer);
        // A controller needs an answer focused to pick one.
        MenuNavigation.FocusFirst(answers);
    }

    private void OnAnswer(string answer)
    {
        if (!IsTalking) return;
        if (answer == GoodbyeAnswer || Character.Dialogue == null)
        {
            EndConversation(Character.Goodbye);
            return;
        }
        System.Tuple<string, AudioClip> reply = Character.Dialogue.GetNPCResponseToPlayer(answer, npcHandler.dialogueUnlocked);
        Say(reply.Item1, reply.Item2);
    }

    #region Panel
    private bool FindPanel()
    {
        if (npcText != null && answers != null) return true;
        if (UI_DocHandler.Instance == null || UI_DocHandler.Instance.ui == null) return false;
        VisualElement root = UI_DocHandler.Instance.ui.rootVisualElement;
        npcText = root.Q<Label>("NPC_Text");
        answers = root.Q<VisualElement>("NPC_Options");
        if (npcText == null || answers == null) Debug.LogError("The game UI has no NPC_Text or NPC_Options for conversations (GamePlayUI.uxml).", this);
        return npcText != null && answers != null;
    }

    private void AddAnswer(string answer)
    {
        Button button = UI_DocHandler.NewButton(answer, () => OnAnswer(answer));
        button.style.marginBottom = 6;
        buttons.Add(button);
        answers.Add(button);
    }

    private void ClearAnswers()
    {
        foreach (Button button in buttons) button.RemoveFromHierarchy();
        buttons.Clear();
    }

    private void HidePanel()
    {
        if (typing != null) StopCoroutine(typing);
        typing = null;
        // Another NPC may have the panel by now.
        if (npcText == null || talking != null) return;
        npcText.text = "";
        npcText.style.display = DisplayStyle.None;
    }

    private IEnumerator CloseAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        closing = null;
        HidePanel();
    }
    #endregion

    #region Typing the NPC's words
    private void Type(string words)
    {
        if (typing != null) StopCoroutine(typing);
        npcText.style.display = DisplayStyle.Flex;
        typing = StartCoroutine(TypeOut(words ?? ""));
    }

    private IEnumerator TypeOut(string words)
    {
        string speaker = Character != null ? $"{Character.Name}: " : "";
        WaitForSeconds letter = new(LetterSeconds);
        for (int shown = 1; shown <= words.Length; shown++)
        {
            npcText.text = speaker + words.Substring(0, shown);
            yield return letter;
        }
        npcText.text = speaker + words;
        typing = null;
    }
    #endregion
}
